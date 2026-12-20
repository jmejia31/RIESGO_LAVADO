import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { environment } from '../../../../../environments/environment';
import { CONFIRMACION_CAMBIOS_HEADER } from '../../../../core/interceptors/confirmacion-cambios.interceptor';
import {
  ActualizarFormulaBorradorDto,
  ActualizarFormulaMetadataDto,
  ActualizarFuncionBorradorDto,
  ActualizarFuncionMetadataDto,
  ActualizarParametroBorradorDto,
  ActualizarParametroMetadataDto,
  CambiarEstadoConfiguracionDto,
  DependenciaRecursoCalculoDto,
  CrearFormulaDto,
  CrearFormulaUsoDto,
  CrearFuncionDto,
  CrearFuncionVersionDto,
  CrearParametroDto,
  CrearParametroVersionDto,
  FormulaDto,
  FormulaManualRegistroDto,
  FormulaUsageDto,
  FormulaVersionDto,
  PublicacionRecursoDetalleDto,
  RegistrarFormulasManualesDto,
  FuncionArgumentoDto,
  FuncionDto,
  FuncionVersionDto,
  ParametroDto,
  ParametroVersionDto,
  RecursoCalculoUsoDto,
  PublicarRecursoCalculoDto
} from '../models/calculo-configuracion.models';
import { createHttpErrorScopeContext, HttpErrorScope } from '../../../../core/http/http-error-scope';

interface ApiResponse<T> { success: boolean; datos: T; mensaje?: string; }
interface ApiMessage { success: boolean; mensaje?: string; }

@Injectable({ providedIn: 'root' })
export class CalculoConfiguracionService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiUrl}/matrices-riesgos/configuracion-calculo`;
  private readonly confirmado = { headers: new HttpHeaders({ [CONFIRMACION_CAMBIOS_HEADER]: '1' }) };
  private readonly confirmadoJson = { headers: new HttpHeaders({ [CONFIRMACION_CAMBIOS_HEADER]: '1', 'Content-Type': 'application/json' }) };

  listarFormulas(incluirInactivas = true, errorScope: HttpErrorScope = 'global'): Observable<FormulaDto[]> {
    return this.http.get<ApiResponse<FormulaDto[]>>(`${this.apiUrl}/formulas`, { params: this.allParams(incluirInactivas) , context: createHttpErrorScopeContext(errorScope)}).pipe(map(r => r.datos ?? []));
  }

  obtenerFormula(id: number): Observable<FormulaDto> {
    return this.http.get<ApiResponse<FormulaDto>>(`${this.apiUrl}/formulas/${id}`).pipe(map(r => r.datos));
  }

  crearFormula(dto: CrearFormulaDto): Observable<number> {
    return this.http.post<ApiResponse<number>>(`${this.apiUrl}/formulas`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos));
  }

  crearFormulaVersion(formulaId: number, dto: { expresion: string; tipoResultado: string }): Observable<number> {
    return this.http.post<ApiResponse<number>>(`${this.apiUrl}/formulas/${formulaId}/versiones`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos));
  }

  actualizarFormulaBorrador(versionId: number, dto: ActualizarFormulaBorradorDto): Observable<ApiMessage> {
    return this.http.put<ApiMessage>(`${this.apiUrl}/formula-versiones/${versionId}`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  actualizarFormulaMetadata(id: number, dto: ActualizarFormulaMetadataDto): Observable<ApiMessage> {
    return this.http.put<ApiMessage>(`${this.apiUrl}/formulas/${id}/metadatos`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  listarFormulaVersiones(formulaId: number, errorScope: HttpErrorScope = 'global'): Observable<FormulaVersionDto[]> {
    return this.http.get<ApiResponse<FormulaVersionDto[]>>(`${this.apiUrl}/formulas/${formulaId}/versiones`, { context: createHttpErrorScopeContext(errorScope) }).pipe(map(r => r.datos ?? []));
  }

  cambiarEstadoFormulaVersion(id: number, dto: CambiarEstadoConfiguracionDto): Observable<ApiMessage> {
    return this.http.patch<ApiMessage>(`${this.apiUrl}/formula-versiones/${id}/estado`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  descartarFormulaVersion(id: number, versionRow: number): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/formula-versiones/${id}/descartar`, { estado: 'ARCHIVED', versionRow }, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  eliminarFormulaVersion(id: number, versionRow: number): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/formula-versiones/${id}/eliminar-borrador`, { versionRow }, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  listarFormulaUsages(formulaId: number): Observable<FormulaUsageDto[]> {
    return this.http.get<ApiResponse<FormulaUsageDto[]>>(`${this.apiUrl}/formulas/${formulaId}/usos`, { context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos ?? []));
  }

  listarRecursoUsages(tipo: 'FUNCTION' | 'PARAMETER' | 'CATALOG', id: number): Observable<RecursoCalculoUsoDto[]> {
    return this.http.get<ApiResponse<RecursoCalculoUsoDto[]>>(`${this.apiUrl}/recursos/${tipo}/${id}/usos`, { context: createHttpErrorScopeContext('local') }).pipe(map(response => response.datos ?? []));
  }

  obtenerDetallePublicacion(tipo: 'FORMULA' | 'FUNCTION' | 'PARAMETER', versionId: number): Observable<PublicacionRecursoDetalleDto> {
    return this.http.get<ApiResponse<PublicacionRecursoDetalleDto>>(`${this.apiUrl}/recursos/${tipo}/${versionId}/detalle-publicacion`, { context: createHttpErrorScopeContext('local') }).pipe(map(response => response.datos));
  }

  crearFormulaUso(dto: CrearFormulaUsoDto): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/formula-usos`, dto, this.confirmadoJson);
  }

  reemplazarFormulaUsos(versionFormularioId: number, usos: CrearFormulaUsoDto[]): Observable<ApiMessage> {
    return this.http.put<ApiMessage>(`${this.apiUrl}/formula-usos/versiones-formulario/${versionFormularioId}`, { usos }, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  registrarFormulasManuales(dto: RegistrarFormulasManualesDto): Observable<FormulaManualRegistroDto[]> {
    return this.http.post<ApiResponse<FormulaManualRegistroDto[]>>(`${this.apiUrl}/formulas/manuales/borrador`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos ?? []));
  }

  cambiarEstadoFormula(id: number, dto: CambiarEstadoConfiguracionDto): Observable<ApiMessage> {
    return this.http.patch<ApiMessage>(`${this.apiUrl}/formulas/${id}/estado`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  listarFunciones(incluirInactivas = true): Observable<FuncionDto[]> {
    return this.http.get<ApiResponse<FuncionDto[]>>(`${this.apiUrl}/funciones`, { params: this.allParams(incluirInactivas) , context: createHttpErrorScopeContext('local')}).pipe(map(r => r.datos ?? []));
  }

  obtenerFuncion(id: number): Observable<FuncionDto> {
    return this.http.get<ApiResponse<FuncionDto>>(`${this.apiUrl}/funciones/${id}`).pipe(map(r => r.datos));
  }

  crearFuncion(dto: CrearFuncionDto): Observable<number> {
    return this.http.post<ApiResponse<number>>(`${this.apiUrl}/funciones`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos));
  }

  crearFuncionVersion(funcionId: number, dto: CrearFuncionVersionDto): Observable<number> {
    return this.http.post<ApiResponse<number>>(`${this.apiUrl}/funciones/${funcionId}/versiones`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos));
  }

  actualizarFuncionBorrador(versionId: number, dto: ActualizarFuncionBorradorDto): Observable<ApiMessage> {
    return this.http.put<ApiMessage>(`${this.apiUrl}/funcion-versiones/${versionId}`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  actualizarFuncionMetadata(id: number, dto: ActualizarFuncionMetadataDto): Observable<ApiMessage> {
    return this.http.put<ApiMessage>(`${this.apiUrl}/funciones/${id}/metadatos`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  cambiarEstadoFuncion(id: number, dto: CambiarEstadoConfiguracionDto): Observable<ApiMessage> {
    return this.http.patch<ApiMessage>(`${this.apiUrl}/funciones/${id}/estado`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  listarFuncionVersiones(funcionId: number): Observable<FuncionVersionDto[]> {
    return this.http.get<ApiResponse<FuncionVersionDto[]>>(`${this.apiUrl}/funciones/${funcionId}/versiones`, { context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos ?? []));
  }

  listarFuncionArgumentos(versionId: number): Observable<FuncionArgumentoDto[]> {
    return this.http.get<ApiResponse<FuncionArgumentoDto[]>>(`${this.apiUrl}/funcion-versiones/${versionId}/argumentos`, { context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos ?? []));
  }

  cambiarEstadoFuncionVersion(id: number, dto: CambiarEstadoConfiguracionDto): Observable<ApiMessage> {
    return this.http.patch<ApiMessage>(`${this.apiUrl}/funcion-versiones/${id}/estado`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  descartarFuncionVersion(id: number, versionRow: number): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/funcion-versiones/${id}/descartar`, { estado: 'ARCHIVED', versionRow }, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  eliminarFuncionVersion(id: number, versionRow: number): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/funcion-versiones/${id}/eliminar-borrador`, { versionRow }, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  listarParametros(incluirInactivas = true): Observable<ParametroDto[]> {
    return this.http.get<ApiResponse<ParametroDto[]>>(`${this.apiUrl}/parametros`, { params: this.allParams(incluirInactivas) , context: createHttpErrorScopeContext('local')}).pipe(map(r => r.datos ?? []));
  }

  obtenerParametro(id: number): Observable<ParametroDto> {
    return this.http.get<ApiResponse<ParametroDto>>(`${this.apiUrl}/parametros/${id}`).pipe(map(r => r.datos));
  }

  crearParametro(dto: CrearParametroDto): Observable<number> {
    return this.http.post<ApiResponse<number>>(`${this.apiUrl}/parametros`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos));
  }

  crearParametroVersion(parametroId: number, dto: CrearParametroVersionDto): Observable<number> {
    return this.http.post<ApiResponse<number>>(`${this.apiUrl}/parametros/${parametroId}/versiones`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos));
  }

  actualizarParametroBorrador(versionId: number, dto: ActualizarParametroBorradorDto): Observable<ApiMessage> {
    return this.http.put<ApiMessage>(`${this.apiUrl}/parametro-versiones/${versionId}`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  actualizarParametroMetadata(id: number, dto: ActualizarParametroMetadataDto): Observable<ApiMessage> {
    return this.http.put<ApiMessage>(`${this.apiUrl}/parametros/${id}/metadatos`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  cambiarEstadoParametro(id: number, dto: CambiarEstadoConfiguracionDto): Observable<ApiMessage> {
    return this.http.patch<ApiMessage>(`${this.apiUrl}/parametros/${id}/estado`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  listarParametroVersiones(parametroId: number): Observable<ParametroVersionDto[]> {
    return this.http.get<ApiResponse<ParametroVersionDto[]>>(`${this.apiUrl}/parametros/${parametroId}/versiones`, { context: createHttpErrorScopeContext('local') }).pipe(map(r => r.datos ?? []));
  }

  cambiarEstadoParametroVersion(id: number, dto: CambiarEstadoConfiguracionDto): Observable<ApiMessage> {
    return this.http.patch<ApiMessage>(`${this.apiUrl}/parametro-versiones/${id}/estado`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  descartarParametroVersion(id: number, versionRow: number): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/parametro-versiones/${id}/descartar`, { estado: 'ARCHIVED', versionRow }, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  eliminarParametroVersion(id: number, versionRow: number): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/parametro-versiones/${id}/eliminar-borrador`, { versionRow }, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  listarDependenciasPublicables(): Observable<DependenciaRecursoCalculoDto[]> {
    return this.http.get<ApiResponse<DependenciaRecursoCalculoDto[]>>(`${this.apiUrl}/recursos/dependencias-publicables`, { context: createHttpErrorScopeContext('local') }).pipe(map(response => response.datos ?? []));
  }

  publicarRecurso(tipo: 'FORMULA' | 'FUNCTION' | 'PARAMETER', versionId: number, dto: PublicarRecursoCalculoDto): Observable<ApiMessage> {
    return this.http.post<ApiMessage>(`${this.apiUrl}/recursos/${tipo}/${versionId}/publicar`, dto, { ...this.confirmadoJson, context: createHttpErrorScopeContext('local') });
  }

  private allParams(incluirInactivas: boolean): HttpParams {
    return new HttpParams().set('incluirInactivas', String(incluirInactivas));
  }
}
