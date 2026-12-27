using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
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
using Warehouse.Common.Models;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Production.DBModel;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Tests.Fixtures;

/// <summary>
/// Base class for Production API integration tests providing WebApplicationFactory setup,
/// in-memory database, JWT token generation, MassTransit test harness, and stub cross-service clients.
/// <para>Links to specification SDD-PROD-001.</para>
/// </summary>
public abstract class ProductionApiTestBase
{
    private const string TestJwtSecret = "IntegrationTestSecretKey_AtLeast32Characters!";
    private const string TestJwtIssuer = "Warehouse.Auth.API";
    private const string TestJwtAudience = "Warehouse";

    private static int _workCenterCodeSequence;

    private WebApplicationFactory<Program> _factory = null!;

    /// <summary>
    /// Gets the unique database name for test isolation.
    /// </summary>
    protected string DatabaseName { get; private set; } = null!;

    /// <summary>
    /// Creates the WebApplicationFactory and ensures the database is created for each test.
    /// </summary>
    [SetUp]
    public virtual async Task SetUpAsync()
    {
        DatabaseName = $"ProductionTestDb_{Guid.NewGuid():N}";

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");

                builder.UseSetting("ConnectionStrings:WarehouseDb", "Server=(localdb);Database=Unused;Trusted_Connection=True;");
                builder.UseSetting("Jwt:SecretKey", TestJwtSecret);
                builder.UseSetting("Jwt:Issuer", TestJwtIssuer);
                builder.UseSetting("Jwt:Audience", TestJwtAudience);
                builder.UseSetting("Jwt:AccessTokenExpirationMinutes", "30");
                builder.UseSetting("Jwt:RefreshTokenExpirationDays", "7");

                builder.UseSetting("Services:Inventory:BaseAddress", "http://localhost:1");

                builder.ConfigureTestServices(services =>
                {
                    ServiceDescriptor? dbContextDescriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(DbContextOptions<ProductionDbContext>));
                    if (dbContextDescriptor is not null)
                        services.Remove(dbContextDescriptor);

                    services.AddDbContext<ProductionDbContext>(options =>
                        options.UseInMemoryDatabase(DatabaseName)
                            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

                    services.RemoveAll<IHealthCheck>();
                    services.Configure<Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckServiceOptions>(
                        opts => opts.Registrations.Clear());
                    services.AddMassTransitTestHarness();
                    services.RemoveAll<IDistributedCache>();
                    services.AddDistributedMemoryCache();

                    services.RemoveAll<IUserPermissionService>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddScoped<IUserPermissionService, JwtClaimsUserPermissionService>();

                    ReplaceCrossServiceClientsWithMocks(services);
                    ReplaceSequenceGeneratorWithStub(services);

                    services.PostConfigure<JwtBearerOptions>(
                        JwtBearerDefaults.AuthenticationScheme,
                        options =>
                        {
                            options.TokenValidationParameters = new TokenValidationParameters
                            {
                                ValidateIssuer = true,
                                ValidateAudience = true,
                                ValidateLifetime = true,
                                ValidateIssuerSigningKey = true,
                                ValidIssuer = TestJwtIssuer,
                                ValidAudience = TestJwtAudience,
                                IssuerSigningKey = new SymmetricSecurityKey(
                                    Encoding.UTF8.GetBytes(TestJwtSecret)),
                                ClockSkew = TimeSpan.Zero
                            };
                        });
                });
            });

        using IServiceScope scope = _factory.Services.CreateScope();
        ProductionDbContext context = scope.ServiceProvider.GetRequiredService<ProductionDbContext>();
        await context.Database.EnsureCreatedAsync();
    }

    /// <summary>
    /// Disposes the factory after each test.
    /// </summary>
    [TearDown]
    public virtual void TearDown()
    {
        _factory?.Dispose();
    }

    /// <summary>
    /// Creates an anonymous (unauthenticated) HTTP client.
    /// </summary>
    protected HttpClient CreateClient()
    {
        return _factory.CreateClient();
    }

    /// <summary>
    /// Creates an HTTP client authenticated with a JWT containing the specified permission claims.
    /// </summary>
    protected HttpClient CreateAuthenticatedClient(params string[] permissions)
    {
        HttpClient client = _factory.CreateClient();
        string token = GenerateJwtToken(userId: 1, permissions: permissions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Creates a work center via the API and returns the deserialized DTO.
    /// </summary>
    protected async Task<WorkCenterDto> CreateWorkCenterAndReadAsync(
        HttpClient client,
        string? code = null,
        string name = "Test Work Center",
        int warehouseId = 1)
    {
        int sequence = Interlocked.Increment(ref _workCenterCodeSequence);
        string effectiveCode = code ?? $"WC-{sequence:D6}";

        CreateWorkCenterRequest request = new()
        {
            Code = effectiveCode,
            Name = name,
            WarehouseId = warehouseId
        };

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/work-centers", request);
        response.EnsureSuccessStatusCode();
        WorkCenterDto dto = (await response.Content.ReadFromJsonAsync<WorkCenterDto>())!;
        return dto;
    }

    /// <summary>
    /// Creates a production order via the API and returns the response message.
    /// </summary>
    protected async Task<HttpResponseMessage> CreateProductionOrderViaApiAsync(
        HttpClient client,
        int workCenterId,
        int parentProductId = 100,
        int bomId = 200,
        int destinationWarehouseId = 1,
        decimal plannedOutputQuantity = 10m)
    {
        CreateProductionOrderRequest request = new()
        {
            ParentProductId = parentProductId,
            BomId = bomId,
            PlannedOutputQuantity = plannedOutputQuantity,
            WorkCenterId = workCenterId,
            DestinationWarehouseId = destinationWarehouseId
        };

        return await client.PostAsJsonAsync("/api/v1/production-orders", request);
    }

    /// <summary>
    /// Creates a production order via the API and returns the deserialized detail DTO.
    /// </summary>
    protected async Task<ProductionOrderDetailDto> CreateProductionOrderAndReadAsync(
        HttpClient client,
        int workCenterId,
        int parentProductId = 100,
        int bomId = 200,
        int destinationWarehouseId = 1,
        decimal plannedOutputQuantity = 10m)
    {
        HttpResponseMessage response = await CreateProductionOrderViaApiAsync(
            client, workCenterId, parentProductId, bomId, destinationWarehouseId, plannedOutputQuantity);
        response.EnsureSuccessStatusCode();
        ProductionOrderDetailDto dto = (await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>())!;
        return dto;
    }

    /// <summary>
    /// Provides access to a scoped DbContext for direct database operations in tests.
    /// </summary>
    protected async Task WithDbContextAsync(Func<ProductionDbContext, Task> action)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        ProductionDbContext context = scope.ServiceProvider.GetRequiredService<ProductionDbContext>();
        await action(context);
    }

    /// <summary>
    /// Reads from the DbContext with a return value for assertions.
    /// </summary>
    protected async Task<T> ReadDbContextAsync<T>(Func<ProductionDbContext, Task<T>> action)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        ProductionDbContext context = scope.ServiceProvider.GetRequiredService<ProductionDbContext>();
        return await action(context);
    }

    /// <summary>
    /// Replaces the typed <see cref="IInventoryClient"/> registration with a permissive Moq mock
    /// so integration tests don't issue real HTTP calls to Inventory.API. Default behavior: all
    /// referenced warehouses and products exist, are active, stock is effectively unlimited, and
    /// every BOM resolves to a 2-line stub BOM matching the requested parent product.
    /// </summary>
    private static void ReplaceCrossServiceClientsWithMocks(IServiceCollection services)
    {
        services.RemoveAll<IInventoryClient>();

        Mock<IInventoryClient> inventoryMock = new(MockBehavior.Loose);
        inventoryMock
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<WarehouseDetailDto>.Success(BuildStubWarehouse(id)));
        inventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<ProductDetailDto>.Success(BuildStubProduct(id)));
        inventoryMock
            .Setup(c => c.GetAvailableStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int warehouseId, int productId, CancellationToken _) =>
                Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
                {
                    WarehouseId = warehouseId,
                    ProductId = productId,
                    TotalAvailableQuantity = decimal.MaxValue / 2m
                }));
        inventoryMock
            .Setup(c => c.GetBomByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<BomDetailDto>.Success(BuildStubBom(id)));

        services.AddSingleton(inventoryMock.Object);
    }

    /// <summary>
    /// Replaces the production <see cref="ISequenceGenerator"/> (which uses SQL Server raw ADO.NET)
    /// with a process-wide atomic counter so tests using the EF Core InMemory provider can generate
    /// sequential identifiers without database-specific errors.
    /// </summary>
    private static void ReplaceSequenceGeneratorWithStub(IServiceCollection services)
    {
        services.RemoveAll<ISequenceGenerator>();
        services.AddSingleton<ISequenceGenerator, StubSequenceGenerator>();
    }

    private sealed class StubSequenceGenerator : ISequenceGenerator
    {
        private static int _counter;

        public Task<string> NextAsync(string sequenceKey, CancellationToken cancellationToken)
        {
            int value = Interlocked.Increment(ref _counter);
            string formatted = $"{sequenceKey}-{DateTime.UtcNow:yyyyMMdd}-{value:D4}";
            return Task.FromResult(formatted);
        }

        public Task<string> NextBatchNumberAsync(string productCode, CancellationToken cancellationToken)
        {
            int value = Interlocked.Increment(ref _counter);
            string formatted = $"{productCode}-{DateTime.UtcNow:yyyyMM}-{value:D4}";
            return Task.FromResult(formatted);
        }
    }

    private static WarehouseDetailDto BuildStubWarehouse(int id)
    {
        return new WarehouseDetailDto
        {
            Id = id,
            Code = $"STUB-WH-{id}",
            Name = "Stub Warehouse",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            Zones = Array.Empty<ZoneDto>()
        };
    }

    private static ProductDetailDto BuildStubProduct(int id)
    {
        return new ProductDetailDto
        {
            Id = id,
            Code = $"STUB-PROD-{id}",
            Name = "Stub Product",
            UnitOfMeasureId = 1,
            UnitOfMeasureName = "EA",
            RequiresBatchTracking = false,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    private static BomDetailDto BuildStubBom(int id)
    {
        return new BomDetailDto
        {
            Id = id,
            ParentProductId = 100,
            ParentProductName = "Stub Parent Product",
            Name = "Stub BOM",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            Lines =
            [
                new BomLineDto
                {
                    Id = 1,
                    BillOfMaterialsId = id,
                    ChildProductId = 101,
                    ChildProductName = "Stub Component A",
                    Quantity = 2m
                },
                new BomLineDto
                {
                    Id = 2,
                    BillOfMaterialsId = id,
                    ChildProductId = 102,
                    ChildProductName = "Stub Component B",
                    Quantity = 3m
                }
            ]
        };
    }

    private static string GenerateJwtToken(int userId, string[] permissions)
    {
        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(TestJwtSecret));
        SigningCredentials credentials = new(key, SecurityAlgorithms.HmacSha256);

        List<Claim> claims =
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("sub", userId.ToString())
        ];

        foreach (string permission in permissions)
            claims.Add(new Claim("permission", permission));

        JwtSecurityToken token = new(
            issuer: TestJwtIssuer,
            audience: TestJwtAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: credentials);

        JwtSecurityTokenHandler handler = new();
        return handler.WriteToken(token);
    }
}
