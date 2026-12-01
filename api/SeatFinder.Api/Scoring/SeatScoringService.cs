using Microsoft.Extensions.Options;
using SeatFinder.Api.Data;
using SeatFinder.Api.Search;

namespace SeatFinder.Api.Scoring;

/// <summary>
/// Scores how well a block of seats matches the preferred zone, from 0 (too far away) to 100 (every
/// seat inside the zone). Seats outside the zone fade with their distance from it in any direction.
/// Pure arithmetic: the same block, preferences and options always give the same score.
/// </summary>
public class SeatScoringService(IOptions<ScoringOptions> options)
{
    private readonly ScoringOptions _options = options.Value;

    /// <summary>Scores one block against the preferred zone.</summary>
    /// <param name="block">Seats side by side in one row, from <see cref="ContiguousSeatSearch"/>.</param>
    /// <param name="preference">The saved preferences; their rows and seat range make the zone.</param>
    /// <returns>A score from 0 to 100; higher is better.</returns>
    public double Score(SeatBlock block, SeatPreference preference)
    {
        if (block.Seats.Count == 0)
            throw new ArgumentException("Block has no seats.", nameof(block));

        var preferredRowFrom = RowIndex(preference.PreferredRowFrom);
        var preferredRowTo = RowIndex(preference.PreferredRowTo);
        var centerSeatFrom = preference.CenterSeatFrom;
        var centerSeatTo = preference.CenterSeatTo;
        var blockRow = RowIndex(block.Row);
        var rowsAway = Away(blockRow, preferredRowFrom, preferredRowTo);
        var rowPart = rowsAway / (double)_options.RowFalloff;

        return block.Seats.Average(seat =>
        {
            var seatsAway = Away(seat.Number, centerSeatFrom, centerSeatTo);
            var seatPart = seatsAway / (double)_options.SeatFalloff;
            var distance = Math.Sqrt(rowPart * rowPart + seatPart * seatPart);
            return Math.Max(0, 1 - distance);
        }) * 100;
    }

    // Rows are lettered from the screen back, so "A" is 0, "B" is 1, and so on. Every auditorium uses
    // single letters today, and preference validation only accepts rows that exist.
    private static int RowIndex(string row) =>
        row.Length == 1 && char.IsAsciiLetterUpper(row[0])
            ? row[0] - 'A'
            : throw new ArgumentException($"Row '{row}' isn't a single letter A–Z.", nameof(row));

    // How far a value sits outside from..to, in either direction; 0 when it's inside.
    private static int Away(int value, int from, int to) =>
        Math.Max(0, Math.Max(from - value, value - to));
}
