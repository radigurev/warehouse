<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <CarrierFormDialog v-model="visible" mode="page" @saved="goBack" @cancelled="goBack" @back="goBack" />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue';
import CarrierFormDialog from '@features/fulfillment/components/organisms/CarrierFormDialog.vue';
import { useGoBack } from '@shared/composables/useGoBack';

const { goBack: goBackInternal } = useGoBack();
const visible = ref(true);

function goBack(): void {
  goBackInternal({ name: 'carriers' });
}
</script>
