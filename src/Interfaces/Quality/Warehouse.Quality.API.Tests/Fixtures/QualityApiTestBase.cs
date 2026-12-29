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
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Fixtures;

/// <summary>
/// Base class for Quality API integration tests providing WebApplicationFactory setup,
/// in-memory database, JWT token generation, MassTransit test harness, and stub cross-service clients.
/// <para>Links to specification SDD-QUAL-001.</para>
/// </summary>
public abstract class QualityApiTestBase
{
    private const string TestJwtSecret = "IntegrationTestSecretKey_AtLeast32Characters!";
    private const string TestJwtIssuer = "Warehouse.Auth.API";
    private const string TestJwtAudience = "Warehouse";

    private WebApplicationFactory<Program> _factory = null!;
    private Mock<IInventoryClient> _inventoryMock = null!;

    /// <summary>
    /// Gets the unique database name for test isolation.
    /// </summary>
    protected string DatabaseName { get; private set; } = null!;

    /// <summary>
    /// Gets the mock <see cref="IInventoryClient"/> so per-test overrides can be applied.
    /// </summary>
    protected Mock<IInventoryClient> InventoryMock => _inventoryMock;

    /// <summary>
    /// Creates the WebApplicationFactory and ensures the database is created for each test.
    /// </summary>
    [SetUp]
    public virtual async Task SetUpAsync()
    {
        DatabaseName = $"QualityTestDb_{Guid.NewGuid():N}";
        _inventoryMock = new Mock<IInventoryClient>(MockBehavior.Loose);
        ConfigureDefaultInventoryMock();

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
                        d => d.ServiceType == typeof(DbContextOptions<QualityDbContext>));
                    if (dbContextDescriptor is not null)
                        services.Remove(dbContextDescriptor);

                    services.AddDbContext<QualityDbContext>(options =>
                        options.UseInMemoryDatabase(DatabaseName)
                            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

                    services.RemoveAll<IHealthCheck>();
                    services.Configure<HealthCheckServiceOptions>(opts => opts.Registrations.Clear());
                    services.AddMassTransitTestHarness(bus => bus.UsingInMemory((context, cfg) =>
                    {
                        cfg.UseConsumeFilter(typeof(InboundCorrelationFilter<>), context);
                        cfg.ConfigureEndpoints(context);
                    }));
                    services.RemoveAll<IDistributedCache>();
                    services.AddDistributedMemoryCache();

                    services.RemoveAll<IUserPermissionService>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddScoped<IUserPermissionService, JwtClaimsUserPermissionService>();

                    services.RemoveAll<IInventoryClient>();
                    services.AddSingleton(_inventoryMock.Object);

                    services.RemoveAll<ISequenceGenerator>();
                    services.AddSingleton<ISequenceGenerator, StubSequenceGenerator>();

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

                    ConfigureServices(services);
                });
            });

        using IServiceScope scope = _factory.Services.CreateScope();
        QualityDbContext context = scope.ServiceProvider.GetRequiredService<QualityDbContext>();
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
    /// Lets a test class replace services of the test host.
    /// </summary>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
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
    /// Gets the application service provider for direct DI resolution (e.g. ITestHarness).
    /// </summary>
    protected IServiceProvider Services => _factory.Services;

    /// <summary>
    /// Provides direct access to the Quality DbContext for arrange / assert phases.
    /// </summary>
    protected async Task WithDbContextAsync(Func<QualityDbContext, Task> action)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        QualityDbContext context = scope.ServiceProvider.GetRequiredService<QualityDbContext>();
        await action(context);
    }

    /// <summary>
    /// Provides direct access to the Quality DbContext with a return value.
    /// </summary>
    protected async Task<T> ReadDbContextAsync<T>(Func<QualityDbContext, Task<T>> action)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        QualityDbContext context = scope.ServiceProvider.GetRequiredService<QualityDbContext>();
        return await action(context);
    }

    /// <summary>
    /// Seeds an active Numeric quality test (0..100) and returns it.
    /// </summary>
    protected async Task<QualityTest> SeedActiveNumericTestAsync(string code = "QT-NUM-001")
    {
        return await SeedQualityTestAsync(code, QualityMeasurementKind.Numeric, "{\"min\":0,\"max\":100}", QualityTestStatus.Active);
    }

    /// <summary>
    /// Seeds a quality test with the supplied parameters via the DbContext.
    /// </summary>
    protected async Task<QualityTest> SeedQualityTestAsync(
        string code,
        string measurementKind,
        string acceptanceCriteriaJson,
        string status,
        string name = "Seeded Test",
        int version = 1)
    {
        return await ReadDbContextAsync(async ctx =>
        {
            QualityTest test = new()
            {
                Code = code,
                Version = version,
                Name = name,
                MeasurementKind = measurementKind,
                UnitOfMeasure = "EA",
                AcceptanceCriteriaJson = acceptanceCriteriaJson,
                Status = status,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1
            };
            ctx.QualityTests.Add(test);
            await ctx.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            return test;
        });
    }

    /// <summary>
    /// Seeds an active <see cref="ProductQualityTestRequirement"/> row linking the supplied
    /// product to the supplied quality test (CHG-FEAT-010). Used by integration tests to
    /// satisfy the consumer's per-product requirements join.
    /// </summary>
    protected async Task<ProductQualityTestRequirement> SeedProductTestRequirementAsync(
        int productId,
        int qualityTestId,
        string requiredOn = QualityTestRequirementScope.Both,
        bool isActive = true)
    {
        return await ReadDbContextAsync(async ctx =>
        {
            ProductQualityTestRequirement row = new()
            {
                ProductId = productId,
                QualityTestId = qualityTestId,
                RequiredOn = requiredOn,
                IsActive = isActive,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1
            };
            ctx.ProductQualityTestRequirements.Add(row);
            await ctx.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            return row;
        });
    }

    /// <summary>
    /// Creates a Draft inspection order via the API and returns the deserialized DTO.
    /// </summary>
    protected async Task<InspectionOrderDetailDto> CreateDraftInspectionOrderAsync(HttpClient client, int warehouseId = 1)
    {
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = warehouseId,
            Notes = "Created in test"
        };
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/inspection-orders", request);
        response.EnsureSuccessStatusCode();
        InspectionOrderDetailDto dto = (await response.Content.ReadFromJsonAsync<InspectionOrderDetailDto>())!;
        return dto;
    }

    /// <summary>
    /// Configures the default permissive inventory mock used unless a test overrides it.
    /// </summary>
    private void ConfigureDefaultInventoryMock()
    {
        _inventoryMock
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<WarehouseDetailDto>.Success(BuildStubWarehouse(id)));

        _inventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<ProductDetailDto>.Success(BuildStubProduct(id, requiresBatchTracking: false, requiresInspection: false)));

        _inventoryMock
            .Setup(c => c.GetLocationByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<StorageLocationDto>.Success(new StorageLocationDto
                {
                    Id = id,
                    Code = $"STUB-LOC-{id}",
                    Name = "Stub Location",
                    WarehouseId = 1,
                    WarehouseName = "Stub Warehouse",
                    LocationType = "Bin",
                    CreatedAtUtc = DateTime.UtcNow
                }));

        _inventoryMock
            .Setup(c => c.GetBatchByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<BatchDto>.Success(new BatchDto
                {
                    Id = id,
                    BatchNumber = $"BATCH-{id}",
                    ProductId = 101,
                    ProductName = "Stub Product",
                    ExpiryDate = null,
                    Notes = null,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                }));
    }

    /// <summary>
    /// Builds a stub warehouse DTO with the supplied ID.
    /// </summary>
    protected static WarehouseDetailDto BuildStubWarehouse(int id)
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

    /// <summary>
    /// Builds a stub product DTO with the supplied ID and inspection flags.
    /// </summary>
    protected static ProductDetailDto BuildStubProduct(int id, bool requiresBatchTracking, bool requiresInspection)
    {
        return new ProductDetailDto
        {
            Id = id,
            Code = $"STUB-PROD-{id}",
            Name = "Stub Product",
            UnitOfMeasureId = 1,
            UnitOfMeasureName = "EA",
            RequiresBatchTracking = requiresBatchTracking,
            RequiresInspection = requiresInspection,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Builds a stub storage location DTO with the supplied ID and parent warehouse ID.
    /// </summary>
    protected static StorageLocationDto BuildStubLocation(int id, int warehouseId)
    {
        return new StorageLocationDto
        {
            Id = id,
            Code = $"STUB-LOC-{id}",
            Name = "Stub Location",
            WarehouseId = warehouseId,
            WarehouseName = "Stub Warehouse",
            ZoneId = null,
            LocationType = "Bin",
            CreatedAtUtc = DateTime.UtcNow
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
}
