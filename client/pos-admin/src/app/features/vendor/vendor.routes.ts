import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/auth/guards/auth.guards';
import { VendorHome } from './home/vendor-home';
import { VendorLayout } from './layout/vendor-layout';
import { VendorTenants } from './tenants/vendor-tenants';

/** Vendor (platform) console. Matched only for vendor-scope users (see app.routes.ts). */
export const vendorRoutes: Routes = [
  {
    path: '',
    component: VendorLayout,
    children: [
      { path: '', component: VendorHome, title: 'Platform · Alcance One' },
      {
        path: 'tenants',
        component: VendorTenants,
        canActivate: [permissionGuard('platform.tenants.manage')],
        title: 'Tenants · Alcance One',
      },
    ],
  },
];
