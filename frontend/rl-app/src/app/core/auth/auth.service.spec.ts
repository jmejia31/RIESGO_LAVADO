import { provideHttpClient } from '@angular/common/http';
import { HTTP_ERROR_SCOPE } from '../http/http-error-scope';
import { signal, WritableSignal } from '@angular/core';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { ConfiguracionService } from '../configuration/configuracion.service';
import { AuthService } from './auth.service';
import { LoginResponse } from './auth.models';
import { SessionScopeService } from './session-scope.service';

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;
  let router: { navigate: ReturnType<typeof vi.fn> };
  let configSistema: WritableSignal<{ timeoutSesion: number }>;
  const now = new Date('2026-08-24T16:00:00.000Z');

  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(now);
    localStorage.clear();
    router = { navigate: vi.fn() };
    configSistema = signal({ timeoutSesion: 30 });
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: router },
        { provide: ConfiguracionService, useValue: { configSistema } }
      ]
    });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    service.cerrarSesionLocal();
    http.verify();
    localStorage.clear();
    vi.clearAllTimers();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('inicia sesión, almacena tokens y decodifica claims funcionales', () => {
    const response = crearLoginResponse('access-token-1', 'refresh-token-1');

    service.login({ email: 'ana@ihss.hn', password: 'ClaveSegura123!' }).subscribe();
    const request = http.expectOne('http://localhost:5043/api/auth/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ email: 'ana@ihss.hn', password: 'ClaveSegura123!' });
    request.flush({ success: true, datos: response });

    expect(localStorage.getItem('access_token')).toBe(response.accessToken);
    expect(localStorage.getItem('refresh_token')).toBeNull();
    expect(service.usuario()?.id).toBe(27);
    expect(service.usuario()?.modulosIds).toEqual([2, 5, 9]);
    expect(service.requiereCambioPassword()).toBe(true);
    expect(service.tieneRol(['administrador'])).toBe(true);
  });

  it('no equipara ADMIN al rol canónico ADMINISTRADOR', () => {
    const response = crearLoginResponse('access-admin-alias', 'refresh-admin-alias', undefined, 'ADMIN');

    service.login({ email: 'ana@ihss.hn', password: 'ClaveSegura123!' }).subscribe();
    http.expectOne('http://localhost:5043/api/auth/login').flush({ success: true, datos: response });

    expect(service.tieneRol(['ADMINISTRADOR'])).toBe(false);
  });

  it('mantiene la sesión cuando existe actividad antes de completar 30 minutos de inactividad', () => {
    iniciarSesionActiva();

    vi.advanceTimersByTime(29 * 60 * 1000);
    window.dispatchEvent(new Event('keydown'));
    vi.advanceTimersByTime(29 * 60 * 1000);

    expect(router.navigate).not.toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
    http.expectNone('http://localhost:5043/api/auth/logout');

    vi.advanceTimersByTime(60 * 1000);
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    logout.flush({ success: true });
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('cuenta el desplazamiento dentro de un panel interno como actividad del usuario', () => {
    iniciarSesionActiva();
    const panel = document.createElement('div');
    document.body.appendChild(panel);

    vi.advanceTimersByTime(29 * 60 * 1000);
    // Element scroll events are non-bubbling, as they are for nested app panels.
    panel.dispatchEvent(new Event('scroll'));
    vi.advanceTimersByTime(29 * 60 * 1000);

    expect(router.navigate).not.toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
    http.expectNone('http://localhost:5043/api/auth/logout');

    vi.advanceTimersByTime(60 * 1000);
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    logout.flush({ success: true });
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
    panel.remove();
  });

  it('cierra la sesión exactamente por inactividad cuando transcurren 30 minutos sin acciones', () => {
    iniciarSesionActiva();

    vi.advanceTimersByTime(30 * 60 * 1000);

    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    expect(logout.request.body).toBeNull();
    logout.flush({ success: true });
    expect(service.getAccessToken()).toBeNull();
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('renueva proactivamente el JWT mientras la sesión continúa activa', () => {
    const expiraEn10Min = new Date(now.getTime() + 10 * 60 * 1000).toISOString();
    iniciarSesionActiva(expiraEn10Min);

    vi.advanceTimersByTime(5 * 60 * 1000);

    const refresh = http.expectOne('http://localhost:5043/api/auth/refresh');
    expect(refresh.request.body).toBeNull();
    const renovada = crearLoginResponse('access-renovado', 'refresh-renovado');
    refresh.flush({ success: true, datos: renovada });

    expect(service.getAccessToken()).toBe(renovada.accessToken);
    expect(localStorage.getItem('refresh_token')).toBeNull();
  });

  it('una renovación automática no reinicia el reloj de inactividad del usuario', () => {
    const expiraEn10Min = new Date(now.getTime() + 10 * 60 * 1000).toISOString();
    iniciarSesionActiva(expiraEn10Min);

    vi.advanceTimersByTime(5 * 60 * 1000);
    const refresh = http.expectOne('http://localhost:5043/api/auth/refresh');
    refresh.flush({ success: true, datos: crearLoginResponse('access-renovado', 'refresh-renovado') });

    vi.advanceTimersByTime(25 * 60 * 1000);
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    expect(logout.request.body).toBeNull();
    logout.flush({ success: true });

    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('comparte una sola petición cuando varias operaciones solicitan refresh simultáneamente', () => {
    const response = crearLoginResponse('access-token-2', 'refresh-token-2');
    const resultado1 = vi.fn();
    const resultado2 = vi.fn();

    service.refreshToken().subscribe(resultado1);
    service.refreshToken().subscribe(resultado2);

    const requests = http.match('http://localhost:5043/api/auth/refresh');
    expect(requests).toHaveLength(1);
    expect(requests[0].request.body).toBeNull();
    requests[0].flush({ success: true, datos: response });

    expect(resultado1).toHaveBeenCalledOnce();
    expect(resultado2).toHaveBeenCalledOnce();
    expect(localStorage.getItem('refresh_token')).toBeNull();
  });

  it('conserva la sesión activa cuando el refresh falla por red o servidor', () => {
    iniciarSesionActiva();
    const error = vi.fn();

    service.refreshToken().subscribe({ error });
    const refresh = http.expectOne('http://localhost:5043/api/auth/refresh');
    refresh.flush(
      { success: false, mensaje: 'Servicio temporalmente no disponible' },
      { status: 503, statusText: 'Service Unavailable' }
    );

    expect(error).toHaveBeenCalledOnce();
    expect(service.estaLogueado()).toBe(true);
    expect(service.getAccessToken()).not.toBeNull();
    expect(localStorage.getItem('refresh_token')).toBeNull();
    expect(router.navigate).not.toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('cierra la sesión cuando backend rechaza definitivamente el refresh token', () => {
    iniciarSesionActiva();
    const error = vi.fn();

    service.refreshToken().subscribe({ error });
    const refresh = http.expectOne('http://localhost:5043/api/auth/refresh');
    refresh.flush(
      { success: false, mensaje: 'Refresh token inválido o expirado' },
      { status: 401, statusText: 'Unauthorized' }
    );

    vi.advanceTimersByTime(250);
    const retry = http.expectOne('http://localhost:5043/api/auth/refresh');
    retry.flush(
      { success: false, mensaje: 'Refresh rechazado' },
      { status: 401, statusText: 'Unauthorized' }
    );

    expect(error).toHaveBeenCalledOnce();
    expect(service.estaLogueado()).toBe(false);
    expect(service.getAccessToken()).toBeNull();
    expect(localStorage.getItem('refresh_token')).toBeNull();
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'renovacion-rechazada' } });
  });

  it('rechaza la renovación cuando no existe refresh token', () => {
    const error = vi.fn();
    service.refreshToken().subscribe({ error });

    const request = http.expectOne('http://localhost:5043/api/auth/refresh');
    expect(request.request.body).toBeNull();
    expect(request.request.withCredentials).toBe(true);
    request.flush({ success: false, mensaje: 'Refresh rechazado' }, { status: 401, statusText: 'Unauthorized' });

    vi.advanceTimersByTime(250);
    const retry = http.expectOne('http://localhost:5043/api/auth/refresh');
    retry.flush({ success: false, mensaje: 'Refresh rechazado' }, { status: 401, statusText: 'Unauthorized' });

    expect(error).toHaveBeenCalledOnce();
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'renovacion-rechazada' } });
  });

  it('distingue el cierre iniciado en otra pestaña del timeout por inactividad', () => {
    iniciarSesionActiva();
    window.dispatchEvent(new StorageEvent('storage', { key: 'access_token', newValue: null }));

    expect(service.estaLogueado()).toBe(false);
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'sesion-cerrada' } });
    expect(router.navigate).not.toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('renueva y reemplaza la sesión local', () => {
    const response = crearLoginResponse('access-token-2', 'refresh-token-2');

    service.refreshToken().subscribe();
    const request = http.expectOne('http://localhost:5043/api/auth/refresh');
    expect(request.request.body).toBeNull();
    request.flush({ success: true, datos: response });

    expect(service.getAccessToken()).toBe(response.accessToken);
    expect(localStorage.getItem('refresh_token')).toBeNull();
  });

  it('envía los contratos de recuperación y cambio de contraseña', () => {
    service.recuperarPassword('ana@ihss.hn').subscribe();
    const recuperar = http.expectOne('http://localhost:5043/api/auth/recuperar-password');
    expect(recuperar.request.method).toBe('POST');
    expect(recuperar.request.body).toEqual({ email: 'ana@ihss.hn' });
    recuperar.flush({ success: true, mensaje: 'Enviado' });

    service.cambiarPassword('Actual123!', 'Nueva123!').subscribe();
    const cambiar = http.expectOne('http://localhost:5043/api/auth/password');
    expect(cambiar.request.method).toBe('PUT');
    expect(cambiar.request.body).toEqual({ passwordActual: 'Actual123!', nuevoPassword: 'Nueva123!' });
    cambiar.flush({ success: true, mensaje: 'Actualizada' });
  });

  it('recupera antiforgery una sola vez durante logout y conserva el cierre local', () => {
    iniciarSesionActiva();

    service.logout();
    const initial = http.expectOne('http://localhost:5043/api/auth/logout');
    expect(service.getAccessToken()).toBeNull();
    initial.flush({}, { status: 400, statusText: 'Bad Request' });

    const antiforgery = http.expectOne('http://localhost:5043/api/auth/antiforgery');
    expect(antiforgery.request.withCredentials).toBe(true);
    antiforgery.flush({ success: true });

    const retry = http.expectOne('http://localhost:5043/api/auth/logout');
    retry.flush({ success: true, revocadaEnServidor: true });

    expect(router.navigate).toHaveBeenCalledWith(['/login'], undefined);
    http.expectNone('http://localhost:5043/api/auth/logout');
  });

  it('espera una rotación refresh en vuelo antes de enviar logout', () => {
    iniciarSesionActiva();
    service.refreshToken().subscribe();
    const refresh = http.expectOne('http://localhost:5043/api/auth/refresh');

    service.logout();
    http.expectNone('http://localhost:5043/api/auth/logout');
    expect(service.getAccessToken()).toBeNull();

    refresh.flush({ success: true, datos: crearLoginResponse('access-rotado', 'refresh-rotado') });
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    logout.flush({ success: true, revocadaEnServidor: true });

    expect(router.navigate).toHaveBeenCalledWith(['/login'], undefined);
    expect(service.getAccessToken()).toBeNull();
  });

  it('serializa un login nuevo hasta que termina la revocación del logout', () => {
    iniciarSesionActiva();
    service.logout();
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');

    const nuevoLogin = vi.fn();
    service.login({ email: 'javier.qa@ihss.hn', password: 'NuevaClave123!' }).subscribe(nuevoLogin);
    http.expectNone('http://localhost:5043/api/auth/login');

    logout.flush({ success: true, revocadaEnServidor: true });
    const login = http.expectOne('http://localhost:5043/api/auth/login');
    const nuevaSesion = crearLoginResponse('access-nueva-identidad', 'refresh-nueva-identidad');
    login.flush({ success: true, datos: nuevaSesion });

    expect(nuevoLogin).toHaveBeenCalledOnce();
    expect(service.getAccessToken()).toBe(nuevaSesion.accessToken);
    expect(service.ultimoCierreSesion()).toBe('revocada');
  });

  it('reconcilia en el servidor un cierre huérfano antes de permitir un nuevo login', () => {
    const staleAt = Date.now() - SessionScopeService.CLOSE_LEASE_MS - 1;
    localStorage.setItem('rl_session_close_state', JSON.stringify({
      id: 'cierre-interrumpido-por-recarga',
      owner: 'pestana-anterior',
      status: 'closing',
      startedAt: staleAt,
      heartbeatAt: staleAt
    }));

    const resultado = vi.fn();
    service.login({ email: 'javier.qa@ihss.hn', password: 'NuevaClave123!' }).subscribe(resultado);
    vi.advanceTimersByTime(1);

    const reconciliation = http.expectOne('http://localhost:5043/api/auth/logout');
    reconciliation.flush({ success: true, revocadaEnServidor: true });

    const login = http.expectOne('http://localhost:5043/api/auth/login');
    const nuevaSesion = crearLoginResponse('access-despues-de-recarga', 'refresh-despues-de-recarga');
    login.flush({ success: true, datos: nuevaSesion });

    expect(resultado).toHaveBeenCalledOnce();
    expect(service.getAccessToken()).toBe(nuevaSesion.accessToken);
  });

  it('descarta una respuesta de login cuyo alcance fue invalidado por otra pestaña', () => {
    service.login({ email: 'ana@ihss.hn', password: 'ClaveSegura123!' }).subscribe();
    const login = http.expectOne('http://localhost:5043/api/auth/login');
    TestBed.inject(SessionScopeService).advance();

    login.flush({ success: true, datos: crearLoginResponse('access-obsoleto-otra-pestana', 'refresh-obsoleto-otra-pestana') });

    expect(service.getAccessToken()).toBeNull();
    expect(localStorage.getItem('access_token')).toBeNull();
  });

  it('descarta una respuesta de refresh cuyo alcance fue invalidado por otra pestaña', () => {
    iniciarSesionActiva();
    const accessBeforeRefresh = service.getAccessToken();
    service.refreshToken().subscribe();
    const refresh = http.expectOne('http://localhost:5043/api/auth/refresh');
    TestBed.inject(SessionScopeService).beginClose();

    refresh.flush({ success: true, datos: crearLoginResponse('access-obsoleto-refresh', 'refresh-obsoleto-refresh') });

    expect(service.getAccessToken()).toBe(accessBeforeRefresh);
  });

  it('ignora la respuesta de un login que estaba en vuelo cuando comenzó logout', () => {
    const login = service.login({ email: 'ana@ihss.hn', password: 'ClaveSegura123!' });
    const resultado = vi.fn();
    login.subscribe(resultado);
    const loginRequest = http.expectOne('http://localhost:5043/api/auth/login');

    service.logout();
    http.expectNone('http://localhost:5043/api/auth/logout');
    loginRequest.flush({ success: true, datos: crearLoginResponse('access-obsoleto', 'refresh-obsoleto') });

    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    logout.flush({ success: true, revocadaEnServidor: true });

    expect(resultado).toHaveBeenCalledOnce();
    expect(service.getAccessToken()).toBeNull();
  });

  it('libera el login tras un fallo de conectividad y conserva el cierre local', () => {
    iniciarSesionActiva();
    service.logout();
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    const nuevoLogin = vi.fn();
    service.login({ email: 'javier.qa@ihss.hn', password: 'NuevaClave123!' }).subscribe(nuevoLogin);

    logout.flush({ success: false }, { status: 503, statusText: 'Service Unavailable' });
    const reconciliation = http.expectOne('http://localhost:5043/api/auth/logout');
    reconciliation.flush({ success: false }, { status: 503, statusText: 'Service Unavailable' });
    const login = http.expectOne('http://localhost:5043/api/auth/login');
    const sesionPosterior = crearLoginResponse('access-despues-de-fallo', 'refresh-despues-de-fallo');
    login.flush({ success: true, datos: sesionPosterior });

    expect(nuevoLogin).toHaveBeenCalledOnce();
    expect(service.getAccessToken()).toBe(sesionPosterior.accessToken);
    expect(service.ultimoCierreSesion()).toBe('local-only');
  });

  it('recovers an antiforgery request token without logging out an active session', () => {
    iniciarSesionActiva();
    const error = vi.fn();

    service.refreshToken().subscribe({ error });
    const initial = http.expectOne('http://localhost:5043/api/auth/refresh');
    initial.flush({ success: false }, { status: 400, statusText: 'Bad Request' });

    const antiforgery = http.expectOne('http://localhost:5043/api/auth/antiforgery');
    expect(antiforgery.request.withCredentials).toBe(true);
    antiforgery.flush({ success: true });

    const retry = http.expectOne('http://localhost:5043/api/auth/refresh');
    retry.flush({ success: true, datos: crearLoginResponse('access-recuperado', 'refresh-recuperado') });

    expect(error).not.toHaveBeenCalled();
    expect(service.estaLogueado()).toBe(true);
    expect(router.navigate).not.toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('retries one concurrent rotation before logging out the session', () => {
    iniciarSesionActiva();
    const error = vi.fn();

    service.refreshToken().subscribe({ error });
    const initial = http.expectOne('http://localhost:5043/api/auth/refresh');
    initial.flush({ success: false }, { status: 401, statusText: 'Unauthorized' });

    vi.advanceTimersByTime(250);
    const retry = http.expectOne('http://localhost:5043/api/auth/refresh');
    retry.flush({ success: true, datos: crearLoginResponse('access-otra-pestana', 'refresh-otra-pestana') });

    expect(error).not.toHaveBeenCalled();
    expect(service.estaLogueado()).toBe(true);
    expect(router.navigate).not.toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('applies a changed inactivity timeout without requiring another user event', () => {
    iniciarSesionActiva();

    vi.advanceTimersByTime(29 * 60 * 1000);
    configSistema.set({ timeoutSesion: 50 });
    TestBed.flushEffects();

    vi.advanceTimersByTime(20 * 60 * 1000);
    expect(router.navigate).not.toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });

    vi.advanceTimersByTime(1 * 60 * 1000);
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    logout.flush({ success: true });
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('no reanima la sesión al mover el ratón después de 31 minutos de suspensión', () => {
    iniciarSesionActiva();
    vi.setSystemTime(new Date(now.getTime() + 31 * 60 * 1000));
    window.dispatchEvent(new Event('mousemove'));
    const logout = http.expectOne('http://localhost:5043/api/auth/logout');
    expect(logout.request.context.get(HTTP_ERROR_SCOPE)).toBe('local');
    logout.flush({ success: true });
    expect(service.getAccessToken()).toBeNull();
    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { razon: 'expirada' } });
  });

  it('rechaza token antes de un temporizador pausado por el navegador', () => {
    iniciarSesionActiva();
    vi.setSystemTime(new Date(now.getTime() + 30 * 60 * 1000));
    expect(service.getAccessToken()).toBeNull();
    http.expectOne('http://localhost:5043/api/auth/logout').flush({ success: true });
  });

  it('trata localmente el 400 recuperable de antiforgery', () => {
    iniciarSesionActiva();
    service.refreshToken().subscribe();
    const refresh = http.expectOne('http://localhost:5043/api/auth/refresh');
    expect(refresh.request.context.get(HTTP_ERROR_SCOPE)).toBe('local');
    refresh.flush({}, { status: 400, statusText: 'Bad Request' });
    const anti = http.expectOne('http://localhost:5043/api/auth/antiforgery');
    expect(anti.request.context.get(HTTP_ERROR_SCOPE)).toBe('local');
    anti.flush({ success: true });
    const retry = http.expectOne('http://localhost:5043/api/auth/refresh');
    expect(retry.request.context.get(HTTP_ERROR_SCOPE)).toBe('local');
    retry.flush({ success: true, datos: crearLoginResponse('recuperado', 'rotado') });
  });

  it('reconcilia rol ANALISTA->SUPERVISOR y módulos vigentes en F5 sin reiniciar reloj de inactividad', () => {
    const initialToken = crearLoginResponse('viejo', 'r0', '2099-12-31T23:59:59Z', 'ANALISTA', '2').accessToken;
    const savedActivity = now.getTime() - 10 * 60 * 1000;
    localStorage.setItem('access_token', initialToken);
    localStorage.setItem('rl_session_last_activity_at', String(savedActivity));
    document.cookie = 'XSRF-TOKEN=csrf-f5-test; Path=/';

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: router },
        { provide: ConfiguracionService, useValue: { configSistema } }
      ]
    });
    const reloaded = TestBed.inject(AuthService);
    const reloadedHttp = TestBed.inject(HttpTestingController);

    expect(reloaded.rol()).toBe('ANALISTA');
    expect(reloaded.requiereReconciliacionInicial()).toBe(true);

    const results: boolean[] = [];
    reloaded.reconciliarSesionInicial().subscribe(v => results.push(v));
    reloaded.reconciliarSesionInicial().subscribe(v => results.push(v));

    const refresh = reloadedHttp.expectOne('http://localhost:5043/api/auth/refresh');
    refresh.flush({
      success: true,
      datos: crearLoginResponse('nuevo', 'r1', '2099-12-31T23:59:59Z', 'SUPERVISOR', '2,10')
    });

    expect(results).toEqual([true, true]);
    expect(reloaded.rol()).toBe('SUPERVISOR');
    expect(reloaded.usuario()?.modulosIds).toEqual([2, 10]);
    expect(reloaded.requiereReconciliacionInicial()).toBe(false);
    expect(localStorage.getItem('rl_session_last_activity_at')).toBe(String(savedActivity));
    reloadedHttp.verify();
    document.cookie = 'XSRF-TOKEN=; Max-Age=0; Path=/';
  });

  it('conserva sesión ante fallo transitorio 503 en F5 sin entrar en ciclo infinito', () => {
    const initialToken = crearLoginResponse('viejo', 'r0', '2099-12-31T23:59:59Z', 'ANALISTA', '2').accessToken;
    localStorage.setItem('access_token', initialToken);
    localStorage.setItem('rl_session_last_activity_at', String(now.getTime()));
    document.cookie = 'XSRF-TOKEN=csrf-f5-503; Path=/';

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: router },
        { provide: ConfiguracionService, useValue: { configSistema } }
      ]
    });
    const reloaded = TestBed.inject(AuthService);
    const reloadedHttp = TestBed.inject(HttpTestingController);

    let result: boolean | undefined;
    reloaded.reconciliarSesionInicial().subscribe(v => result = v);
    reloadedHttp.expectOne('http://localhost:5043/api/auth/refresh').flush({}, { status: 503, statusText: 'Service Unavailable' });

    expect(result).toBe(true);
    expect(reloaded.estaLogueado()).toBe(true);
    expect(reloaded.requiereReconciliacionInicial()).toBe(false);
    reloadedHttp.verify();
    document.cookie = 'XSRF-TOKEN=; Max-Age=0; Path=/';
  });

  it('sincroniza rol y módulos entre pestañas por evento storage sin reiniciar actividad', () => {
    iniciarSesionActiva();
    const savedActivity = localStorage.getItem('rl_session_last_activity_at');
    const updated = crearLoginResponse('otra-pestana', 'r2', '2099-12-31T23:59:59Z', 'SUPERVISOR', '2,10');
    window.dispatchEvent(new StorageEvent('storage', { key: 'access_token', newValue: updated.accessToken }));

    expect(service.rol()).toBe('SUPERVISOR');
    expect(service.usuario()?.modulosIds).toEqual([2, 10]);
    expect(localStorage.getItem('rl_session_last_activity_at')).toBe(savedActivity);
  });

  function iniciarSesionActiva(expiresAt = '2099-12-31T23:59:59Z') {
    const response = crearLoginResponse('access-activo', 'refresh-token-activo', expiresAt);
    service.login({ email: 'ana@ihss.hn', password: 'ClaveSegura123!' }).subscribe();
    const request = http.expectOne('http://localhost:5043/api/auth/login');
    request.flush({ success: true, datos: response });
  }

  function crearLoginResponse(
    accessLabel: string,
    _refreshToken: string,
    expiresAt = '2099-12-31T23:59:59Z',
    role = 'ADMINISTRADOR',
    modulos = '2,5,invalido,9'
  ): LoginResponse {
    const payload = {
      nameid: '27',
      uid: 'uid-seguro',
      email: 'ana@ihss.hn',
      given_name: 'Ana',
      family_name: 'Pérez',
      role,
      rol_id: '1',
      es_dom: '0',
      modulos,
      debe_cambiar_pass: '1',
      exp: Math.floor(Date.parse(expiresAt) / 1000),
      etiqueta: accessLabel
    };
    const encode = (value: object) => btoa(unescape(encodeURIComponent(JSON.stringify(value))))
      .replace(/=/g, '').replace(/\+/g, '-').replace(/\//g, '_');
    const accessToken = `${encode({ alg: 'HS256', typ: 'JWT' })}.${encode(payload)}.firma`;
    return {
      accessToken,
      expiresAt,
      usuario: {} as LoginResponse['usuario']
    };
  }
});
