import { ref, computed, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { useColumnFilters } from '@shared/composables/useColumnFilters';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import {
  searchQualityTests,
  activateQualityTest,
  retireQualityTest,
  createNewQualityTestVersion,
} from '@features/quality/api/qualityTests';
import type {
  QualityTestDto,
  SearchQualityTestsRequest,
} from '@features/quality/types/quality';

/**
 * View-model composable for the Quality Tests listing page.
 * Provides server-paginated search, status-machine action triggers, and
 * modal/page-mode navigation per CLAUDE.md §0.3.
 */
export function useQualityTestsView() {
  const { t, locale } = useI18n();
  const router = useRouter();
  const layout = useLayoutStore();
  const notification = useNotificationStore();

  const tests = ref<QualityTestDto[]>([]);
  const loading = ref(false);
  const totalCount = ref(0);
  const totalPages = computed(() =>
    Math.ceil(totalCount.value / (searchParams.value.pageSize || 25)),
  );

  const selectedTest = ref<QualityTestDto | null>(null);
  const showFormDialog = ref(false);
  const showActivateDialog = ref(false);
  const showRetireDialog = ref(false);
  const showNewVersionDialog = ref(false);
  const actionLoading = ref(false);

  const searchParams = ref<SearchQualityTestsRequest>({
    sortBy: 'code',
    sortDescending: false,
    page: 1,
    pageSize: 25,
  });

  const { columnFilters, filteredItems } = useColumnFilters(tests, [
    'code',
    'name',
    'measurementKind',
    'status',
  ]);

  watch(
    columnFilters,
    () => {
      searchParams.value = { ...searchParams.value, page: 1 };
      loadTests();
    },
    { deep: true },
  );

  const headers = computed(() => [
    { title: t('quality.tests.columns.code'), key: 'code', sortable: true },
    { title: t('quality.tests.columns.version'), key: 'version', sortable: true, align: 'end' as const },
    { title: t('quality.tests.columns.name'), key: 'name', sortable: true },
    { title: t('quality.tests.columns.measurementKind'), key: 'measurementKind', sortable: false },
    { title: t('quality.tests.columns.unit'), key: 'unitOfMeasure', sortable: false },
    { title: t('quality.tests.columns.status'), key: 'status', sortable: true },
    { title: t('quality.tests.columns.createdAt'), key: 'createdAtUtc', sortable: true },
    { title: t('common.actions'), key: 'actions', sortable: false, align: 'end' as const, minWidth: '340px' },
  ]);

  onMounted(() => loadTests());

  async function loadTests(): Promise<void> {
    loading.value = true;
    try {
      const response = await searchQualityTests(searchParams.value);
      tests.value = response.items;
      totalCount.value = response.totalCount;
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      loading.value = false;
    }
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

  function canEdit(test: QualityTestDto): boolean {
    return test.status === 'Draft';
  }
  function canActivate(test: QualityTestDto): boolean {
    return test.status === 'Draft';
  }
  function canRetire(test: QualityTestDto): boolean {
    return test.status === 'Draft' || test.status === 'Active';
  }
  function canCreateNewVersion(test: QualityTestDto): boolean {
    return test.status === 'Active';
  }

  function handleCreate(): void {
    if (layout.isPageMode) {
      router.push({ name: 'quality-test-create' });
    } else {
      selectedTest.value = null;
      showFormDialog.value = true;
    }
  }

  function handleEdit(test: QualityTestDto): void {
    if (layout.isPageMode) {
      router.push({ name: 'quality-test-edit', params: { id: test.id } });
    } else {
      selectedTest.value = test;
      showFormDialog.value = true;
    }
  }

  function handleDetail(test: QualityTestDto): void {
    router.push({ name: 'quality-test-detail', params: { id: test.id } });
  }

  function openActivateDialog(test: QualityTestDto): void {
    selectedTest.value = test;
    showActivateDialog.value = true;
  }
  function openRetireDialog(test: QualityTestDto): void {
    selectedTest.value = test;
    showRetireDialog.value = true;
  }
  function openNewVersionDialog(test: QualityTestDto): void {
    selectedTest.value = test;
    showNewVersionDialog.value = true;
  }

  async function runAction(
    fn: (id: number) => Promise<unknown>,
    successKey: string,
    closeRef: { value: boolean },
  ): Promise<void> {
    if (!selectedTest.value) return;
    actionLoading.value = true;
    try {
      await fn(selectedTest.value.id);
      notification.success(t(successKey));
      closeRef.value = false;
      await loadTests();
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    } finally {
      actionLoading.value = false;
    }
  }

  function handleActivate(): Promise<void> {
    return runAction(activateQualityTest, 'quality.tests.activated', showActivateDialog);
  }
  function handleRetire(): Promise<void> {
    return runAction(retireQualityTest, 'quality.tests.retired', showRetireDialog);
  }
  function handleNewVersion(): Promise<void> {
    return runAction(
      createNewQualityTestVersion,
      'quality.tests.newVersionCreated',
      showNewVersionDialog,
    );
  }

  function handlePageChange(newPage: number): void {
    searchParams.value = { ...searchParams.value, page: newPage };
    loadTests();
  }

  function handlePageSizeChange(newSize: number): void {
    searchParams.value = { ...searchParams.value, pageSize: newSize, page: 1 };
    loadTests();
  }

  return {
    t,
    layout,
    loading,
    totalCount,
    totalPages,
    selectedTest,
    showFormDialog,
    showActivateDialog,
    showRetireDialog,
    showNewVersionDialog,
    actionLoading,
    searchParams,
    columnFilters,
    filteredItems,
    headers,
    loadTests,
    formatDate,
    getStatusColor,
    getMeasurementKindColor,
    canEdit,
    canActivate,
    canRetire,
    canCreateNewVersion,
    handleCreate,
    handleEdit,
    handleDetail,
    openActivateDialog,
    openRetireDialog,
    openNewVersionDialog,
    handleActivate,
    handleRetire,
    handleNewVersion,
    handlePageChange,
    handlePageSizeChange,
  };
}
