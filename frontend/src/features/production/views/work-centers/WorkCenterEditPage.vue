<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <WorkCenterFormDialog
      v-model="visible"
      :work-center-id="id"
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
import WorkCenterFormDialog from '@features/production/components/organisms/WorkCenterFormDialog.vue';

const route = useRoute();
const visible = ref(true);
const id = computed(() => Number(route.params.id));
const { goBack: goBackHelper } = useGoBack();

function goBack(): void {
  goBackHelper({ name: 'work-centers' });
}
</script>
