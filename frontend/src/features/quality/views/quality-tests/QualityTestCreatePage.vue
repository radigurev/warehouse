<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <QualityTestFormDialog
      v-model="visible"
      mode="page"
      @saved="goBack"
      @cancelled="goBack"
      @back="goBack"
    />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue';
import { useGoBack } from '@shared/composables/useGoBack';
import QualityTestFormDialog from '@features/quality/components/organisms/QualityTestFormDialog.vue';

const visible = ref(true);
const { goBack: goBackHelper } = useGoBack();

function goBack(): void {
  goBackHelper({ name: 'quality-tests-list' });
}
</script>
