import { createCrudApi } from '@shared/api/createCrudApi';
import type {
  QualityEventDto,
  SearchQualityEventsRequest,
} from '@features/quality/types/quality';

const base = createCrudApi<
  QualityEventDto,
  QualityEventDto,
  never,
  never,
  SearchQualityEventsRequest
>('/quality-events');

export const searchQualityEvents = base.search;
