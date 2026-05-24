import { ref, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useGoBack } from '@shared/composables/useGoBack';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import {
  getInspectionOrderById,
  startInspectionOrder,
  completeInspectionOrder,
  closeInspectionOrder,
  cancelInspectionOrder,
  deleteInspectionLine,
} from '@features/quality/api/inspectionOrders';
import { getWarehouseById } from '@features/inventory/api/warehouses';
import { getProductById } from '@features/inventory/api/products';
import type { InspectionOrderDetailDto } from '@features/quality/types/quality';

/**
 * View-model composable for a single Inspection Order detail page.
 */
export function useInspectionOrderDetailView() {
  const { t, locale } = useI18n();
  const route = useRoute();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();
  const { goBack: goBackHelper } = useGoBack();

  const order = ref<InspectionOrderDetailDto | null>(null);
  const warehouseName = ref<string | null>(null);
  const productNameById = ref<Map<number, string>>(new Map());

  const loading = ref(false);
  const notFound = ref(false);
  const actionLoading = ref(false);
  const orderId = Number(route.params.id);

  onMounted(() => loadOrder());

  async function loadOrder(): Promise<void> {
    if (!orderId || orderId <= 0) {
      router.push({ name: 'inspection-orders-list' });
      return;
    }
    loading.value = true;
    try {
      order.value = await getInspectionOrderById(orderId);
      await enrichNames();
    } catch {
      notFound.value = true;
    } finally {
      loading.value = false;
    }
  }

  async function enrichNames(): Promise<void> {
    if (!order.value) return;
    const productIds = new Set<number>();
    for (const line of order.value.lines) productIds.add(line.productId);

    const productLookups = Array.from(productIds).map(async (id) => {
      try {
        const p = await getProductById(id);
        productNameById.value.set(id, p.name);
      } catch {
        // ignore
      }
    });

    const warehouseLookup = getWarehouseById(order.value.warehouseId)
      .then((w) => {
        warehouseName.value = w.name;
      })
      .catch(() => {
        // ignore
      });

    await Promise.all([...productLookups, warehouseLookup]);
  }

  function formatDate(dateStr: string | null | undefined): string {
    if (!dateStr) return '';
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

  function getOutcomeColor(outcome: string | null | undefined): string {
    switch (outcome) {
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

  function goBack(): void {
    goBackHelper({ name: 'inspection-orders-list' });
  }

  async function handleStart(): Promise<void> {
    if (!order.value) return;
    actionLoading.value = true;
    try {
      await startInspectionOrder(order.value.id);
      notification.success(t('quality.inspections.started'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  async function handleComplete(): Promise<void> {
    if (!order.value) return;
    actionLoading.value = true;
    try {
      await completeInspectionOrder(order.value.id);
      notification.success(t('quality.inspections.completed'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  async function handleClose(): Promise<void> {
    if (!order.value) return;
    actionLoading.value = true;
    try {
      await closeInspectionOrder(order.value.id);
      notification.success(t('quality.inspections.closed'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  async function handleCancel(): Promise<void> {
    if (!order.value) return;
    actionLoading.value = true;
    try {
      await cancelInspectionOrder(order.value.id);
      notification.success(t('quality.inspections.cancelled'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  async function handleDeleteLine(lineId: number): Promise<void> {
    if (!order.value) return;
    actionLoading.value = true;
    try {
      await deleteInspectionLine(order.value.id, lineId);
      notification.success(t('quality.inspections.lines.removed'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  return {
    t,
    layout,
    order,
    warehouseName,
    productNameById,
    loading,
    notFound,
    actionLoading,
    orderId,
    loadOrder,
    formatDate,
    formatDateTime,
    getStatusColor,
    getResultColor,
    getOutcomeColor,
    goBack,
    handleStart,
    handleComplete,
    handleClose,
    handleCancel,
    handleDeleteLine,
  };
}
