using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.EntityFrameworkCore;
using NLog;
using NLog.Web;
using Warehouse.Infrastructure.Clients;
using Warehouse.Auth.AspNetCore;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Extensions;
using Warehouse.Mapping.Profiles.Production;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.API.Services;
using Warehouse.Production.DBModel;
using Warehouse.ServiceModel.Clients;

NLog.Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

try
{
    logger.Info("Starting Warehouse.Production.API");

    WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    ConfigureServices(builder);

    WebApplication app = builder.Build();

    app.UseWarehousePipeline("Warehouse Production API v1");

    await EnsureProductionSchemaAsync(app);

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
    services.AddWarehouseSwagger("Warehouse Production API", "Production operations service for the Warehouse system.");
    ConfigureFluentValidation(services);
    ConfigureAutoMapper(services);
    services.AddWarehouseHealthChecks(configuration);
    services.AddWarehouseRedisCache(configuration);
    services.AddWarehouseMessageBus(configuration);
    services.AddSequenceGenerator<ProductionDbContext>();
    services.AddWarehouseTracing(configuration, "warehouse-production-api");
    services.AddWarehouseFeatureFlags();
    ConfigureCrossServiceClients(services, configuration);
    ConfigureApplicationServices(services);

    services.AddControllers();
    services.AddWarehouseModelBindingProblemDetails();
    services.AddEndpointsApiExplorer();
}

static void ConfigureDatabase(IServiceCollection services, IConfiguration configuration)
{
    string connectionString = configuration.GetConnectionString("WarehouseDb")!;

    services.AddDbContext<ProductionDbContext>(options =>
        options.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(typeof(ProductionDbContext).Assembly.GetName().Name)));
}

static void ConfigureFluentValidation(IServiceCollection services)
{
    services.AddFluentValidationAutoValidation();
    services.AddValidatorsFromAssemblyContaining<Program>();
}

static void ConfigureAutoMapper(IServiceCollection services)
{
    services.AddAutoMapper(typeof(ProductionMappingProfile).Assembly);
}

static void ConfigureCrossServiceClients(IServiceCollection services, IConfiguration configuration)
{
    string inventoryBaseAddress = configuration["Services:Inventory:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Inventory:BaseAddress is not configured.");

    services.AddWarehouseHttpClient<IInventoryClient, InventoryClient>(
        inventoryBaseAddress,
        forwardBearerToken: true);
}

static void ConfigureApplicationServices(IServiceCollection services)
{
    services.AddScoped<IProductionEventService, ProductionEventService>();
    services.AddScoped<IPublishEndpointWrapper, PublishEndpointWrapper>();
    services.AddScoped<IWorkCenterService, WorkCenterService>();
    services.AddScoped<IProductionOrderService, ProductionOrderService>();
    services.AddScoped<IMaterialConsumptionService, MaterialConsumptionService>();
    services.AddScoped<IProductionOutputService, ProductionOutputService>();
}

static async Task EnsureProductionSchemaAsync(WebApplication app)
{
    using IServiceScope scope = app.Services.CreateScope();
    ProductionDbContext context = scope.ServiceProvider.GetRequiredService<ProductionDbContext>();
    if (!context.Database.IsRelational())
    {
        return;
    }
    await context.Database.MigrateAsync().ConfigureAwait(false);
}

/// <summary>
/// Partial entry-point declaration enabling integration test access via WebApplicationFactory.
/// </summary>
public partial class Program;
