<template>
  <div>
    <div class="d-flex align-center mb-2">
      <v-spacer />
      <v-btn color="primary" prepend-icon="mdi-plus" @click="vm.handleCreate">
        {{ vm.t('production.orders.create') }}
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
        <template #header.moNumber="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.moNumber" column-key="moNumber" />
          </div>
        </template>

        <template #header.parentProductName="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.parentProductName" column-key="parentProductName" />
          </div>
        </template>

        <template #header.status="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.status" column-key="status" />
          </div>
        </template>

        <template #header.workCenterName="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.workCenterName" column-key="workCenterName" />
          </div>
        </template>

        <template #item.status="{ item }">
          <v-chip :color="vm.getStatusColor(item.status)" size="small" label>
            {{ vm.t(`production.orders.statuses.${item.status}`) }}
          </v-chip>
        </template>

        <template #item.plannedOutputQuantity="{ item }">
          {{ item.plannedOutputQuantity }}
        </template>

        <template #item.plannedStartDate="{ item }">
          {{ item.plannedStartDate ? vm.formatDate(item.plannedStartDate) : '—' }}
        </template>

        <template #item.createdAtUtc="{ item }">
          {{ vm.formatDate(item.createdAtUtc) }}
        </template>

        <template #item.actions="{ item }">
          <ActionChip
            :label="vm.t('production.orders.viewDetails')"
            icon="mdi-eye"
            color="info"
            :compact="vm.layout.isCompact"
            @click="vm.handleDetail(item)"
          />
          <ActionChip
            v-if="vm.canEdit(item)"
            :label="vm.t('common.edit')"
            icon="mdi-pencil"
            color="primary"
            :compact="vm.layout.isCompact"
            @click="vm.handleEdit(item)"
          />
          <ActionChip
            v-if="vm.canRelease(item)"
            :label="vm.t('production.orders.release')"
            icon="mdi-check"
            color="success"
            :compact="vm.layout.isCompact"
            @click="vm.openReleaseDialog(item)"
          />
          <ActionChip
            v-if="vm.canStart(item)"
            :label="vm.t('production.orders.start')"
            icon="mdi-play"
            color="amber-darken-2"
            :compact="vm.layout.isCompact"
            @click="vm.openStartDialog(item)"
          />
          <ActionChip
            v-if="vm.canComplete(item)"
            :label="vm.t('production.orders.complete')"
            icon="mdi-check-bold"
            color="green"
            :compact="vm.layout.isCompact"
            @click="vm.openCompleteDialog(item)"
          />
          <ActionChip
            v-if="vm.canClose(item)"
            :label="vm.t('production.orders.close')"
            icon="mdi-lock"
            color="teal-darken-2"
            :compact="vm.layout.isCompact"
            @click="vm.openCloseDialog(item)"
          />
          <ActionChip
            v-if="vm.canCancel(item)"
            :label="vm.t('production.orders.cancel')"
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

    <ProductionOrderFormDialog
      v-model="vm.showFormDialog"
      :mo-id="vm.selectedOrder?.id ?? null"
      @saved="vm.loadOrders"
    />

    <ConfirmDialog
      v-model="vm.showReleaseDialog"
      :title="vm.t('production.orders.release')"
      :message="vm.t('production.orders.releaseMessage', { moNumber: vm.selectedOrder?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.release')"
      color="success"
      icon="mdi-check"
      :loading="vm.actionLoading"
      @confirm="vm.handleRelease"
    />

    <ConfirmDialog
      v-model="vm.showStartDialog"
      :title="vm.t('production.orders.start')"
      :message="vm.t('production.orders.startMessage', { moNumber: vm.selectedOrder?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.start')"
      color="amber-darken-2"
      icon="mdi-play"
      :loading="vm.actionLoading"
      @confirm="vm.handleStart"
    />

    <ConfirmDialog
      v-model="vm.showCompleteDialog"
      :title="vm.t('production.orders.complete')"
      :message="vm.t('production.orders.completeMessage', { moNumber: vm.selectedOrder?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.complete')"
      color="green"
      icon="mdi-check-bold"
      :loading="vm.actionLoading"
      @confirm="vm.handleComplete"
    />

    <ConfirmDialog
      v-model="vm.showCloseDialog"
      :title="vm.t('production.orders.close')"
      :message="vm.t('production.orders.closeMessage', { moNumber: vm.selectedOrder?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.close')"
      color="teal-darken-2"
      icon="mdi-lock"
      :loading="vm.actionLoading"
      @confirm="vm.handleClose"
    />

    <ConfirmDialog
      v-model="vm.showCancelDialog"
      :title="vm.t('production.orders.cancel')"
      :message="vm.t('production.orders.cancelMessage', { moNumber: vm.selectedOrder?.moNumber ?? '' })"
      :confirm-text="vm.t('production.orders.cancel')"
      color="error"
      icon="mdi-close"
      :loading="vm.actionLoading"
      @confirm="vm.handleCancel"
    />
  </div>
</template>

<script setup lang="ts">
import { reactive } from 'vue';
import { useProductionOrdersView } from '@features/production/composables/useProductionOrdersView';
import ActionChip from '@shared/components/atoms/ActionChip.vue';
import ColumnFilter from '@shared/components/molecules/ColumnFilter.vue';
import ConfirmDialog from '@shared/components/molecules/ConfirmDialog.vue';
import ProductionOrderFormDialog from '@features/production/components/organisms/ProductionOrderFormDialog.vue';

const vm = reactive(useProductionOrdersView());
</script>
