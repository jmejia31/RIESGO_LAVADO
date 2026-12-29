import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { GlobalHttpStateService } from '../../../../../core/services/global-http-state.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import {
  EvaluacionRiesgoResumenDto,
  EvaluacionesPaginadasDto,
  VersionFormularioDto
} from '../../models/matrices-riesgos.models';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';

describe('MatricesRiesgosComponent — tabla de evaluaciones', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let serviceMock: any;

  const version: VersionFormularioDto = {
    verId: 10,
    verFamiliaId: 1,
    verCodigo: 'V1.0',
    verVersion: 1,
    verJson: '{}',
    verHash: 'hash-f3',
    verEstado: 'PUBLISHED',
    verVigente: true,
    verFechaCreacion: '2026-08-17',
    verUsrCreacion: 1
  };

  const crearEvaluacion = (
    evaId: number,
    estado: string,
    nivelResidual: string | null,
    vri: number | null = 12,
    vrr: number | null = 4
  ): EvaluacionRiesgoResumenDto => ({
    evaId,
    evaRiesgoId: evaId + 100,
    riesgoCodigo: `RIE-${String(evaId).padStart(3, '0')}`,
    riesgoNombre: `Riesgo institucional ${evaId}`,
    evaVersionId: 10,
    versionCodigo: 'V1.0',
    versionNumero: 1,
    estado,
    vri,
    vrr,
    nivelResidual,
    fechaEval: '2026-08-17T10:30:00Z'
  });

  const configurarContratoEvaluaciones = (
    familiaId: number,
    versiones: Array<{
      verId: number;
      versionNumero?: number;
      codigo?: string;
      versionEtiqueta?: string;
      estado: string;
      totalEvaluaciones: number;
      incluyeIndicadoresCalculoInstitucional: boolean;
    }>,
    familiaTotal = versiones.reduce((total, version) => total + version.totalEvaluaciones, 0),
    familiaNombre = `Familia ${familiaId}`
  ): void => {
    component.modoEvaluaciones.set('FAMILIA');
    component.familiaEvaluacionesId.set(familiaId);
    component.versionEvaluacionesId.set(null);
    component.familiaResueltaEvaluaciones.set(null);
    component.estadoOpcionesEvaluaciones.set('loaded');
    component.opcionesEvaluaciones.set({
      familias: [{
        familiaId,
        codigo: `FAM-${familiaId}`,
        nombre: familiaNombre,
        activa: true,
        archivada: false,
        predeterminada: false,
        totalEvaluaciones: familiaTotal
      }],
      versiones: versiones.map(version => ({
        verId: version.verId,
        familiaId,
        codigo: version.codigo ?? `V${version.verId}`,
        versionNumero: version.versionNumero ?? version.verId,
        versionEtiqueta: version.versionEtiqueta ?? `v${version.versionNumero ?? version.verId}`,
        estado: version.estado,
        vigente: version.estado === 'PUBLISHED',
        totalEvaluaciones: version.totalEvaluaciones,
        incluyeIndicadoresCalculoInstitucional: version.incluyeIndicadoresCalculoInstitucional
      })),
      registradores: []
    });
  };

  const paginado: EvaluacionesPaginadasDto = {
    items: [
      {
        evaId: 101,
        evaRiesgoId: 5,
        riesgoCodigo: 'RIE-005',
        riesgoNombre: 'Riesgo institucional cinco',
        evaVersionId: 10,
        versionCodigo: 'V1.0',
        versionNumero: 1,
        estado: 'BORRADOR',
        vri: 12,
        vrr: 4,
        nivelResidual: 'BAJO',
        fechaEval: '2026-08-17T10:30:00Z'
      },
      {
        evaId: 102,
        evaRiesgoId: 6,
        riesgoCodigo: 'RIE-006',
        riesgoNombre: 'Riesgo institucional seis',
        evaVersionId: 10,
        versionCodigo: 'V1.0',
        versionNumero: 1,
        estado: 'EN_REVISION',
        vri: null,
        vrr: null,
        nivelResidual: null,
        fechaEval: '2026-08-17T11:00:00Z'
      }
    ],
    pagina: 1,
    registrosPorPagina: 10,
    totalRegistros: 37,
    totalPaginas: 4
  };

  beforeEach(async () => {
    serviceMock = {
     listarFamiliasFormulario: vi.fn().mockReturnValue(of([])),
     listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalFamilias: 0, activas: 0, inactivas: 0, archivadas: 0, totalVersiones: 0 } })),
      listarRiesgos: vi.fn().mockReturnValue(of([])),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 200, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluaciones: vi.fn().mockReturnValue(of(paginado)),
      obtenerCatalogoEstadosEvaluacion: vi.fn().mockReturnValue(of([
        { codigo: 'APROBADA', etiqueta: 'Aprobada' },
        { codigo: 'BORRADOR', etiqueta: 'Borrador' },
        { codigo: 'CERRADA', etiqueta: 'Cerrada' },
        { codigo: 'EN_REVISION', etiqueta: 'En revisión' },
        { codigo: 'OBSERVADA', etiqueta: 'Observada' },
        { codigo: 'RECHAZADA', etiqueta: 'Rechazada' }
      ])),
      obtenerVersionVigenteFormulario: vi.fn().mockReturnValue(of(version)),
      metodologiaVigente: vi.fn().mockReturnValue(of({
        versionFormularioId: 10,
        codigo: 'MATRIZ_RIESGOS_LAFT',
        version: 1,
        secciones: [],
        catalogos: [],
        reglas: []
      })),
      obtenerEvaluacion: vi.fn().mockImplementation((id: number) => of({
        evaId: id,
        evaRiesgoId: id === 101 ? 5 : 6,
        evaVersionId: 10,
        evaEstado: id === 101 ? 'BORRADOR' : 'EN_REVISION',
        evaDataJson: '{}',
        evaFechaEval: '2026-08-17T10:30:00Z',
        evaUsrEval: 1,
        evaVersionRow: 1,
        evaActivo: true
      })),
      obtenerRiesgo: vi.fn().mockReturnValue(of({ rieId: 5, rieCodigo: 'RIE-005', rieNombre: 'Riesgo 5', rieDescripcion: '' })),
      obtenerVersionFormulario: vi.fn().mockImplementation((id: number) => of({
        verId: id,
        verCodigo: 'MATRIZ_RIESGOS_LAFT',
        verVersion: 1,
        verJson: '{"secciones":[]}',
        verHash: 'hash-test',
        verEstado: 'PUBLISHED',
        verVigente: true,
        verFechaCreacion: '2026-01-01',
        verUsrCreacion: 1
      })),
      listarControles: vi.fn().mockReturnValue(of([])),
      obtenerMitigacionBloque4: vi.fn().mockReturnValue(of({ planes: [], cantidadAcciones: 0 })),
      obtenerBloque6: vi.fn().mockReturnValue(of({ senalesAlerta: [], controles: [] })),
      metodologiaPorVersion: vi.fn().mockReturnValue(of({
        versionFormularioId: 10,
        codigo: 'MATRIZ_RIESGOS_LAFT',
        version: 1,
        secciones: [],
        catalogos: [],
        reglas: []
      })),
      obtenerFamiliaFormularioPorId: vi.fn().mockReturnValue(of({})),
      obtenerFlujos: vi.fn().mockReturnValue(of([])),
      obtenerTransicionesEvaluacion: vi.fn().mockReturnValue(of({ estadoActual: 'BORRADOR', destinosPermitidos: ['EN_REVISION'] })),
obtenerConsolidado: vi.fn().mockReturnValue(of([])),
      obtenerConsolidadoPaginado: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRiesgos: 0, totalConEvaluacionOficial: 0, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } })),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([]))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: serviceMock },
        { provide: AuthService, useValue: { tieneRol: vi.fn().mockReturnValue(true) } },
        { provide: GlobalHttpStateService, useValue: { limpiarError: vi.fn() } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('consulta solo la pagina visible y no dispara la carga operativa de 200 registros', () => {
    expect(serviceMock.listarEvaluaciones).toHaveBeenCalledTimes(1);
    expect(serviceMock.listarEvaluaciones).toHaveBeenCalledWith({
      buscar: undefined,
      estado: undefined,
      pagina: 1,
      registrosPorPagina: 10
    });
  });

  it('usa las columnas comunes cuando la respuesta no aporta el contrato versionado', () => {
    const panel = fixture.nativeElement.querySelector('#panel-evaluaciones') as HTMLElement;
    const superficieTabla = panel.querySelector('[aria-label="Tabla de evaluaciones de riesgo"]') as HTMLElement;
    const encabezados = Array.from(panel.querySelectorAll('table.b03-single-header thead:not(.hidden) th'))
      .map(th => (th.textContent || '').trim().replace(/\s+/g, ' '));

    expect(superficieTabla.className).toContain('h-[55vh]');
    expect(superficieTabla.className).toContain('overflow-y-scroll');
    expect(superficieTabla.className).toContain('overflow-x-auto');
    expect(encabezados).toEqual([
      'Evaluación',
      'Código de riesgo / riesgo inherente',
      'Matriz de Riesgo / Versión',
      'Estado',
      'Fecha',
      'ACCIONES'
    ]);
  });

  it('integra el ordenamiento en una sola fila de encabezados y elimina la barra adicional', () => {
    const panel = fixture.nativeElement.querySelector('#panel-evaluaciones') as HTMLElement;
    const tabla = panel.querySelector('table.b03-single-header') as HTMLTableElement;
    const encabezadosVisibles = tabla.querySelectorAll('thead:not(.hidden) tr');

    expect(encabezadosVisibles).toHaveLength(1);
    expect(tabla.textContent).not.toContain('Ordenar por:');
    expect(tabla.querySelectorAll('thead:not(.hidden) app-sortable-table-header')).toHaveLength(5);
    expect(tabla.querySelector('thead:not(.hidden) th:last-child')?.textContent).toContain('ACCIONES');
  });

  it('conserva codigo, nombre, version, fecha y acciones de la fila real', () => {
    const panel = fixture.nativeElement.querySelector('#panel-evaluaciones') as HTMLElement;
    const filas = Array.from(panel.querySelectorAll('tbody tr')) as HTMLTableRowElement[];

    expect(filas).toHaveLength(2);
    expect(filas[0].textContent).toContain('#101');
    expect(filas[0].textContent).toContain('RIE-005');
    expect(filas[0].textContent).toContain('Riesgo institucional cinco');
    expect(filas[0].textContent).toContain('V1.0 · v1');
    expect(filas[0].textContent).toContain('17/08/2026');
    expect(filas[0].querySelector('td:nth-child(2) div[title]')?.getAttribute('title'))
      .toBe('Riesgo institucional cinco');
    expect(filas[0].querySelectorAll('td:last-child button')).toHaveLength(3);

    expect(filas[1].textContent).toContain('#102');
    expect(filas[1].textContent).toContain('RIE-006');
    expect(filas[1].querySelectorAll('td:last-child button')).toHaveLength(2);
  });

  it('cubre los seis estados institucionales y restringe Editar a BORRADOR', () => {
    const estados = ['BORRADOR', 'EN_REVISION', 'OBSERVADA', 'APROBADA', 'RECHAZADA', 'CERRADA'];
    component.evaluaciones.set(estados.map((estado, indice) =>
      crearEvaluacion(201 + indice, estado, indice === 5 ? null : 'BAJO')
    ));
    fixture.detectChanges();

    const filas = Array.from(
      fixture.nativeElement.querySelectorAll('#panel-evaluaciones tbody tr')
    ) as HTMLTableRowElement[];

    expect(filas).toHaveLength(6);
    estados.forEach((estado, indice) => {
      const fila = filas[indice];
      const acciones = Array.from(fila.querySelectorAll('td:last-child button')) as HTMLButtonElement[];
      const etiquetas = acciones.map(boton => boton.getAttribute('aria-label'));

      expect(fila.querySelector('td:nth-child(4)')?.textContent).toContain(component.etiquetaEstadoEvaluacion(estado));
      expect(etiquetas).toContain('Ver evaluación');
      expect(etiquetas).toContain('Seguimiento de evaluación');
      expect(etiquetas).not.toContain('Ver Matriz completa');
      if (estado === 'BORRADOR') {
        expect(etiquetas).toContain('Editar evaluación');
        expect(acciones).toHaveLength(3);
      } else {
        expect(etiquetas).not.toContain('Editar evaluación');
        expect(acciones).toHaveLength(2);
      }
    });
  });

  it('muestra VRI/VRR para la versión institucional exacta y preserva cero como valor valido', () => {
    configurarContratoEvaluaciones(1, [{
      verId: 10,
      versionNumero: 1,
      codigo: 'MP01',
      versionEtiqueta: 'v1',
      estado: 'PUBLISHED',
      totalEvaluaciones: 2,
      incluyeIndicadoresCalculoInstitucional: true
    }], 2, 'Matriz de Riesgos LA/FT');
    component.evaluaciones.set([
      { ...crearEvaluacion(301, 'BORRADOR', 'BAJO', 0, 0), familiaNombre: 'Matriz de Riesgos LA/FT', versionEtiqueta: 'v1' },
      { ...crearEvaluacion(302, 'EN_REVISION', null, null, null), familiaNombre: 'Matriz de Riesgos LA/FT', versionEtiqueta: 'v1' }
    ]);
    fixture.detectChanges();

    const filas = Array.from(
      fixture.nativeElement.querySelectorAll('#panel-evaluaciones tbody tr')
    ) as HTMLTableRowElement[];

    expect(filas[0].querySelector('td:nth-child(5)')?.textContent?.trim()).toBe('0');
    expect(filas[0].querySelector('td:nth-child(6)')?.textContent?.trim()).toBe('0');
    expect(filas[1].querySelector('td:nth-child(5)')?.textContent?.trim()).toBe('-');
    expect(filas[1].querySelector('td:nth-child(6)')?.textContent?.trim()).toBe('-');
    expect(filas[1].querySelector('td:nth-child(7)')?.textContent?.trim()).toBe('—');
  });

  it('oculta los indicadores de cálculo para Prueba v2 aunque el resumen incluya valores', () => {
    configurarContratoEvaluaciones(2, [{
      verId: 20,
      versionNumero: 2,
      codigo: 'PRUEBA',
      versionEtiqueta: 'v2',
      estado: 'PUBLISHED',
      totalEvaluaciones: 2,
      incluyeIndicadoresCalculoInstitucional: false
    }], 2, 'Prueba');
    component.evaluaciones.set([{
      ...crearEvaluacion(113, 'BORRADOR', null, 12, 4),
      evaVersionId: 20,
      versionCodigo: 'PRUEBA',
      versionNumero: 2,
      familiaNombre: 'Prueba'
    }]);
    fixture.detectChanges();

    const tabla = fixture.nativeElement.querySelector('#panel-evaluaciones table') as HTMLTableElement;
    const encabezados = Array.from(tabla.querySelectorAll('thead th')).map(th => th.textContent?.trim());

    expect(encabezados).toHaveLength(6);
    expect(encabezados).not.toContain('VRI');
    expect(encabezados).not.toContain('VRR');
    expect(encabezados).not.toContain('Nivel residual');
    expect(tabla.textContent).not.toContain('Riesgo no significativo');
    expect(tabla.querySelectorAll('tbody tr td')).toHaveLength(6);
  });

  it('muestra solo columnas comunes al combinar versiones con contratos incompatibles', () => {
    configurarContratoEvaluaciones(1, [
      { verId: 10, estado: 'PUBLISHED', totalEvaluaciones: 1, incluyeIndicadoresCalculoInstitucional: true },
      { verId: 11, estado: 'PUBLISHED', totalEvaluaciones: 1, incluyeIndicadoresCalculoInstitucional: false }
    ]);
    component.evaluaciones.set([
      crearEvaluacion(501, 'BORRADOR', 'BAJO'),
      { ...crearEvaluacion(502, 'APROBADA', 'BAJO'), evaVersionId: 11, versionNumero: 11 }
    ]);
    fixture.detectChanges();

    const tabla = fixture.nativeElement.querySelector('#panel-evaluaciones table') as HTMLTableElement;
    const encabezados = Array.from(tabla.querySelectorAll('thead th')).map(th => th.textContent?.trim());

    expect(encabezados).toHaveLength(6);
    expect(encabezados).not.toContain('VRI');
    expect(encabezados).not.toContain('VRR');
    expect(encabezados).not.toContain('Nivel residual');
    expect(Array.from(tabla.querySelectorAll('tbody tr')).every(row => row.querySelectorAll('td').length === 6)).toBe(true);
  });

  it('mantiene las acciones de fila y oculta los indicadores al consultar varias familias autorizadas', () => {
    configurarContratoEvaluaciones(1, [{
      verId: 10,
      versionNumero: 1,
      codigo: 'MP01',
      versionEtiqueta: 'v1',
      estado: 'PUBLISHED',
      totalEvaluaciones: 2,
      incluyeIndicadoresCalculoInstitucional: true
    }], 2, 'Matriz de Riesgos LA/FT');
    component.opcionesEvaluaciones.update(actual => ({
      ...actual,
      familias: [
        ...actual.familias,
        {
          familiaId: 2,
          codigo: 'PRUEBA',
          nombre: 'Prueba',
          activa: true,
          archivada: false,
          predeterminada: false,
          totalEvaluaciones: 1
        }
      ],
      versiones: [
        ...actual.versiones,
        {
          verId: 20,
          familiaId: 2,
          codigo: 'PRUEBA',
          versionNumero: 2,
          versionEtiqueta: 'v2',
          estado: 'PUBLISHED',
          vigente: true,
          totalEvaluaciones: 1,
          incluyeIndicadoresCalculoInstitucional: false
        }
      ]
    }));
    component.modoEvaluaciones.set('TODAS_AUTORIZADAS');
    component.evaluaciones.set([
      {
        ...crearEvaluacion(503, 'BORRADOR', 'BAJO'),
        evaVersionId: 10,
        familiaNombre: 'Matriz de Riesgos LA/FT',
        versionNumero: 1,
        versionEtiqueta: 'v1'
      },
      {
        ...crearEvaluacion(504, 'APROBADA', null, 12, 4),
        evaVersionId: 20,
        familiaNombre: 'Prueba',
        versionCodigo: 'PRUEBA',
        versionNumero: 2,
        versionEtiqueta: 'v2'
      }
    ]);
    fixture.detectChanges();

    const tabla = fixture.nativeElement.querySelector('#panel-evaluaciones table') as HTMLTableElement;
    const encabezados = Array.from(tabla.querySelectorAll('thead th')).map(th => th.textContent?.trim());
    expect(encabezados).toHaveLength(6);
    expect(encabezados).not.toContain('VRI');
    expect(tabla.textContent).toContain('Matriz de Riesgos LA/FT');
    expect(tabla.textContent).toContain('Prueba');
    expect(Array.from(tabla.querySelectorAll('tbody tr')).every(row => row.querySelectorAll('td').length === 6)).toBe(true);
    expect(tabla.querySelectorAll('tbody tr td:last-child button[aria-label="Ver evaluación"]')).toHaveLength(2);
    expect(tabla.querySelectorAll('tbody tr td:last-child button[aria-label="Editar evaluación"]')).toHaveLength(1);
    expect(tabla.querySelectorAll('tbody tr td:last-child button[aria-label="Seguimiento de evaluación"]')).toHaveLength(2);
  });

  it('rechaza ordenar por indicadores cuando el contrato visible no los incluye', () => {
    configurarContratoEvaluaciones(2, [{
      verId: 20,
      versionNumero: 2,
      codigo: 'PRUEBA',
      versionEtiqueta: 'v2',
      estado: 'PUBLISHED',
      totalEvaluaciones: 2,
      incluyeIndicadoresCalculoInstitucional: false
    }], 2, 'Prueba');
    const ordenarAntes = component.ordenEvaluaciones();
    const paginaAntes = component.pagina();

    component.ordenarEvaluaciones('vri');

    expect(component.ordenEvaluaciones()).toBe(ordenarAntes);
    expect(component.pagina()).toBe(paginaAntes);
  });

  it('renderiza las etiquetas canonicas de los niveles numericos y ausencia con semantica visual estable', () => {
    configurarContratoEvaluaciones(1, [{
      verId: 10,
      versionNumero: 1,
      codigo: 'MP01',
      versionEtiqueta: 'v1',
      estado: 'PUBLISHED',
      totalEvaluaciones: 5,
      incluyeIndicadoresCalculoInstitucional: true
    }], 5, 'Matriz de Riesgos LA/FT');
    const niveles = [1, 5, 6, 8, null];
    component.evaluaciones.set(niveles.map((nivel, indice) =>
      crearEvaluacion(401 + indice, 'APROBADA', null, 3, nivel)
    ));
    fixture.detectChanges();

    const celdas = Array.from(
      fixture.nativeElement.querySelectorAll('#panel-evaluaciones tbody tr td:nth-child(7)')
    ) as HTMLTableCellElement[];

    expect(celdas.map(celda => celda.textContent?.trim())).toEqual(['Riesgo no significativo', 'Riesgo Medio', 'Riesgo Alto', 'Riesgo Intolerable', '—']);
    expect(celdas[0].classList.contains('text-emerald-600')).toBe(true);
    expect(celdas[1].classList.contains('text-amber-600')).toBe(true);
    expect(celdas[2].classList.contains('text-red-600')).toBe(true);
    expect(celdas[3].classList.contains('text-red-600')).toBe(true);
  });

  it('usa metadatos server-side independientes del numero de filas visibles', () => {
    expect(component.evaluaciones()).toHaveLength(2);
    expect(component.totalRegistros()).toBe(37);
    expect(component.totalPaginas()).toBe(4);

    const panel = fixture.nativeElement.querySelector('#panel-evaluaciones') as HTMLElement;
    const textoSinEspacios = (panel.textContent || '').replace(/\s+/g, '');
    expect(textoSinEspacios).toContain('de37registros');
    expect(textoSinEspacios).toContain('Mostrando1a10de37registros');
  });

  it('distingue una familia sin formulario publicado de una versión publicada sin evaluaciones', () => {
    component.evaluaciones.set([]);
    component.totalRegistros.set(0);
    component.totalPaginas.set(0);
    configurarContratoEvaluaciones(3, [], 0, 'Familia sin formulario publicado');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('#panel-evaluaciones table')).toBeNull();
    expect(fixture.nativeElement.querySelector('#panel-evaluaciones [data-evaluaciones-state="empty"]')?.textContent)
      .toContain('Esta matriz de riesgo no tiene un formulario publicado');

    configurarContratoEvaluaciones(4, [{
      verId: 40,
      estado: 'PUBLISHED',
      totalEvaluaciones: 0,
      incluyeIndicadoresCalculoInstitucional: false
    }], 0, 'Familia publicada sin evaluaciones');
    fixture.detectChanges();

    const estadoVacio = fixture.nativeElement.querySelector('#panel-evaluaciones [data-evaluaciones-state="empty"]') as HTMLElement;
    expect(fixture.nativeElement.querySelector('#panel-evaluaciones table')).toBeNull();
    expect(estadoVacio.textContent).toContain('No se encontraron evaluaciones');
    expect(estadoVacio.textContent).not.toContain('Esta familia no tiene un formulario publicado');
    expect(estadoVacio.querySelector('table')).toBeNull();
  });

  it('mantiene loading independiente mientras la consulta de Evaluaciones esta pendiente', () => {
    const pendiente = new Subject<EvaluacionesPaginadasDto>();
    serviceMock.listarEvaluaciones.mockReturnValue(pendiente.asObservable());

    component.cargarEvaluaciones();
    fixture.detectChanges();

    expect(component.cargandoEvaluaciones()).toBe(true);
    expect(component.errorEvaluaciones()).toBeNull();
    const panel = fixture.nativeElement.querySelector('#panel-evaluaciones') as HTMLElement;
    expect(panel.querySelector('table.b03-single-header')).toBeNull();
    expect(panel.querySelector('[data-evaluaciones-state="loading"]')?.textContent).toContain('Actualizando evaluaciones...');
    expect(panel.textContent).not.toContain('Ordenar por:');

    pendiente.next(paginado);
    pendiente.complete();
    fixture.detectChanges();
    expect(component.cargandoEvaluaciones()).toBe(false);
  });

  it('ante error limpia resultados anteriores y no mezcla el error con el estado vacío', () => {
    serviceMock.listarEvaluaciones.mockReturnValue(throwError(() => ({
      error: { detail: 'Fallo controlado F3.2' }
    })));

    component.cargarEvaluaciones();
    fixture.detectChanges();

    expect(component.evaluaciones()).toEqual([]);
    expect(component.errorEvaluaciones()).toBe('Fallo controlado F3.2');
    expect(component.cargandoEvaluaciones()).toBe(false);
    expect(fixture.nativeElement.textContent).toContain('Fallo controlado F3.2');
    const retryButton = fixture.nativeElement.querySelector('button[aria-label="Reintentar carga de evaluaciones"]') as HTMLButtonElement;
    expect(retryButton).toBeTruthy();
    expect(retryButton.getAttribute('title')).toBe('Reintentar carga de evaluaciones');
    expect(fixture.nativeElement.querySelector('#panel-evaluaciones table')).toBeNull();
    expect(fixture.nativeElement.querySelector('#panel-evaluaciones [data-evaluaciones-state="empty"]')).toBeNull();
  });

  it('normaliza items nulos sin romper el contrato Array de la tabla', () => {
    serviceMock.listarEvaluaciones.mockReturnValue(of({ ...paginado, items: null }));
    component.cargarEvaluaciones();
    fixture.detectChanges();

    expect(Array.isArray(component.evaluaciones())).toBe(true);
    expect(component.evaluaciones()).toEqual([]);
    expect(component.errorEvaluaciones()).toBeNull();
  });

  it('debe rechazar cualquier items truthy que no sea Array y resetear metadatos paginados ante error', () => {
    serviceMock.listarEvaluaciones.mockReturnValue(of({ ...paginado, items: { invalid: true } }));
    component.cargarEvaluaciones();
    fixture.detectChanges();

    expect(Array.isArray(component.evaluaciones())).toBe(true);
    expect(component.evaluaciones()).toEqual([]);

    serviceMock.listarEvaluaciones.mockReturnValue(throwError(() => new Error('Error backend')));
    component.cargarEvaluaciones();
    fixture.detectChanges();

    expect(component.evaluaciones()).toEqual([]);
    expect(component.totalRegistros()).toBe(0);
    expect(component.totalPaginas()).toBe(0);
  });

  it('debe mostrar totalRegistros como Total Evaluaciones y declarar los conteos por estado como pagina visible', () => {
    serviceMock.listarEvaluaciones.mockReturnValue(of(paginado));
    component.cargarEvaluaciones();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const textContent = el.textContent || '';

    expect(component.totalRegistros()).toBe(37);
    expect(textContent).toContain('37');
    expect(textContent).toContain('Total según la consulta actual');
    expect(textContent).toContain('Pendientes en la página actual');
    expect(textContent).toContain('En análisis en la página actual');
    expect(textContent).toContain('Oficiales en la página actual');
  });

  it('accion Ver abre la evaluacion seleccionada con el evaId exacto', () => {
    const botonVerFila1 = fixture.nativeElement.querySelector('#panel-evaluaciones tbody tr:nth-child(1) td:last-child button:nth-child(1)') as HTMLButtonElement;
    botonVerFila1.click();
    fixture.detectChanges();

    expect(serviceMock.obtenerEvaluacion).toHaveBeenCalledWith(101);
    expect(component.evaluacionResumenSeleccionada()?.evaId).toBe(101);
    expect(component.evaluacionResumenSeleccionada()?.riesgoCodigo).toBe('RIE-005');

    const botonVerFila2 = fixture.nativeElement.querySelector('#panel-evaluaciones tbody tr:nth-child(2) td:last-child button:nth-child(1)') as HTMLButtonElement;
    botonVerFila2.click();
    fixture.detectChanges();

    expect(serviceMock.obtenerEvaluacion).toHaveBeenCalledWith(102);
    expect(component.evaluacionResumenSeleccionada()?.evaId).toBe(102);
    expect(component.evaluacionResumenSeleccionada()?.riesgoCodigo).toBe('RIE-006');
  });

  it('accion Seguimiento recibe EXACTAMENTE el evaId de la fila seleccionada', () => {
    const botonSeguimientoFila1 = fixture.nativeElement.querySelector('#panel-evaluaciones tbody tr:nth-child(1) td:last-child button:last-child') as HTMLButtonElement;
    botonSeguimientoFila1.click();
    fixture.detectChanges();

    expect(serviceMock.obtenerFlujos).toHaveBeenCalledWith(101);
    expect(component.evaluacionResumenSeleccionada()?.evaId).toBe(101);

    const botonSeguimientoFila2 = fixture.nativeElement.querySelector('#panel-evaluaciones tbody tr:nth-child(2) td:last-child button:last-child') as HTMLButtonElement;
    botonSeguimientoFila2.click();
    fixture.detectChanges();

    expect(serviceMock.obtenerFlujos).toHaveBeenCalledWith(102);
    expect(component.evaluacionResumenSeleccionada()?.evaId).toBe(102);
  });

  it('falla de metodologiaPorVersion en verEvaluacion actua fail-closed (no abre modal y reporta error)', () => {
    serviceMock.obtenerEvaluacion.mockReturnValue(of({ evaId: 101, evaRiesgoId: 5, evaVersionId: 99, evaDataJson: '{}' }));
    serviceMock.metodologiaPorVersion.mockReturnValue(throwError(() => new Error('Error al cargar versión histórica 99')));

    const resumen = paginado.items[0];
    component.abrirModalVer(resumen);

    expect(component.cargando()).toBe(false);
    expect(component.modalVerAbierto()).toBe(false);
    expect(component.error()).toContain('No se pudo recuperar la metodología histórica para la versión ID 99.');
  });

  it('falla de metodologiaPorVersion en editarEvaluacion actua fail-closed (no abre modal de edicion y reporta error)', () => {
    serviceMock.obtenerEvaluacion.mockReturnValue(of({ evaId: 101, evaRiesgoId: 5, evaVersionId: 99, evaDataJson: '{}' }));
    serviceMock.metodologiaPorVersion.mockReturnValue(throwError(() => new Error('Error al cargar versión histórica 99')));

    const resumen = paginado.items[0]; // BORRADOR
    component.editarEvaluacion(resumen);

    expect(component.cargando()).toBe(false);
    expect(component.modalEditarAbierto()).toBe(false);
    expect(component.error()).toContain('No se pudo recuperar la metodología histórica para la versión ID 99.');
  });
  it('VIEW_EVALUATION_NO_HARDCODED_FAMILY_ID: abrirModalVer abre evaluacion con version historica sin consultar familia 1 hardcodeada', () => {
    const resumenTest = crearEvaluacion(87, 'BORRADOR', null);
    resumenTest.evaVersionId = 57;

    serviceMock.obtenerEvaluacion.mockReturnValue(of({
      evaId: 87,
      evaRiesgoId: 10,
      evaVersionId: 57,
      evaDataJson: '{"campo1": "val1"}'
    }));
    serviceMock.metodologiaPorVersion.mockReturnValue(of({
      version: 1,
      codigo: 'VER-57',
      secciones: []
    }));

    component.abrirModalVer(resumenTest);

    expect(serviceMock.obtenerEvaluacion).toHaveBeenCalledWith(87);
    expect(serviceMock.metodologiaPorVersion).toHaveBeenCalledWith(57);
    expect(serviceMock.obtenerFamiliaFormularioPorId).not.toHaveBeenCalled();
    expect(component.modalVerAbierto()).toBe(true);
    expect(component.evaluacionSeleccionada()?.evaId).toBe(87);
    expect(component.metodologiaHistorica()?.codigo).toBe('VER-57');
  });
});
