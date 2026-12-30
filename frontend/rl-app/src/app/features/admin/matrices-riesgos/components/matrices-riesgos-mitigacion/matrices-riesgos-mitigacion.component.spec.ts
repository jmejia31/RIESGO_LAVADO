import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { ControlRiesgoDto } from '../../models/matrices-riesgos-fase11.models';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { MatricesRiesgosMitigacionComponent } from './matrices-riesgos-mitigacion.component';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosMitigacionComponent', () => {
  let fixture: ComponentFixture<MatricesRiesgosMitigacionComponent>;
  let component: MatricesRiesgosMitigacionComponent;
  let service: Record<string, ReturnType<typeof vi.fn>>;
  let confirmation: { confirm: ReturnType<typeof vi.fn> };
  let notification: { notify: ReturnType<typeof vi.fn> };

  const control = {
    conId: 3,
    conEvaluacionId: 20,
    conTipo: 'PREVENTIVO',
    conDescripcion: 'Control UAT',
    conAutomatizacion: 'MANUAL',
    conEstado: 'ACTIVO'
  } as const;

  const plan = {
    plaId: 4,
    plaEvaluacionId: 20,
    plaDescripcion: 'Plan UAT',
    plaAvance: 10,
    plaPresupuesto: 100,
    plaFechaInicio: '2026-08-07T00:00:00Z',
    plaFechaFin: '2026-08-08T00:00:00Z',
    plaEstado: 'PENDIENTE',
    plaMonitoreoSeguimiento: 'Seguimiento mensual',
    plaResponsables: 'Unidad responsable',
    plaRecursos: 'Equipo especializado'
  };

  const actividad = {
    actId: 5,
    actPlanId: 4,
    actDescripcion: 'Actividad UAT',
    actResponsable: 'Responsable',
    actAvance: 0,
    actFechaInicio: '2026-08-07T00:00:00Z',
    actFechaFin: '2026-08-08T00:00:00Z',
    actEstado: 'PENDIENTE'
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
      listarControles: vi.fn().mockReturnValue(of([control])),
      listarPlanes: vi.fn().mockReturnValue(of([plan])),
      crearControl: vi.fn().mockReturnValue(of(3)),
      actualizarControl: vi.fn().mockReturnValue(of({ success: true })),
      listarEvaluacionesControl: vi.fn().mockReturnValue(of([{ ecoId: 1, ecoControlId: 3, ecoEfectividad: 80, ecoComentario: 'OK' }])),
      evaluarControl: vi.fn().mockReturnValue(of(1)),
      crearPlan: vi.fn().mockReturnValue(of(4)),
      actualizarPlan: vi.fn().mockReturnValue(of({ success: true })),
      listarActividades: vi.fn().mockReturnValue(of([actividad])),
      crearActividad: vi.fn().mockReturnValue(of(5)),
      actualizarActividad: vi.fn().mockReturnValue(of({ success: true }))
    };
    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosMitigacionComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: service },
        { provide: InstitutionalConfirmationService, useValue: confirmation },
        { provide: InstitutionalNotificationService, useValue: notification }
      ]
    }).compileComponents();
    fixture = TestBed.createComponent(MatricesRiesgosMitigacionComponent);
    component = fixture.componentInstance;
    component.evaluaciones = [{
      evaId: 20,
      evaRiesgoId: 7,
      evaVersionId: 10,
      evaEstado: 'BORRADOR',
      evaDataJson: '{}',
      evaDataCalcJson: '{}',
      evaVri: 7,
      evaVrr: 4,
      evaFechaEval: '2026-08-07',
      evaUsrEval: 1,
      evaVersionRow: 1,
      evaActivo: true
    }];
    fixture.detectChanges();
  });

  it('carga controles y planes al seleccionar una evaluación', () => {
    component.seleccionarEvaluacion(20);
    expect(service['listarControles']).toHaveBeenCalledWith(20);
    expect(service['listarPlanes']).toHaveBeenCalledWith(20);
    expect(component.controles()).toHaveLength(1);
    expect(component.planes()).toHaveLength(1);
    expect(component.cargando()).toBe(false);
  });

  it('reinicia listas y selección cuando se deselecciona o pasa id 0', () => {
    component.seleccionarEvaluacion(20);
    expect(component.evaluacionId).toBe(20);

    component.seleccionarEvaluacion(0);
    expect(component.evaluacionId).toBe(0);
    expect(component.controles()).toEqual([]);
    expect(component.planes()).toEqual([]);
    expect(component.evaluacionesControl()).toEqual([]);
    expect(component.actividades()).toEqual([]);
    expect(component.controlSeleccionadoId).toBe(0);
    expect(component.planSeleccionadoId).toBe(0);
  });

  it('muestra etiquetas amigables del estado de evaluación en el selector', () => {
    expect(component.opcionesEvaluacion[0].label).toBe('Evaluación ID: 20 · Riesgo ID: 7 · Borrador');
    expect(component.etiquetaEstadoEvaluacion('EN_REVISION')).toBe('En revisión');
    expect(component.etiquetaEstadoEvaluacion('CODIGO_INTERNO')).toBe('Estado no disponible');
    component.catalogoEstadosEvaluacion.set([]);
    expect(component.etiquetaEstadoEvaluacion('BORRADOR')).toBe('Borrador');
  });

  it('presenta etiquetas visibles y porcentajes sin inventar valores', () => {
    expect(component.etiquetaTipoControl('PREVENTIVO')).toBe('Preventivo');
    expect(component.etiquetaAutomatizacion('MANUAL')).toBe('Manual');
    expect(component.etiquetaEstado('EN_PROCESO')).toBe('En proceso');
    expect(component.porcentajeVisible(4, 'Sin registro')).toBe('4%');
    expect(component.porcentajeVisible(0, 'Sin registro')).toBe('0%');
    expect(component.porcentajeVisible(null, 'Sin registro')).toBe('Sin registro');
    expect(component.porcentajeVisible(Number.NaN, 'Sin registro')).toBe('Dato no disponible');
  });

  it('descarta la respuesta tardía de controles de una evaluación anterior', () => {
    const previous = new Subject<ControlRiesgoDto[]>();
    const current = new Subject<ControlRiesgoDto[]>();
    service['listarControles'].mockReturnValueOnce(previous).mockReturnValueOnce(current);

    component.seleccionarEvaluacion(20);
    component.seleccionarEvaluacion(21);
    previous.next([{ ...control, conId: 90, conEvaluacionId: 20 }]);
    current.next([{ ...control, conId: 91, conEvaluacionId: 21 }]);

    expect(component.controles().map(item => item.conId)).toEqual([91]);
    expect(service['listarPlanes']).toHaveBeenLastCalledWith(21);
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
      estado: 'BORRADOR',
      fechaEval: '2026-08-07'
    }]);
    fixture.detectChanges();

    expect(component.opcionesEvaluacion).toHaveLength(1);
    expect(component.opcionesEvaluacion[0].value).toBe(201);
    expect(component.opcionesEvaluacion[0].searchText).toContain('RIE-207');
  });

  it('conserva la selección cuando una actualización todavía incluye la evaluación elegida', () => {
    component.seleccionarEvaluacion(20);
    const llamadasAntes = service['listarControles'].mock.calls.length;
    fixture.componentRef.setInput('evaluaciones', [{
      evaId: 20,
      evaRiesgoId: 7,
      riesgoCodigo: 'RIE-007',
      riesgoNombre: 'Riesgo actualizado',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'BORRADOR',
      fechaEval: '2026-08-07'
    }]);
    fixture.detectChanges();

    expect(component.evaluacionId).toBe(20);
    expect(service['listarControles'].mock.calls.length).toBe(llamadasAntes);
  });

  it('limpia selección y detalles cuando la evaluación deja de estar disponible', () => {
    fixture.componentRef.setInput('evaluaciones', component.evaluaciones);
    fixture.detectChanges();
    component.seleccionarEvaluacion(20);
    fixture.componentRef.setInput('evaluaciones', []);
    fixture.detectChanges();

    expect(component.evaluacionId).toBe(0);
    expect(component.controles()).toEqual([]);
    expect(component.planes()).toEqual([]);
  });

  it('maneja error al listar controles y actualiza estado', () => {
    service['listarControles'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Error controles' } })));
    component.seleccionarEvaluacion(20);
    expect(component.error()).toBe('Error controles');
    expect(component.cargando()).toBe(false);
  });

  it('maneja error al listar planes dentro del flujo de mitigación', () => {
    service['listarPlanes'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Error planes' } })));
    component.seleccionarEvaluacion(20);
    expect(component.error()).toBe('Error planes');
    expect(component.cargando()).toBe(false);
  });

  it('renderiza estados de control y plan como selectores controlados, no como texto libre', () => {
    component.seleccionarEvaluacion(20);
    component.nuevoControl();
    component.nuevoPlan();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const controlEstado = element.querySelector('#control-estado') as HTMLSelectElement | null;
    const planEstado = element.querySelector('#plan-estado') as HTMLSelectElement | null;

    expect(controlEstado?.tagName).toBe('SELECT');
    expect([...controlEstado!.options].map(option => option.value)).toEqual(['ACTIVO', 'INACTIVO']);
    expect(planEstado?.tagName).toBe('SELECT');
    expect([...planEstado!.options].map(option => option.value)).toEqual(['PENDIENTE', 'EN_PROCESO', 'CERRADO', 'VENCIDO', 'INACTIVO']);
    expect(component.planEstado).toBe('PENDIENTE');
  });

  it('distingue Nuevo de Guardar/Actualizar y usa botones de creación con formato estándar visible', () => {
    component.seleccionarEvaluacion(20);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelector('[data-ui-action="new-control"]')?.getAttribute('aria-label')).toBe('Nuevo control');
    expect(root.querySelector('[data-ui-action="new-plan"]')?.getAttribute('aria-label')).toBe('Nuevo plan de mitigación');
    expect(root.querySelector('[data-ui-action="save-control"]')).toBeNull();
    expect(root.querySelector('[data-ui-action="save-plan"]')).toBeNull();

    component.nuevoControl();
    fixture.detectChanges();
    expect(root.querySelector('[data-ui-action="save-control"]')?.getAttribute('aria-label')).toBe('Guardar nuevo control');
    component.cerrarModalControlForzado();
    fixture.detectChanges();

    const editarControl = root.querySelector('button[aria-label="Editar y evaluar control"]') as HTMLButtonElement;
    editarControl.click();
    fixture.detectChanges();
    expect(root.querySelector('[data-ui-action="save-control"]')?.getAttribute('aria-label')).toBe('Actualizar control');
    component.cerrarModalControlForzado();
    fixture.detectChanges();

    const editarPlan = root.querySelector('button[aria-label="Editar plan y actividades"]') as HTMLButtonElement;
    editarPlan.click();
    fixture.detectChanges();
    expect(root.querySelector('[data-ui-action="save-plan"]')?.getAttribute('aria-label')).toBe('Actualizar plan');
    expect(root.querySelector('[data-ui-action="new-control"]')?.className).toContain('bg-ihss-50');
    expect(root.querySelector('[data-ui-action="new-plan"]')?.className).toContain('bg-ihss-50');
  });

  it('crea un control válido y resetea el formulario', async () => {
    component.seleccionarEvaluacion(20);
    component.controlTipo = 'DETECTIVO';
    component.controlAutomatizacion = 'AUTOMATICO';
    component.controlEstado = 'ACTIVO';
    component.controlDescripcion = 'Control detectivo automático';
    await component.guardarControl();

    expect(service['crearControl']).toHaveBeenCalledWith({
      conEvaluacionId: 20,
      conTipo: 'DETECTIVO',
      conDescripcion: 'Control detectivo automático',
      conAutomatizacion: 'AUTOMATICO',
      conEstado: 'ACTIVO',
      conEstadoMonitoreo: null,
      conEfectividadMonitoreo: null
    });
    expect(component.mensaje()).toBe('Control creado correctamente.');
    expect(component.controlEditandoId).toBe(0);
  });

  it('actualiza un control existente', async () => {
    component.seleccionarEvaluacion(20);
    component.editarControl(control);
    expect(component.controlEditandoId).toBe(3);
    expect(component.controlDescripcion).toBe('Control UAT');

    component.controlDescripcion = 'Control modificado';
    component.controlEstado = '';
    await component.guardarControl();

    expect(service['actualizarControl']).toHaveBeenCalledWith(3, expect.objectContaining({
      conDescripcion: 'Control modificado',
      conEstado: 'ACTIVO'
    }));
    expect(component.mensaje()).toBe('Control actualizado correctamente.');
  });

  it('valida datos obligatorios antes de guardar control', () => {
    component.evaluacionId = 0;
    component.controlDescripcion = '   ';
    component.guardarControl();
    expect(service['crearControl']).not.toHaveBeenCalled();
    expect(component.error()).toBe('Seleccione una evaluación y describa el control.');
  });

  it('usa notificación institucional y no pinta un banner inline para validaciones operativas', async () => {
    component.evaluacionId = 0;
    await component.guardarControl();
    fixture.detectChanges();

    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      title: 'No se pudo completar la operación',
      icon: 'error',
      confirmIcon: 'cancel'
    }));
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')).toBeNull();
  });

  it('registra efectividad de control con comentario obligatorio y rango de 0 a 100', async () => {
    component.seleccionarEvaluacion(20);
    component.controlSeleccionadoId = 3;
    component.efectividad = -1;
    await component.evaluarControl();
    expect(service['evaluarControl']).not.toHaveBeenCalled();
    expect(component.error()).toContain('efectividad entre 0 y 100');

    component.efectividad = 90;
    component.comentarioEfectividad = '';
    await component.evaluarControl();
    expect(service['evaluarControl']).not.toHaveBeenCalled();
    expect(component.error()).toBe('Registre el comentario de la efectividad antes de guardar.');

    component.comentarioEfectividad = 'Prueba satisfactoria';
    await component.evaluarControl();
    expect(service['evaluarControl']).toHaveBeenCalledWith(3, {
      ecoEfectividad: 90,
      ecoComentario: 'Prueba satisfactoria'
    });
    expect(component.mensaje()).toBe('Efectividad del control registrada correctamente.');
  });

  it('maneja error al listar evaluaciones de efectividad de un control', () => {
    service['listarEvaluacionesControl'].mockReturnValue(throwError(() => ({ message: 'Fallo red efectividad' })));
    component.cargarEvaluacionesControl(3);
    expect(component.error()).toBe('Fallo red efectividad');
  });

  it('crea un plan de mitigación validando avance, presupuesto y fechas', async () => {
    component.seleccionarEvaluacion(20);
    component.planDescripcion = 'Plan de acción 2026';
    component.planAvance = 25;
    component.planPresupuesto = 5000;
    component.planFechaInicio = '2026-08-01';
    component.planFechaFin = '2026-08-15';
    component.planEstado = 'EN_PROCESO';
    component.planMonitoreoSeguimiento = 'Seguimiento mensual';
    component.planResponsables = 'Unidad responsable';
    component.planRecursos = 'Equipo especializado';
    await component.guardarPlan();

    expect(service['crearPlan']).toHaveBeenCalledWith({
      plaEvaluacionId: 20,
      plaDescripcion: 'Plan de acción 2026',
      plaAvance: 25,
      plaPresupuesto: 5000,
      plaFechaInicio: '2026-08-01T00:00:00.000Z',
      plaFechaFin: '2026-08-15T00:00:00.000Z',
      plaEstado: 'EN_PROCESO',
      plaMonitoreoSeguimiento: 'Seguimiento mensual',
      plaResponsables: 'Unidad responsable',
      plaRecursos: 'Equipo especializado'
    });
    expect(component.mensaje()).toBe('Plan creado correctamente.');
  });

  it('mantiene bloqueado el guardado del plan hasta completar todos sus campos obligatorios', () => {
    component.seleccionarEvaluacion(20);
    component.nuevoPlan();
    fixture.detectChanges();

    const guardar = fixture.nativeElement.querySelector('[data-ui-action="save-plan"]') as HTMLButtonElement;
    expect(guardar.disabled).toBe(true);

    component.planDescripcion = 'Plan de acción 2026';
    component.planAvance = 0;
    component.planPresupuesto = 0;
    component.planFechaInicio = '2026-08-01';
    component.planFechaFin = '2026-08-15';
    component.planEstado = 'PENDIENTE';
    component.planMonitoreoSeguimiento = 'Seguimiento mensual';
    component.planResponsables = 'Unidad responsable';
    component.planRecursos = 'Equipo institucional';
    fixture.detectChanges();

    expect(component.planFormularioValido()).toBe(true);
  });

  it('actualiza un plan de mitigación existente', async () => {
    component.seleccionarEvaluacion(20);
    component.editarPlan(plan);
    expect(component.planEditandoId).toBe(4);
    expect(component.planDescripcion).toBe('Plan UAT');
    expect(component.planMonitoreoSeguimiento).toBe('Seguimiento mensual');
    expect(component.planResponsables).toBe('Unidad responsable');
    expect(component.planRecursos).toBe('Equipo especializado');

    component.planDescripcion = 'Plan corregido';
    component.planMonitoreoSeguimiento = 'Seguimiento quincenal';
    component.planResponsables = 'Gerencia Operativa';
    component.planRecursos = 'Equipo actualizado';
    await component.guardarPlan();

    expect(service['actualizarPlan']).toHaveBeenCalledWith(4, expect.objectContaining({
      plaDescripcion: 'Plan corregido',
      plaMonitoreoSeguimiento: 'Seguimiento quincenal',
      plaResponsables: 'Gerencia Operativa',
      plaRecursos: 'Equipo actualizado'
    }));
    expect(component.mensaje()).toBe('Plan actualizado correctamente.');
  });

  it('conserva el plan seleccionado y sus actividades al cerrar un plan existente', async () => {
    component.seleccionarEvaluacion(20);
    component.editarPlan(plan);
    fixture.detectChanges();

    await component.solicitarCierrePlan();
    fixture.detectChanges();

    expect(component.modalPlanAbierto()).toBe(false);
    expect(component.planSeleccionadoId).toBe(plan.plaId);
    expect(component.actividades()).toEqual([actividad]);
    expect(fixture.nativeElement.querySelector('button[aria-label="Editar actividad"]')).not.toBeNull();
  });

  it('valida campos obligatorios y rangos de plan antes de invocar backend', () => {
    component.evaluacionId = 0;
    component.planDescripcion = '';
    component.guardarPlan();
    expect(service['crearPlan']).not.toHaveBeenCalled();
    expect(component.error()).toBe('Seleccione una evaluación y describa el plan.');

    component.evaluacionId = 20;
    component.planDescripcion = 'Plan X';
    component.planAvance = 101;
    component.guardarPlan();
    expect(component.error()).toBe('Revise avance, presupuesto y rango de fechas del plan.');

    component.planAvance = 50;
    component.planPresupuesto = -10;
    component.guardarPlan();
    expect(component.error()).toBe('Revise avance, presupuesto y rango de fechas del plan.');

    component.planPresupuesto = 100;
    component.planFechaInicio = '2026-08-10';
    component.planFechaFin = '2026-08-05';
    component.guardarPlan();
    expect(component.error()).toBe('Revise avance, presupuesto y rango de fechas del plan.');
  });

  it('rechaza guardar un plan cuando falta monitoreo, responsables o recursos', () => {
    component.seleccionarEvaluacion(20);
    component.planDescripcion = 'Plan X';
    component.planAvance = 50;
    component.planPresupuesto = 100;
    component.planFechaInicio = '2026-08-05';
    component.planFechaFin = '2026-08-10';
    component.planEstado = 'PENDIENTE';

    component.guardarPlan();

    expect(component.planFormularioValido()).toBe(false);
    expect(service['crearPlan']).not.toHaveBeenCalled();
    expect(component.error()).toBe('Complete todos los campos obligatorios del plan antes de guardar.');
  });

  it('crea y actualiza una actividad de plan validando fechas y campos obligatorios', async () => {
    component.planSeleccionadoId = 4;
    component.actividadDescripcion = '';
    component.actividadResponsable = '';
    await component.guardarActividad();
    expect(service['crearActividad']).not.toHaveBeenCalled();
    expect(component.error()).toBe('Seleccione un plan y complete descripción y responsable de la actividad.');

    component.actividadDescripcion = 'Actividad A';
    component.actividadResponsable = 'Responsable A';
    component.actividadAvance = -5;
    await component.guardarActividad();
    expect(component.error()).toBe('Revise avance y rango de fechas de la actividad.');

    component.actividadAvance = 10;
    component.actividadFechaInicio = '2026-08-01';
    component.actividadFechaFin = '2026-08-10';
    component.actividadEstado = '';
    await component.guardarActividad();
    expect(service['crearActividad']).toHaveBeenCalledWith(expect.objectContaining({
      actPlanId: 4,
      actDescripcion: 'Actividad A',
      actResponsable: 'Responsable A',
      actAvance: 10,
      actEstado: 'PENDIENTE'
    }));
    expect(component.mensaje()).toBe('Actividad creada correctamente.');

    component.editarActividad(actividad);
    expect(component.actividadEditandoId).toBe(5);
    component.actividadDescripcion = 'Actividad editada';
    await component.guardarActividad();
    expect(service['actualizarActividad']).toHaveBeenCalledWith(5, expect.objectContaining({
      actDescripcion: 'Actividad editada'
    }));
    expect(component.mensaje()).toBe('Actividad actualizada correctamente.');
  });

  it('maneja error al listar actividades del plan', () => {
    service['listarActividades'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Error al listar actividades' } })));
    component.cargarActividades(4);
    expect(component.error()).toBe('Error al listar actividades');
  });

  it('maneja error al guardar actividad', async () => {
    service['crearActividad'].mockReturnValue(throwError(() => ({})));
    component.planSeleccionadoId = 4;
    component.actividadDescripcion = 'Actividad';
    component.actividadResponsable = 'Responsable';
    await component.guardarActividad();
    expect(component.error()).toBe('No se pudo guardar la actividad.');
    expect(component.guardando()).toBe(false);
  });

  it('no persiste un control cuando el usuario rechaza la confirmación', async () => {
    confirmation.confirm.mockResolvedValue(false);
    component.evaluacionId = 20;
    component.controlDescripcion = 'Control que no debe persistirse';

    await component.guardarControl();

    expect(confirmation.confirm).toHaveBeenCalled();
    expect(service['crearControl']).not.toHaveBeenCalled();
    expect(component.modalControlAbierto()).toBe(false);
  });

  it('usa el modal grande y exige confirmar el descarte de cambios', async () => {
    component.seleccionarEvaluacion(20);
    component.nuevoControl();
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('dialog[aria-labelledby="titulo-modal-control"]') as HTMLElement;
    expect(dialog.querySelector('.modal-container-card')?.className).toContain('modal-size-lg');

    component.controlDescripcion = 'Cambio pendiente';
    confirmation.confirm.mockResolvedValue(false);
    await component.solicitarCierreControl();
    expect(component.modalControlAbierto()).toBe(true);

    confirmation.confirm.mockResolvedValue(true);
    await component.solicitarCierreControl();
    expect(component.modalControlAbierto()).toBe(false);
  });

  it('usa el modal grande y bloquea registrar efectividad hasta completar los campos', () => {
    component.seleccionarEvaluacion(20);
    component.editarControl(control);
    fixture.detectChanges();

    const opener = fixture.nativeElement.querySelector('button[data-ui-action="register-effectiveness"]') as HTMLButtonElement;
    expect(opener.className).toContain('h-11');
    expect(opener.className).toContain('w-11');
    expect(opener.querySelector('app-action-icon')?.className).toContain('!h-6');
    expect(opener.querySelector('svg path')?.getAttribute('d')).toBe('M12 4v16m8-8H4');

    component.abrirModalEfectividad();
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('dialog[aria-labelledby="titulo-modal-efectividad"]') as HTMLElement;
    expect(dialog.querySelector('.modal-container-card')?.className).toContain('modal-size-lg');
    expect((dialog.querySelector('[data-ui-action="save-effectiveness"]') as HTMLButtonElement | null)?.disabled).toBe(true);
    expect(dialog.querySelector('#control-efectividad')?.getAttribute('required')).not.toBeNull();
    expect(dialog.querySelector('#control-comentario')?.getAttribute('required')).not.toBeNull();
    expect(dialog.querySelector('#control-comentario')?.className).toContain('min-h-24');
  });

  it('renderiza secciones de mitigación en el DOM al seleccionar una evaluación', () => {
    component.seleccionarEvaluacion(20);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Control UAT');
    expect(element.textContent).toContain('Plan UAT');

    const botonesEditarControl = element.querySelectorAll('article button');
    expect(botonesEditarControl.length).toBeGreaterThanOrEqual(1);
    (botonesEditarControl[0] as HTMLButtonElement).click();
    expect(component.controlSeleccionadoId).toBe(3);
  });

  it('renderiza advertencia cuando no hay evaluación seleccionada', () => {
    component.seleccionarEvaluacion(0);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Seleccione una evaluación para administrar controles y mitigación.');
  });

  it('valida fronteras de 999, 1000 y 1001 caracteres Unicode en descripción de plan y actividad', () => {
    component.seleccionarEvaluacion(20);
    component.planAvance = 0;
    component.planPresupuesto = 0;
    component.planFechaInicio = '2026-08-01';
    component.planFechaFin = '2026-08-15';
    component.planEstado = 'PENDIENTE';
    component.planMonitoreoSeguimiento = 'Seguimiento institucional';
    component.planResponsables = 'Sección de Cumplimiento';
    component.planRecursos = 'Personal y expedientes';

    const prefijo = 'Descripción institucional con ñ, tildes y salto.\n';
    component.planDescripcion = prefijo + 'á'.repeat(999 - prefijo.length);
    expect(component.planFormularioValido()).toBe(true);
    component.planDescripcion = prefijo + 'á'.repeat(1000 - prefijo.length);
    expect(component.planFormularioValido()).toBe(true);
    component.planDescripcion = prefijo + 'á'.repeat(1001 - prefijo.length);
    expect(component.planFormularioValido()).toBe(false);

    component.planSeleccionadoId = 4;
    component.actividadResponsable = 'Sección de Cumplimiento';
    component.actividadAvance = 0;
    component.actividadFechaInicio = '2026-08-01';
    component.actividadFechaFin = '2026-08-15';
    component.actividadDescripcion = prefijo + 'é'.repeat(999 - prefijo.length);
    expect(component.actividadFormularioValida()).toBe(true);
    component.actividadDescripcion = prefijo + 'é'.repeat(1000 - prefijo.length);
    expect(component.actividadFormularioValida()).toBe(true);
    component.actividadDescripcion = prefijo + 'é'.repeat(1001 - prefijo.length);
    expect(component.actividadFormularioValida()).toBe(false);
  });});
