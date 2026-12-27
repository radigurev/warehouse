<template>
  <v-dialog v-model="visible" max-width="700" persistent>
    <v-card class="d-flex flex-column">
      <v-card-title class="text-h6">
        <v-icon icon="mdi-package-down" class="mr-2" />
        {{ t('production.consumption.record') }}
      </v-card-title>

      <v-card-text>
        <v-form ref="formRef" @submit.prevent="handleSubmit">
          <v-row dense>
            <v-col cols="12">
              <v-select
                v-model="form.productionOrderLineId"
                :label="t('production.consumption.form.line')"
                prepend-inner-icon="mdi-format-list-bulleted"
                :density="layout.vuetifyDensity"
                :items="inputLines"
                :item-title="(l) => `${l.productName ?? l.productId} (${t('production.orders.lines.plannedQuantity')}: ${l.plannedQuantity})`"
                item-value="id"
                :rules="[rules.requiredSelect]"
              />
            </v-col>

            <v-col cols="12" md="6">
              <v-select
                v-model="form.warehouseId"
                :label="t('production.consumption.form.warehouse')"
                prepend-inner-icon="mdi-warehouse"
                :density="layout.vuetifyDensity"
                :items="warehouses"
                item-title="name"
                item-value="id"
                :loading="warehousesLoading"
                clearable
              />
            </v-col>

            <v-col cols="12" md="6">
              <v-number-input
                v-model="form.quantity"
                :precision="4"
                :label="t('production.consumption.form.quantity')"
                prepend-inner-icon="mdi-counter"
                :density="layout.vuetifyDensity"
                :rules="[rules.positive]"
              />
            </v-col>

            <v-col cols="12" md="6">
              <v-number-input
                v-model="form.batchId"
                :label="t('production.consumption.form.batchId')"
                prepend-inner-icon="mdi-barcode"
                :density="layout.vuetifyDensity"
                :rules="[rules.wholeNumber]"
                clearable
              />
            </v-col>

            <v-col cols="12">
              <v-textarea
                v-model="form.notes"
                :label="t('production.consumption.form.notes')"
                prepend-inner-icon="mdi-note-text"
                :density="layout.vuetifyDensity"
                rows="2"
                auto-grow
              />
            </v-col>
          </v-row>
        </v-form>
      </v-card-text>

      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="cancel">{{ t('common.cancel') }}</v-btn>
        <v-btn color="primary" variant="flat" :loading="loading" @click="handleSubmit">
          {{ t('production.consumption.record') }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, reactive, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useNotificationStore } from '@shared/stores/notification';
import { useLayoutStore } from '@shared/stores/layout';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import { recordMaterialConsumption } from '@features/production/api/materialConsumption';
import { searchWarehouses } from '@features/inventory/api/warehouses';
import type { ProductionOrderLineDto } from '@features/production/types/production';
import type { WarehouseDto } from '@features/inventory/types/inventory';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();

const visible = defineModel<boolean>({ required: true });

const props = defineProps<{
  moId: number;
  inputLines: ProductionOrderLineDto[];
}>();

const emit = defineEmits<{
  saved: [];
}>();

const formRef = ref();
const loading = ref(false);
const warehouses = ref<WarehouseDto[]>([]);
const warehousesLoading = ref(false);

const form = reactive({
  productionOrderLineId: null as number | null,
  warehouseId: null as number | null,
  quantity: 1,
  batchId: null as number | null,
  notes: '',
});

async function loadWarehouses(): Promise<void> {
  warehousesLoading.value = true;
  try {
    const res = await searchWarehouses({
      includeDeleted: false,
      sortBy: 'name',
      sortDescending: false,
      page: 1,
      pageSize: 1000,
    });
    warehouses.value = res.items;
  } catch {
    // silent
  } finally {
    warehousesLoading.value = false;
  }
}

onMounted(() => loadWarehouses());

function reset(): void {
  form.productionOrderLineId = null;
  form.warehouseId = null;
  form.quantity = 1;
  form.batchId = null;
  form.notes = '';
}

watch(visible, (v) => {
  if (v) reset();
});

const rules = {
  requiredSelect: (v: number | null) => v !== null || t('common.required'),
  positive: (v: number | null) => (v !== null && v !== undefined && v > 0) || t('validation.mustBePositive'),
  wholeNumber: (v: number | null) => v === null || Number.isInteger(v) || t('validation.mustBeWholeNumber'),
};

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;
  const line = props.inputLines.find((l) => l.id === form.productionOrderLineId);
  if (!line) {
    notification.error(t('common.required'));
    return;
  }
  loading.value = true;
  try {
    await recordMaterialConsumption(props.moId, {
      productionOrderLineId: form.productionOrderLineId!,
      productId: line.productId,
      warehouseId: form.warehouseId,
      quantity: form.quantity,
      batchId: form.batchId,
      notes: form.notes || null,
    });
    notification.success(t('production.consumption.recorded'));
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
}
</script>
