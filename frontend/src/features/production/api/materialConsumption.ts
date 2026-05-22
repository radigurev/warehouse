import apiClient from '@shared/api/client';
import type {
  MaterialConsumptionDto,
  RecordMaterialConsumptionRequest,
} from '@features/production/types/production';

export function recordMaterialConsumption(
  moId: number,
  request: RecordMaterialConsumptionRequest,
): Promise<MaterialConsumptionDto> {
  return apiClient
    .post<MaterialConsumptionDto>(`/production-orders/${moId}/consumption`, request)
    .then((r) => r.data);
}

export function listMaterialConsumption(moId: number): Promise<MaterialConsumptionDto[]> {
  return apiClient
    .get<MaterialConsumptionDto[]>(`/production-orders/${moId}/consumption`)
    .then((r) => r.data);
}
