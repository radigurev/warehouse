import apiClient from '@shared/api/client';
import { createCrudApi } from '@shared/api/createCrudApi';
import type {
  QualityHoldDto,
  PlaceQualityHoldRequest,
  ReleaseQualityHoldRequest,
  SearchQualityHoldsRequest,
} from '@features/quality/types/quality';

const base = createCrudApi<
  QualityHoldDto,
  QualityHoldDto,
  PlaceQualityHoldRequest,
  never,
  SearchQualityHoldsRequest
>('/quality-holds');

export const searchQualityHolds = base.search;
export const getQualityHoldById = base.getById;
export const placeQualityHold = base.create;

export function releaseQualityHold(
  id: number,
  request: ReleaseQualityHoldRequest,
): Promise<QualityHoldDto> {
  return apiClient
    .post<QualityHoldDto>(`/quality-holds/${id}/release`, request)
    .then((r) => r.data);
}
