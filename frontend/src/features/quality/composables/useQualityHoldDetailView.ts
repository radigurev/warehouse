import { ref, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useGoBack } from '@shared/composables/useGoBack';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import {
  getQualityHoldById,
  releaseQualityHold,
} from '@features/quality/api/qualityHolds';
import { getProductById } from '@features/inventory/api/products';
import { getWarehouseById } from '@features/inventory/api/warehouses';
import type { QualityHoldDto } from '@features/quality/types/quality';

/**
 * View-model composable for a single Quality Hold detail page.
 */
export function useQualityHoldDetailView() {
  const { t, locale } = useI18n();
  const route = useRoute();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();
  const { goBack: goBackHelper } = useGoBack();

  const hold = ref<QualityHoldDto | null>(null);
  const productName = ref<string | null>(null);
  const warehouseName = ref<string | null>(null);
  const loading = ref(false);
  const notFound = ref(false);
  const actionLoading = ref(false);
  const showReleaseDialog = ref(false);

  const holdId = Number(route.params.id);

  onMounted(() => loadHold());

  async function loadHold(): Promise<void> {
    if (!holdId || holdId <= 0) {
      router.push({ name: 'quality-holds-list' });
      return;
    }
    loading.value = true;
    try {
      hold.value = await getQualityHoldById(holdId);
      await enrichNames();
    } catch {
      notFound.value = true;
    } finally {
      loading.value = false;
    }
  }

  async function enrichNames(): Promise<void> {
    if (!hold.value) return;
    try {
      const p = await getProductById(hold.value.productId);
      productName.value = p.name;
    } catch {
      // ignore
    }
    try {
      const w = await getWarehouseById(hold.value.warehouseId);
      warehouseName.value = w.name;
    } catch {
      // ignore
    }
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

  function goBack(): void {
    goBackHelper({ name: 'quality-holds-list' });
  }

  async function handleRelease(releaseReason: string | null): Promise<void> {
    if (!hold.value) return;
    actionLoading.value = true;
    try {
      await releaseQualityHold(hold.value.id, { releaseReason });
      notification.success(t('quality.holds.released'));
      showReleaseDialog.value = false;
      await loadHold();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  return {
    t,
    layout,
    hold,
    productName,
    warehouseName,
    loading,
    notFound,
    actionLoading,
    showReleaseDialog,
    holdId,
    loadHold,
    formatDateTime,
    getStatusColor,
    goBack,
    handleRelease,
  };
}
