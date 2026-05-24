<template>
  <div>
    <div class="d-flex align-center mb-2">
      <v-btn-toggle
        v-model="statusFilter"
        density="comfortable"
        color="primary"
        mandatory
        @update:model-value="onStatusFilterChange"
      >
        <v-btn value="Active">{{ vm.t('quality.holds.filters.active') }}</v-btn>
        <v-btn value="Released">{{ vm.t('quality.holds.filters.released') }}</v-btn>
        <v-btn :value="null">{{ vm.t('quality.holds.filters.all') }}</v-btn>
      </v-btn-toggle>
      <v-spacer />
      <v-btn color="error" prepend-icon="mdi-lock-alert" @click="vm.handleCreate">
        {{ vm.t('quality.holds.create') }}
      </v-btn>
    </div>

    <v-card class="view-list-card">
      <v-data-table-server
        :headers="vm.headers"
        :items="vm.filteredItems"
        :items-length="vm.totalCount"
        :loading="vm.loading"
        :density="vm.layout.vuetifyDensity"
        :page="vm.searchParams.page"
        :items-per-page="vm.searchParams.pageSize"
        :items-per-page-options="[10, 25, 50, 100]"
        fixed-header
        hover
        @update:page="vm.handlePageChange"
        @update:items-per-page="vm.handlePageSizeChange"
      >
        <template #header.productName="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.productName" column-key="productName" />
          </div>
        </template>

        <template #header.batchNumber="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.batchNumber" column-key="batchNumber" />
          </div>
        </template>

        <template #header.reason="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.reason" column-key="reason" />
          </div>
        </template>

        <template #item.status="{ item }">
          <v-chip :color="vm.getStatusColor(item.status)" size="small" label>
            {{ vm.t(`quality.holds.statuses.${item.status}`) }}
          </v-chip>
        </template>

        <template #item.productName="{ item }">
          {{ item.productName ?? item.productId }}
        </template>

        <template #item.batchNumber="{ item }">
          {{ item.batchNumber ?? item.batchId }}
        </template>

        <template #item.warehouseName="{ item }">
          {{ item.warehouseName ?? item.warehouseId }}
        </template>

        <template #item.locationId="{ item }">
          {{ item.locationId ?? '—' }}
        </template>

        <template #item.placedAtUtc="{ item }">
          {{ vm.formatDateTime(item.placedAtUtc) }}
        </template>

        <template #item.actions="{ item }">
          <ActionChip
            :label="vm.t('quality.holds.viewDetails')"
            icon="mdi-eye"
            color="info"
            :compact="vm.layout.isCompact"
            @click="vm.handleDetail(item)"
          />
          <ActionChip
            v-if="vm.canRelease(item)"
            :label="vm.t('quality.holds.release')"
            icon="mdi-lock-open"
            color="success"
            :compact="vm.layout.isCompact"
            @click="vm.openReleaseDialog(item)"
          />
        </template>

        <template #tfoot>
          <tr>
            <td :colspan="vm.headers.length" class="text-center text-caption text-medium-emphasis py-1">
              {{ vm.t('common.pageInfo', { page: vm.searchParams.page, pages: vm.totalPages, total: vm.totalCount }) }}
            </td>
          </tr>
        </template>
      </v-data-table-server>
    </v-card>

    <QualityHoldFormDialog
      v-model="vm.showFormDialog"
      @saved="vm.loadHolds"
    />

    <ReleaseHoldFormDialog
      v-model="vm.showReleaseDialog"
      :loading="vm.actionLoading"
      @confirm="vm.handleRelease"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, reactive } from 'vue';
import { useQualityHoldsView } from '@features/quality/composables/useQualityHoldsView';
import ActionChip from '@shared/components/atoms/ActionChip.vue';
import ColumnFilter from '@shared/components/molecules/ColumnFilter.vue';
import QualityHoldFormDialog from '@features/quality/components/organisms/QualityHoldFormDialog.vue';
import ReleaseHoldFormDialog from '@features/quality/components/organisms/ReleaseHoldFormDialog.vue';

const vm = reactive(useQualityHoldsView());
const statusFilter = ref<string | null>('Active');

function onStatusFilterChange(value: string | null | undefined): void {
  vm.setStatusFilter(value ?? null);
}
</script>
