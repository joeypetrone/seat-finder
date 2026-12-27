using SeatFinder.Api.Contracts;
using SeatFinder.Api.Models;

namespace SeatFinder.Api.Validation;

/// <summary>Rules for the optional location and time filters on a ranked search.</summary>
public static class ShowingFilterRules
{
    public const int MinRadiusMiles = 1;
    public const int MaxRadiusMiles = 50;

    /// <returns>Errors keyed by the query parameter they belong to; empty when the filter is valid.</returns>
    public static Dictionary<string, string[]> Validate(ShowingFilter filter, IReadOnlyList<Theater> theaters)
    {
        var errors = new Dictionary<string, string[]>();

        // "is not (in range)" rather than "< min or > max": NaN parses as a double and fails every
        // comparison, so the second form would let it through.
        if (filter.Lat is double lat && lat is not (>= -90 and <= 90))
        {
            errors["lat"] = ["'lat' must be between -90 and 90."];
        }
        else if (filter.Lat is null && filter.Lng is not null)
        {
            errors["lat"] = ["'lat' is required when 'lng' is given."];
        }

        if (filter.Lng is double lng && lng is not (>= -180 and <= 180))
        {
            errors["lng"] = ["'lng' must be between -180 and 180."];
        }
        else if (filter.Lng is null && filter.Lat is not null)
        {
            errors["lng"] = ["'lng' is required when 'lat' is given."];
        }

        var hasLocation = filter.Lat is not null || filter.Lng is not null;

        if (filter.RadiusMiles is < MinRadiusMiles or > MaxRadiusMiles)
        {
            errors["radiusMiles"] = [$"'radiusMiles' must be between {MinRadiusMiles} and {MaxRadiusMiles}."];
        }
        else if (filter.RadiusMiles is not null && !hasLocation)
        {
            // Ignoring it would look like the radius had been applied.
            errors["radiusMiles"] = ["'radiusMiles' needs 'lat' and 'lng'."];
        }

        if (filter.TheaterId is int theaterId)
        {
            if (hasLocation)
            {
                errors["theaterId"] = ["Search by location or by theater, not both."];
            }
            else if (theaters.All(t => t.Id != theaterId))
            {
                errors["theaterId"] = [$"Theater {theaterId} doesn't exist."];
            }
        }

        if (filter.StartsAfter > filter.StartsBefore)
        {
            errors["startsBefore"] = ["'startsBefore' must be the same as 'startsAfter' or later."];
        }

        return errors;
    }
}
