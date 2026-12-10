import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, filter, finalize, map, shareReplay } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Rol, Dominio, Modulo, CatalogoMatrices, ElementoCatalogoMatrices } from './catalogo.models';
import { createHttpErrorScopeContext, HttpErrorScope } from '../http/http-error-scope';
import { SessionScopeService } from '../auth/session-scope.service';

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

  crearMatriz(codigo: string, nombre: string): Observable<number> {
    return this.http.post<number>(`${this.apiUrl}/matrices`, { codigo, nombre });
  }

  actualizarMatriz(id: number, nombre: string, activo: boolean): Observable<boolean> {
    return this.http.put<boolean>(`${this.apiUrl}/matrices/${id}`, { nombre, activo });
  }

  crearElemento(catalogoId: number, codigo: string, valor: string, orden: number): Observable<number> {
    return this.http.post<number>(`${this.apiUrl}/matrices/${catalogoId}/elementos`, { codigo, valor, orden });
  }

  actualizarElemento(id: number, valor: string, orden: number, activo: boolean): Observable<boolean> {
    return this.http.put<boolean>(`${this.apiUrl}/matrices/elementos/${id}`, { valor, orden, activo });
  }
}
