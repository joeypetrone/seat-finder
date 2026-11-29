using SeatFinder.Api.Models;
using SeatFinder.Api.Search;

namespace SeatFinder.Api.Tests;

public class ContiguousSeatSearchTests
{
    // Draws a row the way the mock provider builds one: "o" open, "x" taken, "|" an aisle.
    // Seats are numbered 1, 2, 3... straight across the aisles, and the seats on each side of an
    // aisle (and at the walls) are aisle seats, so the numbers alone don't show where aisles are.
    private static List<ShowingSeat> Row(string layout, string row = "F")
    {
        var sections = layout.Split('|');
        // The search spots an aisle as two aisle seats in a row, which needs sections of 3 or more.
        Assert.All(sections, s => Assert.True(s.Length >= 3, $"Section '{s}' is too narrow for a real layout."));

        var seats = new List<ShowingSeat>();
        var number = 1;
        foreach (var section in sections)
        {
            for (var i = 0; i < section.Length; i++, number++)
            {
                var isAisle = i == 0 || i == section.Length - 1;
                var status = section[i] == 'x' ? SeatStatus.Taken : SeatStatus.Open;
                seats.Add(new ShowingSeat(new Seat(row, number, isAisle, IsAccessible: false), status));
            }
        }
        return seats;
    }

    // "1-2-3" per block, so a failure message shows exactly which seats came back.
    private static string[] Numbers(IReadOnlyList<SeatBlock> blocks) =>
        blocks.Select(b => string.Join("-", b.Seats.Select(s => s.Number))).ToArray();

    [Fact]
    public void FullHouse_HasNoBlocks()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("xxx|xxxxxx|xxx"), partySize: 2);

        Assert.Empty(blocks);
    }

    [Fact]
    public void EmptyRow_HasNoBlocks()
    {
        Assert.Empty(ContiguousSeatSearch.FindBlocks([], partySize: 2));
    }

    [Fact]
    public void PartyOfOne_GetsEveryOpenSeat()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("oxo|oxxxxo|xoo"), partySize: 1);

        Assert.Equal(["1", "3", "4", "9", "11", "12"], Numbers(blocks));
    }

    [Fact]
    public void PartyLargerThanAnyGap_HasNoBlocks()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("oox|oooxoo|xoo"), partySize: 4);

        Assert.Empty(blocks);
    }

    [Fact]
    public void PartyLargerThanTheRow_HasNoBlocks()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("ooooo"), partySize: 6);

        Assert.Empty(blocks);
    }

    [Fact]
    public void ExactFit_IsOneBlock()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("xooox"), partySize: 3);

        Assert.Equal(["2-3-4"], Numbers(blocks));
    }

    [Fact]
    public void BlocksAtBothEndsOfTheRow_AreFound()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("oooxxxooo"), partySize: 3);

        Assert.Equal(["1-2-3", "7-8-9"], Numbers(blocks));
    }

    [Fact]
    public void LongerGap_GivesOverlappingBlocks()
    {
        // Every starting seat is a different choice for the scorer, so all of them come back.
        var blocks = ContiguousSeatSearch.FindBlocks(Row("ooooo"), partySize: 2);

        Assert.Equal(["1-2", "2-3", "3-4", "4-5"], Numbers(blocks));
    }

    [Fact]
    public void Aisle_SplitsARunOfOpenSeats()
    {
        // Six open seats in a row by number, but an aisle runs between 3 and 4.
        var blocks = ContiguousSeatSearch.FindBlocks(Row("ooo|ooo"), partySize: 4);

        Assert.Empty(blocks);
    }

    [Fact]
    public void Aisle_BlocksStopAtTheAisle()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("ooo|ooo"), partySize: 2);

        Assert.Equal(["1-2", "2-3", "4-5", "5-6"], Numbers(blocks));
    }

    [Fact]
    public void LargeRoomRow_FindsEveryBlockForAPartyOfThree()
    {
        // A large room's row: sections of 4, 12 and 4 seats.
        var blocks = ContiguousSeatSearch.FindBlocks(Row("ooxo|ooxxooooxooo|oooo"), partySize: 3);

        Assert.Equal(["9-10-11", "10-11-12", "14-15-16", "17-18-19", "18-19-20"], Numbers(blocks));
    }

    [Fact]
    public void SeatsInAnyOrder_GiveTheSameBlocks()
    {
        var seats = Row("ooo|oxoooo|ooo");
        var shuffled = seats.OrderBy(s => (s.Seat.Number * 7) % seats.Count).ToList();

        Assert.Equal(
            Numbers(ContiguousSeatSearch.FindBlocks(seats, partySize: 2)),
            Numbers(ContiguousSeatSearch.FindBlocks(shuffled, partySize: 2)));
    }

    [Fact]
    public void Blocks_CarryTheRowLabel()
    {
        var blocks = ContiguousSeatSearch.FindBlocks(Row("ooo", row: "K"), partySize: 3);

        Assert.Equal("K", Assert.Single(blocks).Row);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PartySizeBelowOne_Throws(int partySize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ContiguousSeatSearch.FindBlocks(Row("ooo"), partySize));
    }

    [Fact]
    public void SeatsFromMoreThanOneRow_Throw()
    {
        var seats = Row("ooo", row: "A").Concat(Row("ooo", row: "B")).ToList();

        Assert.Throws<ArgumentException>(() => ContiguousSeatSearch.FindBlocks(seats, partySize: 2));
    }
}
