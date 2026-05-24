<template>
  <v-dialog v-model="visible" max-width="640" persistent>
    <v-card class="d-flex flex-column" style="max-height: 85vh">
      <div class="modal-header">
        <v-icon icon="mdi-clipboard-edit" class="mr-2" />
        <span class="text-h6">{{ t('quality.executions.record') }}</span>
        <v-spacer />
        <v-btn icon="mdi-close" variant="text" size="small" @click="cancel" />
      </div>

      <v-card-text>
        <div v-if="line" class="mb-3">
          <div class="text-caption text-medium-emphasis">
            {{ t('quality.executions.lineContext') }}
          </div>
          <div class="text-body-2">
            {{ line.qualityTestCode }} — {{ line.qualityTestName }}
            <v-chip size="x-small" label class="ml-2" :color="kindColor">
              {{ t(`quality.tests.measurementKinds.${line.measurementKind}`) }}
            </v-chip>
          </div>
        </div>

        <v-form ref="formRef" @submit.prevent="handleSubmit">
          <v-row dense>
            <!-- Numeric value -->
            <v-col v-if="line?.measurementKind === 'Numeric'" cols="12">
              <v-text-field
                v-model.number="form.numericValue"
                :label="t('quality.executions.form.numericValue')"
                prepend-inner-icon="mdi-numeric"
                :density="layout.vuetifyDensity"
                type="number"
                step="any"
                :rules="[rules.requiredNumber]"
              />
            </v-col>

            <!-- Boolean value -->
            <v-col v-else-if="line?.measurementKind === 'Boolean'" cols="12">
              <v-radio-group
                v-model="form.booleanValue"
                :label="t('quality.executions.form.booleanValue')"
                :density="layout.vuetifyDensity"
                inline
                :rules="[rules.requiredBoolean]"
              >
                <v-radio :label="t('common.true')" :value="true" color="primary" />
                <v-radio :label="t('common.false')" :value="false" color="primary" />
              </v-radio-group>
            </v-col>

            <!-- Visual passed -->
            <template v-else-if="line?.measurementKind === 'Visual'">
              <v-col cols="12">
                <v-radio-group
                  v-model="form.visualPassed"
                  :label="t('quality.executions.form.visualPassed')"
                  :density="layout.vuetifyDensity"
                  inline
                  :rules="[rules.requiredBoolean]"
                >
                  <v-radio
                    :label="t('quality.executions.form.visualPass')"
                    :value="true"
                    color="success"
                  />
                  <v-radio
                    :label="t('quality.executions.form.visualFail')"
                    :value="false"
                    color="error"
                  />
                </v-radio-group>
              </v-col>
              <v-col cols="12">
                <v-checkbox
                  v-model="form.markInconclusive"
                  :label="t('quality.executions.form.markInconclusive')"
                  :density="layout.vuetifyDensity"
                  color="amber-darken-2"
                />
              </v-col>
            </template>

            <v-col cols="12">
              <v-textarea
                v-model="form.notes"
                :label="t('quality.executions.form.notes')"
                prepend-inner-icon="mdi-note-text"
                :density="layout.vuetifyDensity"
                rows="2"
                auto-grow
                maxlength="2000"
                :rules="inconclusiveRules"
              />
            </v-col>
          </v-row>
        </v-form>
      </v-card-text>

      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="cancel">{{ t('common.cancel') }}</v-btn>
        <v-btn color="primary" variant="flat" :loading="loading" @click="handleSubmit">
          {{ t('quality.executions.record') }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, reactive, computed, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useNotificationStore } from '@shared/stores/notification';
import { useLayoutStore } from '@shared/stores/layout';
import { getApiErrorMessage } from '@shared/utils/getApiErrorMessage';
import { recordTestExecution } from '@features/quality/api/inspectionOrders';
import type { InspectionLineDto } from '@features/quality/types/quality';

const { t } = useI18n();
const notification = useNotificationStore();
const layout = useLayoutStore();

const visible = defineModel<boolean>({ required: true });

const props = defineProps<{
  orderId: number;
  line: InspectionLineDto | null;
}>();

const emit = defineEmits<{
  saved: [];
  cancelled: [];
}>();

const formRef = ref();
const loading = ref(false);

const form = reactive({
  numericValue: null as number | null,
  booleanValue: null as boolean | null,
  visualPassed: null as boolean | null,
  markInconclusive: false,
  notes: '',
});

const kindColor = computed(() => {
  switch (props.line?.measurementKind) {
    case 'Numeric':
      return 'blue';
    case 'Boolean':
      return 'purple';
    case 'Visual':
      return 'amber-darken-2';
    default:
      return 'grey';
  }
});

watch(visible, (v) => {
  if (v) {
    form.numericValue = null;
    form.booleanValue = null;
    form.visualPassed = null;
    form.markInconclusive = false;
    form.notes = '';
  }
});

const rules = {
  requiredNumber: (v: number | null) =>
    (v !== null && v !== undefined && !isNaN(v)) || t('common.required'),
  requiredBoolean: (v: boolean | null) =>
    v !== null || t('common.required'),
};

const inconclusiveRules = computed(() => [
  (v: string): boolean | string => {
    if (form.markInconclusive && (!v || v.trim().length === 0)) {
      return t('quality.executions.validation.inconclusiveRequiresNotes');
    }
    if (v && v.length > 2000) return t('validation.notesLength');
    return true;
  },
]);

async function handleSubmit(): Promise<void> {
  if (!props.line) return;
  const { valid } = await formRef.value.validate();
  if (!valid) return;

  const payload: {
    numericValue?: number | null;
    booleanValue?: boolean | null;
    visualPassed?: boolean | null;
    outcome?: 'Passed' | 'Failed' | 'Inconclusive' | null;
    notes?: string | null;
  } = { notes: form.notes || null };

  switch (props.line.measurementKind) {
    case 'Numeric':
      payload.numericValue = form.numericValue;
      break;
    case 'Boolean':
      payload.booleanValue = form.booleanValue;
      break;
    case 'Visual':
      payload.visualPassed = form.visualPassed;
      if (form.markInconclusive) payload.outcome = 'Inconclusive';
      break;
  }

  loading.value = true;
  try {
    await recordTestExecution(props.orderId, props.line.id, payload);
    notification.success(t('quality.executions.recorded'));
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
