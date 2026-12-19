import { HttpErrorResponse } from '@angular/common/http';
import { mensajeErrorHttpUsuario, mensajeUsuarioSeguro, resumenErrorTecnico, textoUsuarioSeguro } from './user-message.util';

describe('mensajes seguros para el usuario', () => {
  it('conserva mensajes públicos claros y breves', () => {
    expect(mensajeUsuarioSeguro('El registro ya fue actualizado.', 'Inténtelo de nuevo.'))
      .toBe('El registro ya fue actualizado.');
  });

  it('rechaza detalles de Oracle, SQL, rutas locales y trazas', () => {
    const detalle = 'ORA-02291 SQL error at Riesgo.Repository.Save(C:\\app\\Repository.cs:9:2)';

    expect(textoUsuarioSeguro(detalle)).toBeNull();
    expect(mensajeUsuarioSeguro(detalle, 'No se pudo completar la operación.')).toBe('No se pudo completar la operación.');
  });

  it('rechaza cadenas de conexión, tokens y rutas del servidor', () => {
    for (const detail of [
      'Data Source=oradb.internal;User Id=app;Password=hidden',
      'Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.signaturevalue123',
      'Error at /app/src/Repository.cs:44'
    ]) {
      expect(textoUsuarioSeguro(detail)).toBeNull();
    }
  });

  it('rechaza identificadores de pruebas, referencias internas y comandos operativos', () => {
    for (const detail of [
      'Falló UAT_N5_PUBLISH_017 durante el procesamiento.',
      'No se pudo guardar DB #170.',
      'No se pudo publicar la versión ID #170.',
      'Error de hash: sha256=0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef',
      'El recurso 01234567-89ab-cdef-0123-456789abcdef produjo un error.',
      'GET /api/auth/usuarios/paginado devolvió 500.',
      'SELECT * FROM RL_USUARIOS WHERE USR_ID = 1',
      'INSERT INTO RL_USUARIOS (USR_ID) VALUES (1)'
    ]) {
      expect(textoUsuarioSeguro(detail)).toBeNull();
    }
  });

  it('prioriza mensajes públicos y usa un texto contextual si el servidor devuelve diagnóstico técnico', () => {
    expect(mensajeErrorHttpUsuario(
      new HttpErrorResponse({ status: 409, error: { detail: 'La versión cambió. Actualice la consulta.' } }),
      'No se pudo guardar la versión.'
    )).toBe('La versión cambió. Actualice la consulta.');
    expect(mensajeErrorHttpUsuario(
      new HttpErrorResponse({ status: 500, error: { detail: 'System.InvalidOperationException at SQL repository' } }),
      'No se pudo guardar la versión.'
    )).toBe('No se pudo guardar la versión.');
  });

  it('sanitiza cuerpos HTTP de texto plano sin descartar mensajes públicos', () => {
    expect(mensajeErrorHttpUsuario(
      new HttpErrorResponse({ status: 409, error: 'La versión cambió. Actualice la consulta.' }),
      'No se pudo guardar la versión.'
    )).toBe('La versión cambió. Actualice la consulta.');
    expect(mensajeErrorHttpUsuario(
      new HttpErrorResponse({ status: 500, error: 'ORA-00942: table or view does not exist' }),
      'No se pudo guardar la versión.'
    )).toBe('No se pudo guardar la versión.');
  });

  it('conserva solo tipo y estado en el diagnóstico técnico, sin mensaje ni payload', () => {
    const error = new HttpErrorResponse({
      status: 500,
      error: { detail: 'ORA-00942 C:\\app\\Repository.cs token=secret' }
    });

    expect(resumenErrorTecnico(error)).toEqual({ tipo: 'HttpErrorResponse', estadoHttp: 500 });
    expect(resumenErrorTecnico(new Error('C:\\app\\Repository.cs token=secret'))).toEqual({ tipo: 'Error' });
  });
});
