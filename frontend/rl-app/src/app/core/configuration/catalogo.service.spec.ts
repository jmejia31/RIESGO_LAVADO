import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HTTP_ERROR_SCOPE } from '../http/http-error-scope';
import { CatalogoService } from './catalogo.service';
import { SessionScopeService } from '../auth/session-scope.service';

describe('CatalogoService matrices', () => {
  let service: CatalogoService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CatalogoService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('loads versioned matrix catalogs with inactive option', () => {
    let result: unknown;
    service.matrices(true).subscribe(value => result = value);
    const request = http.expectOne(request => request.url.endsWith('/catalogos/matrices'));
    expect(request.request.params.get('incluirInactivos')).toBe('true');
    request.flush([{ id: 1, codigo: 'CAT_TEST', nombre: 'Test', activo: true, elementos: [] }]);
    expect(result).toEqual([{ id: 1, codigo: 'CAT_TEST', nombre: 'Test', activo: true, elementos: [] }]);
  });

  it('creates a catalog element through the backend contract', () => {
    service.crearElemento(7, 'A', 'Activo', 1).subscribe();
    const request = http.expectOne('http://localhost:5043/api/catalogos/matrices/7/elementos');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ codigo: 'A', valor: 'Activo', orden: 1 });
    request.flush(12);
  });

  it('marks a component-confirmed catalog mutation for the global confirmation interceptor', () => {
    service.crearVersionMatriz(7, {
      title: 'Crear versión',
      message: 'Se creará un borrador.',
      confirmLabel: 'Continuar',
      icon: 'question'
    }).subscribe();
    const request = http.expectOne('http://localhost:5043/api/catalogos/matrices/7/versiones');
    expect(request.request.headers.get('X-RL-Confirmado')).toBe('1');
    expect(request.request.headers.get('X-RL-Confirmacion-Titulo')).toBe('Crear versión');
    expect(request.request.headers.get('X-RL-Confirmacion-Texto')).toBe('Se creará un borrador.');
    expect(request.request.headers.get('X-RL-Confirmacion-Boton')).toBe('Continuar');
    expect(request.request.headers.get('X-RL-Confirmacion-Icono')).toBe('question');
    request.flush(8);
  });

  it('uses distinct governed endpoints for draft deletion and reversible activation', () => {
    const confirmation = { title: 'Confirmar', message: 'Confirmar operación', confirmLabel: 'Continuar', icon: 'warning' as const };
    service.eliminarBorradorMatriz(21, 'Eliminar', confirmation).subscribe();
    const deletion = http.expectOne('http://localhost:5043/api/catalogos/matrices/21/eliminar-borrador');
    expect(deletion.request.method).toBe('POST');
    expect(deletion.request.body).toEqual({ comentario: 'Eliminar' });
    expect(deletion.request.headers.get('X-RL-Confirmado')).toBe('1');
    deletion.flush(true);

    service.desactivarMatriz(21, 'Desactivar', confirmation).subscribe();
    const deactivate = http.expectOne('http://localhost:5043/api/catalogos/matrices/21/desactivar');
    expect(deactivate.request.body).toEqual({ comentario: 'Desactivar' });
    deactivate.flush(true);

    service.activarMatriz(21, 'Activar', confirmation).subscribe();
    const activate = http.expectOne('http://localhost:5043/api/catalogos/matrices/21/activar');
    expect(activate.request.body).toEqual({ comentario: 'Activar' });
    activate.flush(true);
  });

  it('returns a catalog in review to draft using its exact identity and revision token', () => {
    const confirmation = { title: 'Devolver catálogo a borrador', message: 'Corregir', confirmLabel: 'Devolver a borrador', icon: 'question' as const };
    service.devolverBorradorMatriz(21, 'Corregir catálogo', confirmation, 2, 'c'.repeat(64)).subscribe();
    const request = http.expectOne('http://localhost:5043/api/catalogos/matrices/21/devolver-borrador');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ comentario: 'Corregir catálogo', version: 2, revisionToken: 'c'.repeat(64) });
    expect(request.request.headers.get('X-RL-Confirmado')).toBe('1');
    request.flush(true);
  });

  it('sends the authoritative catalog revision token for guarded mutations', () => {
    const confirmation = { title: 'Confirmar', message: 'Confirmar operación', confirmLabel: 'Continuar', icon: 'warning' as const };
    service.eliminarBorradorMatriz(21, 'Eliminar', confirmation, 3, 'a'.repeat(64)).subscribe();
    const deletion = http.expectOne('http://localhost:5043/api/catalogos/matrices/21/eliminar-borrador');
    expect(deletion.request.body).toEqual({ comentario: 'Eliminar', version: 3, revisionToken: 'a'.repeat(64) });
    deletion.flush(true);

    service.desactivarMatriz(21, 'Desactivar', confirmation, 3, 'b'.repeat(64)).subscribe();
    const deactivate = http.expectOne('http://localhost:5043/api/catalogos/matrices/21/desactivar');
    expect(deactivate.request.body).toEqual({ comentario: 'Desactivar', version: 3, revisionToken: 'b'.repeat(64) });
    deactivate.flush(true);
  });

  it('preserves global module lookup by default and accepts a local consumer scope', () => {
    service.modulos().subscribe();
    const globalRequest = http.expectOne('http://localhost:5043/api/catalogos/modulos');
    expect(globalRequest.request.context.get(HTTP_ERROR_SCOPE)).toBe('global');
    globalRequest.flush({ success: true, datos: [] });

    service.modulos('local').subscribe();
    const localRequest = http.expectOne('http://localhost:5043/api/catalogos/modulos');
    expect(localRequest.request.context.get(HTTP_ERROR_SCOPE)).toBe('local');
    localRequest.flush({ success: true, datos: [] });
  });

  it('deduplicates concurrent catalog reads per resource and error scope', () => {
    service.roles().subscribe();
    service.roles().subscribe();
    const roleRequests = http.match('http://localhost:5043/api/catalogos/roles');
    expect(roleRequests).toHaveLength(1);
    roleRequests[0].flush({ success: true, datos: [] });

    service.dominios().subscribe();
    service.dominios().subscribe();
    const domainRequests = http.match('http://localhost:5043/api/catalogos/dominios');
    expect(domainRequests).toHaveLength(1);
    domainRequests[0].flush({ success: true, datos: [] });

    service.modulos('global').subscribe();
    service.modulos('global').subscribe();
    service.modulos('local').subscribe();
    const moduleRequests = http.match('http://localhost:5043/api/catalogos/modulos');
    expect(moduleRequests).toHaveLength(2);
    moduleRequests.forEach(request => request.flush({ success: true, datos: [] }));
  });

  it('does not deliver an old roles response after the session scope changes', () => {
    let oldResult: unknown;
    service.roles().subscribe(value => oldResult = value);
    const oldRequest = http.expectOne('http://localhost:5043/api/catalogos/roles');

    TestBed.inject(SessionScopeService).advance();
    oldRequest.flush({ success: true, datos: [{ id: 1, nombre: 'Rol antiguo' }] });
    expect(oldResult).toBeUndefined();

    let currentResult: unknown;
    service.roles().subscribe(value => currentResult = value);
    const currentRequest = http.expectOne('http://localhost:5043/api/catalogos/roles');
    currentRequest.flush({ success: true, datos: [{ id: 2, nombre: 'Rol actual' }] });
    expect(currentResult).toEqual([{ id: 2, nombre: 'Rol actual' }]);
  });
});
