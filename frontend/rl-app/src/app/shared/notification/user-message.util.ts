import { HttpErrorResponse } from '@angular/common/http';

const DETALLE_TECNICO = /(?:\b(?:ORA|PLS|NJS)-\d{4,6}\b|\bSQL(?:STATE)?\b|\bUAT_N\d+_[A-Z0-9_-]+\b|\b(?:DB\s*#|ID\s*#)\s*\d+\b|\b(?:sha-?256|hash)\s*[:=]\s*[a-f0-9]{32,}\b|\b[a-f0-9]{40,64}\b|\b[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\b|\b(?:GET|POST|PUT|PATCH|DELETE)\s+\/api\/\S*|\b(?:SELECT\s+[\s\S]+?\s+FROM|INSERT\s+INTO|UPDATE\s+[A-Z_][A-Z0-9_$#"]*\s+SET|DELETE\s+FROM|MERGE\s+INTO|(?:CREATE|ALTER|DROP)\s+(?:TABLE|INDEX|SEQUENCE|VIEW|TRIGGER))\b|Http failure response|\bHTTP\s*(?:status\s*)?(?:code\s*)?[45]\d\d\b|\bstatus\s*(?:code\s*)?[45]\d\d\b|\b(?:stack trace|endpoint|controller|repository)\b|\b(?:Internal Server Error|One or more validation errors occurred|An error occurred)\b|\b[A-Za-z0-9_.$]+Exception\b|(?:^|\s)at\s+[\w.$<>]+\([^)]*:\d+:\d+\)|\b[A-Za-z0-9_.-]+\.(?:cs|ts|js|py|sql|json):\d+\b|\b(?:connection string|cadena de conexi[oó]n|data source|user id|password|client secret|access token|refresh token)\s*[:=]|\bBearer\s+[A-Za-z0-9._~-]{16,}|\b[A-Za-z0-9_-]{12,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b|(?:^|[\s"'(])\/(?:app|home|var|usr|workspace|src|opt)\/|\b[A-Z]:\\|\\\\[^\\]+\\|https?:\/\/\S+)/i;

/** Keeps public, human-readable messages out of UI surfaces when a server leaks diagnostics. */
export function textoUsuarioSeguro(value: unknown): string | null {
  if (typeof value !== 'string') return null;
  const message = value.replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F]/g, ' ').replace(/\s+/g, ' ').trim();
  if (!message || message.length > 300 || DETALLE_TECNICO.test(message)) return null;
  return message;
}

export function mensajeUsuarioSeguro(value: unknown, fallback: string): string {
  return textoUsuarioSeguro(value) ?? fallback;
}

export function mensajeErrorHttpUsuario(error: unknown, fallback: string): string {
  const response = error instanceof HttpErrorResponse ? error : null;
  const body = response?.error;
  const detail = typeof body === 'string'
    ? body
    : body && typeof body === 'object'
      ? (body as { mensaje?: unknown; detail?: unknown }).mensaje ?? (body as { detail?: unknown }).detail
      : null;
  const publicMessage = textoUsuarioSeguro(detail);
  if (publicMessage) return publicMessage;

  switch (response?.status) {
    case 0:
      return 'No fue posible conectar con el sistema. Verifique su conexión e inténtelo nuevamente.';
    case 404:
      return 'La información solicitada ya no está disponible.';
    case 409:
      return 'La operación no pudo completarse porque la información cambió. Actualice e inténtelo nuevamente.';
    case 422:
      return 'Revise la información ingresada e inténtelo nuevamente.';
    case 429:
      return 'Se recibieron demasiadas solicitudes. Espere un momento e inténtelo nuevamente.';
    default:
      return fallback;
  }
}

/** Safe error metadata for developer diagnostics; deliberately excludes message, stack and payload. */
export function resumenErrorTecnico(error: unknown): Readonly<{ tipo: string; estadoHttp?: number }> {
  const name = error instanceof HttpErrorResponse
    ? 'HttpErrorResponse'
    : error instanceof Error
      ? error.name
      : 'Error';
  const tipo = /^[A-Za-z][A-Za-z0-9_.]{0,63}$/.test(name) ? name : 'Error';
  const candidate = error as { status?: unknown } | null;
  const status = candidate && typeof candidate === 'object' ? candidate.status : undefined;

  return Number.isInteger(status) && typeof status === 'number' && status >= 0 && status <= 599
    ? { tipo, estadoHttp: status }
    : { tipo };
}
