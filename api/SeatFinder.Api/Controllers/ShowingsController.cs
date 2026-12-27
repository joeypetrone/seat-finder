using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SeatFinder.Api.Contracts;
using SeatFinder.Api.Data;
using SeatFinder.Api.Location;
using SeatFinder.Api.Models;
using SeatFinder.Api.Providers;
using SeatFinder.Api.Ranking;
using SeatFinder.Api.Validation;

namespace SeatFinder.Api.Controllers;

[ApiController]
[Route("showings")]
public class ShowingsController(IShowtimeProvider provider, TimeProvider clock) : ControllerBase
{
    /// <summary>Showings starting on any day from <paramref name="from"/> through <paramref name="to"/> (yyyy-MM-dd, inclusive).</summary>
    /// <response code="400">A date is missing or malformed, or the range breaks a rule.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ShowingSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<ShowingSummary>>> Get(
        [FromQuery, Required] DateOnly? from,
        [FromQuery, Required] DateOnly? to,
        CancellationToken cancellationToken)
    {
        // Missing or malformed dates never get here: [ApiController] answers those with a 400 itself.
        // Nullable plus [Required] is what makes a missing date an error instead of 0001-01-01.
        if (!IsValidRange(from!.Value, to!.Value))
        {
            return ValidationProblem(ModelState);
        }

        var names = NamesOf(await provider.GetTheatersAsync(cancellationToken));
        var showings = await provider.GetShowingsAsync(from.Value, to.Value, cancellationToken);

        return showings
            .Select(s => new ShowingSummary(
                s.Id,
                s.TheaterId,
                names.Theaters[s.TheaterId],
                s.AuditoriumId,
                names.Auditoriums[s.AuditoriumId],
                s.MovieTitle,
                s.Rating,
                s.StartsAt,
                s.Seats.Count(seat => seat.Status == SeatStatus.Open),
                s.Seats.Count))
            .ToList();
    }

    /// <summary>
    /// Showings from <paramref name="from"/> through <paramref name="to"/> where the party can sit together,
    /// best match for the saved preferences first, each with the seats to book. Optionally only those near a
    /// point or at one theater, and starting within a time window.
    /// </summary>
    /// <response code="400">A date is missing, or a value is malformed or breaks a rule.</response>
    [HttpGet("ranked")]
    [ProducesResponseType<IReadOnlyList<RankedShowing>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<RankedShowing>>> GetRanked(
        [FromQuery, Required] DateOnly? from,
        [FromQuery, Required] DateOnly? to,
        [FromQuery] ShowingFilter filter,
        // Taken per action, not in the constructor, so the plain list never opens a database connection.
        [FromServices] SeatFinderDbContext db,
        [FromServices] ShowingRanker ranker,
        CancellationToken cancellationToken)
    {
        var theaters = await provider.GetTheatersAsync(cancellationToken);

        // Both checks run before answering, so one response lists every problem.
        var rangeIsValid = IsValidRange(from!.Value, to!.Value);
        var filterIsValid = IsValidFilter(filter, theaters);
        if (!rangeIsValid || !filterIsValid)
        {
            return ValidationProblem(ModelState);
        }

        var preference = await db.SeatPreferences.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == SeatPreference.SingletonId, cancellationToken)
            ?? SeatPreference.CreateDefault();

        var names = NamesOf(theaters);
        var distances = DistancesFrom(filter, theaters);
        var radiusMiles = filter.RadiusMiles ?? preference.SearchRadiusMiles;
        var showings = await provider.GetShowingsAsync(from.Value, to.Value, cancellationToken);

        var matching = showings
            .Where(s => filter.TheaterId is null || s.TheaterId == filter.TheaterId)
            .Where(s => distances is null || distances[s.TheaterId] <= radiusMiles)
            .Where(s => StartsWithin(s, filter));

        return ranker.Rank(matching, preference)
            .Select(m => new RankedShowing(
                m.Showing.Id,
                m.Showing.TheaterId,
                names.Theaters[m.Showing.TheaterId],
                m.Showing.AuditoriumId,
                names.Auditoriums[m.Showing.AuditoriumId],
                m.Showing.MovieTitle,
                m.Showing.Rating,
                m.Showing.StartsAt,
                m.Showing.Seats.Count(seat => seat.Status == SeatStatus.Open),
                m.Showing.Seats.Count,
                // Rounded only for display; the ranking above used the exact score.
                Math.Round(m.Score, 1),
                new BestSeats(m.BestBlock.Row, m.BestBlock.Seats.Select(seat => seat.Number).ToList()),
                distances is null ? null : Math.Round(distances[m.Showing.TheaterId], 1)))
            .ToList();
    }

    private bool IsValidRange(DateOnly from, DateOnly to)
    {
        // "Today" in the theaters' time zone, not the server's.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), provider.TimeZone).DateTime);
        return AddErrors(DateRangeRules.Validate(from, to, today));
    }

    private bool IsValidFilter(ShowingFilter filter, IReadOnlyList<Theater> theaters) =>
        AddErrors(ShowingFilterRules.Validate(filter, theaters));

    // Adds any rule breaks to ModelState, so the caller's ValidationProblem has the same shape as the
    // automatic 400s and the front end handles one format. Returns true when there were none.
    private bool AddErrors(Dictionary<string, string[]> errors)
    {
        foreach (var (field, messages) in errors)
        {
            foreach (var message in messages)
            {
                ModelState.AddModelError(field, message);
            }
        }
        return errors.Count == 0;
    }

    // Miles from the searched point to each theater, by theater id, or null when no point was given.
    // Worked out once per theater rather than once per showing.
    private static Dictionary<int, double>? DistancesFrom(ShowingFilter filter, IReadOnlyList<Theater> theaters) =>
        filter is { Lat: double lat, Lng: double lng }
            ? theaters.ToDictionary(t => t.Id, t => DistanceService.MilesBetween(lat, lng, t.Latitude, t.Longitude))
            : null;

    // Compares the time on the theater's clock, whatever offset the provider reports the start in.
    private bool StartsWithin(Showing showing, ShowingFilter filter)
    {
        var startsAt = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(showing.StartsAt, provider.TimeZone).DateTime);
        return (filter.StartsAfter is null || startsAt >= filter.StartsAfter)
            && (filter.StartsBefore is null || startsAt <= filter.StartsBefore);
    }

    private static (Dictionary<int, string> Theaters, Dictionary<int, string> Auditoriums) NamesOf(
        IReadOnlyList<Theater> theaters) => (
            theaters.ToDictionary(t => t.Id, t => t.Name),
            theaters.SelectMany(t => t.Auditoriums).ToDictionary(a => a.Id, a => a.Name));
}
