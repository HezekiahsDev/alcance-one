import { Injectable, computed, inject, signal } from '@angular/core';
import { Api } from '../../api/generated/api';
import { currentUser } from '../../api/generated/fn/auth/current-user';
import { login } from '../../api/generated/fn/auth/login';
import { logout } from '../../api/generated/fn/auth/logout';
import { refreshToken } from '../../api/generated/fn/auth/refresh-token';
import { CurrentUserResponse } from '../../api/generated/models/current-user-response';
import { UserScope } from '../../api/generated/models/user-scope';

export type SessionStatus = 'unknown' | 'authenticated' | 'anonymous';

/**
 * Staff session state. The access token lives only in memory; the refresh token is an
 * HttpOnly cookie the browser sends to /api/auth automatically and this code never sees
 * (ADR 0008).
 *
 * Permission checks here only shape the UI. The API enforces every permission itself.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(Api);

  private readonly token = signal<string | null>(null);
  private refreshInFlight: Promise<boolean> | null = null;

  readonly user = signal<CurrentUserResponse | null>(null);
  readonly status = signal<SessionStatus>('unknown');
  readonly scope = computed<UserScope | null>(() => this.user()?.scope ?? null);

  accessToken(): string | null {
    return this.token();
  }

  hasPermission(permission: string): boolean {
    return this.user()?.permissions.includes(permission) ?? false;
  }

  async login(email: string, password: string): Promise<CurrentUserResponse> {
    const response = await this.api.invoke(login, { body: { email, password } });
    this.token.set(response.token.accessToken);
    return this.loadCurrentUser();
  }

  /**
   * Gets a new access token using the refresh cookie. Concurrent callers share one
   * request: the API rotates the refresh token on every use and treats a second,
   * parallel use as token theft (revoking the whole session), so two refreshes must
   * never be in flight at once.
   */
  refresh(): Promise<boolean> {
    this.refreshInFlight ??= this.performRefresh().finally(() => {
      this.refreshInFlight = null;
    });
    return this.refreshInFlight;
  }

  /** On startup: resume the session if the refresh cookie is still valid. */
  async restoreSession(): Promise<void> {
    try {
      if (await this.refresh()) {
        await this.loadCurrentUser();
        return;
      }
    } catch {
      // API unreachable or /me failed: start signed out rather than half signed in.
    }
    this.clearSession();
  }

  async logout(): Promise<void> {
    try {
      await this.api.invoke(logout);
    } catch {
      // Signing out locally must work even if the API call fails.
    } finally {
      this.clearSession();
    }
  }

  clearSession(): void {
    this.token.set(null);
    this.user.set(null);
    this.status.set('anonymous');
  }

  private async loadCurrentUser(): Promise<CurrentUserResponse> {
    const me = await this.api.invoke(currentUser);
    this.user.set(me);
    this.status.set('authenticated');
    return me;
  }

  private async performRefresh(): Promise<boolean> {
    try {
      const response = await this.api.invoke(refreshToken);
      this.token.set(response.accessToken);
      return true;
    } catch {
      this.clearSession();
      return false;
    }
  }
}
