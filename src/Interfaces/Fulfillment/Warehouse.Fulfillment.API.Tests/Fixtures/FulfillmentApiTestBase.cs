using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MassTransit;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Http;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Fulfillment.DBModel;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Customers;
using Warehouse.ServiceModel.DTOs.Fulfillment;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Requests.Fulfillment;
using Warehouse.ServiceModel.Responses;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Fulfillment.API.Tests.Fixtures;

/// <summary>
/// Base class for Fulfillment API integration tests providing WebApplicationFactory setup,
/// in-memory database, JWT token generation, and helper methods for creating test data via the API.
/// <para>Links to specification SDD-FULF-001.</para>
/// </summary>
public abstract class FulfillmentApiTestBase
{
    private const string TestJwtSecret = "IntegrationTestSecretKey_AtLeast32Characters!";
    private const string TestJwtIssuer = "Warehouse.Auth.API";
    private const string TestJwtAudience = "Warehouse";

    private static int _orderSequence;

    private WebApplicationFactory<Program> _factory = null!;

    /// <summary>
    /// Gets the unique database name for test isolation.
    /// </summary>
    protected string DatabaseName { get; private set; } = null!;

    /// <summary>
    /// Creates the WebApplicationFactory and seeds the database for each test.
    /// </summary>
    [SetUp]
    public virtual async Task SetUpAsync()
    {
        DatabaseName = $"FulfillmentTestDb_{Guid.NewGuid():N}";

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

                // CHG-ENH-007: Stub cross-service base addresses so host startup succeeds.
                // Real HTTP calls never happen because IInventoryClient / ICustomerClient are
                // replaced with permissive mocks below.
                builder.UseSetting("Services:Inventory:BaseAddress", "http://localhost:1");
                builder.UseSetting("Services:Customers:BaseAddress", "http://localhost:1");
                builder.UseSetting("Services:Quality:BaseAddress", "http://localhost:1");

                builder.ConfigureTestServices(services =>
                {
                    ServiceDescriptor? dbContextDescriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(DbContextOptions<FulfillmentDbContext>));
                    if (dbContextDescriptor is not null)
                        services.Remove(dbContextDescriptor);

                    services.AddDbContext<FulfillmentDbContext>(options =>
                        options.UseInMemoryDatabase(DatabaseName)
                            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

                    services.RemoveAll<IHealthCheck>();
                    services.AddMassTransitTestHarness();
                    services.RemoveAll<IDistributedCache>();
                    services.AddDistributedMemoryCache();

                    services.RemoveAll<IUserPermissionService>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddScoped<IUserPermissionService, JwtClaimsUserPermissionService>();

                    ReplaceCrossServiceClientsWithMocks(services);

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
        FulfillmentDbContext context = scope.ServiceProvider.GetRequiredService<FulfillmentDbContext>();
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
    /// Creates a sales order via the API and returns the response message.
    /// Seeds a Product Price Catalog entry for the (productId, currencyCode) pair first so that
    /// the CHG-FEAT-007 resolver does not block the create. Callers that want to exercise the
    /// block path should not use this helper.
    /// </summary>
    protected async Task<HttpResponseMessage> CreateSalesOrderViaApiAsync(
        HttpClient client,
        int customerId = 1,
        int warehouseId = 1,
        int productId = 100,
        decimal orderedQuantity = 10m,
        decimal unitPrice = 25m,
        int customerAccountId = 1,
        string currencyCode = "USD")
    {
        await EnsureProductPriceAsync(productId, currencyCode, unitPrice);

        int sequence = Interlocked.Increment(ref _orderSequence);
        CreateSalesOrderRequest request = new()
        {
            CustomerId = customerId,
            CustomerAccountId = customerAccountId,
            CurrencyCode = currencyCode,
            WarehouseId = warehouseId,
            ShippingStreetLine1 = $"123 Main St #{sequence}",
            ShippingCity = "Springfield",
            ShippingPostalCode = "62704",
            ShippingCountryCode = "US",
            BillingStreetLine1 = $"123 Main St #{sequence}",
            BillingCity = "Springfield",
            BillingPostalCode = "62704",
            BillingCountryCode = "US",
            Lines = [new CreateSalesOrderLineRequest { ProductId = productId, OrderedQuantity = orderedQuantity, UnitPrice = unitPrice }]
        };

        return await client.PostAsJsonAsync("/api/v1/sales-orders", request);
    }

    /// <summary>
    /// Seeds a Product Price Catalog entry (open-ended validity) for the given
    /// (productId, currencyCode) pair unless one already exists.
    /// </summary>
    protected async Task EnsureProductPriceAsync(int productId, string currencyCode, decimal unitPrice)
    {
        await WithDbContextAsync(async db =>
        {
            bool exists = await db.ProductPrices.AnyAsync(
                p => p.ProductId == productId && p.CurrencyCode == currencyCode);
            if (exists) return;

            db.ProductPrices.Add(new Warehouse.Fulfillment.DBModel.Models.ProductPrice
            {
                ProductId = productId,
                CurrencyCode = currencyCode,
                UnitPrice = unitPrice,
                ValidFrom = null,
                ValidTo = null,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1
            });
            await db.SaveChangesAsync();
        });
    }

    /// <summary>
    /// Creates a sales order via the API and returns the deserialized detail DTO.
    /// </summary>
    protected async Task<SalesOrderDetailDto> CreateSalesOrderAndReadAsync(
        HttpClient client,
        int customerId = 1,
        int warehouseId = 1,
        int productId = 100,
        decimal orderedQuantity = 10m,
        decimal unitPrice = 25m)
    {
        HttpResponseMessage response = await CreateSalesOrderViaApiAsync(client, customerId, warehouseId, productId, orderedQuantity, unitPrice);
        response.EnsureSuccessStatusCode();
        SalesOrderDetailDto dto = (await response.Content.ReadFromJsonAsync<SalesOrderDetailDto>())!;
        return dto;
    }

    /// <summary>
    /// Creates a carrier via the API and returns the response message.
    /// </summary>
    protected async Task<HttpResponseMessage> CreateCarrierViaApiAsync(
        HttpClient client,
        string? code = null,
        string name = "DHL Express")
    {
        int sequence = Interlocked.Increment(ref _orderSequence);
        string effectiveCode = code ?? $"CAR-{sequence:D4}";

        CreateCarrierRequest request = new()
        {
            Code = effectiveCode,
            Name = name
        };

        return await client.PostAsJsonAsync("/api/v1/carriers", request);
    }

    /// <summary>
    /// Creates a carrier via the API and returns the deserialized DTO.
    /// </summary>
    protected async Task<CarrierDto> CreateCarrierAndReadAsync(
        HttpClient client,
        string? code = null,
        string name = "DHL Express")
    {
        HttpResponseMessage response = await CreateCarrierViaApiAsync(client, code, name);
        response.EnsureSuccessStatusCode();
        CarrierDto dto = (await response.Content.ReadFromJsonAsync<CarrierDto>())!;
        return dto;
    }

    /// <summary>
    /// Creates a customer return via the API and returns the response message.
    /// </summary>
    protected async Task<HttpResponseMessage> CreateCustomerReturnViaApiAsync(
        HttpClient client,
        int customerId = 1,
        int productId = 100,
        int warehouseId = 1,
        decimal quantity = 5m,
        string reason = "Damaged in transit")
    {
        CreateCustomerReturnRequest request = new()
        {
            CustomerId = customerId,
            Reason = reason,
            Lines = [new CreateCustomerReturnLineRequest { ProductId = productId, WarehouseId = warehouseId, Quantity = quantity }]
        };

        return await client.PostAsJsonAsync("/api/v1/customer-returns", request);
    }

    /// <summary>
    /// Provides access to a scoped DbContext for direct database operations in tests.
    /// </summary>
    protected async Task WithDbContextAsync(Func<FulfillmentDbContext, Task> action)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        FulfillmentDbContext context = scope.ServiceProvider.GetRequiredService<FulfillmentDbContext>();
        await action(context);
    }

    /// <summary>
    /// Reads the DbContext with a return value for assertions.
    /// </summary>
    protected async Task<T> ReadDbContextAsync<T>(Func<FulfillmentDbContext, Task<T>> action)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        FulfillmentDbContext context = scope.ServiceProvider.GetRequiredService<FulfillmentDbContext>();
        return await action(context);
    }

    /// <summary>
    /// Replaces the typed <see cref="IInventoryClient"/> and <see cref="ICustomerClient"/>
    /// registrations with permissive Moq mocks so integration tests don't issue real HTTP
    /// calls to Inventory.API / Customers.API. Default behavior: all referenced customers,
    /// warehouses, and products exist, are active, and stock is effectively unlimited.
    /// Tests that need to exercise validation-failure paths can override these mocks
    /// per-test by re-registering the interfaces.
    /// </summary>
    private static void ReplaceCrossServiceClientsWithMocks(IServiceCollection services)
    {
        services.RemoveAll<IInventoryClient>();
        services.RemoveAll<ICustomerClient>();
        services.RemoveAll<IQualityClient>();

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

        Mock<ICustomerClient> customerMock = new(MockBehavior.Loose);
        customerMock
            .Setup(c => c.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<CustomerDetailDto>.Success(BuildStubCustomer(id)));

        Mock<IQualityClient> qualityMock = new(MockBehavior.Loose);
        qualityMock
            .Setup(c => c.GetActiveHoldsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int warehouseId, int productId, CancellationToken _) =>
                Result<ActiveHoldsResponse>.Success(new ActiveHoldsResponse
                {
                    WarehouseId = warehouseId,
                    ProductId = productId,
                    HasActiveHold = false,
                    ActiveHoldCount = 0,
                    Holds = Array.Empty<ActiveHoldSummary>()
                }));

        services.AddSingleton(inventoryMock.Object);
        services.AddSingleton(customerMock.Object);
        services.AddSingleton(qualityMock.Object);
    }

    private static CustomerDetailDto BuildStubCustomer(int id)
    {
        return new CustomerDetailDto
        {
            Id = id,
            Code = $"STUB-CUST-{id}",
            Name = "Stub Customer",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            Addresses = Array.Empty<CustomerAddressDto>(),
            Phones = Array.Empty<CustomerPhoneDto>(),
            Emails = Array.Empty<CustomerEmailDto>(),
            Accounts = Array.Empty<CustomerAccountDto>()
        };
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
