import { ref, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useGoBack } from '@shared/composables/useGoBack';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import {
  getQualityTestById,
  activateQualityTest,
  retireQualityTest,
  createNewQualityTestVersion,
} from '@features/quality/api/qualityTests';
import type { QualityTestDto } from '@features/quality/types/quality';

/**
 * View-model composable for a single Quality Test detail page.
 */
export function useQualityTestDetailView() {
  const { t, locale } = useI18n();
  const route = useRoute();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();
  const { goBack: goBackHelper } = useGoBack();

  const test = ref<QualityTestDto | null>(null);
  const loading = ref(false);
  const notFound = ref(false);
  const actionLoading = ref(false);
  const testId = Number(route.params.id);

  onMounted(() => loadTest());

  async function loadTest(): Promise<void> {
    if (!testId || testId <= 0) {
      router.push({ name: 'quality-tests-list' });
      return;
    }
    loading.value = true;
    try {
      test.value = await getQualityTestById(testId);
    } catch {
      notFound.value = true;
    } finally {
      loading.value = false;
    }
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
      case 'Active':
        return 'green';
      case 'Retired':
        return 'red';
      default:
        return 'grey';
    }
  }

  function getMeasurementKindColor(kind: string): string {
    switch (kind) {
      case 'Numeric':
        return 'blue';
      case 'Boolean':
        return 'purple';
      case 'Visual':
        return 'amber-darken-2';
      default:
        return 'grey';
    }
  }

  function goBack(): void {
    goBackHelper({ name: 'quality-tests-list' });
  }

  async function handleActivate(): Promise<void> {
    if (!test.value) return;
    actionLoading.value = true;
    try {
      await activateQualityTest(test.value.id);
      notification.success(t('quality.tests.activated'));
      await loadTest();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  async function handleRetire(): Promise<void> {
    if (!test.value) return;
    actionLoading.value = true;
    try {
      await retireQualityTest(test.value.id);
      notification.success(t('quality.tests.retired'));
      await loadTest();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  async function handleNewVersion(): Promise<void> {
    if (!test.value) return;
    actionLoading.value = true;
    try {
      const created = await createNewQualityTestVersion(test.value.id);
      notification.success(t('quality.tests.newVersionCreated'));
      router.push({ name: 'quality-test-detail', params: { id: created.id } });
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  return {
    t,
    layout,
    test,
    loading,
    notFound,
    actionLoading,
    testId,
    loadTest,
    formatDate,
    formatDateTime,
    getStatusColor,
    getMeasurementKindColor,
    goBack,
    handleActivate,
    handleRetire,
    handleNewVersion,
  };
}
