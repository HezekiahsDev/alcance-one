import { inject } from '@angular/core';
import { CanActivateFn, CanMatchFn, Router, UrlTree } from '@angular/router';
import { UserScope } from '../../api/generated/models/user-scope';
import { AuthService } from '../services/auth.service';

// These guards only decide which screens to show. They are not a security boundary:
// the API authorises every request on its own (AGENTS.md).

/** The area each staff scope works in. */
export function homeFor(scope: UserScope | null): string {
  switch (scope) {
    case 'Tenant':
      return '/tenant';
    case 'Vendor':
      return '/vendor';
    default:
      return '/login';
  }
}

/** Matches an area only for signed-in users of that scope; others go to their own home. */
export function scopeGuard(scope: UserScope): CanMatchFn {
  return (_route, segments): boolean | UrlTree => {
    const auth = inject(AuthService);
    const router = inject(Router);

    if (auth.status() !== 'authenticated') {
      const returnUrl = '/' + segments.map((segment) => segment.path).join('/');
      return router.createUrlTree(['/login'], { queryParams: { returnUrl } });
    }

    return auth.scope() === scope ? true : router.parseUrl(homeFor(auth.scope()));
  };
}

/** Shows a page only to users holding the permission; others go back to their area home. */
export function permissionGuard(permission: string): CanActivateFn {
  return (): boolean | UrlTree => {
    const auth = inject(AuthService);
    return auth.hasPermission(permission) ? true : inject(Router).parseUrl(homeFor(auth.scope()));
  };
}

/** The bare root URL: send the user to their area, or to the login page. */
export const homeRedirectGuard: CanActivateFn = () =>
  inject(Router).parseUrl(homeFor(inject(AuthService).scope()));

/** Keeps signed-in users off the login page. */
export const anonymousOnlyGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.status() === 'authenticated' ? inject(Router).parseUrl(homeFor(auth.scope())) : true;
};
