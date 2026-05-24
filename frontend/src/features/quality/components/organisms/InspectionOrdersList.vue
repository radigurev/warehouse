<template>
  <div>
    <div class="d-flex align-center mb-2">
      <v-spacer />
      <v-btn color="primary" prepend-icon="mdi-plus" @click="vm.handleCreate">
        {{ vm.t('quality.inspections.create') }}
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
        <template #header.inspectionOrderNumber="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.inspectionOrderNumber" column-key="inspectionOrderNumber" />
          </div>
        </template>

        <template #header.status="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.status" column-key="status" />
          </div>
        </template>

        <template #header.triggerSource="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.triggerSource" column-key="triggerSource" />
          </div>
        </template>

        <template #header.warehouseName="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.warehouseName" column-key="warehouseName" />
          </div>
        </template>

        <template #item.status="{ item }">
          <v-chip :color="vm.getStatusColor(item.status)" size="small" label>
            {{ vm.t(`quality.inspections.statuses.${item.status}`) }}
          </v-chip>
        </template>

        <template #item.aggregateResult="{ item }">
          <v-chip
            v-if="item.aggregateResult && item.aggregateResult !== 'Pending'"
            :color="vm.getResultColor(item.aggregateResult)"
            size="x-small"
            label
          >
            {{ vm.t(`quality.inspections.results.${item.aggregateResult}`) }}
          </v-chip>
          <span v-else class="text-medium-emphasis">—</span>
        </template>

        <template #item.triggerSource="{ item }">
          {{ vm.t(`quality.inspections.triggerSources.${item.triggerSource}`) }}
        </template>

        <template #item.warehouseName="{ item }">
          {{ item.warehouseName ?? item.warehouseId }}
        </template>

        <template #item.createdAtUtc="{ item }">
          {{ vm.formatDate(item.createdAtUtc) }}
        </template>

        <template #item.actions="{ item }">
          <ActionChip
            :label="vm.t('quality.inspections.viewDetails')"
            icon="mdi-eye"
            color="info"
            :compact="vm.layout.isCompact"
            @click="vm.handleDetail(item)"
          />
          <ActionChip
            v-if="vm.canStart(item)"
            :label="vm.t('quality.inspections.start')"
            icon="mdi-play"
            color="amber-darken-2"
            :compact="vm.layout.isCompact"
            @click="vm.openStartDialog(item)"
          />
          <ActionChip
            v-if="vm.canComplete(item)"
            :label="vm.t('quality.inspections.complete')"
            icon="mdi-check-bold"
            color="green"
            :compact="vm.layout.isCompact"
            @click="vm.openCompleteDialog(item)"
          />
          <ActionChip
            v-if="vm.canClose(item)"
            :label="vm.t('quality.inspections.close')"
            icon="mdi-lock"
            color="teal-darken-2"
            :compact="vm.layout.isCompact"
            @click="vm.openCloseDialog(item)"
          />
          <ActionChip
            v-if="vm.canCancel(item)"
            :label="vm.t('quality.inspections.cancel')"
            icon="mdi-close"
            color="error"
            :compact="vm.layout.isCompact"
            @click="vm.openCancelDialog(item)"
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

    <InspectionOrderFormDialog
      v-model="vm.showFormDialog"
      @saved="vm.loadOrders"
    />

    <ConfirmDialog
      v-model="vm.showStartDialog"
      :title="vm.t('quality.inspections.start')"
      :message="vm.t('quality.inspections.startMessage', { number: vm.selectedOrder?.inspectionOrderNumber ?? '' })"
      :confirm-text="vm.t('quality.inspections.start')"
      color="amber-darken-2"
      icon="mdi-play"
      :loading="vm.actionLoading"
      @confirm="vm.handleStart"
    />

    <ConfirmDialog
      v-model="vm.showCompleteDialog"
      :title="vm.t('quality.inspections.complete')"
      :message="vm.t('quality.inspections.completeMessage', { number: vm.selectedOrder?.inspectionOrderNumber ?? '' })"
      :confirm-text="vm.t('quality.inspections.complete')"
      color="green"
      icon="mdi-check-bold"
      :loading="vm.actionLoading"
      @confirm="vm.handleComplete"
    />

    <ConfirmDialog
      v-model="vm.showCloseDialog"
      :title="vm.t('quality.inspections.close')"
      :message="vm.t('quality.inspections.closeMessage', { number: vm.selectedOrder?.inspectionOrderNumber ?? '' })"
      :confirm-text="vm.t('quality.inspections.close')"
      color="teal-darken-2"
      icon="mdi-lock"
      :loading="vm.actionLoading"
      @confirm="vm.handleClose"
    />

    <ConfirmDialog
      v-model="vm.showCancelDialog"
      :title="vm.t('quality.inspections.cancel')"
      :message="vm.t('quality.inspections.cancelMessage', { number: vm.selectedOrder?.inspectionOrderNumber ?? '' })"
      :confirm-text="vm.t('quality.inspections.cancel')"
      color="error"
      icon="mdi-close"
      :loading="vm.actionLoading"
      @confirm="vm.handleCancel"
    />
  </div>
</template>

<script setup lang="ts">
import { reactive } from 'vue';
import { useInspectionOrdersView } from '@features/quality/composables/useInspectionOrdersView';
import ActionChip from '@shared/components/atoms/ActionChip.vue';
import ColumnFilter from '@shared/components/molecules/ColumnFilter.vue';
import ConfirmDialog from '@shared/components/molecules/ConfirmDialog.vue';
import InspectionOrderFormDialog from '@features/quality/components/organisms/InspectionOrderFormDialog.vue';

const vm = reactive(useInspectionOrdersView());
</script>
