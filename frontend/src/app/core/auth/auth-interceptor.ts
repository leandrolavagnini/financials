import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { Session } from './session';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/')) {
    return next(request);
  }

  const session = inject(Session);
  const sentToken = session.accessToken();
  const authorized = withToken(request, sentToken);

  if (request.url.startsWith('/api/auth/')) {
    return next(authorized);
  }

  return next(authorized).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }

      const currentToken = session.accessToken();
      const renewed =
        currentToken && currentToken !== sentToken ? Promise.resolve(true) : session.refresh();

      return from(renewed).pipe(
        switchMap((succeeded) =>
          succeeded
            ? next(withToken(request, session.accessToken()))
            : throwError(() => error),
        ),
      );
    }),
  );
};

function withToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
}
