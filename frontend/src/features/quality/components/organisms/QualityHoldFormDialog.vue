<template>
  <FormWrapper
    v-model="visible"
    :mode="mode"
    max-width="800"
    :title="t('quality.holds.create')"
    icon="mdi-lock-alert"
    @back="cancel"
  >
    <v-card-title class="text-h6">
      {{ t('quality.holds.create') }}
    </v-card-title>

    <v-card-text>
      <v-alert type="info" variant="tonal" density="compact" class="mb-4">
        {{ t('quality.holds.advisoryNote') }}
      </v-alert>

      <v-form ref="formRef" @submit.prevent="handleSubmit">
        <v-row dense>
          <v-col v-bind="grid.fieldCols">
            <v-autocomplete
              v-model="form.productId"
              :label="t('quality.holds.form.product')"
              prepend-inner-icon="mdi-package-variant-closed"
              :density="layout.vuetifyDensity"
              :items="products"
              :item-title="(p) => `${p.code} — ${p.name}`"
              item-value="id"
              :loading="productsLoading"
              :rules="[rules.requiredSelect]"
              @update:model-value="onProductChange"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-autocomplete
              v-model="form.batchId"
              :label="t('quality.holds.form.batch')"
              prepend-inner-icon="mdi-barcode"
              :density="layout.vuetifyDensity"
              :items="batches"
              item-title="batchNumber"
              item-value="id"
              :loading="batchesLoading"
              :disabled="!form.productId"
              :rules="[rules.requiredSelect]"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.warehouseId"
              :label="t('quality.holds.form.warehouse')"
              prepend-inner-icon="mdi-warehouse"
              :density="layout.vuetifyDensity"
              :items="warehouses"
              item-title="name"
              item-value="id"
              :loading="warehousesLoading"
              :rules="[rules.requiredSelect]"
              @update:model-value="onWarehouseChange"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-autocomplete
              v-model="form.locationId"
              :label="t('quality.holds.form.location')"
              prepend-inner-icon="mdi-map-marker"
              :density="layout.vuetifyDensity"
              :items="locations"
              :item-title="(l) => `${l.code} — ${l.name}`"
              item-value="id"
              :loading="locationsLoading"
              :disabled="!form.warehouseId"
              clearable
            />
          </v-col>

          <v-col v-bind="grid.fullCols">
            <v-textarea
              v-model="form.reason"
              :label="t('quality.holds.form.reason')"
              prepend-inner-icon="mdi-alert"
              :density="layout.vuetifyDensity"
              :rules="[rules.required, rules.reasonLength]"
              rows="2"
              auto-grow
              maxlength="200"
              counter
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-number-input
              v-model="form.inspectionOrderId"
              :label="t('quality.holds.form.inspectionOrderId')"
              prepend-inner-icon="mdi-link-variant"
              :density="layout.vuetifyDensity"
              :rules="[rules.wholeNumber]"
              clearable
            />
          </v-col>

          <v-col v-bind="grid.fullCols">
            <v-textarea
              v-model="form.notes"
              :label="t('quality.holds.form.notes')"
              prepend-inner-icon="mdi-note-text"
              :density="layout.vuetifyDensity"
              :rules="[rules.notesLength]"
              rows="2"
              auto-grow
              maxlength="2000"
            />
          </v-col>
        </v-row>
      </v-form>
    </v-card-text>

    <v-card-actions>
      <v-spacer />
      <v-btn variant="text" @click="cancel">{{ t('common.cancel') }}</v-btn>
      <v-btn color="error" variant="flat" :loading="loading" @click="handleSubmit">
        {{ t('quality.holds.placeHold') }}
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
import FormWrapper from '@shared/components/molecules/FormWrapper.vue';
import { placeQualityHold } from '@features/quality/api/qualityHolds';
import { searchProducts } from '@features/inventory/api/products';
import { searchBatches } from '@features/inventory/api/batches';
import { searchWarehouses } from '@features/inventory/api/warehouses';
import { searchLocations } from '@features/inventory/api/storage-locations';
import type {
  ProductDto,
  BatchDto,
  WarehouseDto,
  StorageLocationDto,
} from '@features/inventory/types/inventory';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();
const grid = useFormGrid();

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
const products = ref<ProductDto[]>([]);
const productsLoading = ref(false);
const batches = ref<BatchDto[]>([]);
const batchesLoading = ref(false);
const warehouses = ref<WarehouseDto[]>([]);
const warehousesLoading = ref(false);
const locations = ref<StorageLocationDto[]>([]);
const locationsLoading = ref(false);

const form = reactive({
  productId: null as number | null,
  batchId: null as number | null,
  warehouseId: null as number | null,
  locationId: null as number | null,
  reason: '',
  inspectionOrderId: null as number | null,
  notes: '',
});

async function loadDropdowns(): Promise<void> {
  productsLoading.value = true;
  warehousesLoading.value = true;
  try {
    const [pRes, whRes] = await Promise.all([
      searchProducts({
        includeDeleted: false,
        sortDescending: false,
        page: 1,
        pageSize: 1000,
      }),
      searchWarehouses({
        includeDeleted: false,
        sortBy: 'name',
        sortDescending: false,
        page: 1,
        pageSize: 1000,
      }),
    ]);
    products.value = pRes.items;
    warehouses.value = whRes.items;
  } catch {
    // silent
  } finally {
    productsLoading.value = false;
    warehousesLoading.value = false;
  }
}

async function onProductChange(productId: number | null): Promise<void> {
  form.batchId = null;
  batches.value = [];
  if (!productId) return;
  batchesLoading.value = true;
  try {
    const bRes = await searchBatches({
      productId,
      isActive: true,
      sortDescending: false,
      page: 1,
      pageSize: 200,
    } as never);
    batches.value = bRes.items;
  } catch {
    // ignore
  } finally {
    batchesLoading.value = false;
  }
}

async function onWarehouseChange(warehouseId: number | null): Promise<void> {
  form.locationId = null;
  locations.value = [];
  if (!warehouseId) return;
  locationsLoading.value = true;
  try {
    const lRes = await searchLocations({
      warehouseId,
      sortDescending: false,
      page: 1,
      pageSize: 1000,
    } as never);
    locations.value = lRes.items;
  } catch {
    // ignore
  } finally {
    locationsLoading.value = false;
  }
}

onMounted(() => loadDropdowns());

watch(visible, (v) => {
  if (v) {
    form.productId = null;
    form.batchId = null;
    form.warehouseId = null;
    form.locationId = null;
    form.reason = '';
    form.inspectionOrderId = null;
    form.notes = '';
    batches.value = [];
    locations.value = [];
  }
});

const rules = {
  required: (v: string) => !!v || t('common.required'),
  requiredSelect: (v: unknown) =>
    v !== null && v !== undefined || t('common.required'),
  reasonLength: (v: string) =>
    !v || v.length <= 200 || t('quality.holds.validation.reasonLength'),
  notesLength: (v: string) => !v || v.length <= 2000 || t('validation.notesLength'),
  wholeNumber: (v: number | null) => v === null || Number.isInteger(v) || t('validation.mustBeWholeNumber'),
};

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;

  loading.value = true;
  try {
    await placeQualityHold({
      productId: form.productId!,
      batchId: form.batchId!,
      warehouseId: form.warehouseId!,
      locationId: form.locationId,
      reason: form.reason,
      inspectionOrderId: form.inspectionOrderId,
      notes: form.notes || null,
    });
    notification.success(t('quality.holds.placed'));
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
