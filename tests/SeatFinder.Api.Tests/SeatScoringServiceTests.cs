using Microsoft.Extensions.Options;
using SeatFinder.Api.Data;
using SeatFinder.Api.Models;
using SeatFinder.Api.Scoring;
using SeatFinder.Api.Search;

namespace SeatFinder.Api.Tests;

public class SeatScoringServiceTests
{
    // Scores with fractions (83.33...) are compared to this many decimal places.
    private const int Precision = 6;

    private static SeatBlock Block(string row, params int[] numbers) =>
        new(row, numbers.Select(n => new Seat(row, n, IsAisle: false, IsAccessible: false)).ToList());

    // The default zone is rows E–H, seats 7–14.
    private static SeatPreference Zone(string rowFrom = "E", string rowTo = "H", int seatFrom = 7, int seatTo = 14)
    {
        var preference = SeatPreference.CreateDefault();
        preference.PreferredRowFrom = rowFrom;
        preference.PreferredRowTo = rowTo;
        preference.CenterSeatFrom = seatFrom;
        preference.CenterSeatTo = seatTo;
        return preference;
    }

    // The same values as appsettings.json, spelled out so a config change doesn't silently move these tests.
    private static SeatScoringService Service(int rowFalloff = 4, int seatFalloff = 6) =>
        new(Options.Create(new ScoringOptions { RowFalloff = rowFalloff, SeatFalloff = seatFalloff }));

    [Fact]
    public void BlockInsideTheZone_Scores100()
    {
        var score = Service().Score(Block("F", 10, 11), Zone());

        Assert.Equal(100, score, Precision);
    }

    [Fact]
    public void ZoneEdges_CountAsInside()
    {
        var service = Service();

        Assert.Equal(100, service.Score(Block("E", 7, 8), Zone()), Precision);
        Assert.Equal(100, service.Score(Block("H", 13, 14), Zone()), Precision);
    }

    [Fact]
    public void ZoneCanBeAnywhere_NotJustTheMiddle()
    {
        var frontLeft = Zone(rowFrom: "A", rowTo: "B", seatFrom: 1, seatTo: 4);

        Assert.Equal(100, Service().Score(Block("A", 1, 2), frontLeft), Precision);
        Assert.Equal(0, Service().Score(Block("F", 10, 11), frontLeft), Precision);
    }

    [Fact]
    public void TwoRowsBehindTheZone_ScoresHalf()
    {
        // Row J is two rows past H: 2 / 4 = 0.5 of the way to 0.
        var score = Service().Score(Block("J", 10, 11), Zone());

        Assert.Equal(50, score, Precision);
    }

    [Fact]
    public void RowsInFrontOfTheZone_FadeTheSameWay()
    {
        // Row C is two rows in front of E.
        var score = Service().Score(Block("C", 10, 11), Zone());

        Assert.Equal(50, score, Precision);
    }

    [Fact]
    public void SingleSeatBesideTheZone_FadesBySeatFalloff()
    {
        // Seat 6 is one seat left of 7: 1 / 6 of the way to 0.
        var score = Service().Score(Block("F", 6), Zone());

        Assert.Equal(100.0 * 5 / 6, score, Precision);
    }

    [Fact]
    public void BlockPartlyOutsideTheZone_AveragesItsSeats()
    {
        // Seat 5 is two seats out (2/3), seat 6 is one seat out (5/6): average 0.75.
        var score = Service().Score(Block("F", 5, 6), Zone());

        Assert.Equal(75, score, Precision);
    }

    [Fact]
    public void DiagonalFromTheZone_IsFartherThanEitherStepAlone()
    {
        // J5 is two rows back and two seats left. Pythagoras: √(0.5² + (2/6)²) ≈ 0.60.
        var service = Service();
        var diagonal = service.Score(Block("J", 5), Zone());

        Assert.Equal((1 - Math.Sqrt(0.5 * 0.5 + (2 / 6.0) * (2 / 6.0))) * 100, diagonal, Precision);
        Assert.True(diagonal < service.Score(Block("J", 7), Zone()));   // two rows back only
        Assert.True(diagonal < service.Score(Block("F", 5), Zone()));   // two seats left only
    }

    [Theory]
    [InlineData("A", 10)]   // four rows in front: exactly the row falloff
    [InlineData("F", 1)]    // six seats left: exactly the seat falloff
    [InlineData("A", 1)]    // farther than both, still 0 and not negative
    public void AtOrBeyondTheFalloff_ScoresZero(string row, int seat)
    {
        var score = Service().Score(Block(row, seat), Zone());

        Assert.Equal(0, score, Precision);
    }

    [Fact]
    public void Falloffs_ChangeWhichBlockRanksHigher()
    {
        var backRowInTheMiddle = Block("J", 10, 11);   // two rows behind, centered
        var goodRowOffToTheSide = Block("F", 3, 4);    // in the rows, three and four seats left
        var zone = Zone();

        var forgivingSideways = Service(rowFalloff: 4, seatFalloff: 8);
        var forgivingRows = Service(rowFalloff: 8, seatFalloff: 4);

        Assert.True(forgivingSideways.Score(goodRowOffToTheSide, zone) > forgivingSideways.Score(backRowInTheMiddle, zone));
        Assert.True(forgivingRows.Score(backRowInTheMiddle, zone) > forgivingRows.Score(goodRowOffToTheSide, zone));
    }

    [Fact]
    public void EmptyBlock_Throws()
    {
        var empty = new SeatBlock("F", []);

        Assert.Throws<ArgumentException>(() => Service().Score(empty, Zone()));
    }
}
