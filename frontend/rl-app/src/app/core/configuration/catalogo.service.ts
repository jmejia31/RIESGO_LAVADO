import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable, filter, finalize, map, shareReplay } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Rol, Dominio, Modulo, CatalogoMatrices, CatalogoBibliotecaAdministracionDto, GuardarCambiosCatalogoMatricesDto } from './catalogo.models';
import { createHttpErrorScopeContext, HttpErrorScope } from '../http/http-error-scope';
import { SessionScopeService } from '../auth/session-scope.service';
import {
  CONFIRMACION_BOTON_HEADER,
  CONFIRMACION_CAMBIOS_HEADER,
  CONFIRMACION_ICONO_HEADER,
  CONFIRMACION_TEXTO_HEADER,
  CONFIRMACION_TITULO_HEADER
} from '../interceptors/confirmacion-cambios.interceptor';

export interface CatalogoMutationConfirmation {
  title: string;
  message: string;
  confirmLabel: string;
  icon?: 'question' | 'warning';
}

@Injectable({
  providedIn: 'root'
})
export class CatalogoService {
  private http = inject(HttpClient);
  private sessionScope = inject(SessionScopeService);
  private apiUrl = `${environment.apiUrl}/catalogos`;
  private rolesEnVuelo$: Observable<Rol[]> | null = null;
  private rolesScope: number | null = null;
  private dominiosEnVuelo$: Observable<Dominio[]> | null = null;
  private dominiosScope: number | null = null;
  private modulosEnVuelo = new Map<HttpErrorScope, { scope: number; request: Observable<Modulo[]> }>();

  roles(): Observable<Rol[]> {
    const scope = this.sessionScope.current();
    if (this.rolesEnVuelo$ && this.rolesScope === scope) return this.rolesEnVuelo$;
    let solicitud$: Observable<Rol[]>;
    solicitud$ = this.http.get<{ success: boolean, datos: Rol[] }>(`${this.apiUrl}/roles`).pipe(
      filter(() => this.sessionScope.isCurrent(scope)),
      map(res => res.datos),
      finalize(() => { if (this.rolesEnVuelo$ === solicitud$) { this.rolesEnVuelo$ = null; this.rolesScope = null; } }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    this.rolesScope = scope;
    this.rolesEnVuelo$ = solicitud$;
    return solicitud$;
  }
  dominios(): Observable<Dominio[]> {
    const scope = this.sessionScope.current();
    if (this.dominiosEnVuelo$ && this.dominiosScope === scope) return this.dominiosEnVuelo$;
    let solicitud$: Observable<Dominio[]>;
    solicitud$ = this.http.get<{ success: boolean, datos: Dominio[] }>(`${this.apiUrl}/dominios`, { context: createHttpErrorScopeContext('local') }).pipe(
      filter(() => this.sessionScope.isCurrent(scope)),
      map(res => res.datos),
      finalize(() => { if (this.dominiosEnVuelo$ === solicitud$) { this.dominiosEnVuelo$ = null; this.dominiosScope = null; } }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    this.dominiosScope = scope;
    this.dominiosEnVuelo$ = solicitud$;
    return solicitud$;
  }
  modulos(errorScope: HttpErrorScope = 'global'): Observable<Modulo[]> {
    const scope = this.sessionScope.current();
    const enVuelo = this.modulosEnVuelo.get(errorScope);
    if (enVuelo?.scope === scope) return enVuelo.request;
    let solicitud$: Observable<Modulo[]>;
    solicitud$ = this.http.get<{ success: boolean, datos: Modulo[] }>(`${this.apiUrl}/modulos`, { context: createHttpErrorScopeContext(errorScope) }).pipe(
      filter(() => this.sessionScope.isCurrent(scope)),
      map(res => res.datos),
      finalize(() => { if (this.modulosEnVuelo.get(errorScope)?.request === solicitud$) this.modulosEnVuelo.delete(errorScope); }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    this.modulosEnVuelo.set(errorScope, { scope, request: solicitud$ });
    return solicitud$;
  }

  matrices(incluirInactivos = false, errorScope: HttpErrorScope = 'global'): Observable<CatalogoMatrices[]> {
    return this.http.get<CatalogoMatrices[]>(`${this.apiUrl}/matrices`, {
      params: { incluirInactivos },
      context: createHttpErrorScopeContext(errorScope)
    });
  }

  bibliotecaMatrices(): Observable<CatalogoMatrices[]> {
    return this.http.get<CatalogoMatrices[]>(`${this.apiUrl}/matrices/biblioteca`, {
      context: createHttpErrorScopeContext('local')
    });
  }

  bibliotecaAdministracion(errorScope: HttpErrorScope = 'local'): Observable<CatalogoBibliotecaAdministracionDto> {
    return this.http.get<CatalogoBibliotecaAdministracionDto>(`${this.apiUrl}/matrices/biblioteca/administracion`, {
      context: createHttpErrorScopeContext(errorScope)
    });
  }

  private mutationOptions(confirmation?: CatalogoMutationConfirmation) {
    let headers = new HttpHeaders();
    if (confirmation) {
      headers = headers
        .set(CONFIRMACION_CAMBIOS_HEADER, '1')
        .set(CONFIRMACION_TITULO_HEADER, confirmation.title)
        .set(CONFIRMACION_TEXTO_HEADER, confirmation.message)
        .set(CONFIRMACION_BOTON_HEADER, confirmation.confirmLabel)
        .set(CONFIRMACION_ICONO_HEADER, confirmation.icon ?? 'question');
    }
    return { context: createHttpErrorScopeContext('local'), headers };
  }

  crearMatriz(codigo: string, nombre: string, rolSemantico?: string | null, confirmation?: CatalogoMutationConfirmation): Observable<number> {
    return this.http.post<number>(
      `${this.apiUrl}/matrices`,
      { codigo, nombre, rolSemantico: rolSemantico ?? null },
      this.mutationOptions(confirmation)
    );
  }

  crearVersionMatriz(id: number, confirmation?: CatalogoMutationConfirmation): Observable<number> {
    return this.http.post<number>(
      `${this.apiUrl}/matrices/${id}/versiones`,
      {},
      this.mutationOptions(confirmation)
    );
  }

  enviarRevisionMatriz(id: number, comentario?: string | null, confirmation?: CatalogoMutationConfirmation): Observable<boolean> {
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/revision`,
      { comentario: comentario ?? null },
      this.mutationOptions(confirmation)
    );
  }

  devolverBorradorMatriz(id: number, comentario: string, confirmation: CatalogoMutationConfirmation, version: number | null, revisionToken: string | null): Observable<boolean> {
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/devolver-borrador`,
      { comentario, version, revisionToken },
      this.mutationOptions(confirmation)
    );
  }

  aprobarMatriz(id: number, comentario?: string | null, confirmation?: CatalogoMutationConfirmation): Observable<boolean> {
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/aprobar`,
      { comentario: comentario ?? null },
      this.mutationOptions(confirmation)
    );
  }

  retirarMatriz(id: number, comentario?: string | null, confirmation?: CatalogoMutationConfirmation): Observable<boolean> {
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/retirar`,
      { comentario: comentario ?? null },
      this.mutationOptions(confirmation)
    );
  }

  descartarBorradorMatriz(id: number, comentario?: string | null, confirmation?: CatalogoMutationConfirmation): Observable<boolean> {
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/retirar`,
      { comentario: comentario ?? null, accion: 'DISCARD_DRAFT' },
      this.mutationOptions(confirmation)
    );
  }

  eliminarBorradorMatriz(id: number, comentario?: string | null, confirmation?: CatalogoMutationConfirmation, version?: number | null, revisionToken?: string | null): Observable<boolean> {
    const body: { comentario: string | null; version?: number; revisionToken?: string } = { comentario: comentario ?? null };
    if (version !== null && version !== undefined) body.version = version;
    if (revisionToken) body.revisionToken = revisionToken;
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/eliminar-borrador`,
      body,
      this.mutationOptions(confirmation)
    );
  }

  activarMatriz(id: number, comentario?: string | null, confirmation?: CatalogoMutationConfirmation, version?: number | null, revisionToken?: string | null): Observable<boolean> {
    const body: { comentario: string | null; version?: number; revisionToken?: string } = { comentario: comentario ?? null };
    if (version !== null && version !== undefined) body.version = version;
    if (revisionToken) body.revisionToken = revisionToken;
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/activar`,
      body,
      this.mutationOptions(confirmation)
    );
  }

  desactivarMatriz(id: number, comentario?: string | null, confirmation?: CatalogoMutationConfirmation, version?: number | null, revisionToken?: string | null): Observable<boolean> {
    const body: { comentario: string | null; version?: number; revisionToken?: string } = { comentario: comentario ?? null };
    if (version !== null && version !== undefined) body.version = version;
    if (revisionToken) body.revisionToken = revisionToken;
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${id}/desactivar`,
      body,
      this.mutationOptions(confirmation)
    );
  }

  actualizarMatriz(id: number, nombre: string, activo: boolean, rolSemantico?: string | null, confirmation?: CatalogoMutationConfirmation): Observable<boolean> {
    return this.http.put<boolean>(
      `${this.apiUrl}/matrices/${id}`,
      { nombre, activo, rolSemantico: rolSemantico ?? null },
      this.mutationOptions(confirmation)
    );
  }

  crearElemento(catalogoId: number, codigo: string, valor: string, orden: number, confirmation?: CatalogoMutationConfirmation): Observable<number> {
    return this.http.post<number>(
      `${this.apiUrl}/matrices/${catalogoId}/elementos`,
      { codigo, valor, orden },
      this.mutationOptions(confirmation)
    );
  }

  actualizarElemento(id: number, valor: string, orden: number, activo: boolean, confirmation?: CatalogoMutationConfirmation): Observable<boolean> {
    return this.http.put<boolean>(
      `${this.apiUrl}/matrices/elementos/${id}`,
      { valor, orden, activo },
      this.mutationOptions(confirmation)
    );
  }

  reordenarElementos(catalogoId: number, elementoId: number, vecinoId: number, elementoOrdenEsperado: number, vecinoOrdenEsperado: number, confirmation?: CatalogoMutationConfirmation): Observable<boolean> {
    return this.http.post<boolean>(
      `${this.apiUrl}/matrices/${catalogoId}/elementos/reordenar`,
      { elementoId, vecinoId, elementoOrdenEsperado, vecinoOrdenEsperado },
      this.mutationOptions(confirmation)
    );
  }

  guardarCambiosMatriz(catalogoId: number, payload: GuardarCambiosCatalogoMatricesDto, confirmation?: CatalogoMutationConfirmation): Observable<CatalogoMatrices> {
    return this.http.put<CatalogoMatrices>(
      `${this.apiUrl}/matrices/${catalogoId}/guardar-cambios`,
      payload,
      this.mutationOptions(confirmation)
    );
  }
}
