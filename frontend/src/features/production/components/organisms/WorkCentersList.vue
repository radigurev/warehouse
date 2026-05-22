<template>
  <div>
    <div class="d-flex align-center mb-2">
      <v-btn-toggle
        :model-value="activeFilter"
        density="compact"
        mandatory
        color="primary"
        @update:model-value="onActiveFilterChange"
      >
        <v-btn :value="'active'">{{ t('production.workCenters.filters.active') }}</v-btn>
        <v-btn :value="'inactive'">{{ t('production.workCenters.filters.inactive') }}</v-btn>
        <v-btn :value="'all'">{{ t('production.workCenters.filters.all') }}</v-btn>
      </v-btn-toggle>
      <v-spacer />
      <v-btn color="primary" prepend-icon="mdi-plus" @click="vm.handleCreate">
        {{ t('production.workCenters.create') }}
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
        <template #header.code="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.code" column-key="code" />
          </div>
        </template>

        <template #header.name="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.name" column-key="name" />
          </div>
        </template>

        <template #header.warehouseName="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.warehouseName" column-key="warehouseName" />
          </div>
        </template>

        <template #item.capacityPerHour="{ item }">
          {{ item.capacityPerHour !== null ? item.capacityPerHour.toFixed(2) : '—' }}
        </template>

        <template #item.isActive="{ item }">
          <v-chip :color="item.isActive ? 'green' : 'grey'" size="small" label>
            {{ item.isActive ? t('common.active') : t('common.inactive') }}
          </v-chip>
        </template>

        <template #item.createdAtUtc="{ item }">
          {{ vm.formatDate(item.createdAtUtc) }}
        </template>

        <template #item.actions="{ item }">
          <ActionChip
            :label="t('common.edit')"
            icon="mdi-pencil"
            color="primary"
            :compact="vm.layout.isCompact"
            @click="vm.handleEdit(item)"
          />
          <ActionChip
            v-if="item.isActive"
            :label="t('production.workCenters.deactivate')"
            icon="mdi-power-off"
            color="warning"
            :compact="vm.layout.isCompact"
            @click="vm.openDeactivateDialog(item)"
          />
          <ActionChip
            :label="t('common.delete')"
            icon="mdi-delete"
            color="error"
            :compact="vm.layout.isCompact"
            @click="vm.openDeleteDialog(item)"
          />
        </template>

        <template #tfoot>
          <tr>
            <td :colspan="vm.headers.length" class="text-center text-caption text-medium-emphasis py-1">
              {{ t('common.pageInfo', { page: vm.searchParams.page, pages: vm.totalPages, total: vm.totalCount }) }}
            </td>
          </tr>
        </template>
      </v-data-table-server>
    </v-card>

    <WorkCenterFormDialog
      v-model="vm.showFormDialog"
      :work-center-id="vm.selectedWorkCenter?.id ?? null"
      @saved="vm.loadWorkCenters"
    />

    <ConfirmDialog
      v-model="vm.showDeactivateDialog"
      :title="t('production.workCenters.deactivate')"
      :message="t('production.workCenters.deactivateMessage', { name: vm.selectedWorkCenter?.name ?? '' })"
      :confirm-text="t('production.workCenters.deactivate')"
      color="warning"
      icon="mdi-power-off"
      :loading="vm.actionLoading"
      @confirm="vm.handleDeactivate"
    />

    <ConfirmDialog
      v-model="vm.showDeleteDialog"
      :title="t('common.delete')"
      :message="t('production.workCenters.deleteMessage', { name: vm.selectedWorkCenter?.name ?? '' })"
      :confirm-text="t('common.delete')"
      color="error"
      icon="mdi-delete"
      :loading="vm.actionLoading"
      @confirm="vm.handleDelete"
    />
  </div>
</template>

<script setup lang="ts">
import { reactive, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useWorkCentersView } from '@features/production/composables/useWorkCentersView';
import ActionChip from '@shared/components/atoms/ActionChip.vue';
import ColumnFilter from '@shared/components/molecules/ColumnFilter.vue';
import ConfirmDialog from '@shared/components/molecules/ConfirmDialog.vue';
import WorkCenterFormDialog from '@features/production/components/organisms/WorkCenterFormDialog.vue';

const { t } = useI18n();
const vm = reactive(useWorkCentersView());
const activeFilter = ref<'active' | 'inactive' | 'all'>('active');

function onActiveFilterChange(value: unknown): void {
  const next = (value as 'active' | 'inactive' | 'all') || 'active';
  activeFilter.value = next;
  if (next === 'active') vm.setActiveFilter(true);
  else if (next === 'inactive') vm.setActiveFilter(false);
  else vm.setActiveFilter(null);
}
</script>
