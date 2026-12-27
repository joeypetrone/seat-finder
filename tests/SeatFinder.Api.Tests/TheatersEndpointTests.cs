using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using SeatFinder.Api.Contracts;

namespace SeatFinder.Api.Tests;

public class TheatersEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Get_Returns200WithEveryTheater()
    {
        var response = await factory.CreateClient().GetAsync("/theaters");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var theaters = await response.Content.ReadFromJsonAsync<List<TheaterSummary>>();
        Assert.NotNull(theaters);
        Assert.Equal([1, 2, 3, 4], theaters.Select(t => t.Id));
        Assert.All(theaters, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Name));
            Assert.False(string.IsNullOrWhiteSpace(t.Address));
            Assert.NotEmpty(t.Auditoriums);
        });
    }

    [Theory]
    [InlineData(11, "A", "M", 13, 20, new[] { 4, 16 })] // sections of 4, 12, 4
    [InlineData(12, "A", "I", 9, 16, new[] { 3, 13 })]  // sections of 3, 10, 3
    public async Task Get_DescribesEachRoomsLayout(
        int auditoriumId, string firstRow, string lastRow, int rowCount, int seatsPerRow, int[] aislesAfter)
    {
        var theaters = await factory.CreateClient().GetFromJsonAsync<List<TheaterSummary>>("/theaters");

        Assert.NotNull(theaters);
        var room = Assert.Single(theaters.SelectMany(t => t.Auditoriums), a => a.Id == auditoriumId);
        Assert.Equal(firstRow, room.Rows[0]);
        Assert.Equal(lastRow, room.Rows[^1]);
        Assert.Equal(rowCount, room.Rows.Count);
        Assert.Equal(seatsPerRow, room.SeatsPerRow);
        Assert.Equal(aislesAfter, room.AislesAfter);
    }
}
