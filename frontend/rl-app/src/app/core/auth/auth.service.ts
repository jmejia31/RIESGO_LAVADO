import { Injectable, signal, computed, effect } from '@angular/core';
import { resumenErrorTecnico } from '../../shared/notification/user-message.util';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Router }      from '@angular/router';
import { Observable, ReplaySubject, tap, catchError, EMPTY, of, throwError, finalize, shareReplay, switchMap, timer, defer, forkJoin, take, timeout, firstValueFrom, from, map } from 'rxjs';
import { LoginRequest, LoginResponse, UsuarioInfo } from './auth.models';
import { environment } from '../../../environments/environment';
import { jwtDecode }   from 'jwt-decode';
import { ConfiguracionService } from '../configuration/configuracion.service';
import { createHttpErrorScopeContext } from '../http/http-error-scope';
import { CONFIRMACION_CAMBIOS_HEADER } from '../interceptors/confirmacion-cambios.interceptor';
import { SessionCloseState, SessionScopeService } from './session-scope.service';

type RefreshResponse = { success: boolean; datos: LoginResponse };
type LogoutResponse = { success: boolean; revocadaEnServidor: boolean; mensaje?: string };
type LogoutOutcome = 'revocada' | 'sin-sesion-servidor' | 'local-only';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly API = `${environment.apiUrl}/auth`;
  private readonly DEFAULT_INACTIVITY_MINUTES = 30;
  private readonly ACTIVIDAD_KEY = 'rl_session_last_activity_at';
  private readonly REFRESH_MARGIN_MS = 5 * 60 * 1000;
  private readonly MAX_REFRESH_TIMER_MS = 60 * 60 * 1000;
  private readonly REFRESH_RETRY_MS = 30 * 1000;
  private readonly REFRESH_RACE_RETRY_MS = 250;
  private readonly CLOSE_RECONCILIATION_TIMEOUT_MS = 5_000;
  private readonly SHARED_COOKIE_REQUEST_TIMEOUT_MS = 30_000;

  // Inactividad y renovación son relojes independientes: renovar un JWT nunca cuenta como actividad humana.
  private inactivityTimer: ReturnType<typeof setTimeout> | null = null;
  private tokenRefreshTimer: ReturnType<typeof setTimeout> | null = null;
  private eventListeners: (() => void)[] = [];
  private monitoringActive = false;
  private lastActivityAt = 0;
  private nextRefreshAttemptAt = 0;
  private refreshRequest$: Observable<RefreshResponse> | null = null;
  private reconciliacionInicial$: Observable<boolean> | null = null;
  private necesitaReconciliacionInicial = false;
  private logoutInProgress = false;
  private sessionEpoch = 0;
  private logoutCompletion$: ReplaySubject<LogoutOutcome> | null = null;
  private loginInFlight = 0;
  private loginIdle$: ReplaySubject<void> | null = null;
  private _ultimoCierreSesion = signal<LogoutOutcome | null>(null);

  // Proceso de sesión local: conserva token y usuario decodificado para guards, menú y pantallas.
  private _usuario   = signal<UsuarioInfo | null>(this.obtenerUsuarioDeToken(localStorage.getItem('access_token')));
  private _token     = signal<string | null>(localStorage.getItem('access_token'));

  readonly usuario      = this._usuario.asReadonly();
  readonly estaLogueado = computed(() => !!this._token());
  readonly rol           = computed(() => this._usuario()?.rol ?? '');
  readonly ultimoCierreSesion = this._ultimoCierreSesion.asReadonly();

  constructor(
    private http: HttpClient,
    private router: Router,
    private configService: ConfiguracionService,
    private sessionScope: SessionScopeService
  ) {
    localStorage.removeItem('refresh_token');
    // Un JWT persistido sin registro de actividad válida no restaura automáticamente la sesión.
    if (this._token()) {
      const guardada = this.ultimaActividadPersistida();
      if (guardada === null || Date.now() - guardada >= this.obtenerTimeoutInactividadMs()) {
        this.limpiarSesion();
      } else {
        this.lastActivityAt = guardada;
        this.necesitaReconciliacionInicial = true;
      }
    }
    // El cambio del JWT por refresh no reinicia el reloj de inactividad.
    effect(() => {
      if (this.estaLogueado()) {
        this.iniciarMonitoreoInactividad();
      } else {
        this.detenerMonitoreoInactividad();
      }
    });

    // The system timeout can change while the session is active. Recalculate
    // the timer instead of silently retaining the previous value.
    effect(() => {
      this.configService.configSistema()?.timeoutSesion;
      if (this.monitoringActive && this.estaLogueado()) {
        this.programarCierrePorInactividad();
      }
    });
  }

  login(dto: LoginRequest) {
    // No se inicia una autenticación nueva mientras alguna pestaña todavía
    // está cerrando la sesión anterior. Así una respuesta tardía del logout
    // no puede borrar cookies de la identidad recién autenticada.
    return defer(() => this.sessionScope.waitForClose().pipe(
      switchMap(closeState => this.reconciliarCierreAbandonado(closeState)),
      switchMap(() => this.logoutInProgress && this.logoutCompletion$
        ? this.logoutCompletion$.pipe(take(1), switchMap(() => this.loginConCookieCompartida(dto)))
        : this.loginConCookieCompartida(dto))
    ));
  }

  private loginConCookieCompartida(dto: LoginRequest): Observable<{ success: boolean; datos: LoginResponse }> {
    return this.conCookieCompartida(() => this.sessionScope.hasActiveClose()
      ? throwError(() => new Error('La sesión está en proceso de cierre.'))
      : this.ejecutarLogin(dto));
  }

  private ejecutarLogin(dto: LoginRequest): Observable<{ success: boolean; datos: LoginResponse }> {
    this.sessionScope.markLoginStarted();
    const scope = this.sessionScope.current();
    const epoch = ++this.sessionEpoch;
    this.iniciarLoginEnVuelo();
    return this.http.post<{ success: boolean; datos: LoginResponse }>(
      `${this.API}/login`, dto,
      { withCredentials: true, context: createHttpErrorScopeContext('local') }).pipe(
      tap(res => {
        // Si el logout empezó mientras el login estaba en vuelo, la respuesta
        // solo se consume como transporte; jamás restaura esa sesión local.
        if (res.success && !this.logoutInProgress && epoch === this.sessionEpoch && this.sessionScope.isCurrent(scope)) {
          this.guardarSesion(res.datos, true);
        }
      }),
      finalize(() => this.finalizarLoginEnVuelo())
    );
  }

  recuperarPassword(email: string) {
    return this.http.post<{ success: boolean; mensaje: string }>(
      `${this.API}/recuperar-password`, { email }, {
        headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' },
        context: createHttpErrorScopeContext('local')
      }
    );
  }

  cambiarPassword(passwordActual: string, nuevoPassword: string) {
    return this.http.put<{ success: boolean; mensaje: string }>(
      `${this.API}/password`, { passwordActual, nuevoPassword }, {
        headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' },
        context: createHttpErrorScopeContext('local')
      }
    );
  }

  logout() {
    this.iniciarCierreSesion();
  }

  refreshToken(): Observable<RefreshResponse> {
    if (this.logoutInProgress) {
      return throwError(() => new Error('La sesión está en proceso de cierre.'));
    }
    if (this.sessionScope.hasActiveClose()) {
      return throwError(() => new Error('La sesión está en proceso de cierre en otra pestaña.'));
    }
    if (this.monitoringActive && this.verificarVencimientoInactividad()) {
      return throwError(() => new Error('Sesión expirada por inactividad.'));
    }
    // Single-flight: varios 401 o verificaciones simultáneas comparten una sola rotación de refresh token.
    if (this.refreshRequest$) {
      return this.refreshRequest$;
    }

    const epoch = this.sessionEpoch;
    const scope = this.sessionScope.current();

    const request$ = this.conCookieCompartida(() => {
      if (this.logoutInProgress || this.sessionScope.hasActiveClose() || !this.sessionScope.isCurrent(scope)) {
        return throwError(() => new Error('La sesión cambió antes de la renovación.'));
      }
      return this.ejecutarRefreshConRecuperacion(scope);
    }).pipe(
      tap(res => {
        // Evita que una respuesta tardía restaure una sesión que el usuario ya cerró o reemplazó.
        if (res.success && epoch === this.sessionEpoch && this.sessionScope.isCurrent(scope)) {
          this.nextRefreshAttemptAt = 0;
          this.guardarSesion(res.datos);
        }
      }),
      catchError((error: unknown) => {
        // Solo un rechazo explícito del refresh invalida la sesión. Un corte de red o un 5xx
        // no debe expulsar a un usuario que continúa activo; se conserva la sesión y se reintenta.
        if (this.esFalloDefinitivoRefresh(error) && epoch === this.sessionEpoch && this.sessionScope.isCurrent(scope)) {
          this.limpiarSesion();
          this.router.navigate(['/login'], { queryParams: { razon: 'renovacion-rechazada' } });
        }
        return throwError(() => error);
      }),
      finalize(() => {
        this.refreshRequest$ = null;
      }),
      shareReplay({ bufferSize: 1, refCount: true })
    );

    this.refreshRequest$ = request$;
    return request$;
  }

  requiereReconciliacionInicial(): boolean {
    return this.necesitaReconciliacionInicial && this.estaLogueado() && this.tieneCookieAntiforgery();
  }

  reconciliarSesionInicial(): Observable<boolean> {
    if (!this.estaLogueado()) {
      this.necesitaReconciliacionInicial = false;
      return of(false);
    }
    if (!this.necesitaReconciliacionInicial) {
      return of(true);
    }
    if (!this.tieneCookieAntiforgery()) {
      this.necesitaReconciliacionInicial = false;
      return of(true);
    }
    if (this.reconciliacionInicial$) {
      return this.reconciliacionInicial$;
    }

    const request$ = this.refreshToken().pipe(
      map(() => this.estaLogueado()),
      catchError(() => of(this.estaLogueado())),
      finalize(() => {
        this.necesitaReconciliacionInicial = false;
        this.reconciliacionInicial$ = null;
      }),
      shareReplay({ bufferSize: 1, refCount: true })
    );

    this.reconciliacionInicial$ = request$;
    return request$;
  }

  getAccessToken(): string | null {
    if (this.monitoringActive && this.verificarVencimientoInactividad()) return null;
    return this._token();
  }

  tieneRol(roles: string[]): boolean {
    const rolActual = this.rol();
    return roles.some(r => r.toUpperCase() === rolActual.toUpperCase());
  }

  requiereCambioPassword(): boolean {
    return this._usuario()?.debeCambiarPassword === true;
  }

  cerrarSesionLocal() {
    this.limpiarSesion();
  }

  private guardarSesion(datos: LoginResponse, esLoginHumano = false) {
    this.sessionEpoch++;
    this.necesitaReconciliacionInicial = false;
    if (esLoginHumano || this.ultimaActividadPersistida() === null) {
      this.lastActivityAt = Date.now();
      localStorage.setItem(this.ACTIVIDAD_KEY, String(this.lastActivityAt));
    }
    localStorage.setItem('access_token',  datos.accessToken);
    localStorage.setItem('token_expira',  datos.expiresAt);
    this._token.set(datos.accessToken);
    this._usuario.set(this.obtenerUsuarioDeToken(datos.accessToken));

    // El login inicia el control inmediatamente; un refresh solo recalcula su próximo vencimiento.
    if (this.monitoringActive) {
      this.programarRenovacionProactiva();
    } else {
      this.iniciarMonitoreoInactividad();
    }
  }

  private limpiarSesion() {
    this.sessionEpoch++;
    this.necesitaReconciliacionInicial = false;
    this.detenerMonitoreoInactividad();
    localStorage.removeItem('access_token');
    localStorage.removeItem('refresh_token');
    localStorage.removeItem('token_expira');
    localStorage.removeItem(this.ACTIVIDAD_KEY);
    this._token.set(null);
    this._usuario.set(null);
  }

  private tieneCookieAntiforgery(): boolean {
    return typeof document !== 'undefined' && Object.keys(this.xsrfHeaders()).length > 0;
  }

  private aplicarTokenSincronizado(token: string): void {
    if (this.logoutInProgress) return;
    const usuario = this.obtenerUsuarioDeToken(token);
    if (!usuario) return;
    this.necesitaReconciliacionInicial = false;
    this._token.set(token);
    this._usuario.set(usuario);
    if (this.monitoringActive) {
      this.programarRenovacionProactiva();
    }
  }

  private xsrfHeaders(): { [name: string]: string } {
    const token = document.cookie.split('; ')
      .find(item => item.startsWith('XSRF-TOKEN='))
      ?.split('=').slice(1).join('=');
    return token ? { 'X-XSRF-TOKEN': decodeURIComponent(token) } : {};
  }

  private ejecutarRefreshConRecuperacion(scope: number): Observable<RefreshResponse> {
    return this.http.post<RefreshResponse>(
      `${this.API}/refresh`, null, { withCredentials: true, headers: this.xsrfHeaders(), context: createHttpErrorScopeContext('local') }
    ).pipe(
      catchError((error: unknown) => {
        if (!(error instanceof HttpErrorResponse) || !this.sessionScope.isCurrent(scope)) {
          return throwError(() => error);
        }

        // A refresh 400 can mean an expired or desynchronized antiforgery
        // request token. Obtain a new pair and retry once; backend antiforgery
        // validation remains enabled.
        if (error.status === 400) {
          return this.http.get(`${this.API}/antiforgery`, { withCredentials: true, context: createHttpErrorScopeContext('local') }).pipe(
            switchMap(() => this.sessionScope.isCurrent(scope) ? this.http.post<RefreshResponse>(
              `${this.API}/refresh`, null, { withCredentials: true, headers: this.xsrfHeaders(), context: createHttpErrorScopeContext('local') }
            ) : throwError(() => error))
          );
        }

        // Two tabs can rotate the same refresh token concurrently. The second
        // request retries with the shared rotated cookie; a second failure is
        // still treated as a definitive rejection.
        if (error.status === 401) {
          return timer(this.REFRESH_RACE_RETRY_MS).pipe(
            switchMap(() => this.sessionScope.isCurrent(scope) ? this.http.post<RefreshResponse>(
              `${this.API}/refresh`, null, { withCredentials: true, headers: this.xsrfHeaders(), context: createHttpErrorScopeContext('local') }
            ) : throwError(() => error))
          );
        }

        return throwError(() => error);
      })
    );
  }

  private enviarLogoutConRecuperacion(): Observable<LogoutResponse> {
    const enviar = () => this.http.post<LogoutResponse>(`${this.API}/logout`, null, {
      withCredentials: true,
      headers: this.xsrfHeaders(),
      context: createHttpErrorScopeContext('local')
    });

    return enviar().pipe(
      catchError((error: unknown) => {
        if (!(error instanceof HttpErrorResponse) || error.status !== 400) {
          return throwError(() => error);
        }

        // Igual que refresh: reparar únicamente el par antiforgery y repetir
        // una sola vez. No se reintentan 5xx ni otras mutaciones a ciegas.
        return this.http.get(`${this.API}/antiforgery`, {
          withCredentials: true,
          context: createHttpErrorScopeContext('local')
        }).pipe(switchMap(() => enviar()));
      })
    );
  }

  private reconciliarCierreAbandonado(closeState: SessionCloseState | null): Observable<void> {
    if (!closeState?.reconciliationRequired) return of(void 0);

    return this.conCookieCompartida(() => {
      if (!this.sessionScope.needsReconciliation(closeState.id)) return of(void 0);
      return this.enviarLogoutConRecuperacion().pipe(
        timeout({ first: this.CLOSE_RECONCILIATION_TIMEOUT_MS }),
        map(response => response.revocadaEnServidor ? 'revocada' as const : 'sin-sesion-servidor' as const),
        catchError(() => of('local-only' as const)),
        tap(outcome => this.sessionScope.finishReconciliation(closeState.id, outcome)),
        map(() => void 0)
      );
    });
  }

  private conCookieCompartida<T>(operacion: () => Observable<T>): Observable<T> {
    // La exclusión se mantiene hasta que el navegador aplica o descarta
    // Set-Cookie y se libera si la pestaña propietaria desaparece.
    return navigator.locks
      ? defer(() => from(navigator.locks.request('rl-session-cookie', () => firstValueFrom(
        operacion().pipe(timeout({ first: this.SHARED_COOKIE_REQUEST_TIMEOUT_MS }))
      ))))
      : defer(operacion);
  }

  private iniciarCierreSesion(razon?: 'expirada'): void {
    if (this.logoutInProgress) return;
    this.logoutInProgress = true;
    this._ultimoCierreSesion.set(null);
    const closeTicket = this.sessionScope.beginClose();
    const completion = new ReplaySubject<LogoutOutcome>(1);
    this.logoutCompletion$ = completion;

    // Primero se impide iniciar otro refresh y se limpia localmente. Si había
    // una rotación en vuelo, se espera a que termine para que logout reciba la
    // cookie más reciente y revoque el token que realmente quedó vigente.
    const refreshEnVuelo = this.refreshRequest$;
    this.limpiarSesion();

    if (!closeTicket.acquired) {
      let outcome: LogoutOutcome = 'local-only';
      this.sessionScope.waitForClose().pipe(
        switchMap(state => of(state?.outcome ?? 'local-only' as LogoutOutcome)),
        catchError(() => of('local-only' as LogoutOutcome)),
        finalize(() => {
          this.logoutInProgress = false;
          this._ultimoCierreSesion.set(outcome);
          completion.next(outcome);
          completion.complete();
          if (this.logoutCompletion$ === completion) this.logoutCompletion$ = null;
        })
      ).subscribe(value => outcome = value);
      this.router.navigate(['/login'], razon ? { queryParams: { razon } } : undefined);
      return;
    }

    const esperarRefresh$ = refreshEnVuelo
      ? refreshEnVuelo.pipe(catchError(() => of(null)), switchMap(() => of(void 0)))
      : of(void 0);
    const esperarLogins$ = this.esperarLoginsEnVuelo();
    let outcome: LogoutOutcome = 'local-only';
    const revocacion$ = forkJoin([esperarRefresh$, esperarLogins$]).pipe(
      switchMap(() => this.conCookieCompartida(() => this.sessionScope.ownsClose(closeTicket.id)
        ? this.enviarLogoutConRecuperacion()
        : EMPTY)),
      tap(response => {
        outcome = response.revocadaEnServidor ? 'revocada' : 'sin-sesion-servidor';
      })
    );

    revocacion$.pipe(
      catchError(() => EMPTY),
      finalize(() => {
        this.logoutInProgress = false;
        this._ultimoCierreSesion.set(outcome);
        this.sessionScope.finishClose(closeTicket.id, outcome);
        completion.next(outcome);
        completion.complete();
        if (this.logoutCompletion$ === completion) this.logoutCompletion$ = null;
      })
    ).subscribe();

    this.router.navigate(['/login'], razon ? { queryParams: { razon } } : undefined);
  }

  private iniciarLoginEnVuelo(): void {
    if (this.loginInFlight === 0) this.loginIdle$ = new ReplaySubject<void>(1);
    this.loginInFlight++;
  }

  private finalizarLoginEnVuelo(): void {
    this.loginInFlight--;
    if (this.loginInFlight !== 0 || !this.loginIdle$) return;
    this.loginIdle$.next();
    this.loginIdle$.complete();
    this.loginIdle$ = null;
  }

  private esperarLoginsEnVuelo(): Observable<void> {
    return this.loginInFlight === 0 ? of(void 0) : this.loginIdle$!.pipe(take(1));
  }

  private obtenerUsuarioDeToken(token: string | null): UsuarioInfo | null {
    if (!token) return null;
    try {
      const p: any = jwtDecode(token);

      const get = (key: string, alias?: string) => p[key] || (alias ? p[alias] : undefined);

      const id = parseInt(get('nameid', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier') ?? '0');
      if (!id) return null;

      return {
        id:      id,
        uid:     get('uid') ?? '',
        email:   get('email', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress') ?? '',
        nombre:  get('given_name', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/givenname') ?? '',
        apellido:get('family_name', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/surname') ?? '',
        rol:     get('role', 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role') ?? '',
        rolId:   parseInt(get('rol_id') ?? '0'),
        dominio: get('dominio') ?? '',
        dominioId: get('dom_id') ? parseInt(get('dom_id')) : undefined,
        usuarioDominio: get('usr_dom') ?? '',
        esUsuarioDominio: parseInt(get('es_dom') ?? '0'),
        dni:     get('dni') || get('DNI') || get('Dni') || '',
        modulosIds: get('modulos')
          ? get('modulos').split(',').map((i: string) => parseInt(i)).filter((i: number) => !isNaN(i))
          : [],
        debeCambiarPassword: get('debe_cambiar_pass') === '1'
      };
    } catch (e) {
      console.error('Error decodificando token:', resumenErrorTecnico(e));
      return null;
    }
  }

  private iniciarMonitoreoInactividad() {
    // Un refresh cambia _token y vuelve a ejecutar el effect; no debe reiniciar la inactividad.
    if (this.monitoringActive) {
      this.programarRenovacionProactiva();
      return;
    }

    this.monitoringActive = true;
    const ultima = this.ultimaActividadPersistida();
    if (ultima === null) { this.logoutPorInactividad(); return; }
    this.lastActivityAt = ultima;
    if (this.verificarVencimientoInactividad()) return;

    const eventos = ['mousemove', 'mousedown', 'keydown', 'scroll', 'touchstart', 'click'];
    eventos.forEach(evt => {
      const handler = () => this.registrarActividadUsuario();
      // Native scroll events do not bubble from nested panels. Capture them at
      // window so scrolling inside an independently scrollable module counts
      // as user activity just like scrolling the document itself.
      const capture = evt === 'scroll';
      window.addEventListener(evt, handler, { passive: true, capture });
      this.eventListeners.push(() => window.removeEventListener(evt, handler, capture));
    });

    // Los timers se pausan con el navegador suspendido: revalidar el reloj real al regresar.
    const revalidar = () => this.programarCierrePorInactividad();
    window.addEventListener('focus', revalidar);
    window.addEventListener('pageshow', revalidar);
    document.addEventListener('visibilitychange', revalidar);
    this.eventListeners.push(() => window.removeEventListener('focus', revalidar));
    this.eventListeners.push(() => window.removeEventListener('pageshow', revalidar));
    this.eventListeners.push(() => document.removeEventListener('visibilitychange', revalidar));
    const sincronizar = (event: StorageEvent) => {
      if (!this.monitoringActive) return;
      if (event.key === 'access_token' && event.newValue === null) {
        this.limpiarSesion();
        this.router.navigate(['/login'], { queryParams: { razon: 'sesion-cerrada' } });
      } else if (event.key === 'access_token' && event.newValue) {
        this.aplicarTokenSincronizado(event.newValue);
      } else if (event.key === this.ACTIVIDAD_KEY) {
        this.programarCierrePorInactividad();
      }
    };
    window.addEventListener('storage', sincronizar);
    this.eventListeners.push(() => window.removeEventListener('storage', sincronizar));
    this.programarCierrePorInactividad();
    this.programarRenovacionProactiva();
  }

  private registrarActividadUsuario() {
    if (!this.monitoringActive || !this.estaLogueado()) return;

    if (this.verificarVencimientoInactividad()) return;
    this.lastActivityAt = Date.now();
    localStorage.setItem(this.ACTIVIDAD_KEY, String(this.lastActivityAt));
    this.programarCierrePorInactividad();

    // Si el navegador estuvo suspendido y el JWT quedó próximo a vencer, la primera actividad lo renueva.
    this.verificarRenovacionProactiva();
  }

  private ultimaActividadPersistida(): number | null {
    const raw = localStorage.getItem(this.ACTIVIDAD_KEY);
    if (!raw) return null;
    const fecha = Number(raw);
    return Number.isFinite(fecha) && fecha > 0 && fecha <= Date.now() ? fecha : null;
  }

  private verificarVencimientoInactividad(): boolean {
    if (!this.monitoringActive || !this.estaLogueado()) return false;
    const ultima = this.ultimaActividadPersistida();
    if (ultima === null || Date.now() - ultima >= this.obtenerTimeoutInactividadMs()) {
      this.logoutPorInactividad();
      return true;
    }
    this.lastActivityAt = ultima;
    return false;
  }

  private programarCierrePorInactividad() {
    if (this.inactivityTimer) {
      clearTimeout(this.inactivityTimer);
    }

    if (this.verificarVencimientoInactividad()) return;
    const timeoutMs = this.obtenerTimeoutInactividadMs();
    const transcurrido = Math.max(0, Date.now() - this.lastActivityAt);
    const restante = Math.max(0, timeoutMs - transcurrido);

    this.inactivityTimer = setTimeout(() => {
      if (this.verificarVencimientoInactividad()) return;
      this.programarCierrePorInactividad();
    }, restante);
  }

  private obtenerTimeoutInactividadMs(): number {
    const configurado = Number(this.configService.configSistema()?.timeoutSesion);
    const minutos = Number.isFinite(configurado) && configurado > 0
      ? configurado
      : this.DEFAULT_INACTIVITY_MINUTES;
    return minutos * 60 * 1000;
  }

  private programarRenovacionProactiva() {
    if (this.tokenRefreshTimer) {
      clearTimeout(this.tokenRefreshTimer);
      this.tokenRefreshTimer = null;
    }

    if (!this.monitoringActive || !this.estaLogueado()) return;

    const expiraAt = this.obtenerExpiracionAccessTokenMs();
    if (!expiraAt) return;

    const hastaVentanaRenovacion = expiraAt - Date.now() - this.REFRESH_MARGIN_MS;
    const delay = Math.max(0, Math.min(hastaVentanaRenovacion, this.MAX_REFRESH_TIMER_MS));

    this.tokenRefreshTimer = setTimeout(() => {
      this.tokenRefreshTimer = null;
      this.verificarRenovacionProactiva();
    }, delay);
  }

  private verificarRenovacionProactiva() {
    if (!this.monitoringActive || !this.estaLogueado() || this.refreshRequest$) return;

    if (this.verificarVencimientoInactividad()) return;

    if (Date.now() < this.nextRefreshAttemptAt) {
      return;
    }

    const expiraAt = this.obtenerExpiracionAccessTokenMs();
    if (!expiraAt) return;

    if (expiraAt - Date.now() > this.REFRESH_MARGIN_MS) {
      this.programarRenovacionProactiva();
      return;
    }

    this.refreshToken().subscribe({
      error: (error: unknown) => {
        // Los rechazos definitivos ya cerraron sesión dentro de refreshToken.
        // Los fallos transitorios conservan la sesión y se reintentan sin convertirlos en inactividad.
        if (!this.esFalloDefinitivoRefresh(error) && this.monitoringActive && this.estaLogueado()) {
          this.programarReintentoRenovacion();
        }
      }
    });
  }

  private programarReintentoRenovacion() {
    this.nextRefreshAttemptAt = Date.now() + this.REFRESH_RETRY_MS;

    if (this.tokenRefreshTimer) {
      clearTimeout(this.tokenRefreshTimer);
    }

    this.tokenRefreshTimer = setTimeout(() => {
      this.tokenRefreshTimer = null;
      this.nextRefreshAttemptAt = 0;
      this.verificarRenovacionProactiva();
    }, this.REFRESH_RETRY_MS);
  }

  private esFalloDefinitivoRefresh(error: unknown): boolean {
    if (!(error instanceof HttpErrorResponse)) return false;
    return error.status === 400 || error.status === 401 || error.status === 403;
  }

  private obtenerExpiracionAccessTokenMs(): number | null {
    const almacenada = localStorage.getItem('token_expira');
    if (almacenada) {
      const parsed = Date.parse(almacenada);
      if (Number.isFinite(parsed)) return parsed;
    }

    const token = this._token();
    if (!token) return null;

    try {
      const payload = jwtDecode<{ exp?: number }>(token);
      return payload.exp ? payload.exp * 1000 : null;
    } catch {
      return null;
    }
  }

  private detenerMonitoreoInactividad() {
    if (this.inactivityTimer) {
      clearTimeout(this.inactivityTimer);
      this.inactivityTimer = null;
    }
    if (this.tokenRefreshTimer) {
      clearTimeout(this.tokenRefreshTimer);
      this.tokenRefreshTimer = null;
    }

    this.eventListeners.forEach(removeFn => removeFn());
    this.eventListeners = [];
    this.monitoringActive = false;
    this.lastActivityAt = 0;
    this.nextRefreshAttemptAt = 0;
  }

  private logoutPorInactividad() {
    this.iniciarCierreSesion('expirada');
  }
}
