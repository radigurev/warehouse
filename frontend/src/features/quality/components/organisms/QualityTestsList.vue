<template>
  <div>
    <div class="d-flex align-center mb-2">
      <v-spacer />
      <v-btn color="primary" prepend-icon="mdi-plus" @click="vm.handleCreate">
        {{ vm.t('quality.tests.create') }}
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

        <template #header.measurementKind="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.measurementKind" column-key="measurementKind" />
          </div>
        </template>

        <template #header.status="{ column }">
          <div class="d-inline-flex align-center">
            {{ column.title }}
            <ColumnFilter v-model="vm.columnFilters.status" column-key="status" />
          </div>
        </template>

        <template #item.measurementKind="{ item }">
          <v-chip :color="vm.getMeasurementKindColor(item.measurementKind)" size="x-small" label>
            {{ vm.t(`quality.tests.measurementKinds.${item.measurementKind}`) }}
          </v-chip>
        </template>

        <template #item.status="{ item }">
          <v-chip :color="vm.getStatusColor(item.status)" size="small" label>
            {{ vm.t(`quality.tests.statuses.${item.status}`) }}
          </v-chip>
        </template>

        <template #item.unitOfMeasure="{ item }">
          {{ item.unitOfMeasure ?? '—' }}
        </template>

        <template #item.createdAtUtc="{ item }">
          {{ vm.formatDate(item.createdAtUtc) }}
        </template>

        <template #item.actions="{ item }">
          <ActionChip
            :label="vm.t('quality.tests.viewDetails')"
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
            v-if="vm.canActivate(item)"
            :label="vm.t('quality.tests.activate')"
            icon="mdi-check"
            color="success"
            :compact="vm.layout.isCompact"
            @click="vm.openActivateDialog(item)"
          />
          <ActionChip
            v-if="vm.canRetire(item)"
            :label="vm.t('quality.tests.retire')"
            icon="mdi-archive"
            color="error"
            :compact="vm.layout.isCompact"
            @click="vm.openRetireDialog(item)"
          />
          <ActionChip
            v-if="vm.canCreateNewVersion(item)"
            :label="vm.t('quality.tests.newVersion')"
            icon="mdi-source-branch-plus"
            color="amber-darken-2"
            :compact="vm.layout.isCompact"
            @click="vm.openNewVersionDialog(item)"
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

    <QualityTestFormDialog
      v-model="vm.showFormDialog"
      :test-id="vm.selectedTest?.id ?? null"
      @saved="vm.loadTests"
    />

    <ConfirmDialog
      v-model="vm.showActivateDialog"
      :title="vm.t('quality.tests.activate')"
      :message="vm.t('quality.tests.activateMessage', { code: vm.selectedTest?.code ?? '' })"
      :confirm-text="vm.t('quality.tests.activate')"
      color="success"
      icon="mdi-check"
      :loading="vm.actionLoading"
      @confirm="vm.handleActivate"
    />

    <ConfirmDialog
      v-model="vm.showRetireDialog"
      :title="vm.t('quality.tests.retire')"
      :message="vm.t('quality.tests.retireMessage', { code: vm.selectedTest?.code ?? '' })"
      :confirm-text="vm.t('quality.tests.retire')"
      color="error"
      icon="mdi-archive"
      :loading="vm.actionLoading"
      @confirm="vm.handleRetire"
    />

    <ConfirmDialog
      v-model="vm.showNewVersionDialog"
      :title="vm.t('quality.tests.newVersion')"
      :message="vm.t('quality.tests.newVersionMessage', { code: vm.selectedTest?.code ?? '' })"
      :confirm-text="vm.t('quality.tests.newVersion')"
      color="amber-darken-2"
      icon="mdi-source-branch-plus"
      :loading="vm.actionLoading"
      @confirm="vm.handleNewVersion"
    />
  </div>
</template>

<script setup lang="ts">
import { reactive } from 'vue';
import { useQualityTestsView } from '@features/quality/composables/useQualityTestsView';
import ActionChip from '@shared/components/atoms/ActionChip.vue';
import ColumnFilter from '@shared/components/molecules/ColumnFilter.vue';
import ConfirmDialog from '@shared/components/molecules/ConfirmDialog.vue';
import QualityTestFormDialog from '@features/quality/components/organisms/QualityTestFormDialog.vue';

const vm = reactive(useQualityTestsView());
</script>
