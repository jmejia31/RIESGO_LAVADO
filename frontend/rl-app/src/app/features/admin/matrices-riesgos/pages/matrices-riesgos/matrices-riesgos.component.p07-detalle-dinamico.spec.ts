import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';

import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { GlobalHttpStateService } from '../../../../../core/services/global-http-state.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { DynamicEvaluationProjectionDto } from '../../models/dynamic-evaluation-projection.models';
import { CampoFormulario, EvaluacionRiesgoDto } from '../../models/matrices-riesgos.models';
import { obtenerCampoCanonicoPorClave } from '../../models/campo-canonico-registry';

describe('MatricesRiesgosComponent — P07 Ver detalle dinámico histórico (10/15/25/150 campos)', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let serviceMock: Record<string, ReturnType<typeof vi.fn>>;

  const buildDynamicProjection = (
    evaId: number,
    verId: number,
    verNum: number,
    familyName: string,
    fieldCount: number
  ): DynamicEvaluationProjectionDto => ({
    evaluationId: evaId,
    riskId: 100 + evaId,
    riskCode: `R-${evaId}`,
    riskName: `Riesgo ${evaId}`,
    riskDescription: 'Descripción',
    familyId: 10,
    familyCode: `FAM_${verId}`,
    familyName,
    familyActive: true,
    familyArchived: false,
    versionId: verId,
    versionCode: `FAM_${verId}_V${verNum}`,
    versionNumber: verNum,
    versionState: 'PUBLISHED',
    versionHash: 'abc123',
    versionCurrent: verNum > 1,
    registradorId: 9001,
    registradorNombre: 'Analista Histórico',
    registradorEmail: 'analista@xe.local',
    estado: 'APROBADA',
    fechaRegistro: '2026-12-17T10:00:00',
    versionRow: 1,
    totalSecciones: 1,
    totalCampos: fieldCount,
    totalCamposVisibles: fieldCount,
    secciones: [
      {
        seccionId: 'sec_1',
        orden: 1,
        titulo: `Sección ${familyName} v${verNum}`,
        descripcion: null,
        campos: Array.from({ length: fieldCount }, (_, idx) => ({
          campoId: `c_${idx + 1}`,
          clave: `clave_${idx + 1}`,
          etiqueta: `Campo ${idx + 1}`,
          campoCanonicoId: null,
          tipo: idx === 0 ? 'numero' : idx === 1 ? 'booleano' : 'texto',
          orden: idx + 1,
          requerido: idx === 0,
          esCalculado: false,
          soloLectura: true,
          visible: true,
          cardinalidad: 'SCALAR',
          origen: 'CAPTURED',
          valor: idx === 0 ? 0 : idx === 1 ? false : `Valor ${idx + 1}`,
          valorVisible: idx === 0 ? '0' : idx === 1 ? 'No' : `Valor ${idx + 1}`,
          estado: 'VALUE',
          catalogoCodigo: null,
          catalogoRevisionId: null,
          catalogoNombre: null
        }))
      }
    ],
    resumenCalculosPersistidos: { puntaje_final: 12.5 },
    datosComplementarios: { controlesCount: 0, planesCount: 0, tieneProyeccionInstitucional: false }
  });

  beforeEach(async () => {
    serviceMock = {
      obtenerFamiliaPredeterminada: vi.fn().mockReturnValue(of({ configurada: true, familiaId: 1, familiaCodigo: 'FAM_A', familiaNombre: 'Familia A', tieneVersionVigente: true, versionVigenteId: 10, versionCodigo: 'FAM_A_V1', version: 1 })),
      obtenerVersionVigenteFormulario: vi.fn().mockReturnValue(of({ verId: 10, verFamiliaId: 1, verCodigo: 'FAM_A_V1', verVersion: 1, verJson: '{"secciones":[]}', verHash: 'h', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-01-01', verUsrCreacion: 1 })),
      obtenerVersionFormulario: vi.fn().mockReturnValue(of({ verId: 10, verFamiliaId: 1, verCodigo: 'FAM_A_V1', verVersion: 1, verJson: '{"secciones":[]}', verHash: 'h', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-01-01', verUsrCreacion: 1 })),
      metodologiaVigente: vi.fn().mockReturnValue(of({ versionFormularioId: 10, codigo: 'FAM_A_V1', version: 1, secciones: [], catalogos: [], reglas: [] })),
      metodologiaPorVersion: vi.fn().mockReturnValue(of({ versionFormularioId: 10, codigo: 'FAM_A_V1', version: 1, secciones: [], catalogos: [], reglas: [] })),
      obtenerCatalogoEstadosEvaluacion: vi.fn().mockReturnValue(of([{ codigo: 'APROBADA', etiqueta: 'Aprobada' }])),
      listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      listarRiesgos: vi.fn().mockReturnValue(of([])),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluaciones: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluacionesPaginadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([])),
      listarEvaluacionesConsolidadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 0, totalRiesgos: 0, totalRegistros: 0, totalPaginas: 0, modoAplicado: 'PREDETERMINADA', familiaResueltaId: 1, familiaResueltaCodigo: 'FAM_A', familiaResueltaNombre: 'Familia A', sinFamiliaPredeterminada: false, versionResueltaId: null, opciones: { familias: [], versiones: [], registradores: [] } })),
      obtenerEvaluacion: vi.fn().mockReturnValue(of({ evaId: 1, evaRiesgoId: 101, evaVersionId: 10, evaEstado: 'APROBADA', evaDataJson: '{}', evaDataCalcJson: '{}', evaFechaEval: '2026-12-17', evaUsrEval: 9001, evaVersionRow: 1, evaActivo: true })),
      obtenerRiesgo: vi.fn().mockReturnValue(of({ rieId: 101, rieCodigo: 'R-1', rieNombre: 'Riesgo 1', rieActivo: true })),
      listarControles: vi.fn().mockReturnValue(of([])),
      obtenerControlesPorEvaluacion: vi.fn().mockReturnValue(of([])),
      obtenerMitigacionBloque4: vi.fn().mockReturnValue(of({ planes: [] })),
      obtenerBloque6: vi.fn().mockReturnValue(of({ senalesAlerta: [], controles: [], estadoRiesgo: null, observacionesArea: null, observacionesUgr: null, puedeEditarObservacionesArea: false, puedeEditarObservacionesUgr: false })),
      previsualizarCalculoEvaluacion: vi.fn().mockReturnValue(of({ listo: true, evaDataCalcJson: '{}', evaVri: null, evaEtp: null, evaVrr: null, obligatoriosPendientes: [], calculosPendientes: [] })),
      obtenerProyeccionDinamicaEvaluacion: vi.fn()
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: serviceMock },
        { provide: GlobalHttpStateService, useValue: { limpiarError: vi.fn(), establecerError: vi.fn() } },
        { provide: AuthService, useValue: { esAdministrador: () => false, tieneModulo: () => true, usuarioActual: () => ({ id: 9001, rol: 'SUPERVISOR', modulosIds: [10] }) } },
        { provide: InstitutionalConfirmationService, useValue: { confirmar: vi.fn().mockResolvedValue(true) } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('resuelve la proyección por clave normalizada o identidad canónica sin exigir un id ajeno al contrato del formulario', () => {
    const projection = buildDynamicProjection(101, 11, 1, 'Familia A', 1);
    projection.secciones[0].campos[0].campoCanonicoId = 81;
    component.proyeccionEvaluacion.set(projection);

    const campoBase = {
      clave: 'CLAVE-1',
      etiqueta: 'Campo',
      tipo: 'numero',
      obligatorio: false,
      soloLectura: true
    };

    expect(component.valorProyeccion(campoBase)).toBe(0);
    expect(component.valorProyeccion({ ...campoBase, clave: 'alias-dinamico', campoCanonicoId: 81 })).toBe(0);
  });

  for (const [label, evaId, verId, verNum, count] of [
    ['Familia A V1 (10 campos)', 101, 11, 1, 10],
    ['Familia A V2 (15 campos)', 102, 12, 2, 15],
    ['Familia B V1 (25 campos)', 103, 21, 1, 25],
    ['Familia C V1 (150 campos)', 104, 31, 1, 150]
  ] as const) {
    it(`renderiza ${label} en modo 100% solo lectura sin inputs ni botones de edición`, () => {
      serviceMock['obtenerProyeccionDinamicaEvaluacion'].mockReturnValue(
        of(buildDynamicProjection(evaId, verId, verNum, label, count))
      );

      component.abrirMatrizCompletaDesdeConsolidado({
        evaId,
        evaRiesgoId: 100 + evaId,
        riesgoCodigo: `R-${evaId}`,
        riesgoNombre: `Riesgo ${evaId}`,
        familiaId: 10,
        familiaCodigo: `FAM_${verId}`,
        familiaNombre: label,
        familiaActiva: true,
        familiaArchivada: false,
        evaVersionId: verId,
        versionCodigo: `FAM_${verId}_V${verNum}`,
        versionNumero: verNum,
        versionEtiqueta: `v${verNum}`,
        versionEstado: 'PUBLISHED',
        versionVigente: true,
        registradorId: 9001,
        registradorNombre: 'Analista Histórico',
        registradorEmail: 'analista@xe.local',
        estado: 'APROBADA',
        fechaRegistro: '2026-12-17T10:00:00',
        tieneProyeccion: false
      });
      fixture.detectChanges();

      const detail = fixture.nativeElement.querySelector('[data-dynamic-evaluation-detail]') as HTMLElement | null;
      expect(detail).not.toBeNull();
      expect(detail?.querySelectorAll('[data-dynamic-field]').length).toBe(count);
      expect(detail?.querySelectorAll('input, select, textarea, button').length).toBe(0);
      expect(detail?.textContent).toContain('0');
      expect(detail?.textContent).toContain('No');
      expect(detail?.textContent).toContain('12.5');
    });
  }

  it('mantiene la estructura publicada de una sección y 19 campos aunque la proyección marque el contrato canónico', () => {
    const evaId = 106;
    const verId = 42;
    serviceMock['obtenerEvaluacion'].mockReturnValue(of({
      evaId,
      evaRiesgoId: 206,
      evaVersionId: verId,
      evaEstado: 'BORRADOR',
      evaDataJson: '{}',
      evaDataCalcJson: '{}',
      evaFechaEval: '2026-12-23T15:43:00',
      evaUsrEval: 9001,
      evaVersionRow: 1,
      evaActivo: true
    }));
    serviceMock['obtenerVersionFormulario'].mockReturnValue(of({
      verId,
      verFamiliaId: 10,
      verCodigo: 'MR_RH01',
      verVersion: 2,
      verJson: JSON.stringify({
        secciones: [{
          id: 'sec_1',
          orden: 1,
          titulo: 'Sección Matriz de Riesgos Recursos Humanos v2',
          campos: Array.from({ length: 19 }, (_, index) => ({
            clave: `clave_${index + 1}`,
            etiqueta: `Campo ${index + 1}`,
            tipo: 'texto',
            obligatorio: false,
            soloLectura: true
          }))
        }]
      }),
      verHash: 'hash-42',
      verEstado: 'PUBLISHED',
      verVigente: true,
      verFechaCreacion: '2026-12-23',
      verUsrCreacion: 1
    }));
    serviceMock['obtenerProyeccionDinamicaEvaluacion'].mockReturnValue(
      of(buildDynamicProjection(evaId, verId, 2, 'Matriz de Riesgos Recursos Humanos', 19))
    );

    component.abrirMatrizCompletaDesdeConsolidado({
      evaId,
      evaRiesgoId: 206,
      riesgoCodigo: 'ROTR-AFIL-1',
      riesgoNombre: 'Riesgo institucional',
      familiaId: 10,
      familiaCodigo: 'MR_RH01',
      familiaNombre: 'Matriz de Riesgos Recursos Humanos',
      familiaActiva: true,
      familiaArchivada: false,
      evaVersionId: verId,
      versionCodigo: 'MR_RH01',
      versionNumero: 2,
      versionEtiqueta: 'v2',
      versionEstado: 'PUBLISHED',
      versionVigente: true,
      registradorId: 9001,
      registradorNombre: 'Analista Histórico',
      registradorEmail: null,
      estado: 'BORRADOR',
      fechaRegistro: '2026-12-23T15:43:00',
      tieneProyeccion: false
    });
    fixture.detectChanges();

    expect(component.usarVistaDinamicaMatrizCompleta()).toBe(true);
    expect(fixture.nativeElement.querySelectorAll('[data-dynamic-section]')).toHaveLength(1);
    expect(fixture.nativeElement.querySelectorAll('[data-dynamic-field]')).toHaveLength(19);
    expect(fixture.nativeElement.querySelectorAll('[data-matrix-block]')).toHaveLength(0);
    expect(fixture.nativeElement.querySelectorAll('[data-matrix-field]')).toHaveLength(0);
    expect(fixture.nativeElement.textContent).not.toContain('6. Monitoreo, Efectividad y Observaciones');
  });

  it('abre el detalle dinámico histórico desde Ver en Evaluaciones con la identidad exacta', () => {
    const evaId = 105;
    const verId = 41;
    serviceMock['obtenerEvaluacion'].mockReturnValue(of({
      evaId,
      evaRiesgoId: 205,
      evaVersionId: verId,
      evaEstado: 'APROBADA',
      evaDataJson: '{}',
      evaDataCalcJson: '{}',
      evaFechaEval: '2026-12-17',
      evaUsrEval: 9001,
      evaVersionRow: 1,
      evaActivo: true
    }));
    serviceMock['obtenerVersionFormulario'].mockReturnValue(of({
      verId,
      verFamiliaId: 10,
      verCodigo: 'FAM_41_V3',
      verVersion: 3,
      verJson: '{"secciones":[]}',
      verHash: 'hash-41',
      verEstado: 'PUBLISHED',
      verVigente: false,
      verFechaCreacion: '2026-01-01',
      verUsrCreacion: 1
    }));
    serviceMock['obtenerProyeccionDinamicaEvaluacion'].mockReturnValue(
      of(buildDynamicProjection(evaId, verId, 3, 'Familia histórica', 15))
    );
    component.evaluaciones.set([{
      evaId,
      evaRiesgoId: 205,
      riesgoCodigo: 'R-105',
      riesgoNombre: 'Riesgo 105',
      evaVersionId: verId,
      versionCodigo: 'FAM_41_V3',
      versionNumero: 3,
      estado: 'APROBADA',
      evaEstado: 'APROBADA',
      vri: null,
      vrr: null,
      nivelResidual: null,
      fechaEval: '2026-12-17'
    }]);
    fixture.detectChanges();

    const verButton = fixture.nativeElement.querySelector(
      '#panel-evaluaciones button[aria-label="Ver evaluación"]'
    ) as HTMLButtonElement | null;
    expect(verButton).not.toBeNull();
    verButton?.click();
    fixture.detectChanges();

    expect(serviceMock['obtenerProyeccionDinamicaEvaluacion']).toHaveBeenCalledWith(evaId);
    expect(component.modalMatrizCompletaAbierto()).toBe(true);
    expect(component.detalleDesdeEvaluaciones()).toBe(true);
    expect(component.modalVerAbierto()).toBe(false);
    expect(fixture.nativeElement.querySelector('#titulo-modal-ver')?.textContent).toContain(`Evaluación #${evaId}`);
    expect(fixture.nativeElement.querySelector('[data-matrix-modal="complete"] [aria-label="Cerrar vista"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[data-matrix-modal="complete"] [aria-label="Cerrar vista de evaluación"]')).not.toBeNull();
    expect(component.proyeccionDinamicaMatriz()?.evaluationId).toBe(evaId);
    expect(component.proyeccionDinamicaMatriz()?.versionId).toBe(verId);
    expect(fixture.nativeElement.querySelectorAll('[data-dynamic-evaluation-detail] [data-dynamic-field]')).toHaveLength(15);
  });

  it('presenta etiquetas visibles de cálculos de la versión y separa efectividad de mitigación y monitoreo', () => {
    const evaId = 117;
    const verId = 42;
    const projection = buildDynamicProjection(evaId, verId, 2, 'Matriz de Riesgos Recursos Humanos', 2);
    projection.secciones[0].campos[0] = {
      ...projection.secciones[0].campos[0],
      campoId: 'calc-personalizado',
      clave: 'resultado_personalizado',
      etiqueta: 'Resultado visible de MR_RH01 v2',
      esCalculado: true
    };
    projection.resumenCalculosPersistidos = {
      resultado_personalizado: 4,
      nivel_riesgo_inherente: 'ALTO'
    };
    projection.controles = [{
      evaluationId: evaId,
      controlId: 9801,
      tipo: 'PREVENTIVO',
      descripcion: 'Control manual activo',
      automatizacion: 'MANUAL',
      estado: 'ACTIVO',
      estadoMonitoreo: null,
      efectividadMonitoreo: null,
      historialEfectividad: [{ id: 9901, efectividad: 4, comentario: 'Prueba de llenado de formulario 2' }]
    }];
    serviceMock['obtenerProyeccionDinamicaEvaluacion'].mockReturnValue(of(projection));

    component.abrirMatrizCompletaDesdeConsolidado({
      evaId,
      evaRiesgoId: 217,
      riesgoCodigo: 'RIESGO-117',
      riesgoNombre: 'Riesgo de prueba',
      familiaId: 10,
      familiaCodigo: 'MR_RH01',
      familiaNombre: 'Matriz de Riesgos Recursos Humanos',
      familiaActiva: true,
      familiaArchivada: false,
      evaVersionId: verId,
      versionCodigo: 'MR_RH01',
      versionNumero: 2,
      versionEtiqueta: 'v2',
      versionEstado: 'PUBLISHED',
      versionVigente: true,
      registradorId: 9001,
      registradorNombre: 'Analista',
      registradorEmail: null,
      estado: 'BORRADOR',
      fechaRegistro: '2026-12-26T13:24:00',
      tieneProyeccion: true
    });
    fixture.detectChanges();

    const detailText = (fixture.nativeElement.querySelector('[data-dynamic-evaluation-detail]') as HTMLElement).textContent ?? '';
    expect(detailText).toContain('Resultado visible de MR_RH01 v2');
    expect(detailText).toContain(obtenerCampoCanonicoPorClave('nivel_riesgo_inherente')?.etiquetaCanonica);
    expect(detailText).not.toContain('resultado_personalizado');
    expect(detailText).not.toContain('nivel_riesgo_inherente');
    expect(detailText).toContain('4%');
    expect(detailText).toContain('Prueba de llenado de formulario 2');
    expect(detailText).toContain('Manual');
    expect(detailText).toContain('Activo');
    expect(detailText).toContain('Sin registro de estado');
    expect(detailText).toContain('Sin registro de efectividad');
  });

  it('prioriza el cálculo dinámico actual sobre una proyección persistida para la misma clave de versión', () => {
    const evaId = 119;
    const verId = 42;
    const field: CampoFormulario = {
      clave: 'resultado_dinamico_v2',
      etiqueta: 'Resultado calculado de esta versión',
      tipo: 'formula',
      formula: 'entrada * 3',
      obligatorio: false,
      soloLectura: true
    };
    const projection = buildDynamicProjection(evaId, verId, 2, 'Familia de prueba', 1);
    projection.secciones[0].campos[0] = {
      ...projection.secciones[0].campos[0],
      clave: field.clave,
      etiqueta: field.etiqueta,
      esCalculado: true,
      valor: 'Pendiente',
      estado: 'PENDING'
    };
    component.proyeccionEvaluacion.set(projection);
    component.evaluacionSeleccionada.set({
      evaId,
      evaRiesgoId: 219,
      evaVersionId: verId,
      evaEstado: 'BORRADOR',
      evaDataJson: '{"entrada":5}',
      evaDataCalcJson: '{"resultado_dinamico_v2":"Pendiente"}',
      evaFechaEval: '2026-12-28T10:00:00Z',
      evaUsrEval: 1,
      evaVersionRow: 1,
      evaActivo: true
    } satisfies EvaluacionRiesgoDto);

    component.calculoPreview.set({
      listo: true,
      evaDataCalcJson: '{"resultado_dinamico_v2":15}',
      evaVri: null,
      evaEtp: null,
      evaVrr: null,
      obligatoriosPendientes: [],
      calculosPendientes: []
    });
    expect(component.valorRespuesta(field)).toBe(15);

    component.calculoPreview.set({
      listo: false,
      evaDataCalcJson: '{}',
      evaVri: null,
      evaEtp: null,
      evaVrr: null,
      obligatoriosPendientes: [],
      calculosPendientes: [field.clave]
    });
    expect(component.valorRespuesta(field)).toBe('Pendiente');

    component.calculoPreview.set(null);
    component.actualizandoCalculo.set(true);
    expect(component.valorRespuesta(field)).toBe('Calculando…');
  });

  it('rechaza fail-closed una respuesta con EVA_ID o VER_ID distinto y descarta respuestas tardías al cerrar', () => {
    serviceMock['obtenerProyeccionDinamicaEvaluacion'].mockReturnValueOnce(
      of(buildDynamicProjection(999, 11, 1, 'Otro registro', 10))
    );

    component.abrirMatrizCompleta({
      evaId: 101,
      evaRiesgoId: 201,
      riesgoCodigo: 'R-101',
      riesgoNombre: 'Riesgo 101',
      evaVersionId: 11,
      versionCodigo: 'V1',
      versionNumero: 1,
      estado: 'APROBADA',
      evaEstado: 'APROBADA',
      vri: null,
      vrr: null,
      nivelResidual: null,
      fechaEval: '2026-12-17'
    });
    fixture.detectChanges();

    expect(component.proyeccionDinamicaMatriz()).toBeNull();
    expect(component.proyeccionDinamicaError()).toContain('no coincide');

    const tardia = new Subject<DynamicEvaluationProjectionDto>();
    serviceMock['obtenerProyeccionDinamicaEvaluacion'].mockReturnValueOnce(tardia.asObservable());
    component.abrirMatrizCompleta({
      evaId: 102,
      evaRiesgoId: 202,
      riesgoCodigo: 'R-102',
      riesgoNombre: 'Riesgo 102',
      evaVersionId: 12,
      versionCodigo: 'V2',
      versionNumero: 2,
      estado: 'APROBADA',
      evaEstado: 'APROBADA',
      vri: null,
      vrr: null,
      nivelResidual: null,
      fechaEval: '2026-12-17'
    });
    component.cerrarMatrizCompleta();
    tardia.next(buildDynamicProjection(102, 12, 2, 'Tardía', 15));

    expect(component.modalMatrizCompletaAbierto()).toBe(false);
    expect(component.proyeccionDinamicaMatriz()).toBeNull();
  });

  it('falla cerrado con error explícito ante integridad de versión inválida (HTTP 409) sin degradar a un formulario estático', () => {
    serviceMock['obtenerProyeccionDinamicaEvaluacion'].mockReturnValueOnce(
      throwError(() => ({ status: 409, error: { mensaje: 'Inconsistencia de integridad (VER_HASH) detectada.' } }))
    );

    component.abrirMatrizCompleta({
      evaId: 109,
      evaRiesgoId: 209,
      riesgoCodigo: 'R-109',
      riesgoNombre: 'Riesgo con hash corrupto',
      evaVersionId: 19,
      versionCodigo: 'V1',
      versionNumero: 1,
      estado: 'APROBADA',
      evaEstado: 'APROBADA',
      vri: 4,
      vrr: 2,
      nivelResidual: 'BAJO',
      fechaEval: '2026-12-18'
    });
    fixture.detectChanges();

    expect(component.proyeccionDinamicaErrorBloqueante()).toBe(true);
    const alert = fixture.nativeElement.querySelector('[data-matrix-contract-error]') as HTMLElement | null;
    expect(alert).not.toBeNull();
    expect(alert?.textContent).toContain('VER_HASH');
    expect(fixture.nativeElement.querySelector('[data-matrix-block="1"]')).toBeNull();
  });
});
