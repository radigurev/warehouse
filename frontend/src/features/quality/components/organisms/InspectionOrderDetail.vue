<template>
  <div>
    <v-alert v-if="vm.notFound" type="warning" variant="tonal" class="ma-4">
      {{ vm.t('pageTitle.notFoundMessage') }}
      <template #append>
        <v-btn variant="text" @click="vm.goBack">{{ vm.t('pageTitle.back') }}</v-btn>
      </template>
    </v-alert>

    <v-progress-linear v-else-if="vm.loading" indeterminate color="primary" />

    <template v-else-if="vm.order">
      <div class="d-flex align-center mb-4">
        <v-btn icon="mdi-arrow-left" variant="text" @click="vm.goBack" />
        <div class="ml-2">
          <div class="text-h6">{{ vm.order.inspectionOrderNumber }}</div>
          <div class="text-caption text-medium-emphasis">
            {{ vm.t(`quality.inspections.triggerSources.${vm.order.triggerSource}`) }}
            <template v-if="vm.order.sourceReferenceType">
              · {{ vm.order.sourceReferenceType }} #{{ vm.order.sourceReferenceId }}
            </template>
          </div>
        </div>
        <v-spacer />

        <v-chip :color="vm.getStatusColor(vm.order.status)" size="small" label class="mr-2">
          {{ vm.t(`quality.inspections.statuses.${vm.order.status}`) }}
        </v-chip>
        <v-chip
          v-if="vm.order.aggregateResult"
          :color="vm.getResultColor(vm.order.aggregateResult)"
          size="small"
          label
          class="mr-2"
        >
          {{ vm.t(`quality.inspections.results.${vm.order.aggregateResult}`) }}
        </v-chip>

        <v-btn
          v-if="vm.order.status === 'Draft'"
          color="amber-darken-2"
          variant="tonal"
          prepend-icon="mdi-play"
          class="mr-2"
          :loading="vm.actionLoading"
          @click="vm.handleStart"
        >
          {{ vm.t('quality.inspections.start') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'InProgress'"
          color="green"
          variant="tonal"
          prepend-icon="mdi-check-bold"
          class="mr-2"
          :loading="vm.actionLoading"
          @click="vm.handleComplete"
        >
          {{ vm.t('quality.inspections.complete') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'Completed'"
          color="teal-darken-2"
          variant="tonal"
          prepend-icon="mdi-lock"
          class="mr-2"
          :loading="vm.actionLoading"
          @click="vm.handleClose"
        >
          {{ vm.t('quality.inspections.close') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'Draft' || vm.order.status === 'InProgress'"
          color="error"
          variant="tonal"
          prepend-icon="mdi-close"
          class="mr-2"
          :disabled="!canCancel"
          :loading="vm.actionLoading"
          @click="vm.handleCancel"
        >
          {{ vm.t('quality.inspections.cancel') }}
        </v-btn>
      </div>

      <!-- Header info card -->
      <v-card :class="vm.layout.isCompact ? 'mb-2' : 'mb-4'" :density="vm.layout.vuetifyDensity">
        <v-card-title class="text-subtitle-1 font-weight-medium">
          <v-icon icon="mdi-information" class="mr-2" />
          {{ vm.t('quality.inspections.detail.info') }}
        </v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.inspections.detail.warehouse') }}
              </div>
              <div>{{ vm.warehouseName ?? vm.order.warehouseId }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.inspections.columns.createdAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.order.createdAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.startedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.inspections.detail.startedAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.order.startedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.completedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.inspections.detail.completedAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.order.completedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.closedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.inspections.detail.closedAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.order.closedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.cancelledAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.inspections.detail.cancelledAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.order.cancelledAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.notes" cols="12">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.inspections.form.notes') }}
              </div>
              <div class="text-body-2">{{ vm.order.notes }}</div>
            </v-col>
          </v-row>
        </v-card-text>
      </v-card>

      <!-- Lines table -->
      <v-card :density="vm.layout.vuetifyDensity">
        <v-card-title class="text-subtitle-1 font-weight-medium d-flex align-center">
          <v-icon icon="mdi-format-list-bulleted" class="mr-2" />
          {{ vm.t('quality.inspections.lines.title') }}
        </v-card-title>
        <v-card-text v-if="vm.order.lines.length === 0" class="text-medium-emphasis">
          {{ vm.t('quality.inspections.lines.empty') }}
        </v-card-text>
        <v-table v-else :density="vm.layout.vuetifyDensity">
          <thead>
            <tr>
              <th>{{ vm.t('quality.inspections.lines.qualityTest') }}</th>
              <th>{{ vm.t('quality.inspections.lines.measurementKind') }}</th>
              <th>{{ vm.t('quality.inspections.lines.product') }}</th>
              <th>{{ vm.t('quality.inspections.lines.batch') }}</th>
              <th class="text-end">{{ vm.t('quality.inspections.lines.sampledQuantity') }}</th>
              <th>{{ vm.t('quality.inspections.lines.outcome') }}</th>
              <th style="width: 220px"></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="line in vm.order.lines" :key="line.id">
              <td>
                <div>{{ line.qualityTestCode ?? line.qualityTestId }}</div>
                <div class="text-caption text-medium-emphasis">{{ line.qualityTestName }}</div>
              </td>
              <td>
                <v-chip size="x-small" label>
                  {{ vm.t(`quality.tests.measurementKinds.${line.measurementKind}`) }}
                </v-chip>
              </td>
              <td>{{ vm.productNameById.get(line.productId) ?? line.productName ?? line.productId }}</td>
              <td>{{ line.batchNumber ?? (line.batchId ?? '—') }}</td>
              <td class="text-end">{{ line.sampledQuantity }}</td>
              <td>
                <v-chip
                  v-if="line.lineResult && line.lineResult !== 'Pending'"
                  :color="vm.getOutcomeColor(line.lineResult)"
                  size="x-small"
                  label
                >
                  {{ vm.t(`quality.executions.outcomes.${line.lineResult}`) }}
                </v-chip>
                <span v-else class="text-medium-emphasis">—</span>
              </td>
              <td>
                <v-btn
                  v-if="vm.order.status === 'InProgress'"
                  size="x-small"
                  color="primary"
                  variant="tonal"
                  prepend-icon="mdi-clipboard-edit"
                  @click="openExecution(line)"
                >
                  {{ vm.t('quality.executions.record') }}
                </v-btn>
                <v-btn
                  v-if="vm.order.status === 'Draft'"
                  icon="mdi-delete"
                  size="x-small"
                  variant="text"
                  color="error"
                  @click="vm.handleDeleteLine(line.id)"
                />
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>

    <RecordExecutionFormDialog
      v-if="vm.order"
      v-model="showExecutionDialog"
      :order-id="vm.order.id"
      :line="activeLine"
      @saved="onExecutionSaved"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, reactive, computed } from 'vue';
import { useInspectionOrderDetailView } from '@features/quality/composables/useInspectionOrderDetailView';
import RecordExecutionFormDialog from '@features/quality/components/organisms/RecordExecutionFormDialog.vue';
import type { InspectionLineDto } from '@features/quality/types/quality';

const vm = reactive(useInspectionOrderDetailView());

const showExecutionDialog = ref(false);
const activeLine = ref<InspectionLineDto | null>(null);

const canCancel = computed(() => {
  if (!vm.order) return false;
  // Cancel allowed in Draft (always) or InProgress only if no executions
  if (vm.order.status === 'Draft') return true;
  if (vm.order.status === 'InProgress') {
    return !vm.order.lines.some((l) => l.lineResult && l.lineResult !== 'Pending');
  }
  return false;
});

function openExecution(line: InspectionLineDto): void {
  activeLine.value = line;
  showExecutionDialog.value = true;
}

async function onExecutionSaved(): Promise<void> {
  showExecutionDialog.value = false;
  activeLine.value = null;
  await vm.loadOrder();
}
</script>
