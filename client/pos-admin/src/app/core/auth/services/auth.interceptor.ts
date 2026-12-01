import {
  HttpContextToken,
  HttpErrorResponse,
  HttpInterceptorFn,
  HttpRequest,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { login } from '../../api/generated/fn/auth/login';
import { refreshToken } from '../../api/generated/fn/auth/refresh-token';
import { AuthService } from './auth.service';

/** Marks a request already retried after a refresh, so a second 401 is final. */
const RETRIED_AFTER_REFRESH = new HttpContextToken<boolean>(() => false);

/** Endpoints that must never trigger a refresh-and-retry of their own. */
const NO_REFRESH_PATHS = [login.PATH, refreshToken.PATH];

/**
 * Adds the bearer token, and on a 401 refreshes once (shared by all concurrent
 * requests, see AuthService.refresh) and retries the request once. If the refresh
 * fails, the session ends and the user is sent to the login page.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (NO_REFRESH_PATHS.some((path) => request.url.endsWith(path))) {
    return next(request);
  }

  return next(withBearer(request, auth.accessToken())).pipe(
    catchError((error: unknown) => {
      const isUnauthorized = error instanceof HttpErrorResponse && error.status === 401;
      if (!isUnauthorized || request.context.get(RETRIED_AFTER_REFRESH)) {
        return throwError(() => error);
      }

      return from(auth.refresh()).pipe(
        switchMap((refreshed) => {
          if (!refreshed) {
            void router.navigate(['/login']);
            return throwError(() => error);
          }
          const retry = withBearer(request, auth.accessToken()).clone({
            context: request.context.set(RETRIED_AFTER_REFRESH, true),
          });
          return next(retry);
        }),
      );
    }),
  );
};

function withBearer<T>(request: HttpRequest<T>, token: string | null): HttpRequest<T> {
  return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
}
