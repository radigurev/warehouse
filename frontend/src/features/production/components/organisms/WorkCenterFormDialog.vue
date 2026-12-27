<template>
  <FormWrapper
    v-model="visible"
    :mode="mode"
    max-width="700"
    :title="isEdit ? t('production.workCenters.edit') : t('production.workCenters.create')"
    :icon="isEdit ? 'mdi-cog-outline' : 'mdi-cog-plus'"
    @back="cancel"
  >
    <v-card-title class="text-h6">
      {{ isEdit ? t('production.workCenters.edit') : t('production.workCenters.create') }}
    </v-card-title>

    <v-card-text>
      <v-form ref="formRef" @submit.prevent="handleSubmit">
        <v-row dense>
          <v-col v-bind="grid.fieldCols">
            <v-text-field
              v-model="form.code"
              :label="t('production.workCenters.form.code')"
              prepend-inner-icon="mdi-identifier"
              :density="layout.vuetifyDensity"
              :rules="[rules.required, rules.codeFormat, rules.codeLength]"
              :readonly="isEdit"
              :error-messages="fieldErrors.code"
              @update:model-value="fieldErrors.code = []"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-text-field
              v-model="form.name"
              :label="t('production.workCenters.form.name')"
              prepend-inner-icon="mdi-cog"
              :density="layout.vuetifyDensity"
              :rules="[rules.required, rules.nameLength]"
              :error-messages="fieldErrors.name"
              @update:model-value="fieldErrors.name = []"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.warehouseId"
              :label="t('production.workCenters.form.warehouse')"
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
              v-model.number="form.capacityPerHour"
              :label="t('production.workCenters.form.capacityPerHour')"
              prepend-inner-icon="mdi-speedometer"
              :density="layout.vuetifyDensity"
              type="number"
              :min="0"
              step="any"
              :rules="[rules.capacity]"
              clearable
            />
          </v-col>

          <v-col v-bind="grid.fullCols">
            <v-textarea
              v-model="form.description"
              :label="t('production.workCenters.form.description')"
              prepend-inner-icon="mdi-text"
              :density="layout.vuetifyDensity"
              :rules="[rules.descriptionLength]"
              rows="2"
              auto-grow
            />
          </v-col>

          <v-col v-bind="grid.fullCols">
            <v-textarea
              v-model="form.notes"
              :label="t('production.workCenters.form.notes')"
              prepend-inner-icon="mdi-note-text"
              :density="layout.vuetifyDensity"
              :rules="[rules.notesLength]"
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
import {
  createWorkCenter,
  updateWorkCenter,
  getWorkCenterById,
} from '@features/production/api/workCenters';
import { searchWarehouses } from '@features/inventory/api/warehouses';
import type { WarehouseDto } from '@features/inventory/types/inventory';
import type { AxiosError } from 'axios';
import type { ProblemDetails } from '@shared/types/api';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();
const grid = useFormGrid();

const visible = defineModel<boolean>({ required: true });

const props = defineProps<{
  workCenterId?: number | null;
  mode?: 'dialog' | 'page';
}>();

const emit = defineEmits<{
  saved: [];
  cancelled: [];
}>();

const isEdit = ref(false);
const formRef = ref();
const loading = ref(false);
const warehouses = ref<WarehouseDto[]>([]);
const warehousesLoading = ref(false);

const fieldErrors = reactive<Record<string, string[]>>({
  code: [],
  name: [],
});

const form = reactive({
  code: '',
  name: '',
  warehouseId: null as number | null,
  description: '',
  capacityPerHour: null as number | null,
  notes: '',
});

async function loadWarehouses(): Promise<void> {
  warehousesLoading.value = true;
  try {
    const response = await searchWarehouses({
      includeDeleted: false,
      sortBy: 'name',
      sortDescending: false,
      page: 1,
      pageSize: 1000,
    });
    warehouses.value = response.items;
  } catch {
    // silent — warehouses optional fallback
  } finally {
    warehousesLoading.value = false;
  }
}

onMounted(() => loadWarehouses());

async function populateForm(): Promise<void> {
  if (visible.value && props.workCenterId) {
    isEdit.value = true;
    try {
      const detail = await getWorkCenterById(props.workCenterId);
      form.code = detail.code;
      form.name = detail.name;
      form.warehouseId = detail.warehouseId;
      form.description = detail.description ?? '';
      form.capacityPerHour = detail.capacityPerHour;
      form.notes = detail.notes ?? '';
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
      cancel();
    }
  } else if (visible.value) {
    isEdit.value = false;
    form.code = '';
    form.name = '';
    form.warehouseId = null;
    form.description = '';
    form.capacityPerHour = null;
    form.notes = '';
  }
  fieldErrors.code = [];
  fieldErrors.name = [];
}

watch(visible, populateForm, { immediate: true });
watch(() => props.workCenterId, populateForm);

const rules = {
  required: (v: string) => !!v || t('common.required'),
  requiredSelect: (v: number | null) => v !== null || t('common.required'),
  nameLength: (v: string) => !v || v.length <= 200 || t('production.workCenters.validation.nameLength'),
  codeFormat: (v: string) =>
    !v || /^[a-zA-Z0-9-]*$/.test(v) || t('production.workCenters.validation.codeFormat'),
  codeLength: (v: string) =>
    !v || v.length <= 20 || t('production.workCenters.validation.codeLength'),
  descriptionLength: (v: string) =>
    !v || v.length <= 1000 || t('production.workCenters.validation.descriptionLength'),
  capacity: (v: number | null) =>
    v === null || v === undefined || v >= 0 || t('production.workCenters.validation.capacityNonNegative'),
  notesLength: (v: string) => !v || v.length <= 2000 || t('validation.notesLength'),
};

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;

  loading.value = true;
  try {
    if (isEdit.value && props.workCenterId) {
      await updateWorkCenter(props.workCenterId, {
        name: form.name,
        warehouseId: form.warehouseId!,
        description: form.description || null,
        capacityPerHour: form.capacityPerHour,
        notes: form.notes || null,
      });
      notification.success(t('production.workCenters.updated'));
    } else {
      await createWorkCenter({
        code: form.code,
        name: form.name,
        warehouseId: form.warehouseId!,
        description: form.description || null,
        capacityPerHour: form.capacityPerHour,
        notes: form.notes || null,
      });
      notification.success(t('production.workCenters.created'));
    }
    visible.value = false;
    emit('saved');
  } catch (err) {
    handleApiError(err as AxiosError<ProblemDetails>);
  } finally {
    loading.value = false;
  }
}

function handleApiError(err: AxiosError<ProblemDetails>): void {
  const errorCode = err.response?.data?.title;
  if (errorCode === 'DUPLICATE_WORK_CENTER_CODE') {
    fieldErrors.code = [t('errors.DUPLICATE_WORK_CENTER_CODE')];
  } else if (errorCode === 'INVALID_WORK_CENTER_CODE') {
    fieldErrors.code = [t('errors.INVALID_WORK_CENTER_CODE')];
  } else if (errorCode === 'INVALID_WORK_CENTER_NAME') {
    fieldErrors.name = [t('errors.INVALID_WORK_CENTER_NAME')];
  } else {
    notification.error(getApiErrorMessage(err, t));
  }
}

function cancel(): void {
  visible.value = false;
  emit('cancelled');
}
</script>
