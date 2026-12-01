using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

namespace SeatFinder.Api.Tests;

public class ScoringOptionsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void ShippedConfig_StartsTheApp()
    {
        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }

    [Theory]
    [InlineData("Scoring:RowFalloff", "0")]     // would divide by zero
    [InlineData("Scoring:SeatFalloff", "0")]
    [InlineData("Scoring:RowFalloff", "27")]    // more rows than the alphabet has letters
    [InlineData("Scoring:SeatFalloff", "-3")]
    public void BadValue_StopsTheAppStarting(string key, string value)
    {
        var bad = factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        var error = Assert.Throws<OptionsValidationException>(() => bad.CreateClient());
        Assert.Contains(key.Split(':')[1], error.Message);
    }
}
