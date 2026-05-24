import { ref, computed, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useColumnFilters } from '@shared/composables/useColumnFilters';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import {
  searchQualityHolds,
  releaseQualityHold,
} from '@features/quality/api/qualityHolds';
import { getProductById } from '@features/inventory/api/products';
import { getWarehouseById } from '@features/inventory/api/warehouses';
import type {
  QualityHoldDto,
  SearchQualityHoldsRequest,
} from '@features/quality/types/quality';

/**
 * View-model composable for the Quality Holds listing page.
 */
export function useQualityHoldsView() {
  const { t, locale } = useI18n();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();

  const holds = ref<QualityHoldDto[]>([]);
  const loading = ref(false);
  const totalCount = ref(0);
  const totalPages = computed(() =>
    Math.ceil(totalCount.value / (searchParams.value.pageSize || 25)),
  );

  const selectedHold = ref<QualityHoldDto | null>(null);
  const showFormDialog = ref(false);
  const showReleaseDialog = ref(false);
  const actionLoading = ref(false);

  const searchParams = ref<SearchQualityHoldsRequest>({
    status: 'Active',
    sortBy: 'placedAtUtc',
    sortDescending: true,
    page: 1,
    pageSize: 25,
  });

  const { columnFilters, filteredItems } = useColumnFilters(holds, [
    'productName',
    'batchNumber',
    'warehouseName',
    'status',
    'reason',
  ]);

  watch(
    columnFilters,
    () => {
      searchParams.value = { ...searchParams.value, page: 1 };
      loadHolds();
    },
    { deep: true },
  );

  const headers = computed(() => [
    { title: t('quality.holds.columns.status'), key: 'status', sortable: true },
    { title: t('quality.holds.columns.product'), key: 'productName', sortable: false },
    { title: t('quality.holds.columns.batch'), key: 'batchNumber', sortable: false },
    { title: t('quality.holds.columns.warehouse'), key: 'warehouseName', sortable: false },
    { title: t('quality.holds.columns.location'), key: 'locationId', sortable: false },
    { title: t('quality.holds.columns.reason'), key: 'reason', sortable: false },
    { title: t('quality.holds.columns.placedAt'), key: 'placedAtUtc', sortable: true },
    {
      title: t('common.actions'),
      key: 'actions',
      sortable: false,
      align: 'end' as const,
      minWidth: '200px',
    },
  ]);

  onMounted(() => loadHolds());

  async function loadHolds(): Promise<void> {
    loading.value = true;
    try {
      const response = await searchQualityHolds(searchParams.value);
      holds.value = response.items;
      totalCount.value = response.totalCount;
      await enrichNames();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      loading.value = false;
    }
  }

  async function enrichNames(): Promise<void> {
    const productIds = Array.from(new Set(holds.value.map((h) => h.productId)));
    const warehouseIds = Array.from(new Set(holds.value.map((h) => h.warehouseId)));

    const productLookups = productIds.map(async (id) => {
      try {
        const p = await getProductById(id);
        for (const h of holds.value) {
          if (h.productId === id) h.productName = p.name;
        }
      } catch {
        // ignore
      }
    });

    const warehouseLookups = warehouseIds.map(async (id) => {
      try {
        const w = await getWarehouseById(id);
        for (const h of holds.value) {
          if (h.warehouseId === id) h.warehouseName = w.name;
        }
      } catch {
        // ignore
      }
    });

    await Promise.all([...productLookups, ...warehouseLookups]);
  }

  function formatDate(dateStr: string): string {
    return new Date(dateStr).toLocaleDateString(
      locale.value === 'bg' ? 'bg-BG' : 'en-US',
      { year: 'numeric', month: 'short', day: 'numeric' },
    );
  }

  function formatDateTime(dateStr: string | null | undefined): string {
    if (!dateStr) return '';
    return new Date(dateStr).toLocaleString(locale.value === 'bg' ? 'bg-BG' : 'en-US');
  }

  function getStatusColor(status: string): string {
    switch (status) {
      case 'Active':
        return 'red';
      case 'Released':
        return 'green';
      default:
        return 'grey';
    }
  }

  function canRelease(hold: QualityHoldDto): boolean {
    return hold.status === 'Active';
  }

  function handleCreate(): void {
    if (layout.isPageMode) {
      router.push({ name: 'quality-hold-create' });
    } else {
      selectedHold.value = null;
      showFormDialog.value = true;
    }
  }

  function handleDetail(hold: QualityHoldDto): void {
    router.push({ name: 'quality-hold-detail', params: { id: hold.id } });
  }

  function openReleaseDialog(hold: QualityHoldDto): void {
    selectedHold.value = hold;
    showReleaseDialog.value = true;
  }

  async function handleRelease(releaseReason: string | null): Promise<void> {
    if (!selectedHold.value) return;
    actionLoading.value = true;
    try {
      await releaseQualityHold(selectedHold.value.id, { releaseReason });
      notification.success(t('quality.holds.released'));
      showReleaseDialog.value = false;
      await loadHolds();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  function setStatusFilter(status: string | null): void {
    searchParams.value = { ...searchParams.value, status, page: 1 };
    loadHolds();
  }

  function handlePageChange(newPage: number): void {
    searchParams.value = { ...searchParams.value, page: newPage };
    loadHolds();
  }

  function handlePageSizeChange(newSize: number): void {
    searchParams.value = { ...searchParams.value, pageSize: newSize, page: 1 };
    loadHolds();
  }

  return {
    t,
    layout,
    loading,
    totalCount,
    totalPages,
    selectedHold,
    showFormDialog,
    showReleaseDialog,
    actionLoading,
    searchParams,
    columnFilters,
    filteredItems,
    headers,
    loadHolds,
    formatDate,
    formatDateTime,
    getStatusColor,
    canRelease,
    handleCreate,
    handleDetail,
    openReleaseDialog,
    handleRelease,
    setStatusFilter,
    handlePageChange,
    handlePageSizeChange,
  };
}
