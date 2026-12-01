import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, finalize, map, shareReplay } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Rol, Dominio, Modulo, CatalogoMatrices, ElementoCatalogoMatrices } from './catalogo.models';
import { createHttpErrorScopeContext, HttpErrorScope } from '../http/http-error-scope';

@Injectable({
  providedIn: 'root'
})
export class CatalogoService {
  private http = inject(HttpClient);
  private apiUrl = `${environment.apiUrl}/catalogos`;
  private rolesEnVuelo$: Observable<Rol[]> | null = null;
  private dominiosEnVuelo$: Observable<Dominio[]> | null = null;
  private modulosEnVuelo = new Map<HttpErrorScope, Observable<Modulo[]>>();

  roles(): Observable<Rol[]> {
    if (this.rolesEnVuelo$) return this.rolesEnVuelo$;
    let solicitud$: Observable<Rol[]>;
    solicitud$ = this.http.get<{ success: boolean, datos: Rol[] }>(`${this.apiUrl}/roles`).pipe(
      map(res => res.datos),
      finalize(() => { if (this.rolesEnVuelo$ === solicitud$) this.rolesEnVuelo$ = null; }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    this.rolesEnVuelo$ = solicitud$;
    return solicitud$;
  }
  dominios(): Observable<Dominio[]> {
    if (this.dominiosEnVuelo$) return this.dominiosEnVuelo$;
    let solicitud$: Observable<Dominio[]>;
    solicitud$ = this.http.get<{ success: boolean, datos: Dominio[] }>(`${this.apiUrl}/dominios`, { context: createHttpErrorScopeContext('local') }).pipe(
      map(res => res.datos),
      finalize(() => { if (this.dominiosEnVuelo$ === solicitud$) this.dominiosEnVuelo$ = null; }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    this.dominiosEnVuelo$ = solicitud$;
    return solicitud$;
  }
  modulos(errorScope: HttpErrorScope = 'global'): Observable<Modulo[]> {
    const enVuelo = this.modulosEnVuelo.get(errorScope);
    if (enVuelo) return enVuelo;
    let solicitud$: Observable<Modulo[]>;
    solicitud$ = this.http.get<{ success: boolean, datos: Modulo[] }>(`${this.apiUrl}/modulos`, { context: createHttpErrorScopeContext(errorScope) }).pipe(
      map(res => res.datos),
      finalize(() => { if (this.modulosEnVuelo.get(errorScope) === solicitud$) this.modulosEnVuelo.delete(errorScope); }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    this.modulosEnVuelo.set(errorScope, solicitud$);
    return solicitud$;
  }

  matrices(incluirInactivos = false): Observable<CatalogoMatrices[]> {
    return this.http.get<CatalogoMatrices[]>(`${this.apiUrl}/matrices`, { params: { incluirInactivos } });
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
