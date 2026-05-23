import { ref, computed, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useNotificationStore } from '@shared/stores/notification';
import { useLayoutStore } from '@shared/stores/layout';
import { useGoBack } from '@shared/composables/useGoBack';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import {
  getProductionOrderById,
  releaseProductionOrder,
  startProductionOrder,
  completeProductionOrder,
  closeProductionOrder,
  cancelProductionOrder,
} from '@features/production/api/productionOrders';
import { listMaterialConsumption } from '@features/production/api/materialConsumption';
import { listProductionOutput } from '@features/production/api/productionOutput';
import { getProductById } from '@features/inventory/api/products';
import { getWarehouseById } from '@features/inventory/api/warehouses';
import type {
  ProductionOrderDetailDto,
  MaterialConsumptionDto,
  ProductionOutputDto,
} from '@features/production/types/production';

/**
 * View-model composable for a single Production Order detail page.
 * Loads the order, its consumption rows, and its output rows.
 */
export function useProductionOrderDetailView() {
  const { t, locale } = useI18n();
  const route = useRoute();
  const router = useRouter();
  const notification = useNotificationStore();
  const layout = useLayoutStore();
  const { goBack: goBackHelper } = useGoBack();

  const order = ref<ProductionOrderDetailDto | null>(null);
  const consumptions = ref<MaterialConsumptionDto[]>([]);
  const outputs = ref<ProductionOutputDto[]>([]);
  const parentProductName = ref<string | null>(null);
  const destinationWarehouseName = ref<string | null>(null);
  const productNameById = ref<Map<number, string>>(new Map());

  const loading = ref(false);
  const notFound = ref(false);
  const moId = Number(route.params.id);

  const inputLines = computed(() =>
    (order.value?.lines.filter((l) => l.lineKind === 'Input') ?? []).map((l) => ({
      ...l,
      productName: l.productName ?? productNameById.value.get(l.productId) ?? null,
    })),
  );
  const outputLines = computed(() =>
    (order.value?.lines.filter((l) => l.lineKind === 'Output') ?? []).map((l) => ({
      ...l,
      productName: l.productName ?? productNameById.value.get(l.productId) ?? null,
    })),
  );

  onMounted(() => loadOrder());

  async function loadOrder(): Promise<void> {
    if (!moId || moId <= 0) {
      router.push({ name: 'production-orders' });
      return;
    }
    loading.value = true;
    try {
      order.value = await getProductionOrderById(moId);
      await Promise.all([loadConsumptions(), loadOutputs(), enrichNames()]);
    } catch {
      notFound.value = true;
    } finally {
      loading.value = false;
    }
  }

  async function enrichNames(): Promise<void> {
    if (!order.value) return;
    const productIds = new Set<number>([order.value.parentProductId]);
    for (const line of order.value.lines) productIds.add(line.productId);

    const productLookups = Array.from(productIds).map(async (id) => {
      try {
        const p = await getProductById(id);
        productNameById.value.set(id, p.name);
        if (id === order.value!.parentProductId) parentProductName.value = p.name;
      } catch {
        // ignore — fallback to raw id in the UI
      }
    });

    const warehouseLookup = getWarehouseById(order.value.destinationWarehouseId)
      .then((w) => {
        destinationWarehouseName.value = w.name;
      })
      .catch(() => {
        // ignore — fallback to raw id
      });

    await Promise.all([...productLookups, warehouseLookup]);
  }

  async function loadConsumptions(): Promise<void> {
    try {
      consumptions.value = await listMaterialConsumption(moId);
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  }

  async function loadOutputs(): Promise<void> {
    try {
      outputs.value = await listProductionOutput(moId);
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  }

  function formatDate(dateStr: string | null | undefined): string {
    if (!dateStr) return '';
    return new Date(dateStr).toLocaleDateString(locale.value === 'bg' ? 'bg-BG' : 'en-US', {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    });
  }

  function formatDateTime(dateStr: string | null | undefined): string {
    if (!dateStr) return '';
    return new Date(dateStr).toLocaleString(locale.value === 'bg' ? 'bg-BG' : 'en-US');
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

  function goBack(): void {
    goBackHelper({ name: 'production-orders' });
  }

  async function handleRelease(): Promise<void> {
    try {
      await releaseProductionOrder(moId);
      notification.success(t('production.orders.released'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  }

  async function handleStart(): Promise<void> {
    try {
      await startProductionOrder(moId);
      notification.success(t('production.orders.started'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  }

  async function handleComplete(): Promise<void> {
    try {
      await completeProductionOrder(moId);
      notification.success(t('production.orders.completed'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  }

  async function handleClose(): Promise<void> {
    try {
      await closeProductionOrder(moId);
      notification.success(t('production.orders.closed'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  }

  async function handleCancel(): Promise<void> {
    try {
      await cancelProductionOrder(moId);
      notification.success(t('production.orders.cancelled'));
      await loadOrder();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  }

  return {
    t,
    layout,
    order,
    consumptions,
    outputs,
    parentProductName,
    destinationWarehouseName,
    productNameById,
    loading,
    notFound,
    moId,
    inputLines,
    outputLines,
    loadOrder,
    loadConsumptions,
    loadOutputs,
    formatDate,
    formatDateTime,
    getStatusColor,
    goBack,
    handleRelease,
    handleStart,
    handleComplete,
    handleClose,
    handleCancel,
  };
}
