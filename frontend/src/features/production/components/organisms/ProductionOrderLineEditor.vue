<template>
  <v-dialog v-model="visible" max-width="600" persistent>
    <v-card class="d-flex flex-column">
      <v-card-title class="text-h6">
        <v-icon :icon="isEdit ? 'mdi-pencil' : 'mdi-plus'" class="mr-2" />
        {{ isEdit ? t('production.orders.lines.edit') : t('production.orders.lines.add') }}
      </v-card-title>

      <v-card-text>
        <v-form ref="formRef" @submit.prevent="handleSubmit">
          <v-row dense>
            <v-col cols="12">
              <v-autocomplete
                v-model="form.productId"
                :label="t('production.orders.lines.product')"
                prepend-inner-icon="mdi-package-variant-closed"
                :density="layout.vuetifyDensity"
                :items="products"
                item-title="name"
                item-value="id"
                :loading="productsLoading"
                :rules="[rules.requiredSelect]"
                :readonly="isEdit"
              />
            </v-col>

            <v-col cols="12">
              <v-text-field
                v-model.number="form.plannedQuantity"
                :label="t('production.orders.lines.plannedQuantity')"
                prepend-inner-icon="mdi-counter"
                :density="layout.vuetifyDensity"
                type="number"
                :min="0.0001"
                step="any"
                :rules="[rules.positive]"
              />
            </v-col>

            <v-col cols="12">
              <v-textarea
                v-model="form.notes"
                :label="t('production.orders.lines.notes')"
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
          {{ t('common.save') }}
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
import {
  addProductionOrderLine,
  updateProductionOrderLine,
} from '@features/production/api/productionOrders';
import { searchProducts } from '@features/inventory/api/products';
import type { ProductionOrderLineDto } from '@features/production/types/production';
import type { ProductDto } from '@features/inventory/types/inventory';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();

const visible = defineModel<boolean>({ required: true });

const props = defineProps<{
  moId: number;
  line?: ProductionOrderLineDto | null;
}>();

const emit = defineEmits<{
  saved: [];
}>();

const formRef = ref();
const loading = ref(false);
const products = ref<ProductDto[]>([]);
const productsLoading = ref(false);

const isEdit = ref(false);

const form = reactive({
  productId: null as number | null,
  plannedQuantity: 1,
  notes: '',
});

async function loadProducts(): Promise<void> {
  productsLoading.value = true;
  try {
    const res = await searchProducts({
      includeDeleted: false,
      sortDescending: false,
      page: 1,
      pageSize: 1000,
    });
    products.value = res.items;
  } catch {
    // silent
  } finally {
    productsLoading.value = false;
  }
}

onMounted(() => loadProducts());

function populate(): void {
  if (props.line) {
    isEdit.value = true;
    form.productId = props.line.productId;
    form.plannedQuantity = props.line.plannedQuantity;
    form.notes = props.line.notes ?? '';
  } else {
    isEdit.value = false;
    form.productId = null;
    form.plannedQuantity = 1;
    form.notes = '';
  }
}

watch(visible, (v) => {
  if (v) populate();
});
watch(() => props.line, populate);

const rules = {
  requiredSelect: (v: number | null) => v !== null || t('common.required'),
  positive: (v: number | null) => (v !== null && v !== undefined && v > 0) || t('validation.mustBePositive'),
};

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;
  loading.value = true;
  try {
    if (isEdit.value && props.line) {
      await updateProductionOrderLine(props.moId, props.line.id, {
        plannedQuantity: form.plannedQuantity,
        notes: form.notes || null,
      });
      notification.success(t('production.orders.lines.updated'));
    } else {
      await addProductionOrderLine(props.moId, {
        productId: form.productId!,
        plannedQuantity: form.plannedQuantity,
        notes: form.notes || null,
      });
      notification.success(t('production.orders.lines.added'));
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
}
</script>
