import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AuthService } from '../../../core/auth/services/auth.service';

@Component({
  selector: 'app-tenant-home',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Welcome, {{ auth.user()?.displayName }}</h1>
    <p>Catalog, inventory and staff management arrive in the next Phase 1 slices.</p>
  `,
})
export class TenantHome {
  protected readonly auth = inject(AuthService);
}
