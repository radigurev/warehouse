<template>
  <div class="d-flex flex-column" style="flex: 1; overflow: hidden">
    <QualityTestFormDialog
      v-model="visible"
      :test-id="id"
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
import QualityTestFormDialog from '@features/quality/components/organisms/QualityTestFormDialog.vue';

const route = useRoute();
const visible = ref(true);
const id = computed(() => Number(route.params.id));
const { goBack: goBackHelper } = useGoBack();

function goBack(): void {
  goBackHelper({ name: 'quality-test-detail', params: { id: route.params.id } });
}
</script>
