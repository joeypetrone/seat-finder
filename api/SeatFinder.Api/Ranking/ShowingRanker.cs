using SeatFinder.Api.Data;
using SeatFinder.Api.Models;
using SeatFinder.Api.Scoring;
using SeatFinder.Api.Search;

namespace SeatFinder.Api.Ranking;

/// <summary>A showing together with the best block the party can get in it.</summary>
public record ShowingMatch(Showing Showing, SeatBlock BestBlock, double Score);

/// <summary>
/// Ranks showings by the best seats a party can get together. Only joins the seat search and the
/// scorer; neither knows about whole showings, so each stays small and tested on its own.
/// </summary>
public class ShowingRanker(SeatScoringService scorer)
{
    /// <summary>
    /// Showings where the party fits together, best score first. Equal scores go to the earlier
    /// showing, then the lower id, so the order never depends on how the provider listed them.
    /// </summary>
    public IReadOnlyList<ShowingMatch> Rank(IEnumerable<Showing> showings, SeatPreference preference) =>
        showings
            .Select(showing => BestMatch(showing, preference))
            .OfType<ShowingMatch>() // drops the nulls: showings with no room for the party
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Showing.StartsAt)
            .ThenBy(match => match.Showing.Id)
            .ToList();

    /// <summary>The highest-scoring block in one showing, or null when the party can't sit together.</summary>
    public ShowingMatch? BestMatch(Showing showing, SeatPreference preference)
    {
        ShowingMatch? best = null;

        foreach (var row in showing.Seats.GroupBy(s => s.Seat.Row))
        {
            foreach (var block in ContiguousSeatSearch.FindBlocks(row.ToList(), preference.PartySize))
            {
                var score = scorer.Score(block, preference);
                // Strictly greater, so a tie keeps the block found first and the answer is repeatable.
                if (best is null || score > best.Score)
                {
                    best = new ShowingMatch(showing, block, score);
                }
            }
        }

        return best;
    }
}
