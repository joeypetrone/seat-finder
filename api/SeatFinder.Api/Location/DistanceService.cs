namespace SeatFinder.Api.Location;

/// <summary>Straight-line distance between two points on Earth, with no map service involved.</summary>
public static class DistanceService
{
    private const double EarthRadiusMiles = 3958.8;

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

    /// <summary>Miles between two points given in degrees, using the haversine formula.</summary>
    public static double MilesBetween(double fromLat, double fromLng, double toLat, double toLng)
    {
        var fromLatRad = ToRadians(fromLat);
        var toLatRad = ToRadians(toLat);
        var deltaLatRad = toLatRad - fromLatRad;
        var deltaLngRad = ToRadians(toLng) - ToRadians(fromLng);
        var a = Math.Sin(deltaLatRad / 2) * Math.Sin(deltaLatRad / 2)
            + Math.Cos(fromLatRad) * Math.Cos(toLatRad) * Math.Sin(deltaLngRad / 2) * Math.Sin(deltaLngRad / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusMiles * c;
    }
}
