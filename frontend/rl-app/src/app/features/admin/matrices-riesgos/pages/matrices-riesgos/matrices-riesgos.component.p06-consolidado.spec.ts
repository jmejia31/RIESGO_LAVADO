import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, Subject, of, throwError } from 'rxjs';

import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { GlobalHttpStateService } from '../../../../../core/services/global-http-state.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { EvaluacionesConsolidadasPaginadas } from '../../models/matrices-riesgos.models';

describe('MatricesRiesgosComponent — P06 Evaluaciones Consolidadas', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let serviceMock: Record<string, ReturnType<typeof vi.fn>>;

  const baseResponse = (overrides: Partial<EvaluacionesConsolidadasPaginadas> = {}): EvaluacionesConsolidadasPaginadas => ({
    items: [
      {
        evaId: 501,
        evaRiesgoId: 10,
        riesgoCodigo: 'R-010',
        riesgoNombre: 'Riesgo compartido',
        familiaId: 1,
        familiaCodigo: 'FAM_A',
        familiaNombre: 'Familia A',
        familiaActiva: true,
        familiaArchivada: false,
        evaVersionId: 101,
        versionCodigo: 'FAM_A_V1',
        versionNumero: 1,
        versionEtiqueta: 'v1',
        versionEstado: 'RETIRED',
        versionVigente: false,
        registradorId: 7,
        registradorNombre: 'Ana Registradora',
        registradorEmail: 'ana@ihss.local',
        estado: 'APROBADA',
        fechaRegistro: '2026-03-31T10:15:00',
        tieneProyeccion: true
      },
      {
        evaId: 502,
        evaRiesgoId: 10,
        riesgoCodigo: 'R-010',
        riesgoNombre: 'Riesgo compartido',
        familiaId: 1,
        familiaCodigo: 'FAM_A',
        familiaNombre: 'Familia A',
        familiaActiva: true,
        familiaArchivada: false,
        evaVersionId: 102,
        versionCodigo: 'FAM_A_V2',
        versionNumero: 2,
        versionEtiqueta: 'v2',
        versionEstado: 'PUBLISHED',
        versionVigente: true,
        registradorId: 8,
        registradorNombre: 'Bruno Analista',
        registradorEmail: 'bruno@ihss.local',
        estado: 'BORRADOR',
        fechaRegistro: '2026-03-31T23:59:59',
        tieneProyeccion: false
      }
    ],
    pagina: 1,
    registrosPorPagina: 10,
    totalEvaluaciones: 205,
    totalRiesgos: 198,
    totalRegistros: 205,
    totalPaginas: 21,
    modoAplicado: 'PREDETERMINADA',
    familiaResueltaId: 1,
    familiaResueltaCodigo: 'FAM_A',
    familiaResueltaNombre: 'Familia A',
    sinFamiliaPredeterminada: false,
    versionResueltaId: null,
    opciones: {
      familias: [
        { familiaId: 1, codigo: 'FAM_A', nombre: 'Familia A', activa: true, archivada: false, predeterminada: true, totalEvaluaciones: 25 },
        { familiaId: 2, codigo: 'FAM_B', nombre: 'Familia B', activa: true, archivada: false, predeterminada: false, totalEvaluaciones: 180 },
        { familiaId: 3, codigo: 'FAM_ARCH', nombre: 'Familia Archivada', activa: false, archivada: true, predeterminada: false, totalEvaluaciones: 2 }
      ],
      versiones: [
        { verId: 101, familiaId: 1, codigo: 'FAM_A_V1', versionNumero: 1, versionEtiqueta: 'v1', estado: 'RETIRED', vigente: false, totalEvaluaciones: 10 },
        { verId: 102, familiaId: 1, codigo: 'FAM_A_V2', versionNumero: 2, versionEtiqueta: 'v2', estado: 'PUBLISHED', vigente: true, totalEvaluaciones: 15 }
      ],
      registradores: [
        { registradorId: 7, nombre: 'Ana Registradora' },
        { registradorId: 8, nombre: 'Bruno Analista' }
      ]
    },
    ...overrides
  });

  beforeEach(async () => {
    serviceMock = {
      obtenerFamiliaPredeterminada: vi.fn().mockReturnValue(of({ configurada: true, familiaId: 1, familiaCodigo: 'FAM_A', familiaNombre: 'Familia A', tieneVersionVigente: true, versionVigenteId: 102, versionCodigo: 'FAM_A_V2', version: 2 })),
      obtenerVersionVigenteFormulario: vi.fn().mockReturnValue(of({ verId: 102, verFamiliaId: 1, verCodigo: 'FAM_A_V2', verVersion: 2, verJson: '{"secciones":[]}', verHash: 'h', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-01-01', verUsrCreacion: 1 })),
      obtenerVersionFormulario: vi.fn().mockReturnValue(of({ verId: 102, verFamiliaId: 1, verCodigo: 'FAM_A_V2', verVersion: 2, verJson: '{"secciones":[]}', verHash: 'h', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-01-01', verUsrCreacion: 1 })),
      metodologiaVigente: vi.fn().mockReturnValue(of({ versionFormularioId: 102, codigo: 'FAM_A_V2', version: 2, secciones: [], catalogos: [], reglas: [] })),
      metodologiaPorVersion: vi.fn().mockReturnValue(of({ versionFormularioId: 102, codigo: 'FAM_A_V2', version: 2, secciones: [], catalogos: [], reglas: [] })),
      obtenerCatalogoEstadosEvaluacion: vi.fn().mockReturnValue(of([
        { codigo: 'APROBADA', etiqueta: 'Aprobada' },
        { codigo: 'BORRADOR', etiqueta: 'Borrador' },
        { codigo: 'EN_REVISION', etiqueta: 'En revisión' }
      ])),
      descargarEvaluacionesConsolidadasExcel: vi.fn().mockReturnValue(of(new Blob(['xlsx']))),
      descargarEvaluacionesConsolidadasPdf: vi.fn().mockReturnValue(of(new Blob(['pdf']))),
      listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 200, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluaciones: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluacionesConsolidadas: vi.fn().mockReturnValue(of(baseResponse())),
      obtenerEvaluacion: vi.fn().mockReturnValue(of({ evaId: 501, evaRiesgoId: 10, evaVersionId: 101, evaDatosJson: '{}', evaCalculosJson: '{}', evaEstado: 'APROBADA' })),
      obtenerProyeccionEvaluacion: vi.fn().mockReturnValue(of(null)),
      listarControlesEvaluacion: vi.fn().mockReturnValue(of([])),
      obtenerMitigacionBloque4: vi.fn().mockReturnValue(of({ cantidadAcciones: 0, planes: [] })),
      obtenerBloque6: vi.fn().mockReturnValue(of({ senalesAlerta: [], estadoRiesgo: null, controles: [], observacionesArea: null, observacionesUgr: null, puedeEditarObservacionesArea: false, puedeEditarObservacionesUgr: false })),
      obtenerFlujos: vi.fn().mockReturnValue(of([])),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([])),
      obtenerConsolidadoPaginado: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRiesgos: 0, totalConEvaluacionOficial: 0, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } }))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: serviceMock },
        { provide: AuthService, useValue: { tieneRol: vi.fn().mockReturnValue(true) } },
        { provide: GlobalHttpStateService, useValue: { limpiarError: vi.fn() } },
        { provide: InstitutionalConfirmationService, useValue: { confirm: vi.fn().mockResolvedValue(false) } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
  });

  it('muestra dos filas distintas del mismo riesgo, KPIs reales (205 vs 198) y etiquetas vN históricas', () => {
    component.seleccionarTab('consolidado');
    fixture.detectChanges();

    const rows = fixture.nativeElement.querySelectorAll('#panel-consolidado tbody tr[data-evaluacion-id]');
    expect(rows.length).toBe(2);
    expect(rows[0].getAttribute('data-evaluacion-id')).toBe('501');
    expect(rows[1].getAttribute('data-evaluacion-id')).toBe('502');
    expect(fixture.nativeElement.querySelector('[data-kpi="matrices-registradas"]').textContent.trim()).toBe('205');
    expect(fixture.nativeElement.querySelector('[data-kpi="riesgos-distintos"]').textContent.trim()).toBe('198');
    expect(fixture.nativeElement.textContent).toContain('v1');
    expect(fixture.nativeElement.textContent).toContain('Histórica');
    expect(fixture.nativeElement.textContent).toContain('Ana Registradora');
  });

  it('presenta nombres funcionales, oculta códigos técnicos y conserva los IDs de familia y versión', () => {
    component.seleccionarTab('consolidado');
    fixture.detectChanges();

    const panel = fixture.nativeElement.querySelector('#panel-consolidado') as HTMLElement;
    const familia = panel.querySelector('#consolidado-familia') as HTMLSelectElement;
    const versiones = panel.querySelector('#consolidado-version') as HTMLSelectElement;
    const familiaTexto = Array.from(familia.options).map(option => option.textContent?.trim() ?? '');
    const versionTexto = Array.from(versiones.options).map(option => option.textContent?.trim() ?? '');

    expect(fixture.nativeElement.querySelector('[data-kpi-card="selected-matrix"]')?.textContent).toContain('Matriz seleccionada');
    expect(fixture.nativeElement.querySelector('[data-kpi="contexto-consolidado"]')?.textContent?.trim()).toBe('Familia A');
    expect(familiaTexto).toContain('Familia A');
    expect(versionTexto).toContain('v1 · Histórica');
    expect(versionTexto).toContain('v2');
    expect(familiaTexto.join(' ')).not.toMatch(/FAM_A/);
    expect(versionTexto.join(' ')).not.toMatch(/FAM_A_V/);
    expect(panel.textContent).not.toContain('FAM_A');

    component.cambiarModoConsolidado('FAMILIA');
    fixture.detectChanges();
    expect(Array.from(familia.options).map(option => option.value)).toContain('2');
    expect(Array.from(familia.options).map(option => option.textContent?.trim())).toContain('Familia B');
    expect(Array.from(familia.options).map(option => option.textContent?.trim()).join(' ')).not.toMatch(/FAM_/);
    expect(Array.from(versiones.options).map(option => option.value)).toEqual(['', '101', '102']);

    const consultar = panel.querySelector('[aria-label="Consultar evaluaciones consolidadas"]') as HTMLButtonElement;
    const restablecer = panel.querySelector('[aria-label="Restablecer filtros del consolidado"]') as HTMLButtonElement;
    expect(consultar.querySelector('app-action-icon')?.getAttribute('action')).toBe('view');
    expect(restablecer.querySelector('app-action-icon')?.getAttribute('action')).toBe('clear-filters');
    expect(consultar.textContent?.trim()).toBe('');
    expect(restablecer.textContent?.trim()).toBe('');
    expect(consultar.getAttribute('aria-label')).toBe('Consultar evaluaciones consolidadas');
    expect(restablecer.getAttribute('aria-label')).toBe('Restablecer filtros del consolidado');
  });

  it('soporta H01=A (versión histórica en PREDETERMINADA), cambio de modos y limpieza de selecciones incompatibles', () => {
    component.seleccionarTab('consolidado');
    serviceMock['listarEvaluacionesConsolidadas'].mockClear();

    // H01=A: versión histórica v1 dentro de PREDETERMINADA
    component.cambiarVersionConsolidado('101');
    expect(serviceMock['listarEvaluacionesConsolidadas']).toHaveBeenLastCalledWith(expect.objectContaining({
      modo: 'PREDETERMINADA',
      versionId: 101
    }));

    // Cambiar a FAMILIA limpia versión previa y selecciona familia
    component.cambiarModoConsolidado('FAMILIA');
    expect(component.versionConsolidadoId()).toBeNull();
    expect(serviceMock['listarEvaluacionesConsolidadas']).toHaveBeenLastCalledWith(expect.objectContaining({
      modo: 'FAMILIA',
      familiaId: 1,
      versionId: null
    }));

    // Cambiar a TODAS_AUTORIZADAS limpia familiaId y versionId
    component.cambiarModoConsolidado('TODAS_AUTORIZADAS');
    expect(component.familiaConsolidadoId()).toBeNull();
    expect(component.versionConsolidadoId()).toBeNull();
    expect(serviceMock['listarEvaluacionesConsolidadas']).toHaveBeenLastCalledWith(expect.objectContaining({
      modo: 'TODAS_AUTORIZADAS'
    }));
  });

  it('valida fechas H04=A (mismo día válido, rango invertido bloqueado antes de llamar al backend)', () => {
    component.seleccionarTab('consolidado');
    serviceMock['listarEvaluacionesConsolidadas'].mockClear();

    component.cambiarFechaDesdeConsolidado('2026-04-10');
    component.cambiarFechaHastaConsolidado('2026-04-01');
    component.consultarConsolidado();

    expect(component.errorValidacionConsolidado()).toContain('posterior');
    expect(serviceMock['listarEvaluacionesConsolidadas']).not.toHaveBeenCalled();

    // Mismo día válido
    component.cambiarFechaDesdeConsolidado('2026-03-31');
    component.cambiarFechaHastaConsolidado('2026-03-31');
    component.consultarConsolidado();

    expect(component.errorValidacionConsolidado()).toBeNull();
    expect(serviceMock['listarEvaluacionesConsolidadas']).toHaveBeenLastCalledWith(expect.objectContaining({
      fechaRegistroDesde: '2026-03-31',
      fechaRegistroHasta: '2026-03-31'
    }));
  });

  it('muestra estado explícito sin familia predeterminada y NO hace fallback silencioso a todas', () => {
    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValue(of(baseResponse({
      items: [],
      totalEvaluaciones: 0,
      totalRiesgos: 0,
      totalRegistros: 0,
      totalPaginas: 0,
      familiaResueltaId: null,
      familiaResueltaCodigo: null,
      familiaResueltaNombre: null,
      sinFamiliaPredeterminada: true
    })));

    component.seleccionarTab('consolidado');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-consolidado-state="no-default-family"]')).not.toBeNull();
    expect(serviceMock['listarEvaluacionesConsolidadas']).toHaveBeenCalledTimes(1);
    expect(serviceMock['listarEvaluacionesConsolidadas']).toHaveBeenCalledWith(expect.objectContaining({
      modo: 'PREDETERMINADA'
    }));
  });

  it('ante 401 o 403 limpia datos previos y muestra estado Acceso no autorizado sin fuga', () => {
    component.seleccionarTab('consolidado');
    fixture.detectChanges();
    expect(component.consolidadoEvaluaciones()).toHaveLength(2);

    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValueOnce(throwError(() => ({ status: 403 })));
    component.cargarConsolidado(true);
    fixture.detectChanges();

    expect(component.sinAutorizacionConsolidado()).toBe(true);
    expect(component.consolidadoEvaluaciones()).toEqual([]);
    expect(component.totalRegistrosConsolidado()).toBe(0);
    expect(fixture.nativeElement.querySelector('[data-consolidado-state="unauthorized"]')).not.toBeNull();
  });

  it('mantiene el resultado anterior ante error HTTP y nunca lo presenta como vacío', () => {
    component.seleccionarTab('consolidado');
    fixture.detectChanges();
    expect(component.consolidadoEvaluaciones()).toHaveLength(2);

    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValueOnce(throwError(() => ({ status: 404 })));
    component.cargarConsolidado(true);
    fixture.detectChanges();

    expect(component.estadoConsultaConsolidada()).toBe('query-error');
    expect(component.consolidadoEvaluaciones()).toHaveLength(2);
    expect(component.totalRegistrosConsolidado()).toBe(205);
    expect(fixture.nativeElement.querySelector('[data-consolidado-state="error"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[data-consolidado-state="empty"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('#panel-consolidado table')).not.toBeNull();
  });

  it('muestra el estado vacío únicamente después de una respuesta exitosa sin filas', () => {
    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValue(of(baseResponse({
      items: [],
      totalEvaluaciones: 0,
      totalRiesgos: 0,
      totalRegistros: 0,
      totalPaginas: 0
    })));

    component.seleccionarTab('consolidado');
    fixture.detectChanges();

    expect(component.estadoConsultaConsolidada()).toBe('success-empty');
    expect(fixture.nativeElement.querySelector('[data-consolidado-state="empty"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[data-consolidado-state="error"]')).toBeNull();
  });

  it('no convierte una respuesta vacía previa en estado vacío si falla su actualización', () => {
    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValueOnce(of(baseResponse({
      items: [],
      totalEvaluaciones: 0,
      totalRiesgos: 0,
      totalRegistros: 0,
      totalPaginas: 0
    }))).mockReturnValueOnce(throwError(() => ({ status: 503 })));

    component.seleccionarTab('consolidado');
    fixture.detectChanges();
    expect(component.estadoConsultaConsolidada()).toBe('success-empty');

    component.cargarConsolidado(true);
    fixture.detectChanges();

    expect(component.estadoConsultaConsolidada()).toBe('query-error');
    expect(fixture.nativeElement.querySelector('[data-consolidado-state="error"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[data-consolidado-state="empty"]')).toBeNull();
  });

  it('distingue opciones omitidas de una lista autorizada de registradores vacía', () => {
    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValue(of({
      ...baseResponse(),
      opciones: undefined
    }));

    component.seleccionarTab('consolidado');
    fixture.detectChanges();

    expect(component.estadoConsultaConsolidada()).toBe('success-with-rows');
    expect(component.estadoOpcionesConsolidado()).toBe('options-error');
    expect(fixture.nativeElement.querySelector('[data-consolidado-options-state="error"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[data-consolidado-options-state="registradores-empty"]')).toBeNull();
  });

  it('descarta respuestas tardías obsoletas para evitar race conditions al cambiar filtros rápido', () => {
    const primera = new Subject<EvaluacionesConsolidadasPaginadas>();
    const segunda = new Subject<EvaluacionesConsolidadasPaginadas>();
    serviceMock['listarEvaluacionesConsolidadas']
      .mockReturnValueOnce(primera)
      .mockReturnValueOnce(segunda);

    component.seleccionarTab('consolidado');
    component.cambiarModoConsolidado('TODAS_AUTORIZADAS');

    segunda.next(baseResponse({
      modoAplicado: 'TODAS_AUTORIZADAS',
      totalEvaluaciones: 300,
      totalRegistros: 300
    }));
    // Respuesta tardía de la primera solicitud NO debe sobrescribir la segunda
    primera.next(baseResponse({
      modoAplicado: 'PREDETERMINADA',
      totalEvaluaciones: 12,
      totalRegistros: 12
    }));

    expect(component.modoAplicadoConsolidado()).toBe('TODAS_AUTORIZADAS');
    expect(component.totalRegistrosConsolidado()).toBe(300);
  });

  it('exporta Excel y PDF usando exactamente la consulta aplicada con todos sus filtros', () => {
    component.seleccionarTab('consolidado');
    component.cambiarModoConsolidado('FAMILIA');
    component.cambiarFamiliaConsolidado('2');
    component.filtroBuscarConsolidado.set('ROP-CUMP-55');
    component.cargarConsolidado(true);
    fixture.detectChanges();

    expect(component.puedeExportarConsolidado()).toBe(true);
    component.descargarConsolidado('excel');
    component.descargarConsolidado('pdf');

    expect(serviceMock['descargarEvaluacionesConsolidadasExcel']).toHaveBeenCalledWith(expect.objectContaining({
      modo: 'FAMILIA',
      familiaId: 2,
      buscar: 'ROP-CUMP-55',
      incluirOpciones: false
    }));
    expect(serviceMock['descargarEvaluacionesConsolidadasPdf']).toHaveBeenCalledWith(expect.objectContaining({
      modo: 'FAMILIA',
      familiaId: 2,
      buscar: 'ROP-CUMP-55',
      incluirOpciones: false
    }));
  });

  it('envía Mis evaluaciones como modo propio y el backend conserva el actor para consulta y exportación', () => {
    component.seleccionarTab('consolidado');
    serviceMock['listarEvaluacionesConsolidadas'].mockClear();

    component.cambiarRegistradorConsolidado('PROPIOS');
    const consulta = serviceMock['listarEvaluacionesConsolidadas'].mock.calls.at(-1)?.[0] as Record<string, unknown>;
    expect(consulta['modoRegistrador']).toBe('PROPIOS');
    expect(consulta).not.toHaveProperty('registradorId');

    component.descargarConsolidado('excel');
    const exportacion = serviceMock['descargarEvaluacionesConsolidadasExcel'].mock.calls.at(-1)?.[0] as Record<string, unknown>;
    expect(exportacion['modoRegistrador']).toBe('PROPIOS');
    expect(exportacion).not.toHaveProperty('registradorId');
  });

  it('impide exportar cuando la consulta aplicada devuelve cero evaluaciones', () => {
    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValue(of(baseResponse({
      items: [],
      totalEvaluaciones: 0,
      totalRiesgos: 0,
      totalRegistros: 0,
      totalPaginas: 0
    })));
    component.seleccionarTab('consolidado');
    fixture.detectChanges();

    expect(component.puedeExportarConsolidado()).toBe(false);
    component.descargarConsolidado('excel');
    expect(serviceMock['descargarEvaluacionesConsolidadasExcel']).not.toHaveBeenCalled();
    expect(component.error()).toContain('No existen evaluaciones');
  });

  it('impide exportar resultados obsoletos si se editan filtros sin presionar Consultar', () => {
    component.seleccionarTab('consolidado');
    fixture.detectChanges();
    expect(component.puedeExportarConsolidado()).toBe(true);

    component.filtroBuscarConsolidado.set('ROP-CUMP-58');
    fixture.detectChanges();

    expect(component.filtrosConsolidadoPendientesDeAplicar()).toBe(true);
    expect(component.puedeExportarConsolidado()).toBe(false);
    component.descargarConsolidado('pdf');
    expect(serviceMock['descargarEvaluacionesConsolidadasPdf']).not.toHaveBeenCalled();
    expect(component.error()).toContain('Consultar');
  });

  it('cancela suscripción anterior de consulta consolidada al cambiar filtros rápido o destruir vista sin alterar loading actual', () => {
    let primeraCancelada = false;
    let segundaCancelada = false;
    let segundaNext: ((value: EvaluacionesConsolidadasPaginadas) => void) | null = null;

    const primera$ = new Observable<EvaluacionesConsolidadasPaginadas>(() => () => {
      primeraCancelada = true;
    });
    const segunda$ = new Observable<EvaluacionesConsolidadasPaginadas>(subscriber => {
      segundaNext = value => subscriber.next(value);
      return () => {
        segundaCancelada = true;
      };
    });

    serviceMock['listarEvaluacionesConsolidadas']
      .mockReturnValueOnce(primera$)
      .mockReturnValueOnce(segunda$);

    component.seleccionarTab('consolidado');
    expect(component.cargandoConsolidado()).toBe(true);
    expect(primeraCancelada).toBe(false);

    component.cambiarModoConsolidado('TODAS_AUTORIZADAS');
    expect(primeraCancelada).toBe(true);
    expect(segundaCancelada).toBe(false);
    expect(component.cargandoConsolidado()).toBe(true);

    segundaNext?.(baseResponse({
      modoAplicado: 'TODAS_AUTORIZADAS',
      totalEvaluaciones: 44,
      totalRegistros: 44
    }));
    expect(component.cargandoConsolidado()).toBe(false);
    expect(component.totalRegistrosConsolidado()).toBe(44);

    // Nueva solicitud en vuelo cancelada al destruir la vista
    let terceraCancelada = false;
    const tercera$ = new Observable<EvaluacionesConsolidadasPaginadas>(() => () => {
      terceraCancelada = true;
    });
    serviceMock['listarEvaluacionesConsolidadas'].mockReturnValueOnce(tercera$);
    component.cargarConsolidado(true);
    expect(terceraCancelada).toBe(false);
    component.ngOnDestroy();
    expect(terceraCancelada).toBe(true);
  });

  it('cancela exportación consolidada en curso al cambiar filtros o destruir vista sin entregar archivo parcial', () => {
    component.seleccionarTab('consolidado');
    fixture.detectChanges();

    let exportCancelada = false;
    let exportSubscriberEmit: ((blob: Blob) => void) | null = null;
    const export$ = new Observable<Blob>(subscriber => {
      exportSubscriberEmit = blob => subscriber.next(blob);
      return () => {
        exportCancelada = true;
      };
    });
    serviceMock['descargarEvaluacionesConsolidadasExcel'].mockReturnValueOnce(export$);

    component.descargarConsolidado('excel');
    expect(component.exportandoConsolidado()).toBe(true);
    expect(exportCancelada).toBe(false);

    // Cambio de filtros cancela exportación en curso y limpia estado
    component.cambiarModoConsolidado('TODAS_AUTORIZADAS');
    expect(exportCancelada).toBe(true);
    expect(component.exportandoConsolidado()).toBe(false);

    // Emisión tardía no debe reactivar ni entregar archivo parcial
    exportSubscriberEmit?.(new Blob(['parcial']));
    expect(component.exportandoConsolidado()).toBe(false);
  });
});
