import apiClient from '@shared/api/client';
import { createCrudApi } from '@shared/api/createCrudApi';
import type {
  WorkCenterDto,
  WorkCenterDetailDto,
  CreateWorkCenterRequest,
  UpdateWorkCenterRequest,
  SearchWorkCentersRequest,
} from '@features/production/types/production';

const base = createCrudApi<
  WorkCenterDto,
  WorkCenterDetailDto,
  CreateWorkCenterRequest,
  UpdateWorkCenterRequest,
  SearchWorkCentersRequest
>('/work-centers');

export const searchWorkCenters = base.search;
export const getWorkCenterById = base.getById;
export const createWorkCenter = base.create;
export const updateWorkCenter = base.update;
export const deleteWorkCenter = base.remove;

export function deactivateWorkCenter(id: number): Promise<void> {
  return apiClient.post(`/work-centers/${id}/deactivate`, {}).then(() => undefined);
}
