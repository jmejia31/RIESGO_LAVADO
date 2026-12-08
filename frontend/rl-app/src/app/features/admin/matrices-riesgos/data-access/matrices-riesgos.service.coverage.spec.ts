import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CONFIRMACION_CAMBIOS_HEADER } from '../../../../core/interceptors/confirmacion-cambios.interceptor';
import { HTTP_ERROR_SCOPE } from '../../../../core/http/http-error-scope';
import { MatricesRiesgosService } from './matrices-riesgos.service';

describe('MatricesRiesgosService cobertura complementaria', () => {
  let service: MatricesRiesgosService;
  let http: HttpTestingController;
  const apiUrl = 'http://localhost:5043/api/matrices-riesgos';

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(MatricesRiesgosService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('obtiene la versión vigente con la familia solicitada', () => {
    const observer = vi.fn();
    service.obtenerVersionVigenteFormulario('FORM_A').subscribe(observer);

    const request = http.expectOne(req => req.url === `${apiUrl}/formulario/version-vigente`);
    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('familiaCodigo')).toBe('FORM_A');
    request.flush({ success: true, datos: { verId: 10 } });
    expect(observer).toHaveBeenCalledWith({ verId: 10 });
  });

  it('lista el historial de versiones', () => {
    const observer = vi.fn();
    service.listarHistorialVersionesFormulario('FORM_A').subscribe(observer);

    const request = http.expectOne(req => req.url === `${apiUrl}/formularios/historial`);
    expect(request.request.params.get('familiaCodigo')).toBe('FORM_A');
    request.flush({ success: true, datos: [{ verId: 10 }] });
    expect(observer).toHaveBeenCalledWith([{ verId: 10 }]);
  });

  it('clona una versión con confirmación', () => {
    const observer = vi.fn();
    service.clonarVersionFormulario(10).subscribe(observer);

    const request = http.expectOne(`${apiUrl}/formularios/10/clonar`);
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true, datos: 11 });
    expect(observer).toHaveBeenCalledWith(11);
  });

  it('actualiza un borrador de formulario', () => {
    service.actualizarBorradorFormulario(10, '{"secciones":[]}', 'a'.repeat(64)).subscribe();

    const request = http.expectOne(`${apiUrl}/formularios/10/definicion-v2`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      jsonConfig: '{"secciones":[]}',
      hashEsperado: 'a'.repeat(64),
      catalogosRetirar: []
    });
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    expect(request.request.headers.get('Content-Type')).toBe('application/json');
    request.flush({ success: true });
  });

  it('publica una versión de formulario', () => {
    service.publicarVersionFormulario(10).subscribe();

    const request = http.expectOne(`${apiUrl}/formularios/10/publicar`);
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true });
  });

  it('cambia la vigencia de una versión', () => {
    service.cambiarVigenciaFormulario(10, false).subscribe();

    const request = http.expectOne(req => req.url === `${apiUrl}/formularios/10/estado`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.params.get('vigente')).toBe('false');
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true });
  });

  it('obtiene una evaluación por identificador', () => {
    const observer = vi.fn();
    service.obtenerEvaluacion(15).subscribe(observer);

    const request = http.expectOne(`${apiUrl}/evaluaciones/15`);
    expect(request.request.method).toBe('GET');
    request.flush({ success: true, datos: { evaId: 15 } });
    expect(observer).toHaveBeenCalledWith({ evaId: 15 });
  });

  it('actualiza una evaluación con confirmación', () => {
    const dto = {
      evaId: 15,
      evaRiesgoId: 5,
      evaVersionId: 10,
      evaEstado: 'BORRADOR',
      evaDataJson: '{}',
      evaFechaEval: '2026-08-03T10:00:00',
      evaUsrEval: 1,
      evaVersionRow: 2,
      evaActivo: true
    };

    service.actualizarEvaluacion(15, dto).subscribe();

    const request = http.expectOne(`${apiUrl}/evaluaciones/15`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(dto);
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true });
  });

  it('transiciona sin motivo cuando no se proporciona', () => {
    service.transicionarEvaluacion(15, 'EN_REVISION').subscribe();

    const request = http.expectOne(req => req.url === `${apiUrl}/evaluaciones/15/transiciones`);
    expect(request.request.params.get('nuevoEstado')).toBe('EN_REVISION');
    expect(request.request.params.has('motivo')).toBe(false);
    request.flush({ success: true });
  });

  it('obtiene el historial de flujos de una evaluacion', () => {
    const observer = vi.fn();
    service.obtenerFlujos(15).subscribe(observer);

    const request = http.expectOne(`${apiUrl}/evaluaciones/15/flujos`);
    expect(request.request.context.get(HTTP_ERROR_SCOPE)).toBe('local');
    request.flush({ success: true, datos: [{ fluId: 1, fluEstado: 'APROBADA' }] });
    expect(observer).toHaveBeenCalledWith([{ fluId: 1, fluEstado: 'APROBADA' }]);
  });

  it('consulta estado y destinos permitidos desde el backend con scope local', () => {
    const observer = vi.fn();
    service.obtenerTransicionesEvaluacion(15).subscribe(observer);

    const request = http.expectOne(`${apiUrl}/evaluaciones/15/transiciones-permitidas`);
    expect(request.request.method).toBe('GET');
    expect(request.request.context.get(HTTP_ERROR_SCOPE)).toBe('local');
    request.flush({ success: true, datos: { estadoActual: 'EN_REVISION', destinosPermitidos: ['OBSERVADA', 'APROBADA', 'RECHAZADA'] } });
    expect(observer).toHaveBeenCalledWith({ estadoActual: 'EN_REVISION', destinosPermitidos: ['OBSERVADA', 'APROBADA', 'RECHAZADA'] });
  });

  it('vincula evidencia con el contrato unico', () => {
    const dto = { evidenciaId: 8, tipoEntidad: 'evaluacion' as const, entidadId: 15 };
    service.vincularEvidencia(dto).subscribe();

    const request = http.expectOne(`${apiUrl}/evidencias/vinculos`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(dto);
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true });
  });

  it('elimina una evidencia huérfana con confirmación', () => {
    service.eliminarEvidenciaHuerfana(8).subscribe();

    const request = http.expectOne(`${apiUrl}/evidencias/8`);
    expect(request.request.method).toBe('DELETE');
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true });
  });

  it('consulta la política institucional de evidencias', () => {
    const observer = vi.fn();
    service.obtenerPoliticaEvidencias().subscribe(observer);

    const request = http.expectOne('http://localhost:5043/api/listas/evidencias/politica');
    request.flush({ success: true, datos: { maximoMb: 10 } });
    expect(observer).toHaveBeenCalledWith({ maximoMb: 10 });
  });
  it('administra familias, riesgos y borradores con los contratos HTTP confirmados', () => {
    service.obtenerFamiliaFormularioPorId(3).subscribe();
    let request = http.expectOne(`${apiUrl}/familias/3`);
    expect(request.request.method).toBe('GET');
    request.flush({ success: true, datos: { famId: 3 } });

    service.crearFamiliaFormulario({ famCodigo: 'FORM_B', famNombre: 'Formulario B', famDescripcion: '' }).subscribe();
    request = http.expectOne(`${apiUrl}/familias`);
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get(CONFIRMACION_CAMBIOS_HEADER)).toBe('1');
    request.flush({ success: true, datos: 3 });

    service.actualizarFamiliaFormulario(3, { famNombre: 'Formulario actualizado', famDescripcion: 'Detalle', famActivo: true }).subscribe();
    request = http.expectOne(`${apiUrl}/familias/3`);
    expect(request.request.method).toBe('PUT');
    request.flush({ success: true });

    service.desactivarFamiliaFormulario(3).subscribe();
    request = http.expectOne(`${apiUrl}/familias/3/desactivar`);
    expect(request.request.method).toBe('PUT');
    request.flush({ success: true });

    service.obtenerRiesgo(9).subscribe();
    request = http.expectOne(`${apiUrl}/riesgos/9`);
    request.flush({ success: true, datos: { rieId: 9 } });

    service.crearBorradorFormulario(3, 'FORM_B', '{"codigoFormulario":"FORM_B","secciones":[]}').subscribe();
    request = http.expectOne(req => req.url === `${apiUrl}/formularios/borrador`);
    expect(request.request.params.get('familiaId')).toBe('3');
    expect(request.request.params.get('codigoFormulario')).toBe('FORM_B');
    expect(request.request.body).toEqual({ codigoFormulario: 'FORM_B', secciones: [] });
    request.flush({ success: true, datos: 21 });

    service.eliminarVersionFormulario(21).subscribe();
    request = http.expectOne(`${apiUrl}/formularios/21`);
    expect(request.request.method).toBe('DELETE');
    request.flush({ success: true });
  });

  it('ejecuta los contratos de mitigacion y monitoreo operativo', () => {
    service.listarControles(4).subscribe();
    let request = http.expectOne(`${apiUrl}/mitigacion/evaluaciones/4/controles`);
    request.flush({ success: true, datos: [] });

    service.listarEvaluacionesControl(1).subscribe();
    request = http.expectOne(`${apiUrl}/mitigacion/controles/1/evaluaciones`);
    request.flush({ success: true, datos: [] });

    service.listarPlanes(4).subscribe();
    request = http.expectOne(`${apiUrl}/mitigacion/evaluaciones/4/planes`);
    request.flush({ success: true, datos: [] });

    service.listarActividades(2).subscribe();
    request = http.expectOne(`${apiUrl}/mitigacion/planes/2/actividades`);
    request.flush({ success: true, datos: [] });

    service.listarAlertas(4).subscribe();
    request = http.expectOne(`${apiUrl}/monitoreo/evaluaciones/4/alertas`);
    request.flush({ success: true, datos: [] });

    service.cambiarEstadoAlerta(4, 'INACTIVO').subscribe();
    request = http.expectOne(`${apiUrl}/monitoreo/alertas/4/estado`);
    expect(request.request.body).toEqual({ aleEstado: 'INACTIVO' });
    request.flush({ success: true });

    service.listarAutomonitoreo(4).subscribe();
    request = http.expectOne(`${apiUrl}/monitoreo/evaluaciones/4/automonitoreo`);
    request.flush({ success: true, datos: [] });

    service.obtenerResumenOperativo().subscribe();
    request = http.expectOne(`${apiUrl}/monitoreo/resumen`);
    request.flush({ success: true, datos: { totalAlertas: 0 } });
  });

  it('descarga ambos formatos del consolidado', () => {
    service.descargarConsolidadoExcel().subscribe();
    let request = http.expectOne(`${apiUrl}/reportes/consolidado.xlsx`);
    expect(request.request.responseType).toBe('blob');
    request.flush(new Blob(['excel']));

    service.descargarConsolidadoPdf().subscribe();
    request = http.expectOne(`${apiUrl}/reportes/consolidado.pdf`);
    expect(request.request.responseType).toBe('blob');
    request.flush(new Blob(['pdf']));
  });
});
