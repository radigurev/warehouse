import { ref, computed, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useColumnFilters } from '@shared/composables/useColumnFilters';
import {
  searchProductionOrders,
  releaseProductionOrder,
  startProductionOrder,
  completeProductionOrder,
  closeProductionOrder,
  cancelProductionOrder,
} from '@features/production/api/productionOrders';
import { getWorkCenterById } from '@features/production/api/workCenters';
import { getProductById } from '@features/inventory/api/products';
import type {
  ProductionOrderDto,
  SearchProductionOrdersRequest,
} from '@features/production/types/production';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';

/**
 * View-model composable for the production orders listing page.
 * Provides server-paginated search, status filtering, status-machine
 * action triggers, and modal/page-mode navigation per CLAUDE.md §0.3.
 */
export function useProductionOrdersView() {
  const { t, locale } = useI18n();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();

  const orders = ref<ProductionOrderDto[]>([]);
  const loading = ref(false);
  const totalCount = ref(0);
  const totalPages = computed(() => Math.ceil(totalCount.value / (searchParams.value.pageSize || 25)));

  const selectedOrder = ref<ProductionOrderDto | null>(null);
  const showFormDialog = ref(false);
  const showReleaseDialog = ref(false);
  const showStartDialog = ref(false);
  const showCompleteDialog = ref(false);
  const showCloseDialog = ref(false);
  const showCancelDialog = ref(false);
  const actionLoading = ref(false);

  const searchParams = ref<SearchProductionOrdersRequest>({
    sortBy: 'createdAtUtc',
    sortDescending: true,
    page: 1,
    pageSize: 25,
  });

  const { columnFilters, filteredItems } = useColumnFilters(orders, [
    'moNumber',
    'parentProductName',
    'workCenterName',
    'status',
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
    { title: t('production.orders.columns.moNumber'), key: 'moNumber', sortable: true },
    { title: t('production.orders.columns.parentProduct'), key: 'parentProductName', sortable: false },
    { title: t('production.orders.columns.status'), key: 'status', sortable: true },
    { title: t('production.orders.columns.workCenter'), key: 'workCenterName', sortable: false },
    { title: t('production.orders.columns.plannedOutput'), key: 'plannedOutputQuantity', sortable: true, align: 'end' as const },
    { title: t('production.orders.columns.plannedStart'), key: 'plannedStartDate', sortable: true },
    { title: t('production.orders.columns.createdAt'), key: 'createdAtUtc', sortable: true },
    { title: t('common.actions'), key: 'actions', sortable: false, align: 'end' as const, minWidth: '380px' },
  ]);

  onMounted(() => loadOrders());

  async function loadOrders(): Promise<void> {
    loading.value = true;
    try {
      const response = await searchProductionOrders(searchParams.value);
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
    const productIds = Array.from(new Set(orders.value.map((o) => o.parentProductId)));
    const workCenterIds = Array.from(new Set(orders.value.map((o) => o.workCenterId)));

    const productLookups = productIds.map(async (id) => {
      try {
        const p = await getProductById(id);
        for (const o of orders.value) {
          if (o.parentProductId === id) o.parentProductName = p.name;
        }
      } catch {
        // ignore — falls back to raw id in the UI
      }
    });

    const workCenterLookups = workCenterIds.map(async (id) => {
      try {
        const wc = await getWorkCenterById(id);
        for (const o of orders.value) {
          if (o.workCenterId === id) o.workCenterName = wc.name;
        }
      } catch {
        // ignore
      }
    });

    await Promise.all([...productLookups, ...workCenterLookups]);
  }

  function formatDate(dateStr: string): string {
    return new Date(dateStr).toLocaleDateString(locale.value === 'bg' ? 'bg-BG' : 'en-US', {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    });
  }

  function getStatusColor(status: string): string {
    switch (status) {
      case 'Draft':
        return 'grey';
      case 'Released':
        return 'blue';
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

  function canEdit(o: ProductionOrderDto): boolean {
    return o.status === 'Draft';
  }
  function canRelease(o: ProductionOrderDto): boolean {
    return o.status === 'Draft';
  }
  function canStart(o: ProductionOrderDto): boolean {
    return o.status === 'Released';
  }
  function canComplete(o: ProductionOrderDto): boolean {
    return o.status === 'InProgress';
  }
  function canClose(o: ProductionOrderDto): boolean {
    return o.status === 'Completed';
  }
  function canCancel(o: ProductionOrderDto): boolean {
    return o.status === 'Draft' || o.status === 'Released';
  }

  function handleCreate(): void {
    if (layout.isPageMode) {
      router.push({ name: 'production-order-create' });
    } else {
      selectedOrder.value = null;
      showFormDialog.value = true;
    }
  }

  function handleEdit(order: ProductionOrderDto): void {
    if (layout.isPageMode) {
      router.push({ name: 'production-order-edit', params: { id: order.id } });
    } else {
      selectedOrder.value = order;
      showFormDialog.value = true;
    }
  }

  function handleDetail(order: ProductionOrderDto): void {
    router.push({ name: 'production-order-detail', params: { id: order.id } });
  }

  function openReleaseDialog(order: ProductionOrderDto): void {
    selectedOrder.value = order;
    showReleaseDialog.value = true;
  }
  function openStartDialog(order: ProductionOrderDto): void {
    selectedOrder.value = order;
    showStartDialog.value = true;
  }
  function openCompleteDialog(order: ProductionOrderDto): void {
    selectedOrder.value = order;
    showCompleteDialog.value = true;
  }
  function openCloseDialog(order: ProductionOrderDto): void {
    selectedOrder.value = order;
    showCloseDialog.value = true;
  }
  function openCancelDialog(order: ProductionOrderDto): void {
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

  function handleRelease(): Promise<void> {
    return runAction(releaseProductionOrder, 'production.orders.released', showReleaseDialog);
  }
  function handleStart(): Promise<void> {
    return runAction(startProductionOrder, 'production.orders.started', showStartDialog);
  }
  function handleComplete(): Promise<void> {
    return runAction(completeProductionOrder, 'production.orders.completed', showCompleteDialog);
  }
  function handleClose(): Promise<void> {
    return runAction(closeProductionOrder, 'production.orders.closed', showCloseDialog);
  }
  function handleCancel(): Promise<void> {
    return runAction(cancelProductionOrder, 'production.orders.cancelled', showCancelDialog);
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
    showReleaseDialog,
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
    canEdit,
    canRelease,
    canStart,
    canComplete,
    canClose,
    canCancel,
    handleCreate,
    handleEdit,
    handleDetail,
    openReleaseDialog,
    openStartDialog,
    openCompleteDialog,
    openCloseDialog,
    openCancelDialog,
    handleRelease,
    handleStart,
    handleComplete,
    handleClose,
    handleCancel,
    handlePageChange,
    handlePageSizeChange,
  };
}
