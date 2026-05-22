<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <ProductionOrderFormDialog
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
import ProductionOrderFormDialog from '@features/production/components/organisms/ProductionOrderFormDialog.vue';

const visible = ref(true);
const { goBack: goBackHelper } = useGoBack();

function goBack(): void {
  goBackHelper({ name: 'production-orders' });
}
</script>
