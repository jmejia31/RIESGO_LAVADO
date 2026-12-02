import { HttpContext, HttpContextToken } from '@angular/common/http';

export type HttpErrorScope = 'global' | 'local';

/** Requests default to the shell-wide error banner; operation forms can opt into local handling. */
export const HTTP_ERROR_SCOPE = new HttpContextToken<HttpErrorScope>(() => 'global');
export const HTTP_ERROR_IS_CURRENT = new HttpContextToken<() => boolean>(() => () => true);

export function createHttpErrorScopeContext(scope: HttpErrorScope, isCurrent?: () => boolean): HttpContext {
  const context = new HttpContext().set(HTTP_ERROR_SCOPE, scope);
  return isCurrent ? context.set(HTTP_ERROR_IS_CURRENT, isCurrent) : context;
}
