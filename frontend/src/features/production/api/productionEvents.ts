import { createCrudApi } from '@shared/api/createCrudApi';
import type {
  ProductionEventDto,
  SearchProductionEventsRequest,
} from '@features/production/types/production';

const base = createCrudApi<
  ProductionEventDto,
  ProductionEventDto,
  never,
  never,
  SearchProductionEventsRequest
>('/production-events');

export const searchProductionEvents = base.search;
