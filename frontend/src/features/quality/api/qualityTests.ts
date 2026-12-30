import apiClient from '@shared/api/client';
import { createCrudApi } from '@shared/api/createCrudApi';
import type {
  QualityTestDto,
  CreateQualityTestRequest,
  UpdateQualityTestRequest,
  SearchQualityTestsRequest,
  ProductQualityTestRequirementDto,
  LinkProductQualityTestRequest,
} from '@features/quality/types/quality';

const base = createCrudApi<
  QualityTestDto,
  QualityTestDto,
  CreateQualityTestRequest,
  UpdateQualityTestRequest,
  SearchQualityTestsRequest
>('/quality-tests');

export const searchQualityTests = base.search;
export const getQualityTestById = base.getById;
export const createQualityTest = base.create;
export const updateQualityTest = base.update;
export const deleteQualityTest = base.remove;

export function activateQualityTest(id: number): Promise<QualityTestDto> {
  return apiClient
    .post<QualityTestDto>(`/quality-tests/${id}/activate`, {})
    .then((r) => r.data);
}

export function retireQualityTest(id: number): Promise<QualityTestDto> {
  return apiClient
    .post<QualityTestDto>(`/quality-tests/${id}/retire`, {})
    .then((r) => r.data);
}

export function createNewQualityTestVersion(id: number): Promise<QualityTestDto> {
  return apiClient
    .post<QualityTestDto>(`/quality-tests/${id}/new-version`, {})
    .then((r) => r.data);
}

export function getProductQualityTests(productId: number): Promise<ProductQualityTestRequirementDto[]> {
  return apiClient
    .get<ProductQualityTestRequirementDto[]>(`/products/${productId}/quality-tests`)
    .then((r) => r.data);
}

export function linkProductQualityTest(
  productId: number,
  request: LinkProductQualityTestRequest,
): Promise<ProductQualityTestRequirementDto> {
  return apiClient
    .post<ProductQualityTestRequirementDto>(`/products/${productId}/quality-tests`, request)
    .then((r) => r.data);
}

export function unlinkProductQualityTest(productId: number, qualityTestId: number): Promise<void> {
  return apiClient
    .delete(`/products/${productId}/quality-tests/${qualityTestId}`)
    .then(() => undefined);
}
