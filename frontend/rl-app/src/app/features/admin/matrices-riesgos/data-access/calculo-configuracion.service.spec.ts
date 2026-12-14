import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CONFIRMACION_CAMBIOS_HEADER } from '../../../../core/interceptors/confirmacion-cambios.interceptor';
import { PublicarRecursoCalculoDto } from '../models/calculo-configuracion.models';
import { CalculoConfiguracionService } from './calculo-configuracion.service';

describe('CalculoConfiguracionService', () => {
  let service: CalculoConfiguracionService;
  let http: HttpTestingController;
  const base = 'http://localhost:5043/api/matrices-riesgos/configuracion-calculo';

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CalculoConfiguracionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => { http.verify(); TestBed.resetTestingModule(); });

  it('usa el contrato tipado de fórmulas, versiones y usos', () => {
    service.listarFormulas().subscribe();
    const formulas = http.expectOne(request => request.url === `${base}/formulas`);
    expect(formulas.request.params.get('incluirInactivas')).toBe('true');
    formulas.flush({ success: true, datos: [] });

    service.listarFormulaVersiones(4).subscribe();
    expect(http.expectOne(`${base}/formulas/4/versiones`).request.method).toBe('GET');
    service.listarFormulaUsages(4).subscribe();
    expect(http.expectOne(`${base}/formulas/4/usos`).request.method).toBe('GET');
  });

  it('envía mutaciones con confirmación y sin interpolar payloads', () => {
    const dto = { codigo: 'F_TOTAL', nombre: 'Total', versionInicial: { expresion: 'a + b', tipoResultado: 'DECIMAL' } };
    service.crearFormula(dto).subscribe();
    const request = http.expectOne(`${base}/formulas`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(dto);
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true, datos: 9 });
  });

  it('reemplaza usos únicamente mediante el endpoint de borrador', () => {
    const usos = [{ versionFormularioId: 21, campoClave: 'riesgo_total', formulaVersionId: 9 }];
    service.reemplazarFormulaUsos(21, usos).subscribe();
    const request = http.expectOne(`${base}/formula-usos/versiones-formulario/21`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ usos });
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true, mensaje: 'Usos actualizados' });
  });

  it('expone las opciones de pins vigentes y conserva el contrato exacto de publicación', () => {
    service.listarDependenciasPublicables().subscribe();
    const options = http.expectOne(`${base}/recursos/dependencias-publicables`);
    expect(options.request.method).toBe('GET');
    options.flush({ success: true, datos: [] });

    const dto: PublicarRecursoCalculoDto = {
      hashEsperado: 'a'.repeat(64), versionRow: 3, motivo: 'Aprobación administrativa revisada',
      dependencias: [{ tipo: 'CATALOG', codigo: 'CAT_NIVEL_RIESGO', versionId: 8, version: 2,
        hash: 'b'.repeat(64), revisionCatalogoId: 12, runtimeHash: 'c'.repeat(64) }]
    };
    service.publicarRecurso('FORMULA', 91, dto).subscribe();
    const request = http.expectOne(`${base}/recursos/FORMULA/91/publicar`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(dto);
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true, mensaje: 'Publicación registrada' });
  });

  it('cambia el ciclo de aprobación de una versión de fórmula sin permitir publicar por PATCH', () => {
    const dto = { estado: 'APPROVED', versionRow: 2 };
    service.cambiarEstadoFormulaVersion(91, dto).subscribe();
    const request = http.expectOne(`${base}/formula-versiones/91/estado`);
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual(dto);
    expect(request.request.body.estado).not.toBe('PUBLISHED');
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true, mensaje: 'Versión aprobada' });
  });

  it('mantiene rutas separadas para eliminar borradores físicos de los tres recursos', () => {
    service.eliminarFormulaVersion(11, 2).subscribe();
    const formula = http.expectOne(`${base}/formula-versiones/11/eliminar-borrador`);
    expect(formula.request.method).toBe('POST');
    expect(formula.request.body).toEqual({ versionRow: 2 });
    expect(formula.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    formula.flush({ success: true, mensaje: 'Borrador eliminado' });

    service.eliminarFuncionVersion(12, 3).subscribe();
    const funcion = http.expectOne(`${base}/funcion-versiones/12/eliminar-borrador`);
    expect(funcion.request.body).toEqual({ versionRow: 3 });
    funcion.flush({ success: true });

    service.eliminarParametroVersion(13, 4).subscribe();
    const parametro = http.expectOne(`${base}/parametro-versiones/13/eliminar-borrador`);
    expect(parametro.request.body).toEqual({ versionRow: 4 });
    parametro.flush({ success: true });
  });
});
