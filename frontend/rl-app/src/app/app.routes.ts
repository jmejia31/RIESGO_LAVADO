import { inject } from '@angular/core';
import { Routes, Router } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';
import { moduloGuard } from './core/guards/modulo.guard';
import { roleGuard } from './core/guards/role.guard';
import { AuthService } from './core/auth/auth.service';

export function resolverRutaInicial(modulosIds?: readonly number[] | null): string {
  const ids = modulosIds ?? [];
  if (ids.includes(10)) {
    return '/matrices-riesgos';
  }
  if (ids.includes(2)) {
    return '/usuarios';
  }
  if (ids.includes(3)) {
    return '/configuracion';
  }
  if (ids.includes(4)) {
    return '/monitoreo-listas';
  }
  if (ids.includes(5)) {
    return '/bitacora';
  }
  if (ids.includes(6)) {
    return '/tipo-listas';
  }
  if (ids.includes(7)) {
    return '/cargar-listas';
  }
  if (ids.includes(8)) {
    return '/coincidencias-patrono';
  }
  if (ids.includes(9)) {
    return '/coincidencias-empleado';
  }
  return '/sin-acceso';
}

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./features/auth/pages/login/login.component').then(m => m.LoginComponent)
  },
  // Proceso de acceso denegado: requiere sesión activa, pero no permiso de módulo específico.
  {
    path: 'sin-acceso',
    loadComponent: () => import('./shared/pages/sin-acceso/sin-acceso.component').then(m => m.SinAccesoComponent),
    canActivate: [authGuard]
  },
  {
    path: '',
    loadComponent: () => import('./shared/layout/main-layout/main-layout.component').then(m => m.MainLayoutComponent),
    canActivate: [authGuard],
    children: [
      {
        path: 'home',
        // Ruta técnica: prioriza /matrices-riesgos si tiene módulo 10 efectivo; si no, primer módulo autorizado o /sin-acceso.
        loadComponent: () => import('./shared/pages/sin-acceso/sin-acceso.component').then(m => m.SinAccesoComponent),
        canActivate: [() => {
          const auth = inject(AuthService);
          const router = inject(Router);
          const usr = auth.usuario();
          if (!usr) {
            router.navigate(['/login']);
            return false;
          }
          if (auth.requiereCambioPassword()) {
            auth.cerrarSesionLocal();
            router.navigate(['/login'], { queryParams: { razon: 'cambio-password' } });
            return false;
          }
          router.navigate([resolverRutaInicial(usr.modulosIds)]);
          return false;
        }]
      },
      {
        path: 'usuarios',
        loadComponent: () => import('./features/admin/usuarios/pages/usuarios/usuarios.component').then(m => m.UsuariosComponent),
        canActivate: [moduloGuard(2)]
      },
      {
        path: 'roles',
        loadComponent: () => import('./features/admin/roles/pages/roles/roles.component').then(m => m.RolesComponent),
        canActivate: [moduloGuard(2), roleGuard(['ADMINISTRADOR'])]
      },
      {
        path: 'configuracion',
        loadComponent: () => import('./features/admin/configuracion/pages/configuracion/configuracion.component').then(m => m.ConfiguracionComponent),
        canActivate: [moduloGuard(3)]
      },
      {
        path: 'monitoreo-listas',
        loadComponent: () => import('./features/admin/listas/pages/monitoreo-listas/monitoreo-listas.component').then(m => m.MonitoreoListasComponent),
        canActivate: [moduloGuard(4)]
      },
      {
        path: 'bitacora',
        loadComponent: () => import('./features/admin/bitacora/pages/bitacora/bitacora.component').then(m => m.BitacoraComponent),
        canActivate: [moduloGuard(5)]
      },
      {
        path: 'tipo-listas',
        loadComponent: () => import('./features/admin/listas/pages/tipo-listas/tipo-listas.component').then(m => m.TipoListasComponent),
        canActivate: [moduloGuard(6)]
      },
      {
        path: 'cargar-listas',
        loadComponent: () => import('./features/admin/listas/pages/cargar-listas/cargar-listas.component').then(m => m.CargarListasComponent),
        canActivate: [moduloGuard(7)]
      },
      {
        path: 'coincidencias-patrono',
        loadComponent: () => import('./features/admin/listas/pages/coincidencias-patrono/coincidencias-patrono.component').then(m => m.CoincidenciasPatronoComponent),
        canActivate: [moduloGuard(8)]
      },
      {
        path: 'coincidencias-empleado',
        loadComponent: () => import('./features/admin/listas/pages/coincidencias-empleado/coincidencias-empleado.component').then(m => m.CoincidenciasEmpleadoComponent),
        canActivate: [moduloGuard(9)]
      },
      {
        path: 'matrices-riesgos',
        loadComponent: () => import('./features/admin/matrices-riesgos/pages/matrices-riesgos-ciclo-integral/matrices-riesgos-ciclo-integral.component').then(m => m.MatricesRiesgosCicloIntegralComponent),
        canActivate: [moduloGuard(10)]
      },
      { path: '', redirectTo: 'home', pathMatch: 'full' }
    ]
  },
  { path: '**', redirectTo: 'login' }
];
