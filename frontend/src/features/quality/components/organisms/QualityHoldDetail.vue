<template>
  <div>
    <v-alert v-if="vm.notFound" type="warning" variant="tonal" class="ma-4">
      {{ vm.t('pageTitle.notFoundMessage') }}
      <template #append>
        <v-btn variant="text" @click="vm.goBack">{{ vm.t('pageTitle.back') }}</v-btn>
      </template>
    </v-alert>

    <v-progress-linear v-else-if="vm.loading" indeterminate color="primary" />

    <template v-else-if="vm.hold">
      <div class="d-flex align-center mb-4">
        <v-btn icon="mdi-arrow-left" variant="text" @click="vm.goBack" />
        <div class="ml-2">
          <div class="text-h6">{{ vm.t('quality.holds.title') }} #{{ vm.hold.id }}</div>
          <div class="text-caption text-medium-emphasis">{{ vm.hold.reason }}</div>
        </div>
        <v-spacer />
        <v-chip :color="vm.getStatusColor(vm.hold.status)" size="small" label class="mr-2">
          {{ vm.t(`quality.holds.statuses.${vm.hold.status}`) }}
        </v-chip>

        <v-btn
          v-if="vm.hold.status === 'Active'"
          color="success"
          variant="tonal"
          prepend-icon="mdi-lock-open"
          class="mr-2"
          @click="vm.showReleaseDialog = true"
        >
          {{ vm.t('quality.holds.release') }}
        </v-btn>
      </div>

      <v-alert
        v-if="vm.hold.status === 'Active'"
        type="warning"
        variant="tonal"
        density="compact"
        class="mb-4"
      >
        {{ vm.t('quality.holds.advisoryNote') }}
      </v-alert>

      <v-card :class="vm.layout.isCompact ? 'mb-2' : 'mb-4'" :density="vm.layout.vuetifyDensity">
        <v-card-title class="text-subtitle-1 font-weight-medium">
          <v-icon icon="mdi-information" class="mr-2" />
          {{ vm.t('quality.holds.detail.info') }}
        </v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.columns.product') }}
              </div>
              <div>{{ vm.productName ?? vm.hold.productId }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.columns.batch') }}
              </div>
              <div>{{ vm.hold.batchNumber ?? vm.hold.batchId }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.columns.warehouse') }}
              </div>
              <div>{{ vm.warehouseName ?? vm.hold.warehouseId }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.columns.location') }}
              </div>
              <div>{{ vm.hold.locationId ?? '—' }}</div>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.columns.placedAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.hold.placedAtUtc) }}</div>
            </v-col>
            <v-col v-if="vm.hold.inspectionOrderId" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.detail.inspectionOrder') }}
              </div>
              <div>
                <router-link
                  :to="{ name: 'inspection-order-detail', params: { id: vm.hold.inspectionOrderId } }"
                >
                  {{ vm.hold.inspectionOrderNumber ?? `#${vm.hold.inspectionOrderId}` }}
                </router-link>
              </div>
            </v-col>
            <v-col v-if="vm.hold.releasedAtUtc" cols="12" md="6">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.detail.releasedAt') }}
              </div>
              <div>{{ vm.formatDateTime(vm.hold.releasedAtUtc) }}</div>
            </v-col>
            <v-col cols="12">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.form.reason') }}
              </div>
              <div class="text-body-2">{{ vm.hold.reason }}</div>
            </v-col>
            <v-col v-if="vm.hold.releaseReason" cols="12">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.form.releaseReason') }}
              </div>
              <div class="text-body-2">{{ vm.hold.releaseReason }}</div>
            </v-col>
            <v-col v-if="vm.hold.notes" cols="12">
              <div class="text-caption text-medium-emphasis">
                {{ vm.t('quality.holds.form.notes') }}
              </div>
              <div class="text-body-2">{{ vm.hold.notes }}</div>
            </v-col>
          </v-row>
        </v-card-text>
      </v-card>
    </template>

    <ReleaseHoldFormDialog
      v-model="vm.showReleaseDialog"
      :loading="vm.actionLoading"
      @confirm="vm.handleRelease"
    />
  </div>
</template>

<script setup lang="ts">
import { reactive } from 'vue';
import { useQualityHoldDetailView } from '@features/quality/composables/useQualityHoldDetailView';
import ReleaseHoldFormDialog from '@features/quality/components/organisms/ReleaseHoldFormDialog.vue';

const vm = reactive(useQualityHoldDetailView());
</script>
