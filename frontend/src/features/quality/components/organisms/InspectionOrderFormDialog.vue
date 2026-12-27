<template>
  <FormWrapper
    v-model="visible"
    :mode="mode"
    max-width="900"
    :title="t('quality.inspections.create')"
    icon="mdi-clipboard-list"
    @back="cancel"
  >
    <v-card-title class="text-h6">
      {{ t('quality.inspections.create') }}
    </v-card-title>

    <v-card-text>
      <v-form ref="formRef" @submit.prevent="handleSubmit">
        <v-row dense>
          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.triggerSource"
              :label="t('quality.inspections.form.triggerSource')"
              prepend-inner-icon="mdi-source-branch"
              :density="layout.vuetifyDensity"
              :items="triggerSources"
              item-title="title"
              item-value="value"
              :rules="[rules.requiredSelect]"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.warehouseId"
              :label="t('quality.inspections.form.warehouse')"
              prepend-inner-icon="mdi-warehouse"
              :density="layout.vuetifyDensity"
              :items="warehouses"
              item-title="name"
              item-value="id"
              :loading="warehousesLoading"
              :rules="[rules.requiredSelect]"
            />
          </v-col>

          <template v-if="form.triggerSource !== 'Manual'">
            <v-col v-bind="grid.fieldCols">
              <v-select
                v-model="form.sourceReferenceType"
                :label="t('quality.inspections.form.sourceReferenceType')"
                prepend-inner-icon="mdi-link-variant"
                :density="layout.vuetifyDensity"
                :items="sourceReferenceTypes"
                item-title="title"
                item-value="value"
                :rules="[rules.requiredSelect]"
              />
            </v-col>
            <v-col v-bind="grid.fieldCols">
              <v-number-input
                v-model="form.sourceReferenceId"
                :label="t('quality.inspections.form.sourceReferenceId')"
                prepend-inner-icon="mdi-pound"
                :density="layout.vuetifyDensity"
                :rules="[rules.positive, rules.wholeNumber]"
              />
            </v-col>
          </template>

          <v-col v-bind="grid.fullCols">
            <v-textarea
              v-model="form.notes"
              :label="t('quality.inspections.form.notes')"
              prepend-inner-icon="mdi-note-text"
              :density="layout.vuetifyDensity"
              :rules="[rules.notesLength]"
              rows="2"
              auto-grow
            />
          </v-col>
        </v-row>

        <v-divider class="my-4" />

        <div class="d-flex align-center mb-2">
          <div class="text-subtitle-2">
            {{ t('quality.inspections.lines.title') }}
          </div>
          <v-spacer />
          <v-btn
            size="small"
            color="primary"
            variant="tonal"
            prepend-icon="mdi-plus"
            @click="openLineEditor"
          >
            {{ t('quality.inspections.lines.add') }}
          </v-btn>
        </div>

        <v-alert
          v-if="formLines.length === 0"
          type="info"
          variant="tonal"
          density="compact"
        >
          {{ t('quality.inspections.lines.empty') }}
        </v-alert>

        <v-table v-else :density="layout.vuetifyDensity">
          <thead>
            <tr>
              <th>{{ t('quality.inspections.lines.qualityTest') }}</th>
              <th>{{ t('quality.inspections.lines.product') }}</th>
              <th>{{ t('quality.inspections.lines.batch') }}</th>
              <th class="text-end">
                {{ t('quality.inspections.lines.sampledQuantity') }}
              </th>
              <th>{{ t('quality.inspections.lines.notes') }}</th>
              <th style="width: 80px"></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(line, idx) in formLines" :key="idx">
              <td>{{ getTestLabel(line.qualityTestId) }}</td>
              <td>{{ getProductLabel(line.productId) }}</td>
              <td>{{ line.batchId ?? '—' }}</td>
              <td class="text-end">{{ line.sampledQuantity }}</td>
              <td>{{ line.notes ?? '' }}</td>
              <td>
                <v-btn
                  icon="mdi-delete"
                  size="x-small"
                  variant="text"
                  color="error"
                  @click="removeLine(idx)"
                />
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-form>
    </v-card-text>

    <v-card-actions>
      <v-spacer />
      <v-btn variant="text" @click="cancel">{{ t('common.cancel') }}</v-btn>
      <v-btn color="primary" variant="flat" :loading="loading" @click="handleSubmit">
        {{ t('common.save') }}
      </v-btn>
    </v-card-actions>

    <InspectionLineFormDialog
      v-model="showLineEditor"
      :warehouse-id="form.warehouseId"
      @saved="addLine"
    />
  </FormWrapper>
</template>

<script setup lang="ts">
import { ref, reactive, computed, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useNotificationStore } from '@shared/stores/notification';
import { useLayoutStore } from '@shared/stores/layout';
import { useFormGrid } from '@shared/composables/useFormGrid';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import FormWrapper from '@shared/components/molecules/FormWrapper.vue';
import InspectionLineFormDialog from '@features/quality/components/organisms/InspectionLineFormDialog.vue';
import { createInspectionOrder } from '@features/quality/api/inspectionOrders';
import { searchWarehouses } from '@features/inventory/api/warehouses';
import { searchProducts } from '@features/inventory/api/products';
import { useQualityStore } from '@features/quality/store';
import type {
  AddInspectionLineRequest,
  TriggerSource,
  SourceReferenceType,
} from '@features/quality/types/quality';
import type { ProductDto, WarehouseDto } from '@features/inventory/types/inventory';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();
const grid = useFormGrid();
const qualityStore = useQualityStore();

const visible = defineModel<boolean>({ required: true });

const props = defineProps<{
  mode?: 'dialog' | 'page';
}>();

const emit = defineEmits<{
  saved: [];
  cancelled: [];
}>();

const formRef = ref();
const loading = ref(false);
const showLineEditor = ref(false);
const warehouses = ref<WarehouseDto[]>([]);
const warehousesLoading = ref(false);
const productsById = ref<Map<number, ProductDto>>(new Map());

const form = reactive({
  triggerSource: 'Manual' as TriggerSource,
  sourceReferenceType: null as SourceReferenceType | null,
  sourceReferenceId: null as number | null,
  warehouseId: null as number | null,
  notes: '',
});

const formLines = ref<AddInspectionLineRequest[]>([]);

const triggerSources = computed(() => [
  { title: t('quality.inspections.triggerSources.Manual'), value: 'Manual' },
  { title: t('quality.inspections.triggerSources.GoodsReceipt'), value: 'GoodsReceipt' },
  { title: t('quality.inspections.triggerSources.ProductionOutput'), value: 'ProductionOutput' },
]);

const sourceReferenceTypes = computed(() => [
  { title: t('quality.inspections.sourceReferenceTypes.GoodsReceipt'), value: 'GoodsReceipt' },
  { title: t('quality.inspections.sourceReferenceTypes.ProductionOrder'), value: 'ProductionOrder' },
]);

async function loadDropdowns(): Promise<void> {
  warehousesLoading.value = true;
  try {
    const [whRes] = await Promise.all([
      searchWarehouses({
        includeDeleted: false,
        sortBy: 'name',
        sortDescending: false,
        page: 1,
        pageSize: 1000,
      }),
      qualityStore.loadActiveTests(),
    ]);
    warehouses.value = whRes.items;
  } catch {
    // silent
  } finally {
    warehousesLoading.value = false;
  }
}

async function resetForm(): Promise<void> {
  form.triggerSource = 'Manual';
  form.sourceReferenceType = null;
  form.sourceReferenceId = null;
  form.warehouseId = null;
  form.notes = '';
  formLines.value = [];
}

onMounted(() => loadDropdowns());

watch(visible, async (v) => {
  if (v) {
    await resetForm();
  }
});

const rules = {
  requiredSelect: (v: unknown) =>
    v !== null && v !== undefined || t('common.required'),
  positive: (v: number | null) =>
    (v !== null && v !== undefined && v > 0) || t('validation.mustBePositive'),
  wholeNumber: (v: number | null) => v === null || Number.isInteger(v) || t('validation.mustBeWholeNumber'),
  notesLength: (v: string) => !v || v.length <= 2000 || t('validation.notesLength'),
};

function openLineEditor(): void {
  if (!form.warehouseId) {
    notification.error(t('quality.inspections.form.warehouseFirst'));
    return;
  }
  showLineEditor.value = true;
}

async function addLine(line: AddInspectionLineRequest): Promise<void> {
  // Cache the product for label display
  if (!productsById.value.has(line.productId)) {
    try {
      const pRes = await searchProducts({
        includeDeleted: false,
        sortDescending: false,
        page: 1,
        pageSize: 1,
      });
      // fallback: just lookup the matching product if available
      const match = pRes.items.find((p) => p.id === line.productId);
      if (match) productsById.value.set(line.productId, match);
    } catch {
      // ignore
    }
  }
  formLines.value.push(line);
  showLineEditor.value = false;
}

function removeLine(idx: number): void {
  formLines.value.splice(idx, 1);
}

function getTestLabel(testId: number): string {
  const test = qualityStore.activeTests.find((t) => t.id === testId);
  return test ? `${test.code} v${test.version} — ${test.name}` : String(testId);
}

function getProductLabel(productId: number): string {
  const p = productsById.value.get(productId);
  return p ? `${p.code} — ${p.name}` : String(productId);
}

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;

  loading.value = true;
  try {
    await createInspectionOrder({
      triggerSource: form.triggerSource,
      sourceReferenceType:
        form.triggerSource === 'Manual' ? null : form.sourceReferenceType,
      sourceReferenceId:
        form.triggerSource === 'Manual' ? null : form.sourceReferenceId,
      warehouseId: form.warehouseId!,
      notes: form.notes || null,
      lines: formLines.value,
    });
    notification.success(t('quality.inspections.created'));
    visible.value = false;
    emit('saved');
  } catch (err) {
    notification.error(getApiErrorMessage(err, t));
  } finally {
    loading.value = false;
  }
}

function cancel(): void {
  visible.value = false;
  emit('cancelled');
}
</script>
