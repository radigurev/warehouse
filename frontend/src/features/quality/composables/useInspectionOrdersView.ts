import { ref, computed, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useColumnFilters } from '@shared/composables/useColumnFilters';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import {
  searchInspectionOrders,
  startInspectionOrder,
  completeInspectionOrder,
  closeInspectionOrder,
  cancelInspectionOrder,
} from '@features/quality/api/inspectionOrders';
import { getWarehouseById } from '@features/inventory/api/warehouses';
import type {
  InspectionOrderDto,
  SearchInspectionOrdersRequest,
} from '@features/quality/types/quality';

/**
 * View-model composable for the Inspection Orders listing page.
 */
export function useInspectionOrdersView() {
  const { t, locale } = useI18n();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();

  const orders = ref<InspectionOrderDto[]>([]);
  const loading = ref(false);
  const totalCount = ref(0);
  const totalPages = computed(() =>
    Math.ceil(totalCount.value / (searchParams.value.pageSize || 25)),
  );

  const selectedOrder = ref<InspectionOrderDto | null>(null);
  const showFormDialog = ref(false);
  const showStartDialog = ref(false);
  const showCompleteDialog = ref(false);
  const showCloseDialog = ref(false);
  const showCancelDialog = ref(false);
  const actionLoading = ref(false);

  const searchParams = ref<SearchInspectionOrdersRequest>({
    sortBy: 'createdAtUtc',
    sortDescending: true,
    page: 1,
    pageSize: 25,
  });

  const { columnFilters, filteredItems } = useColumnFilters(orders, [
    'inspectionOrderNumber',
    'status',
    'triggerSource',
    'warehouseName',
  ]);

  watch(
    columnFilters,
    () => {
      searchParams.value = { ...searchParams.value, page: 1 };
      loadOrders();
    },
    { deep: true },
  );

  const headers = computed(() => [
    {
      title: t('quality.inspections.columns.inspectionOrderNumber'),
      key: 'inspectionOrderNumber',
      sortable: true,
    },
    {
      title: t('quality.inspections.columns.status'),
      key: 'status',
      sortable: true,
    },
    {
      title: t('quality.inspections.columns.result'),
      key: 'aggregateResult',
      sortable: false,
    },
    {
      title: t('quality.inspections.columns.triggerSource'),
      key: 'triggerSource',
      sortable: false,
    },
    {
      title: t('quality.inspections.columns.warehouse'),
      key: 'warehouseName',
      sortable: false,
    },
    {
      title: t('quality.inspections.columns.createdAt'),
      key: 'createdAtUtc',
      sortable: true,
    },
    {
      title: t('common.actions'),
      key: 'actions',
      sortable: false,
      align: 'end' as const,
      minWidth: '380px',
    },
  ]);

  onMounted(() => loadOrders());

  async function loadOrders(): Promise<void> {
    loading.value = true;
    try {
      const response = await searchInspectionOrders(searchParams.value);
      orders.value = response.items;
      totalCount.value = response.totalCount;
      await enrichNames();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      loading.value = false;
    }
  }

  async function enrichNames(): Promise<void> {
    const warehouseIds = Array.from(new Set(orders.value.map((o) => o.warehouseId)));
    const lookups = warehouseIds.map(async (id) => {
      try {
        const w = await getWarehouseById(id);
        for (const o of orders.value) {
          if (o.warehouseId === id) o.warehouseName = w.name;
        }
      } catch {
        // ignore — falls back to raw id in the UI
      }
    });
    await Promise.all(lookups);
  }

  function formatDate(dateStr: string): string {
    return new Date(dateStr).toLocaleDateString(
      locale.value === 'bg' ? 'bg-BG' : 'en-US',
      { year: 'numeric', month: 'short', day: 'numeric' },
    );
  }

  function getStatusColor(status: string): string {
    switch (status) {
      case 'Draft':
        return 'grey';
      case 'InProgress':
        return 'amber';
      case 'Completed':
        return 'green';
      case 'Closed':
        return 'teal-darken-2';
      case 'Cancelled':
        return 'red';
      default:
        return 'grey';
    }
  }

  function getResultColor(result: string | null): string {
    switch (result) {
      case 'Passed':
        return 'green';
      case 'Failed':
        return 'red';
      case 'Inconclusive':
        return 'amber-darken-2';
      default:
        return 'grey';
    }
  }

  function canStart(o: InspectionOrderDto): boolean {
    return o.status === 'Draft';
  }
  function canComplete(o: InspectionOrderDto): boolean {
    return o.status === 'InProgress';
  }
  function canClose(o: InspectionOrderDto): boolean {
    return o.status === 'Completed';
  }
  function canCancel(o: InspectionOrderDto): boolean {
    return o.status === 'Draft' || o.status === 'InProgress';
  }

  function handleCreate(): void {
    if (layout.isPageMode) {
      router.push({ name: 'inspection-order-create' });
    } else {
      selectedOrder.value = null;
      showFormDialog.value = true;
    }
  }

  function handleDetail(order: InspectionOrderDto): void {
    router.push({ name: 'inspection-order-detail', params: { id: order.id } });
  }

  function openStartDialog(order: InspectionOrderDto): void {
    selectedOrder.value = order;
    showStartDialog.value = true;
  }
  function openCompleteDialog(order: InspectionOrderDto): void {
    selectedOrder.value = order;
    showCompleteDialog.value = true;
  }
  function openCloseDialog(order: InspectionOrderDto): void {
    selectedOrder.value = order;
    showCloseDialog.value = true;
  }
  function openCancelDialog(order: InspectionOrderDto): void {
    selectedOrder.value = order;
    showCancelDialog.value = true;
  }

  async function runAction(
    fn: (id: number) => Promise<void>,
    successKey: string,
    closeRef: { value: boolean },
  ): Promise<void> {
    if (!selectedOrder.value) return;
    actionLoading.value = true;
    try {
      await fn(selectedOrder.value.id);
      notification.success(t(successKey));
      closeRef.value = false;
      await loadOrders();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  function handleStart(): Promise<void> {
    return runAction(
      startInspectionOrder,
      'quality.inspections.started',
      showStartDialog,
    );
  }
  function handleComplete(): Promise<void> {
    return runAction(
      completeInspectionOrder,
      'quality.inspections.completed',
      showCompleteDialog,
    );
  }
  function handleClose(): Promise<void> {
    return runAction(
      closeInspectionOrder,
      'quality.inspections.closed',
      showCloseDialog,
    );
  }
  function handleCancel(): Promise<void> {
    return runAction(
      cancelInspectionOrder,
      'quality.inspections.cancelled',
      showCancelDialog,
    );
  }

  function handlePageChange(newPage: number): void {
    searchParams.value = { ...searchParams.value, page: newPage };
    loadOrders();
  }

  function handlePageSizeChange(newSize: number): void {
    searchParams.value = { ...searchParams.value, pageSize: newSize, page: 1 };
    loadOrders();
  }

  return {
    t,
    layout,
    loading,
    totalCount,
    totalPages,
    selectedOrder,
    showFormDialog,
    showStartDialog,
    showCompleteDialog,
    showCloseDialog,
    showCancelDialog,
    actionLoading,
    searchParams,
    columnFilters,
    filteredItems,
    headers,
    loadOrders,
    formatDate,
    getStatusColor,
    getResultColor,
    canStart,
    canComplete,
    canClose,
    canCancel,
    handleCreate,
    handleDetail,
    openStartDialog,
    openCompleteDialog,
    openCloseDialog,
    openCancelDialog,
    handleStart,
    handleComplete,
    handleClose,
    handleCancel,
    handlePageChange,
    handlePageSizeChange,
  };
}
