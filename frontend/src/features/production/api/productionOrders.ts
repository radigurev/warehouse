import apiClient from '@shared/api/client';
import { createCrudApi } from '@shared/api/createCrudApi';
import type {
  ProductionOrderDto,
  ProductionOrderDetailDto,
  ProductionOrderLineDto,
  CreateProductionOrderRequest,
  UpdateProductionOrderRequest,
  AddProductionOrderLineRequest,
  UpdateProductionOrderLineRequest,
  SearchProductionOrdersRequest,
} from '@features/production/types/production';

const base = createCrudApi<
  ProductionOrderDto,
  ProductionOrderDetailDto,
  CreateProductionOrderRequest,
  UpdateProductionOrderRequest,
  SearchProductionOrdersRequest
>('/production-orders');

export const searchProductionOrders = base.search;
export const getProductionOrderById = base.getById;
export const createProductionOrder = base.create;
export const updateProductionOrder = base.update;

export function releaseProductionOrder(id: number): Promise<void> {
  return apiClient.post(`/production-orders/${id}/release`, {}).then(() => undefined);
}

export function startProductionOrder(id: number): Promise<void> {
  return apiClient.post(`/production-orders/${id}/start`, {}).then(() => undefined);
}

export function completeProductionOrder(id: number): Promise<void> {
  return apiClient.post(`/production-orders/${id}/complete`, {}).then(() => undefined);
}

export function closeProductionOrder(id: number): Promise<void> {
  return apiClient.post(`/production-orders/${id}/close`, {}).then(() => undefined);
}

export function cancelProductionOrder(id: number): Promise<void> {
  return apiClient.post(`/production-orders/${id}/cancel`, {}).then(() => undefined);
}

export function addProductionOrderLine(
  moId: number,
  request: AddProductionOrderLineRequest,
): Promise<ProductionOrderLineDto> {
  return apiClient
    .post<ProductionOrderLineDto>(`/production-orders/${moId}/lines`, request)
    .then((r) => r.data);
}

export function updateProductionOrderLine(
  moId: number,
  lineId: number,
  request: UpdateProductionOrderLineRequest,
): Promise<ProductionOrderLineDto> {
  return apiClient
    .put<ProductionOrderLineDto>(`/production-orders/${moId}/lines/${lineId}`, request)
    .then((r) => r.data);
}

export function deleteProductionOrderLine(moId: number, lineId: number): Promise<void> {
  return apiClient.delete(`/production-orders/${moId}/lines/${lineId}`).then(() => undefined);
}
