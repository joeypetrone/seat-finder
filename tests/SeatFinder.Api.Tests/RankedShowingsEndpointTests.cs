using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SeatFinder.Api.Contracts;
using SeatFinder.Api.Data;

namespace SeatFinder.Api.Tests;

public class RankedShowingsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    // Noon UTC on 2026-12-01 is 6 AM in Nashville, so "today" is 2026-12-01 there too.
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly WebApplicationFactory<Program> _factory;

    public RankedShowingsEndpointTests(WebApplicationFactory<Program> factory)
    {
        // Fixed clock so the dates stay valid on any day, and a fresh in-memory database per test
        // so a saved preference in one test doesn't change the ranking in another.
        var databaseName = Guid.NewGuid().ToString();
        _factory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
                services.RemoveAll<DbContextOptions<SeatFinderDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<SeatFinderDbContext>>();
                services.AddDbContext<SeatFinderDbContext>(options => options.UseInMemoryDatabase(databaseName));
            }));
    }

    [Fact]
    public async Task ValidRange_Returns200_BestScoreFirst()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/showings/ranked?from=2026-12-01&to=2026-12-02");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var ranked = await response.Content.ReadFromJsonAsync<List<RankedShowing>>();
        Assert.NotNull(ranked);
        Assert.NotEmpty(ranked);
        Assert.All(ranked, s =>
        {
            Assert.InRange(DateOnly.FromDateTime(s.StartsAt.DateTime), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2));
            Assert.InRange(s.Score, 0, 100);
            Assert.False(string.IsNullOrWhiteSpace(s.TheaterName));
        });
        Assert.Equal(ranked.Select(s => s.Score).OrderDescending(), ranked.Select(s => s.Score));
    }

    [Fact]
    public async Task NothingSaved_RanksWithTheDefaultPartySize()
    {
        var client = _factory.CreateClient();

        var ranked = await client.GetFromJsonAsync<List<RankedShowing>>("/showings/ranked?from=2026-12-01&to=2026-12-01");

        Assert.All(ranked!, s => Assert.Equal(SeatPreference.CreateDefault().PartySize, s.BestSeats.SeatNumbers.Count));
    }

    [Fact]
    public async Task UsesTheSavedPreferences()
    {
        var client = _factory.CreateClient();
        var saved = await client.PutAsJsonAsync("/preferences", new Dictionary<string, object?>
        {
            ["preferredRowFrom"] = "E",
            ["preferredRowTo"] = "J",
            ["centerSeatFrom"] = 7,
            ["centerSeatTo"] = 14,
            ["partySize"] = 4,
            ["searchRadiusMiles"] = 20,
            ["homeTheaterId"] = null,
        });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var ranked = await client.GetFromJsonAsync<List<RankedShowing>>("/showings/ranked?from=2026-12-01&to=2026-12-01");

        Assert.NotEmpty(ranked!);
        Assert.All(ranked!, s =>
        {
            // Four seats side by side: each number one more than the last.
            Assert.Equal(4, s.BestSeats.SeatNumbers.Count);
            Assert.Equal(Enumerable.Range(s.BestSeats.SeatNumbers[0], 4), s.BestSeats.SeatNumbers);
        });
    }

    [Theory]
    [InlineData("/showings/ranked?from=2026-12-05&to=2026-12-04", "to")]   // from after to
    [InlineData("/showings/ranked?from=2026-12-01&to=2026-12-15", "to")]   // 15 days
    [InlineData("/showings/ranked?from=2026-11-30&to=2026-12-02", "from")] // starts yesterday
    [InlineData("/showings/ranked?to=2026-12-02", "from")]                 // missing from
    [InlineData("/showings/ranked?from=2026-12-01", "to")]                 // missing to
    [InlineData("/showings/ranked?from=next-friday&to=2026-12-02", "from")] // not a date
    public async Task BadRange_Returns400NamingTheField(string url, string field)
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(problem.Errors.Keys, key => key.Equals(field, StringComparison.OrdinalIgnoreCase));
    }

    private const string OneDay = "/showings/ranked?from=2026-12-01&to=2026-12-01";

    // The Gulch theater's own coordinates: Brentwood is about 8 miles away, Hendersonville 14, Murfreesboro 29.
    private const string FromTheGulch = OneDay + "&lat=36.1516&lng=-86.7840";

    private async Task<List<RankedShowing>> GetRankedAsync(string url)
    {
        var ranked = await _factory.CreateClient().GetFromJsonAsync<List<RankedShowing>>(url);
        Assert.NotNull(ranked);
        Assert.NotEmpty(ranked);
        return ranked;
    }

    private static int[] TheaterIds(List<RankedShowing> ranked) =>
        ranked.Select(s => s.TheaterId).Distinct().Order().ToArray();

    [Fact]
    public async Task Location_KeepsTheatersWithinTheRadius_AndReportsTheDistance()
    {
        var ranked = await GetRankedAsync(FromTheGulch + "&radiusMiles=10");

        Assert.Equal([1, 2], TheaterIds(ranked));
        Assert.All(ranked, s => Assert.Equal(s.TheaterId == 1 ? 0 : 8.2, s.DistanceMiles!.Value, tolerance: 0.1));
    }

    [Fact]
    public async Task LocationWithoutRadius_UsesTheSavedRadius()
    {
        // Nothing saved, so the default 25 miles: far enough for Hendersonville, not Murfreesboro.
        var ranked = await GetRankedAsync(FromTheGulch);

        Assert.Equal([1, 2, 3], TheaterIds(ranked));
    }

    [Fact]
    public async Task TheaterId_KeepsOnlyThatTheater_WithNoDistance()
    {
        var ranked = await GetRankedAsync(OneDay + "&theaterId=4");

        Assert.Equal([4], TheaterIds(ranked));
        Assert.All(ranked, s => Assert.Null(s.DistanceMiles));
    }

    [Fact]
    public async Task NoLocationFilter_IncludesEveryTheater_WithNoDistance()
    {
        var ranked = await GetRankedAsync(OneDay);

        Assert.Equal([1, 2, 3, 4], TheaterIds(ranked));
        Assert.All(ranked, s => Assert.Null(s.DistanceMiles));
    }

    [Fact]
    public async Task LocationFarFromEveryTheater_ReturnsAnEmptyList()
    {
        // Memphis, about 200 miles from the nearest theater.
        var ranked = await _factory.CreateClient()
            .GetFromJsonAsync<List<RankedShowing>>(OneDay + "&lat=35.1495&lng=-90.0490&radiusMiles=50");

        Assert.Empty(ranked!);
    }

    [Theory]
    // The mock schedule starts at 13:00, 14:00, 16:15, 17:30, 19:30 and 21:00. Both ends count.
    [InlineData("&startsAfter=17:30&startsBefore=19:30", new[] { "17:30", "19:30" })]
    [InlineData("&startsAfter=19:30", new[] { "19:30", "21:00" })]
    [InlineData("&startsBefore=14:00", new[] { "13:00", "14:00" })]
    public async Task TimeWindow_KeepsStartsInsideIt(string window, string[] expected)
    {
        var ranked = await GetRankedAsync(OneDay + window);

        // StartsAt carries the theater's offset, so its clock time is the local time.
        Assert.Equal(expected, ranked.Select(s => s.StartsAt.ToString("HH:mm")).Distinct().Order());
    }

    [Theory]
    [InlineData("&lat=91&lng=0", "lat")]
    [InlineData("&lat=NaN&lng=0", "lat")]
    [InlineData("&lat=north&lng=0", "lat")]
    [InlineData("&lat=0&lng=-181", "lng")]
    [InlineData("&lat=36", "lng")]
    [InlineData("&lat=36&lng=-86&radiusMiles=0", "radiusMiles")]
    [InlineData("&lat=36&lng=-86&radiusMiles=51", "radiusMiles")]
    [InlineData("&radiusMiles=10", "radiusMiles")]
    [InlineData("&theaterId=99", "theaterId")]
    [InlineData("&lat=36&lng=-86&theaterId=1", "theaterId")]
    [InlineData("&startsAfter=25:00", "startsAfter")]
    [InlineData("&startsBefore=evening", "startsBefore")]
    [InlineData("&startsAfter=21:00&startsBefore=18:00", "startsBefore")]
    public async Task BadFilter_Returns400NamingTheField(string filter, string field)
    {
        var response = await _factory.CreateClient().GetAsync(OneDay + filter);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([field], problem!.Errors.Keys);
    }

    [Fact]
    public async Task BadRangeAndBadFilter_AreReportedTogether()
    {
        var response = await _factory.CreateClient()
            .GetAsync("/showings/ranked?from=2026-12-05&to=2026-12-04&theaterId=99");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["theaterId", "to"], problem!.Errors.Keys.Order());
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
