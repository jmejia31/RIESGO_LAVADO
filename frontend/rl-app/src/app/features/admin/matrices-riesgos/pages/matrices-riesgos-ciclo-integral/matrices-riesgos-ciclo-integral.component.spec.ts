import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { MatricesRiesgosCicloIntegralComponent } from './matrices-riesgos-ciclo-integral.component';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosCicloIntegralComponent', () => {
  let fixture: ComponentFixture<MatricesRiesgosCicloIntegralComponent>;
  let component: MatricesRiesgosCicloIntegralComponent;
  let service: { listarEvaluaciones: ReturnType<typeof vi.fn> };
  let notification: { notify: ReturnType<typeof vi.fn> };

  const paginadoOperativo = {
    items: [{
      evaId: 20,
      evaRiesgoId: 7,
      riesgoCodigo: 'RIE-007',
      riesgoNombre: 'Riesgo 7',
      evaVersionId: 10,
      versionCodigo: 'FORM_A',
      versionNumero: 2,
      estado: 'BORRADOR',
      vri: 7,
      vrr: 4,
      nivelResidual: 'MEDIO',
      fechaEval: '2026-08-07'
    }],
    pagina: 1,
    registrosPorPagina: 200,
    totalRegistros: 1,
    totalPaginas: 1
  };

  beforeEach(async () => {
    service = {
      listarEvaluaciones: vi.fn().mockReturnValue(of(paginadoOperativo))
    };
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

  it('inicia en matriz sin precargar 200 evaluaciones operativas', () => {
    expect(component.vista()).toBe('matriz');
    expect(component.evaluaciones()).toEqual([]);
    expect(service.listarEvaluaciones).not.toHaveBeenCalled();
  });

  it('cambia a vista riesgos sin consultar evaluaciones operativas', () => {
    component.seleccionarVista('riesgos');
    expect(component.vista()).toBe('riesgos');
    expect(component.error()).toBeNull();
    expect(service.listarEvaluaciones).not.toHaveBeenCalled();
  });

  it('carga evaluaciones una sola vez para mitigacion y monitoreo', () => {
    component.seleccionarVista('mitigacion');
    expect(component.vista()).toBe('mitigacion');
    expect(component.evaluaciones()).toHaveLength(1);

    component.seleccionarVista('monitoreo');
    expect(component.vista()).toBe('monitoreo');
    expect(service.listarEvaluaciones).toHaveBeenCalledOnce();
    expect(service.listarEvaluaciones).toHaveBeenNthCalledWith(1, { pagina: 1, registrosPorPagina: 200 });
  });

  it('no repite la consulta al reabrir una vista operativa ya cargada', () => {
    component.seleccionarVista('mitigacion');
    component.seleccionarVista('matriz');
    component.seleccionarVista('monitoreo');

    expect(service.listarEvaluaciones).toHaveBeenCalledOnce();
  });

  it('normaliza items no-array a arreglo vacio', () => {
    service.listarEvaluaciones.mockReturnValue(of({ ...paginadoOperativo, items: null }));
    component.seleccionarVista('mitigacion');
    expect(component.evaluaciones()).toEqual([]);
    expect(component.error()).toBeNull();
  });

  it('limpia datos operativos y conserva un mensaje funcional HTTP al fallar la primera carga', () => {
    service.listarEvaluaciones.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 500,
      error: { mensaje: 'La consulta de evaluaciones operativas no está disponible. Inténtelo nuevamente.' }
    })));
    component.seleccionarVista('monitoreo');

    expect(component.evaluaciones()).toEqual([]);
    expect(component.error()).toBe('La consulta de evaluaciones operativas no está disponible. Inténtelo nuevamente.');
  });

  it('oculta el diagnóstico técnico HTTP y presenta el mensaje institucional de respaldo', () => {
    service.listarEvaluaciones.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500, error: { mensaje: 'ORA-00942: SELECT * FROM RL_MR_EVALUACIONES' } })));
    component.seleccionarVista('monitoreo');
    expect(component.error()).toBe('No se pudieron cargar las evaluaciones operativas.');
  });

  it('usa mensaje fallback cuando el objeto de error esta vacio', () => {
    service.listarEvaluaciones.mockReturnValue(throwError(() => ({})));
    component.seleccionarVista('mitigacion');
    expect(component.error()).toBe('No se pudieron cargar las evaluaciones operativas.');
  });
});
