namespace SeatFinder.Api.Contracts;

/// <summary>
/// One showing as the ranked endpoint returns it: the same fields as <see cref="ShowingSummary"/>,
/// plus how well the best open seats match the saved preferences and which seats those are.
/// </summary>
public record RankedShowing(
    int Id,
    int TheaterId,
    string TheaterName,
    int AuditoriumId,
    string AuditoriumName,
    string MovieTitle,
    string? Rating,
    DateTimeOffset StartsAt,
    int OpenSeats,
    int TotalSeats,
    double Score,
    BestSeats BestSeats,
    // Null unless the search gave a point to measure from.
    double? DistanceMiles
);

/// <summary>The seats to book: one row, seat numbers left to right.</summary>
public record BestSeats(
    string Row,
    IReadOnlyList<int> SeatNumbers
);
