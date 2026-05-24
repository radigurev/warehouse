<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <InspectionOrderFormDialog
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
import InspectionOrderFormDialog from '@features/quality/components/organisms/InspectionOrderFormDialog.vue';

const visible = ref(true);
const { goBack: goBackHelper } = useGoBack();

function goBack(): void {
  goBackHelper({ name: 'inspection-orders-list' });
}
</script>
