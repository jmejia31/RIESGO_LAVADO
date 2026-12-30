import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { MatricesRiesgosSyncService } from '../../data-access/matrices-riesgos-sync.service';
import { EvaluacionDetalleDinamicoComponent } from '../evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component';
import { MatricesRiesgosMonitoreoOperativoComponent } from './matrices-riesgos-monitoreo-operativo.component';
import { SenalAlertaDto } from '../../models/matrices-riesgos-fase11.models';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosMonitoreoOperativoComponent', () => {
  let fixture: ComponentFixture<MatricesRiesgosMonitoreoOperativoComponent>;
  let component: MatricesRiesgosMonitoreoOperativoComponent;
  let service: Record<string, ReturnType<typeof vi.fn>>;
  let confirmation: { confirm: ReturnType<typeof vi.fn> };
  let notification: { notify: ReturnType<typeof vi.fn> };

  const resumen = {
    fechaGeneracion: '2026-08-07T12:00:00Z',
    riesgosActivos: 5,
    evaluacionesActivas: 4,
    evaluacionesAprobadas: 2,
    riesgosAltoCritico: 1,
    alertasActivas: 1,
    planesAbiertos: 2,
    actividadesVencidas: 0,
    automonitoreosUltimos30Dias: 3
  };

  const alertaActiva = {
    aleId: 9,
    aleEvaluacionId: 20,
    aleCodigo: 'ALE-01',
    aleIndicador: 'Indicador UAT',
    aleEstado: 'ACTIVO' as const,
    aleFechaDisparo: '2026-08-07T12:00:00Z'
  };

  const alertaInactiva = {
    aleId: 10,
    aleEvaluacionId: 20,
    aleCodigo: 'ALE-02',
    aleIndicador: 'Indicador Inactivo',
    aleEstado: 'INACTIVO' as const,
    aleFechaDisparo: null
  };

  const mon = {
    monId: 11,
    monEvaluacionId: 20,
    monEstadoRiesgo: 'CONTROLADO',
    monEstadoContr: 'EFECTIVO',
    monResultado: 'Sin novedad',
    monUsrId: 1,
    monFecha: '2026-08-07T12:00:00Z'
  };

  beforeEach(async () => {
    confirmation = { confirm: vi.fn().mockResolvedValue(true) };
    notification = { notify: vi.fn().mockResolvedValue(undefined) };
    service = {
      obtenerCatalogoEstadosEvaluacion: vi.fn().mockReturnValue(of([
        { codigo: 'APROBADA', etiqueta: 'Aprobada' }, { codigo: 'BORRADOR', etiqueta: 'Borrador' },
        { codigo: 'CERRADA', etiqueta: 'Cerrada' }, { codigo: 'EN_REVISION', etiqueta: 'En revisión' },
        { codigo: 'OBSERVADA', etiqueta: 'Observada' }, { codigo: 'RECHAZADA', etiqueta: 'Rechazada' }
      ])),
      obtenerResumenOperativo: vi.fn().mockReturnValue(of(resumen)),
      listarAlertas: vi.fn().mockReturnValue(of([alertaActiva, alertaInactiva])),
      listarAutomonitoreo: vi.fn().mockReturnValue(of([mon])),
      obtenerBloque6: vi.fn().mockReturnValue(of({ senalesAlerta: [alertaActiva, alertaInactiva], estadoRiesgo: 'CONTROLADO', controles: [], observacionesArea: 'Área', observacionesUgr: 'UGR', puedeEditarObservacionesArea: true, puedeEditarObservacionesUgr: false })),
      obtenerProyeccionDinamicaEvaluacion: vi.fn().mockReturnValue(of({})),
      actualizarMonitoreoControl: vi.fn().mockReturnValue(of({ success: true })),
      actualizarObservacionArea: vi.fn().mockReturnValue(of({ success: true })),
      actualizarObservacionUgr: vi.fn().mockReturnValue(of({ success: true })),
      cargarEvidencia: vi.fn().mockReturnValue(of({ eviId: 44 })),
      vincularEvidencia: vi.fn().mockReturnValue(of({ success: true })),
      desvincularEvidencia: vi.fn().mockReturnValue(of({ success: true })),
      descargarEvidencia: vi.fn().mockReturnValue(of(new Blob(['%PDF-1.4'], { type: 'application/pdf' }))),
      crearAlerta: vi.fn().mockReturnValue(of(12)),
      actualizarAlerta: vi.fn().mockReturnValue(of({ success: true, mensaje: 'Señal de alerta actualizada correctamente.' })),
      cambiarEstadoAlerta: vi.fn().mockReturnValue(of({ success: true })),
      registrarAutomonitoreo: vi.fn().mockReturnValue(of(13)),
      actualizarAutomonitoreo: vi.fn().mockReturnValue(of({ success: true, mensaje: 'Automonitoreo actualizado correctamente.' })),
      cambiarEstadoAutomonitoreo: vi.fn().mockReturnValue(of({ success: true, mensaje: 'Estado actualizado.' }))
    };
    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosMonitoreoOperativoComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: service },
        { provide: InstitutionalConfirmationService, useValue: confirmation },
        { provide: InstitutionalNotificationService, useValue: notification }
      ]
    }).compileComponents();
    fixture = TestBed.createComponent(MatricesRiesgosMonitoreoOperativoComponent);
    component = fixture.componentInstance;
    component.evaluaciones = [{
      evaId: 20,
      evaRiesgoId: 7,
      evaVersionId: 10,
      evaEstado: 'APROBADA',
      evaDataJson: '{}',
      evaDataCalcJson: '{}',
      evaVri: 8,
      evaVrr: 4,
      evaFechaEval: '2026-08-07',
      evaUsrEval: 1,
      evaVersionRow: 1,
      evaActivo: true
    }];
    fixture.detectChanges();
  });

  it('carga el resumen operativo al iniciar', () => {
    expect(service['obtenerResumenOperativo']).toHaveBeenCalled();
    expect(component.resumen()?.riesgosActivos).toBe(5);
    expect(component.resumen()?.evaluacionesAprobadas).toBe(2);
  });

  it('maneja error al cargar el resumen operativo', () => {
    service['obtenerResumenOperativo'].mockReturnValue(throwError(() => ({ message: 'Fallo resumen' })));
    component.cargarResumen();
    expect(component.error()).toBe('Fallo resumen');
  });

  it('carga alertas y automonitoreo por evaluación seleccionada', () => {
    component.seleccionarEvaluacion(20);
    expect(service['listarAlertas']).toHaveBeenCalledWith(20);
    expect(service['listarAutomonitoreo']).toHaveBeenCalledWith(20);
    expect(component.alertas()).toHaveLength(2);
    expect(component.automonitoreos()).toHaveLength(1);
    expect(component.cargando()).toBe(false);
  });

  it('muestra etiquetas amigables del estado de evaluación en el selector', () => {
    expect(component.opcionesEvaluacion[0].label).toBe('Evaluación ID: 20 · Riesgo ID: 7 · Aprobada');
    expect(component.etiquetaEstadoEvaluacion('EN_REVISION')).toBe('En revisión');
    expect(component.etiquetaEstadoEvaluacion('CODIGO_INTERNO')).toBe('Estado no disponible');
    component.catalogoEstadosEvaluacion.set([]);
    expect(component.etiquetaEstadoEvaluacion('APROBADA')).toBe('Aprobada');
  });

  it('resuelve etiquetas visibles de controles y estados de alerta', () => {
    expect(component.etiquetaTipoControl('PREVENTIVO')).toBe('Preventivo');
    expect(component.etiquetaTipoControl('desconocido')).toBe('Etiqueta no disponible');
    expect(component.etiquetaEstadoAlerta('ACTIVO')).toBe('Activo');
    expect(component.etiquetaEstadoAlerta('desconocido')).toBe('Etiqueta no disponible');
  });

  it('descarta las alertas tardías de una evaluación que ya no está seleccionada', () => {
    const previous = new Subject<SenalAlertaDto[]>();
    const current = new Subject<SenalAlertaDto[]>();
    service['listarAlertas'].mockReturnValueOnce(previous).mockReturnValueOnce(current);
    const alertaActual = { ...alertaActiva, aleId: 99, aleEvaluacionId: 21 };
    service['obtenerBloque6'].mockReturnValue(of({
      senalesAlerta: [alertaActual], estadoRiesgo: 'MITIGADO', controles: [],
      observacionesArea: null, observacionesUgr: null,
      puedeEditarObservacionesArea: false, puedeEditarObservacionesUgr: false
    }));

    component.seleccionarEvaluacion(20);
    component.seleccionarEvaluacion(21);
    previous.next([{ ...alertaActiva, aleId: 98, aleEvaluacionId: 20 }]);
    current.next([alertaActual]);

    expect(component.alertas().map(item => item.aleId)).toEqual([99]);
    expect(service['listarAutomonitoreo']).toHaveBeenLastCalledWith(21);
  });

  it('ofrece en el selector la evaluación recibida desde páginas posteriores', () => {
    fixture.componentRef.setInput('evaluaciones', [{
      evaId: 201,
      evaRiesgoId: 207,
      riesgoCodigo: 'RIE-207',
      riesgoNombre: 'Riesgo al final de la consulta',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'APROBADA',
      fechaEval: '2026-08-07'
    }]);
    fixture.detectChanges();

    expect(component.opcionesEvaluacion).toHaveLength(1);
    expect(component.opcionesEvaluacion[0].value).toBe(201);
    expect(component.opcionesEvaluacion[0].searchText).toContain('RIE-207');
  });

  it('conserva la evaluación seleccionada si continúa disponible tras actualizar la lista', () => {
    component.seleccionarEvaluacion(20);
    const llamadasAntes = service['listarAlertas'].mock.calls.length;
    fixture.componentRef.setInput('evaluaciones', [{
      evaId: 20,
      evaRiesgoId: 7,
      riesgoCodigo: 'RIE-007',
      riesgoNombre: 'Riesgo actualizado',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'APROBADA',
      fechaEval: '2026-08-07'
    }]);
    fixture.detectChanges();

    expect(component.evaluacionId).toBe(20);
    expect(service['listarAlertas'].mock.calls.length).toBe(llamadasAntes);
  });

  it('limpia selección y detalle cuando la evaluación deja de estar disponible', () => {
    fixture.componentRef.setInput('evaluaciones', component.evaluaciones);
    fixture.detectChanges();
    component.seleccionarEvaluacion(20);
    fixture.componentRef.setInput('evaluaciones', []);
    fixture.detectChanges();

    expect(component.evaluacionId).toBe(0);
    expect(component.alertas()).toEqual([]);
    expect(component.automonitoreos()).toEqual([]);
    expect(component.bloque6()).toBeNull();
  });

  it('lee el snapshot F70-F82 y persiste el seguimiento posterior por control', async () => {
    const control = { controlId: 31, tipo: 'PREVENTIVO' as const, descripcion: 'Control test', estadoMonitoreo: null, efectividadMonitoreo: null, evidencias: [] };
    service['obtenerBloque6'].mockReturnValue(of({
      senalesAlerta: [alertaActiva], estadoRiesgo: 'MITIGADO', controles: [control],
      observacionesArea: 'Area A', observacionesUgr: 'UGR A',
      puedeEditarObservacionesArea: true, puedeEditarObservacionesUgr: false
    }));
    component.seleccionarEvaluacion(20);
    expect(service['obtenerBloque6']).toHaveBeenCalledWith(20);
    expect(component.bloque6()?.controles).toHaveLength(1);
    expect(component.bloque6()?.puedeEditarObservacionesArea).toBe(true);
    expect(component.bloque6()?.puedeEditarObservacionesUgr).toBe(false);

    component.estadoMonitoreoDrafts[31] = 'SE_MANTIENE';
    component.efectividadMonitoreoDrafts[31] = 85;
    await component.guardarMonitoreoControl(control);
    expect(service['actualizarMonitoreoControl']).toHaveBeenCalledWith(31, {
      evaluacionId: 20, estadoMonitoreo: 'SE_MANTIENE', efectividadMonitoreo: 85
    });
    expect(service['obtenerProyeccionDinamicaEvaluacion']).toHaveBeenCalledWith(20);
  });

  it('muestra la observación sin permiso como solo lectura y comunica 403 por separado', async () => {
    component.seleccionarEvaluacion(20);
    component.observacionesUgr = 'intentado';
    await component.guardarObservacion('ugr');
    expect(service['actualizarObservacionUgr']).not.toHaveBeenCalled();
    expect(component.error()).toContain('No tiene permiso para editar Observaciones UGR');

    service['actualizarObservacionArea'].mockReturnValue(throwError(() => ({ status: 403 })));
    await component.guardarObservacion('area');
    expect(component.error()).toContain('No tiene permiso para editar Observaciones del Área');
  });

  it('sube y vincula la evidencia al control seleccionado antes de refrescar la proyección', () => {
    component.seleccionarEvaluacion(20);
    const control = { controlId: 31, tipo: 'PREVENTIVO' as const, descripcion: 'Control test', estadoMonitoreo: null, efectividadMonitoreo: null, evidencias: [] };
    const file = new File(['pdf'], 'control.pdf', { type: 'application/pdf' });
    component.cargarEvidencia(control, [file]);

    expect(service['cargarEvidencia']).toHaveBeenCalledWith(file);
    expect(service['vincularEvidencia']).toHaveBeenCalledWith({ evidenciaId: 44, tipoEntidad: 'control', entidadId: 31 });
    expect(service['obtenerProyeccionDinamicaEvaluacion']).toHaveBeenCalledWith(20);
  });

  it('reinicia listas de seguimiento al deseleccionar o pasar id 0', () => {
    component.seleccionarEvaluacion(20);
    expect(component.evaluacionId).toBe(20);

    component.seleccionarEvaluacion(0);
    expect(component.evaluacionId).toBe(0);
    expect(component.alertas()).toEqual([]);
    expect(component.automonitoreos()).toEqual([]);
    expect(component.error()).toBeNull();
    expect(component.mensaje()).toBeNull();
  });

  it('maneja error al listar señales de alerta', () => {
    service['listarAlertas'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Error al listar alertas' } })));
    component.seleccionarEvaluacion(20);
    expect(component.error()).toBe('Error al listar alertas');
    expect(component.cargando()).toBe(false);
  });

  it('maneja error al listar automonitoreo dentro de seguimiento', () => {
    service['listarAutomonitoreo'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Error al listar automonitoreo' } })));
    component.seleccionarEvaluacion(20);
    expect(component.error()).toBe('Error al listar automonitoreo');
    expect(component.cargando()).toBe(false);
  });

  it('registra una alerta válida y limpia campos', async () => {
    component.evaluacionId = 20;
    component.alertaCodigo = 'ALE-03';
    component.alertaIndicador = 'Umbral crítico alcanzado';
    component.alertaEstado = 'ACTIVO';
    await component.crearAlerta();

    expect(service['crearAlerta']).toHaveBeenCalledWith({
      aleEvaluacionId: 20,
      aleCodigo: 'ALE-03',
      aleIndicador: 'Umbral crítico alcanzado',
      aleEstado: 'ACTIVO'
    });
    expect(component.mensaje()).toBe('Señal de alerta registrada correctamente.');
    expect(component.alertaCodigo).toBe('');
    expect(component.alertaIndicador).toBe('');
  });

  it('valida campos obligatorios y longitudes máximas de alerta', () => {
    component.evaluacionId = 0;
    component.alertaCodigo = '';
    component.alertaIndicador = '';
    component.crearAlerta();
    expect(service['crearAlerta']).not.toHaveBeenCalled();
    expect(component.error()).toBe('Seleccione una evaluación y complete código e indicador de la alerta.');

    component.evaluacionId = 20;
    component.alertaCodigo = 'A'.repeat(51);
    component.alertaIndicador = 'Indicador';
    component.crearAlerta();
    expect(component.error()).toBe('El código de alerta no puede exceder 50 caracteres.');

    component.alertaCodigo = 'ALE-01';
    component.alertaIndicador = 'I'.repeat(2001);
    component.crearAlerta();
    expect(component.error()).toBe('El indicador debe contener entre 1 y 2000 caracteres.');
  });

  it('admite indicadores Unicode extensos de hasta 2000 caracteres y sincroniza el módulo sin F5 al crear o cambiar estado', async () => {
    const sync = TestBed.inject(MatricesRiesgosSyncService);
    const syncSpy = vi.spyOn(sync, 'notifyChange');
    const persistedSpy = vi.spyOn(component.persisted, 'emit');

    component.seleccionarEvaluacion(20);
    const prefijo = 'Señal institucional LA/FT: verificación, diseño y actualización.\n';
    const indicadorExtenso = prefijo + 'á'.repeat(2000 - prefijo.length);
    component.alertaCodigo = 'RO001-SA-001';
    component.alertaIndicador = indicadorExtenso;
    component.alertaEstado = 'ACTIVO';

    expect(component.alertaFormularioValido()).toBe(true);
    await component.crearAlerta();

    expect(service['crearAlerta']).toHaveBeenCalledWith({
      aleEvaluacionId: 20,
      aleCodigo: 'RO001-SA-001',
      aleIndicador: indicadorExtenso,
      aleEstado: 'ACTIVO'
    });
    expect(persistedSpy).toHaveBeenCalled();
    expect(syncSpy).toHaveBeenCalledWith('monitoreo', 20);

    syncSpy.mockClear();
    await component.cambiarEstado(alertaActiva);
    expect(syncSpy).toHaveBeenCalledWith('monitoreo', 20);
  });

  it('diferencia el guardado exitoso del automonitoreo de un fallo posterior en la consulta de seguimiento para evitar duplicados por reintento', async () => {
    component.seleccionarEvaluacion(20);
    service['listarAutomonitoreo'].mockReturnValueOnce(throwError(() => ({ status: 500, error: { mensaje: 'Error interno temporal' } })));
    component.monEstadoRiesgo = 'NUEVO';
    component.monEstadoControles = 'SE_MANTIENE';
    component.monResultado = 'Seguimiento institucional validado.';

    await component.registrarAutomonitoreo();

    expect(service['registrarAutomonitoreo']).toHaveBeenCalledTimes(1);
    expect(component.modalAutomonitoreoAbierto()).toBe(false);
    expect(component.mensaje()).toBe('Automonitoreo registrado correctamente.');
    expect(component.error()).toContain('No reintente el guardado para evitar duplicados');
  });

  it('permite editar señales de alerta y automonitoreos hasta 2000 caracteres Unicode y sincroniza sin F5', async () => {
    const sync = TestBed.inject(MatricesRiesgosSyncService);
    const syncSpy = vi.spyOn(sync, 'notifyChange');
    component.seleccionarEvaluacion(20);

    // Editar señal existente con 2,000 caracteres
    component.editarAlerta(alertaActiva);
    expect(component.modalAlertaAbierto()).toBe(true);
    expect(component.alertaEditandoId).toBe(9);
    const indicador2000 = 'Señal editada con ñ y tildes.\n' + 'á'.repeat(2000 - 30);
    component.alertaIndicador = indicador2000;
    await component.crearAlerta();
    expect(service['actualizarAlerta']).toHaveBeenCalledWith(9, {
      aleEvaluacionId: 20,
      aleCodigo: alertaActiva.aleCodigo,
      aleIndicador: indicador2000,
      aleEstado: 'ACTIVO'
    });
    expect(syncSpy).toHaveBeenCalledWith('monitoreo', 20);

    // Editar automonitoreo existente con 2,000 caracteres y rechazar 2,001
    syncSpy.mockClear();
    component.editarAutomonitoreo({
      monId: 6,
      monEvaluacionId: 20,
      monEstadoRiesgo: 'Nuevo',
      monEstadoContr: 'Requiere actualización',
      monResultado: 'Resultado inicial',
      monUsrId: 4,
      monFecha: '2026-12-30T02:38:32Z'
    });
    expect(component.modalAutomonitoreoAbierto()).toBe(true);
    expect(component.automonitoreoEditandoId).toBe(6);

    component.monResultado = 'R'.repeat(2001);
    expect(component.automonitoreoFormularioValido()).toBe(false);
    await component.registrarAutomonitoreo();
    expect(service['actualizarAutomonitoreo']).not.toHaveBeenCalled();

    const prefijoResultado = 'Resultado institucional actualizado con ñ y tildes.\n';
    const resultado2000 = prefijoResultado + 'ó'.repeat(2000 - prefijoResultado.length);
    component.monResultado = resultado2000;
    expect(component.automonitoreoFormularioValido()).toBe(true);
    await component.registrarAutomonitoreo();
    expect(service['actualizarAutomonitoreo']).toHaveBeenCalledWith(6, {
      monEvaluacionId: 20,
      monEstadoRiesgo: 'NUEVO',
      monEstadoContr: 'REQUIERE_ACTUALIZACIÓN',
      monResultado: resultado2000
    });
    expect(syncSpy).toHaveBeenCalledWith('monitoreo', 20);
  });

  it('permite inactivar y activar un automonitoreo con confirmación institucional y sincronización sin F5', async () => {
    const sync = TestBed.inject(MatricesRiesgosSyncService);
    const syncSpy = vi.spyOn(sync, 'notifyChange');
    const monActivo = {
      monId: 6, monEvaluacionId: 20, monEstadoRiesgo: 'Nuevo', monEstadoContr: 'Requiere actualización',
      monResultado: 'Seguimiento vigente', monUsrId: 4, monFecha: '2026-12-30T02:38:32Z', monActivo: true
    };
    const monInactivo = { ...monActivo, monActivo: false };
    service['listarAutomonitoreo'].mockReturnValueOnce(of([monActivo]));
    component.seleccionarEvaluacion(20);

    expect(component.etiquetaEstadoAdministrativoAutomonitoreo(monActivo)).toBe('Activo');
    await component.cambiarEstadoAutomonitoreo(monActivo);
    expect(service['cambiarEstadoAutomonitoreo']).toHaveBeenCalledWith(6, 20, false);
    expect(syncSpy).toHaveBeenCalledWith('monitoreo', 20);

    syncSpy.mockClear();
    component.automonitoreos.set([monInactivo]);
    expect(component.etiquetaEstadoAdministrativoAutomonitoreo(monInactivo)).toBe('Inactivo');
    await component.cambiarEstadoAutomonitoreo(monInactivo);
    expect(service['cambiarEstadoAutomonitoreo']).toHaveBeenCalledWith(6, 20, true);
    expect(syncSpy).toHaveBeenCalledWith('monitoreo', 20);
  });

  it('usa notificación institucional y no pinta un banner inline para errores operativos', async () => {
    component.evaluacionId = 0;
    await component.crearAlerta();
    fixture.detectChanges();

    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      title: 'No se pudo completar la operación',
      icon: 'error',
      confirmIcon: 'cancel'
    }));
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')).toBeNull();
  });

  it('alterna el estado de una alerta activa e inactiva', async () => {
    component.seleccionarEvaluacion(20);

    await component.cambiarEstado(alertaActiva);
    expect(service['cambiarEstadoAlerta']).toHaveBeenCalledWith(9, 'INACTIVO');
    expect(component.mensaje()).toBe('Alerta inactivada correctamente.');

    await component.cambiarEstado(alertaInactiva);
    expect(service['cambiarEstadoAlerta']).toHaveBeenCalledWith(10, 'ACTIVO');
    expect(component.mensaje()).toBe('Alerta activada correctamente.');
  });

  it('maneja error al cambiar estado de una alerta', async () => {
    component.seleccionarEvaluacion(20);
    service['cambiarEstadoAlerta'].mockReturnValue(throwError(() => ({ message: 'Fallo al cambiar estado' })));
    await component.cambiarEstado(alertaActiva);
    expect(component.error()).toBe('Fallo al cambiar estado');
    expect(component.guardando()).toBe(false);
  });

  it('registra automonitoreo completo y valida campos requeridos', async () => {
    component.evaluacionId = 0;
    component.monEstadoRiesgo = '';
    component.monEstadoControles = '';
    component.monResultado = '';
    await component.registrarAutomonitoreo();
    expect(service['registrarAutomonitoreo']).not.toHaveBeenCalled();
    expect(component.error()).toBe('Seleccione una evaluación y complete todos los campos del automonitoreo.');

    component.evaluacionId = 20;
    component.monEstadoRiesgo = 'CONTROLADO';
    component.monEstadoControles = 'EFECTIVO';
    component.monResultado = 'Seguimiento mensual completado sin incidencias';
    await component.registrarAutomonitoreo();

    expect(service['registrarAutomonitoreo']).toHaveBeenCalledWith({
      monEvaluacionId: 20,
      monEstadoRiesgo: 'CONTROLADO',
      monEstadoContr: 'EFECTIVO',
      monResultado: 'Seguimiento mensual completado sin incidencias'
    });
    expect(component.mensaje()).toBe('Automonitoreo registrado correctamente.');
    expect(component.monEstadoRiesgo).toBe('');
    expect(component.monEstadoControles).toBe('');
    expect(component.monResultado).toBe('');
  });

  it('maneja error al registrar automonitoreo', async () => {
    service['registrarAutomonitoreo'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Error base de datos' } })));
    component.evaluacionId = 20;
    component.monEstadoRiesgo = 'RIESGO';
    component.monEstadoControles = 'CONTROLES';
    component.monResultado = 'RESULTADO';
    await component.registrarAutomonitoreo();
    expect(component.error()).toBe('Error base de datos');
    expect(component.guardando()).toBe(false);
  });

  it('no registra una alerta cuando el usuario rechaza la confirmación', async () => {
    confirmation.confirm.mockResolvedValue(false);
    component.evaluacionId = 20;
    component.alertaCodigo = 'ALE-NO-GUARDAR';
    component.alertaIndicador = 'Indicador no persistente';

    await component.crearAlerta();

    expect(confirmation.confirm).toHaveBeenCalled();
    expect(service['crearAlerta']).not.toHaveBeenCalled();
  });

  it('mantiene las altas de alerta y automonitoreo fuera del flujo inline', () => {
    component.seleccionarEvaluacion(20);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelector('#alerta-codigo')).toBeNull();
    expect(root.querySelector('#mon-resultado')).toBeNull();

    component.nuevoAlerta();
    fixture.detectChanges();
    expect(root.querySelector('dialog[aria-labelledby="titulo-modal-alerta"] .modal-size-lg')).not.toBeNull();
    expect(root.querySelector('#alerta-codigo')).not.toBeNull();
    expect(root.querySelector('#alerta-estado')).not.toBeNull();
    expect(root.querySelector('#alerta-indicador')).not.toBeNull();
    component.cerrarModalAlertaForzado();
    component.nuevoAutomonitoreo();
    fixture.detectChanges();
    expect(root.querySelector('dialog[aria-labelledby="titulo-modal-automonitoreo"] .modal-size-lg')).not.toBeNull();
    expect(root.querySelector('#mon-estado-riesgo')).not.toBeNull();
    expect(root.querySelector('#mon-estado-controles')).not.toBeNull();
    expect(root.querySelector('#mon-resultado')).not.toBeNull();
  });

  it('renderiza tarjetas de resumen KPI y secciones de alerta/automonitoreo en el DOM', async () => {
    component.seleccionarEvaluacion(20);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Riesgos activos');
    expect(element.textContent).toContain('ALE-01');
    expect(element.textContent).toContain('Indicador UAT');
    expect(element.textContent).toContain('Sin novedad');

    const listaAlertas = element.querySelector('[aria-label="Lista de señales de alerta"]') as HTMLElement;
    const listaAutomonitoreos = element.querySelector('[aria-label="Lista de automonitoreos"]') as HTMLElement;
    expect(listaAlertas.className).toContain('h-[22rem]');
    expect(listaAlertas.className).toContain('overflow-y-scroll');
    expect(listaAutomonitoreos.className).toContain('h-[22rem]');
    expect(listaAutomonitoreos.className).toContain('overflow-y-scroll');

    const botonesAccionAlerta = element.querySelectorAll('section[aria-labelledby="titulo-alertas"] article button');
    expect(botonesAccionAlerta.length).toBeGreaterThanOrEqual(1);
    await component.cambiarEstado(alertaActiva);
    expect(service['cambiarEstadoAlerta']).toHaveBeenCalled();
  });

  it('renderiza aviso cuando no hay evaluación seleccionada', () => {
    component.seleccionarEvaluacion(0);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Seleccione una evaluación para consultar y registrar seguimiento operativo.');
  });

  it('normaliza estadoMonitoreo en mayúsculas/etiqueta al cargar bloque 6 y expone ver/descargar evidencia', () => {
    service['obtenerBloque6'].mockReturnValueOnce(of({
      senalesAlerta: [],
      estadoRiesgo: 'Nuevo',
      observacionesArea: null,
      observacionesUgr: null,
      puedeEditarObservacionesArea: true,
      puedeEditarObservacionesUgr: false,
      controles: [{
        controlId: 17,
        tipo: 'DETECTIVO',
        descripcion: 'Control de prueba',
        estadoMonitoreo: 'REQUIERE ACTUALIZACIÓN',
        efectividadMonitoreo: 30,
        evidencias: [{ id: 501, nombreArchivo: 'Matriz_Riesgos (19).pdf', fechaCreacion: '2026-12-28T10:00:00Z' }]
      }]
    }));

    const expectedOption = component.estadosControl.find(opt =>
      opt.label.toLowerCase().includes('actualiz') || opt.value.toLowerCase().includes('actualiz')
    );
    component.seleccionarEvaluacion(20);
    fixture.detectChanges();

    if (expectedOption) {
      expect(component.estadoMonitoreoDrafts[17]).toBe(expectedOption.value);
    }
    expect(component.efectividadMonitoreoDrafts[17]).toBe(30);

    const openSpy = vi.spyOn(window, 'open').mockReturnValue(null);
    const createUrlSpy = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:test-p14');
    const revokeUrlSpy = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);

    component.verEvidencia(501, 'Matriz_Riesgos (19).pdf');
    expect(service['descargarEvidencia']).toHaveBeenCalledWith(501, true);
    expect(component.modalVistaPreviaAbierto()).toBe(true);
    expect(component.vistaPreviaTipo()).toBe('pdf');
    expect(component.vistaPreviaSafeUrl()).toBeTruthy();
    expect(openSpy).not.toHaveBeenCalled();

    component.cerrarVistaPreviaEvidencia();
    expect(component.modalVistaPreviaAbierto()).toBe(false);
    expect(revokeUrlSpy).toHaveBeenCalledWith('blob:test-p14');

    component.descargarEvidencia(501, 'Matriz_Riesgos (19).pdf');
    expect(service['descargarEvidencia']).toHaveBeenCalledWith(501, false);

    openSpy.mockRestore();
    createUrlSpy.mockRestore();
    revokeUrlSpy.mockRestore();
  });

  it('sincroniza Bloque 6 automáticamente al recibir cambios desde Controles o Mitigación sin F5', () => {
    const sync = TestBed.inject(MatricesRiesgosSyncService);
    component.seleccionarEvaluacion(20);
    service['obtenerBloque6'].mockClear();

    sync.notifyChange('controles', 20);
    expect(service['obtenerBloque6']).toHaveBeenCalledWith(20);
  });

  it('no muestra error contradictorio si la evidencia se cargó y vinculó pero falla el refresco secundario de proyección', () => {
    service['obtenerProyeccionDinamicaEvaluacion'].mockReturnValue(throwError(() => new Error('timeout secundario')));
    component.seleccionarEvaluacion(20);
    notification.notify.mockClear();

    const control = {
      controlId: 18,
      tipo: 'DETECTIVO' as const,
      descripcion: 'Control 18',
      estadoMonitoreo: 'EN_PROCESO',
      efectividadMonitoreo: 30,
      evidencias: []
    };
    const file = new File(['%PDF-1.4'], 'evidencia-test.pdf', { type: 'application/pdf' });
    component.cargarEvidencia(control, [file]);

    expect(service['cargarEvidencia']).toHaveBeenCalled();
    expect(service['vincularEvidencia']).toHaveBeenCalledWith({
      evidenciaId: 44,
      tipoEntidad: 'control',
      entidadId: 18
    });
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      icon: 'success',
      title: 'Operación completada'
    }));
    expect(notification.notify).not.toHaveBeenCalledWith(expect.objectContaining({ icon: 'error' }));
  });

  it('formatea Efectividad Total Ponderada (0.9 -> 90 %) consistentemente en vista consulta sin alterar el cálculo', () => {
    const detailFixture = TestBed.createComponent(EvaluacionDetalleDinamicoComponent);
    detailFixture.componentRef.setInput('proyeccion', {
      evaluationId: 119,
      versionId: 2,
      familyName: 'MP01',
      versionNumber: 2,
      versionState: 'PUBLISHED',
      registradorNombre: 'Usuario Prueba',
      totalSecciones: 1,
      totalCampos: 1,
      totalCamposVisibles: 1,
      secciones: [],
      resumenCalculosPersistidos: {
        efectividad_total_ponderada: 0.9,
        valor_riesgo_residual: 1
      },
      controles: []
    });
    detailFixture.detectChanges();
    const entries = detailFixture.componentInstance.calculosPersistidosEntradas();
    const etp = entries.find(e => e.clave === 'efectividad_total_ponderada');
    const vrr = entries.find(e => e.clave === 'valor_riesgo_residual');
    expect(etp?.valor).toBe('90%');
    expect(vrr?.valor).toBe('1');
  });

  it('respeta dinámicamente 1, 2, 3 y 4 columnas por sección y spans en vista detalle/consolidado', () => {
    const detailFixture = TestBed.createComponent(EvaluacionDetalleDinamicoComponent);
    const comp = detailFixture.componentInstance;
    expect(comp.clasesGridSeccion(1)).toBe('grid grid-cols-1 gap-3');
    expect(comp.clasesGridSeccion(2)).toBe('grid grid-cols-1 gap-3 md:grid-cols-2');
    expect(comp.clasesGridSeccion(3)).toBe('grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3');
    expect(comp.clasesGridSeccion(4)).toBe('grid grid-cols-1 gap-3 md:grid-cols-2 xl:grid-cols-4');
    expect(comp.clasesSpanCampo(2, 3)).toBe('md:col-span-2');
    expect(comp.clasesSpanCampo(3, 3)).toBe('md:col-span-2 lg:col-span-3');
    expect(comp.clasesSpanCampo(4, 4)).toBe('md:col-span-2 xl:col-span-4');
    expect(comp.clasesSpanCampo(4, 1)).toBe('');
  });

  it('normaliza 0.29999999999999993->0.3, 0.4999999999999999->0.5, fechas ISO y evita numeración duplicada en planes en vista detalle', () => {
    const detailFixture = TestBed.createComponent(EvaluacionDetalleDinamicoComponent);
    detailFixture.componentRef.setInput('proyeccion', {
      evaluationId: 119, versionId: 2, familyName: 'MP01', versionNumber: 2, versionState: 'PUBLISHED',
      registradorNombre: 'Usuario', totalSecciones: 1, totalCampos: 3, totalCamposVisibles: 3,
      secciones: [{
        seccionId: 's4', orden: 4, titulo: 'Tratamiento', descripcion: null, columnasPorFila: 3,
        campos: [
          {
            campoId: 'plan', clave: 'plan_mitigacion', etiqueta: 'Plan', campoCanonicoId: 40, tipo: 'mitigacion-vinculada',
            orden: 1, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'COLLECTION',
            origen: 'MITIGATION_PLAN', valor: [{ planOrdinalIndex: 1, value: '1. Acción inicial', state: 'VALUE' }],
            valorVisible: null, estado: 'VALUE', catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
          },
          {
            campoId: 'ini', clave: 'fecha_inicio', etiqueta: 'Inicio', campoCanonicoId: 46, tipo: 'mitigacion-vinculada',
            orden: 2, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'COLLECTION',
            origen: 'MITIGATION_PLAN', valor: [{ planOrdinalIndex: 1, value: '2026-12-28T00:00:00', state: 'VALUE' }],
            valorVisible: null, estado: 'VALUE', catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
          },
          {
            campoId: 'act', clave: 'actividades_descripcion', etiqueta: 'Actividades', campoCanonicoId: 42, tipo: 'mitigacion-vinculada',
            orden: 3, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'COLLECTION',
            origen: 'ACTIVITY', valor: null, valorVisible: null, estado: 'LEGIT_BLANK',
            catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
          }
        ]
      }],
      resumenCalculosPersistidos: {
        aux_03: 0.29999999999999993,
        aux_05: 0.4999999999999999,
        aux_zero: 0,
        aux_neg: -0.29999999999999993
      },
      controles: []
    });
    detailFixture.detectChanges();
    const comp = detailFixture.componentInstance;
    const sec = detailFixture.componentInstance.proyeccion()!.secciones[0];
    expect(comp.listaDeElementos(sec.campos[0])).toEqual(['Plan 1: 1. Acción inicial']);
    expect(comp.listaDeElementos(sec.campos[1])).toEqual(['Plan 1: 28/12/2026']);
    expect(comp.etiquetaEstadoCampo(sec.campos[2])).toBe('Sin actividades registradas');
    const calc = comp.calculosPersistidosEntradas();
    expect(calc.find(c => c.clave === 'aux_03')?.valor).toBe('0.3');
    expect(calc.find(c => c.clave === 'aux_05')?.valor).toBe('0.5');
    expect(calc.find(c => c.clave === 'aux_zero')?.valor).toBe('0');
    expect(calc.find(c => c.clave === 'aux_neg')?.valor).toBe('-0.3');
  });

  it('muestra "Sin actividades registradas" en VER evaluación cuando campo 42 está en LEGIT_BLANK incluso si valor trae saltos de línea vacíos y conserva 0 en cantidad', () => {
    const detailFixture = TestBed.createComponent(EvaluacionDetalleDinamicoComponent);
    detailFixture.componentRef.setInput('proyeccion', {
      evaluationId: 119, versionId: 2, familyName: 'MP01', versionNumber: 2, versionState: 'PUBLISHED',
      registradorNombre: 'Usuario', totalSecciones: 1, totalCampos: 2, totalCamposVisibles: 2,
      secciones: [{
        seccionId: 's4', orden: 4, titulo: 'Tratamiento', descripcion: null, columnasPorFila: 3,
        campos: [
          {
            campoId: 'act', clave: 'actividades_descripcion', etiqueta: 'Actividades', campoCanonicoId: 42, tipo: 'mitigacion-vinculada',
            orden: 1, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'COLLECTION',
            origen: 'ACTIVITY', valor: '\r\n\r\n', valorVisible: null, estado: 'LEGIT_BLANK',
            catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
          },
          {
            campoId: 'cant_act', clave: 'cantidad_actividades', etiqueta: 'Cantidad de Actividades', campoCanonicoId: 43, tipo: 'mitigacion-vinculada',
            orden: 2, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'SCALAR',
            origen: 'ACTIVITY', valor: 0, valorVisible: null, estado: 'VALUE',
            catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
          }
        ]
      }],
      resumenCalculosPersistidos: {},
      controles: []
    });
    detailFixture.detectChanges();
    const el: HTMLElement = detailFixture.nativeElement;
    const actField = el.querySelector('[data-dynamic-field="actividades_descripcion"] dd');
    const countField = el.querySelector('[data-dynamic-field="cantidad_actividades"] dd');
    expect(actField?.textContent?.trim()).toBe('Sin actividades registradas');
    expect(countField?.textContent?.trim()).toBe('0');
  });

  it('preserva saltos de línea en Observaciones del Área/UGR sin alterar cadenas literales ni insertar separadores artificiales en VER evaluación', () => {
    const detailFixture = TestBed.createComponent(EvaluacionDetalleDinamicoComponent);
    const multiline = '1. Primera observación\n2. Segunda observación';
    const literalSinSeparador = 'Texto literal2. Sin separador';
    detailFixture.componentRef.setInput('proyeccion', {
      evaluationId: 7152, versionId: 5, familyName: 'FAM_OBS', versionNumber: 1, versionState: 'PUBLISHED',
      registradorNombre: 'Usuario', totalSecciones: 1, totalCampos: 2, totalCamposVisibles: 2,
      secciones: [{
        seccionId: 's6', orden: 6, titulo: 'Señales de alerta y automonitoreo', descripcion: null, columnasPorFila: 2,
        campos: [
          {
            campoId: 'obs_area', clave: 'observaciones_area', etiqueta: 'Observaciones del Área', campoCanonicoId: 81, tipo: 'texto-largo',
            orden: 1, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'SCALAR',
            origen: 'MONITORING', valor: multiline, valorVisible: multiline, estado: 'VALUE',
            catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
          },
          {
            campoId: 'obs_ugr', clave: 'observaciones_ugr', etiqueta: 'Observaciones UGR', campoCanonicoId: 82, tipo: 'texto-largo',
            orden: 2, requerido: false, esCalculado: false, soloLectura: true, visible: true, cardinalidad: 'SCALAR',
            origen: 'MONITORING', valor: literalSinSeparador, valorVisible: literalSinSeparador, estado: 'VALUE',
            catalogoCodigo: null, catalogoRevisionId: null, catalogoNombre: null
          }
        ]
      }],
      resumenCalculosPersistidos: {},
      controles: []
    });
    detailFixture.detectChanges();
    const el: HTMLElement = detailFixture.nativeElement;
    const areaField = el.querySelector('[data-dynamic-field="observaciones_area"] dd');
    const ugrField = el.querySelector('[data-dynamic-field="observaciones_ugr"] dd');
    expect(areaField?.textContent?.trim()).toBe(multiline);
    expect(ugrField?.textContent?.trim()).toBe(literalSinSeparador);
    expect(areaField?.classList.contains('whitespace-pre-wrap')).toBe(true);
  });
});
