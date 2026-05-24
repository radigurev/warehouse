import type { RouteRecordRaw } from 'vue-router';

export const qualityRoutes: RouteRecordRaw[] = [
  // Quality Tests
  {
    path: 'quality/tests',
    name: 'quality-tests-list',
    component: () =>
      import('@features/quality/views/quality-tests/QualityTestsView.vue'),
    meta: { titleKey: 'nav.qualityTests', icon: 'mdi-clipboard-check' },
  },
  {
    path: 'quality/tests/create',
    name: 'quality-test-create',
    component: () =>
      import('@features/quality/views/quality-tests/QualityTestCreatePage.vue'),
    meta: { titleKey: 'pageTitle.createQualityTest', icon: 'mdi-clipboard-check' },
  },
  {
    path: 'quality/tests/:id',
    name: 'quality-test-detail',
    component: () =>
      import('@features/quality/views/quality-tests/QualityTestDetailView.vue'),
    meta: { titleKey: 'pageTitle.qualityTestDetail', icon: 'mdi-clipboard-check' },
  },
  {
    path: 'quality/tests/:id/edit',
    name: 'quality-test-edit',
    component: () =>
      import('@features/quality/views/quality-tests/QualityTestEditPage.vue'),
    meta: { titleKey: 'pageTitle.editQualityTest', icon: 'mdi-clipboard-check' },
  },

  // Inspection Orders
  {
    path: 'quality/inspections',
    name: 'inspection-orders-list',
    component: () =>
      import('@features/quality/views/inspection-orders/InspectionOrdersView.vue'),
    meta: { titleKey: 'nav.inspectionOrders', icon: 'mdi-clipboard-list' },
  },
  {
    path: 'quality/inspections/create',
    name: 'inspection-order-create',
    component: () =>
      import('@features/quality/views/inspection-orders/InspectionOrderCreatePage.vue'),
    meta: { titleKey: 'pageTitle.createInspectionOrder', icon: 'mdi-clipboard-list' },
  },
  {
    path: 'quality/inspections/:id',
    name: 'inspection-order-detail',
    component: () =>
      import('@features/quality/views/inspection-orders/InspectionOrderDetailView.vue'),
    meta: { titleKey: 'pageTitle.inspectionOrderDetail', icon: 'mdi-clipboard-list' },
  },

  // Quality Holds
  {
    path: 'quality/holds',
    name: 'quality-holds-list',
    component: () =>
      import('@features/quality/views/quality-holds/QualityHoldsView.vue'),
    meta: { titleKey: 'nav.qualityHolds', icon: 'mdi-lock-alert' },
  },
  {
    path: 'quality/holds/create',
    name: 'quality-hold-create',
    component: () =>
      import('@features/quality/views/quality-holds/QualityHoldCreatePage.vue'),
    meta: { titleKey: 'pageTitle.createQualityHold', icon: 'mdi-lock-alert' },
  },
  {
    path: 'quality/holds/:id',
    name: 'quality-hold-detail',
    component: () =>
      import('@features/quality/views/quality-holds/QualityHoldDetailView.vue'),
    meta: { titleKey: 'pageTitle.qualityHoldDetail', icon: 'mdi-lock-alert' },
  },

  // Quality Events
  {
    path: 'quality/events',
    name: 'quality-events-list',
    component: () =>
      import('@features/quality/views/quality-events/QualityEventsView.vue'),
    meta: { titleKey: 'nav.qualityEvents', icon: 'mdi-history' },
  },
];
