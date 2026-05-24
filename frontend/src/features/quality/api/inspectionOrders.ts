import apiClient from '@shared/api/client';
import { createCrudApi } from '@shared/api/createCrudApi';
import type {
  InspectionOrderDto,
  InspectionOrderDetailDto,
  InspectionLineDto,
  TestExecutionDto,
  CreateInspectionOrderRequest,
  UpdateInspectionOrderRequest,
  AddInspectionLineRequest,
  UpdateInspectionLineRequest,
  RecordTestExecutionRequest,
  SearchInspectionOrdersRequest,
} from '@features/quality/types/quality';

const base = createCrudApi<
  InspectionOrderDto,
  InspectionOrderDetailDto,
  CreateInspectionOrderRequest,
  UpdateInspectionOrderRequest,
  SearchInspectionOrdersRequest
>('/inspection-orders');

export const searchInspectionOrders = base.search;
export const getInspectionOrderById = base.getById;
export const createInspectionOrder = base.create;
export const updateInspectionOrder = base.update;

export function startInspectionOrder(id: number): Promise<void> {
  return apiClient.post(`/inspection-orders/${id}/start`, {}).then(() => undefined);
}

export function completeInspectionOrder(id: number): Promise<void> {
  return apiClient.post(`/inspection-orders/${id}/complete`, {}).then(() => undefined);
}

export function closeInspectionOrder(id: number): Promise<void> {
  return apiClient.post(`/inspection-orders/${id}/close`, {}).then(() => undefined);
}

export function cancelInspectionOrder(id: number): Promise<void> {
  return apiClient.post(`/inspection-orders/${id}/cancel`, {}).then(() => undefined);
}

export function addInspectionLine(
  orderId: number,
  request: AddInspectionLineRequest,
): Promise<InspectionLineDto> {
  return apiClient
    .post<InspectionLineDto>(`/inspection-orders/${orderId}/lines`, request)
    .then((r) => r.data);
}

export function updateInspectionLine(
  orderId: number,
  lineId: number,
  request: UpdateInspectionLineRequest,
): Promise<InspectionLineDto> {
  return apiClient
    .put<InspectionLineDto>(`/inspection-orders/${orderId}/lines/${lineId}`, request)
    .then((r) => r.data);
}

export function deleteInspectionLine(orderId: number, lineId: number): Promise<void> {
  return apiClient
    .delete(`/inspection-orders/${orderId}/lines/${lineId}`)
    .then(() => undefined);
}

export function recordTestExecution(
  orderId: number,
  lineId: number,
  request: RecordTestExecutionRequest,
): Promise<TestExecutionDto> {
  return apiClient
    .post<TestExecutionDto>(
      `/inspection-orders/${orderId}/lines/${lineId}/executions`,
      request,
    )
    .then((r) => r.data);
}

export function listLineExecutions(
  orderId: number,
  lineId: number,
): Promise<TestExecutionDto[]> {
  return apiClient
    .get<TestExecutionDto[]>(`/inspection-orders/${orderId}/lines/${lineId}/executions`)
    .then((r) => r.data);
}
