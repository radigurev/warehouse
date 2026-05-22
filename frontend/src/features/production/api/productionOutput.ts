import apiClient from '@shared/api/client';
import type {
  ProductionOutputDto,
  RecordProductionOutputRequest,
} from '@features/production/types/production';

export function recordProductionOutput(
  moId: number,
  request: RecordProductionOutputRequest,
): Promise<ProductionOutputDto> {
  return apiClient
    .post<ProductionOutputDto>(`/production-orders/${moId}/output`, request)
    .then((r) => r.data);
}

export function listProductionOutput(moId: number): Promise<ProductionOutputDto[]> {
  return apiClient
    .get<ProductionOutputDto[]>(`/production-orders/${moId}/output`)
    .then((r) => r.data);
}
