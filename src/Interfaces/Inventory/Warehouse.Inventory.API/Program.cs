using FluentValidation;
using FluentValidation.AspNetCore;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using NLog;
using NLog.Web;
using Warehouse.Auth.AspNetCore;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Extensions;
using Warehouse.Inventory.API.Consumers;
using Warehouse.Inventory.API.Interfaces;
using Warehouse.Inventory.API.Interfaces.Products;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.Inventory.API.Interfaces.Stocktake;
using Warehouse.Inventory.API.Interfaces.Warehouse;
using Warehouse.Inventory.API.Services;
using Warehouse.Inventory.API.Services.Products;
using Warehouse.Inventory.API.Services.Stock;
using Warehouse.Inventory.API.Services.Stocktake;
using Warehouse.Inventory.API.Services.Warehouse;
using Warehouse.Common.Validation;
using Warehouse.Common.Workflow;
using Warehouse.Inventory.API.Validators.Chain;
using Warehouse.Inventory.API.Workflow.Adjustment;
using Warehouse.Inventory.API.Workflow.Stocktake;
using Warehouse.Inventory.API.Workflow.Transfer;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.Requests.Inventory;
using Warehouse.Mapping.Profiles.Inventory;

NLog.Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

try
{
    logger.Info("Starting Warehouse.Inventory.API");

    WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    ConfigureServices(builder);

    WebApplication app = builder.Build();

    app.UseWarehousePipeline("Warehouse Inventory API v1");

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
    services.AddWarehouseSwagger("Warehouse Inventory API", "Inventory management service for the Warehouse system.");
    ConfigureFluentValidation(services);
    ConfigureAutoMapper(services);
    services.AddWarehouseHealthChecks(configuration);
    services.AddWarehouseRedisCache(configuration);
    services.AddWarehouseMessageBus(configuration, bus =>
    {
        bus.AddConsumer<GoodsReceiptCompletedConsumer>();
        bus.AddConsumer<GoodsReceiptLineAcceptedConsumer>();
        bus.AddConsumer<MaterialConsumedEventConsumer>();
        bus.AddConsumer<ProductionOutputEventConsumer>();
        bus.AddConsumer<InventoryStockEventsConsumer>((_, consumer) => consumer.UseMessageRetry(retry =>
                retry.Intervals(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15))))
            .Endpoint(endpoint => endpoint.ConcurrentMessageLimit = 1);
    });
    services.AddSequenceGenerator<InventoryDbContext>();
    services.AddWarehouseTracing(configuration, "warehouse-inventory-api");
    ConfigureApplicationServices(services);

    services.AddControllers();
    services.AddEndpointsApiExplorer();
}

static void ConfigureDatabase(IServiceCollection services, IConfiguration configuration)
{
    string connectionString = configuration.GetConnectionString("WarehouseDb")!;

    services.AddDbContext<InventoryDbContext>(options =>
        options.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(typeof(InventoryDbContext).Assembly.GetName().Name)));
}

static void ConfigureFluentValidation(IServiceCollection services)
{
    services.AddFluentValidationAutoValidation();
    services.AddValidatorsFromAssemblyContaining<Program>();
}

static void ConfigureAutoMapper(IServiceCollection services)
{
    services.AddAutoMapper(typeof(InventoryMappingProfile).Assembly);
}

static void ConfigureApplicationServices(IServiceCollection services)
{
    services.AddScoped<IReceiptStockIntakeService, ReceiptStockIntakeService>();
    services.AddScoped<IProductService, ProductService>();
    services.AddScoped<IProductCategoryService, ProductCategoryService>();
    services.AddScoped<IUnitOfMeasureService, UnitOfMeasureService>();
    services.AddScoped<IWarehouseService, WarehouseService>();
    services.AddScoped<IZoneService, ZoneService>();
    services.AddScoped<IStorageLocationService, StorageLocationService>();
    services.AddScoped<IBomService, BomService>();
    services.AddScoped<IProductAccessoryService, ProductAccessoryService>();
    services.AddScoped<IProductSubstituteService, ProductSubstituteService>();
    services.AddScoped<IStockLevelService, StockLevelService>();
    services.AddScoped<IStockMovementService, StockMovementService>();
    services.AddScoped<IChainValidator<RecordStockMovementRequest>, ProductExistsValidator>();
    services.AddScoped<IChainValidator<RecordStockMovementRequest>, BatchTrackingValidator>();
    services.AddScoped<IChainValidator<RecordStockMovementRequest>, WarehouseExistsValidator>();
    services.AddScoped<IChainValidator<RecordStockMovementRequest>, SufficientStockValidator>();
    services.AddScoped<ValidationChain<RecordStockMovementRequest>>();
    services.AddScoped<IBatchService, BatchService>();
    services.AddScoped<IInventoryAdjustmentService, InventoryAdjustmentService>();
    services.AddScoped<IWarehouseTransferService, WarehouseTransferService>();
    services.AddScoped<IStocktakeSessionService, StocktakeSessionService>();
    services.AddScoped<IStocktakeCountService, StocktakeCountService>();

    ConfigureWorkflowEngines(services);
}

static void ConfigureWorkflowEngines(IServiceCollection services)
{
    services.AddSingleton<IWorkflowState<InventoryAdjustment>, AdjustmentPendingState>();
    services.AddSingleton<IWorkflowState<InventoryAdjustment>, AdjustmentApprovedState>();
    services.AddSingleton<IWorkflowState<InventoryAdjustment>, AdjustmentRejectedState>();
    services.AddSingleton<IWorkflowState<InventoryAdjustment>, AdjustmentAppliedState>();
    services.AddSingleton<IWorkflowEngine<InventoryAdjustment>, WorkflowEngine<InventoryAdjustment>>();

    services.AddSingleton<IWorkflowState<WarehouseTransfer>, TransferDraftState>();
    services.AddSingleton<IWorkflowState<WarehouseTransfer>, TransferCompletedState>();
    services.AddSingleton<IWorkflowState<WarehouseTransfer>, TransferCancelledState>();
    services.AddSingleton<IWorkflowEngine<WarehouseTransfer>, WorkflowEngine<WarehouseTransfer>>();

    services.AddSingleton<IWorkflowState<StocktakeSession>, SessionDraftState>();
    services.AddSingleton<IWorkflowState<StocktakeSession>, SessionInProgressState>();
    services.AddSingleton<IWorkflowState<StocktakeSession>, SessionCompletedState>();
    services.AddSingleton<IWorkflowState<StocktakeSession>, SessionCancelledState>();
    services.AddSingleton<IWorkflowEngine<StocktakeSession>, WorkflowEngine<StocktakeSession>>();
}
