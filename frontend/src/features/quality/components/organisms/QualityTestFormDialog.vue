<template>
  <FormWrapper
    v-model="visible"
    :mode="mode"
    max-width="900"
    :title="isEdit ? t('quality.tests.edit') : t('quality.tests.create')"
    icon="mdi-clipboard-check"
    @back="cancel"
  >
    <v-card-title class="text-h6">
      {{ isEdit ? t('quality.tests.edit') : t('quality.tests.create') }}
    </v-card-title>

    <v-card-text>
      <v-form ref="formRef" @submit.prevent="handleSubmit">
        <v-row dense>
          <v-col v-bind="grid.fieldCols">
            <v-text-field
              v-model="form.code"
              :label="t('quality.tests.form.code')"
              :hint="t('quality.tests.form.codeHint')"
              persistent-hint
              prepend-inner-icon="mdi-pound"
              :density="layout.vuetifyDensity"
              :readonly="isEdit"
              :rules="[rules.codeOptional]"
              maxlength="40"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-text-field
              v-model="form.name"
              :label="t('quality.tests.form.name')"
              prepend-inner-icon="mdi-format-title"
              :density="layout.vuetifyDensity"
              :rules="[rules.required, rules.nameLength]"
              maxlength="200"
            />
          </v-col>

          <v-col v-bind="grid.fieldCols">
            <v-select
              v-model="form.measurementKind"
              :label="t('quality.tests.form.measurementKind')"
              prepend-inner-icon="mdi-tape-measure"
              :density="layout.vuetifyDensity"
              :items="measurementKinds"
              item-title="title"
              item-value="value"
              :readonly="isEdit"
              :rules="[rules.requiredSelect]"
              @update:model-value="onMeasurementKindChange"
            />
          </v-col>

          <v-col
            v-if="form.measurementKind === 'Numeric'"
            v-bind="grid.fieldCols"
          >
            <v-text-field
              v-model="form.unitOfMeasure"
              :label="t('quality.tests.form.unitOfMeasure')"
              prepend-inner-icon="mdi-ruler"
              :density="layout.vuetifyDensity"
              maxlength="20"
              :rules="[rules.uomLength]"
            />
          </v-col>

          <v-col v-bind="grid.fullCols">
            <v-textarea
              v-model="form.description"
              :label="t('quality.tests.form.description')"
              prepend-inner-icon="mdi-text"
              :density="layout.vuetifyDensity"
              :rules="[rules.descLength]"
              rows="2"
              auto-grow
            />
          </v-col>
        </v-row>

        <v-divider class="my-4" />

        <div class="text-subtitle-2 mb-2">
          {{ t('quality.tests.form.acceptanceCriteria') }}
        </div>

        <!-- Numeric criteria -->
        <v-row v-if="form.measurementKind === 'Numeric'" dense>
          <v-col cols="12" md="3">
            <v-text-field
              v-model.number="numericCriteria.min"
              :label="t('quality.tests.form.min')"
              prepend-inner-icon="mdi-arrow-down"
              :density="layout.vuetifyDensity"
              type="number"
              step="any"
              clearable
            />
          </v-col>
          <v-col cols="12" md="3">
            <v-text-field
              v-model.number="numericCriteria.target"
              :label="t('quality.tests.form.target')"
              prepend-inner-icon="mdi-bullseye-arrow"
              :density="layout.vuetifyDensity"
              type="number"
              step="any"
              clearable
            />
          </v-col>
          <v-col cols="12" md="3">
            <v-text-field
              v-model.number="numericCriteria.max"
              :label="t('quality.tests.form.max')"
              prepend-inner-icon="mdi-arrow-up"
              :density="layout.vuetifyDensity"
              type="number"
              step="any"
              clearable
            />
          </v-col>
          <v-col cols="12" md="3">
            <v-text-field
              v-model.number="numericCriteria.decimalPlaces"
              :label="t('quality.tests.form.decimalPlaces')"
              prepend-inner-icon="mdi-decimal"
              :density="layout.vuetifyDensity"
              type="number"
              :min="0"
              :max="6"
              clearable
            />
          </v-col>
          <v-col v-if="numericRangeError" cols="12">
            <v-alert type="warning" variant="tonal" density="compact">
              {{ numericRangeError }}
            </v-alert>
          </v-col>
          <v-col v-else cols="12">
            <v-alert type="info" variant="tonal" density="compact">
              {{ t('quality.tests.form.numericHint') }}
            </v-alert>
          </v-col>
        </v-row>

        <!-- Boolean criteria -->
        <v-row v-else-if="form.measurementKind === 'Boolean'" dense>
          <v-col cols="12" md="6">
            <v-radio-group
              v-model="booleanCriteria.expectedValue"
              :label="t('quality.tests.form.expectedValue')"
              :density="layout.vuetifyDensity"
              inline
            >
              <v-radio
                :label="t('quality.tests.form.expectedTrue')"
                :value="true"
                color="primary"
              />
              <v-radio
                :label="t('quality.tests.form.expectedFalse')"
                :value="false"
                color="primary"
              />
            </v-radio-group>
          </v-col>
          <v-col cols="12" md="6">
            <v-text-field
              v-model="booleanCriteria.expectedLabel"
              :label="t('quality.tests.form.expectedLabel')"
              prepend-inner-icon="mdi-label"
              :density="layout.vuetifyDensity"
              maxlength="100"
            />
          </v-col>
        </v-row>

        <!-- Visual criteria -->
        <v-row v-else-if="form.measurementKind === 'Visual'" dense>
          <v-col cols="12">
            <v-alert type="info" variant="tonal" density="compact">
              {{ t('quality.tests.form.visualHint') }}
            </v-alert>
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
import { ref, reactive, computed, watch, onMounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { useNotificationStore } from '@shared/stores/notification';
import { useLayoutStore } from '@shared/stores/layout';
import { useFormGrid } from '@shared/composables/useFormGrid';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import FormWrapper from '@shared/components/molecules/FormWrapper.vue';
import {
  createQualityTest,
  updateQualityTest,
  getQualityTestById,
} from '@features/quality/api/qualityTests';
import type {
  AcceptanceCriteria,
  MeasurementKind,
  NumericAcceptanceCriteria,
  BooleanAcceptanceCriteria,
} from '@features/quality/types/quality';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();
const grid = useFormGrid();

const visible = defineModel<boolean>({ required: true });

const props = defineProps<{
  testId?: number | null;
  mode?: 'dialog' | 'page';
}>();

const emit = defineEmits<{
  saved: [];
  cancelled: [];
}>();

const isEdit = ref(false);
const formRef = ref();
const loading = ref(false);

const form = reactive({
  code: '' as string,
  name: '' as string,
  description: '' as string,
  measurementKind: 'Numeric' as MeasurementKind,
  unitOfMeasure: '' as string,
});

const numericCriteria = reactive<NumericAcceptanceCriteria>({
  min: null,
  max: null,
  target: null,
  decimalPlaces: null,
});

const booleanCriteria = reactive<BooleanAcceptanceCriteria>({
  expectedValue: true,
  expectedLabel: '',
});

const measurementKinds = computed(() => [
  { title: t('quality.tests.measurementKinds.Numeric'), value: 'Numeric' },
  { title: t('quality.tests.measurementKinds.Boolean'), value: 'Boolean' },
  { title: t('quality.tests.measurementKinds.Visual'), value: 'Visual' },
]);

const numericRangeError = computed<string | null>(() => {
  if (form.measurementKind !== 'Numeric') return null;
  const hasMin = numericCriteria.min !== null && numericCriteria.min !== undefined;
  const hasMax = numericCriteria.max !== null && numericCriteria.max !== undefined;
  if (!hasMin && !hasMax) {
    return t('quality.tests.form.numericNoBoundsError');
  }
  if (
    hasMin &&
    hasMax &&
    (numericCriteria.min as number) > (numericCriteria.max as number)
  ) {
    return t('quality.tests.form.numericMinGtMaxError');
  }
  if (
    numericCriteria.target !== null &&
    numericCriteria.target !== undefined
  ) {
    if (hasMin && (numericCriteria.target as number) < (numericCriteria.min as number)) {
      return t('quality.tests.form.numericTargetOutOfRangeError');
    }
    if (hasMax && (numericCriteria.target as number) > (numericCriteria.max as number)) {
      return t('quality.tests.form.numericTargetOutOfRangeError');
    }
  }
  return null;
});

function onMeasurementKindChange(): void {
  // reset criteria when changing kind in create mode
  if (!isEdit.value) {
    numericCriteria.min = null;
    numericCriteria.max = null;
    numericCriteria.target = null;
    numericCriteria.decimalPlaces = null;
    booleanCriteria.expectedValue = true;
    booleanCriteria.expectedLabel = '';
  }
}

async function populateForm(): Promise<void> {
  if (visible.value && props.testId) {
    isEdit.value = true;
    try {
      const test = await getQualityTestById(props.testId);
      form.code = test.code;
      form.name = test.name;
      form.description = test.description ?? '';
      form.measurementKind = test.measurementKind as MeasurementKind;
      form.unitOfMeasure = test.unitOfMeasure ?? '';

      // hydrate kind-specific criteria
      const c = parseAcceptanceCriteria(test.acceptanceCriteriaJson);
      if (test.measurementKind === 'Numeric') {
        numericCriteria.min = (c.min as number | null | undefined) ?? null;
        numericCriteria.max = (c.max as number | null | undefined) ?? null;
        numericCriteria.target = (c.target as number | null | undefined) ?? null;
        numericCriteria.decimalPlaces =
          (c.decimalPlaces as number | null | undefined) ?? null;
      } else if (test.measurementKind === 'Boolean') {
        booleanCriteria.expectedValue = (c.expectedValue as boolean) ?? true;
        booleanCriteria.expectedLabel = (c.expectedLabel as string) ?? '';
      }
    } catch (err) {
      notification.error(getApiErrorMessage(err, t));
    }
  } else if (visible.value) {
    isEdit.value = false;
    form.code = '';
    form.name = '';
    form.description = '';
    form.measurementKind = 'Numeric';
    form.unitOfMeasure = '';
    numericCriteria.min = null;
    numericCriteria.max = null;
    numericCriteria.target = null;
    numericCriteria.decimalPlaces = null;
    booleanCriteria.expectedValue = true;
    booleanCriteria.expectedLabel = '';
  }
}

watch(visible, populateForm);
watch(() => props.testId, populateForm);
onMounted(populateForm);

const rules = {
  required: (v: string) => !!v || t('common.required'),
  requiredSelect: (v: unknown) => v !== null || t('common.required'),
  codeOptional: (v: string) =>
    !v || /^[A-Za-z0-9-]{1,40}$/.test(v) || t('quality.tests.validation.codeFormat'),
  nameLength: (v: string) =>
    !v || (v.length >= 1 && v.length <= 200) || t('quality.tests.validation.nameLength'),
  descLength: (v: string) =>
    !v || v.length <= 2000 || t('quality.tests.validation.descLength'),
  uomLength: (v: string) =>
    !v || v.length <= 20 || t('quality.tests.validation.uomLength'),
};

function parseAcceptanceCriteria(json: string | null | undefined): Record<string, unknown> {
  if (!json) return {};
  try {
    const parsed = JSON.parse(json);
    return typeof parsed === 'object' && parsed !== null ? (parsed as Record<string, unknown>) : {};
  } catch {
    return {};
  }
}

function buildAcceptanceCriteria(): AcceptanceCriteria {
  switch (form.measurementKind) {
    case 'Numeric':
      return {
        min: numericCriteria.min ?? null,
        max: numericCriteria.max ?? null,
        target: numericCriteria.target ?? null,
        decimalPlaces: numericCriteria.decimalPlaces ?? null,
      };
    case 'Boolean':
      return {
        expectedValue: booleanCriteria.expectedValue,
        expectedLabel: booleanCriteria.expectedLabel || null,
      };
    case 'Visual':
    default:
      return {};
  }
}

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;

  // Kind-specific sanity checks before submit
  if (form.measurementKind === 'Numeric' && numericRangeError.value) {
    notification.error(numericRangeError.value);
    return;
  }

  loading.value = true;
  try {
    const criteria = buildAcceptanceCriteria();
    const acceptanceCriteriaJson = JSON.stringify(criteria);
    if (isEdit.value && props.testId) {
      await updateQualityTest(props.testId, {
        name: form.name,
        description: form.description || null,
        unitOfMeasure:
          form.measurementKind === 'Numeric' ? form.unitOfMeasure || null : null,
        acceptanceCriteriaJson,
      });
      notification.success(t('quality.tests.updated'));
    } else {
      await createQualityTest({
        code: form.code || null,
        name: form.name,
        description: form.description || null,
        measurementKind: form.measurementKind,
        unitOfMeasure:
          form.measurementKind === 'Numeric' ? form.unitOfMeasure || null : null,
        acceptanceCriteriaJson,
      });
      notification.success(t('quality.tests.created'));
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
