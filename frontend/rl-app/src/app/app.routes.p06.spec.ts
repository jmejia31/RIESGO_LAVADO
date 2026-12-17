import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, CanActivateFn, Router, RouterStateSnapshot } from '@angular/router';
import { resolverRutaInicial, routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';

describe('app.routes — P06 corrección de ruta inicial (/home)', () => {
  it('prioriza /matrices-riesgos cuando el usuario tiene módulo 10 efectivo, incluso si también tiene módulo 2', () => {
    expect(resolverRutaInicial([2, 3, 10])).toBe('/matrices-riesgos');
    expect(resolverRutaInicial([10])).toBe('/matrices-riesgos');
    expect(resolverRutaInicial([4, 5, 10])).toBe('/matrices-riesgos');
  });

  it('sin módulo 10 redirige al primer módulo realmente autorizado según el orden institucional', () => {
    expect(resolverRutaInicial([2])).toBe('/usuarios');
    expect(resolverRutaInicial([2, 5])).toBe('/usuarios');
    expect(resolverRutaInicial([3, 5])).toBe('/configuracion');
    expect(resolverRutaInicial([4, 8])).toBe('/monitoreo-listas');
    expect(resolverRutaInicial([5])).toBe('/bitacora');
    expect(resolverRutaInicial([6])).toBe('/tipo-listas');
    expect(resolverRutaInicial([7])).toBe('/cargar-listas');
    expect(resolverRutaInicial([8])).toBe('/coincidencias-patrono');
    expect(resolverRutaInicial([9])).toBe('/coincidencias-empleado');
  });

  it('sin módulos autorizados redirige a /sin-acceso', () => {
    expect(resolverRutaInicial([])).toBe('/sin-acceso');
    expect(resolverRutaInicial(null)).toBe('/sin-acceso');
    expect(resolverRutaInicial(undefined)).toBe('/sin-acceso');
  });

  it('guard de /home prioriza /matrices-riesgos para cualquier rol con módulo 10 y cae al siguiente módulo si 10 es revocado', () => {
    const navigate = vi.fn();
    let currentUser: { rol: string; modulosIds: number[] } | null = {
      rol: 'ANALISTA',
      modulosIds: [2, 10]
    };

    const authMock = {
      usuario: () => currentUser,
      requiereCambioPassword: () => false,
      cerrarSesionLocal: vi.fn()
    };

    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: authMock },
        { provide: Router, useValue: { navigate } }
      ]
    });

    const layoutRoute = routes.find(r => r.path === '');
    const homeRoute = layoutRoute?.children?.find(r => r.path === 'home');
    const homeGuard = homeRoute?.canActivate?.[0] as CanActivateFn | undefined;
    expect(homeGuard).toBeDefined();

    const routeSnap = {} as ActivatedRouteSnapshot;
    const stateSnap = {} as RouterStateSnapshot;

    // 1. ANALISTA con módulos [2, 10] -> /matrices-riesgos
    TestBed.runInInjectionContext(() => homeGuard!(routeSnap, stateSnap));
    expect(navigate).toHaveBeenLastCalledWith(['/matrices-riesgos']);

    // 2. SUPERVISOR con módulo [10] -> /matrices-riesgos
    currentUser = { rol: 'SUPERVISOR', modulosIds: [10] };
    TestBed.runInInjectionContext(() => homeGuard!(routeSnap, stateSnap));
    expect(navigate).toHaveBeenLastCalledWith(['/matrices-riesgos']);

    // 3. Módulo 10 revocado (solo queda módulo 2) -> /usuarios
    currentUser = { rol: 'SUPERVISOR', modulosIds: [2] };
    TestBed.runInInjectionContext(() => homeGuard!(routeSnap, stateSnap));
    expect(navigate).toHaveBeenLastCalledWith(['/usuarios']);

    // 4. Sin módulos -> /sin-acceso
    currentUser = { rol: 'ANALISTA', modulosIds: [] };
    TestBed.runInInjectionContext(() => homeGuard!(routeSnap, stateSnap));
    expect(navigate).toHaveBeenLastCalledWith(['/sin-acceso']);
  });
});
