using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SeatFinder.Api.Contracts;
using SeatFinder.Api.Data;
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

        var names = await LoadNamesAsync(cancellationToken);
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
    /// best match for the saved preferences first, each with the seats to book.
    /// </summary>
    /// <response code="400">A date is missing or malformed, or the range breaks a rule.</response>
    [HttpGet("ranked")]
    [ProducesResponseType<IReadOnlyList<RankedShowing>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<RankedShowing>>> GetRanked(
        [FromQuery, Required] DateOnly? from,
        [FromQuery, Required] DateOnly? to,
        // Taken per action, not in the constructor, so the plain list never opens a database connection.
        [FromServices] SeatFinderDbContext db,
        [FromServices] ShowingRanker ranker,
        CancellationToken cancellationToken)
    {
        if (!IsValidRange(from!.Value, to!.Value))
        {
            return ValidationProblem(ModelState);
        }

        var preference = await db.SeatPreferences.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == SeatPreference.SingletonId, cancellationToken)
            ?? SeatPreference.CreateDefault();

        var names = await LoadNamesAsync(cancellationToken);
        var showings = await provider.GetShowingsAsync(from.Value, to.Value, cancellationToken);

        return ranker.Rank(showings, preference)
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
                new BestSeats(m.BestBlock.Row, m.BestBlock.Seats.Select(seat => seat.Number).ToList())))
            .ToList();
    }

    // Adds any rule breaks to ModelState, so the caller's ValidationProblem has the same shape as the
    // automatic 400s and the front end handles one format.
    private bool IsValidRange(DateOnly from, DateOnly to)
    {
        // "Today" in the theaters' time zone, not the server's.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), provider.TimeZone).DateTime);
        foreach (var (field, messages) in DateRangeRules.Validate(from, to, today))
        {
            foreach (var message in messages)
            {
                ModelState.AddModelError(field, message);
            }
        }
        return ModelState.IsValid;
    }

    private async Task<(Dictionary<int, string> Theaters, Dictionary<int, string> Auditoriums)> LoadNamesAsync(
        CancellationToken cancellationToken)
    {
        var theaters = await provider.GetTheatersAsync(cancellationToken);
        return (
            theaters.ToDictionary(t => t.Id, t => t.Name),
            theaters.SelectMany(t => t.Auditoriums).ToDictionary(a => a.Id, a => a.Name));
    }
}
