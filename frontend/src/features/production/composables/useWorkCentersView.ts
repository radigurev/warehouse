import { ref, computed, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useColumnFilters } from '@shared/composables/useColumnFilters';
import {
  searchWorkCenters,
  deactivateWorkCenter,
  deleteWorkCenter,
} from '@features/production/api/workCenters';
import { getWarehouseById } from '@features/inventory/api/warehouses';
import type { WorkCenterDto, SearchWorkCentersRequest } from '@features/production/types/production';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';

/**
 * View-model composable for the work centers listing page.
 * Supports active-only filter, search and modal/page-mode navigation.
 */
export function useWorkCentersView() {
  const { t, locale } = useI18n();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();

  const workCenters = ref<WorkCenterDto[]>([]);
  const loading = ref(false);
  const totalCount = ref(0);
  const totalPages = computed(() => Math.ceil(totalCount.value / (searchParams.value.pageSize || 25)));

  const selectedWorkCenter = ref<WorkCenterDto | null>(null);
  const showFormDialog = ref(false);
  const showDeactivateDialog = ref(false);
  const showDeleteDialog = ref(false);
  const actionLoading = ref(false);

  const searchParams = ref<SearchWorkCentersRequest>({
    sortBy: 'name',
    sortDescending: false,
    page: 1,
    pageSize: 25,
    isActive: true,
  });

  const { columnFilters, filteredItems } = useColumnFilters(workCenters, ['code', 'name', 'warehouseName']);

  watch(
    columnFilters,
    () => {
      searchParams.value = { ...searchParams.value, page: 1 };
      loadWorkCenters();
    },
    { deep: true },
  );

  const headers = computed(() => [
    { title: t('production.workCenters.columns.code'), key: 'code', sortable: true },
    { title: t('production.workCenters.columns.name'), key: 'name', sortable: true },
    { title: t('production.workCenters.columns.warehouse'), key: 'warehouseName', sortable: false },
    { title: t('production.workCenters.columns.capacity'), key: 'capacityPerHour', sortable: true, align: 'end' as const },
    { title: t('production.workCenters.columns.isActive'), key: 'isActive', sortable: true },
    { title: t('production.workCenters.columns.createdAt'), key: 'createdAtUtc', sortable: true },
    { title: t('common.actions'), key: 'actions', sortable: false, align: 'end' as const, minWidth: '280px' },
  ]);

  onMounted(() => loadWorkCenters());

  async function loadWorkCenters(): Promise<void> {
    loading.value = true;
    try {
      const response = await searchWorkCenters(searchParams.value);
      workCenters.value = response.items;
      totalCount.value = response.totalCount;
      await enrichWarehouseNames();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      loading.value = false;
    }
  }

  async function enrichWarehouseNames(): Promise<void> {
    const ids = Array.from(new Set(workCenters.value.map((w) => w.warehouseId)));
    const lookups = ids.map(async (id) => {
      try {
        const wh = await getWarehouseById(id);
        for (const wc of workCenters.value) {
          if (wc.warehouseId === id) (wc as WorkCenterDto & { warehouseName?: string }).warehouseName = wh.name;
        }
      } catch {
        // ignore — column falls back to empty
      }
    });
    await Promise.all(lookups);
  }

  function formatDate(dateStr: string): string {
    return new Date(dateStr).toLocaleDateString(locale.value === 'bg' ? 'bg-BG' : 'en-US', {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    });
  }

  function setActiveFilter(value: boolean | null): void {
    searchParams.value = { ...searchParams.value, isActive: value, page: 1 };
    loadWorkCenters();
  }

  function handleCreate(): void {
    if (layout.isPageMode) {
      router.push({ name: 'work-center-create' });
    } else {
      selectedWorkCenter.value = null;
      showFormDialog.value = true;
    }
  }

  function handleEdit(wc: WorkCenterDto): void {
    if (layout.isPageMode) {
      router.push({ name: 'work-center-edit', params: { id: wc.id } });
    } else {
      selectedWorkCenter.value = wc;
      showFormDialog.value = true;
    }
  }

  function openDeactivateDialog(wc: WorkCenterDto): void {
    selectedWorkCenter.value = wc;
    showDeactivateDialog.value = true;
  }

  function openDeleteDialog(wc: WorkCenterDto): void {
    selectedWorkCenter.value = wc;
    showDeleteDialog.value = true;
  }

  async function handleDeactivate(): Promise<void> {
    if (!selectedWorkCenter.value) return;
    actionLoading.value = true;
    try {
      await deactivateWorkCenter(selectedWorkCenter.value.id);
      notification.success(t('production.workCenters.deactivated'));
      showDeactivateDialog.value = false;
      await loadWorkCenters();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  async function handleDelete(): Promise<void> {
    if (!selectedWorkCenter.value) return;
    actionLoading.value = true;
    try {
      await deleteWorkCenter(selectedWorkCenter.value.id);
      notification.success(t('production.workCenters.deleted'));
      showDeleteDialog.value = false;
      await loadWorkCenters();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  function handlePageChange(newPage: number): void {
    searchParams.value = { ...searchParams.value, page: newPage };
    loadWorkCenters();
  }

  function handlePageSizeChange(newSize: number): void {
    searchParams.value = { ...searchParams.value, pageSize: newSize, page: 1 };
    loadWorkCenters();
  }

  return {
    t,
    layout,
    loading,
    totalCount,
    totalPages,
    selectedWorkCenter,
    showFormDialog,
    showDeactivateDialog,
    showDeleteDialog,
    actionLoading,
    searchParams,
    columnFilters,
    filteredItems,
    headers,
    loadWorkCenters,
    formatDate,
    setActiveFilter,
    handleCreate,
    handleEdit,
    openDeactivateDialog,
    openDeleteDialog,
    handleDeactivate,
    handleDelete,
    handlePageChange,
    handlePageSizeChange,
  };
}
