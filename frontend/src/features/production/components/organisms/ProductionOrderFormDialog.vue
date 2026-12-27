<template>
  <FormWrapper
    v-model="visible"
    :mode="mode"
    max-width="900"
    :title="isEdit ? t('production.orders.edit') : t('production.orders.create')"
    :icon="isEdit ? 'mdi-factory' : 'mdi-factory'"
    @back="cancel"
  >
    <v-card-title class="text-h6">
      {{ isEdit ? t('production.orders.edit') : t('production.orders.create') }}
    </v-card-title>

    <v-card-text>
      <v-form ref="formRef" @submit.prevent="handleSubmit">
        <v-row dense>
          <v-col v-bind="grid.fieldCols">
            <v-autocomplete
              v-model="form.parentProductId"
              :label="t('production.orders.form.parentProduct')"
              prepend-inner-icon="mdi-package-variant-closed"
              :density="layout.vuetifyDensity"
              :items="products"
              item-title="name"
              item-value="id"
              :loading="productsLoading"
              :rules="[rules.requiredSelect]"
              :readonly="isEdit"
              @update:model-value="onParentProductChange"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.bomId"
              :label="t('production.orders.form.bom')"
              prepend-inner-icon="mdi-format-list-bulleted-type"
              :density="layout.vuetifyDensity"
              :items="boms"
              item-title="name"
              item-value="id"
              :loading="bomLoading"
              :rules="[rules.requiredSelect]"
              :readonly="isEdit"
              :no-data-text="t('production.orders.form.noBomForProduct')"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.workCenterId"
              :label="t('production.orders.form.workCenter')"
              prepend-inner-icon="mdi-cog"
              :density="layout.vuetifyDensity"
              :items="workCenters"
              item-title="name"
              item-value="id"
              :loading="workCentersLoading"
              :rules="[rules.requiredSelect]"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.destinationWarehouseId"
              :label="t('production.orders.form.warehouse')"
              prepend-inner-icon="mdi-warehouse"
              :density="layout.vuetifyDensity"
              :items="warehouses"
              item-title="name"
              item-value="id"
              :loading="warehousesLoading"
              :rules="[rules.requiredSelect]"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-text-field
              v-model.number="form.plannedOutputQuantity"
              :label="t('production.orders.form.plannedOutputQuantity')"
              prepend-inner-icon="mdi-counter"
              :density="layout.vuetifyDensity"
              type="number"
              :min="0.0001"
              step="any"
              :rules="[rules.positive]"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-menu v-model="startDateMenu" :close-on-content-click="false">
              <template #activator="{ props: menuProps }">
                <v-text-field
                  v-bind="menuProps"
                  :model-value="form.plannedStartDate"
                  :label="t('production.orders.form.plannedStartDate')"
                  prepend-inner-icon="mdi-calendar-start"
                  :density="layout.vuetifyDensity"
                  readonly
                  clearable
                  @click:clear="form.plannedStartDate = ''"
                />
              </template>
              <v-date-picker
                :model-value="form.plannedStartDate ? new Date(form.plannedStartDate + 'T00:00:00') : undefined"
                color="primary"
                show-adjacent-months
                @update:model-value="onStartDatePicked"
              />
            </v-menu>
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-menu v-model="endDateMenu" :close-on-content-click="false">
              <template #activator="{ props: menuProps }">
                <v-text-field
                  v-bind="menuProps"
                  :model-value="form.plannedEndDate"
                  :label="t('production.orders.form.plannedEndDate')"
                  prepend-inner-icon="mdi-calendar-end"
                  :density="layout.vuetifyDensity"
                  readonly
                  clearable
                  @click:clear="form.plannedEndDate = ''"
                />
              </template>
              <v-date-picker
                :model-value="form.plannedEndDate ? new Date(form.plannedEndDate + 'T00:00:00') : undefined"
                color="primary"
                show-adjacent-months
                @update:model-value="onEndDatePicked"
              />
            </v-menu>
          </v-col>

          <v-col v-bind="grid.fullCols">
            <v-textarea
              v-model="form.notes"
              :label="t('production.orders.form.notes')"
              prepend-inner-icon="mdi-note-text"
              :density="layout.vuetifyDensity"
              :rules="[rules.notesLength]"
              rows="2"
              auto-grow
            />
          </v-col>
        </v-row>

        <div v-if="!isEdit" class="mt-4">
          <v-alert type="info" variant="tonal" density="compact">
            {{ t('production.orders.form.bomAutoPopulateHint') }}
          </v-alert>
        </div>
      </v-form>
    </v-card-text>

    <v-card-actions>
      <v-spacer />
      <v-btn variant="text" @click="cancel">{{ t('common.cancel') }}</v-btn>
      <v-btn color="primary" variant="flat" :loading="loading" @click="handleSubmit">
        {{ t('common.save') }}
      </v-btn>
    </v-card-actions>
  </FormWrapper>
</template>

<script setup lang="ts">
import { ref, reactive, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useNotificationStore } from '@shared/stores/notification';
import { useLayoutStore } from '@shared/stores/layout';
import { useFormGrid } from '@shared/composables/useFormGrid';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import { toDateOnly } from '@shared/utils/formatDate';
import FormWrapper from '@shared/components/molecules/FormWrapper.vue';
import {
  createProductionOrder,
  updateProductionOrder,
  getProductionOrderById,
} from '@features/production/api/productionOrders';
import { searchWorkCenters } from '@features/production/api/workCenters';
import { searchProducts } from '@features/inventory/api/products';
import { searchWarehouses } from '@features/inventory/api/warehouses';
import { getBomByProductId } from '@features/inventory/api/bom';
import type { WorkCenterDto } from '@features/production/types/production';
import type { ProductDto, WarehouseDto, BomDto } from '@features/inventory/types/inventory';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();
const grid = useFormGrid();

const visible = defineModel<boolean>({ required: true });

const props = defineProps<{
  moId?: number | null;
  mode?: 'dialog' | 'page';
}>();

const emit = defineEmits<{
  saved: [];
  cancelled: [];
}>();

const isEdit = ref(false);
const formRef = ref();
const loading = ref(false);
const products = ref<ProductDto[]>([]);
const productsLoading = ref(false);
const workCenters = ref<WorkCenterDto[]>([]);
const workCentersLoading = ref(false);
const warehouses = ref<WarehouseDto[]>([]);
const warehousesLoading = ref(false);
const boms = ref<BomDto[]>([]);
const bomLoading = ref(false);

const startDateMenu = ref(false);
const endDateMenu = ref(false);

const form = reactive({
  parentProductId: null as number | null,
  bomId: null as number | null,
  workCenterId: null as number | null,
  destinationWarehouseId: null as number | null,
  plannedOutputQuantity: 1,
  plannedStartDate: '',
  plannedEndDate: '',
  notes: '',
});

async function loadDropdowns(): Promise<void> {
  productsLoading.value = true;
  workCentersLoading.value = true;
  warehousesLoading.value = true;
  try {
    const [prodRes, wcRes, whRes] = await Promise.all([
      searchProducts({ includeDeleted: false, sortDescending: false, page: 1, pageSize: 1000 }),
      searchWorkCenters({ isActive: true, sortBy: 'name', sortDescending: false, page: 1, pageSize: 1000 }),
      searchWarehouses({ includeDeleted: false, sortBy: 'name', sortDescending: false, page: 1, pageSize: 1000 }),
    ]);
    products.value = prodRes.items;
    workCenters.value = wcRes.items;
    warehouses.value = whRes.items;
  } catch {
    // silent — handled per-field at submission
  } finally {
    productsLoading.value = false;
    workCentersLoading.value = false;
    warehousesLoading.value = false;
  }
}

async function onParentProductChange(productId: number | null): Promise<void> {
  form.bomId = null;
  boms.value = [];
  if (!productId) return;
  bomLoading.value = true;
  try {
    const bom = await getBomByProductId(productId);
    if (bom) {
      boms.value = [bom];
      form.bomId = bom.id;
    }
  } catch {
    // silent — user will see "no BOM" message
  } finally {
    bomLoading.value = false;
  }
}

onMounted(() => loadDropdowns());

async function populateForm(): Promise<void> {
  if (visible.value && props.moId) {
    isEdit.value = true;
    try {
      const detail = await getProductionOrderById(props.moId);
      form.parentProductId = detail.parentProductId;
      form.bomId = detail.bomId;
      form.workCenterId = detail.workCenterId;
      form.destinationWarehouseId = detail.destinationWarehouseId;
      form.plannedOutputQuantity = detail.plannedOutputQuantity;
      form.plannedStartDate = detail.plannedStartDate ? detail.plannedStartDate.substring(0, 10) : '';
      form.plannedEndDate = detail.plannedEndDate ? detail.plannedEndDate.substring(0, 10) : '';
      form.notes = detail.notes ?? '';
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
      cancel();
    }
  } else if (visible.value) {
    isEdit.value = false;
    form.parentProductId = null;
    form.bomId = null;
    form.workCenterId = null;
    form.destinationWarehouseId = null;
    form.plannedOutputQuantity = 1;
    form.plannedStartDate = '';
    form.plannedEndDate = '';
    form.notes = '';
    boms.value = [];
  }
}

watch(visible, populateForm, { immediate: true });
watch(() => props.moId, populateForm);

function onStartDatePicked(value: unknown): void {
  if (value instanceof Date) {
    form.plannedStartDate = toDateOnly(value);
  } else {
    form.plannedStartDate = '';
  }
  startDateMenu.value = false;
}

function onEndDatePicked(value: unknown): void {
  if (value instanceof Date) {
    form.plannedEndDate = toDateOnly(value);
  } else {
    form.plannedEndDate = '';
  }
  endDateMenu.value = false;
}

const rules = {
  requiredSelect: (v: number | null) => v !== null || t('common.required'),
  positive: (v: number | null) =>
    (v !== null && v !== undefined && v > 0) || t('validation.mustBePositive'),
  notesLength: (v: string) => !v || v.length <= 2000 || t('validation.notesLength'),
};

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;

  loading.value = true;
  try {
    if (isEdit.value && props.moId) {
      await updateProductionOrder(props.moId, {
        workCenterId: form.workCenterId!,
        destinationWarehouseId: form.destinationWarehouseId!,
        plannedOutputQuantity: form.plannedOutputQuantity,
        plannedStartDate: form.plannedStartDate || null,
        plannedEndDate: form.plannedEndDate || null,
        notes: form.notes || null,
      });
      notification.success(t('production.orders.updated'));
    } else {
      await createProductionOrder({
        parentProductId: form.parentProductId!,
        bomId: form.bomId!,
        workCenterId: form.workCenterId!,
        destinationWarehouseId: form.destinationWarehouseId!,
        plannedOutputQuantity: form.plannedOutputQuantity,
        plannedStartDate: form.plannedStartDate || null,
        plannedEndDate: form.plannedEndDate || null,
        notes: form.notes || null,
      });
      notification.success(t('production.orders.created'));
    }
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
