import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AuthService } from '../../../../../core/auth/auth.service';
import { SessionScopeService } from '../../../../../core/auth/session-scope.service';
import { GlobalHttpStateService } from '../../../../../core/services/global-http-state.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import {
  ConsultaEvaluacionPaginadaDto,
  EvaluacionRiesgoResumenDto,
  EvaluacionesConsolidadasOpciones,
  EvaluacionesPaginadasDto,
  VersionFormularioDto
} from '../../models/matrices-riesgos.models';

import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';

describe('MatricesRiesgosComponent — Evaluaciones: filtros multifamilia reutilizando P05/P06', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let serviceMock: Record<string, ReturnType<typeof vi.fn>>;

  const opcionesBase: EvaluacionesConsolidadasOpciones = {
    familias: [
      { familiaId: 1, codigo: 'MATRIZ_RIESGOS_LAFT', nombre: 'Matriz de Riesgos LA/FT', activa: true, archivada: false, predeterminada: true, totalEvaluaciones: 59 },
      { familiaId: 22, codigo: 'PRUEBA_INTERNA_COD', nombre: 'Prueba', activa: true, archivada: false, predeterminada: false, totalEvaluaciones: 2 }
    ],
    versiones: [
      { verId: 10, familiaId: 1, codigo: 'MP01_V1', versionNumero: 1, versionEtiqueta: 'v1', estado: 'PUBLISHED', vigente: true, totalEvaluaciones: 59 },
      { verId: 201, familiaId: 22, codigo: 'PRUEBA_V1_TECH', versionNumero: 1, versionEtiqueta: 'v1', estado: 'RETIRED', vigente: false, totalEvaluaciones: 0 },
      { verId: 202, familiaId: 22, codigo: 'PRUEBA_V2_TECH', versionNumero: 2, versionEtiqueta: 'v2', estado: 'PUBLISHED', vigente: true, totalEvaluaciones: 2 }
    ],
    registradores: [
      { registradorId: 77, nombre: 'Javier Mejía' },
      { registradorId: 88, nombre: 'Analista Dos' }
    ]
  };

  const evalMatrizV1: EvaluacionRiesgoResumenDto = {
    evaId: 15,
    evaRiesgoId: 5,
    riesgoCodigo: 'ROTR-AFIL-2',
    riesgoNombre: 'Riesgo institucional histórico',
    evaVersionId: 10,
    versionCodigo: 'MP01_V1',
    versionNumero: 1,
    versionEtiqueta: 'v1',
    versionVigente: true,
    familiaId: 1,
    familiaCodigo: 'MATRIZ_RIESGOS_LAFT',
    familiaNombre: 'Matriz de Riesgos LA/FT',
    familiaArchivada: false,
    registradorId: 88,
    registradorNombre: 'Analista Dos',
    estado: 'APROBADA',
    vri: 12,
    vrr: 4,
    nivelResidual: 'BAJO',
    fechaEval: '2026-12-10T10:00:00Z'
  };

  const evalPruebaV2: EvaluacionRiesgoResumenDto = {
    evaId: 114,
    evaRiesgoId: 5,
    riesgoCodigo: 'ROTR-AFIL-2',
    riesgoNombre: 'Riesgo Prueba v2',
    evaVersionId: 202,
    versionCodigo: 'PRUEBA_V2_TECH',
    versionNumero: 2,
    versionEtiqueta: 'v2',
    versionVigente: true,
    familiaId: 22,
    familiaCodigo: 'PRUEBA_INTERNA_COD',
    familiaNombre: 'Prueba',
    familiaArchivada: false,
    registradorId: 77,
    registradorNombre: 'Javier Mejía',
    estado: 'BORRADOR',
    vri: null,
    vrr: null,
    nivelResidual: null,
    fechaEval: '2026-12-17T14:00:00Z'
  };

  const crearRespuesta = (overrides: Partial<EvaluacionesPaginadasDto> = {}): EvaluacionesPaginadasDto => ({
    items: [evalMatrizV1],
    pagina: 1,
    registrosPorPagina: 10,
    totalRegistros: 59,
    totalPaginas: 6,
    modoAplicado: 'PREDETERMINADA',
    familiaResueltaId: 1,
    familiaResueltaCodigo: 'MATRIZ_RIESGOS_LAFT',
    familiaResueltaNombre: 'Matriz de Riesgos LA/FT',
    sinFamiliaPredeterminada: false,
    versionResueltaId: null,
    opciones: opcionesBase,
    totalBorrador: 10,
    totalEnRevision: 15,
    totalAprobadas: 34,
    ...overrides
  });

  const versionVigenteMock: VersionFormularioDto = {
    verId: 10,
    verFamiliaId: 1,
    verCodigo: 'MP01_V1',
    verVersion: 1,
    verJson: '{"secciones":[]}',
    verHash: 'hash-v1',
    verEstado: 'PUBLISHED',
    verVigente: true,
    verFechaCreacion: '2026-12-01',
    verUsrCreacion: 1
  };

  beforeEach(async () => {
    serviceMock = {
      listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({
        items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0,
        totales: { totalFamilias: 2, activas: 2, inactivas: 0, archivadas: 0, totalVersiones: 3 }
      })),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 200, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluaciones: vi.fn().mockReturnValue(of(crearRespuesta())),
      listarEvaluacionesConsolidadas: vi.fn().mockReturnValue(of({
        items: [], pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 0, totalRiesgos: 0,
        totalRegistros: 0, totalPaginas: 0, modoAplicado: 'PREDETERMINADA',
        familiaResueltaId: 1, familiaResueltaCodigo: 'MATRIZ_RIESGOS_LAFT',
        familiaResueltaNombre: 'Matriz de Riesgos LA/FT', sinFamiliaPredeterminada: false,
        versionResueltaId: null, opciones: opcionesBase
      })),
      obtenerCatalogoEstadosEvaluacion: vi.fn().mockReturnValue(of([
        { codigo: 'APROBADA', etiqueta: 'Aprobada' },
        { codigo: 'BORRADOR', etiqueta: 'Borrador' },
        { codigo: 'EN_REVISION', etiqueta: 'En revisión' }
      ])),
      obtenerFamiliaPredeterminada: vi.fn().mockReturnValue(of({
        configurada: true, familiaId: 1, familiaCodigo: 'MATRIZ_RIESGOS_LAFT',
        familiaNombre: 'Matriz de Riesgos LA/FT', tieneVersionVigente: true, versionVigenteId: 10
      })),
      obtenerVersionFormulario: vi.fn().mockReturnValue(of(versionVigenteMock)),
      metodologiaPorVersion: vi.fn().mockReturnValue(of({
        versionFormularioId: 10, codigo: 'MATRIZ_RIESGOS_LAFT', version: 1, secciones: [], catalogos: [], reglas: []
      })),
      obtenerEvaluacion: vi.fn().mockReturnValue(of({
        evaId: 114, evaRiesgoId: 5, evaVersionId: 202, evaEstado: 'BORRADOR', evaDataJson: '{}',
        evaFechaEval: '2026-12-17T14:00:00Z', evaUsrEval: 77, evaVersionRow: 1, evaActivo: true
      }))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: serviceMock },
        {
          provide: AuthService,
          useValue: {
            tieneRol: vi.fn().mockReturnValue(true),
            usuario: vi.fn().mockReturnValue({ id: 77, nombre: 'Javier', apellido: 'Mejía', email: 'jmejia@ihss.local', rol: 'ADMINISTRADOR' })
          }
        },
        { provide: GlobalHttpStateService, useValue: { limpiarError: vi.fn(), mostrarError: vi.fn() } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('consulta inicialmente en modo PREDETERMINADA con opciones, KPIs de servidor y sin códigos técnicos visibles', () => {
    expect(serviceMock['listarEvaluaciones']).toHaveBeenCalledWith(expect.objectContaining({
      modo: 'PREDETERMINADA',
      incluirOpciones: true,
      pagina: 1,
      registrosPorPagina: 10
    }));

    expect(component.totalRegistros()).toBe(59);
    expect(component.contarEvaluacionesPorEstado('BORRADOR')).toBe(10);
    expect(component.contarEvaluacionesPorEstado('EN_REVISION')).toBe(15);
    expect(component.contarEvaluacionesPorEstado('APROBADA')).toBe(34);

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Matriz de Riesgos LA/FT');
    expect(text).toContain('Pendientes en la consulta actual');
    expect(text).not.toContain('MP01_V1');
    expect(text).not.toContain('PRUEBA_INTERNA_COD');
  });

  it('cambiar de familia descarta versión y registrador incompatibles, reinicia página y filtra Prueba v2 sin mezclar', () => {
    serviceMock['listarEvaluaciones'].mockClear();
    serviceMock['listarEvaluaciones'].mockReturnValue(of(crearRespuesta({
      items: [evalPruebaV2],
      totalRegistros: 2,
      totalPaginas: 1,
      modoAplicado: 'FAMILIA',
      familiaResueltaId: 22,
      familiaResueltaCodigo: 'PRUEBA_INTERNA_COD',
      familiaResueltaNombre: 'Prueba',
      totalBorrador: 2,
      totalEnRevision: 0,
      totalAprobadas: 0
    })));

    component.pagina.set(3);
    component.versionEvaluacionesId.set(10);
    component.registradorEvaluacionesId.set(88);

    component.cambiarModoEvaluaciones('FAMILIA');
    component.cambiarFamiliaEvaluaciones(22);

    expect(component.versionEvaluacionesId()).toBeNull();
    expect(component.registradorEvaluacionesId()).toBeNull();
    expect(component.pagina()).toBe(1);
    expect(component.versionesEvaluacionesDisponibles().map(v => v.verId)).toEqual([201, 202]);

    serviceMock['listarEvaluaciones'].mockClear();
    component.cambiarVersionEvaluaciones(202);
    component.cambiarRegistradorEvaluaciones(77);
    component.cambiarFechaDesdeEvaluaciones('2026-12-01');
    component.cambiarFechaHastaEvaluaciones('2026-12-17');
    component.consultarEvaluaciones();

    const ultimaLlamada = serviceMock['listarEvaluaciones'].mock.calls.at(-1)?.[0] as ConsultaEvaluacionPaginadaDto;
    expect(ultimaLlamada).toEqual(expect.objectContaining({
      modo: 'FAMILIA',
      modoRegistrador: 'ESPECIFICO',
      familiaId: 22,
      versionId: 202,
      registradorId: 77,
      fechaRegistroDesde: '2026-12-01',
      fechaRegistroHasta: '2026-12-17',
      pagina: 1,
      registrosPorPagina: 10,
      incluirOpciones: true
    }));

    fixture.detectChanges();
    const panelText = (fixture.nativeElement.querySelector('#panel-evaluaciones') as HTMLElement).textContent ?? '';
    expect(panelText).toContain('Prueba');
    expect(panelText).toContain('v2');
    expect(panelText).not.toContain('PRUEBA_V2_TECH');
  });

  it('modo TODAS_AUTORIZADAS limpia familia/versión y etiqueta cada fila con su familia y versión funcional', () => {
    serviceMock['listarEvaluaciones'].mockReturnValue(of(crearRespuesta({
      items: [evalMatrizV1, evalPruebaV2],
      totalRegistros: 61,
      totalPaginas: 7,
      modoAplicado: 'TODAS_AUTORIZADAS',
      familiaResueltaId: null,
      familiaResueltaCodigo: null,
      familiaResueltaNombre: null
    })));

    component.cambiarModoEvaluaciones('TODAS_AUTORIZADAS');
    fixture.detectChanges();

    expect(component.familiaEvaluacionesId()).toBeNull();
    expect(component.versionEvaluacionesId()).toBeNull();
    expect(component.versionesEvaluacionesDisponibles()).toEqual([]);

    const tbodyText = (fixture.nativeElement.querySelector('#panel-evaluaciones tbody') as HTMLElement).textContent ?? '';
    expect(tbodyText).toContain('Matriz de Riesgos LA/FT');
    expect(tbodyText).toContain('Prueba');
  });

  it('valida rango de fechas inválido, maneja 403 fail-closed y estado sin familia predeterminada', () => {
    serviceMock['listarEvaluaciones'].mockClear();
    component.cambiarFechaDesdeEvaluaciones('2026-12-20');
    component.cambiarFechaHastaEvaluaciones('2026-12-01');
    component.consultarEvaluaciones();

    expect(component.errorValidacionEvaluaciones()).toContain('rango de fechas es inválido');
    expect(serviceMock['listarEvaluaciones']).not.toHaveBeenCalled();

    component.cambiarFechaDesdeEvaluaciones('');
    component.cambiarFechaHastaEvaluaciones('');
    serviceMock['listarEvaluaciones'].mockReturnValueOnce(throwError(() => ({ status: 403 })));
    component.consultarEvaluaciones();
    fixture.detectChanges();

    expect(component.sinAutorizacionEvaluaciones()).toBe(true);
    expect(component.evaluaciones()).toEqual([]);
    expect(fixture.nativeElement.querySelector('[data-evaluaciones-state="unauthorized"]')).not.toBeNull();

    serviceMock['listarEvaluaciones'].mockReturnValueOnce(of(crearRespuesta({
      items: [],
      totalRegistros: 0,
      totalPaginas: 0,
      sinFamiliaPredeterminada: true,
      familiaResueltaId: null,
      familiaResueltaNombre: null,
      totalBorrador: 0,
      totalEnRevision: 0,
      totalAprobadas: 0
    })));
    component.limpiarFiltrosEvaluaciones();
    fixture.detectChanges();

    expect(component.sinFamiliaPredeterminadaEvaluaciones()).toBe(true);
    expect(fixture.nativeElement.querySelector('[data-evaluaciones-state="no-default-family"]')).not.toBeNull();
  });

  it('descarta respuestas tardías A→B y preserva versión histórica en Editar sin contaminar filtros', () => {
    const reqA = new Subject<EvaluacionesPaginadasDto>();
    const reqB = new Subject<EvaluacionesPaginadasDto>();
    serviceMock['listarEvaluaciones'].mockReturnValueOnce(reqA).mockReturnValueOnce(reqB);

    component.cambiarModoEvaluaciones('TODAS_AUTORIZADAS');
    component.cambiarModoEvaluaciones('PREDETERMINADA');

    reqB.next(crearRespuesta({ items: [evalMatrizV1], totalRegistros: 1, totalPaginas: 1 }));
    reqB.complete();
    reqA.next(crearRespuesta({ items: [evalPruebaV2], totalRegistros: 1, totalPaginas: 1 }));
    reqA.complete();

    expect(component.evaluaciones().map(e => e.evaId)).toEqual([15]);

    component.editarEvaluacion(evalPruebaV2);
    expect(serviceMock['obtenerEvaluacion']).toHaveBeenCalledWith(114);
    expect(serviceMock['obtenerVersionFormulario']).toHaveBeenCalledWith(202);
  });

  it('rechaza un registrador específico inválido sin ampliar la consulta a todos en alcance', () => {
    const llamadasAntes = serviceMock['listarEvaluaciones'].mock.calls.length;

    component.cambiarRegistradorEvaluaciones('ESPECIFICO:0');

    expect(component.errorValidacionEvaluaciones()).toContain('registrador válido');
    expect(component.modoRegistradorEvaluaciones()).toBe('TODOS_EN_ALCANCE');
    expect(serviceMock['listarEvaluaciones'].mock.calls).toHaveLength(llamadasAntes);
  });

  it('limpia datos de consulta y descarta una respuesta pendiente al cambiar el ámbito de sesión', () => {
    const pendiente = new Subject<EvaluacionesPaginadasDto>();
    serviceMock['listarEvaluaciones'].mockReturnValueOnce(pendiente);
    expect(component.evaluaciones().length).toBeGreaterThan(0);
    component.cargarEvaluaciones();

    window.dispatchEvent(new StorageEvent('storage', {
      key: SessionScopeService.EPOCH_STORAGE_KEY,
      newValue: String(Number(localStorage.getItem(SessionScopeService.EPOCH_STORAGE_KEY) ?? '0') + 1)
    }));
    pendiente.next(crearRespuesta({ items: [evalPruebaV2], totalRegistros: 1, totalPaginas: 1 }));
    pendiente.complete();

    expect(component.evaluaciones()).toEqual([]);
    expect(component.opcionesEvaluaciones()).toEqual({ familias: [], versiones: [], registradores: [] });
    expect(component.evaluacionesInicializadas()).toBe(false);
  });
});
