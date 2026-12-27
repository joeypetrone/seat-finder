using Microsoft.AspNetCore.Mvc;
using SeatFinder.Api.Contracts;
using SeatFinder.Api.Models;
using SeatFinder.Api.Providers;

namespace SeatFinder.Api.Controllers;

[ApiController]
[Route("theaters")]
public class TheatersController(IShowtimeProvider provider) : ControllerBase
{
    /// <summary>Every theater, with the layout of its auditoriums. Takes no input, so there is nothing to validate.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TheaterSummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TheaterSummary>>> Get(CancellationToken cancellationToken)
    {
        var theaters = await provider.GetTheatersAsync(cancellationToken);

        return theaters
            .Select(t => new TheaterSummary(t.Id, t.Name, t.Address, t.Auditoriums.Select(ToLayout).ToList()))
            .ToList();
    }

    private static AuditoriumLayout ToLayout(Auditorium auditorium)
    {
        // Front to back: "B" before "M", and a longer label like "AA" behind all single letters.
        var rows = auditorium.Seats
            .GroupBy(s => s.Row)
            .OrderBy(row => row.Key.Length).ThenBy(row => row.Key, StringComparer.Ordinal)
            .ToList();

        // The widest row stands for the room, so a map drawn from it has a place for every seat.
        var widest = rows.MaxBy(row => row.Count())?.OrderBy(s => s.Number).ToList() ?? [];

        // Two aisle seats side by side have the walkway between them.
        var aislesAfter = widest.Zip(widest.Skip(1))
            .Where(pair => pair.First.IsAisle && pair.Second.IsAisle)
            .Select(pair => pair.First.Number)
            .ToList();

        return new AuditoriumLayout(
            auditorium.Id, auditorium.Name, rows.Select(row => row.Key).ToList(), widest.Count, aislesAfter);
    }
}
