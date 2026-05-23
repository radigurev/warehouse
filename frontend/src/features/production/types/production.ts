// ---------------------------------------------------------------------------
// Enums (string unions matching backend C# enums)
// ---------------------------------------------------------------------------

export type ProductionOrderStatus =
  | 'Draft'
  | 'Released'
  | 'InProgress'
  | 'Completed'
  | 'Closed'
  | 'Cancelled';

export type ProductionOrderLineKind = 'Input' | 'Output';

export type ProductionEventType =
  | 'ProductionOrderCreated'
  | 'ProductionOrderReleased'
  | 'ProductionOrderStarted'
  | 'ProductionOrderCompleted'
  | 'ProductionOrderClosed'
  | 'ProductionOrderCancelled'
  | 'MaterialConsumed'
  | 'ProductionOutputRecorded'
  | 'WorkCenterCreated'
  | 'WorkCenterUpdated'
  | 'WorkCenterDeactivated';

export type ProductionEntityType =
  | 'ProductionOrder'
  | 'MaterialConsumption'
  | 'ProductionOutput'
  | 'WorkCenter';

// ---------------------------------------------------------------------------
// Work Center DTOs
// ---------------------------------------------------------------------------

export interface WorkCenterDto {
  id: number;
  code: string;
  name: string;
  warehouseId: number;
  warehouseName: string | null;
  description: string | null;
  capacityPerHour: number | null;
  notes: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

export interface WorkCenterDetailDto extends WorkCenterDto {
  modifiedAtUtc: string | null;
}

export interface CreateWorkCenterRequest {
  code: string;
  name: string;
  warehouseId: number;
  description?: string | null;
  capacityPerHour?: number | null;
  notes?: string | null;
}

export interface UpdateWorkCenterRequest {
  name: string;
  warehouseId: number;
  description?: string | null;
  capacityPerHour?: number | null;
  notes?: string | null;
}

export interface SearchWorkCentersRequest {
  name?: string | null;
  code?: string | null;
  warehouseId?: number | null;
  isActive?: boolean | null;
  sortBy?: string | null;
  sortDescending: boolean;
  page: number;
  pageSize: number;
}

// ---------------------------------------------------------------------------
// Production Order DTOs
// ---------------------------------------------------------------------------

export interface ProductionOrderDto {
  id: number;
  moNumber: string;
  parentProductId: number;
  parentProductName: string | null;
  bomId: number;
  workCenterId: number;
  workCenterName: string | null;
  destinationWarehouseId: number;
  status: string;
  plannedOutputQuantity: number;
  plannedStartDate: string | null;
  plannedEndDate: string | null;
  createdAtUtc: string;
}

export interface ProductionOrderDetailDto {
  id: number;
  moNumber: string;
  parentProductId: number;
  parentProductName: string | null;
  bomId: number;
  workCenterId: number;
  workCenterName: string | null;
  destinationWarehouseId: number;
  status: string;
  plannedOutputQuantity: number;
  plannedStartDate: string | null;
  plannedEndDate: string | null;
  notes: string | null;
  createdAtUtc: string;
  releasedAtUtc: string | null;
  startedAtUtc: string | null;
  completedAtUtc: string | null;
  closedAtUtc: string | null;
  cancelledAtUtc: string | null;
  lines: ProductionOrderLineDto[];
}

export interface ProductionOrderLineDto {
  id: number;
  productionOrderId: number;
  lineKind: string;
  productId: number;
  productName: string | null;
  plannedQuantity: number;
  consumedQuantity: number;
  producedQuantity: number;
  notes: string | null;
}

export interface CreateProductionOrderRequest {
  parentProductId: number;
  bomId: number;
  workCenterId: number;
  destinationWarehouseId: number;
  plannedOutputQuantity: number;
  plannedStartDate?: string | null;
  plannedEndDate?: string | null;
  notes?: string | null;
}

export interface UpdateProductionOrderRequest {
  workCenterId: number;
  destinationWarehouseId: number;
  plannedOutputQuantity: number;
  plannedStartDate?: string | null;
  plannedEndDate?: string | null;
  notes?: string | null;
}

export interface AddProductionOrderLineRequest {
  productId: number;
  plannedQuantity: number;
  notes?: string | null;
}

export interface UpdateProductionOrderLineRequest {
  plannedQuantity: number;
  notes?: string | null;
}

export interface SearchProductionOrdersRequest {
  moNumber?: string | null;
  status?: string | null;
  parentProductId?: number | null;
  workCenterId?: number | null;
  destinationWarehouseId?: number | null;
  dateFrom?: string | null;
  dateTo?: string | null;
  sortBy?: string | null;
  sortDescending: boolean;
  page: number;
  pageSize: number;
}

// ---------------------------------------------------------------------------
// Material Consumption DTOs
// ---------------------------------------------------------------------------

export interface MaterialConsumptionDto {
  id: number;
  productionOrderId: number;
  productionOrderNumber: string | null;
  productionOrderLineId: number;
  productId: number;
  productName: string | null;
  warehouseId: number;
  locationId: number | null;
  quantity: number;
  batchId: number | null;
  batchNumber: string | null;
  consumedByUserId: number;
  consumedAtUtc: string;
  notes: string | null;
}

export interface RecordMaterialConsumptionRequest {
  productionOrderLineId: number;
  productId: number;
  warehouseId?: number | null;
  locationId?: number | null;
  quantity: number;
  batchId?: number | null;
  notes?: string | null;
}

// ---------------------------------------------------------------------------
// Production Output DTOs
// ---------------------------------------------------------------------------

export interface ProductionOutputDto {
  id: number;
  productionOrderId: number;
  productionOrderNumber: string | null;
  productionOrderLineId: number;
  productId: number;
  productName: string | null;
  warehouseId: number;
  locationId: number | null;
  quantity: number;
  batchId: number | null;
  batchNumber: string | null;
  producedByUserId: number;
  producedAtUtc: string;
  notes: string | null;
}

export interface RecordProductionOutputRequest {
  productionOrderLineId: number;
  productId: number;
  warehouseId?: number | null;
  locationId?: number | null;
  quantity: number;
  batchId?: number | null;
  notes?: string | null;
}

// ---------------------------------------------------------------------------
// Production Event DTOs
// ---------------------------------------------------------------------------

export interface ProductionEventDto {
  id: number;
  eventType: string;
  entityType: string;
  entityId: number;
  userId: number;
  occurredAtUtc: string;
  payload: string | null;
  moNumber: string | null;
  workCenterName: string | null;
}

export interface SearchProductionEventsRequest {
  eventType?: string | null;
  entityType?: string | null;
  entityId?: number | null;
  userId?: number | null;
  moNumber?: string | null;
  dateFrom?: string | null;
  dateTo?: string | null;
  page: number;
  pageSize: number;
}
