import { defineStore } from 'pinia';
import { ref } from 'vue';
import { searchQualityTests } from '@features/quality/api/qualityTests';
import type { QualityTestDto } from '@features/quality/types/quality';

/**
 * Cross-view Pinia store for Quality.
 * Kept lean — most state lives in view composables; this store caches
 * the active quality-test list for use by inspection-line dropdowns.
 */
export const useQualityStore = defineStore('quality', () => {
  const activeTests = ref<QualityTestDto[]>([]);
  const activeTestsLoading = ref(false);
  let lastLoadedAt = 0;
  const ttlMs = 60_000;

  async function loadActiveTests(force = false): Promise<void> {
    if (!force && Date.now() - lastLoadedAt < ttlMs && activeTests.value.length > 0) {
      return;
    }
    activeTestsLoading.value = true;
    try {
      const response = await searchQualityTests({
        status: 'Active',
        sortBy: 'code',
        sortDescending: false,
        page: 1,
        pageSize: 500,
      });
      activeTests.value = response.items;
      lastLoadedAt = Date.now();
    } finally {
      activeTestsLoading.value = false;
    }
  }

  function invalidate(): void {
    lastLoadedAt = 0;
  }

  return {
    activeTests,
    activeTestsLoading,
    loadActiveTests,
    invalidate,
  };
});
