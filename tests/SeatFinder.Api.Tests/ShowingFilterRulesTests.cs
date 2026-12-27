using SeatFinder.Api.Contracts;
using SeatFinder.Api.Models;
using SeatFinder.Api.Validation;

namespace SeatFinder.Api.Tests;

public class ShowingFilterRulesTests
{
    private static readonly IReadOnlyList<Theater> Theaters = [new(1, "Downtown", "1 Main St", 36.15, -86.78, [])];

    private static void AssertOnlyError(string field, ShowingFilter filter) =>
        Assert.Equal([field], ShowingFilterRules.Validate(filter, Theaters).Keys);

    private static void AssertValid(ShowingFilter filter) =>
        Assert.Empty(ShowingFilterRules.Validate(filter, Theaters));

    [Fact]
    public void EmptyFilter_IsValid() => AssertValid(new());

    [Theory]
    [InlineData(-90, -180, 1)]
    [InlineData(90, 180, 50)]
    [InlineData(36.16, -86.78, null)] // the saved radius fills in
    public void Location_AtTheLimits_IsValid(double lat, double lng, int? radius) =>
        AssertValid(new() { Lat = lat, Lng = lng, RadiusMiles = radius });

    [Theory]
    [InlineData(-90.1)]
    [InlineData(90.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void LatOutOfRange_IsRejected(double lat) => AssertOnlyError("lat", new() { Lat = lat, Lng = 0 });

    [Theory]
    [InlineData(-180.1)]
    [InlineData(180.1)]
    [InlineData(double.NaN)]
    public void LngOutOfRange_IsRejected(double lng) => AssertOnlyError("lng", new() { Lat = 0, Lng = lng });

    [Fact]
    public void LatWithoutLng_IsRejectedOnLng() => AssertOnlyError("lng", new() { Lat = 36 });

    [Fact]
    public void LngWithoutLat_IsRejectedOnLat() => AssertOnlyError("lat", new() { Lng = -86 });

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void RadiusOutOfRange_IsRejected(int radius) =>
        AssertOnlyError("radiusMiles", new() { Lat = 36, Lng = -86, RadiusMiles = radius });

    [Fact]
    public void RadiusWithoutLocation_IsRejected() => AssertOnlyError("radiusMiles", new() { RadiusMiles = 10 });

    [Fact]
    public void KnownTheater_IsValid() => AssertValid(new() { TheaterId = 1 });

    [Fact]
    public void UnknownTheater_IsRejected() => AssertOnlyError("theaterId", new() { TheaterId = 99 });

    [Fact]
    public void LocationAndTheater_IsRejected() =>
        AssertOnlyError("theaterId", new() { Lat = 36, Lng = -86, TheaterId = 1 });

    [Theory]
    [InlineData("18:00", null)]
    [InlineData(null, "21:00")]
    [InlineData("18:00", "21:00")]
    [InlineData("18:00", "18:00")]
    public void TimeWindow_InOrderOrHalfOpen_IsValid(string? after, string? before) =>
        AssertValid(new() { StartsAfter = Time(after), StartsBefore = Time(before) });

    [Fact]
    public void TimeWindow_Backwards_IsRejected() =>
        AssertOnlyError("startsBefore", new() { StartsAfter = new(21, 0), StartsBefore = new(18, 0) });

    private static TimeOnly? Time(string? value) => value is null ? null : TimeOnly.Parse(value);
}
