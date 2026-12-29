import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { CampoFormulario, EvaluacionRiesgoDto, EvaluacionRiesgoResumenDto, VersionFormularioDto } from '../../models/matrices-riesgos.models';
import { DynamicEvaluationProjectionDto } from '../../models/dynamic-evaluation-projection.models';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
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
    obtenerProyeccionDinamicaEvaluacion: ReturnType<typeof vi.fn>;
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
    previsualizarCalculoEvaluacion: ReturnType<typeof vi.fn>;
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
      obtenerProyeccionDinamicaEvaluacion: vi.fn().mockReturnValue(of({ evaluationId: 20, versionId: 10, secciones: [] })),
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
      previsualizarCalculoEvaluacion: vi.fn().mockReturnValue(of({ listo: true, evaDataCalcJson: "{}", evaVri: null, evaEtp: null, evaVrr: null, obligatoriosPendientes: [], calculosPendientes: [] })),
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

  it('protege la proyección dinámica de la evaluación actual ante respuestas anteriores tardías', () => {
    const responseA = new Subject<Pick<DynamicEvaluationProjectionDto, 'evaluationId' | 'versionId' | 'secciones'>>();
    const responseB = new Subject<Pick<DynamicEvaluationProjectionDto, 'evaluationId' | 'versionId' | 'secciones'>>();
    service.obtenerProyeccionDinamicaEvaluacion.mockReturnValueOnce(responseA).mockReturnValueOnce(responseB);
    const evaluacion = (evaId: number): EvaluacionRiesgoResumenDto => ({
      evaId, evaRiesgoId: 5, riesgoCodigo: 'R-005', riesgoNombre: 'Riesgo institucional', evaVersionId: 10,
      versionCodigo: 'FORM_A', versionNumero: 2, estado: 'BORRADOR', evaEstado: 'BORRADOR',
      fechaEval: '2026-08-14T00:00:00'
    });

    component.abrirMatrizCompleta(evaluacion(20));
    component.abrirMatrizCompleta(evaluacion(21));
    responseB.next({ evaluationId: 21, versionId: 10, secciones: [] });
    responseA.next({ evaluationId: 20, versionId: 10, secciones: [] });

    expect(component.proyeccionDinamicaMatriz()?.evaluationId).toBe(21);
    expect(component.proyeccionDinamicaError()).toBeNull();
    expect(service.obtenerProyeccionDinamicaEvaluacion).toHaveBeenCalledTimes(2);
  });

  it('resuelve valores proyectados por clave de campo y conserva estados sin imponer cantidad de campos', () => {
    component.proyeccionEvaluacion.set({
      evaluationId: 20,
      versionId: 10,
      secciones: [{ seccionId: 'riesgos-humanos', orden: 1, titulo: 'Riesgos', descripcion: null, campos: [
        { campoId: 'riesgo-cero', clave: 'nivel_cero', etiqueta: 'Nivel cero', campoCanonicoId: null, tipo: 'numero', orden: 1, requerido: false, esCalculado: true, soloLectura: true, visible: true, cardinalidad: 'SCALAR', origen: 'CALCULATED', valor: 0, valorVisible: '0', estado: 'VALUE', catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null },
        { campoId: 'riesgo-falso', clave: 'activo', etiqueta: 'Activo', campoCanonicoId: null, tipo: 'booleano', orden: 2, requerido: false, esCalculado: true, soloLectura: true, visible: true, cardinalidad: 'SCALAR', origen: 'CALCULATED', valor: false, valorVisible: 'No', estado: 'VALUE', catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null },
        { campoId: 'campo-ausente', clave: 'campo_ausente', etiqueta: 'Ausente', campoCanonicoId: null, tipo: 'texto', orden: 3, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'SCALAR', origen: 'CAPTURED', valor: null, valorVisible: null, estado: 'NOT_CAPTURED', catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null }
      ] }]
    } as never);

    expect(component.valorProyeccion({ clave: 'nivel_cero' } as never)).toBe(0);
    expect(component.valorProyeccion({ clave: 'activo' } as never)).toBe(false);
    expect(component.valorProyeccion({ clave: 'campo_ausente' } as never)).toBeNull();
    expect(component.etiquetaEstadoProyeccion({ clave: 'campo_ausente' } as never)).toBe('NOT_CAPTURED');
  });

  it('renders the exact dynamic version definition without requesting the canonical 82-field projection', () => {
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
    service.obtenerProyeccionDinamicaEvaluacion.mockReturnValue(of({
      evaluationId: 20,
      riskId: 5,
      riskCode: 'R-005',
      riskName: 'Riesgo institucional',
      riskDescription: 'Evaluación',
      familyId: 1,
      familyCode: 'FORM_A',
      familyName: 'Formulario A',
      familyActive: true,
      familyArchived: false,
      versionId: 10,
      versionCode: 'FORM_A',
      versionNumber: 2,
      versionState: 'PUBLISHED',
      versionHash: 'hash',
      versionCurrent: true,
      registradorId: 1,
      registradorNombre: 'Analista',
      registradorEmail: null,
      estado: 'APROBADA',
      fechaRegistro: '2026-10-20T10:47:00',
      versionRow: 2,
      totalSecciones: 2,
      totalCampos: 3,
      totalCamposVisibles: 3,
      secciones: [{
        seccionId: 'identificacion',
        orden: 1,
        titulo: 'Identificación',
        descripcion: null,
        campos: [{
          campoId: 'area_principal',
          clave: 'area_principal',
          etiqueta: 'Área principal',
          campoCanonicoId: 1,
          tipo: 'texto',
          orden: 1,
          requerido: true,
          esCalculado: false,
          soloLectura: true,
          visible: true,
          cardinalidad: 'SCALAR',
          origen: 'CAPTURED',
          valor: 'Cumplimiento',
          valorVisible: 'Cumplimiento',
          estado: 'VALUE',
          catalogoCodigo: null,
          catalogoRevisionId: null,
          catalogoNombre: null
        }, {
          campoId: 'codigo_interno_personalizado',
          clave: 'codigo_interno_personalizado',
          etiqueta: 'Campo personalizado',
          campoCanonicoId: null,
          tipo: 'texto',
          orden: 2,
          requerido: false,
          esCalculado: false,
          soloLectura: true,
          visible: true,
          cardinalidad: 'SCALAR',
          origen: 'CAPTURED',
          valor: 'Dato propio',
          valorVisible: 'Dato propio',
          estado: 'VALUE',
          catalogoCodigo: null,
          catalogoRevisionId: null,
          catalogoNombre: null
        }]
      }, {
        seccionId: 'seccion_personalizada',
        orden: 2,
        titulo: 'Sección propia',
        descripcion: null,
        campos: [{
          campoId: 'campo_en_otra_seccion',
          clave: 'campo_en_otra_seccion',
          etiqueta: 'Segundo bloque definido',
          campoCanonicoId: null,
          tipo: 'numero',
          orden: 1,
          requerido: false,
          esCalculado: true,
          soloLectura: true,
          visible: true,
          cardinalidad: 'SCALAR',
          origen: 'CALCULATED',
          valor: 0,
          valorVisible: '0',
          estado: 'VALUE',
          catalogoCodigo: null,
          catalogoRevisionId: null,
          catalogoNombre: null
        }]
      }],
      resumenCalculosPersistidos: {},
      datosComplementarios: { controlesCount: 0, planesCount: 0, tieneProyeccionInstitucional: false }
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
    expect(service.obtenerProyeccionDinamicaEvaluacion).toHaveBeenCalledWith(20);
    expect(service.obtenerProyeccionDinamicaEvaluacion).toHaveBeenCalledTimes(1);
    expect(component.usarVistaDinamicaMatrizCompleta()).toBe(true);
    expect(fixture.nativeElement.querySelectorAll('[data-dynamic-section]')).toHaveLength(2);
    expect(fixture.nativeElement.querySelectorAll('[data-dynamic-field]')).toHaveLength(3);
    expect(fixture.nativeElement.querySelector('[data-dynamic-field="area_principal"]')?.textContent).toContain('Cumplimiento');
    expect(fixture.nativeElement.querySelector('[data-dynamic-field="codigo_interno_personalizado"]')?.textContent).toContain('Dato propio');
    expect(fixture.nativeElement.querySelector('[data-dynamic-field="campo_en_otra_seccion"]')?.textContent).toContain('0');
    expect(fixture.nativeElement.querySelector('[data-matrix-field]')).toBeNull();
    expect(component.matrizCompletaError()).toBeNull();
    expect(service.listarControles).not.toHaveBeenCalled();
    expect(service.obtenerMitigacionBloque4).not.toHaveBeenCalled();
    expect(service.obtenerBloque6).not.toHaveBeenCalled();
    expect(service.metodologiaPorVersion).not.toHaveBeenCalled();
  });

  it('shows the actual dynamic detail read error for HTTP 409 without falling back to a static matrix', () => {
    service.obtenerProyeccionDinamicaEvaluacion.mockReturnValue(throwError(() => ({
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

    expect(component.proyeccionDinamicaError()).toBe('Read projection data is incompatible with its contract.');
    expect(fixture.nativeElement.querySelector('[data-matrix-view="complete"] [data-matrix-contract-error]')?.textContent)
      .toContain('incompatible');
    expect(fixture.nativeElement.querySelector('[data-matrix-field]')).toBeNull();
    expect(service.obtenerProyeccionDinamicaEvaluacion).toHaveBeenCalledWith(20);
    expect(service.obtenerProyeccionDinamicaEvaluacion).toHaveBeenCalledTimes(1);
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
    component.indiceSeccionEvaluacionActual.set(0);
    const projectedFields = component.seccionesModal().flatMap(section => section.campos);
    expect(projectedFields).toHaveLength(1);
    expect(projectedFields[0]).toMatchObject(monitoring);
    expect(component.seccionDinamicaActual()?.clave).toBe('a');
    expect(component.seccionDinamicaActual()?.campos[0]?.campoCanonicoId).toBe(74);
  });

  it('proyecta automáticamente el código, nombre y descripción del riesgo y los considera al validar guardado', () => {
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

    const campo2: CampoFormulario = {
      campoCanonicoId: 2,
      clave: 'rieCodigo',
      etiqueta: 'Código de Riesgo',
      tipo: 'texto',
      obligatorio: true,
      soloLectura: true
    };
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
    expect(component.valorRespuesta(campo2)).toBeNull();
    expect(component.valorRespuesta(campo8)).toBeNull();
    expect(component.valorRespuesta(campo9)).toBeNull();
    component.riesgoId.set(5);

    expect(component.valorRespuesta(campo2)).toBe('R-005');
    expect(component.valorRespuesta(campo8)).toBe('Riesgo maestro MP01');
    expect(component.valorRespuesta(campo9)).toBe('Descripción oficial del riesgo MP01');

    const versionActual = component.versionVigente();
    expect(versionActual).not.toBeNull();
    component.versionVigente.set({
      ...versionActual!,
      verJson: JSON.stringify({ secciones: [{ clave: 'riesgo', titulo: 'Riesgo', campos: [campo2, campo8, campo9] }] })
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

  it('crea un borrador inicial vacío sin imponer campos ni secciones', () => {
    component.crearNuevaVersionDesdeDetalle({ famId: 1, famCodigo: 'FORM_NUEVO', famNombre: 'Formulario nuevo' } as never);
    expect(service.crearBorradorFormulario).toHaveBeenCalledWith(
      1,
      'FORM_NUEVO',
      expect.stringContaining('FORM_NUEVO')
    );

    const payload = service.crearBorradorFormulario.mock.calls[0][2] as string;
    const definicion = JSON.parse(payload) as { secciones: unknown[]; catalogos: unknown[]; reglas: unknown[] };
    expect(definicion.secciones).toEqual([]);
    expect(definicion.catalogos).toEqual([]);
    expect(definicion.reglas).toEqual([]);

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

  it('recalcula dependencias con las claves de la versión al cambiar entradas sin guardar', () => {
    vi.useFakeTimers();
    try {
      const version = component.versionVigente()!;
      component.versionVigente.set({
        ...version,
        verJson: JSON.stringify({ secciones: [{ clave: 'bloque_dinamico', titulo: 'Bloque dinámico', campos: [
          { clave: 'entrada_mp_v3', etiqueta: 'Entrada visible', tipo: 'numero', obligatorio: false, soloLectura: false },
          { clave: 'resultado_mp_v3', etiqueta: 'Resultado visible', tipo: 'formula', formula: 'entrada_mp_v3 * 3', obligatorio: false, soloLectura: true, persistirRespuesta: false }
        ] }] })
      });
      component.modalNuevaEvaluacionAbierto.set(true);
      component.riesgoId.set(5);
      service.previsualizarCalculoEvaluacion.mockImplementation((dto: EvaluacionRiesgoDto) => {
        const answers = JSON.parse(dto.evaDataJson) as Record<string, number>;
        return of({
          listo: true,
          evaDataCalcJson: JSON.stringify({ resultado_mp_v3: (answers['entrada_mp_v3'] ?? 0) * 3 }),
          evaVri: null, evaEtp: null, evaVrr: null,
          obligatoriosPendientes: [], calculosPendientes: []
        });
      });
      const entrada: CampoFormulario = {
        clave: 'entrada_mp_v3', etiqueta: 'Entrada visible', tipo: 'numero', obligatorio: false, soloLectura: false
      };
      const resultado: CampoFormulario = {
        clave: 'resultado_mp_v3', etiqueta: 'Resultado visible', tipo: 'formula', formula: 'entrada_mp_v3 * 3', obligatorio: false, soloLectura: true, persistirRespuesta: false
      };

      component.actualizarRespuesta(entrada, 3);
      vi.advanceTimersByTime(350);
      expect(service.previsualizarCalculoEvaluacion).toHaveBeenLastCalledWith(expect.objectContaining({
        evaVersionId: version.verId,
        evaDataJson: '{"entrada_mp_v3":3}'
      }));
      expect(component.valorRespuesta(resultado)).toBe(9);

      component.actualizarRespuesta(entrada, 5);
      vi.advanceTimersByTime(350);
      expect(service.previsualizarCalculoEvaluacion).toHaveBeenCalledTimes(2);
      expect(component.valorRespuesta(resultado)).toBe(15);
      expect(service.crearEvaluacion).not.toHaveBeenCalled();
      expect(service.actualizarEvaluacion).not.toHaveBeenCalled();
    } finally {
      vi.useRealTimers();
    }
  });

  it('aplica el modo operativo a los campos dinámicos 70–80 y usa su proyección por la clave de versión', () => {
    const version = component.versionVigente()!;
    const keys = Array.from({ length: 11 }, (_, index) => index + 70);
    const declaredFields = keys.map(id => ({
      clave: `campo_operativo_version_${id}`,
      etiqueta: `Etiqueta versión ${id}`,
      campoCanonicoId: id,
      tipo: 'texto',
      obligatorio: true,
      soloLectura: false,
      persistirRespuesta: true
    }));
    declaredFields.push({
      clave: 'campo_personalizado_version', etiqueta: 'Campo personalizado', tipo: 'texto', obligatorio: false,
      soloLectura: false, persistirRespuesta: true
    } as typeof declaredFields[number]);
    component.versionVigente.set({
      ...version,
      verJson: JSON.stringify({ secciones: [{ clave: 'monitoreo_dinamico', titulo: 'Monitoreo', campos: declaredFields }] })
    });
    component.respuestas.set({});

    const fields = component.seccionesModal()[0].campos;
    expect(component.seccionIncluyeComponenteVinculado(component.seccionesModal()[0], 'monitoreo-vinculado')).toBe(true);
    for (const field of fields.filter(candidate => typeof candidate.campoCanonicoId === 'number')) {
      expect(field.soloLectura).toBe(true);
      expect(field.persistirRespuesta).toBe(false);
      expect(field.obligatorio).toBe(false);
      component.actualizarRespuesta(field, 'captura directa no autorizada');
    }
    const custom = fields.find(field => field.clave === 'campo_personalizado_version')!;
    expect(custom.soloLectura).toBe(false);
    expect(custom.persistirRespuesta).toBe(true);
    expect(component.respuestas()).toEqual({});

    const riskStatus = fields.find(field => field.campoCanonicoId === 71)!;
    component.proyeccionEvaluacion.set({
      evaluationId: 20,
      versionId: version.verId,
      secciones: [{
        seccionId: 'monitoreo_dinamico', orden: 1, titulo: 'Monitoreo', descripcion: null,
        campos: [{
          campoId: 'estado-proyectado', clave: riskStatus.clave, etiqueta: riskStatus.etiqueta,
          campoCanonicoId: 71, tipo: 'selector-catalogo', orden: 1, requerido: false,
          esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'SCALAR',
          origen: 'MONITORING', valor: 'MITIGADO', valorVisible: 'Mitigado', estado: 'VALUE',
          catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
        }]
      }]
    } as never);
    expect(component.valorRespuesta(riskStatus)).toBe('MITIGADO');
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

  it('navega solo por las secciones declaradas y conserva las respuestas locales', () => {
    const localResponses = { area_principal: 'Área en memoria', dueno_riesgo: 'Dueño local' };
    component.respuestas.set(localResponses);
    component.versionVigente.set({
      verId: 77, verFamiliaId: 7, verCodigo: 'CUSTOM_6', verVersion: 2,
      verJson: JSON.stringify({
        secciones: Array.from({ length: 6 }, (_, index) => ({
          clave: `seccion_${index + 1}`,
          titulo: `Sección de formulario ${index + 1}`,
          orden: index + 1,
          campos: [{ clave: `campo_${index + 1}`, etiqueta: `Campo ${index + 1}`, tipo: 'texto', obligatorio: false, soloLectura: false }]
        }))
      }),
      verHash: 'hash', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    });
    component.indiceSeccionEvaluacionActual.set(0);
    component.cambiosSinGuardar.set(true);
    service.guardarBorradorEvaluacion.mockClear();
    service.actualizarBorradorEvaluacion.mockClear();
    service.obtenerEvaluacion.mockClear();

    component.continuarSeccionEvaluacion();
    expect(component.indiceSeccionEvaluacionActual()).toBe(1);
    component.irASeccionEvaluacion(4);
    expect(component.indiceSeccionEvaluacionActual()).toBe(4);
    component.volverSeccionEvaluacion();
    expect(component.indiceSeccionEvaluacionActual()).toBe(3);
    component.irASeccionEvaluacion(0);
    expect(component.indiceSeccionEvaluacionActual()).toBe(0);
    component.irASeccionEvaluacion(6);
    expect(component.indiceSeccionEvaluacionActual()).toBe(0);
    expect(component.respuestas()).toEqual(localResponses);
    expect(component.cambiosSinGuardar()).toBe(true);
    expect(service.guardarBorradorEvaluacion).not.toHaveBeenCalled();
    expect(service.actualizarBorradorEvaluacion).not.toHaveBeenCalled();
    expect(service.obtenerEvaluacion).not.toHaveBeenCalled();
  });
  it('crearNuevaVersionDesdeDetalle clona la versión publicada exacta de la familia', () => {
    service.crearBorradorFormulario.mockClear();
    const versionOrigen = {
      verId: 302, verFamiliaId: 42, verCodigo: 'MP_N5_NUEVA', verVersion: 5,
      verJson: JSON.stringify({ secciones: [{ clave: 'variable', titulo: 'Sección dinámica', campos: [{ clave: 'dato', etiqueta: 'Dato', tipo: 'texto' }] }] }),
      verHash: 'hash-source', verEstado: 'PUBLISHED', verVigente: true,
      verFechaCreacion: '2026-12-24', verUsrCreacion: 10
    } as VersionFormularioDto;
    component.crearNuevaVersionDesdeDetalle({
      famId: 42,
      famCodigo: 'MP_N5_NUEVA',
      famNombre: 'Matriz N5 Nueva',
      famDescripcion: 'Familia sintética',
      famActiva: true
    } as never, versionOrigen);

    expect(service.clonarVersionFormulario).toHaveBeenCalledWith(versionOrigen.verId);
    expect(service.crearBorradorFormulario).not.toHaveBeenCalled();
  });

  it('usa exclusivamente las secciones y campos persistidos en la versión seleccionada', () => {
    component.evaluacionSeleccionada.set(null);
    component.versionHistorica.set(null);
    component.metodologiaHistorica.set(null);
    component.versionVigente.set({
      verId: 301, verFamiliaId: 1, verCodigo: 'MR_RH01', verVersion: 2,
      verJson: JSON.stringify({
        secciones: [
          {
            clave: 'personal',
            titulo: 'Datos del personal',
            orden: 1,
            campos: [{ clave: 'nombre', etiqueta: 'Nombre', tipo: 'texto', obligatorio: true, soloLectura: false }]
          },
          {
            clave: 'unidad',
            titulo: 'Unidad',
            orden: 2,
            campos: [{ clave: 'unidad', etiqueta: 'Unidad', tipo: 'texto', obligatorio: false, soloLectura: false }]
          }
        ]
      }),
      verHash: 'h301', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-12-09', verUsrCreacion: 1
    });

    expect(component.seccionesModal().map(section => section.clave)).toEqual(['personal', 'unidad']);
    expect(component.pestanasDinamicasEvaluacion().map(tab => tab.titulo)).toEqual(['1. Datos del personal', '2. Unidad']);
    component.irASeccionEvaluacion(1);
    expect(component.seccionDinamicaActual()?.campos.map(field => field.clave)).toEqual(['unidad']);
    component.irASeccionEvaluacion(2);
    expect(component.indiceSeccionEvaluacionActual()).toBe(1);

    component.versionHistorica.set({
      verId: 302, verFamiliaId: 2, verCodigo: 'HISTORICA', verVersion: 1,
      verJson: JSON.stringify({
        secciones: [{ clave: 'solo_historica', titulo: 'Sección histórica', orden: 1, campos: [] }]
      }),
      verHash: 'h302', verEstado: 'PUBLISHED', verVigente: false, verFechaCreacion: '2025-01-01', verUsrCreacion: 1
    });
    component.evaluacionSeleccionada.set({
      evaId: 903, evaRiesgoId: 5, evaVersionId: 302, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2025-01-01T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    });
    component.metodologiaHistorica.set(null);
    expect(component.seccionesModal().map(section => section.clave)).toEqual(['solo_historica']);
  });
  it('editarEvaluacion recupera por identidad la versión exacta y no reutiliza secciones ajenas', () => {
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
    expect(component.seccionesModal().map(section => section.clave)).toEqual(['identificacion']);

    // 2. Reapertura real multifamilia: versionVigente global es Familia A (verId 100), evaluación pertenece a Familia B (verId 400, verVigente=true)
    const ver100: VersionFormularioDto = { ...ver300, verId: 100, verFamiliaId: 1, verCodigo: 'FAM_A' };
    const ver400: VersionFormularioDto = {
      ...ver300,
      verId: 400,
      verFamiliaId: 2,
      verCodigo: 'FAM_B',
      verVigente: true,
      verJson: JSON.stringify({ secciones: [{ clave: 'familia_b', titulo: 'Sección de Familia B', orden: 1, campos: [] }] })
    };
    component.versionVigente.set(ver100);
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 911, evaRiesgoId: 5, evaVersionId: 400, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-09T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 400, codigo: 'FAM_B', version: 1,
      secciones: [{ clave: 'familia_b', titulo: 'Sección de Familia B', orden: 1, campos: [] }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of(ver400));

    component.editarEvaluacion(resumenBase(911, 400));

    expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(400);
    expect(component.versionVigente()?.verId).toBe(100);
    expect(component.seccionesModal().map(section => section.clave)).toEqual(['familia_b']);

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
    expect(component.seccionesModal().map(section => section.clave)).toEqual(['identificacion']);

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
    expect(component.seccionesModal().map(section => section.clave)).toEqual(['identificacion']);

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

  it('no solicita previsualización de cálculo cuando la versión abierta en edición no declara fórmulas', () => {
    const verSinFormulas = {
      verId: 710,
      verFamiliaId: 1,
      verCodigo: 'FORM_SIN_CALC',
      verVersion: 1,
      verJson: JSON.stringify({
        secciones: [{
          clave: 'sec_1',
          titulo: 'Sección 1',
          orden: 1,
          campos: [{ clave: 'respuesta_riesgo', etiqueta: 'Respuesta', tipo: 'texto', obligatorio: false, soloLectura: false }]
        }]
      }),
      verHash: 'h710',
      verEstado: 'PUBLISHED' as const,
      verVigente: true,
      verFechaCreacion: '2026-12-28',
      verUsrCreacion: 1
    };

    service.previsualizarCalculoEvaluacion.mockClear();
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 7101, evaRiesgoId: 5, evaVersionId: 710, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-28T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 710, codigo: 'FORM_SIN_CALC', version: 1,
      secciones: [{
        clave: 'sec_1', titulo: 'Sección 1', orden: 1,
        campos: [{ clave: 'respuesta_riesgo', etiqueta: 'Respuesta', tipo: 'texto', obligatorio: false, soloLectura: false }]
      }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of(verSinFormulas));

    component.editarEvaluacion({
      evaId: 7101, evaRiesgoId: 5, riesgoCodigo: 'R-5', riesgoNombre: 'Riesgo 5',
      evaVersionId: 710, versionCodigo: 'FORM_SIN_CALC', versionNumero: 1,
      estado: 'BORRADOR', fechaEval: '2026-12-28T00:00:00'
    });

    expect(component.modalEditarAbierto()).toBe(true);
    expect(service.previsualizarCalculoEvaluacion).not.toHaveBeenCalled();
  });

  it('permite escribir en Observaciones del Área (81) y UGR (82) en CREAR y EDITAR evaluación sin requerir capacidades exclusivas de Monitoreo', () => {
    service.obtenerBloque6.mockReturnValueOnce(of({
      senalesAlerta: [], estadoRiesgo: 'CONTROLADO', controles: [],
      observacionesArea: 'Obs Área inicial', observacionesUgr: 'Obs UGR inicial',
      puedeEditarObservacionesArea: false, puedeEditarObservacionesUgr: false
    }));
    const verObs: VersionFormularioDto = {
      verId: 711, verFamiliaId: 1, verCodigo: 'MP01', verVersion: 2, verEstado: 'PUBLISHED', verVigente: true,
      verFechaCreacion: '2026-12-28T00:00:00', verUsrCreacion: 1, verHash: 'h-711',
      verJson: JSON.stringify({
        secciones: [{
          clave: 'bloque_6', titulo: 'Señales de alerta y automonitoreo', orden: 6, columnasPorFila: 3,
          campos: [
            { clave: 'observaciones_area', etiqueta: 'Observaciones del Área', tipo: 'texto-largo', campoCanonicoId: 81, obligatorio: false, soloLectura: false },
            { clave: 'observaciones_ugr', etiqueta: 'Observaciones UGR', tipo: 'texto-largo', campoCanonicoId: 82, obligatorio: false, soloLectura: false }
          ]
        }]
      })
    };

    // 1. CREAR evaluación: ambos campos editables sin capacidades de Monitoreo
    component.versionVigente.set(verObs);
    component.modalNuevaEvaluacionAbierto.set(true);
    const camposCrear = component.seccionesModal()[0].campos;
    const areaCrear = camposCrear.find(c => c.campoCanonicoId === 81)!;
    const ugrCrear = camposCrear.find(c => c.campoCanonicoId === 82)!;
    expect(areaCrear.soloLectura).toBe(false);
    expect(ugrCrear.soloLectura).toBe(false);
    component.actualizarRespuesta(areaCrear, 'Obs Área nueva');
    component.actualizarRespuesta(ugrCrear, 'Obs UGR nueva');
    expect(component.valorRespuesta(areaCrear)).toBe('Obs Área nueva');
    expect(component.valorRespuesta(ugrCrear)).toBe('Obs UGR nueva');
    component.modalNuevaEvaluacionAbierto.set(false);

    // 2. EDITAR evaluación: ambos campos editables aunque Monitoreo reporte false en capacidades
    service.obtenerEvaluacion.mockReturnValueOnce(of({
      evaId: 119, evaRiesgoId: 5, evaVersionId: 711, evaEstado: 'BORRADOR', evaDataJson: '{}',
      evaFechaEval: '2026-12-28T00:00:00', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
    }));
    service.metodologiaPorVersion.mockReturnValueOnce(of({
      versionFormularioId: 711, codigo: 'MP01', version: 2,
      secciones: [{
        clave: 'bloque_6', titulo: 'Señales de alerta y automonitoreo', orden: 6, columnasPorFila: 3,
        campos: [
          { clave: 'observaciones_area', etiqueta: 'Observaciones del Área', tipo: 'texto-largo', campoCanonicoId: 81, obligatorio: false, soloLectura: false },
          { clave: 'observaciones_ugr', etiqueta: 'Observaciones UGR', tipo: 'texto-largo', campoCanonicoId: 82, obligatorio: false, soloLectura: false }
        ]
      }],
      catalogos: [], reglas: []
    }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of(verObs));

    component.editarEvaluacion({
      evaId: 119, evaRiesgoId: 5, riesgoCodigo: 'R-5', riesgoNombre: 'Riesgo 5',
      evaVersionId: 711, versionCodigo: 'MP01', versionNumero: 2,
      estado: 'BORRADOR', fechaEval: '2026-12-28T00:00:00'
    });

    const campos = component.seccionesModal()[0].campos;
    const campoArea = campos.find(c => c.campoCanonicoId === 81)!;
    const campoUgr = campos.find(c => c.campoCanonicoId === 82)!;

    expect(campoArea.soloLectura).toBe(false);
    expect(campoUgr.soloLectura).toBe(false);
    expect(component.valorRespuesta(campoArea)).toBe('Obs Área inicial');
    expect(component.valorRespuesta(campoUgr)).toBe('Obs UGR inicial');

    component.actualizarRespuesta(campoArea, 'Observación Área actualizada');
    component.actualizarRespuesta(campoUgr, 'Observación UGR actualizada');

    expect(component.valorRespuesta(campoArea)).toBe('Observación Área actualizada');
    expect(component.valorRespuesta(campoUgr)).toBe('Observación UGR actualizada');
    expect(component.respuestas()['observaciones_area']).toBeUndefined();
    expect(component.respuestas()['observaciones_ugr']).toBeUndefined();
  });
});
