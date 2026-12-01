import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AuthService } from '../../../core/auth/services/auth.service';

@Component({
  selector: 'app-vendor-home',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Platform console</h1>
    <p>
      Signed in as {{ auth.user()?.displayName }}. Tenant onboarding arrives in Phase 1 slice 3.
    </p>
  `,
})
export class VendorHome {
  protected readonly auth = inject(AuthService);
}
