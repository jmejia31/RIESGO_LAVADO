import { inject }       from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthService }  from '../auth/auth.service';

export const authGuard: CanActivateFn = () => {
  const auth   = inject(AuthService);
  const router = inject(Router);

  const evaluar = (): boolean => {
    if (auth.estaLogueado()) {
      if (auth.requiereCambioPassword()) {
        auth.cerrarSesionLocal();
        router.navigate(['/login'], { queryParams: { razon: 'cambio-password' } });
        return false;
      }

      return true;
    }

    router.navigate(['/login']);
    return false;
  };

  if (auth.estaLogueado()
    && typeof auth.requiereReconciliacionInicial === 'function'
    && auth.requiereReconciliacionInicial()) {
    return auth.reconciliarSesionInicial().pipe(map(() => evaluar()));
  }

  return evaluar();
};
