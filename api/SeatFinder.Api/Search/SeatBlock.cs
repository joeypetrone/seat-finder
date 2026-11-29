using SeatFinder.Api.Models;

namespace SeatFinder.Api.Search;

/// <summary>
/// Open seats side by side in one row, with no aisle between them. Seats run left to right.
/// </summary>
public record SeatBlock(
    string Row,
    IReadOnlyList<Seat> Seats
);
