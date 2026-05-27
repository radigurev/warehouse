using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.EntityFrameworkCore;
using NLog;
using NLog.Web;
using Warehouse.Fulfillment.API.Interfaces;
using Warehouse.Fulfillment.API.Services;
using Warehouse.Fulfillment.DBModel;
using Warehouse.Infrastructure.Caching;
using Warehouse.Infrastructure.Clients;
using Warehouse.Auth.AspNetCore;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Extensions;
using Warehouse.Mapping.Profiles.Fulfillment;
using Warehouse.ServiceModel.Clients;

NLog.Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

try
{
    logger.Info("Starting Warehouse.Fulfillment.API");

    WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    ConfigureServices(builder);

    WebApplication app = builder.Build();

    app.UseWarehousePipeline("Warehouse Fulfillment API v1");

    await SeedDatabaseAsync(app);

    app.Run();
}
catch (Exception ex)
{
    logger.Error(ex, "Application startup failed");
    throw;
}
finally
{
    LogManager.Shutdown();
}

static void ConfigureServices(WebApplicationBuilder builder)
{
    IServiceCollection services = builder.Services;
    IConfiguration configuration = builder.Configuration;

    ConfigureDatabase(services, configuration);
    services.AddCorrelationId();
    services.AddWarehouseAuthentication(configuration);
    services.AddWarehousePermissionValidation(configuration);
    services.AddWarehouseApiVersioning();
    services.AddWarehouseSwagger("Warehouse Fulfillment API", "Fulfillment operations service for the Warehouse system.");
    ConfigureFluentValidation(services);
    ConfigureAutoMapper(services);
    services.AddWarehouseHealthChecks(configuration);
    services.AddWarehouseRedisCache(configuration);
    services.AddWarehouseMessageBus(configuration);
    services.AddSequenceGenerator<FulfillmentDbContext>();
    services.AddWarehouseTracing(configuration, "warehouse-fulfillment-api");
    services.AddWarehouseFeatureFlags();
    ConfigureCrossServiceClients(services, configuration);
    ConfigureApplicationServices(services);

    services.AddControllers();
    services.AddEndpointsApiExplorer();
}

static void ConfigureDatabase(IServiceCollection services, IConfiguration configuration)
{
    string connectionString = configuration.GetConnectionString("WarehouseDb")!;

    services.AddDbContext<FulfillmentDbContext>(options =>
        options.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(typeof(FulfillmentDbContext).Assembly.GetName().Name)));
}

static void ConfigureFluentValidation(IServiceCollection services)
{
    services.AddFluentValidationAutoValidation();
    services.AddValidatorsFromAssemblyContaining<Program>();
}

static void ConfigureAutoMapper(IServiceCollection services)
{
    services.AddAutoMapper(typeof(FulfillmentMappingProfile).Assembly);
}

static void ConfigureCrossServiceClients(IServiceCollection services, IConfiguration configuration)
{
    string inventoryBaseAddress = configuration["Services:Inventory:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Inventory:BaseAddress is not configured.");
    string customersBaseAddress = configuration["Services:Customers:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Customers:BaseAddress is not configured.");
    string qualityBaseAddress = configuration["Services:Quality:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Quality:BaseAddress is not configured.");

    services.AddWarehouseHttpClient<IInventoryClient, InventoryClient>(
        inventoryBaseAddress,
        forwardBearerToken: true);

    services.AddWarehouseHttpClient<ICustomerClient, CustomerClient>(
        customersBaseAddress,
        forwardBearerToken: true);

    services.AddWarehouseHttpClient<IQualityClient, QualityClient>(
        qualityBaseAddress,
        forwardBearerToken: true);
}

static void ConfigureApplicationServices(IServiceCollection services)
{
    services.AddSingleton<INomenclatureResolver, NomenclatureResolver>();
    services.AddScoped<IFulfillmentEventService, FulfillmentEventService>();
    services.AddScoped<IProductPriceResolver, ProductPriceResolver>();
    services.AddScoped<IProductPriceService, ProductPriceService>();
    services.AddScoped<IFulfillmentLookupResolver, FulfillmentLookupResolver>();
    services.AddScoped<ISalesOrderService, SalesOrderService>();
    services.AddScoped<IPickListService, PickListService>();
    services.AddScoped<IPackingService, PackingService>();
    services.AddScoped<IShipmentService, ShipmentService>();
    services.AddScoped<ICarrierService, CarrierService>();
    services.AddScoped<ICustomerReturnService, CustomerReturnService>();

    services.AddScoped<DatabaseSeeder>();
}

static async Task SeedDatabaseAsync(WebApplication app)
{
    using IServiceScope scope = app.Services.CreateScope();
    DatabaseSeeder seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
    await seeder.SeedAsync(CancellationToken.None);
}
