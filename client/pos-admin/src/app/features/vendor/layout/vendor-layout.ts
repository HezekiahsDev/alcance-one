import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShell, NavItem } from '../../../shared/components/app-shell/app-shell';

@Component({
  selector: 'app-vendor-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShell],
  template: `<app-shell areaTitle="Platform console" [navItems]="navItems" />`,
})
export class VendorLayout {
  protected readonly navItems: NavItem[] = [
    { label: 'Home', path: '/vendor' },
    { label: 'Tenants', path: '/vendor/tenants', permission: 'platform.tenants.manage' },
  ];
}
