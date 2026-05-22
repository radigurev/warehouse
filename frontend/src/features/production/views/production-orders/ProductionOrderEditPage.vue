<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <ProductionOrderFormDialog
      v-model="visible"
      :mo-id="id"
      mode="page"
      @saved="goBack"
      @cancelled="goBack"
      @back="goBack"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed } from 'vue';
import { useRoute } from 'vue-router';
import { useGoBack } from '@shared/composables/useGoBack';
import ProductionOrderFormDialog from '@features/production/components/organisms/ProductionOrderFormDialog.vue';

const route = useRoute();
const visible = ref(true);
const id = computed(() => Number(route.params.id));
const { goBack: goBackHelper } = useGoBack();

function goBack(): void {
  goBackHelper({ name: 'production-order-detail', params: { id: route.params.id } });
}
</script>
