import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { CampoFormulario, EvaluacionRiesgoDto, EvaluacionRiesgoResumenDto, VersionFormularioDto } from '../../models/matrices-riesgos.models';
import { ControlRiesgoDto } from '../../models/matrices-riesgos-fase11.models';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { MATRIX_BLOCK_2_FIELDS, MATRIX_BLOCK_3_FIELDS, MATRIX_BLOCK_4_FIELDS, MATRIX_BLOCK_5_FIELDS } from '../../models/matriz-institucional.contract';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosComponent', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let service: {
    obtenerVersionVigenteFormulario: ReturnType<typeof vi.fn>;
    obtenerVersionFormulario: ReturnType<typeof vi.fn>;
    metodologiaVigente: ReturnType<typeof vi.fn>;
    metodologiaPorVersion: ReturnType<typeof vi.fn>;
    obtenerEvaluacion: ReturnType<typeof vi.fn>;
    obtenerProyeccionInstitucional: ReturnType<typeof vi.fn>;
    obtenerRiesgo: ReturnType<typeof vi.fn>;
    listarControles: ReturnType<typeof vi.fn>;
    listarPlanes: ReturnType<typeof vi.fn>;
    listarAlertas: ReturnType<typeof vi.fn>;
    listarAutomonitoreo: ReturnType<typeof vi.fn>;
    obtenerMitigacionBloque4: ReturnType<typeof vi.fn>;
    obtenerBloque6: ReturnType<typeof vi.fn>;
    listarRiesgos: ReturnType<typeof vi.fn>;
    listarRiesgosPaginados: ReturnType<typeof vi.fn>;
    listarEvaluaciones: ReturnType<typeof vi.fn>;
    obtenerConsolidado: ReturnType<typeof vi.fn>;
    obtenerConsolidadoPaginado: ReturnType<typeof vi.fn>;
    listarEvaluacionesConsolidadas: ReturnType<typeof vi.fn>;
    listarHistorialVersionesFormulario: ReturnType<typeof vi.fn>;
    listarFamiliasFormulario: ReturnType<typeof vi.fn>;
    listarFamiliasFormularioPaginadas: ReturnType<typeof vi.fn>;
    obtenerFamiliaFormularioPorId: ReturnType<typeof vi.fn>;
    crearFamiliaFormulario: ReturnType<typeof vi.fn>;
    actualizarFamiliaFormulario: ReturnType<typeof vi.fn>;
    desactivarFamiliaFormulario: ReturnType<typeof vi.fn>;
    crearEvaluacion: ReturnType<typeof vi.fn>;
    guardarBorradorEvaluacion: ReturnType<typeof vi.fn>;
    actualizarBorradorEvaluacion: ReturnType<typeof vi.fn>;
    actualizarEvaluacion: ReturnType<typeof vi.fn>;
    transicionarEvaluacion: ReturnType<typeof vi.fn>;
    obtenerTransicionesEvaluacion: ReturnType<typeof vi.fn>;
    obtenerCatalogoEstadosEvaluacion: ReturnType<typeof vi.fn>;
    obtenerFlujos: ReturnType<typeof vi.fn>;
    crearBorradorFormulario: ReturnType<typeof vi.fn>;
    actualizarBorradorFormulario: ReturnType<typeof vi.fn>;
    clonarVersionFormulario: ReturnType<typeof vi.fn>;
    cargarEvidencia: ReturnType<typeof vi.fn>;
    vincularEvidencia: ReturnType<typeof vi.fn>;
    eliminarEvidenciaHuerfana: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    service = {
      listarFamiliasFormulario: vi.fn().mockReturnValue(of([
        { famId: 1, famCodigo: 'MATRIZ_RIESGOS_LAFT', famNombre: 'Matriz de Riesgos LAFT', famDescripcion: '', famActivo: true }
      ])),
      listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [{ famId: 1, famCodigo: 'MATRIZ_RIESGOS_LAFT', famNombre: 'Matriz de Riesgos LAFT', famDescripcion: '', famActivo: true }], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1, totales: { totalFamilias: 1, activas: 1, inactivas: 0, archivadas: 0, totalVersiones: 0 } })),
      obtenerFamiliaFormularioPorId: vi.fn().mockReturnValue(of({
        famId: 1,
        famCodigo: 'MATRIZ_RIESGOS_LAFT',
        famNombre: 'Matriz de Riesgos LAFT',
        famDescripcion: '',
        famActivo: true,
        famFechaCreacion: '2026-08-01T00:00:00',
        totalVersiones: 0,
        tieneVersionVigente: false
      })),
      crearFamiliaFormulario: vi.fn().mockReturnValue(of(2)),
      actualizarFamiliaFormulario: vi.fn().mockReturnValue(of(true)),
      desactivarFamiliaFormulario: vi.fn().mockReturnValue(of(true)),
      obtenerVersionVigenteFormulario: vi.fn().mockReturnValue(of({
        verId: 10,
        verFamiliaId: 1,
        verCodigo: 'FORM_A',
        verVersion: 2,
        verJson: JSON.stringify({
          codigoFormulario: 'FORM_A',
          nombreFormulario: 'Formulario A',
          secciones: [{
            clave: 'identificacion',
            titulo: 'Identificación',
            orden: 1,
            campos: [{
              clave: 'area_principal',
              etiqueta: 'Área principal',
              tipo: 'texto',
              obligatorio: true,
              soloLectura: false
            }]
          }]
        }),
        verHash: 'hash',
        verEstado: 'PUBLISHED',
        verVigente: true,
        verFechaCreacion: '2026-08-03T10:00:00',
        verUsrCreacion: 1
      })),
      obtenerVersionFormulario: vi.fn().mockImplementation((id: number) => of({
        verId: id,
        verFamiliaId: 1,
        verCodigo: 'FORM_A',
        verVersion: 2,
        verJson: JSON.stringify({
          codigoFormulario: 'FORM_A',
          nombreFormulario: 'Formulario A',
          secciones: [{
            clave: 'identificacion',
            titulo: 'Identificación',
            orden: 1,
            campos: [{
              clave: 'area_principal',
              etiqueta: 'Área principal',
              tipo: 'texto',
              obligatorio: true,
              soloLectura: false
            }]
          }]
        }),
        verHash: 'hash',
        verEstado: 'DRAFT',
        verVigente: false,
        verFechaCreacion: '2026-08-03T10:00:00',
        verUsrCreacion: 1
      })),
      obtenerEvaluacion: vi.fn().mockReturnValue(of({
        evaId: 20,
        evaRiesgoId: 5,
        evaVersionId: 10,
        evaEstado: 'BORRADOR',
        evaDataJson: '{"area_principal":"Cumplimiento"}',
        evaFechaEval: '2026-08-14T00:00:00',
        evaUsrEval: 1,
        evaVersionRow: 1,
        evaActivo: true
      })),
      obtenerProyeccionInstitucional: vi.fn().mockReturnValue(of({
        evaluationId: 20,
        riskCode: 'R-005',
        fields: Array.from({ length: 82 }, (_, index) => ({
          fieldNumber: index + 1,
          fieldKey: `field_${index + 1}`,
          fieldLabel: `Field ${index + 1}`,
          valueType: 'text',
          value: null,
          state: 'OPERATIONAL_PENDING',
          source: 'fixture',
        })),
      })),
      obtenerRiesgo: vi.fn().mockReturnValue(of({ rieId: 5, rieCodigo: 'R-005', rieNombre: 'Riesgo institucional', rieDescripcion: 'Evaluación', rieActivo: true, rieUsrCreacion: 1, rieFechaCreacion: '2026-08-07T08:00:00' })),
      listarControles: vi.fn().mockReturnValue(of([])),
      listarPlanes: vi.fn().mockReturnValue(of([])),
      listarAlertas: vi.fn().mockReturnValue(of([])),
      listarAutomonitoreo: vi.fn().mockReturnValue(of([])),
      obtenerMitigacionBloque4: vi.fn().mockReturnValue(of({ cantidadAcciones: 0, planes: [] })),
      obtenerBloque6: vi.fn().mockReturnValue(of({ senalesAlerta: [], estadoRiesgo: null, controles: [], observacionesArea: null, observacionesUgr: null, puedeEditarObservacionesArea: false, puedeEditarObservacionesUgr: false })),
      metodologiaPorVersion: vi.fn().mockReturnValue(of({
        versionFormularioId: 10,
        codigo: 'FORM_A',
        version: 2,
        secciones: [],
        catalogos: [],
        reglas: []
      })),
      metodologiaVigente: vi.fn().mockReturnValue(of({
        versionFormularioId: 10,
        codigo: 'FORM_A',
        version: 2,
        secciones: [],
        catalogos: [],
        reglas: [{ codigo: 'CALCULO_VRI_VRR', version: '1.0', algoritmoId: 'MATRICES_VRI_ADITIVO_1_9' }]
      })),
      listarRiesgos: vi.fn().mockReturnValue(of([{
        rieId: 5,
        rieCodigo: 'R-005',
        rieNombre: 'Riesgo institucional',
        rieActivo: true,
        rieUsrCreacion: 1,
        rieFechaCreacion: '2026-08-07T08:00:00'
      }])),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [{
        rieId: 5,
        rieCodigo: 'R-005',
        rieNombre: 'Riesgo institucional',
        rieActivo: true,
        rieUsrCreacion: 1,
        rieFechaCreacion: '2026-08-07T08:00:00'
      }], pagina: 1, tamanoPagina: 200, totalRegistros: 1, totalPaginas: 1 })),
      listarEvaluaciones: vi.fn().mockReturnValue(of({
        items: [],
        pagina: 1,
        registrosPorPagina: 10,
        totalRegistros: 0,
        totalPaginas: 0
      })),
obtenerConsolidado: vi.fn().mockReturnValue(of([])),
      obtenerConsolidadoPaginado: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRiesgos: 0, totalConEvaluacionOficial: 0, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } })),
      listarEvaluacionesConsolidadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 0, totalRiesgos: 0, totalRegistros: 0, totalPaginas: 0, modoAplicado: 'PREDETERMINADA', familiaResueltaId: 1, familiaResueltaCodigo: 'MATRIZ_RIESGOS_LAFT', familiaResueltaNombre: 'Matriz LAFT', sinFamiliaPredeterminada: false, versionResueltaId: null, opciones: { familias: [], versiones: [], registradores: [] } })),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([])),
      crearEvaluacion: vi.fn().mockReturnValue(of(20)),
      guardarBorradorEvaluacion: vi.fn().mockReturnValue(of(20)),
      actualizarBorradorEvaluacion: vi.fn().mockReturnValue(of({ success: true })),
      actualizarEvaluacion: vi.fn().mockReturnValue(of({ success: true })),
      transicionarEvaluacion: vi.fn().mockReturnValue(of({ success: true })),
      obtenerTransicionesEvaluacion: vi.fn().mockReturnValue(of({ estadoActual: 'BORRADOR', destinosPermitidos: ['APROBADA', 'CERRADA', 'EN_REVISION', 'OBSERVADA', 'RECHAZADA'] })),
      obtenerCatalogoEstadosEvaluacion: vi.fn().mockReturnValue(of([
        { codigo: 'APROBADA', etiqueta: 'Aprobada' }, { codigo: 'BORRADOR', etiqueta: 'Borrador' },
        { codigo: 'CERRADA', etiqueta: 'Cerrada' }, { codigo: 'EN_REVISION', etiqueta: 'En revisión' },
        { codigo: 'OBSERVADA', etiqueta: 'Observada' }, { codigo: 'RECHAZADA', etiqueta: 'Rechazada' }
      ])),
      obtenerFlujos: vi.fn().mockReturnValue(of([])),
      crearBorradorFormulario: vi.fn().mockReturnValue(of(21)),
      actualizarBorradorFormulario: vi.fn().mockReturnValue(of({ success: true })),
      clonarVersionFormulario: vi.fn().mockReturnValue(of(22)),
      cargarEvidencia: vi.fn().mockReturnValue(of({ eviId: 32 })),
      vincularEvidencia: vi.fn().mockReturnValue(of({ success: true })),
      eliminarEvidenciaHuerfana: vi.fn().mockReturnValue(of({ success: true }))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: AuthService, useValue: { tieneRol: vi.fn().mockReturnValue(true) } },
        { provide: MatricesRiesgosService, useValue: service },
       { provide: CalculoConfiguracionService, useValue: { listarFormulas: vi.fn().mockReturnValue(of([])), reemplazarFormulaUsos: vi.fn().mockReturnValue(of({ success: true })) } },
       { provide: InstitutionalConfirmationService, useValue: { confirm: vi.fn().mockResolvedValue(true) } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('crea el componente y carga la versión dinámica y los riesgos reales', () => {
    expect(component).toBeTruthy();
    expect(service.obtenerVersionVigenteFormulario).toHaveBeenCalled();
    expect(service.metodologiaVigente).toHaveBeenCalled();
    expect(service.listarRiesgosPaginados).toHaveBeenCalledWith(false, 1, 200);
    expect(component.versionVigente()?.verId).toBe(10);
    expect(component.riesgos()[0].rieCodigo).toBe('R-005');
  });

  it('carga controles de forma aislada y protege la Matriz completa ante respuestas tardías', () => {
    const responseA = new Subject<ControlRiesgoDto[]>();
    const responseB = new Subject<ControlRiesgoDto[]>();
    service.listarControles.mockReturnValueOnce(responseA).mockReturnValueOnce(responseB);
    const evaluacion = (evaId: number): EvaluacionRiesgoResumenDto => ({
      evaId, evaRiesgoId: 5, riesgoCodigo: 'R-005', riesgoNombre: 'Riesgo institucional', evaVersionId: 10,
      versionCodigo: 'FORM_A', versionNumero: 2, estado: 'BORRADOR', evaEstado: 'BORRADOR',
      fechaEval: '2026-08-14T00:00:00'
    });

    component.abrirMatrizCompleta(evaluacion(20));
    component.abrirMatrizCompleta(evaluacion(21));
    responseB.next([{ conId: 2, conEvaluacionId: 21, conTipo: 'DETECTIVO', conDescripcion: 'B', conAutomatizacion: 'SEMIAUTOMATICO', conEstado: 'ACTIVO' }]);
    responseA.next([{ conId: 1, conEvaluacionId: 20, conTipo: 'PREVENTIVO', conDescripcion: 'A', conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' }]);

    expect(component.controlesMatrizCompleta().map(control => control.conEvaluacionId)).toEqual([21]);
    expect(component.controlesPorTipo('DETECTIVO')).toHaveLength(1);
    expect(component.controlesPorTipo('PREVENTIVO')).toHaveLength(0);
  });

  it('vincula metodología a la versión de cada evaluación y descarta respuestas tardías', () => {
    const methodologyA = new Subject<{ versionFormularioId: number; codigo: string; version: number; secciones: never[]; catalogos: { codigo: string; nombre: string; elementos: { codigo: string; valor: string; orden: number }[] }[]; reglas: never[] }>();
    const methodologyB = new Subject<typeof methodologyA extends Subject<infer T> ? T : never>();
    service.obtenerEvaluacion.mockImplementation((id: number) => of({
      evaId: id, evaRiesgoId: 5, evaVersionId: id === 20 ? 10 : 11, evaEstado: 'BORRADOR',
      evaDataJson: '{"escala_preventivo":"ESCALA_B"}', evaDataCalcJson: '{}', evaFechaEval: '', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockImplementation((versionId: number) => versionId === 10 ? methodologyA : methodologyB);
    const resumen = (evaId: number, evaVersionId: number): EvaluacionRiesgoResumenDto => ({
      evaId, evaRiesgoId: 5, riesgoCodigo: 'R-005', riesgoNombre: 'Riesgo', evaVersionId,
      versionCodigo: 'FORM', versionNumero: evaVersionId, estado: 'BORRADOR', fechaEval: ''
    });

    component.abrirMatrizCompleta(resumen(20, 10));
    component.abrirMatrizCompleta(resumen(21, 11));
    methodologyB.next({ versionFormularioId: 11, codigo: 'FORM_B', version: 11, secciones: [], catalogos: [{
      codigo: 'CAT_EFECTIVIDAD_ESCALA', nombre: 'Escalas B', elementos: [{ codigo: 'ESCALA_B', valor: 'Etiqueta B', orden: 1 }]
    }], reglas: [] });
    methodologyA.next({ versionFormularioId: 10, codigo: 'FORM_A', version: 10, secciones: [], catalogos: [{
      codigo: 'CAT_EFECTIVIDAD_ESCALA', nombre: 'Escalas A', elementos: [{ codigo: 'ESCALA_A', valor: 'Etiqueta A', orden: 1 }]
    }], reglas: [] });

    expect(service.metodologiaPorVersion).toHaveBeenCalledWith(10);
    expect(service.metodologiaPorVersion).toHaveBeenCalledWith(11);
    expect(component.metodologiaMatrizCompleta()?.versionFormularioId).toBe(11);
    expect(component.catalogoEscalaEfectividad()?.elementos[0].valor).toBe('Etiqueta B');
    expect(component.valorCampoControl(MATRIX_BLOCK_2_FIELDS.find(field => field.ordinal === 21)!)).toBe('Etiqueta B');
  });

  it('presenta porcentajes históricos V1 y ratios runtime con unidad explícita, sin inferencia', () => {
    const field = (ordinal: number) => MATRIX_BLOCK_2_FIELDS.find(item => item.ordinal === ordinal)!;
    component.evaluacionResumenSeleccionada.set({ evaId: 20, evaRiesgoId: 5, riesgoCodigo: 'R-005', riesgoNombre: 'Riesgo', evaVersionId: 10, versionCodigo: 'V1', versionNumero: 1, estado: 'CERRADA', fechaEval: '' });
    component.evaluacionSeleccionada.set({ evaId: 20, evaRiesgoId: 5, evaVersionId: 10, evaEstado: 'CERRADA', evaDataJson: '{"controles_preventivo":90,"controles_detectivo":50,"controles_correctivo":0}', evaDataCalcJson: '{"etp":90}', evaFechaEval: '', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true });
    component.respuestas.set({ controles_preventivo: 90, controles_detectivo: 50, controles_correctivo: 0 });

    expect(component.valorCampoControl(field(21))).toBe('Sin dato');
    expect(component.valorCampoControl(field(22))).toBe('Sin dato');
    expect(component.valorCampoControl(field(23))).toBe('90%');
    expect(component.valorCampoControl(field(27))).toBe('50%');
    expect(component.valorCampoControl(field(31))).toBe('0%');
    expect(component.valorCampoControl(field(33))).toBe('90%');
    expect(component.formatearPorcentajeRuntime0A1(0.9)).toBe('90%');
    expect(component.formatearPorcentajeRuntime0A1(null)).toBe('—');
    expect(component.formatearPorcentajeRuntime0A1('')).toBe('—');
  });

  it('distingue valor real cero/falso, ausencia y no aplicabilidad desde la proyección canónica', () => {
    component.proyeccionMatrizCompleta.set({
      evaluationId: 20,
      riskCode: 'R-005',
      fields: [
        { fieldNumber: 21, fieldKey: 'escala_preventivo', fieldLabel: 'Escala', valueType: 'number', value: 0, state: 'VALUE', source: 'fixture' },
        { fieldNumber: 22, fieldKey: 'nivel_control_preventivo', fieldLabel: 'Nivel', valueType: 'boolean', value: false, state: 'VALUE', source: 'fixture' },
        { fieldNumber: 25, fieldKey: 'escala_detectivo', fieldLabel: 'Escala', valueType: 'text', value: null, state: 'LEGIT_BLANK', source: 'fixture' },
        { fieldNumber: 27, fieldKey: 'porcentaje_control_detectivo', fieldLabel: 'Porcentaje', valueType: 'number', value: null, state: 'NOT_APPLICABLE', source: 'fixture' }
      ]
    });

    expect(component.valorCampoControl(MATRIX_BLOCK_2_FIELDS.find(field => field.ordinal === 21)!)).toBe('0');
    expect(component.valorCampoControl(MATRIX_BLOCK_2_FIELDS.find(field => field.ordinal === 22)!)).toBe('false');
    expect(component.valorCampoControl(MATRIX_BLOCK_2_FIELDS.find(field => field.ordinal === 25)!)).toBe('Sin dato');
    expect(component.valorCampoControl(MATRIX_BLOCK_2_FIELDS.find(field => field.ordinal === 27)!)).toBe('No aplica');
  });

  it('refreshes workflow state from canonical detail and renders the 82-field projection', () => {
    service.obtenerEvaluacion.mockReturnValue(of({
      evaId: 20,
      evaRiesgoId: 5,
      evaVersionId: 10,
      evaEstado: 'APROBADA',
      evaDataJson: '{}',
      evaDataCalcJson: '{}',
      evaFechaEval: '2026-10-20T10:47:00',
      evaUsrEval: 1,
      evaVersionRow: 2,
      evaActivo: true,
    }));
    component.abrirMatrizCompleta({
      evaId: 20,
      evaRiesgoId: 5,
      riesgoCodigo: 'R-005',
      riesgoNombre: 'Institutional risk',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'BORRADOR',
      evaEstado: 'BORRADOR',
      fechaEval: '2026-08-14T00:00:00',
    });
    fixture.detectChanges();

    expect(component.evaluacionResumenSeleccionada()?.estado).toBe('APROBADA');
    expect(component.proyeccionMatrizCompleta()?.fields).toHaveLength(82);
    const renderedFields = [...fixture.nativeElement.querySelectorAll('[data-matrix-field]')]
      .map((element: Element) => Number(element.getAttribute('data-matrix-field')));
    expect(new Set(renderedFields).size).toBe(82);
    expect(component.matrizCompletaError()).toBeNull();
  });

  it('shows the actual read error for HTTP 409 without reporting an edit conflict', () => {
    service.obtenerProyeccionInstitucional.mockReturnValue(throwError(() => ({
      status: 409,
      error: { success: false, mensaje: 'Read projection data is incompatible with its contract.' },
    })));
    component.abrirMatrizCompleta({
      evaId: 20,
      evaRiesgoId: 5,
      riesgoCodigo: 'R-005',
      riesgoNombre: 'Institutional risk',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'APROBADA',
      evaEstado: 'APROBADA',
      fechaEval: '2026-10-20T10:47:00',
    });
    fixture.detectChanges();

    expect(component.matrizCompletaError()).toBe('Read projection data is incompatible with its contract.');
    expect(fixture.nativeElement.querySelector('[data-matrix-view="complete"] [role="alert"]')?.textContent)
      .toContain('incompatible');
    expect(component.matrizCompletaError()).not.toContain('modified by another session');
  });
  it('normaliza mojibake del catálogo maestro de riesgos antes de renderizarlo', () => {
    const bad = '\u00EF\u00BF\u00BD';
    service.listarRiesgosPaginados.mockReturnValue(of({
      items: [{
        rieId: 24,
        rieCodigo: 'RCUMP-COMPRAS-24',
        rieNombre: `Registro de proveedores con informaci${bad}n inconsistente`,
        rieDescripcion: `Evaluaci${bad}n t${bad}cnica del proveedor`,
        rieActivo: true,
        rieUsrCreacion: 1,
        rieFechaCreacion: '2026-08-07T08:00:00'
      }],
      pagina: 1,
      tamanoPagina: 200,
      totalRegistros: 1,
      totalPaginas: 1
    }));

    component.cargarRiesgos();

    expect(component.riesgos()[0].rieNombre).toBe('Registro de proveedores con información inconsistente');
    expect(component.riesgos()[0].rieDescripcion).toBe('Evaluación técnica del proveedor');
  });

  it('lee el cálculo protegido y asigna campos relacionales a su bloque por identidad canónica', () => {
    const field: CampoFormulario = {
      campoCanonicoId: 34, clave: 'riesgo_residual_descripcion', etiqueta: 'Riesgo Residual',
      tipo: 'formula', obligatorio: false, soloLectura: true, persistirRespuesta: false
    };
    component.calculoPreview.set({
      listo: true, evaDataCalcJson: '{"riesgo_residual_descripcion":"Resultado oficial"}',
      evaVri: null, evaEtp: null, evaVrr: null, obligatoriosPendientes: []
    });
    expect(component.valorRespuesta(field)).toBe('Resultado oficial');
    component.actualizarRespuesta(field, 'Entrada manual');
    expect(component.respuestas()[field.clave]).toBeUndefined();

    const monitoring = {
      campoCanonicoId: 74, clave: 'evidencias_control_preventivo', etiqueta: 'Evidencias',
      tipo: 'texto', obligatorio: false, soloLectura: true, persistirRespuesta: false
    };
    component.versionVigente.set({
      ...component.versionVigente()!,
      verJson: JSON.stringify({ secciones: [{ clave: 'a', titulo: 'A', campos: [monitoring] }] })
    });
    component.bloqueEvaluacionActual.set(1);
    expect(component.camposDeBloqueActual()).toEqual([]);
    component.bloqueEvaluacionActual.set(6);
    expect(component.camposDeBloqueActual().map(campo => campo.campoCanonicoId)).toEqual([74]);
  });

  it('proyecta automáticamente los campos maestros 8/9 y los considera al validar guardado', () => {
    component.riesgos.set([{
      rieId: 5,
      rieCodigo: 'R-005',
      rieNombre: 'Riesgo maestro MP01',
      rieDescripcion: 'Descripción oficial del riesgo MP01',
      rieActivo: true,
      rieUsrCreacion: 1,
      rieFechaCreacion: '2026-08-07T08:00:00'
    }]);
    component.seleccionarRiesgoNuevaEvaluacion(5);

    const campo8: CampoFormulario = {
      campoCanonicoId: 8,
      clave: 'rieNombre',
      etiqueta: 'Riesgo Inherente',
      tipo: 'texto',
      obligatorio: true,
      soloLectura: true
    };
    const campo9: CampoFormulario = {
      campoCanonicoId: 9,
      clave: 'rieDescripcion',
      etiqueta: 'Evaluación',
      tipo: 'texto-largo',
      obligatorio: false,
      soloLectura: true
    };

    component.riesgoId.set(0);
    expect(component.valorRespuesta(campo8)).toBeNull();
    expect(component.valorRespuesta(campo9)).toBeNull();
    component.riesgoId.set(5);

    expect(component.valorRespuesta(campo8)).toBe('Riesgo maestro MP01');
    expect(component.valorRespuesta(campo9)).toBe('Descripción oficial del riesgo MP01');

    const versionActual = component.versionVigente();
    expect(versionActual).not.toBeNull();
    component.versionVigente.set({
      ...versionActual!,
      verJson: JSON.stringify({ secciones: [{ clave: 'riesgo', titulo: 'Riesgo', campos: [campo8, campo9] }] })
    });
    component.respuestas.set({});
    expect(component.puedeGuardar()).toBe(true);

    component.riesgoId.set(0);
    expect(component.puedeGuardar()).toBe(false);
  });

  it('construye secciones y campos desde la versión del formulario', () => {
    expect(component.secciones()).toHaveLength(1);
    expect(component.secciones()[0].campos[0].clave).toBe('area_principal');
    expect(component.totalCampos()).toBe(1);
  });

  it('bloquea el guardado hasta seleccionar un riesgo real y completar campos obligatorios', () => {
    component.nuevaEvaluacion();
    component.seleccionarFamilia('MATRIZ_RIESGOS_LAFT');
    expect(component.puedeGuardar()).toBe(false);

    component.riesgoId.set(5);
    component.actualizarRespuesta(component.secciones()[0].campos[0], 'Cumplimiento');

    expect(component.puedeGuardar()).toBe(true);
  });

  it('crea una evaluación enviando respuestas dinámicas', async () => {
    component.nuevaEvaluacion();
    component.seleccionarFamilia('MATRIZ_RIESGOS_LAFT');
    component.riesgoId.set(5);
    component.actualizarRespuesta(component.secciones()[0].campos[0], 'Cumplimiento');
    await component.guardarEvaluacion();

    expect(service.crearEvaluacion).toHaveBeenCalledWith(expect.objectContaining({
      evaRiesgoId: 5,
      evaVersionId: 10,
      evaDataJson: JSON.stringify({ area_principal: 'Cumplimiento' })
    }));
  });

  it('no expone formularios ni cálculos locales retirados', () => {
    const instancia = component as unknown as Record<string, unknown>;
    expect('nuevaMatriz' in instancia).toBe(false);
    expect('criteriosForm' in instancia).toBe(false);
    expect('nivelResidualLocal' in instancia).toBe(false);
  });

  it('delega creación y edición en modales standalone y permite desactivar familias', () => {
    component.abrirModalCrearFamilia();
    expect(document.body.querySelector('app-familia-crear-modal')).not.toBeNull();
    expect(component.modalFamiliaAbierto()).toBe(false);
    component.cerrarModalCrearFamilia();
    expect(document.body.querySelector('app-familia-crear-modal')).toBeNull();

    const familia = component.familias()[0];
    vi.spyOn(component, 'esAdministrador').mockReturnValue(true);
    component.abrirModalEditarFamilia(familia);
    expect(document.body.querySelector('app-familia-editar-modal')).not.toBeNull();
    expect(component.modalFamiliaAbierto()).toBe(false);
    component.cerrarModalEditarFamilia();
    expect(document.body.querySelector('app-familia-editar-modal')).toBeNull();

    component.desactivarFamilia(familia);
    expect(service.desactivarFamiliaFormulario).toHaveBeenCalledWith(1, 'local');
  });

  it('navega por pestanas con teclado y carga el consolidado al activarlo', () => {
    const evento = new KeyboardEvent('keydown', { key: 'End' });
    const preventDefault = vi.spyOn(evento, 'preventDefault');
    component.onKeydownTab(evento, 'evaluaciones');

    expect(preventDefault).toHaveBeenCalled();
    expect(component.tab()).toBe('plantillas');

    component.seleccionarTab('consolidado');
    expect(component.tab()).toBe('consolidado');
    expect(service.listarEvaluacionesConsolidadas).toHaveBeenCalled();
  });

  it('no repite consolidado ni familias al reabrir pestañas con el mismo contexto', () => {
    service.listarEvaluacionesConsolidadas.mockClear();
    service.listarFamiliasFormularioPaginadas.mockClear();

    component.seleccionarTab('consolidado');
    component.seleccionarTab('evaluaciones');
    component.seleccionarTab('consolidado');
    component.seleccionarTab('plantillas');
    component.seleccionarTab('evaluaciones');
    component.seleccionarTab('plantillas');

    expect(service.listarEvaluacionesConsolidadas).toHaveBeenCalledOnce();
    expect(service.listarFamiliasFormularioPaginadas).not.toHaveBeenCalled();
  });

  it('actualiza el consolidado en segundo plano, conserva la tabla y evita solicitudes duplicadas', () => {
    const respuestaInicial = {
      items: [{
        evaId: 1, evaRiesgoId: 10, riesgoCodigo: 'R-001', riesgoNombre: 'Riesgo Inicial',
        familiaId: 1, familiaCodigo: 'FAM_A', familiaNombre: 'Familia A', familiaActiva: true, familiaArchivada: false,
        evaVersionId: 20, versionCodigo: 'FORM_A', versionNumero: 1, versionEtiqueta: 'v1', versionEstado: 'PUBLISHED', versionVigente: true,
        registradorId: 7, registradorNombre: 'Ana Registradora', registradorEmail: 'ana@ihss.local',
        estado: 'BORRADOR', fechaRegistro: '2026-12-10T10:00:00', tieneProyeccion: true
      }],
      pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 1, totalRiesgos: 1, totalRegistros: 1, totalPaginas: 1,
      modoAplicado: 'PREDETERMINADA', familiaResueltaId: 1, familiaResueltaCodigo: 'FAM_A', familiaResueltaNombre: 'Familia A',
      sinFamiliaPredeterminada: false, versionResueltaId: null, opciones: { familias: [], versiones: [], registradores: [] }
    };
    const respuestaActualizada = {
      ...respuestaInicial,
      items: [{ ...respuestaInicial.items[0], riesgoCodigo: 'R-002', riesgoNombre: 'Riesgo Actualizado' }]
    };
    const refresco = new Subject<typeof respuestaActualizada>();
    service.listarEvaluacionesConsolidadas
      .mockReturnValueOnce(of(respuestaInicial))
      .mockReturnValueOnce(refresco);

    component.seleccionarTab('consolidado');
    fixture.detectChanges();
    expect(component.consolidadoInicializado()).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('R-001');

    component.cargarConsolidado();
    component.cargarConsolidado();
    fixture.detectChanges();

    expect(service.listarEvaluacionesConsolidadas).toHaveBeenCalledTimes(2);
    expect(component.cargandoConsolidado()).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('R-001');
    expect(fixture.nativeElement.textContent).not.toContain('Actualizando consolidado...');

    refresco.next(respuestaActualizada);
    fixture.detectChanges();

    expect(component.cargandoConsolidado()).toBe(false);
    expect(fixture.nativeElement.textContent).toContain('R-002');
    expect(fixture.nativeElement.textContent).not.toContain('R-001');
  });

  it('conserva los registros y muestra un error discreto si falla el refresco', () => {
    const respuestaInicial = {
      items: [{
        evaId: 1, evaRiesgoId: 10, riesgoCodigo: 'R-001', riesgoNombre: 'Riesgo Inicial',
        familiaId: 1, familiaCodigo: 'FAM_A', familiaNombre: 'Familia A', familiaActiva: true, familiaArchivada: false,
        evaVersionId: 20, versionCodigo: 'FORM_A', versionNumero: 1, versionEtiqueta: 'v1', versionEstado: 'PUBLISHED', versionVigente: true,
        registradorId: 7, registradorNombre: 'Ana Registradora', registradorEmail: 'ana@ihss.local',
        estado: 'BORRADOR', fechaRegistro: '2026-12-10T10:00:00', tieneProyeccion: true
      }],
      pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 1, totalRiesgos: 1, totalRegistros: 1, totalPaginas: 1,
      modoAplicado: 'PREDETERMINADA', familiaResueltaId: 1, familiaResueltaCodigo: 'FAM_A', familiaResueltaNombre: 'Familia A',
      sinFamiliaPredeterminada: false, versionResueltaId: null, opciones: { familias: [], versiones: [], registradores: [] }
    };
    service.listarEvaluacionesConsolidadas
      .mockReturnValueOnce(of(respuestaInicial))
      .mockReturnValueOnce(throwError(() => ({ error: { detail: 'No se pudo actualizar' } })));

    component.seleccionarTab('consolidado');
    component.cargarConsolidado();
    fixture.detectChanges();

    expect(component.consolidadoEvaluaciones()).toHaveLength(1);
    expect(component.errorConsolidado()).toBe('No se pudo actualizar');
    expect(fixture.nativeElement.textContent).toContain('R-001');
    expect(fixture.nativeElement.textContent).not.toContain('Actualizando consolidado...');
  });

  it('edita una evaluacion existente en modal, transiciona su estado y recarga sus flujos', () => {
    const resumen: EvaluacionRiesgoResumenDto = {
      evaId: 20,
      evaRiesgoId: 5,
      riesgoCodigo: 'RIE-005',
      riesgoNombre: 'Riesgo 005',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'BORRADOR',
      vri: 3.0,
      vrr: 1.5,
      nivelResidual: 'BAJO',
      fechaEval: '2026-08-14T00:00:00'
    };

    service.obtenerEvaluacion = vi.fn().mockReturnValue(of({
      evaId: 20,
      evaRiesgoId: 5,
      evaVersionId: 10,
      evaEstado: 'BORRADOR',
      evaDataJson: '{"area_principal":"Cumplimiento"}',
      evaFechaEval: '2026-08-14T00:00:00',
      evaUsrEval: 1,
      evaVersionRow: 1,
      evaActivo: true
    }));
    service.metodologiaPorVersion = vi.fn().mockReturnValue(of({
      versionFormularioId: 10,
      codigo: 'FORM_A',
      version: 2,
      secciones: [],
      catalogos: [],
      reglas: []
    }));

    component.editarEvaluacion(resumen);
    fixture.detectChanges();
    expect(component.modalEditarAbierto()).toBe(true);
    const dialog = fixture.nativeElement.querySelector('dialog[aria-labelledby="titulo-modal-editar"]') as HTMLElement | null;
    expect(dialog).not.toBeNull();
    expect(dialog?.textContent?.match(/RIE-005/g) ?? []).toHaveLength(1);
    expect(dialog?.textContent?.match(/Riesgo 005/g) ?? []).toHaveLength(1);
    expect(dialog?.querySelector('#titulo-modal-editar')?.textContent).not.toContain('RIE-005');
    expect(component.riesgoId()).toBe(5);
    expect(component.valorRespuesta(component.secciones()[0].campos[0])).toBe('Cumplimiento');

    component.abrirModalSeguimiento(resumen);
    expect(component.modalSeguimientoAbierto()).toBe(true);
    expect(service.obtenerFlujos).toHaveBeenCalledWith(20);

    component.nuevoEstado = 'EN_REVISION';
    component.motivoTransicion = 'Revision completa';
    component.transicionarEvaluacionModal();
    expect(service.transicionarEvaluacion).toHaveBeenCalledWith(20, 'EN_REVISION', 'Revision completa');
    expect(component.motivoTransicion).toBe('');
  });

  it('guarda un borrador de formulario valido y bloquea JSON invalido', async () => {
    const version = { ...component.versionVigente()!, verVigente: false, verEstado: 'DRAFT' as const };
    component.abrirDefinicion(version);
    component.definicionTecnica = '{invalido';
    await component.guardarDefinicion();
    expect(service.actualizarBorradorFormulario).not.toHaveBeenCalled();
    expect(component.errorFormBuilder()).toBe('La definición del formulario no tiene un formato válido. Revise el contenido e inténtelo nuevamente.');

    component.definicionTecnica = '{"codigoFormulario":"FORM_A","secciones":[]}';
    service.obtenerVersionFormulario.mockReturnValue(of({ ...version, verJson: component.definicionTecnica }));
    await component.guardarDefinicion();
    expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(10, component.definicionTecnica, version.verHash, []);
    expect(component.versionEditando()?.verId).toBe(10);
    expect(component.versionEditando()?.verEstado).toBe('DRAFT');
    expect(component.guardando()).toBe(false);
  });

  it('crea el borrador con los campos 03 y 14 textuales y sin asociación automática', () => {
    component.crearNuevaVersionDesdeDetalle({ famId: 1, famCodigo: 'FORM_NUEVO', famNombre: 'Formulario nuevo' } as never);
    expect(service.crearBorradorFormulario).toHaveBeenCalledWith(
      1,
      'FORM_NUEVO',
      expect.stringContaining('FORM_NUEVO')
    );

    const payload = service.crearBorradorFormulario.mock.calls[0][2] as string;
    const definicion = JSON.parse(payload) as {
      secciones: Array<{ campos: Array<Record<string, unknown>> }>;
      catalogos: Array<{ codigo: string; elementos: Array<Record<string, unknown>> }>;
    };
    expect(definicion.secciones).toHaveLength(1);
    expect(definicion.secciones[0].campos).toHaveLength(2);
    expect(definicion.secciones[0].campos[0]).toMatchObject({
      clave: 'area_principal',
      campoCanonicoId: 3,
      tipo: 'texto',
      obligatorio: true,
      soloLectura: false,
      persistirRespuesta: true,
      permiteValorManual: false
    });
    expect(definicion.secciones[0].campos[1]).toMatchObject({
      clave: 'dueno_riesgo',
      campoCanonicoId: 14,
      tipo: 'texto',
      obligatorio: true,
      soloLectura: false,
      persistirRespuesta: true
    });
    for (const campo of [definicion.secciones[0].campos[1], definicion.secciones[0].campos[0]]) {
      expect('codigoCatalogo' in campo).toBe(false);
      expect('catalogoCodigo' in campo).toBe(false);
      expect('catalogo' in campo).toBe(false);
    }

    const archivo = new File(['evidencia'], 'evidencia.pdf', { type: 'application/pdf' });
    component.seleccionarArchivo({ target: { files: { item: () => archivo } } } as unknown as Event);
    component.cargarYVincularEvidencia({ evaId: 20 } as never);
    expect(service.cargarEvidencia).toHaveBeenCalledWith(archivo);
    expect(service.vincularEvidencia).toHaveBeenCalledWith({
      entidadId: 20,
      evidenciaId: 32,
      tipoEntidad: 'evaluacion'
    });
  });

  it('cubre navegación por teclado en pestañas para todas las teclas (ArrowRight, ArrowLeft, ArrowDown, ArrowUp, Home, tecla no manejada)', () => {
    component.seleccionarTab('evaluaciones');

    const evRight = new KeyboardEvent('keydown', { key: 'ArrowRight' });
    vi.spyOn(evRight, 'preventDefault');
    component.onKeydownTab(evRight, 'evaluaciones');
    expect(component.tab()).toBe('consolidado');

    const evDown = new KeyboardEvent('keydown', { key: 'ArrowDown' });
    vi.spyOn(evDown, 'preventDefault');
    component.onKeydownTab(evDown, 'consolidado');
    expect(component.tab()).toBe('plantillas');

    const evLeft = new KeyboardEvent('keydown', { key: 'ArrowLeft' });
    vi.spyOn(evLeft, 'preventDefault');
    component.onKeydownTab(evLeft, 'plantillas');
    expect(component.tab()).toBe('consolidado');

    const evUp = new KeyboardEvent('keydown', { key: 'ArrowUp' });
    vi.spyOn(evUp, 'preventDefault');
    component.onKeydownTab(evUp, 'consolidado');
    expect(component.tab()).toBe('evaluaciones');

    const evHome = new KeyboardEvent('keydown', { key: 'Home' });
    vi.spyOn(evHome, 'preventDefault');
    component.onKeydownTab(evHome, 'plantillas');
    expect(component.tab()).toBe('evaluaciones');

    const evOther = new KeyboardEvent('keydown', { key: 'Enter' });
    const spyPrevent = vi.spyOn(evOther, 'preventDefault');
    component.onKeydownTab(evOther, 'evaluaciones');
    expect(spyPrevent).not.toHaveBeenCalled();

    // Tab no encontrada en lista
    component.onKeydownTab(evRight, 'invalida' as never);
  });

  it('maneja tecla Escape cerrando modales y editor de definición secuencialmente', () => {
    const ev = new CustomEvent('keydown');
    const spy = vi.spyOn(ev, 'preventDefault');

    // 1. Editor de versión abierto
    component.abrirDefinicion(component.versionVigente()!);
    expect(component.versionEditando()).not.toBeNull();
    component.manejarTeclaEscape(ev);
    expect(spy).toHaveBeenCalled();
    expect(component.versionEditando()).toBeNull();

    // 2. Modal formulario abierto. Los modales standalone gestionan Escape internamente.
  });

  it('cuenta evaluaciones por estado sin distinción de mayúsculas/minúsculas', () => {
    component.evaluaciones.set([
      { evaId: 1, estado: 'BORRADOR' } as never,
      { evaId: 2, estado: 'borrador' } as never,
      { evaId: 3, estado: 'EN_REVISION' } as never
    ]);

    expect(component.contarEvaluacionesPorEstado('BORRADOR')).toBe(2);
    expect(component.contarEvaluacionesPorEstado('en_revision')).toBe(1);
    expect(component.contarEvaluacionesPorEstado('APROBADA')).toBe(0);
  });

  it('valida total de campos completados y estado de puedeGuardar ante diversos tipos de valores', () => {
    component.nuevaEvaluacion();
    component.seleccionarFamilia('MATRIZ_RIESGOS_LAFT');
    component.riesgoId.set(5);

    // Valores nulos, indefinidos, cadenas vacías
    component.respuestas.set({ area_principal: '' });
    expect(component.totalCompletados()).toBe(0);
    expect(component.puedeGuardar()).toBe(false);

    component.respuestas.set({ area_principal: null });
    expect(component.totalCompletados()).toBe(0);
    expect(component.puedeGuardar()).toBe(false);

    component.respuestas.set({ area_principal: {} as unknown as string });
    expect(component.totalCompletados()).toBe(0);
    expect(component.puedeGuardar()).toBe(false);

    component.respuestas.set({ area_principal: 123 });
    expect(component.totalCompletados()).toBe(1);
    expect(component.puedeGuardar()).toBe(true);

    component.respuestas.set({ area_principal: true });
    expect(component.totalCompletados()).toBe(1);
    expect(component.puedeGuardar()).toBe(true);
  });

  it('limpia completamente el contexto dinámico al volver a seleccionar una familia vacía', () => {
    component.nuevaEvaluacion();
    component.seleccionarFamilia('MATRIZ_RIESGOS_LAFT');
    expect(component.versionVigente()).not.toBeNull();
    expect(component.seccionesModal().length).toBeGreaterThan(0);

    component.seleccionarFamilia('');

    expect(component.familiaSeleccionada()).toBe('');
    expect(component.versionVigente()).toBeNull();
    expect(component.metodologia()).toBeNull();
    expect(component.seccionesModal()).toEqual([]);
    expect(component.respuestas()).toEqual({});
    expect(component.riesgoId()).toBe(0);
    expect(component.cargandoFormulario()).toBe(false);
  });

  it('ignora una respuesta tardía de una familia anterior', () => {
    const versionA = component.versionVigente()!;
    const respuestaA = new Subject<VersionFormularioDto>();
    service.obtenerVersionVigenteFormulario
      .mockReturnValueOnce(respuestaA)
      .mockReturnValueOnce(of({ ...versionA, verCodigo: 'FORM_B', verFamiliaId: 2 }));

    component.nuevaEvaluacion();
    component.seleccionarFamilia('FAMILIA_A');
    component.seleccionarFamilia('FAMILIA_B');
    respuestaA.next({ ...versionA, verCodigo: 'FORM_A', verFamiliaId: 1 });

    expect(component.familiaSeleccionada()).toBe('FAMILIA_B');
    expect(component.versionVigente()?.verCodigo).toBe('FORM_B');
  });

  it('bloquea transición de estado cuando nuevoEstado está vacío', () => {
    component.evaluacionResumenSeleccionada.set({
      evaId: 20,
      evaRiesgoId: 5,
      riesgoCodigo: 'RIE-005',
      riesgoNombre: 'Riesgo 005',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'BORRADOR',
      vri: 3.0,
      vrr: 1.5,
      nivelResidual: 'BAJO',
      fechaEval: '2026-08-14T00:00:00'
    });
    component.nuevoEstado = '   ';
    component.transicionarEvaluacionModal();
    expect(service.transicionarEvaluacion).not.toHaveBeenCalled();
    expect(component.errorSeguimiento()).toContain('Seleccione un estado');
  });

  it('extrae definición con fallback seguro cuando verJson está corrupto o es nulo', () => {
    const versionCorrupta = { ...component.versionVigente()!, verJson: 'invalido{' };
    service.obtenerVersionFormulario.mockReturnValueOnce(of(versionCorrupta));
    component.abrirDefinicion(versionCorrupta);
    expect(component.definicionTecnica).toBe('invalido{');
  });

  it('gestiona debounce de búsqueda y filtrado de estado', async () => {
    vi.useFakeTimers();
    component.alCambiarFiltroBuscar('LAFT');
    expect(component.filtroBuscar()).toBe('LAFT');

    vi.advanceTimersByTime(350);
    expect(service.listarEvaluaciones).toHaveBeenCalled();

    component.alCambiarFiltroEstado('APROBADA');
    expect(component.filtroEstado()).toBe('APROBADA');
    vi.useRealTimers();
  });

  it('proyecta y formatea con autoridad de servidor el Bloque 3 (Riesgo Residual y Respuesta, 34–39)', () => {
    expect(component.camposResidualMatriz).toHaveLength(6);
    expect(component.camposResidualMatriz.map(field => field.ordinal)).toEqual([34, 35, 36, 37, 38, 39]);
    expect(component.camposResidualMatriz.map(field => field.label)).toEqual([
      'Riesgo Residual',
      'Frecuencia Residual',
      'Impacto Residual',
      'Valor del Riesgo Residual',
      'Nivel del Riesgo Residual',
      'Respuesta al riesgo'
    ]);
    expect(component.bloquesMatrizPendientes).toEqual([]);

    const field = (ordinal: number) => MATRIX_BLOCK_3_FIELDS.find(item => item.ordinal === ordinal)!;

    // Estado sin evaluación seleccionada -> '—'
    component.evaluacionSeleccionada.set(null);
    component.evaluacionResumenSeleccionada.set(null);
    expect(component.valorCampoResidual(field(34))).toBe('—');
    expect(component.valorCampoResidual(field(35))).toBe('—');
    expect(component.valorCampoResidual(field(36))).toBe('—');
    expect(component.valorCampoResidual(field(37))).toBe('—');
    expect(component.valorCampoResidual(field(38))).toBe('—');
    expect(component.valorCampoResidual(field(39))).toBe('—');

    // Evaluación con cálculos autoritativos de backend
    component.evaluacionResumenSeleccionada.set({
      evaId: 50,
      evaRiesgoId: 10,
      riesgoCodigo: 'R-010',
      riesgoNombre: 'Riesgo de prueba',
      evaVersionId: 2,
      versionCodigo: 'V2',
      versionNumero: 2,
      estado: 'BORRADOR',
      fechaEval: '',
      nivelResidual: 'BAJO'
    });
    component.evaluacionSeleccionada.set({
      evaId: 50,
      evaRiesgoId: 10,
      evaVersionId: 2,
      evaEstado: 'BORRADOR',
      evaDataJson: '{"respuesta_riesgo":"MITIGAR"}',
      evaDataCalcJson: JSON.stringify({
        riesgo_residual_descripcion: 'Descripción residual calculada por F10',
        frecuencia_residual: 2,
        impacto_residual: 1,
        valor_riesgo_residual: 2,
        nivel_riesgo_residual: 'BAJO'
      }),
      evaVri: 6,
      evaVrr: 2,
      evaFechaEval: '',
      evaUsrEval: 1,
      evaVersionRow: 1,
      evaActivo: true
    });
    component.respuestas.set({ respuesta_riesgo: 'MITIGAR' });

    expect(component.valorCampoResidual(field(34))).toBe('Descripción residual calculada por F10');
    expect(component.valorCampoResidual(field(35))).toBe('2');
    expect(component.valorCampoResidual(field(36))).toBe('1');
    expect(component.valorCampoResidual(field(37))).toBe('2');
    expect(component.valorCampoResidual(field(38))).toBe('Riesgo no significativo');
    expect(component.valorCampoResidual(field(39))).toBe('Mitigar');

    // F10 no puede sustituirse con el nombre del riesgo maestro cuando falta
    // el resultado oficial de la fórmula.
    component.evaluacionSeleccionada.update(e => e ? { ...e, evaDataCalcJson: '{}' } : null);
    component.riesgoMaestroMatriz.set({
      rieId: 10,
      rieCodigo: 'R-010',
      rieNombre: 'Nombre del riesgo maestro',
      rieDescripcion: 'Descripción del riesgo maestro',
      rieActivo: true,
      rieUsrCreacion: 1,
      rieFechaCreacion: ''
    });
    expect(component.valorCampoResidual(field(34))).toBe('—');

    // Fallback de versión 1 histórica para frecuencia/impacto si no vienen en calculados
    component.evaluacionResumenSeleccionada.update(r => r ? { ...r, versionNumero: 1 } : null);
    component.respuestas.set({ frecuencia_residual: 3, impacto_residual: 2, respuesta_riesgo: 'ACEPTAR' });
    expect(component.valorCampoResidual(field(35))).toBe('3');
    expect(component.valorCampoResidual(field(36))).toBe('2');
    expect(component.valorCampoResidual(field(39))).toBe('Aceptar');
  });

  it('proyecta campos plan-level 40–49 con conteos, textos, fechas y presupuesto seguros', () => {
    expect(MATRIX_BLOCK_4_FIELDS.map(item => item.ordinal)).toEqual([40, 41, 42, 43, 44, 45, 46, 47, 48, 49]);
    expect(MATRIX_BLOCK_4_FIELDS.map(item => item.label)).toEqual([
      'Plan de Mitigación/Acciones Correctivas', 'No. Acciones de Mitigación', 'Actividades',
      'Cantidad de Actividades', 'Monitoreo/ Seguimiento', 'Responsables', 'Fecha inicio', 'Fecha final',
      'Recursos', 'Presupuesto'
    ]);
    const plan = {
      plaId: 7, plaEvaluacionId: 20, plaDescripcion: 'Plan repetible', plaAvance: 35, plaPresupuesto: 12500.5,
      plaFechaInicio: '2026-08-07T00:00:00Z', plaFechaFin: '2026-09-07T00:00:00Z', plaEstado: 'EN_PROCESO',
      plaMonitoreoSeguimiento: 'Seguimiento mensual', plaResponsables: 'Unidad responsable', plaRecursos: 'Equipo especializado',
      cantidadActividades: 2, actividades: []
    };
    const field = (ordinal: number) => MATRIX_BLOCK_4_FIELDS.find(item => item.ordinal === ordinal)!;
    expect(component.valorCampoBloque4(field(43), plan)).toBe('2');
    expect(component.valorCampoBloque4(field(44), plan)).toBe('Seguimiento mensual');
    expect(component.valorCampoBloque4(field(45), plan)).toBe('Unidad responsable');
    expect(component.valorCampoBloque4(field(46), plan)).not.toBe('—');
    expect(component.valorCampoBloque4(field(47), plan)).not.toBe('—');
    expect(component.valorCampoBloque4(field(48), plan)).toBe('Equipo especializado');
    expect(component.valorCampoBloque4(field(49), plan)).not.toBe('—');
    expect(component.valorCampoBloque4(field(44), { ...plan, plaMonitoreoSeguimiento: '   ' })).toBe('—');
    expect(component.fechaMatrizPublica('fecha-invalida')).toBe('—');
  });

  it('proyecta F15–F34 solo desde evaDataCalcJson y aplica estados de verificación estrictos', () => {
    const calculated = {
      frecuencia_residual_aux: 0.3,
      impacto_residual_aux: 0.5,
      suma_residual_redondeada_aux: 2,
      f_base: 1,
      i_base: 1,
      tope_f: 3,
      tope_i: 5,
      capacidad_f_aux: 2,
      capacidad_i_aux: 4,
      resto_aux: 0,
      prefiere_i_aux: 1,
      incremento_i_aux: 0,
      incremento_f_aux: 0,
      valor_riesgo_residual_aux: 1,
      verificacion: 0,
      vrr_2: 1,
      verificar_vrr_2: 0,
      verificar_frecuencia: 2,
      verificar_impacto: 4,
      diferencia_vri_vrr: 6
    };
    component.evaluacionSeleccionada.set({
      evaId: 50, evaRiesgoId: 10, evaVersionId: 2, evaEstado: 'BORRADOR',
      evaDataJson: JSON.stringify({ frecuencia_residual_aux: 999, verificacion: 0 }),
      evaDataCalcJson: JSON.stringify(calculated), evaVri: 7, evaVrr: 1,
      evaFechaEval: '', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    } satisfies EvaluacionRiesgoDto);

    expect(MATRIX_BLOCK_5_FIELDS).toHaveLength(20);
    expect(MATRIX_BLOCK_5_FIELDS.map(field => component.valorCampoBloque5(field))).toEqual([
      '0.3', '0.5', '2', '1', '1', '3', '5', '2', '4', '0', '1', '0', '0', '1', '0', '1', '0', '2', '4', '6'
    ]);
    expect(component.valorCampoBloque5(MATRIX_BLOCK_5_FIELDS[0])).toBe('0.3');
    expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[14])).toBe('PASS');
    expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[16])).toBe('PASS');
    expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[17])).toBe('Esperado');
    expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[18])).toBe('Esperado');
    expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[19])).toBe('Esperado');

    component.evaluacionSeleccionada.update(e => e ? { ...e, evaDataCalcJson: JSON.stringify({
      verificacion: 1, verificar_vrr_2: -1, verificar_frecuencia: -1, verificar_impacto: -1, diferencia_vri_vrr: -1
    }) } : null);
    expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[14])).toBe('Revisar');
    expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[16])).toBe('Revisar');
    for (const index of [17, 18, 19]) expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[index])).toBe('Revisar');

    for (const absent of [null, '', undefined]) {
      component.evaluacionSeleccionada.update(e => e ? { ...e, evaDataCalcJson: JSON.stringify({ verificacion: absent }) } : null);
      expect(component.valorCampoBloque5(MATRIX_BLOCK_5_FIELDS[14])).toBe('—');
      expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[14])).toBe('Sin dato');
      expect(component.estadoVerificacionBloque5(MATRIX_BLOCK_5_FIELDS[16])).toBe('Sin dato');
    }
  });

  it('guarda una evaluación histórica enviando sólo las claves de su versión', async () => {
    component.evaluacionSeleccionada.set({
      evaId: 87, evaRiesgoId: 5, evaVersionId: 9, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-08-14T00:00:00', evaUsrEval: 1, evaVersionRow: 2, evaActivo: true
    });
    component.versionHistorica.set({
      verId: 9, verFamiliaId: 1, verCodigo: 'FORM_9', verVersion: 1, verJson: '{}', verHash: 'hash',
      verEstado: 'PUBLISHED', verVigente: false, verFechaCreacion: '2025-01-01', verUsrCreacion: 1
    });
    component.metodologiaHistorica.set({
      versionFormularioId: 9, codigo: 'FORM_9', version: 1,
      secciones: [{ clave: 'datos', titulo: 'Datos', orden: 1, campos: [{
        clave: 'campo_historico', etiqueta: 'Campo', tipo: 'texto', obligatorio: false, soloLectura: false
      }] }],
      catalogos: [], reglas: []
    });
    component.modalEditarAbierto.set(true);
    component.riesgoId.set(5);
    component.respuestas.set({ campo_historico: 'actualizado', ordinal: 87, rieCodigo: 'R-087', tipo_riesgo: 'LEGACY' });

    await component.guardarBorradorEvaluacion();

    expect(service.actualizarBorradorEvaluacion).toHaveBeenCalledWith(87, expect.objectContaining({
      evaVersionId: 9,
      evaDataJson: JSON.stringify({ campo_historico: 'actualizado' })
    }));
  });

  it('navega por los seis bloques sin guardar, recargar ni perder respuestas locales', () => {
    const localResponses = { area_principal: 'Área en memoria', dueno_riesgo: 'Dueño local' };
    component.respuestas.set(localResponses);
    component.bloqueEvaluacionActual.set(1);
    component.cambiosSinGuardar.set(true);
    service.guardarBorradorEvaluacion.mockClear();
    service.actualizarBorradorEvaluacion.mockClear();
    service.obtenerEvaluacion.mockClear();

    component.continuarBloqueEvaluacion();
    expect(component.bloqueEvaluacionActual()).toBe(2);
    component.irABloqueEvaluacion(5);
    expect(component.bloqueEvaluacionActual()).toBe(5);
    component.volverBloqueEvaluacion();
    expect(component.bloqueEvaluacionActual()).toBe(4);
    component.irABloqueEvaluacion(1);
    expect(component.bloqueEvaluacionActual()).toBe(1);
    expect(component.respuestas()).toEqual(localResponses);
    expect(component.cambiosSinGuardar()).toBe(true);
    expect(service.guardarBorradorEvaluacion).not.toHaveBeenCalled();
    expect(service.actualizarBorradorEvaluacion).not.toHaveBeenCalled();
    expect(service.obtenerEvaluacion).not.toHaveBeenCalled();
  });

  it('crearNuevaVersionDesdeDetalle usa el título aprobado N3 del bloque 1 conservando la sección única y campos 03/14', () => {
    service.crearBorradorFormulario.mockClear();
    component.crearNuevaVersionDesdeDetalle({
      famId: 42,
      famCodigo: 'MP_N5_NUEVA',
      famNombre: 'Matriz N5 Nueva',
      famDescripcion: 'Familia sintética',
      famActiva: true
    } as never);

    expect(service.crearBorradorFormulario).toHaveBeenCalledTimes(1);
    const [famId, codigo, jsonPayload] = service.crearBorradorFormulario.mock.calls[0];
    expect(famId).toBe(42);
    expect(codigo).toBe('MP_N5_NUEVA');
    const parsed = JSON.parse(jsonPayload);
    expect(parsed.secciones).toHaveLength(1);
    expect(parsed.secciones[0].clave).toBe('identificacion');
    expect(parsed.secciones[0].titulo).toBe('1. Identificación y evaluación del riesgo inherente');
    expect(parsed.secciones[0].campos.map((c: { clave: string }) => c.clave)).toEqual(['area_principal', 'dueno_riesgo']);
    expect(parsed.catalogos).toEqual([]);
    expect(parsed.reglas).toEqual([]);
  });

  it('resuelve títulos de bloque y etiquetas de bloque 5 (incluida F34) según versión nueva, personalizada e histórica', () => {
    const campo69 = MATRIX_BLOCK_5_FIELDS.find(f => f.ordinal === 69)!;

    // 1. Nueva definición vigente con defaults N5-NOM (y fallback N2/N3 si bloque 5 no está listado explícitamente)
    component.metodologiaHistorica.set(null);
    component.versionHistorica.set(null);
    component.versionVigente.set({
      verId: 200, verFamiliaId: 1, verCodigo: 'MP_N5', verVersion: 3,
      verJson: JSON.stringify({
        secciones: [{
          clave: 'identificacion',
          titulo: '1. Identificación y evaluación del riesgo inherente',
          orden: 1,
          campos: [{ clave: 'area_principal', campoCanonicoId: 3, etiqueta: 'Área', tipo: 'texto', obligatorio: true, soloLectura: false }]
        }]
      }),
      verHash: 'h', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    });
    expect(component.tituloBloqueEvaluacion(1)).toBe('1. Identificación y evaluación del riesgo inherente');
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos auxiliares y verificaciones matemáticas');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('Diferencia entre el VRI-VRR');

    // 2. Versión personalizada por el administrador: respeta título y etiqueta explícitos
    component.versionVigente.set({
      verId: 201, verFamiliaId: 1, verCodigo: 'MP_CUSTOM', verVersion: 4,
      verJson: JSON.stringify({
        secciones: [{
          clave: 'bloque_5',
          titulo: 'Bloque 5 personalizado',
          orden: 5,
          campos: [{ clave: 'diferencia_vri_vrr', campoCanonicoId: 69, etiqueta: 'Brecha inherente vs residual', tipo: 'formula', obligatorio: false, soloLectura: true }]
        }]
      }),
      verHash: 'h2', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    });
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Bloque 5 personalizado');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('Brecha inherente vs residual');

    // 3. Versión histórica (MP01 v1): preserva etiquetas/títulos históricos y contrato histórico
    component.versionHistorica.set({
      verId: 1, verFamiliaId: 1, verCodigo: 'MP01', verVersion: 1,
      verJson: JSON.stringify({
        secciones: [{
          clave: 'bloque_5',
          titulo: '5. Cálculos Auxiliares y Verificaciones',
          orden: 5,
          campos: [{ clave: 'diferencia_vri_vrr', campoCanonicoId: 69, etiqueta: 'VRI-VRR', tipo: 'formula', obligatorio: false, soloLectura: true }]
        }]
      }),
      verHash: 'h1', verEstado: 'PUBLISHED', verVigente: false, verFechaCreacion: '2025-01-01', verUsrCreacion: 1
    });
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos Auxiliares y Verificaciones');
    expect(component.tituloBloqueEvaluacion(3)).toBe('3. Riesgo Residual y Respuesta');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('VRI-VRR');
  });

  it('conserva exactamente los mismos títulos y etiquetas antes y después de guardar/reabrir la misma versión vigente y tolera key null', () => {
    const campo69 = MATRIX_BLOCK_5_FIELDS.find(f => f.ordinal === 69)!;
    const versionActual: VersionFormularioDto = {
      verId: 300, verFamiliaId: 1, verCodigo: 'MP_N5_VIG', verVersion: 3,
      verJson: JSON.stringify({
        secciones: [{
          clave: 'identificacion',
          titulo: '1. Identificación y evaluación del riesgo inherente',
          orden: 1,
          campos: [{ clave: 'area_principal', campoCanonicoId: 3, etiqueta: 'Área', tipo: 'texto', obligatorio: true, soloLectura: false }]
        }]
      }),
      verHash: 'h300', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    };

    // Antes de guardar (evaluación nueva sobre versión vigente)
    component.evaluacionSeleccionada.set(null);
    component.evaluacionResumenSeleccionada.set(null);
    component.versionHistorica.set(null);
    component.metodologiaHistorica.set(null);
    component.versionVigente.set(versionActual);

    const tituloB1Antes = component.tituloBloqueEvaluacion(1);
    const tituloB5Antes = component.tituloBloqueEvaluacion(5);
    const etiqueta69Antes = component.etiquetaCampoBloque5Evaluacion(campo69);
    expect(tituloB1Antes).toBe('1. Identificación y evaluación del riesgo inherente');
    expect(tituloB5Antes).toBe('5. Cálculos auxiliares y verificaciones matemáticas');
    expect(etiqueta69Antes).toBe('Diferencia entre el VRI-VRR');

    // Después de guardar/reabrir (recargarBorradorGuardado asigna la misma versión vigente a versionHistorica/metodologiaHistorica)
    component.evaluacionSeleccionada.set({
      evaId: 901, evaRiesgoId: 5, evaVersionId: 300, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    });
    component.versionHistorica.set(versionActual);
    component.metodologiaHistorica.set({
      versionFormularioId: 300, codigo: 'MP_N5_VIG', version: 3,
      secciones: [{
        clave: 'identificacion',
        titulo: '1. Identificación y evaluación del riesgo inherente',
        orden: 1,
        campos: [{ clave: 'area_principal', campoCanonicoId: 3, etiqueta: 'Área', tipo: 'texto', obligatorio: true, soloLectura: false }]
      }],
      catalogos: [], reglas: []
    });

    expect(component.tituloBloqueEvaluacion(1)).toBe(tituloB1Antes);
    expect(component.tituloBloqueEvaluacion(5)).toBe(tituloB5Antes);
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe(etiqueta69Antes);

    // Tolerancia segura ante MatrixFieldContract.key === null (sin coincidencia espuria por clave ausente)
    expect(component.etiquetaCampoBloque5Evaluacion({ ...campo69, key: null })).toBe('Diferencia entre el VRI-VRR');

    // Evaluación de versión histórica distinta sin JSON histórico cargado: no toma prestada la definición vigente ajena
    component.evaluacionSeleccionada.set({
      evaId: 902, evaRiesgoId: 5, evaVersionId: 1, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2025-01-01T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    });
    component.versionHistorica.set(null);
    component.metodologiaHistorica.set(null);
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos Auxiliares y Verificaciones');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('VRI-VRR');

    // Escenario multifamilia: evaluación sobre versión vigente de otra familia (verId 400 !== versionVigente 300)
    component.evaluacionSeleccionada.set({
      evaId: 903, evaRiesgoId: 5, evaVersionId: 400, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    });
    component.versionHistorica.set({
      verId: 400, verFamiliaId: 2, verCodigo: 'FAM_B_V1', verVersion: 1,
      verJson: JSON.stringify({
        secciones: [{
          clave: 'identificacion',
          titulo: 'Identificación del riesgo',
          orden: 1,
          campos: [{ clave: 'area_principal', campoCanonicoId: 3, etiqueta: 'Área', tipo: 'texto', obligatorio: true, soloLectura: false }]
        }]
      }),
      verHash: 'h400', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    });
    component.metodologiaHistorica.set(null);
    expect(component.tituloBloqueEvaluacion(1)).toBe('1. Identificación del riesgo');
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos auxiliares y verificaciones matemáticas');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('Diferencia entre el VRI-VRR');
  });

  it('editarEvaluacion recupera la versión exacta por identidad (reapertura tras reload, multifamilia, histórica, fallo/mismatch y respuesta obsoleta)', () => {
    const campo69 = MATRIX_BLOCK_5_FIELDS.find(f => f.ordinal === 69)!;
    const resumenBase = (evaId: number, evaVersionId: number): EvaluacionRiesgoResumenDto => ({
      evaId, evaRiesgoId: 5, riesgoCodigo: 'R-5', riesgoNombre: 'Riesgo 5',
      evaVersionId, versionCodigo: `VER_${evaVersionId}`, versionNumero: 1,
      estado: 'BORRADOR', fechaEval: '2026-12-09T00:00:00'
    });

    // 1. Reapertura real tras recarga sin familia predeterminada cargada (versionVigente = null), versión vigente 300
    component.versionVigente.set(null);
    const ver300: VersionFormularioDto = {
      verId: 300, verFamiliaId: 1, verCodigo: 'MP_N5_VIG', verVersion: 3,
      verJson: JSON.stringify({
        secciones: [{ clave: 'identificacion', titulo: 'Identificación del riesgo', orden: 1, campos: [] }]
      }),
      verHash: 'h300', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    };
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 910, evaRiesgoId: 5, evaVersionId: 300, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 300, codigo: 'MP_N5_VIG', version: 3,
      secciones: [{ clave: 'identificacion', titulo: 'Identificación del riesgo', orden: 1, campos: [] }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of(ver300));

    component.editarEvaluacion(resumenBase(910, 300));

    expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(300);
    expect(component.modalEditarAbierto()).toBe(true);
    expect(component.versionHistorica()?.verId).toBe(300);
    expect(component.tituloBloqueEvaluacion(1)).toBe('1. Identificación del riesgo');
    expect(component.tituloBloqueEvaluacion(2)).toBe('2. Identificación y evaluación de controles');
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos auxiliares y verificaciones matemáticas');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('Diferencia entre el VRI-VRR');

    // 2. Reapertura real multifamilia: versionVigente global es Familia A (verId 100), evaluación pertenece a Familia B (verId 400, verVigente=true)
    const ver100: VersionFormularioDto = { ...ver300, verId: 100, verFamiliaId: 1, verCodigo: 'FAM_A' };
    const ver400: VersionFormularioDto = { ...ver300, verId: 400, verFamiliaId: 2, verCodigo: 'FAM_B', verVigente: true };
    component.versionVigente.set(ver100);
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 911, evaRiesgoId: 5, evaVersionId: 400, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 400, codigo: 'FAM_B', version: 1,
      secciones: [{ clave: 'identificacion', titulo: 'Identificación del riesgo', orden: 1, campos: [] }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of(ver400));

    component.editarEvaluacion(resumenBase(911, 400));

    expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(400);
    expect(component.versionVigente()?.verId).toBe(100);
    expect(component.tituloBloqueEvaluacion(2)).toBe('2. Identificación y evaluación de controles');
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos auxiliares y verificaciones matemáticas');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('Diferencia entre el VRI-VRR');

    // 3. Reapertura real de versión histórica no vigente (verId 1, verVigente=false): conserva fallback histórico seguro
    const ver1Hist: VersionFormularioDto = { ...ver300, verId: 1, verCodigo: 'MP01', verVersion: 1, verVigente: false };
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 912, evaRiesgoId: 5, evaVersionId: 1, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2025-01-01T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 1, codigo: 'MP01', version: 1,
      secciones: [{ clave: 'identificacion', titulo: '1. Identificación y Riesgo Inherente', orden: 1, campos: [] }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of(ver1Hist));

    component.editarEvaluacion(resumenBase(912, 1));

    expect(component.versionHistorica()?.verVigente).toBe(false);
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos Auxiliares y Verificaciones');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('VRI-VRR');

    // 4. Fallo de obtenerVersionFormulario o verId distinto: no bloquea apertura, pero no atribuye vigencia
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 913, evaRiesgoId: 5, evaVersionId: 500, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 500, codigo: 'FAM_C', version: 1,
      secciones: [{ clave: 'identificacion', titulo: 'Identificación del riesgo', orden: 1, campos: [] }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(throwError(() => new Error('404')));

    component.editarEvaluacion(resumenBase(913, 500));

    expect(component.modalEditarAbierto()).toBe(true);
    expect(component.versionHistorica()).toBeNull();
    expect(component.tituloBloqueEvaluacion(5)).toBe('5. Cálculos Auxiliares y Verificaciones');
    expect(component.etiquetaCampoBloque5Evaluacion(campo69)).toBe('VRI-VRR');

    // 5. Respuesta obsoleta ignorada al cerrar el modal antes de completar la carga
    const pendingEval$ = new Subject<EvaluacionRiesgoDto>();
    service.obtenerEvaluacion.mockReturnValueOnce(pendingEval$.asObservable());
    component.cerrarModalEditar();
    component.editarEvaluacion(resumenBase(914, 300));
    component.cerrarModalEditar();
    pendingEval$.next({
      evaId: 914, evaRiesgoId: 5, evaVersionId: 300, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    });
    pendingEval$.complete();
    expect(component.modalEditarAbierto()).toBe(false);
  });

  it('bloquea edición y guardado si la metodología y el DTO no coinciden con evaVersionId (no usa definición vigente de otra familia)', async () => {
    const verOtraFamilia: VersionFormularioDto = {
      verId: 100, verFamiliaId: 1, verCodigo: 'FAM_A', verVersion: 1,
      verJson: JSON.stringify({
        secciones: [{
          clave: 'identificacion',
          titulo: '1. Identificación y evaluación del riesgo inherente',
          orden: 1,
          campos: [{ clave: 'campo_otra_familia', etiqueta: 'Campo ajeno', tipo: 'texto', obligatorio: false, soloLectura: false }]
        }]
      }),
      verHash: 'h100', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    };
    component.versionVigente.set(verOtraFamilia);
    component.cerrarModalEditar();

    // Metodología con ID distinto (999 != 600) y DTO con ID distinto (888 != 600): fail-closed al abrir y al intentar guardar
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 920, evaRiesgoId: 5, evaVersionId: 600, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 999, codigo: 'OTRA', version: 1,
      secciones: [{ clave: 'identificacion', titulo: 'Ajena', orden: 1, campos: [] }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of({ ...verOtraFamilia, verId: 888 }));

    component.editarEvaluacion({
      evaId: 920, evaRiesgoId: 5, riesgoCodigo: 'R-5', riesgoNombre: 'Riesgo 5',
      evaVersionId: 600, versionCodigo: 'FAM_B', versionNumero: 1,
      estado: 'BORRADOR', fechaEval: '2026-12-09T00:00:00'
    });

    expect(component.modalEditarAbierto()).toBe(false);
    expect(component.metodologiaHistorica()).toBeNull();
    expect(component.versionHistorica()).toBeNull();
    expect(component.seccionesModal()).toEqual([]);

    service.actualizarBorradorEvaluacion.mockClear();
    service.guardarBorradorEvaluacion.mockClear();
    await component.guardarBorradorEvaluacion();
    expect(service.actualizarBorradorEvaluacion).not.toHaveBeenCalled();
    expect(service.guardarBorradorEvaluacion).not.toHaveBeenCalled();
  });
});
