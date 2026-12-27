using SeatFinder.Api.Location;

namespace SeatFinder.Api.Tests;

public class DistanceServiceTests
{
    private static readonly (double Lat, double Lng) Nashville = (36.1627, -86.7816);
    private static readonly (double Lat, double Lng) Memphis = (35.1495, -90.0490);

    private static double Miles((double Lat, double Lng) from, (double Lat, double Lng) to) =>
        DistanceService.MilesBetween(from.Lat, from.Lng, to.Lat, to.Lng);

    [Fact]
    public void SamePoint_IsZero() => Assert.Equal(0, Miles(Nashville, Nashville), 6);

    [Fact]
    public void NashvilleToMemphis_MatchesThePublishedDistance() =>
        // Published city-center figure is 196 miles; the tolerance covers a different choice of "center".
        Assert.Equal(196, Miles(Nashville, Memphis), tolerance: 2.0);

    [Fact]
    public void Direction_DoesNotMatter() =>
        Assert.Equal(Miles(Nashville, Memphis), Miles(Memphis, Nashville), 6);

    [Fact]
    public void OneDegreeNorth_IsAbout69Miles() =>
        Assert.Equal(69.1, Miles((36, -86), (37, -86)), tolerance: 0.1);

    [Fact]
    public void OneDegreeEast_ShrinksTowardThePoles()
    {
        // Lines of longitude meet at the poles, so at 60° north a degree is half as wide as at the equator.
        Assert.Equal(69.1, Miles((0, 0), (0, 1)), tolerance: 0.1);
        Assert.Equal(34.5, Miles((60, 0), (60, 1)), tolerance: 0.1);
    }
}
