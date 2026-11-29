using SeatFinder.Api.Models;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace SeatFinder.Api.Search;

/// <summary>
/// Finds where a party can sit together in one row.
/// </summary>
public static class ContiguousSeatSearch
{
    /// <summary>
    /// Every block of <paramref name="partySize"/> open seats side by side with no aisle between
    /// them, left to right. Blocks overlap: four open seats give three blocks for a party of two.
    /// </summary>
    /// <param name="rowSeats">The seats of one row, in any order.</param>
    /// <param name="partySize">How many seats the party needs together; at least 1.</param>
    public static IReadOnlyList<SeatBlock> FindBlocks(IReadOnlyList<ShowingSeat> rowSeats, int partySize)
    {
        if (partySize < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(partySize), "Party size must be at least 1.");
        }

        if (rowSeats.Count == 0)
        {
            return [];
        }

        if (rowSeats.Select(s => s.Seat.Row).Distinct().Count() > 1)
        {
            throw new ArgumentException("All seats must be from the same row.", nameof(rowSeats));
        }

        var sortedSeats = rowSeats.OrderBy(s => s.Seat.Number).ToList();

        var row = sortedSeats.First().Seat.Row;
        var run = new List<Seat>();
        var blocks = new List<SeatBlock>();
        Seat? previous = null;

        foreach (var seat in sortedSeats)
        {
            // Seat numbers run straight across aisles, so an aisle shows up as two aisle seats side by side.
            if (previous is not null && previous.IsAisle && seat.Seat.IsAisle)
            {
                run.Clear();
            }
            if (seat.Status == SeatStatus.Taken)
            {
                run.Clear();
            }
            else
            {
                run.Add(seat.Seat);
            }
            if (run.Count >= partySize)
            {
                var blockSeats = run.GetRange(run.Count - partySize, partySize);
                blocks.Add(new SeatBlock(row, blockSeats));
            }
            previous = seat.Seat;
        }

        return blocks;
    }
}
