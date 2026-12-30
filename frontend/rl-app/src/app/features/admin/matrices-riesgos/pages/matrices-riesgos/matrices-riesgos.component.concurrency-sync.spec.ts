import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CatalogoService } from '../../../../../core/configuration/catalogo.service';
import { GlobalHttpStateService } from '../../../../../core/services/global-http-state.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { MatricesRiesgosSyncService } from '../../data-access/matrices-riesgos-sync.service';
import { EvaluacionRiesgoDto, VersionFormularioDto } from '../../models/matrices-riesgos.models';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';

const MR01_V1_DEFINICION = JSON.stringify({
  codigoFormulario: 'MR01',
  nombreFormulario: 'Matriz Institucional MR01',
  secciones: [
    {
      clave: 'bloque_1',
      titulo: '1. Identificación y evaluación del riesgo inherente',
      orden: 1,
      columnasPorFila: 2,
      campos: [
        { clave: 'area_principal', etiqueta: 'Área', tipo: 'texto', obligatorio: true, soloLectura: false },
        { clave: 'procedimiento', etiqueta: 'Procedimiento', tipo: 'texto', obligatorio: false, soloLectura: false }
      ]
    },
    {
      clave: 'bloque_2',
      titulo: '2. Identificación y evaluación de controles',
      orden: 2,
      columnasPorFila: 2,
      campos: [
        { clave: 'nota_controles', etiqueta: 'Nota de controles', tipo: 'texto', obligatorio: false, soloLectura: false }
      ]
    },
    {
      clave: 'bloque_3',
      titulo: '3. Evaluación del riesgo residual',
      orden: 3,
      columnasPorFila: 2,
      campos: [
        { clave: 'comentario_residual', etiqueta: 'Comentario residual', tipo: 'texto', obligatorio: false, soloLectura: false }
      ]
    }
  ],
  catalogos: []
});

const VERSION_MR01_V1: VersionFormularioDto = {
  verId: 167,
  verFamiliaId: 48,
  verCodigo: 'MR01',
  verVersion: 1,
  verJson: MR01_V1_DEFINICION,
  verEstado: 'PUBLISHED',
  verVigente: true,
  verHash: 'a'.repeat(64),
  verUsrCreacion: 4,
  verFechaCreacion: '2026-12-29T00:00:00Z'
};

function crearComponenteConEstadoServidor(initialVersionRow = 1) {
  let serverVersionRow = initialVersionRow;
  let serverDataJson = JSON.stringify({ area_principal: 'Sección de Cumplimiento', procedimiento: 'Inicial' });
  let serverCalcJson = '{}';

  const obtenerEvaluacion = vi.fn().mockImplementation((id: number) =>
    of<EvaluacionRiesgoDto>({
      evaId: id,
      evaRiesgoId: 113,
      evaVersionId: 167,
      evaEstado: 'BORRADOR',
      evaDataJson: serverDataJson,
      evaDataCalcJson: serverCalcJson,
      evaVri: 6,
      evaVrr: 2,
      evaFechaEval: '2026-12-30T00:00:00Z',
      evaUsrEval: 4,
      evaVersionRow: serverVersionRow,
      evaActivo: true
    })
  );

  const actualizarBorradorEvaluacion = vi.fn().mockImplementation((_id: number, dto: EvaluacionRiesgoDto) => {
    if (dto.evaVersionRow !== serverVersionRow) {
      return throwError(() => ({ status: 409, error: { message: 'La evaluación fue modificada por otra sesión.' } }));
    }
    serverVersionRow += 1;
    serverDataJson = dto.evaDataJson;
    return of({ mensaje: 'Borrador actualizado.' });
  });

  const actualizarEvaluacion = vi.fn().mockImplementation((_id: number, dto: EvaluacionRiesgoDto) => {
    if (dto.evaVersionRow !== serverVersionRow) {
      return throwError(() => ({ status: 409, error: { message: 'La evaluación fue modificada por otra sesión.' } }));
    }
    serverVersionRow += 1;
    serverDataJson = dto.evaDataJson;
    return of({ mensaje: 'Evaluación actualizada.' });
  });

  const obtenerProyeccionDinamicaEvaluacion = vi.fn().mockReturnValue(of({
    evaluationId: 116,
    versionId: 167,
    versionCode: 'MR01',
    versionNumber: 1,
    sections: [],
    fields: [],
    controls: [],
    plans: [],
    alerts: [],
    monitoring: [],
    evidences: []
  }));

  const serviceStub = {
    obtenerCatalogoEstadosEvaluacion: vi.fn().mockReturnValue(of([{ codigo: 'BORRADOR', etiqueta: 'Borrador' }])),
    listarFamilias: vi.fn().mockReturnValue(of([])),
    listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [], totalRegistros: 0, pagina: 1, tamanoPagina: 25 })),
    listarRiesgos: vi.fn().mockReturnValue(of([])),
    listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], totalRegistros: 0, pagina: 1, tamanoPagina: 200 })),
    obtenerOpcionesEvaluacionesConsolidadas: vi.fn().mockReturnValue(of({ familias: [], versiones: [], registradores: [] })),
    obtenerFamiliaPredeterminada: vi.fn().mockReturnValue(of({ configurada: false, familia: null })),
    listarEvaluaciones: vi.fn().mockReturnValue(of({ items: [], totalRegistros: 0, pagina: 1, tamanoPagina: 25 })),
    obtenerFormularioVigente: vi.fn().mockReturnValue(of(VERSION_MR01_V1)),
    obtenerEvaluacion,
    actualizarBorradorEvaluacion,
    actualizarEvaluacion,
    obtenerProyeccionDinamicaEvaluacion,
    previsualizarCalculoEvaluacion: vi.fn().mockReturnValue(of({ listo: true, evaDataCalcJson: '{}', calculosPendientes: [] })),
    obtenerSenalesPorEvaluacion: vi.fn().mockReturnValue(of([])),
    obtenerAutomonitoreosPorEvaluacion: vi.fn().mockReturnValue(of([])),
    obtenerEvidenciasPorEvaluacion: vi.fn().mockReturnValue(of([]))
  };

  TestBed.configureTestingModule({
    imports: [MatricesRiesgosComponent],
    providers: [
      { provide: MatricesRiesgosService, useValue: serviceStub },
      { provide: AuthService, useValue: { usuario: () => ({ id: 4, rol: 'ADMINISTRADOR', modulosIds: [10] }), tieneRol: () => true } },
      { provide: CatalogoService, useValue: { listarBibliotecaAprobada: vi.fn().mockReturnValue(of([])) } },
      { provide: GlobalHttpStateService, useValue: { registrarError: vi.fn() } },
      { provide: InstitutionalConfirmationService, useValue: { confirm: vi.fn().mockResolvedValue(true) } },
      { provide: InstitutionalNotificationService, useValue: { notify: vi.fn().mockResolvedValue(undefined) } }
    ]
  }).overrideComponent(MatricesRiesgosComponent, {
    set: { template: '<div></div>' }
  });

  const fixture = TestBed.createComponent(MatricesRiesgosComponent);
  const component = fixture.componentInstance;

  // Simular Evaluación #116 abierta en edición (MR01 v1)
  component.versionVigente.set(VERSION_MR01_V1);
  component.versionHistorica.set(VERSION_MR01_V1);
  component.riesgoId.set(113);
  component.modalEditarAbierto.set(true);
  component.evaluacionSeleccionada.set({
    evaId: 116,
    evaRiesgoId: 113,
    evaVersionId: 167,
    evaEstado: 'BORRADOR',
    evaDataJson: serverDataJson,
    evaDataCalcJson: serverCalcJson,
    evaVri: 6,
    evaVrr: 2,
    evaFechaEval: '2026-12-30T00:00:00Z',
    evaUsrEval: 4,
    evaVersionRow: serverVersionRow,
    evaActivo: true
  });
  component.respuestas.set({ area_principal: 'Sección de Cumplimiento', procedimiento: 'Inicial' });

  return {
    component,
    actualizarBorradorEvaluacion,
    actualizarEvaluacion,
    obtenerEvaluacion,
    simularMutacionControlServidor: (newCalcJson = '{"etp":0.85}') => {
      // Replica MatricesRiesgosMitigacionRepository.cs:276 (EVA_VERSION_ROW = EVA_VERSION_ROW + 1)
      serverVersionRow += 1;
      serverCalcJson = newCalcJson;
    },
    simularModificacionExternaServidor: () => {
      // Otra sesión u otro usuario modifica la evaluación en Oracle
      serverVersionRow += 1;
    },
    getServerVersionRow: () => serverVersionRow
  };
}

describe('MatricesRiesgosComponent — Sincronización de concurrencia tras guardar y registrar controles/efectividad', () => {
  it('permite guardar Bloque 1, registrar control y efectividad en Bloque 2, conservar cambios locales y volver a guardar sin falso 409', async () => {
    const ctx = crearComponenteConEstadoServidor(1);
    const { component } = ctx;

    // 1. Primer guardado (Bloque 1) -> versión pasa de 1 a 2
    component.respuestas.update(r => ({ ...r, procedimiento: 'Procedimiento Bloque 1' }));
    await component.guardarBorradorEvaluacion();
    expect(ctx.actualizarBorradorEvaluacion).toHaveBeenCalledTimes(1);
    expect(component.evaluacionSeleccionada()?.evaVersionRow).toBe(2);
    expect(component.errorEdicionEvaluacion()).toBeNull();

    // 2. Usuario navega al Bloque 2, escribe una nota local sin guardar todavía y registra un control + efectividad
    component.respuestas.update(r => ({ ...r, nota_controles: 'Nota local no guardada todavía' }));
    ctx.simularMutacionControlServidor('{"etp":0.7,"vrr":2}');
    component.refrescarProyeccionEvaluacion();

    // Debe haberse sincronizado evaVersionRow=3 SIN sobrescribir la nota local en pantalla
    expect(component.evaluacionSeleccionada()?.evaVersionRow).toBe(3);
    expect(component.respuestas()['nota_controles']).toBe('Nota local no guardada todavía');

    // 3. Usuario registra efectividad (otra mutación secundaria que sube EVA_VERSION_ROW a 4)
    ctx.simularMutacionControlServidor('{"etp":0.85,"vrr":1}');
    component.refrescarProyeccionEvaluacion();
    expect(component.evaluacionSeleccionada()?.evaVersionRow).toBe(4);
    expect(component.respuestas()['nota_controles']).toBe('Nota local no guardada todavía');

    // 4. Usuario guarda nuevamente la evaluación principal -> debe enviar evaVersionRow=4 y pasar a 5 sin 409
    component.respuestas.update(r => ({ ...r, comentario_residual: 'Bloque 3 completo' }));
    await component.guardarBorradorEvaluacion();
    expect(ctx.actualizarBorradorEvaluacion).toHaveBeenCalledTimes(2);
    expect(ctx.actualizarBorradorEvaluacion.mock.calls[1][1].evaVersionRow).toBe(4);
    expect(component.evaluacionSeleccionada()?.evaVersionRow).toBe(5);
    expect(component.errorEdicionEvaluacion()).toBeNull();

    // 5. Tercer guardado consecutivo con guardarEvaluacion() -> pasa de 5 a 6 sin 409
    component.respuestas.update(r => ({ ...r, procedimiento: 'Ajuste final Bloque 1' }));
    await component.guardarEvaluacion();
    expect(ctx.actualizarEvaluacion).toHaveBeenCalledTimes(1);
    expect(ctx.actualizarEvaluacion.mock.calls[0][1].evaVersionRow).toBe(5);
    expect(component.evaluacionSeleccionada()?.evaVersionRow).toBe(6);
    expect(component.errorEdicionEvaluacion()).toBeNull();
  });

  it('detecta legítimamente un conflicto real de otra sesión (409) y preserva los cambios locales en pantalla', async () => {
    const ctx = crearComponenteConEstadoServidor(2);
    const { component } = ctx;

    // Usuario edita localmente sin haber registrado controles
    component.respuestas.update(r => ({ ...r, procedimiento: 'Cambio local valioso que NO debe perderse' }));

    // Otra sesión real modifica la evaluación en Oracle (versión sube a 3 externamente)
    ctx.simularModificacionExternaServidor();

    await component.guardarBorradorEvaluacion();

    expect(component.errorEdicionEvaluacion()).toContain('fue modificada por otra sesión o usuario');
    // Los cambios locales del usuario se preservan intactos en pantalla
    expect(component.respuestas()['procedimiento']).toBe('Cambio local valioso que NO debe perderse');
  });

  it('sincroniza riesgos, invalida caché de bloque 4 y revalida Evaluaciones Consolidadas ante eventos de persistencia sin F5', () => {
    const ctx = crearComponenteConEstadoServidor(1);
    const { component } = ctx;
    const sync = TestBed.inject(MatricesRiesgosSyncService);
    const service = TestBed.inject(MatricesRiesgosService) as unknown as {
      listarRiesgosPaginados: ReturnType<typeof vi.fn>;
      invalidarMitigacionBloque4?: ReturnType<typeof vi.fn>;
    };
    service.invalidarMitigacionBloque4 = vi.fn();
    component.ngOnInit();
    service.listarRiesgosPaginados.mockClear();

    // S-02: al crearse/editarse un riesgo en Gestión de Riesgos, se recargan riesgos en Matriz y Evaluaciones
    sync.notifyChange('riesgos');
    expect(service.listarRiesgosPaginados).toHaveBeenCalledTimes(1);

    // S-04: refrescarProyeccionEvaluacion invalida caché de Bloque 4
    component.refrescarProyeccionEvaluacion();
    expect(service.invalidarMitigacionBloque4).toHaveBeenCalled();

    component.ngOnDestroy();
  });
});
