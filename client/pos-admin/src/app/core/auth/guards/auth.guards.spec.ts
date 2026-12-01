import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  CanMatchFn,
  Router,
  RouterStateSnapshot,
  UrlSegment,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { CurrentUserResponse } from '../../api/generated/models/current-user-response';
import { UserScope } from '../../api/generated/models/user-scope';
import { AuthService } from '../services/auth.service';
import { permissionGuard, scopeGuard } from './auth.guards';

function signIn(auth: AuthService, scope: UserScope, permissions: string[] = []): void {
  const user: CurrentUserResponse = {
    id: '00000000-0000-0000-0000-000000000001',
    email: 'user@example.test',
    displayName: 'User',
    scope,
    tenantId: scope === 'Tenant' ? '00000000-0000-0000-0000-000000000002' : null,
    roles: [],
    permissions,
  };
  auth.user.set(user);
  auth.status.set('authenticated');
}

describe('auth guards', () => {
  let auth: AuthService;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    auth = TestBed.inject(AuthService);
    router = TestBed.inject(Router);
  });

  const runScopeGuard = (scope: UserScope, path: string[]) =>
    TestBed.runInInjectionContext(() =>
      scopeGuard(scope)(
        {},
        path.map((segment) => new UrlSegment(segment, {})),
        // Angular 22 passes the partial match snapshot; the guard does not use it.
        {} as Parameters<CanMatchFn>[2],
      ),
    );

  const runPermissionGuard = (permission: string) =>
    TestBed.runInInjectionContext(() =>
      permissionGuard(permission)({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );

  it('sends signed-out users to login, remembering where they were going', () => {
    auth.clearSession();

    const result = runScopeGuard('Tenant', ['tenant', 'stores']);

    expect(router.serializeUrl(result as UrlTree)).toBe('/login?returnUrl=%2Ftenant%2Fstores');
  });

  it('keeps vendor users out of the tenant area', () => {
    signIn(auth, 'Vendor');

    const result = runScopeGuard('Tenant', ['tenant']);

    expect(router.serializeUrl(result as UrlTree)).toBe('/vendor');
  });

  it('lets tenant users into the tenant area', () => {
    signIn(auth, 'Tenant');

    expect(runScopeGuard('Tenant', ['tenant'])).toBe(true);
  });

  it('hides pages the user lacks permission for', () => {
    signIn(auth, 'Tenant', ['catalog.read']);

    const result = runPermissionGuard('stores.read');

    expect(router.serializeUrl(result as UrlTree)).toBe('/tenant');
  });
});
