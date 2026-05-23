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
          <div class="text-h6">{{ vm.order.moNumber }}</div>
          <div class="text-caption text-medium-emphasis">{{ vm.order.parentProductName }}</div>
        </div>
        <v-spacer />
        <v-chip :color="vm.getStatusColor(vm.order.status)" size="small" label class="mr-2">
          {{ vm.t(`production.orders.statuses.${vm.order.status}`) }}
        </v-chip>

        <v-btn
          v-if="vm.order.status === 'Draft'"
          color="primary"
          variant="tonal"
          prepend-icon="mdi-pencil"
          class="mr-2"
          @click="handleEdit"
        >
          {{ vm.t('common.edit') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'Draft'"
          color="success"
          variant="tonal"
          prepend-icon="mdi-check"
          class="mr-2"
          @click="showReleaseDialog = true"
        >
          {{ vm.t('production.orders.release') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'Released'"
          color="amber-darken-2"
          variant="tonal"
          prepend-icon="mdi-play"
          class="mr-2"
          @click="showStartDialog = true"
        >
          {{ vm.t('production.orders.start') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'InProgress'"
          color="green"
          variant="tonal"
          prepend-icon="mdi-check-bold"
          class="mr-2"
          @click="showCompleteDialog = true"
        >
          {{ vm.t('production.orders.complete') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'Completed'"
          color="teal-darken-2"
          variant="tonal"
          prepend-icon="mdi-lock"
          class="mr-2"
          @click="showCloseDialog = true"
        >
          {{ vm.t('production.orders.close') }}
        </v-btn>

        <v-btn
          v-if="vm.order.status === 'Draft' || vm.order.status === 'Released'"
          color="error"
          variant="tonal"
          prepend-icon="mdi-close"
          class="mr-2"
          @click="showCancelDialog = true"
        >
          {{ vm.t('production.orders.cancel') }}
        </v-btn>
      </div>

      <!-- Header info card -->
      <v-card :class="vm.layout.isCompact ? 'mb-2' : 'mb-4'" :density="vm.layout.vuetifyDensity">
        <v-card-title class="text-subtitle-1 font-weight-medium">
          <v-icon icon="mdi-information" class="mr-2" />
          {{ vm.t('production.orders.detail.info') }}
        </v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.columns.parentProduct') }}</div>
              <div>{{ vm.parentProductName ?? vm.order.parentProductId }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.columns.workCenter') }}</div>
              <div>{{ vm.order.workCenterName ?? vm.order.workCenterId }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.columns.plannedOutput') }}</div>
              <div>{{ vm.order.plannedOutputQuantity }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.detail.warehouse') }}</div>
              <div>{{ vm.destinationWarehouseName ?? vm.order.destinationWarehouseId }}</div>
            </v-col>
            <v-col v-if="vm.order.plannedStartDate" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.columns.plannedStart') }}</div>
              <div>{{ vm.formatDate(vm.order.plannedStartDate) }}</div>
            </v-col>
            <v-col v-if="vm.order.plannedEndDate" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.detail.plannedEnd') }}</div>
              <div>{{ vm.formatDate(vm.order.plannedEndDate) }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.columns.createdAt') }}</div>
              <div>{{ vm.formatDateTime(vm.order.createdAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.releasedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.detail.releasedAt') }}</div>
              <div>{{ vm.formatDateTime(vm.order.releasedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.startedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.detail.startedAt') }}</div>
              <div>{{ vm.formatDateTime(vm.order.startedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.completedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.detail.completedAt') }}</div>
              <div>{{ vm.formatDateTime(vm.order.completedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.closedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.detail.closedAt') }}</div>
              <div>{{ vm.formatDateTime(vm.order.closedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.cancelledAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.detail.cancelledAt') }}</div>
              <div>{{ vm.formatDateTime(vm.order.cancelledAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.order.notes" cols="12">
              <div class="text-caption text-medium-emphasis">{{ vm.t('production.orders.form.notes') }}</div>
              <div class="text-body-2">{{ vm.order.notes }}</div>
            </v-col>
          </v-row>
        </v-card-text>
      </v-card>

      <v-tabs v-model="activeTab" :density="vm.layout.vuetifyDensity" color="primary">
        <v-tab value="lines">{{ vm.t('production.orders.detail.lines') }}</v-tab>
        <v-tab value="consumption">{{ vm.t('production.consumption.title') }}</v-tab>
        <v-tab value="output">{{ vm.t('production.output.title') }}</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="mt-2">
        <!-- LINES -->
        <v-window-item value="lines">
          <v-card :density="vm.layout.vuetifyDensity">
            <v-card-title class="text-subtitle-1 font-weight-medium d-flex align-center">
              <v-icon icon="mdi-format-list-bulleted" class="mr-2" />
              {{ vm.t('production.orders.detail.lines') }}
              <v-spacer />
              <v-btn
                v-if="vm.order.status === 'Draft'"
                size="small"
                color="primary"
                variant="tonal"
                prepend-icon="mdi-plus"
                @click="openLineAdd"
              >
                {{ vm.t('production.orders.lines.add') }}
              </v-btn>
            </v-card-title>
            <v-card-text v-if="vm.order.lines.length === 0" class="text-medium-emphasis">
              {{ vm.t('production.orders.detail.noLines') }}
            </v-card-text>
            <v-table v-else :density="vm.layout.vuetifyDensity">
              <thead>
                <tr>
                  <th>{{ vm.t('production.orders.lines.kind') }}</th>
                  <th>{{ vm.t('production.orders.lines.product') }}</th>
                  <th class="text-end">{{ vm.t('production.orders.lines.plannedQuantity') }}</th>
                  <th class="text-end">{{ vm.t('production.orders.lines.consumedQuantity') }}</th>
                  <th class="text-end">{{ vm.t('production.orders.lines.producedQuantity') }}</th>
                  <th>{{ vm.t('production.orders.lines.notes') }}</th>
                  <th v-if="vm.order.status === 'Draft'" style="width: 100px"></th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="line in vm.order.lines" :key="line.id">
                  <td>
                    <v-chip
                      :color="line.lineKind === 'Output' ? 'green' : 'blue'"
                      size="x-small"
                      label
                    >
                      {{ vm.t(`production.orders.lines.kinds.${line.lineKind}`) }}
                    </v-chip>
                  </td>
                  <td>{{ vm.productNameById.get(line.productId) ?? line.productName ?? line.productId }}</td>
                  <td class="text-end">{{ line.plannedQuantity }}</td>
                  <td class="text-end">{{ line.consumedQuantity }}</td>
                  <td class="text-end">{{ line.producedQuantity }}</td>
                  <td>{{ line.notes ?? '' }}</td>
                  <td v-if="vm.order.status === 'Draft'">
                    <v-btn
                      icon="mdi-pencil"
                      size="x-small"
                      variant="text"
                      color="primary"
                      @click="openLineEdit(line)"
                    />
                    <v-btn
                      v-if="line.lineKind === 'Input'"
                      icon="mdi-delete"
                      size="x-small"
                      variant="text"
                      color="error"
                      @click="confirmDeleteLine(line)"
                    />
                  </td>
                </tr>
              </tbody>
            </v-table>
          </v-card>
        </v-window-item>

        <!-- CONSUMPTION -->
        <v-window-item value="consumption">
          <v-card :density="vm.layout.vuetifyDensity">
            <v-card-title class="text-subtitle-1 font-weight-medium d-flex align-center">
              <v-icon icon="mdi-package-down" class="mr-2" />
              {{ vm.t('production.consumption.title') }}
              <v-spacer />
              <v-btn
                v-if="vm.order.status === 'Released' || vm.order.status === 'InProgress'"
                size="small"
                color="primary"
                variant="tonal"
                prepend-icon="mdi-plus"
                @click="showConsumptionDialog = true"
              >
                {{ vm.t('production.consumption.record') }}
              </v-btn>
            </v-card-title>
            <v-card-text v-if="vm.consumptions.length === 0" class="text-medium-emphasis">
              {{ vm.t('production.consumption.empty') }}
            </v-card-text>
            <v-table v-else :density="vm.layout.vuetifyDensity">
              <thead>
                <tr>
                  <th>{{ vm.t('production.consumption.columns.consumedAt') }}</th>
                  <th>{{ vm.t('production.consumption.columns.product') }}</th>
                  <th class="text-end">{{ vm.t('production.consumption.columns.quantity') }}</th>
                  <th>{{ vm.t('production.consumption.columns.warehouse') }}</th>
                  <th>{{ vm.t('production.consumption.columns.batch') }}</th>
                  <th>{{ vm.t('production.consumption.columns.notes') }}</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="c in vm.consumptions" :key="c.id">
                  <td>{{ vm.formatDateTime(c.consumedAtUtc) }}</td>
                  <td>{{ vm.productNameById.get(c.productId) ?? c.productName ?? c.productId }}</td>
                  <td class="text-end">{{ c.quantity }}</td>
                  <td>{{ c.warehouseId }}</td>
                  <td>{{ c.batchNumber ?? (c.batchId ?? '—') }}</td>
                  <td>{{ c.notes ?? '' }}</td>
                </tr>
              </tbody>
            </v-table>
          </v-card>
        </v-window-item>

        <!-- OUTPUT -->
        <v-window-item value="output">
          <v-card :density="vm.layout.vuetifyDensity">
            <v-card-title class="text-subtitle-1 font-weight-medium d-flex align-center">
              <v-icon icon="mdi-package-up" class="mr-2" />
              {{ vm.t('production.output.title') }}
              <v-spacer />
              <v-btn
                v-if="vm.order.status === 'InProgress'"
                size="small"
                color="primary"
                variant="tonal"
                prepend-icon="mdi-plus"
                @click="showOutputDialog = true"
              >
                {{ vm.t('production.output.record') }}
              </v-btn>
            </v-card-title>
            <v-card-text v-if="vm.outputs.length === 0" class="text-medium-emphasis">
              {{ vm.t('production.output.empty') }}
            </v-card-text>
            <v-table v-else :density="vm.layout.vuetifyDensity">
              <thead>
                <tr>
                  <th>{{ vm.t('production.output.columns.producedAt') }}</th>
                  <th>{{ vm.t('production.output.columns.product') }}</th>
                  <th class="text-end">{{ vm.t('production.output.columns.quantity') }}</th>
                  <th>{{ vm.t('production.output.columns.warehouse') }}</th>
                  <th>{{ vm.t('production.output.columns.batch') }}</th>
                  <th>{{ vm.t('production.output.columns.notes') }}</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="o in vm.outputs" :key="o.id">
                  <td>{{ vm.formatDateTime(o.producedAtUtc) }}</td>
                  <td>{{ vm.productNameById.get(o.productId) ?? o.productName ?? o.productId }}</td>
                  <td class="text-end">{{ o.quantity }}</td>
                  <td>{{ o.warehouseId }}</td>
                  <td>{{ o.batchNumber ?? (o.batchId ?? '—') }}</td>
                  <td>{{ o.notes ?? '' }}</td>
                </tr>
              </tbody>
            </v-table>
          </v-card>
        </v-window-item>
      </v-window>
    </template>

    <!-- Confirm action dialogs -->
    <ConfirmDialog
      v-model="showReleaseDialog"
      :title="vm.t('production.orders.release')"
      :message="vm.t('production.orders.releaseMessage', { moNumber: vm.order?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.release')"
      color="success"
      icon="mdi-check"
      :loading="actionLoading"
      @confirm="onRelease"
    />
    <ConfirmDialog
      v-model="showStartDialog"
      :title="vm.t('production.orders.start')"
      :message="vm.t('production.orders.startMessage', { moNumber: vm.order?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.start')"
      color="amber-darken-2"
      icon="mdi-play"
      :loading="actionLoading"
      @confirm="onStart"
    />
    <ConfirmDialog
      v-model="showCompleteDialog"
      :title="vm.t('production.orders.complete')"
      :message="vm.t('production.orders.completeMessage', { moNumber: vm.order?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.complete')"
      color="green"
      icon="mdi-check-bold"
      :loading="actionLoading"
      @confirm="onComplete"
    />
    <ConfirmDialog
      v-model="showCloseDialog"
      :title="vm.t('production.orders.close')"
      :message="vm.t('production.orders.closeMessage', { moNumber: vm.order?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.close')"
      color="teal-darken-2"
      icon="mdi-lock"
      :loading="actionLoading"
      @confirm="onClose"
    />
    <ConfirmDialog
      v-model="showCancelDialog"
      :title="vm.t('production.orders.cancel')"
      :message="vm.t('production.orders.cancelMessage', { moNumber: vm.order?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.cancel')"
      color="error"
      icon="mdi-close"
      :loading="actionLoading"
      @confirm="onCancel"
    />

    <ConfirmDialog
      v-model="showDeleteLineDialog"
      :title="vm.t('production.orders.lines.remove')"
      :message="vm.t('production.orders.lines.removeMessage')"
      :confirm-text="vm.t('common.delete')"
      color="error"
      icon="mdi-delete"
      :loading="actionLoading"
      @confirm="deleteLine"
    />

    <ProductionOrderLineEditor
      v-if="vm.order"
      v-model="showLineEditor"
      :mo-id="vm.order.id"
      :line="editingLine"
      @saved="onLineSaved"
    />

    <MaterialConsumptionDialog
      v-if="vm.order"
      v-model="showConsumptionDialog"
      :mo-id="vm.order.id"
      :input-lines="vm.inputLines"
      @saved="onConsumptionSaved"
    />

    <ProductionOutputDialog
      v-if="vm.order"
      v-model="showOutputDialog"
      :mo-id="vm.order.id"
      :output-lines="vm.outputLines"
      @saved="onOutputSaved"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, reactive } from 'vue';
import { useRouter } from 'vue-router';
import { useProductionOrderDetailView } from '@features/production/composables/useProductionOrderDetailView';
import { useLayoutStore } from '@shared/stores/layout';
import { useNotificationStore } from '@shared/stores/notification';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import ConfirmDialog from '@shared/components/molecules/ConfirmDialog.vue';
import ProductionOrderLineEditor from '@features/production/components/organisms/ProductionOrderLineEditor.vue';
import MaterialConsumptionDialog from '@features/production/components/organisms/MaterialConsumptionDialog.vue';
import ProductionOutputDialog from '@features/production/components/organisms/ProductionOutputDialog.vue';
import { deleteProductionOrderLine } from '@features/production/api/productionOrders';
import type { ProductionOrderLineDto } from '@features/production/types/production';

const router = useRouter();
const layout = useLayoutStore();
const notification = useNotificationStore();
const vm = reactive(useProductionOrderDetailView());

const activeTab = ref<'lines' | 'consumption' | 'output'>('lines');
const showReleaseDialog = ref(false);
const showStartDialog = ref(false);
const showCompleteDialog = ref(false);
const showCloseDialog = ref(false);
const showCancelDialog = ref(false);
const showLineEditor = ref(false);
const showConsumptionDialog = ref(false);
const showOutputDialog = ref(false);
const showDeleteLineDialog = ref(false);
const actionLoading = ref(false);
const editingLine = ref<ProductionOrderLineDto | null>(null);
const lineToDelete = ref<ProductionOrderLineDto | null>(null);

function handleEdit(): void {
  if (layout.isPageMode) {
    router.push({ name: 'production-order-edit', params: { id: vm.moId } });
  } else {
    // detail page always navigates to edit page for consistency with other features
    router.push({ name: 'production-order-edit', params: { id: vm.moId } });
  }
}

async function runAction(
  fn: () => Promise<void>,
  closeRef: { value: boolean },
): Promise<void> {
  actionLoading.value = true;
  try {
    await fn();
    closeRef.value = false;
  } finally {
    actionLoading.value = false;
  }
}

async function onRelease(): Promise<void> {
  await runAction(vm.handleRelease, showReleaseDialog);
}
async function onStart(): Promise<void> {
  await runAction(vm.handleStart, showStartDialog);
}
async function onComplete(): Promise<void> {
  await runAction(vm.handleComplete, showCompleteDialog);
}
async function onClose(): Promise<void> {
  await runAction(vm.handleClose, showCloseDialog);
}
async function onCancel(): Promise<void> {
  await runAction(vm.handleCancel, showCancelDialog);
}

function openLineAdd(): void {
  editingLine.value = null;
  showLineEditor.value = true;
}

function openLineEdit(line: ProductionOrderLineDto): void {
  editingLine.value = line;
  showLineEditor.value = true;
}

function confirmDeleteLine(line: ProductionOrderLineDto): void {
  lineToDelete.value = line;
  showDeleteLineDialog.value = true;
}

async function deleteLine(): Promise<void> {
  if (!lineToDelete.value || !vm.order) return;
  actionLoading.value = true;
  try {
    await deleteProductionOrderLine(vm.order.id, lineToDelete.value.id);
    notification.success(vm.t('production.orders.lines.removed'));
    showDeleteLineDialog.value = false;
    await vm.loadOrder();
  } catch (err) {
    notification.error(getApiErrorMessage(err, vm.t));
  } finally {
    actionLoading.value = false;
  }
}

async function onLineSaved(): Promise<void> {
  showLineEditor.value = false;
  await vm.loadOrder();
}

async function onConsumptionSaved(): Promise<void> {
  showConsumptionDialog.value = false;
  await vm.loadOrder();
}

async function onOutputSaved(): Promise<void> {
  showOutputDialog.value = false;
  await vm.loadOrder();
}

// expose reactivity context for template
void reactive;
</script>
