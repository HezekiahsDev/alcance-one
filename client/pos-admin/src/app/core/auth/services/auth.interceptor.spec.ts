import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { provideApiConfiguration } from '../../api/generated/api-configuration';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

const unauthorized = { status: 401, statusText: 'Unauthorized' };

/** Lets promise chains (AuthService.refresh) run between flushes. */
const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        // A failed refresh redirects to /login.
        provideRouter([{ path: 'login', children: [] }]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideApiConfiguration(''),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  afterEach(() => backend.verify());

  it('shares one refresh between concurrent 401s and retries each request with the new token', async () => {
    const stores = firstValueFrom(http.get('/api/tenant/stores'));
    const tenants = firstValueFrom(http.get('/api/vendor/tenants'));

    backend.expectOne('/api/tenant/stores').flush(null, unauthorized);
    backend.expectOne('/api/vendor/tenants').flush(null, unauthorized);
    await settle();

    // Exactly one refresh: a second parallel refresh would revoke the session (ADR 0004).
    const refreshes = backend.match('/api/auth/refresh');
    expect(refreshes.length).toBe(1);
    refreshes[0].flush({ accessToken: 'new-token', expiresAtUtc: '2030-01-01T00:00:00Z' });
    await settle();

    const retriedStores = backend.expectOne('/api/tenant/stores');
    const retriedTenants = backend.expectOne('/api/vendor/tenants');
    expect(retriedStores.request.headers.get('Authorization')).toBe('Bearer new-token');
    expect(retriedTenants.request.headers.get('Authorization')).toBe('Bearer new-token');
    retriedStores.flush(['store']);
    retriedTenants.flush(['tenant']);

    await expect(stores).resolves.toEqual(['store']);
    await expect(tenants).resolves.toEqual(['tenant']);
    expect(auth.accessToken()).toBe('new-token');
  });

  it('ends the session and fails the request when the refresh is rejected', async () => {
    const request = firstValueFrom(http.get('/api/tenant/stores'));

    backend.expectOne('/api/tenant/stores').flush(null, unauthorized);
    await settle();
    backend.expectOne('/api/auth/refresh').flush(null, unauthorized);

    await expect(request).rejects.toMatchObject({ status: 401 });
    expect(auth.status()).toBe('anonymous');
    expect(auth.accessToken()).toBeNull();
  });

  it('retries a request at most once', async () => {
    const request = firstValueFrom(http.get('/api/tenant/stores'));

    backend.expectOne('/api/tenant/stores').flush(null, unauthorized);
    await settle();
    backend
      .expectOne('/api/auth/refresh')
      .flush({ accessToken: 'new-token', expiresAtUtc: '2030-01-01T00:00:00Z' });
    await settle();
    backend.expectOne('/api/tenant/stores').flush(null, unauthorized);

    await expect(request).rejects.toMatchObject({ status: 401 });
    // No second refresh for the retried request.
    backend.expectNone('/api/auth/refresh');
  });

  it('never refreshes because of a failed login', async () => {
    const request = firstValueFrom(http.post('/api/auth/login', {}));

    backend.expectOne('/api/auth/login').flush(null, unauthorized);

    await expect(request).rejects.toMatchObject({ status: 401 });
    backend.expectNone('/api/auth/refresh');
  });
});
