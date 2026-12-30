import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../../../environments/environment';
import { createHttpErrorScopeContext } from '../../../../core/http/http-error-scope';
import { CONFIRMACION_CAMBIOS_HEADER } from '../../../../core/interceptors/confirmacion-cambios.interceptor';
import {
  ConsultaRoles,
  GuardarRolPayload,
  RolResumen,
  RolUsuarioAsociado,
  RolesPaginados
} from '../models/roles.models';

@Injectable({ providedIn: 'root' })
export class RolesService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiUrl}/roles`;

  listar(consulta: ConsultaRoles): Observable<RolesPaginados> {
    return this.http.get<{ success: boolean; datos: RolesPaginados }>(this.apiUrl, {
      params: {
        pagina: consulta.pagina,
        tamanoPagina: consulta.tamanoPagina,
        buscar: consulta.buscar,
        estado: consulta.estado,
        orden: consulta.orden,
        direccion: consulta.direccion
      },
      context: createHttpErrorScopeContext('local')
    }).pipe(map(res => res.datos));
  }

  obtenerUsuariosAsociados(rolId: number): Observable<RolUsuarioAsociado[]> {
    return this.http.get<{ success: boolean; datos: RolUsuarioAsociado[] }>(`${this.apiUrl}/${rolId}/usuarios`, {
      context: createHttpErrorScopeContext('local')
    }).pipe(map(res => res.datos));
  }

  crear(payload: GuardarRolPayload): Observable<{ success: boolean; datos: RolResumen; mensaje: string }> {
    return this.http.post<{ success: boolean; datos: RolResumen; mensaje: string }>(this.apiUrl, payload, {
      context: createHttpErrorScopeContext('local'),
      headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' }
    });
  }

  actualizar(rolId: number, payload: GuardarRolPayload): Observable<{ success: boolean; datos: RolResumen; mensaje: string }> {
    return this.http.put<{ success: boolean; datos: RolResumen; mensaje: string }>(`${this.apiUrl}/${rolId}`, payload, {
      context: createHttpErrorScopeContext('local'),
      headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' }
    });
  }

  cambiarEstado(rolId: number, activo: boolean): Observable<{ success: boolean; datos: RolResumen; mensaje: string }> {
    return this.http.put<{ success: boolean; datos: RolResumen; mensaje: string }>(
      `${this.apiUrl}/${rolId}/estado`,
      { activo },
      {
        context: createHttpErrorScopeContext('local'),
        headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' }
      }
    );
  }

  eliminar(rolId: number): Observable<{ success: boolean; mensaje: string }> {
    return this.http.delete<{ success: boolean; mensaje: string }>(`${this.apiUrl}/${rolId}`, {
      context: createHttpErrorScopeContext('local'),
      headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' }
    });
  }
}
