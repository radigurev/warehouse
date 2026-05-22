<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <CustomerReturnFormDialog v-model="visible" mode="page" @saved="goBack" @cancelled="goBack" @back="goBack" />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue';
import CustomerReturnFormDialog from '@features/fulfillment/components/organisms/CustomerReturnFormDialog.vue';
import { useGoBack } from '@shared/composables/useGoBack';

const { goBack: goBackInternal } = useGoBack();
const visible = ref(true);

function goBack(): void {
  goBackInternal({ name: 'customer-returns' });
}
</script>
