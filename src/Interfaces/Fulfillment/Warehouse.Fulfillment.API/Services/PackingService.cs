using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Enums;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Fulfillment.API.Interfaces;
using Warehouse.Fulfillment.DBModel;
using Warehouse.Fulfillment.DBModel.Models;
using Warehouse.Infrastructure.Services;
using Warehouse.ServiceModel.DTOs.Fulfillment;
using Warehouse.ServiceModel.Requests.Fulfillment;

namespace Warehouse.Fulfillment.API.Services;

/// <summary>
/// Implements packing operations: create/update/remove parcels, add/remove items.
/// <para>See <see cref="IPackingService"/>.</para>
/// </summary>
public sealed class PackingService : BaseEntityService<FulfillmentDbContext>, IPackingService
{
    private readonly IFulfillmentEventService _eventService;
    private readonly IFulfillmentLookupResolver _lookupResolver;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public PackingService(
        FulfillmentDbContext context,
        IMapper mapper,
        IFulfillmentEventService eventService,
        IFulfillmentLookupResolver lookupResolver)
        : base(context, mapper)
    {
        _eventService = eventService;
        _lookupResolver = lookupResolver;
    }

    /// <inheritdoc />
    public async Task<Result<ParcelDto>> CreateParcelAsync(int soId, CreateParcelRequest request, int userId, CancellationToken cancellationToken)
    {
        SalesOrder? so = await Context.SalesOrders.FirstOrDefaultAsync(s => s.Id == soId, cancellationToken).ConfigureAwait(false);
        if (so is null) return Result<ParcelDto>.Failure("SO_NOT_FOUND", "Sales order not found.", 404);

        bool hasCompletedPicks = await Context.PickLists.AnyAsync(pl => pl.SalesOrderId == soId && pl.Status == nameof(PickListStatus.Completed), cancellationToken).ConfigureAwait(false);
        if (so.Status != nameof(SalesOrderStatus.Picking) && so.Status != nameof(SalesOrderStatus.Packed))
            return Result<ParcelDto>.Failure("SO_NOT_PACKABLE", "Sales order is not in a packable status.", 409);
        if (so.Status == nameof(SalesOrderStatus.Picking) && !hasCompletedPicks)
            return Result<ParcelDto>.Failure("SO_NOT_PACKABLE", "Sales order is not in a packable status.", 409);

        string parcelNumber = await GenerateParcelNumberAsync(cancellationToken).ConfigureAwait(false);

        Parcel parcel = new()
        {
            ParcelNumber = parcelNumber, SalesOrderId = soId, Weight = request.Weight,
            Length = request.Length, Width = request.Width, Height = request.Height,
            TrackingNumber = request.TrackingNumber, Notes = request.Notes,
            CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = userId
        };

        Context.Parcels.Add(parcel);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _eventService.RecordEventAsync("ParcelCreated", "Parcel", parcel.Id, userId, null, cancellationToken).ConfigureAwait(false);

        ParcelDto dto = Mapper.Map<ParcelDto>(parcel);
        dto = await EnrichParcelDtoAsync(dto, cancellationToken).ConfigureAwait(false);
        return Result<ParcelDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<ParcelDto>> GetParcelByIdAsync(int soId, int parcelId, CancellationToken cancellationToken)
    {
        Parcel? parcel = await Context.Parcels.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == parcelId && p.SalesOrderId == soId, cancellationToken).ConfigureAwait(false);
        if (parcel is null) return Result<ParcelDto>.Failure("PARCEL_NOT_FOUND", "Parcel not found.", 404);
        ParcelDto dto = Mapper.Map<ParcelDto>(parcel);
        dto = await EnrichParcelDtoAsync(dto, cancellationToken).ConfigureAwait(false);
        return Result<ParcelDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ParcelDto>>> ListParcelsAsync(int soId, CancellationToken cancellationToken)
    {
        List<Parcel> parcels = await Context.Parcels.Include(p => p.Items).Where(p => p.SalesOrderId == soId).AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ParcelDto> dtos = Mapper.Map<IReadOnlyList<ParcelDto>>(parcels);
        dtos = await EnrichParcelDtosAsync(dtos, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ParcelDto>>.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<ParcelDto>> UpdateParcelAsync(int soId, int parcelId, UpdateParcelRequest request, CancellationToken cancellationToken)
    {
        SalesOrder? so = await Context.SalesOrders.FirstOrDefaultAsync(s => s.Id == soId, cancellationToken).ConfigureAwait(false);
        if (so is null) return Result<ParcelDto>.Failure("SO_NOT_FOUND", "Sales order not found.", 404);
        if (so.Status == nameof(SalesOrderStatus.Shipped) || so.Status == nameof(SalesOrderStatus.Completed))
            return Result<ParcelDto>.Failure("PARCEL_NOT_EDITABLE", "Parcel cannot be edited after shipment dispatch.", 409);

        Parcel? parcel = await Context.Parcels.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == parcelId && p.SalesOrderId == soId, cancellationToken).ConfigureAwait(false);
        if (parcel is null) return Result<ParcelDto>.Failure("PARCEL_NOT_FOUND", "Parcel not found.", 404);

        parcel.Weight = request.Weight; parcel.Length = request.Length; parcel.Width = request.Width; parcel.Height = request.Height;
        parcel.TrackingNumber = request.TrackingNumber; parcel.Notes = request.Notes; parcel.ModifiedAtUtc = DateTime.UtcNow;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        ParcelDto dto = Mapper.Map<ParcelDto>(parcel);
        dto = await EnrichParcelDtoAsync(dto, cancellationToken).ConfigureAwait(false);
        return Result<ParcelDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> RemoveParcelAsync(int soId, int parcelId, CancellationToken cancellationToken)
    {
        SalesOrder? so = await Context.SalesOrders.Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == soId, cancellationToken).ConfigureAwait(false);
        if (so is null) return Result.Failure("SO_NOT_FOUND", "Sales order not found.", 404);
        if (so.Status == nameof(SalesOrderStatus.Shipped) || so.Status == nameof(SalesOrderStatus.Completed))
            return Result.Failure("PARCEL_NOT_EDITABLE", "Parcel cannot be edited after shipment dispatch.", 409);

        Parcel? parcel = await Context.Parcels.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == parcelId && p.SalesOrderId == soId, cancellationToken).ConfigureAwait(false);
        if (parcel is null) return Result.Failure("PARCEL_NOT_FOUND", "Parcel not found.", 404);

        foreach (ParcelItem item in parcel.Items)
        {
            SalesOrderLine? soLine = so.Lines.FirstOrDefault(l => l.ProductId == item.ProductId);
            if (soLine is not null) soLine.PackedQuantity -= item.Quantity;
        }

        Context.Parcels.Remove(parcel);
        UpdatePackingStatus(so);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<ParcelItemDto>> AddItemAsync(int soId, int parcelId, AddParcelItemRequest request, CancellationToken cancellationToken)
    {
        SalesOrder? so = await Context.SalesOrders.Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == soId, cancellationToken).ConfigureAwait(false);
        if (so is null) return Result<ParcelItemDto>.Failure(FulfillmentErrorCodes.SoNotFound, "Sales order not found.", 404);
        if (so.Status == nameof(SalesOrderStatus.Shipped) || so.Status == nameof(SalesOrderStatus.Completed))
            return Result<ParcelItemDto>.Failure(FulfillmentErrorCodes.ParcelNotEditable, "Parcel cannot be edited after shipment dispatch.", 409);

        Parcel? parcel = await Context.Parcels.FirstOrDefaultAsync(p => p.Id == parcelId && p.SalesOrderId == soId, cancellationToken).ConfigureAwait(false);
        if (parcel is null) return Result<ParcelItemDto>.Failure("PARCEL_NOT_FOUND", "Parcel not found.", 404);

        PickListLine? pickLine = await Context.PickListLines.FirstOrDefaultAsync(l => l.Id == request.PickListLineId, cancellationToken).ConfigureAwait(false);
        if (pickLine is null || pickLine.Status != nameof(PickListStatus.Completed))
            return Result<ParcelItemDto>.Failure("INVALID_PICK_LINE", "The specified pick list line has not been picked or does not exist.", 400);

        decimal totalPickedForProduct = await Context.PickListLines.Where(l => l.PickList.SalesOrderId == soId && l.ProductId == request.ProductId && l.Status == nameof(PickListStatus.Completed)).SumAsync(l => l.ActualQuantity ?? 0, cancellationToken).ConfigureAwait(false);
        decimal totalPackedForProduct = await Context.ParcelItems.Where(pi => pi.Parcel.SalesOrderId == soId && pi.ProductId == request.ProductId).SumAsync(pi => pi.Quantity, cancellationToken).ConfigureAwait(false);

        if (totalPackedForProduct + request.Quantity > totalPickedForProduct)
            return Result<ParcelItemDto>.Failure("OVER_PACK", "Packed quantity exceeds the picked quantity for this product.", 409);

        ParcelItem item = new() { ParcelId = parcelId, PickListLineId = request.PickListLineId, ProductId = request.ProductId, Quantity = request.Quantity };
        Context.ParcelItems.Add(item);

        SalesOrderLine? soLine = so.Lines.FirstOrDefault(l => l.ProductId == request.ProductId);
        if (soLine is not null) soLine.PackedQuantity += request.Quantity;

        UpdatePackingStatus(so);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        ParcelItemDto dto = Mapper.Map<ParcelItemDto>(item);
        dto = await EnrichParcelItemDtoAsync(dto, cancellationToken).ConfigureAwait(false);
        return Result<ParcelItemDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> RemoveItemAsync(int soId, int parcelId, int itemId, CancellationToken cancellationToken)
    {
        SalesOrder? so = await Context.SalesOrders.Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == soId, cancellationToken).ConfigureAwait(false);
        if (so is null) return Result.Failure(FulfillmentErrorCodes.SoNotFound, "Sales order not found.", 404);
        if (so.Status == nameof(SalesOrderStatus.Shipped) || so.Status == nameof(SalesOrderStatus.Completed))
            return Result.Failure(FulfillmentErrorCodes.ParcelNotEditable, "Parcel cannot be edited after shipment dispatch.", 409);

        ParcelItem? item = await Context.ParcelItems.FirstOrDefaultAsync(pi => pi.Id == itemId && pi.ParcelId == parcelId && pi.Parcel.SalesOrderId == soId, cancellationToken).ConfigureAwait(false);
        if (item is null) return Result.Failure("PARCEL_NOT_FOUND", "Parcel item not found.", 404);

        SalesOrderLine? soLine = so.Lines.FirstOrDefault(l => l.ProductId == item.ProductId);
        if (soLine is not null) soLine.PackedQuantity -= item.Quantity;

        Context.ParcelItems.Remove(item);
        UpdatePackingStatus(so);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    /// <summary>
    /// Enriches a single parcel DTO's item list with product code/name from the Inventory schema.
    /// </summary>
    private async Task<ParcelDto> EnrichParcelDtoAsync(ParcelDto dto, CancellationToken cancellationToken)
    {
        if (dto.Items.Count == 0) return dto;

        IReadOnlyCollection<int> productIds = dto.Items.Select(i => i.ProductId).Distinct().ToArray();
        IReadOnlyDictionary<int, (string Code, string Name)> products =
            await _lookupResolver.ResolveProductsAsync(productIds, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<ParcelItemDto> enrichedItems = dto.Items
            .Select(item => EnrichItem(item, products))
            .ToArray();

        return dto with { Items = enrichedItems };
    }

    /// <summary>
    /// Batch-enriches a list of parcel DTOs in a single Inventory lookup call.
    /// </summary>
    private async Task<IReadOnlyList<ParcelDto>> EnrichParcelDtosAsync(
        IReadOnlyList<ParcelDto> dtos,
        CancellationToken cancellationToken)
    {
        if (dtos.Count == 0) return dtos;

        IReadOnlyCollection<int> productIds = dtos.SelectMany(p => p.Items.Select(i => i.ProductId)).Distinct().ToArray();
        IReadOnlyDictionary<int, (string Code, string Name)> products =
            await _lookupResolver.ResolveProductsAsync(productIds, cancellationToken).ConfigureAwait(false);

        return dtos
            .Select(p => p with { Items = p.Items.Select(item => EnrichItem(item, products)).ToArray() })
            .ToArray();
    }

    /// <summary>
    /// Enriches a single parcel item DTO with product code/name from the Inventory schema.
    /// </summary>
    private async Task<ParcelItemDto> EnrichParcelItemDtoAsync(ParcelItemDto dto, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<int, (string Code, string Name)> products =
            await _lookupResolver.ResolveProductsAsync(new[] { dto.ProductId }, cancellationToken).ConfigureAwait(false);
        return EnrichItem(dto, products);
    }

    /// <summary>
    /// Returns a copy of the parcel item with product code/name hydrated from the lookup.
    /// </summary>
    private static ParcelItemDto EnrichItem(
        ParcelItemDto item,
        IReadOnlyDictionary<int, (string Code, string Name)> products)
    {
        if (!products.TryGetValue(item.ProductId, out (string Code, string Name) info))
            return item;
        return item with { ProductCode = info.Code, ProductName = info.Name };
    }

    /// <summary>
    /// Sets an order in Picking or Packed to Packed when every line is fully packed, otherwise to Picking.
    /// </summary>
    private static void UpdatePackingStatus(SalesOrder so)
    {
        if (so.Status != nameof(SalesOrderStatus.Picking) && so.Status != nameof(SalesOrderStatus.Packed)) return;

        bool allPacked = so.Lines.All(l => l.PackedQuantity >= l.OrderedQuantity);
        so.Status = allPacked ? nameof(SalesOrderStatus.Packed) : nameof(SalesOrderStatus.Picking);
    }

    private async Task<string> GenerateParcelNumberAsync(CancellationToken cancellationToken)
    {
        string datePrefix = $"PKG-{DateTime.UtcNow:yyyyMMdd}-";
        int count = await Context.Parcels.CountAsync(p => p.ParcelNumber.StartsWith(datePrefix), cancellationToken).ConfigureAwait(false);
        return $"{datePrefix}{(count + 1):D4}";
    }
}
