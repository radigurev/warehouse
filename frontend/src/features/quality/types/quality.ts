// ---------------------------------------------------------------------------
// Enums (string unions matching backend C# enums — SDD-QUAL-001 §2)
// ---------------------------------------------------------------------------

export type MeasurementKind = 'Numeric' | 'Boolean' | 'Visual';

export type QualityTestStatus = 'Draft' | 'Active' | 'Retired';

export type InspectionOrderStatus =
  | 'Draft'
  | 'InProgress'
  | 'Completed'
  | 'Closed'
  | 'Cancelled';

export type InspectionOrderResult = 'Passed' | 'Failed' | 'Inconclusive';

export type TriggerSource = 'Manual' | 'GoodsReceipt' | 'ProductionOutput';

export type SourceReferenceType = 'GoodsReceipt' | 'ProductionOrder' | 'None';

export type TestExecutionOutcome = 'Passed' | 'Failed' | 'Inconclusive';

export type QualityHoldStatus = 'Active' | 'Released';

export type QualityEntityType =
  | 'QualityTest'
  | 'InspectionOrder'
  | 'InspectionLine'
  | 'TestExecution'
  | 'QualityHold';

export type QualityEventType =
  | 'QualityTestCreated'
  | 'QualityTestUpdated'
  | 'QualityTestActivated'
  | 'QualityTestRetired'
  | 'QualityTestNewVersionCreated'
  | 'InspectionOrderCreated'
  | 'InspectionLineAdded'
  | 'InspectionLineUpdated'
  | 'InspectionLineRemoved'
  | 'InspectionOrderStarted'
  | 'InspectionOrderCompleted'
  | 'InspectionOrderClosed'
  | 'InspectionOrderCancelled'
  | 'TestExecuted'
  | 'QualityHoldPlaced'
  | 'QualityHoldReleased';

// ---------------------------------------------------------------------------
// Acceptance Criteria (kind-aware) — SDD-QUAL-001 §2.1.2
// ---------------------------------------------------------------------------

export interface NumericAcceptanceCriteria {
  min?: number | null;
  max?: number | null;
  target?: number | null;
  decimalPlaces?: number | null;
}

export interface BooleanAcceptanceCriteria {
  expectedValue: boolean;
  expectedLabel?: string | null;
}

export type AcceptanceCriteria =
  | NumericAcceptanceCriteria
  | BooleanAcceptanceCriteria
  | Record<string, never>;

// ---------------------------------------------------------------------------
// Quality Test DTOs
// ---------------------------------------------------------------------------

export interface QualityTestDto {
  id: number;
  code: string;
  version: number;
  name: string;
  description: string | null;
  measurementKind: string;
  unitOfMeasure: string | null;
  status: string;
  acceptanceCriteriaJson: string | null;
  createdAtUtc: string;
  activatedAtUtc: string | null;
  retiredAtUtc: string | null;
}

export interface CreateQualityTestRequest {
  code?: string | null;
  name: string;
  description?: string | null;
  measurementKind: MeasurementKind;
  unitOfMeasure?: string | null;
  acceptanceCriteriaJson: string;
}

export interface UpdateQualityTestRequest {
  name: string;
  description?: string | null;
  unitOfMeasure?: string | null;
  acceptanceCriteriaJson: string;
}

export interface SearchQualityTestsRequest {
  code?: string | null;
  name?: string | null;
  measurementKind?: string | null;
  status?: string | null;
  activeOnly?: boolean | null;
  sortBy?: string | null;
  sortDescending: boolean;
  page: number;
  pageSize: number;
}

export type QualityTestRequirementScope = 'GoodsReceipt' | 'ProductionOutput' | 'Both';

export interface ProductQualityTestRequirementDto {
  id: number;
  productId: number;
  qualityTestId: number;
  qualityTestCode: string;
  qualityTestName: string;
  requiredOn: QualityTestRequirementScope;
  isActive: boolean;
  createdAtUtc: string;
  deactivatedAtUtc: string | null;
}

export interface LinkProductQualityTestRequest {
  qualityTestId: number;
  requiredOn: QualityTestRequirementScope;
}

// ---------------------------------------------------------------------------
// Inspection Order DTOs
// ---------------------------------------------------------------------------

export interface InspectionOrderDto {
  id: number;
  inspectionOrderNumber: string;
  triggerSource: string;
  sourceReferenceType: string | null;
  sourceReferenceId: number | null;
  warehouseId: number;
  warehouseName: string | null;
  status: string;
  aggregateResult: string;
  createdAtUtc: string;
}

export interface InspectionOrderDetailDto extends InspectionOrderDto {
  sourceEventId: string | null;
  notes: string | null;
  lines: InspectionLineDto[];
  startedAtUtc: string | null;
  completedAtUtc: string | null;
  closedAtUtc: string | null;
  cancelledAtUtc: string | null;
}

export interface InspectionLineDto {
  id: number;
  inspectionOrderId: number;
  qualityTestId: number;
  qualityTestCode: string | null;
  qualityTestVersion: number;
  qualityTestName: string | null;
  measurementKind: string;
  productId: number;
  productName: string | null;
  batchId: number | null;
  batchNumber: string | null;
  locationId: number | null;
  sampledQuantity: number;
  executionStatus: string;
  lineResult: string;
  notes: string | null;
  createdAtUtc: string;
}

export interface CreateInspectionOrderRequest {
  triggerSource: TriggerSource;
  sourceReferenceType?: SourceReferenceType | null;
  sourceReferenceId?: number | null;
  warehouseId: number;
  notes?: string | null;
  lines: AddInspectionLineRequest[];
}

export interface UpdateInspectionOrderRequest {
  warehouseId: number;
  notes?: string | null;
}

export interface AddInspectionLineRequest {
  qualityTestId: number;
  productId: number;
  batchId?: number | null;
  locationId?: number | null;
  sampledQuantity: number;
  notes?: string | null;
}

export interface UpdateInspectionLineRequest {
  sampledQuantity: number;
  locationId?: number | null;
  notes?: string | null;
}

export interface SearchInspectionOrdersRequest {
  inspectionOrderNumber?: string | null;
  status?: string | null;
  triggerSource?: string | null;
  sourceReferenceType?: string | null;
  sourceReferenceId?: number | null;
  warehouseId?: number | null;
  productId?: number | null;
  batchId?: number | null;
  result?: string | null;
  dateFrom?: string | null;
  dateTo?: string | null;
  sortBy?: string | null;
  sortDescending: boolean;
  page: number;
  pageSize: number;
}

// ---------------------------------------------------------------------------
// Test Execution DTOs
// ---------------------------------------------------------------------------

export interface TestExecutionDto {
  id: number;
  inspectionOrderId: number;
  inspectionLineId: number;
  qualityTestId: number;
  measurementKindSnapshot: string;
  numericValue: number | null;
  booleanValue: boolean | null;
  visualPassed: boolean | null;
  outcome: string;
  notes: string | null;
  executedAtUtc: string;
  executedByUserId: number;
}

export interface RecordTestExecutionRequest {
  numericValue?: number | null;
  booleanValue?: boolean | null;
  visualPassed?: boolean | null;
  outcome?: TestExecutionOutcome | null;
  notes?: string | null;
}

// ---------------------------------------------------------------------------
// Quality Hold DTOs
// ---------------------------------------------------------------------------

export interface QualityHoldDto {
  id: number;
  productId: number;
  productName: string | null;
  batchId: number;
  batchNumber: string | null;
  warehouseId: number;
  warehouseName: string | null;
  locationId: number | null;
  reason: string;
  inspectionOrderId: number | null;
  inspectionOrderNumber: string | null;
  notes: string | null;
  status: string;
  placedAtUtc: string;
  placedByUserId: number;
  releasedAtUtc: string | null;
  releasedByUserId: number | null;
  releaseReason: string | null;
}

export interface PlaceQualityHoldRequest {
  productId: number;
  batchId: number;
  warehouseId: number;
  locationId?: number | null;
  reason: string;
  inspectionOrderId?: number | null;
  notes?: string | null;
}

export interface ReleaseQualityHoldRequest {
  releaseReason?: string | null;
}

export interface SearchQualityHoldsRequest {
  status?: string | null;
  productId?: number | null;
  batchId?: number | null;
  warehouseId?: number | null;
  locationId?: number | null;
  inspectionOrderId?: number | null;
  placedFromUtc?: string | null;
  placedToUtc?: string | null;
  placedByUserId?: number | null;
  sortBy?: string | null;
  sortDescending: boolean;
  page: number;
  pageSize: number;
}

// ---------------------------------------------------------------------------
// Quality Event DTOs
// ---------------------------------------------------------------------------

export interface QualityEventDto {
  id: number;
  eventType: string;
  entityType: string;
  entityId: number;
  userId: number;
  occurredAtUtc: string;
  payload: string | null;
  inspectionOrderNumber: string | null;
  qualityTestCode: string | null;
  correlationId: string | null;
}

export interface SearchQualityEventsRequest {
  eventType?: string | null;
  entityType?: string | null;
  entityId?: number | null;
  userId?: number | null;
  inspectionOrderNumber?: string | null;
  qualityTestCode?: string | null;
  correlationId?: string | null;
  dateFrom?: string | null;
  dateTo?: string | null;
  page: number;
  pageSize: number;
}
