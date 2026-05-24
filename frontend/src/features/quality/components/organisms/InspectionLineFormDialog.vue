<template>
  <v-dialog v-model="visible" max-width="700" persistent>
    <v-card class="d-flex flex-column" style="max-height: 85vh">
      <div class="modal-header">
        <v-icon icon="mdi-format-list-bulleted" class="mr-2" />
        <span class="text-h6">{{ t('quality.inspections.lines.add') }}</span>
        <v-spacer />
        <v-btn icon="mdi-close" variant="text" size="small" @click="cancel" />
      </div>

      <v-card-text>
        <v-form ref="formRef" @submit.prevent="handleSubmit">
          <v-row dense>
            <v-col cols="12">
              <v-autocomplete
                v-model="form.qualityTestId"
                :label="t('quality.inspections.lines.qualityTest')"
                prepend-inner-icon="mdi-clipboard-check"
                :density="layout.vuetifyDensity"
                :items="qualityStore.activeTests"
                :item-title="(t) => `${t.code} v${t.version} — ${t.name}`"
                item-value="id"
                :loading="qualityStore.activeTestsLoading"
                :rules="[rules.requiredSelect]"
              />
            </v-col>
            <v-col cols="12">
              <v-autocomplete
                v-model="form.productId"
                :label="t('quality.inspections.lines.product')"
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
            <v-col cols="12" md="6">
              <v-autocomplete
                v-model="form.batchId"
                :label="t('quality.inspections.lines.batch')"
                prepend-inner-icon="mdi-barcode"
                :density="layout.vuetifyDensity"
                :items="batches"
                item-title="batchNumber"
                item-value="id"
                :loading="batchesLoading"
                :disabled="!form.productId"
                clearable
              />
            </v-col>
            <v-col cols="12" md="6">
              <v-text-field
                v-model.number="form.sampledQuantity"
                :label="t('quality.inspections.lines.sampledQuantity')"
                prepend-inner-icon="mdi-counter"
                :density="layout.vuetifyDensity"
                type="number"
                step="any"
                :min="0"
                :rules="[rules.nonNegative]"
              />
            </v-col>
            <v-col cols="12">
              <v-textarea
                v-model="form.notes"
                :label="t('quality.inspections.lines.notes')"
                prepend-inner-icon="mdi-note-text"
                :density="layout.vuetifyDensity"
                rows="2"
                auto-grow
                maxlength="500"
              />
            </v-col>
          </v-row>
        </v-form>
      </v-card-text>

      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="cancel">{{ t('common.cancel') }}</v-btn>
        <v-btn color="primary" variant="flat" @click="handleSubmit">
          {{ t('common.add') }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, reactive, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useLayoutStore } from '@shared/stores/layout';
import { useQualityStore } from '@features/quality/store';
import { searchProducts } from '@features/inventory/api/products';
import { searchBatches } from '@features/inventory/api/batches';
import type { ProductDto, BatchDto } from '@features/inventory/types/inventory';
import type { AddInspectionLineRequest } from '@features/quality/types/quality';

const { t } = useI18n();
const layout = useLayoutStore();
const qualityStore = useQualityStore();

const visible = defineModel<boolean>({ required: true });

defineProps<{
  warehouseId?: number | null;
}>();

const emit = defineEmits<{
  saved: [line: AddInspectionLineRequest];
  cancelled: [];
}>();

const formRef = ref();
const products = ref<ProductDto[]>([]);
const productsLoading = ref(false);
const batches = ref<BatchDto[]>([]);
const batchesLoading = ref(false);

const form = reactive({
  qualityTestId: null as number | null,
  productId: null as number | null,
  batchId: null as number | null,
  sampledQuantity: 1 as number,
  notes: '',
});

async function loadDropdowns(): Promise<void> {
  productsLoading.value = true;
  try {
    const [pRes] = await Promise.all([
      searchProducts({
        includeDeleted: false,
        sortDescending: false,
        page: 1,
        pageSize: 1000,
      }),
      qualityStore.loadActiveTests(),
    ]);
    products.value = pRes.items;
  } finally {
    productsLoading.value = false;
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
    // ignore — user may type batch number freeform later
  } finally {
    batchesLoading.value = false;
  }
}

onMounted(() => loadDropdowns());

watch(visible, (v) => {
  if (v) {
    form.qualityTestId = null;
    form.productId = null;
    form.batchId = null;
    form.sampledQuantity = 1;
    form.notes = '';
    batches.value = [];
  }
});

const rules = {
  requiredSelect: (v: unknown) => v !== null || t('common.required'),
  nonNegative: (v: number | null) =>
    (v !== null && v !== undefined && v >= 0) ||
    t('quality.inspections.lines.validation.nonNegativeQuantity'),
};

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;

  emit('saved', {
    qualityTestId: form.qualityTestId!,
    productId: form.productId!,
    batchId: form.batchId,
    sampledQuantity: form.sampledQuantity,
    notes: form.notes || null,
  });
}

function cancel(): void {
  visible.value = false;
  emit('cancelled');
}
</script>

<style scoped>
.modal-header {
  display: flex;
  align-items: center;
  padding: 10px 16px;
  background: #334155;
  color: white;
  font-size: 0.95rem;
}

.modal-header :deep(.v-btn) {
  color: white;
}

:deep(.v-card-actions) {
  background: #334155;
  color: white;
  padding: 12px 24px;
}

:deep(.v-card-actions .v-btn) {
  color: white;
}
</style>
