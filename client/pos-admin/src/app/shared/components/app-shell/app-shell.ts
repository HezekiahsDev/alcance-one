import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatListModule } from '@angular/material/list';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../../core/auth/services/auth.service';

export interface NavItem {
  label: string;
  path: string;
  /** Shown only to users holding this permission (UX only; the API enforces it). */
  permission?: string;
}

/**
 * Layout for a staff area (tenant admin or vendor console): toolbar, side navigation
 * filtered by permission, and the area's routed pages. Each area supplies its own
 * title and navigation, so tenant and vendor screens never share a menu.
 */
@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    MatButtonModule,
    MatListModule,
    MatSidenavModule,
    MatToolbarModule,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
  ],
  template: `
    <mat-toolbar class="toolbar">
      <span class="brand">Alcance One</span>
      <span class="area">{{ areaTitle() }}</span>
      <span class="spacer"></span>
      <span class="user">{{ auth.user()?.displayName }}</span>
      <button mat-button type="button" (click)="signOut()">Sign out</button>
    </mat-toolbar>
    <mat-sidenav-container class="container">
      <mat-sidenav mode="side" opened class="sidenav">
        <mat-nav-list>
          @for (item of visibleItems(); track item.path) {
            <a
              mat-list-item
              [routerLink]="item.path"
              routerLinkActive
              #active="routerLinkActive"
              [routerLinkActiveOptions]="{ exact: true }"
              [activated]="active.isActive"
              >{{ item.label }}</a
            >
          }
        </mat-nav-list>
      </mat-sidenav>
      <mat-sidenav-content class="content">
        <router-outlet />
      </mat-sidenav-content>
    </mat-sidenav-container>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      height: 100dvh;
    }
    .toolbar {
      gap: 12px;
    }
    .brand {
      font-weight: 600;
    }
    .area {
      opacity: 0.7;
    }
    .spacer {
      flex: 1;
    }
    .user {
      font-size: 14px;
    }
    .container {
      flex: 1;
    }
    .sidenav {
      width: 220px;
    }
    .content {
      padding: 24px;
    }
  `,
})
export class AppShell {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly areaTitle = input.required<string>();
  readonly navItems = input.required<NavItem[]>();

  protected readonly visibleItems = computed(() =>
    this.navItems().filter((item) => !item.permission || this.auth.hasPermission(item.permission)),
  );

  protected async signOut(): Promise<void> {
    await this.auth.logout();
    await this.router.navigate(['/login']);
  }
}
