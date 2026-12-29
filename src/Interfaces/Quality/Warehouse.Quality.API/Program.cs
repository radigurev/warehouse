using FluentValidation;
using FluentValidation.AspNetCore;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using NLog;
using NLog.Web;
using Warehouse.Infrastructure.Clients;
using Warehouse.Auth.AspNetCore;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Extensions;
using Warehouse.Mapping.Profiles.Quality;
using Warehouse.Quality.API.Consumers;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.API.Services;
using Warehouse.Quality.DBModel;
using Warehouse.ServiceModel.Clients;

NLog.Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

try
{
    logger.Info("Starting Warehouse.Quality.API");

    WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    ConfigureServices(builder);

    WebApplication app = builder.Build();

    app.UseWarehousePipeline("Warehouse Quality API v1");

    await EnsureQualitySchemaAsync(app);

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
    services.AddWarehouseSwagger("Warehouse Quality API", "Quality operations service for the Warehouse system (SDD-QUAL-001).");
    ConfigureFluentValidation(services);
    ConfigureAutoMapper(services);
    services.AddWarehouseHealthChecks(configuration);
    services.AddWarehouseRedisCache(configuration);
    services.AddWarehouseMessageBus(configuration, bus =>
    {
        bus.AddConsumer<GoodsReceiptCompletedEventConsumer>((context, consumer) =>
        {
            consumer.UseMessageRetry(ConfigureRetry);
            consumer.UseInMemoryOutbox(context);
        });
        bus.AddConsumer<ProductionOutputInspectionConsumer>((context, consumer) =>
        {
            consumer.UseMessageRetry(ConfigureRetry);
            consumer.UseInMemoryOutbox(context);
        });
    });
    services.AddSequenceGenerator<QualityDbContext>();
    services.AddWarehouseTracing(configuration, "warehouse-quality-api");
    services.AddWarehouseFeatureFlags();
    ConfigureCrossServiceClients(services, configuration);
    ConfigureApplicationServices(services);

    services.AddControllers();
    services.AddWarehouseModelBindingProblemDetails();
    services.AddEndpointsApiExplorer();
}

static void ConfigureRetry(IRetryConfigurator retry)
{
    retry.Intervals(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15));
}

static void ConfigureDatabase(IServiceCollection services, IConfiguration configuration)
{
    string connectionString = configuration.GetConnectionString("WarehouseDb")!;

    services.AddDbContext<QualityDbContext>(options =>
        options.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(typeof(QualityDbContext).Assembly.GetName().Name)));
}

static void ConfigureFluentValidation(IServiceCollection services)
{
    services.AddFluentValidationAutoValidation();
    services.AddValidatorsFromAssemblyContaining<Program>();
}

static void ConfigureAutoMapper(IServiceCollection services)
{
    services.AddAutoMapper(typeof(QualityMappingProfile).Assembly);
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
    services.AddScoped<IQualityEventService, QualityEventService>();
    services.AddScoped<IQualityPublishEndpointWrapper, QualityPublishEndpointWrapper>();
    services.AddScoped<IQualityTestService, QualityTestService>();
    services.AddScoped<IInspectionOrderService, InspectionOrderService>();
    services.AddScoped<ITestExecutionService, TestExecutionService>();
    services.AddScoped<IQualityHoldService, QualityHoldService>();
    services.AddScoped<IProductQualityTestRequirementService, ProductQualityTestRequirementService>();
}

static async Task EnsureQualitySchemaAsync(WebApplication app)
{
    using IServiceScope scope = app.Services.CreateScope();
    QualityDbContext context = scope.ServiceProvider.GetRequiredService<QualityDbContext>();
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
