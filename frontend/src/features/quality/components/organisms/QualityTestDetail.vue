<template>
  <div>
    <v-alert v-if="vm.notFound" type="warning" variant="tonal" class="ma-4">
      {{ vm.t('pageTitle.notFoundMessage') }}
      <template #append>
        <v-btn variant="text" @click="vm.goBack">{{ vm.t('pageTitle.back') }}</v-btn>
      </template>
    </v-alert>

    <v-progress-linear v-else-if="vm.loading" indeterminate color="primary" />

    <template v-else-if="vm.test">
      <div class="d-flex align-center mb-4">
        <v-btn icon="mdi-arrow-left" variant="text" @click="vm.goBack" />
        <div class="ml-2">
          <div class="text-h6">
            {{ vm.test.code }}
            <span class="text-caption text-medium-emphasis ml-2">v{{ vm.test.version }}</span>
          </div>
          <div class="text-caption text-medium-emphasis">{{ vm.test.name }}</div>
        </div>
        <v-spacer />
        <v-chip
          :color="vm.getMeasurementKindColor(vm.test.measurementKind)"
          size="small"
          label
          class="mr-2"
        >
          {{ vm.t(`quality.tests.measurementKinds.${vm.test.measurementKind}`) }}
        </v-chip>
        <v-chip :color="vm.getStatusColor(vm.test.status)" size="small" label class="mr-2">
          {{ vm.t(`quality.tests.statuses.${vm.test.status}`) }}
        </v-chip>

        <v-btn
          v-if="vm.test.status === 'Draft'"
          color="primary"
          variant="tonal"
          prepend-icon="mdi-pencil"
          class="mr-2"
          @click="handleEdit"
        >
          {{ vm.t('common.edit') }}
        </v-btn>

        <v-btn
          v-if="vm.test.status === 'Draft'"
          color="success"
          variant="tonal"
          prepend-icon="mdi-check"
          class="mr-2"
          :loading="vm.actionLoading"
          @click="vm.handleActivate"
        >
          {{ vm.t('quality.tests.activate') }}
        </v-btn>

        <v-btn
          v-if="vm.test.status === 'Draft' || vm.test.status === 'Active'"
          color="error"
          variant="tonal"
          prepend-icon="mdi-archive"
          class="mr-2"
          :loading="vm.actionLoading"
          @click="vm.handleRetire"
        >
          {{ vm.t('quality.tests.retire') }}
        </v-btn>

        <v-btn
          v-if="vm.test.status === 'Active'"
          color="amber-darken-2"
          variant="tonal"
          prepend-icon="mdi-source-branch-plus"
          class="mr-2"
          :loading="vm.actionLoading"
          @click="vm.handleNewVersion"
        >
          {{ vm.t('quality.tests.newVersion') }}
        </v-btn>
      </div>

      <v-card :class="vm.layout.isCompact ? 'mb-2' : 'mb-4'" :density="vm.layout.vuetifyDensity">
        <v-card-title class="text-subtitle-1 font-weight-medium">
          <v-icon icon="mdi-information" class="mr-2" />
          {{ vm.t('quality.tests.detail.info') }}
        </v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.columns.code') }}
              </div>
              <div>{{ vm.test.code }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.columns.version') }}
              </div>
              <div>{{ vm.test.version }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.columns.name') }}
              </div>
              <div>{{ vm.test.name }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.columns.measurementKind') }}
              </div>
              <div>{{ vm.t(`quality.tests.measurementKinds.${vm.test.measurementKind}`) }}</div>
            </v-col>
            <v-col v-if="vm.test.unitOfMeasure" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.columns.unit') }}
              </div>
              <div>{{ vm.test.unitOfMeasure }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.columns.createdAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.test.createdAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.test.activatedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.detail.activatedAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.test.activatedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.test.retiredAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.detail.retiredAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.test.retiredAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.test.description" cols="12">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.tests.form.description') }}
              </div>
              <div class="text-body-2">{{ vm.test.description }}</div>
            </v-col>
          </v-row>
        </v-card-text>
      </v-card>

      <v-card :density="vm.layout.vuetifyDensity">
        <v-card-title class="text-subtitle-1 font-weight-medium">
          <v-icon icon="mdi-tape-measure" class="mr-2" />
          {{ vm.t('quality.tests.detail.acceptanceCriteria') }}
        </v-card-title>
        <v-card-text>
          <pre class="text-body-2" style="white-space: pre-wrap; word-break: break-all">{{ formatCriteria(vm.test.acceptanceCriteriaJson) }}</pre>
        </v-card-text>
      </v-card>
    </template>
  </div>
</template>

<script setup lang="ts">
import { reactive } from 'vue';
import { useRouter } from 'vue-router';
import { useLayoutStore } from '@shared/stores/layout';
import { useQualityTestDetailView } from '@features/quality/composables/useQualityTestDetailView';

const router = useRouter();
const layout = useLayoutStore();
const vm = reactive(useQualityTestDetailView());

function handleEdit(): void {
  if (layout.isPageMode) {
    router.push({ name: 'quality-test-edit', params: { id: vm.testId } });
  } else {
    router.push({ name: 'quality-test-edit', params: { id: vm.testId } });
  }
}

function formatCriteria(json: string | null): string {
  if (!json) return '{}';
  try {
    const parsed = JSON.parse(json);
    return JSON.stringify(parsed, null, 2);
  } catch {
    return json;
  }
}
</script>
