import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShell, NavItem } from '../../../shared/components/app-shell/app-shell';

@Component({
  selector: 'app-tenant-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShell],
  template: `<app-shell areaTitle="Admin" [navItems]="navItems" />`,
})
export class TenantLayout {
  protected readonly navItems: NavItem[] = [
    { label: 'Home', path: '/tenant' },
    { label: 'Stores', path: '/tenant/stores', permission: 'stores.read' },
  ];
}
