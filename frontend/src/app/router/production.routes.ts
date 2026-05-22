import type { RouteRecordRaw } from 'vue-router';

export const productionRoutes: RouteRecordRaw[] = [
  // Production Orders
  {
    path: 'production/orders',
    name: 'production-orders',
    component: () =>
      import('@features/production/views/production-orders/ProductionOrdersView.vue'),
    meta: { titleKey: 'nav.productionOrders', icon: 'mdi-factory' },
  },
  {
    path: 'production/orders/create',
    name: 'production-order-create',
    component: () =>
      import('@features/production/views/production-orders/ProductionOrderCreatePage.vue'),
    meta: { titleKey: 'pageTitle.createProductionOrder', icon: 'mdi-factory' },
  },
  {
    path: 'production/orders/:id',
    name: 'production-order-detail',
    component: () =>
      import('@features/production/views/production-orders/ProductionOrderDetailView.vue'),
    meta: { titleKey: 'pageTitle.productionOrderDetail', icon: 'mdi-factory' },
  },
  {
    path: 'production/orders/:id/edit',
    name: 'production-order-edit',
    component: () =>
      import('@features/production/views/production-orders/ProductionOrderEditPage.vue'),
    meta: { titleKey: 'pageTitle.editProductionOrder', icon: 'mdi-factory' },
  },
  // Work Centers
  {
    path: 'production/work-centers',
    name: 'work-centers',
    component: () => import('@features/production/views/work-centers/WorkCentersView.vue'),
    meta: { titleKey: 'nav.workCenters', icon: 'mdi-cog' },
  },
  {
    path: 'production/work-centers/create',
    name: 'work-center-create',
    component: () => import('@features/production/views/work-centers/WorkCenterCreatePage.vue'),
    meta: { titleKey: 'pageTitle.createWorkCenter', icon: 'mdi-cog' },
  },
  {
    path: 'production/work-centers/:id/edit',
    name: 'work-center-edit',
    component: () => import('@features/production/views/work-centers/WorkCenterEditPage.vue'),
    meta: { titleKey: 'pageTitle.editWorkCenter', icon: 'mdi-cog' },
  },
  // Production Events
  {
    path: 'production/events',
    name: 'production-events',
    component: () =>
      import('@features/production/views/production-events/ProductionEventsView.vue'),
    meta: { titleKey: 'nav.productionEvents', icon: 'mdi-history' },
  },
];
