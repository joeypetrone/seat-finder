using Microsoft.AspNetCore.Mvc;

namespace SeatFinder.Api.Contracts;

/// <summary>
/// The optional query parameters that narrow a ranked search: near a point, or at one theater, and
/// between two times of day. Anything left out doesn't filter. The rules live in
/// <see cref="Validation.ShowingFilterRules"/> rather than in attributes, so a caller that isn't a
/// web request can check a filter the same way.
/// </summary>
public record ShowingFilter
{
    [FromQuery(Name = "lat")] public double? Lat { get; init; }
    [FromQuery(Name = "lng")] public double? Lng { get; init; }

    /// <summary>How far from the point to look. Left out, the saved search radius is used.</summary>
    [FromQuery(Name = "radiusMiles")] public int? RadiusMiles { get; init; }

    [FromQuery(Name = "theaterId")] public int? TheaterId { get; init; }

    /// <summary>Earliest start, HH:mm in the theaters' time zone, inclusive.</summary>
    [FromQuery(Name = "startsAfter")] public TimeOnly? StartsAfter { get; init; }

    /// <summary>Latest start, HH:mm in the theaters' time zone, inclusive.</summary>
    [FromQuery(Name = "startsBefore")] public TimeOnly? StartsBefore { get; init; }
}
