<template>
  <v-dialog v-model="visible" max-width="560" persistent>
    <v-card class="d-flex flex-column">
      <div class="modal-header">
        <v-icon icon="mdi-lock-open" class="mr-2" />
        <span class="text-h6">{{ t('quality.holds.release') }}</span>
        <v-spacer />
        <v-btn icon="mdi-close" variant="text" size="small" @click="cancel" />
      </div>

      <v-card-text>
        <p class="text-body-2 mb-3">
          {{ t('quality.holds.releaseMessage') }}
        </p>
        <v-form ref="formRef" @submit.prevent="handleSubmit">
          <v-textarea
            v-model="releaseReason"
            :label="t('quality.holds.form.releaseReason')"
            prepend-inner-icon="mdi-comment-text"
            :density="layout.vuetifyDensity"
            rows="3"
            auto-grow
            maxlength="500"
            counter
            :rules="[rules.length]"
          />
        </v-form>
      </v-card-text>

      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="cancel">{{ t('common.cancel') }}</v-btn>
        <v-btn color="success" variant="flat" :loading="loading" @click="handleSubmit">
          {{ t('quality.holds.release') }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useLayoutStore } from '@shared/stores/layout';

const { t } = useI18n();
const layout = useLayoutStore();

const visible = defineModel<boolean>({ required: true });

defineProps<{
  loading?: boolean;
}>();

const emit = defineEmits<{
  confirm: [releaseReason: string | null];
  cancelled: [];
}>();

const formRef = ref();
const releaseReason = ref('');

watch(visible, (v) => {
  if (v) releaseReason.value = '';
});

const rules = {
  length: (v: string) =>
    !v || v.length <= 500 || t('quality.holds.validation.releaseReasonLength'),
};

async function handleSubmit(): Promise<void> {
  const { valid } = await formRef.value.validate();
  if (!valid) return;
  emit('confirm', releaseReason.value || null);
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
