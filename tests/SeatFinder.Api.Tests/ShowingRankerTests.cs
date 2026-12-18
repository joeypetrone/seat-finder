using Microsoft.Extensions.Options;
using SeatFinder.Api.Data;
using SeatFinder.Api.Models;
using SeatFinder.Api.Ranking;
using SeatFinder.Api.Scoring;

namespace SeatFinder.Api.Tests;

public class ShowingRankerTests
{
    private const int Precision = 6;

    private static readonly DateTimeOffset Evening = new(2026, 12, 18, 19, 0, 0, TimeSpan.FromHours(-6));

    // Same falloffs as appsettings.json, spelled out so a config change doesn't move these tests.
    private static readonly ShowingRanker Ranker =
        new(new SeatScoringService(Options.Create(new ScoringOptions { RowFalloff = 4, SeatFalloff = 6 })));

    // Default zone: rows E–H, seats 7–14.
    private static SeatPreference Preference(int partySize = 2)
    {
        var preference = SeatPreference.CreateDefault();
        preference.PartySize = partySize;
        return preference;
    }

    // Draws a showing from row maps like ("F", "XXXXXXXXXOOXXXXXXXXX"): O is open, X is taken,
    // seat 1 on the left. Rows not listed don't exist.
    private static Showing Showing(int id, DateTimeOffset startsAt, params (string Row, string Layout)[] rows) =>
        new(
            id,
            TheaterId: 1,
            AuditoriumId: 1,
            MovieTitle: "Test Movie",
            Rating: "PG",
            startsAt,
            rows.SelectMany(r => r.Layout.Select((mark, i) => new ShowingSeat(
                    new Seat(r.Row, i + 1, IsAisle: false, IsAccessible: false),
                    mark == 'O' ? SeatStatus.Open : SeatStatus.Taken)))
                .ToList());

    private const string AllOpen = "OOOOOOOOOOOOOOOOOOOO";
    private const string FullHouse = "XXXXXXXXXXXXXXXXXXXX";
    private const string OnlySeats10And11 = "XXXXXXXXXOOXXXXXXXXX";

    [Fact]
    public void BestMatch_PicksTheBestBlockAcrossRows()
    {
        // Row A is wide open but four rows in front of the zone; F has just two seats, right in it.
        var showing = Showing(1, Evening, ("A", AllOpen), ("F", OnlySeats10And11));

        var match = Ranker.BestMatch(showing, Preference());

        Assert.NotNull(match);
        Assert.Equal("F", match.BestBlock.Row);
        Assert.Equal([10, 11], match.BestBlock.Seats.Select(s => s.Number));
        Assert.Equal(100, match.Score, Precision);
    }

    [Fact]
    public void BestMatch_PartyCannotSitTogether_ReturnsNull()
    {
        var showing = Showing(1, Evening, ("F", "OXOXOXOXOXOXOXOXOXOX"));

        Assert.Null(Ranker.BestMatch(showing, Preference(partySize: 2)));
    }

    [Fact]
    public void BestMatch_BlockMatchesPartySize()
    {
        var showing = Showing(1, Evening, ("F", AllOpen));

        var match = Ranker.BestMatch(showing, Preference(partySize: 3));

        Assert.NotNull(match);
        Assert.Equal(3, match.BestBlock.Seats.Count);
    }

    [Fact]
    public void Rank_BestScoreFirst()
    {
        var early = Showing(1, Evening, ("A", AllOpen));               // only far seats: scores 0
        var later = Showing(2, Evening.AddHours(3), ("F", AllOpen));   // seats in the zone: scores 100

        var ranked = Ranker.Rank([early, later], Preference());

        Assert.Equal([2, 1], ranked.Select(m => m.Showing.Id));
    }

    [Fact]
    public void Rank_EqualScores_EarlierShowingFirst()
    {
        var late = Showing(1, Evening.AddHours(3), ("F", AllOpen));
        var early = Showing(2, Evening, ("F", AllOpen));

        var ranked = Ranker.Rank([late, early], Preference());

        Assert.Equal([2, 1], ranked.Select(m => m.Showing.Id));
    }

    [Fact]
    public void Rank_LeavesOutShowingsWithNoRoomForTheParty()
    {
        var soldOut = Showing(1, Evening, ("F", FullHouse));
        var open = Showing(2, Evening, ("F", AllOpen));

        var ranked = Ranker.Rank([soldOut, open], Preference());

        Assert.Equal([2], ranked.Select(m => m.Showing.Id));
    }

    [Fact]
    public void Rank_NoShowings_ReturnsEmpty()
    {
        Assert.Empty(Ranker.Rank([], Preference()));
    }
}
