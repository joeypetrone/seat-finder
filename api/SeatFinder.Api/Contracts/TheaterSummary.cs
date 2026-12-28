namespace SeatFinder.Api.Contracts;

/// <summary>One theater as GET /theaters returns it, with enough of each room's layout to draw its seat map.</summary>
public record TheaterSummary(
    int Id,
    string Name,
    string Address,
    IReadOnlyList<AuditoriumLayout> Auditoriums
);

/// <summary>
/// The shape of a room without listing every seat. <paramref name="Rows"/> run from the screen back, and
/// <paramref name="AislesAfter"/> holds the seat numbers with a walkway to their right.
/// </summary>
public record AuditoriumLayout(
    int Id,
    string Name,
    IReadOnlyList<string> Rows,
    int SeatsPerRow,
    IReadOnlyList<int> AislesAfter
);
