import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { EvaluacionRiesgoResumenDto, EvaluacionesPaginadasDto } from '../../models/matrices-riesgos.models';
import { MatricesRiesgosCicloIntegralComponent } from './matrices-riesgos-ciclo-integral.component';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosCicloIntegralComponent', () => {
  let fixture: ComponentFixture<MatricesRiesgosCicloIntegralComponent>;
  let component: MatricesRiesgosCicloIntegralComponent;
  let service: { listarEvaluaciones: ReturnType<typeof vi.fn> };
  let notification: { notify: ReturnType<typeof vi.fn> };

  const evaluacion = (evaId: number): EvaluacionRiesgoResumenDto => ({
    evaId,
    evaRiesgoId: 7,
    riesgoCodigo: 'RIE-007',
    riesgoNombre: `Riesgo ${evaId}`,
    evaVersionId: 10,
    versionCodigo: 'FORM_A',
    versionNumero: 2,
    estado: 'BORRADOR',
    vri: 7,
    vrr: 4,
    nivelResidual: 'MEDIO',
    fechaEval: '2026-08-07'
  });

  const pagina = (
    items: EvaluacionRiesgoResumenDto[],
    values: Partial<EvaluacionesPaginadasDto> = {}
  ): EvaluacionesPaginadasDto => ({
    items,
    pagina: 1,
    registrosPorPagina: 200,
    totalRegistros: items.length,
    totalPaginas: items.length > 0 ? 1 : 0,
    ...values
  });

  beforeEach(async () => {
    service = { listarEvaluaciones: vi.fn().mockReturnValue(of(pagina([evaluacion(20)]))) };
    notification = { notify: vi.fn().mockResolvedValue(undefined) };
    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosCicloIntegralComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: service },
        { provide: InstitutionalNotificationService, useValue: notification }
      ]
    }).overrideComponent(MatricesRiesgosCicloIntegralComponent, {
      set: { template: '<div class="vista">{{ vista() }}</div>' }
    }).compileComponents();
    fixture = TestBed.createComponent(MatricesRiesgosCicloIntegralComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('inicia en matriz sin precargar evaluaciones operativas', () => {
    expect(component.vista()).toBe('matriz');
    expect(component.evaluaciones()).toEqual([]);
    expect(component.estadoCarga()).toBe('idle');
    expect(service.listarEvaluaciones).not.toHaveBeenCalled();
  });

  it('cambia a vista riesgos sin consultar evaluaciones operativas', () => {
    component.seleccionarVista('riesgos');
    expect(component.vista()).toBe('riesgos');
    expect(component.error()).toBeNull();
    expect(service.listarEvaluaciones).not.toHaveBeenCalled();
  });

  it('carga y normaliza las evaluaciones al entrar a una vista operativa', () => {
    component.seleccionarVista('mitigacion');
    expect(component.vista()).toBe('mitigacion');
    expect(component.evaluaciones()).toHaveLength(1);
    expect(component.estadoCarga()).toBe('loaded');
    expect(service.listarEvaluaciones).toHaveBeenCalledOnce();
    expect(service.listarEvaluaciones).toHaveBeenCalledWith({ pagina: 1, registrosPorPagina: 200 });
  });

  it('recorre páginas sucesivas y conserva registros posteriores al límite de la primera página', () => {
    const primeraPagina = Array.from({ length: 200 }, (_, index) => evaluacion(index + 1));
    service.listarEvaluaciones.mockImplementation(({ pagina: numero }: { pagina: number }) => of(
      numero === 1
        ? pagina(primeraPagina, { totalRegistros: 201, totalPaginas: 2 })
        : pagina([evaluacion(201)], { pagina: 2, totalRegistros: 201, totalPaginas: 2 })
    ));

    component.seleccionarVista('mitigacion');

    expect(service.listarEvaluaciones).toHaveBeenNthCalledWith(1, { pagina: 1, registrosPorPagina: 200 });
    expect(service.listarEvaluaciones).toHaveBeenNthCalledWith(2, { pagina: 2, registrosPorPagina: 200 });
    expect(component.evaluaciones()).toHaveLength(201);
    expect(component.evaluaciones()[component.evaluaciones().length - 1]?.evaId).toBe(201);
    expect(component.estadoCarga()).toBe('loaded');
  });

  it('consulta nuevamente al reingresar a una vista operativa', () => {
    component.seleccionarVista('mitigacion');
    component.seleccionarVista('matriz');
    component.seleccionarVista('monitoreo');

    expect(service.listarEvaluaciones).toHaveBeenCalledTimes(2);
  });

  it('reutiliza una solicitud activa al alternar entre mitigación y monitoreo', () => {
    const pending = new Subject<EvaluacionesPaginadasDto>();
    service.listarEvaluaciones.mockReturnValue(pending);
    component.seleccionarVista('mitigacion');
    component.seleccionarVista('monitoreo');

    expect(service.listarEvaluaciones).toHaveBeenCalledTimes(1);
    pending.next(pagina([evaluacion(20)]));
    pending.complete();
    expect(component.evaluaciones().map(item => item.evaId)).toEqual([20]);
  });

  it('recarga después de cambios persistidos y agrupa los cambios mientras una carga está en curso', () => {
    const pending = new Subject<EvaluacionesPaginadasDto>();
    service.listarEvaluaciones.mockReturnValueOnce(pending).mockReturnValueOnce(of(pagina([evaluacion(21)])));
    component.seleccionarVista('mitigacion');
    component.actualizarEvaluacionesOperativas();
    component.actualizarEvaluacionesOperativas();
    expect(service.listarEvaluaciones).toHaveBeenCalledTimes(1);

    pending.next(pagina([evaluacion(20)]));
    pending.complete();

    expect(service.listarEvaluaciones).toHaveBeenCalledTimes(2);
    expect(component.evaluaciones().map(item => item.evaId)).toEqual([21]);
  });

  it('representa una consulta sin resultados como estado vacío', () => {
    service.listarEvaluaciones.mockReturnValue(of(pagina([], { totalRegistros: 0, totalPaginas: 0 })));
    component.seleccionarVista('mitigacion');
    expect(component.evaluaciones()).toEqual([]);
    expect(component.estadoCarga()).toBe('empty');
    expect(component.error()).toBeNull();
  });

  it('rechaza páginas duplicadas/incompletas en vez de presentar una lista truncada', () => {
    const primeraPagina = Array.from({ length: 200 }, (_, index) => evaluacion(index + 1));
    service.listarEvaluaciones.mockImplementation(({ pagina: numero }: { pagina: number }) => of(
      numero === 1
        ? pagina(primeraPagina, { totalRegistros: 201, totalPaginas: 2 })
        : pagina([evaluacion(200)], { pagina: 2, totalRegistros: 201, totalPaginas: 2 })
    ));

    component.seleccionarVista('monitoreo');

    expect(component.evaluaciones()).toEqual([]);
    expect(component.estadoCarga()).toBe('error');
    expect(component.error()).toBe('No se pudieron cargar las evaluaciones operativas.');
    expect(notification.notify).toHaveBeenCalledTimes(1);
  });

  it('descarta la primera página si una consulta posterior falla', () => {
    const primeraPagina = Array.from({ length: 200 }, (_, index) => evaluacion(index + 1));
    service.listarEvaluaciones.mockImplementation(({ pagina: numero }: { pagina: number }) => numero === 1
      ? of(pagina(primeraPagina, { totalRegistros: 201, totalPaginas: 2 }))
      : throwError(() => new HttpErrorResponse({ status: 503 })));

    component.seleccionarVista('monitoreo');

    expect(component.evaluaciones()).toEqual([]);
    expect(component.estadoCarga()).toBe('error');
    expect(component.error()).toBe('No se pudieron cargar las evaluaciones operativas.');
    expect(notification.notify).toHaveBeenCalledOnce();
  });

  it('no mezcla páginas cuando cambia el contexto resuelto durante la consulta', () => {
    service.listarEvaluaciones.mockImplementation(({ pagina: numero }: { pagina: number }) => of(
      numero === 1
        ? pagina(Array.from({ length: 200 }, (_, index) => evaluacion(index + 1)), {
          totalRegistros: 201, totalPaginas: 2, familiaResueltaId: 1
        })
        : pagina([evaluacion(201)], {
          pagina: 2, totalRegistros: 201, totalPaginas: 2, familiaResueltaId: 2
        })
    ));

    component.seleccionarVista('mitigacion');

    expect(component.evaluaciones()).toEqual([]);
    expect(component.estadoCarga()).toBe('error');
  });

  it('invalida una respuesta pendiente al salir de las vistas operativas', () => {
    const pending = new Subject<EvaluacionesPaginadasDto>();
    service.listarEvaluaciones.mockReturnValue(pending);
    component.seleccionarVista('mitigacion');
    component.seleccionarVista('matriz');
    pending.next(pagina([evaluacion(20)]));
    pending.complete();

    expect(component.evaluaciones()).toEqual([]);
    expect(component.estadoCarga()).toBe('idle');
    expect(notification.notify).not.toHaveBeenCalled();
  });

  it('limpia la lista y presenta el mensaje funcional HTTP cuando falla la consulta', () => {
    service.listarEvaluaciones.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 500,
      error: { mensaje: 'La consulta de evaluaciones operativas no está disponible. Inténtelo nuevamente.' }
    })));
    component.seleccionarVista('monitoreo');

    expect(component.evaluaciones()).toEqual([]);
    expect(component.estadoCarga()).toBe('error');
    expect(component.error()).toBe('La consulta de evaluaciones operativas no está disponible. Inténtelo nuevamente.');
  });

  it('oculta diagnósticos técnicos y usa el mensaje institucional de respaldo', () => {
    service.listarEvaluaciones.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 500,
      error: { mensaje: 'ORA-00942: SELECT * FROM RL_MR_EVALUACIONES' }
    })));
    component.seleccionarVista('monitoreo');
    expect(component.error()).toBe('No se pudieron cargar las evaluaciones operativas.');
  });
});
