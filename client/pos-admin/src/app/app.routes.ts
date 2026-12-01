import { Routes } from '@angular/router';
import { anonymousOnlyGuard, homeRedirectGuard, scopeGuard } from './core/auth/guards/auth.guards';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [anonymousOnlyGuard],
    loadComponent: () => import('./core/auth/login/login-page').then((m) => m.LoginPage),
    title: 'Sign in · Alcance One',
  },
  {
    // Tenant admin and vendor console are separate areas (ADR 0002); each matches only
    // its own scope, so a user never reaches the other area's screens.
    path: 'tenant',
    canMatch: [scopeGuard('Tenant')],
    loadChildren: () => import('./features/tenant/tenant.routes').then((m) => m.tenantRoutes),
  },
  {
    path: 'vendor',
    canMatch: [scopeGuard('Vendor')],
    loadChildren: () => import('./features/vendor/vendor.routes').then((m) => m.vendorRoutes),
  },
  { path: '', pathMatch: 'full', canActivate: [homeRedirectGuard], children: [] },
  { path: '**', redirectTo: '' },
];
