import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { GlobalHttpStateService } from '../../../../../core/services/global-http-state.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import {
  EvaluacionesPaginadasDto,
  FamiliaFormularioDto,
  VersionFormularioDto
} from '../../models/matrices-riesgos.models';
import { DynamicEvaluationProjectionDto } from '../../models/dynamic-evaluation-projection.models';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosComponent — pestañas y cargas independientes', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let serviceMock: any;
  let authServiceMock: any;
  let globalStateMock: any;
  let confirmationMock: { confirm: ReturnType<typeof vi.fn> };

  const mockFamilia: FamiliaFormularioDto = {
    famId: 1,
    famCodigo: 'MATRIZ_RIESGOS_LAFT',
    famNombre: 'Matriz de Riesgos LAFT',
    famDescripcion: 'Descripción',
    famActivo: true,
    famFechaCreacion: '2026-08-01',
    totalVersiones: 1,
    tieneVersionVigente: true
  };

  const mockVersion: VersionFormularioDto = {
    verId: 10,
    verFamiliaId: 1,
    verCodigo: 'V1.0',
    verVersion: 1,
    verJson: '{}',
    verHash: 'hash123',
    verEstado: 'PUBLISHED',
    verVigente: true,
    verUsrCreacion: 1,
    verFechaCreacion: '2026-08-01'
  };

  const mockPaginado: EvaluacionesPaginadasDto = {
    items: [
      {
        evaId: 101,
        evaRiesgoId: 5,
        riesgoCodigo: 'RIE-005',
        riesgoNombre: 'Riesgo Test 5',
        evaVersionId: 10,
        versionCodigo: 'V1.0',
        versionNumero: 1,
        estado: 'REGISTRADA',
        fechaEval: '2026-08-17',
        vri: 12,
        vrr: 4,
        nivelResidual: 'BAJO'
      },
      {
        evaId: 102,
        evaRiesgoId: 6,
        riesgoCodigo: 'RIE-006',
        riesgoNombre: 'Riesgo Test 6',
        evaVersionId: 10,
        versionCodigo: 'V1.0',
        versionNumero: 1,
        estado: 'EN_REVISION',
        fechaEval: '2026-08-17',
        vri: 8,
        vrr: 2,
        nivelResidual: 'BAJO'
      }
    ],
    totalRegistros: 2,
    pagina: 1,
    registrosPorPagina: 10,
    totalPaginas: 1
  };

  beforeEach(async () => {
    serviceMock = {
      listarFamiliasFormulario: vi.fn().mockReturnValue(of([mockFamilia])),
     listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [mockFamilia], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1, totales: { totalFamilias: 1, activas: 1, inactivas: 0, archivadas: 0, totalVersiones: 1 } })),
      listarVersionesFormulario: vi.fn().mockReturnValue(of([mockVersion])),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([mockVersion])),
      obtenerFormularioVigente: vi.fn().mockReturnValue(of({
        secciones: [],
        versionVigente: mockVersion
      })),
      obtenerVersionVigenteFormulario: vi.fn().mockReturnValue(of(mockVersion)),
      obtenerFormularioPorDefinicion: vi.fn().mockReturnValue(of({
        secciones: [],
        versionVigente: mockVersion
      })),
      metodologiaVigente: vi.fn().mockReturnValue(of({ secciones: [] })),
      metodologiaPorVersion: vi.fn().mockReturnValue(of({ secciones: [] })),
      listarRiesgosCatalogos: vi.fn().mockReturnValue(of([])),
      listarRiesgos: vi.fn().mockReturnValue(of([])),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 200, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluacionesRiesgoPaginadas: vi.fn().mockReturnValue(of(mockPaginado)),
      listarEvaluaciones: vi.fn().mockReturnValue(of(mockPaginado)),
      obtenerMitigacionBloque4: vi.fn().mockReturnValue(of({ cantidadAcciones: 0, planes: [] })),
      obtenerBloque6: vi.fn().mockReturnValue(of({ senalesAlerta: [], estadoRiesgo: null, controles: [], observacionesArea: null, observacionesUgr: null, puedeEditarObservacionesArea: false, puedeEditarObservacionesUgr: false })),
      obtenerConsolidadoReporte: vi.fn().mockReturnValue(of([])),
      obtenerConsolidadoPaginado: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRiesgos: 0, totalConEvaluacionOficial: 0, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } })),
      listarEvaluacionesConsolidadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 0, totalRiesgos: 0, totalRegistros: 0, totalPaginas: 0, modoAplicado: 'PREDETERMINADA', familiaResueltaId: 1, familiaResueltaCodigo: 'MATRIZ_RIESGOS_LAFT', familiaResueltaNombre: 'Matriz LAFT', sinFamiliaPredeterminada: false, versionResueltaId: null, opciones: { familias: [], versiones: [], registradores: [] } })),
      obtenerConsolidado: vi.fn().mockReturnValue(of([]))
    };

    authServiceMock = {
      tieneRol: vi.fn().mockReturnValue(true)
    };

    globalStateMock = {
      limpiarError: vi.fn()
    };
    confirmationMock = { confirm: vi.fn().mockResolvedValue(false) };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: serviceMock },
        { provide: AuthService, useValue: authServiceMock },
        { provide: GlobalHttpStateService, useValue: globalStateMock },
        { provide: InstitutionalConfirmationService, useValue: confirmationMock }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
  });

  // 1. evaluaciones inicia como Array.
  it('1. evaluaciones inicia como Array vacio', () => {
    expect(Array.isArray(component.evaluaciones())).toBe(true);
    expect(component.evaluaciones().length).toBe(0);
  });

  // 2. respuesta paginada válida mantiene evaluaciones como Array.
  it('2. respuesta paginada valida mantiene evaluaciones como Array', () => {
    component.cargarEvaluaciones();
    expect(Array.isArray(component.evaluaciones())).toBe(true);
    expect(component.evaluaciones().length).toBe(2);
    expect(component.evaluaciones()[0].evaId).toBe(101);
  });

  // 3. contarEvaluacionesPorEstado funciona bajo contrato Array.
  it('3. contarEvaluacionesPorEstado funciona bajo contrato Array', () => {
    component.cargarEvaluaciones();
    expect(component.contarEvaluacionesPorEstado('REGISTRADA')).toBe(1);
    expect(component.contarEvaluacionesPorEstado('EN_REVISION')).toBe(1);
    expect(component.contarEvaluacionesPorEstado('APROBADA')).toBe(0);
  });

  // 4. fallo versión vigente no bloquea Evaluaciones.
  it('4. fallo version vigente no bloquea Evaluaciones', () => {
    serviceMock.obtenerVersionVigenteFormulario.mockReturnValue(throwError(() => new Error('Error backend')));
    component.cargarFormularioVigente();
    component.cargarEvaluaciones();

    expect(component.errorFormulario()).toBeTruthy();
    expect(Array.isArray(component.evaluaciones())).toBe(true);
    expect(component.evaluaciones().length).toBe(2);
  });

  // 5. fallo metodología no bloquea Evaluaciones.
  it('5. fallo metodologia no bloquea Evaluaciones', () => {
    serviceMock.obtenerVersionVigenteFormulario.mockReturnValue(of(mockVersion));
    serviceMock.metodologiaVigente.mockReturnValue(throwError(() => new Error('Error metodologia')));

    component.cargarFormularioVigente();
    component.cargarEvaluaciones();

    expect(component.errorFormulario()).toBeTruthy();
    expect(component.cargandoFormulario()).toBe(false);
    expect(Array.isArray(component.evaluaciones())).toBe(true);
    expect(component.evaluaciones().length).toBe(2);
    expect(component.errorEvaluaciones()).toBeNull();
  });

  // 6. fallo Evaluaciones no bloquea otras tabs.
  it('6. fallo Evaluaciones no bloquea otras tabs', () => {
    serviceMock.listarEvaluaciones.mockReturnValue(throwError(() => new Error('Error al listar')));
    component.cargarEvaluaciones();

    expect(component.errorEvaluaciones()).toBeTruthy();
    expect(component.evaluaciones().length).toBe(0);
    expect(component.tab()).toBe('evaluaciones');

    component.seleccionarTab('consolidado');
    expect(component.tab()).toBe('consolidado');
  });

  // 7. fallo Consolidado no bloquea otras tabs.
  it('7. fallo Consolidado no bloquea otras tabs', () => {
    serviceMock.listarEvaluacionesConsolidadas.mockReturnValue(throwError(() => new Error('Error consolidado')));
    component.seleccionarTab('consolidado');

    expect(component.errorConsolidado()).toBeTruthy();
    expect(component.tab()).toBe('consolidado');

    component.seleccionarTab('evaluaciones');
    expect(component.tab()).toBe('evaluaciones');
  });

  // 8. fallo Plantillas no bloquea otras tabs.
  it('8. fallo Plantillas no bloquea otras tabs', () => {
    serviceMock.listarFamiliasFormularioPaginadas.mockReturnValue(throwError(() => new Error('Error familias')));
    component.seleccionarTab('plantillas');

    expect(component.familias().length).toBe(0);
    expect(component.tab()).toBe('plantillas');

    component.seleccionarTab('evaluaciones');
    expect(component.tab()).toBe('evaluaciones');
  });

  // 9. loading Evaluaciones no bloquea tablist.
  it('9. loading Evaluaciones no bloquea tablist', () => {
    component.cargandoEvaluaciones.set(true);
    fixture.detectChanges();

    const compiled = fixture.nativeElement as HTMLElement;
    const tabList = compiled.querySelector('[role="tablist"]');
    expect(tabList).not.toBeNull();
  });

  // 10. entrada a Plantillas carga solamente el gestor de familias; el historial se solicita al abrir versiones.
  it('10. entrada a Plantillas carga el gestor sin solicitar historial anticipadamente', () => {
    serviceMock.listarHistorialVersionesFormulario.mockClear();
    serviceMock.listarFamiliasFormulario.mockClear();

    component.seleccionarTab('plantillas');

    expect(serviceMock.listarFamiliasFormularioPaginadas).toHaveBeenCalledTimes(1);
    expect(serviceMock.listarHistorialVersionesFormulario).not.toHaveBeenCalled();
  });

  // 11. cambio rápido de pestañas no mezcla loading/error.
  it('11. cambio rapido de pestañas no mezcla loading/error', () => {
    component.cargandoEvaluaciones.set(true);
    component.errorEvaluaciones.set('Error eval');

    component.seleccionarTab('consolidado');

    expect(component.cargandoEvaluaciones()).toBe(true);
    expect(component.errorEvaluaciones()).toBe('Error eval');
    expect(component.cargandoConsolidado()).toBe(false);
    expect(component.errorConsolidado()).toBeNull();
  });

  it('12. cada pestana expone exactamente sus filtros y no cruza controles de otro dominio', () => {
    const assertOnly = (tab: 'evaluaciones' | 'consolidado' | 'plantillas', present: string[], absent: string[]) => {
      component.tab.set(tab);
      fixture.detectChanges();
      const root = fixture.nativeElement as HTMLElement;
      for (const selector of present) expect(root.querySelector(selector)).not.toBeNull();
      for (const selector of absent) expect(root.querySelector(selector)).toBeNull();
    };

    assertOnly('evaluaciones', ['#filtro-buscar', '#filtro-estado', '#filtro-registros-por-pagina'], ['#consolidado-buscar', '#gestor-buscar-familia']);
    assertOnly('consolidado', ['#consolidado-buscar', '#consolidado-estado'], ['#filtro-buscar', '#gestor-buscar-familia']);
    assertOnly('plantillas', ['#gestor-buscar-familia', '#gestor-estado-familia', '#gestor-vigencia-familia'], ['#filtro-buscar', '#consolidado-buscar']);
  });

  it('13. renderiza un solo bloque superior de KPIs contextual a la pestana activa', () => {
    const kpis = () => (fixture.nativeElement as HTMLElement).querySelectorAll('[data-ui-kpis-context]');
    component.totalRegistrosConsolidado.set(11);

    component.tab.set('evaluaciones');
    fixture.detectChanges();
    expect(kpis()).toHaveLength(1);
    expect(kpis()[0].textContent).toContain('Total evaluaciones');

    component.tab.set('consolidado');
    fixture.detectChanges();
    expect(kpis()).toHaveLength(1);
    expect(kpis()[0].textContent).toContain('Evaluaciones consolidadas');
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-kpi="matrices-registradas"]')?.textContent?.trim()).toBe('11');
    expect(component.filtroEstadoConsolidado()).toBe('TODOS');
    expect(component['consultaEvaluacionesConsolidadasActual']().estado).toBeUndefined();
    expect(kpis()[0].textContent).not.toContain('Solo evaluaciones con estado vigente APROBADA');
    expect(kpis()[0].textContent).not.toContain('Total evaluaciones');

    component.tab.set('plantillas');
    fixture.detectChanges();
    expect(kpis()).toHaveLength(1);
    expect(kpis()[0].textContent).toContain('Total familias');
    expect(kpis()[0].textContent).not.toContain('Total evaluaciones');
  });

  it('14. conserva tres pestañas y reserva Matriz completa exclusivamente como modal', () => {
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const tabs = Array.from(root.querySelectorAll('[role="tab"]')).map(tab => tab.textContent?.trim());
    expect(tabs).toEqual(['Evaluaciones', 'Evaluaciones consolidadas', 'Plantillas']);
    expect(root.querySelector('#tab-matriz-completa')).toBeNull();
    expect(root.querySelector('#panel-matriz-completa')).toBeNull();
    expect(root.querySelector('[data-matrix-modal="complete"]')).toBeNull();
  });

  it('15. conserva el estado activo institucional de las pestañas secundarias', () => {
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const tabs = Array.from(root.querySelectorAll('button[role="tab"]')) as HTMLButtonElement[];
    expect(tabs).toHaveLength(3);
    expect(tabs[0].getAttribute('aria-selected')).toBe('true');
    expect(tabs[0].classList.contains('institutional-selection__item')).toBe(true);
    expect(tabs[1].classList.contains('institutional-selection__item')).toBe(true);

    tabs[1].click();
    fixture.detectChanges();
    expect(tabs[1].getAttribute('aria-selected')).toBe('true');
    expect(tabs[1].classList.contains('institutional-selection__item')).toBe(true);
    expect(tabs[0].classList.contains('institutional-selection__item')).toBe(true);
  });

  it('16. renderiza solo los 19 campos de la versión en orden, conserva GTIC y no usa bloques estáticos', () => {
    component.evaluacionResumenSeleccionada.set(mockPaginado.items[0]);
    component.evaluacionSeleccionada.set({
      evaId: 101,
      evaRiesgoId: 5,
      evaVersionId: 10,
      evaEstado: 'BORRADOR',
      evaDataJson: '{"area_principal":"Área de Cumplimiento","frecuencia_inherente":"3","impacto_inherente":"3","dueno_riesgo":"Responsable"}',
      evaDataCalcJson: '{"nivel_riesgo_inherente":"RIESGO_MEDIO"}',
      evaVri: 5,
      evaFechaEval: '2026-08-17T00:00:00',
      evaUsrEval: 1,
      evaVersionRow: 1,
      evaActivo: true
    });
    component.respuestas.set({ area_principal: 'Área de Cumplimiento', frecuencia_inherente: '3', impacto_inherente: '3', dueno_riesgo: 'Responsable' });
    component.riesgoMaestroMatriz.set({ rieId: 5, rieCodigo: 'RIE-005', rieNombre: 'Riesgo maestro', rieDescripcion: 'Descripción maestra', rieActivo: true, rieUsrCreacion: 1, rieFechaCreacion: '2026-08-01' });
    const configuredFields = component.camposMatrizCompleta.slice(0, 19);
    const projection: DynamicEvaluationProjectionDto = {
      evaluationId: 101,
      riskId: 5,
      riskCode: 'RIE-005',
      riskName: 'Riesgo maestro',
      riskDescription: 'Descripción maestra',
      familyId: 1,
      familyCode: 'MATRIZ_RIESGOS_LAFT',
      familyName: 'Matriz de Riesgos LAFT',
      familyActive: true,
      familyArchived: false,
      versionId: 10,
      versionCode: 'V1.0',
      versionNumber: 1,
      versionState: 'PUBLISHED',
      versionHash: 'hash123',
      versionCurrent: true,
      registradorId: 1,
      registradorNombre: 'Analista',
      registradorEmail: null,
      estado: 'BORRADOR',
      fechaRegistro: '2026-08-17T00:00:00',
      versionRow: 1,
      totalSecciones: 1,
      totalCampos: configuredFields.length,
      totalCamposVisibles: configuredFields.length,
      secciones: [{
        seccionId: 'riesgo-inherente',
        orden: 1,
        titulo: '1. Identificación y evaluación del riesgo inherente',
        descripcion: null,
        campos: configuredFields.map(field => ({
          campoId: `campo-${field.ordinal}`,
          clave: field.key ?? `campo-${field.ordinal}`,
          etiqueta: field.label,
          campoCanonicoId: field.ordinal,
          tipo: 'texto',
          orden: field.ordinal,
          requerido: false,
          esCalculado: field.mode === 'COMPUTED',
          soloLectura: true,
          visible: true,
          cardinalidad: 'SCALAR',
          origen: field.mode === 'COMPUTED' ? 'CALCULATED' : 'CAPTURED',
          valor: field.ordinal === 3 ? 'Área de Cumplimiento' : null,
          valorVisible: field.ordinal === 3 ? 'Área de Cumplimiento' : null,
          estado: field.ordinal === 3 ? 'VALUE' : 'EMPTY',
          catalogoCodigo: null,
          catalogoRevisionId: null,
          catalogoNombre: null
        }))
      }],
      resumenCalculosPersistidos: {},
      datosComplementarios: { controlesCount: 0, planesCount: 0, tieneProyeccionInstitucional: false }
    };
    component.proyeccionDinamicaMatriz.set(projection);
    component.modalMatrizCompletaAbierto.set(true);
    expect(component.valorCampoMatriz(component.camposMatrizCompleta[2])).toBe('Área de Cumplimiento');
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const fields = Array.from(root.querySelectorAll('[data-matrix-view="complete"] [data-dynamic-field]'));
    expect(fields).toHaveLength(19);
    expect(fields.map(field => field.getAttribute('data-dynamic-field'))).toEqual(
      configuredFields.map(field => field.key ?? `campo-${field.ordinal}`)
    );
    const visibleLabels = fields.map(field => field.querySelector('dt span')?.textContent?.trim());
    expect(visibleLabels).toEqual(configuredFields.map(field => field.label));
    expect(fields[0].textContent).not.toContain('101');
    expect(fields[2].textContent).toContain('Área de Cumplimiento');
    expect(fields[3].textContent).toContain('Vacío');
    expect(fields[11].textContent).toContain('Calculado persistido');
    expect(fields[12].textContent).toContain('Calculado persistido');
    expect(fields[11].querySelector('[aria-readonly="true"]')).not.toBeNull();
    expect(fields[12].querySelector('[aria-readonly="true"]')).not.toBeNull();
    expect(root.querySelectorAll('[data-matrix-block], [data-matrix-field]')).toHaveLength(0);
    expect(root.querySelectorAll('[data-dynamic-section]')).toHaveLength(1);
    expect(root.querySelector('[data-matrix-modal="complete"] .modal-size-workspace')).not.toBeNull();
  });

  it('17. abre la Matriz completa desde un borrador con el ID exacto de evaluación', () => {
    const abrirMatriz = vi.spyOn(component, 'abrirMatrizCompleta').mockImplementation(() => undefined);
    component.consolidadoEvaluaciones.set([{
      evaId: 101,
      evaRiesgoId: 5,
      riesgoCodigo: 'RIE-005',
      riesgoNombre: 'Riesgo operativo',
      familiaId: 1,
      familiaCodigo: 'FAM_A',
      familiaNombre: 'Familia A',
      familiaActiva: true,
      familiaArchivada: false,
      evaVersionId: 10,
      versionCodigo: 'MP01',
      versionNumero: 1,
      versionEtiqueta: 'v1',
      versionEstado: 'PUBLISHED',
      versionVigente: true,
      registradorId: 7,
      registradorNombre: 'Dueño 1',
      registradorEmail: 'dueno@ihss.local',
      estado: 'BORRADOR',
      fechaRegistro: '2026-12-10T10:00:00',
      tieneProyeccion: false
    }]);
    component.totalRegistrosConsolidado.set(1);
    component.tab.set('consolidado');
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const superficieTabla = root.querySelector('[aria-label="Tabla de evaluaciones de riesgo consolidadas"]') as HTMLElement | null;
    expect(superficieTabla).not.toBeNull();
    expect(superficieTabla?.className).toContain('h-[55vh]');
    expect(superficieTabla?.className).toContain('overflow-y-scroll');
    expect(superficieTabla?.className).toContain('overflow-x-auto');
    const acciones = root.querySelector('[data-consolidado-actions]') as HTMLElement | null;
    expect(acciones).not.toBeNull();
    expect(acciones?.classList.contains('flex-nowrap')).toBe(true);
    const encabezados = Array.from(root.querySelectorAll('#panel-consolidado thead th')).map(th => th.textContent?.trim());
    expect(encabezados).toEqual([
      'N.º', 'Código', 'Riesgo', 'Familia', 'Versión', 'Registrador',
      'Fecha de registro', 'Estado', 'Acciones'
    ]);
    const fila = root.querySelector('#panel-consolidado tbody tr') as HTMLTableRowElement;
    expect(fila.cells).toHaveLength(9);
    expect(fila.cells[1].textContent).toContain('EVA-101');
    expect(fila.cells[4].textContent).toContain('v1');
    expect(fila.cells[8].querySelector('[aria-label="Ver Matriz completa"]')).not.toBeNull();
    const etiquetas = Array.from(acciones?.querySelectorAll('button') ?? []).map(button => button.getAttribute('aria-label'));
    expect(etiquetas).toEqual(['Ver Matriz completa']);
    expect(root.querySelectorAll('#panel-consolidado [aria-label="Ver detalle del consolidado"]')).toHaveLength(0);
    expect(root.querySelectorAll('#panel-evaluaciones [aria-label="Ver Matriz completa"]')).toHaveLength(0);

    (root.querySelector('[data-matrix-open="complete"]') as HTMLButtonElement).click();
    expect(abrirMatriz).toHaveBeenCalledWith(expect.objectContaining({ evaId: 101, estado: 'BORRADOR' }));
  });

  it('muestra el mensaje de ausencia general para filtros del Consolidado', () => {
    component.tab.set('consolidado');
    component.consolidadoEvaluaciones.set([]);
    component.consolidadoInicializado.set(true);
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('#panel-consolidado');
    expect(panel?.textContent).toContain('No se encontraron evaluaciones con los filtros seleccionados.');
    expect(panel?.textContent).not.toContain('Sin evaluaciones aprobadas');
  });

  it('mantiene las alertas de página separadas y limpia sólo las alertas del editor al cerrar/reabrir', () => {
    component.error.set('Error genuino de página');
    component.nuevaEvaluacion();
    component['mostrarError']('Error de nueva evaluación');
    expect(component.errorNuevaEvaluacion()).toBe('Error de nueva evaluación');
    expect(component.error()).toBe('Error genuino de página');

    component.cerrarModalNuevaEvaluacion();
    expect(component.errorNuevaEvaluacion()).toBeNull();
    expect(component.error()).toBe('Error genuino de página');
    component.nuevaEvaluacion();
    expect(component.errorNuevaEvaluacion()).toBeNull();
    expect(component.error()).toBe('Error genuino de página');

    component.modalNuevaEvaluacionAbierto.set(false);
    component.modalEditarAbierto.set(true);
    component['mostrarError']('Error de edición');
    expect(component.errorEdicionEvaluacion()).toBe('Error de edición');
    expect(component.error()).toBe('Error genuino de página');
    component.cerrarModalEditar();
    expect(component.errorEdicionEvaluacion()).toBeNull();
    expect(component.error()).toBe('Error genuino de página');
  });
  it('uses institutional confirmation for dirty evaluation close and keeps the edit open when cancelled', async () => {
    component.modalEditarAbierto.set(true);
    component.cambiosSinGuardar.set(true);

    component.cerrarModalEditar();
    await Promise.resolve();

    expect(confirmationMock.confirm).toHaveBeenCalledWith(expect.objectContaining({
      title: 'Hay cambios sin guardar',
      confirmLabel: 'Descartar cambios',
      cancelLabel: 'Continuar editando',
      confirmIcon: 'reject'
    }));
    expect(component.modalEditarAbierto()).toBe(true);
    expect(component.cambiosSinGuardar()).toBe(true);
  });

  it('discards a dirty new evaluation only after institutional confirmation', async () => {
    confirmationMock.confirm.mockResolvedValue(true);
    component.modalNuevaEvaluacionAbierto.set(true);
    component.cambiosSinGuardar.set(true);

    component.cerrarModalNuevaEvaluacion();
    await Promise.resolve();

    expect(component.modalNuevaEvaluacionAbierto()).toBe(false);
    expect(component.cambiosSinGuardar()).toBe(false);
  });
});
