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

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
