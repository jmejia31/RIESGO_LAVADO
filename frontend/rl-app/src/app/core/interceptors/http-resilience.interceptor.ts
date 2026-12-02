import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize, map, retry, tap, throwError, timer } from 'rxjs';
import { HTTP_ERROR_IS_CURRENT, HTTP_ERROR_SCOPE } from '../http/http-error-scope';
import { HTTP_LOADING_INTENT } from '../http/http-loading-intent';
import { GlobalHttpStateService } from '../services/global-http-state.service';

const MAX_GET_RETRIES = 2;
const BASE_RETRY_DELAY_MS = 300;

/**
 * Interceptor de Resiliencia HTTP (FE-02):
 * - Gestiona el estado global de carga (`cargando`) y la notificación unificada de errores HTTP (`notificarError`).
 * - Aplica reintentos automáticos con backoff exponencial EXCLUSIVAMENTE a solicitudes GET
 *   ante fallos de conexión de red (status 0) o indisponibilidad temporal del servidor (503, 504).
 * - PROHIBIDO estrictamente reintentar peticiones mutantes (POST, PUT, DELETE, PATCH).
 */
export const httpResilienceInterceptor: HttpInterceptorFn = (req, next) => {
  const globalState = inject(GlobalHttpStateService);
  const loadingIntent = req.context.get(HTTP_LOADING_INTENT);
  const esGet = req.method.toUpperCase() === 'GET';
  const esVigente = req.context.get(HTTP_ERROR_IS_CURRENT);

  globalState.iniciarPeticion(loadingIntent);

  return next(req).pipe(
    retry({
      count: esGet ? MAX_GET_RETRIES : 0,
      delay: (error: HttpErrorResponse, retryCount: number) => {
        const esErrorRedOTemporal = error.status === 0 || error.status === 503 || error.status === 504;

        if (!esGet || !esErrorRedOTemporal || !esVigente()) {
          return throwError(() => error);
        }

        const delayMs = BASE_RETRY_DELAY_MS * Math.pow(2, retryCount - 1);
        return timer(delayMs).pipe(map(() => {
          if (!esVigente()) throw error;
        }));
      }
    }),
    tap({
      error: (error: HttpErrorResponse) => {
        if (req.context.get(HTTP_ERROR_SCOPE) === 'global' && esVigente()) {
          globalState.notificarError(error);
        }
      }
    }),
    finalize(() => {
      globalState.finalizarPeticion(loadingIntent);
    })
  );
};
