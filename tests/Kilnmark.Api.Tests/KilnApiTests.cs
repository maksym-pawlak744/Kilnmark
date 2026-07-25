using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kilnmark.Api.Tests;

public sealed class HealthTests : IClassFixture<KilnmarkApiFactory>
{
    private readonly HttpClient _client;

    public HealthTests(KilnmarkApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal("Kilnmark", body.GetProperty("service").GetString());
    }
}

public sealed class KilnApiTests : IClassFixture<KilnmarkApiFactory>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly KilnmarkApiFactory _factory;
    private readonly HttpClient _client;

    public KilnApiTests(KilnmarkApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public Task InitializeAsync()
    {
        _factory.Store.Clear();
        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateAndGetKiln_Works()
    {
        var created = await _client.PostAsJsonAsync("/api/v1/kilns", new
        {
            code = "K-01",
            studioRoom = "Main Bay",
            size = "Medium",
            fuel = "Electric",
            maxCone = 8,
            shelfCapacity = 4,
            notes = "Everyday glaze firings"
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var kiln = await created.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        var id = kiln.GetProperty("id").GetGuid();
        Assert.Equal("K-01", kiln.GetProperty("code").GetString());
        Assert.Equal("Idle", kiln.GetProperty("status").GetString());

        var fetched = await _client.GetAsync($"/api/v1/kilns/{id}");
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
    }

    [Fact]
    public async Task Firing_RejectsOverCapacity_AndBlocksSecondActive()
    {
        var kilnResponse = await _client.PostAsJsonAsync("/api/v1/kilns", new
        {
            code = "K-02",
            studioRoom = "Annex",
            size = "Test",
            fuel = "Electric",
            maxCone = 6,
            shelfCapacity = 2
        });
        var kilnId = (await kilnResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions))
            .GetProperty("id").GetGuid();

        var tooManyShelves = await _client.PostAsJsonAsync($"/api/v1/kilns/{kilnId}/firings", new
        {
            title = "Too big",
            potterName = "Sam",
            cone = 6,
            shelfCount = 5,
            scheduledOn = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(1)).ToString("yyyy-MM-dd")
        });
        Assert.Equal(HttpStatusCode.BadRequest, tooManyShelves.StatusCode);

        var first = await _client.PostAsJsonAsync($"/api/v1/kilns/{kilnId}/firings", new
        {
            title = "Cup tests",
            potterName = "Sam",
            cone = 6,
            shelfCount = 1,
            scheduledOn = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(1)).ToString("yyyy-MM-dd")
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firingId = (await first.Content.ReadFromJsonAsync<JsonElement>(JsonOptions))
            .GetProperty("id").GetGuid();

        var start = await _client.PatchAsJsonAsync($"/api/v1/kilns/{kilnId}/firings/{firingId}", new
        {
            status = "Firing"
        });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);

        var kilnBusy = await _client.GetAsync($"/api/v1/kilns/{kilnId}");
        var kilnBody = await kilnBusy.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.Equal("Firing", kilnBody.GetProperty("status").GetString());

        var second = await _client.PostAsJsonAsync($"/api/v1/kilns/{kilnId}/firings", new
        {
            title = "Bowls",
            potterName = "Alex",
            cone = 5,
            shelfCount = 1,
            scheduledOn = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(2)).ToString("yyyy-MM-dd")
        });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>(JsonOptions))
            .GetProperty("id").GetGuid();

        var conflict = await _client.PatchAsJsonAsync($"/api/v1/kilns/{kilnId}/firings/{secondId}", new
        {
            status = "Loading"
        });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task List_FiltersByRoomAndStatus()
    {
        await _client.PostAsJsonAsync("/api/v1/kilns", new
        {
            code = "K-A",
            studioRoom = "Glaze Room",
            size = "Test",
            fuel = "Electric",
            maxCone = 6,
            shelfCapacity = 2
        });
        await _client.PostAsJsonAsync("/api/v1/kilns", new
        {
            code = "K-B",
            studioRoom = "Main Bay",
            size = "Large",
            fuel = "Gas",
            maxCone = 10,
            shelfCapacity = 8
        });

        var response = await _client.GetAsync("/api/v1/kilns?room=Glaze&status=Idle");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.Equal(1, body.GetProperty("total").GetInt32());
        Assert.Equal("K-A", body.GetProperty("items")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task GetMissingKiln_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/v1/kilns/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
