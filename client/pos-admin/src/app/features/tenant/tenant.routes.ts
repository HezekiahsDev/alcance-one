import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/auth/guards/auth.guards';
import { TenantHome } from './home/tenant-home';
import { TenantLayout } from './layout/tenant-layout';
import { TenantStores } from './stores/tenant-stores';

/** Tenant admin area. Matched only for tenant-scope users (see app.routes.ts). */
export const tenantRoutes: Routes = [
  {
    path: '',
    component: TenantLayout,
    children: [
      { path: '', component: TenantHome, title: 'Home · Alcance One' },
      {
        path: 'stores',
        component: TenantStores,
        canActivate: [permissionGuard('stores.read')],
        title: 'Stores · Alcance One',
      },
    ],
  },
];
