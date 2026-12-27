using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Tests.Fixtures;

/// <summary>
/// Runs the real Inventory API for each test with its database, cache and message bus in memory.
/// </summary>
public abstract class InventoryApiTestBase
{
    private const string JwtSecret = "IntegrationTestSecretKey_AtLeast32Characters!";
    private const string JwtIssuer = "Warehouse.Auth.API";
    private const string JwtAudience = "Warehouse";
    private const string ClosedPort = "http://localhost:1";

    private WebApplicationFactory<Program> _factory = null!;
    private int _lastUserId = 1000;

    /// <summary>
    /// Gets the in-memory message bus with everything it published and consumed.
    /// </summary>
    protected ITestHarness MessageBus => _factory.Services.GetTestHarness();

    [SetUp]
    public void SetUp()
    {
        string databaseName = $"InventoryApiTest_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable("LOKI_ENDPOINT", ClosedPort);

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:WarehouseDb", "Server=unused");
            builder.UseSetting("Jwt:SecretKey", JwtSecret);
            builder.UseSetting("Jwt:Issuer", JwtIssuer);
            builder.UseSetting("Jwt:Audience", JwtAudience);
            builder.UseSetting("PermissionValidation:AuthApiBaseAddress", ClosedPort);
            builder.UseSetting("OpenTelemetry:OtlpEndpoint", ClosedPort);
            builder.ConfigureTestServices(services => ReplaceExternalSystems(services, databaseName));
        });
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
    }

    /// <summary>
    /// Creates a client that sends no token.
    /// </summary>
    protected HttpClient CreateClient() => _factory.CreateClient();

    /// <summary>
    /// Creates a client for a new user who holds exactly the given permissions.
    /// </summary>
    protected HttpClient CreateAuthenticatedClient(params string[] permissions) => CreateAuthenticatedClient(out _, permissions);

    /// <summary>
    /// Creates a client for a new user who holds exactly the given permissions and returns the user's id.
    /// </summary>
    protected HttpClient CreateAuthenticatedClient(out int userId, params string[] permissions)
    {
        userId = ++_lastUserId;

        IDistributedCache cache = _factory.Services.GetRequiredService<IDistributedCache>();
        cache.Set(UserPermissionService.BuildCacheKey(userId), JsonSerializer.SerializeToUtf8Bytes(permissions));

        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(JwtSecret));
        JwtSecurityToken token = new(
            JwtIssuer,
            JwtAudience,
            [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())],
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    /// <summary>
    /// Creates a resource over HTTP and returns what its Location header leads to.
    /// </summary>
    protected static async Task<JsonNode> CreateAsync(HttpClient client, string route, object body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(route, body);
        await ReadJsonAsync(response, HttpStatusCode.Created);
        return await ReadJsonAsync(await client.GetAsync(response.Headers.Location));
    }

    /// <summary>
    /// Checks the status code and returns the JSON body.
    /// </summary>
    protected static async Task<JsonNode> ReadJsonAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        string body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(expected), body);
        return JsonNode.Parse(body)!;
    }

    /// <summary>
    /// Checks the status code and the error code of a ProblemDetails response.
    /// </summary>
    protected static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expected, string errorCode)
    {
        JsonNode problem = await ReadJsonAsync(response, expected);
        Assert.That((string?)problem["title"], Is.EqualTo(errorCode));
    }

    /// <summary>
    /// Saves entities, with everything attached to them, straight into the database.
    /// </summary>
    protected async Task SeedAsync(params object[] entities)
    {
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        InventoryDbContext context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        context.AddRange(entities);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Seeds 100 pieces of one product, without a batch, on a shelf of the Sofia warehouse.
    /// </summary>
    protected async Task<StockLevel> SeedStockAsync()
    {
        StockLevel stock = new()
        {
            Product = NewProduct(101, "PROD-001", "Steel Sheet 2mm"),
            Warehouse = new WarehouseEntity { Id = 201, Code = "WH-SOFIA", Name = "Sofia Central Warehouse" },
            Location = NewShelf(301, "B-R01-S01", warehouseId: 201),
            QuantityOnHand = 100m
        };
        await SeedAsync(stock);
        return stock;
    }

    /// <summary>
    /// Builds a product with its own unit of measure.
    /// </summary>
    protected static Product NewProduct(int id, string code, string name) => new()
    {
        Id = id,
        Code = code,
        Name = name,
        UnitOfMeasure = new UnitOfMeasure { Code = "PCS", Name = "Pieces" }
    };

    /// <summary>
    /// Builds a shelf in its own zone, named after the first letter of the shelf code.
    /// </summary>
    protected static StorageLocation NewShelf(int id, string code, int warehouseId) => new()
    {
        Id = id,
        WarehouseId = warehouseId,
        Zone = new Zone { WarehouseId = warehouseId, Code = code[..1], Name = $"Zone {code[..1]}" },
        Code = code,
        Name = code,
        LocationType = "Shelf"
    };

    /// <summary>
    /// Reads from the database of the running API.
    /// </summary>
    protected async Task<T> QueryAsync<T>(Func<InventoryDbContext, Task<T>> query)
    {
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<InventoryDbContext>());
    }

    /// <summary>
    /// Publishes an event and waits until the service has finished with this delivery.
    /// </summary>
    protected async Task DeliverAsync<TEvent>(TEvent message) where TEvent : class
    {
        Guid messageId = Guid.NewGuid();
        await MessageBus.Bus.Publish(message, context => context.MessageId = messageId, CancellationToken.None);
        Assert.That(await MessageBus.Consumed.Any<TEvent>(delivery => delivery.Context.MessageId == messageId), Is.True);
    }

    /// <summary>
    /// Replaces SQL Server, Redis and RabbitMQ, and drops the health checks that call them.
    /// </summary>
    private static void ReplaceExternalSystems(IServiceCollection services, string databaseName)
    {
        services.RemoveAll<DbContextOptions<InventoryDbContext>>();
        services.AddDbContext<InventoryDbContext>(options => options
            .UseInMemoryDatabase(databaseName)
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

        services.RemoveAll<IDistributedCache>();
        services.AddDistributedMemoryCache();
        services.Configure<HealthCheckServiceOptions>(options => options.Registrations.Clear());
        services.AddMassTransitTestHarness(bus => bus.SetTestTimeouts(testInactivityTimeout: TimeSpan.FromSeconds(10)));

        Mock<ISequenceGenerator> sequences = new();
        sequences
            .Setup(s => s.NextBatchNumberAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string productCode, CancellationToken _) => $"{productCode}-202612-001");
        services.RemoveAll<ISequenceGenerator>();
        services.AddSingleton(sequences.Object);
    }
}
