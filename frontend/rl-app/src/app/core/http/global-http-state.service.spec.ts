import { HttpErrorResponse } from '@angular/common/http';
import { GlobalHttpStateService } from '../services/global-http-state.service';

describe('GlobalHttpStateService', () => {
  it('mantiene el contador tecnico sin mostrar feedback global para refrescos silenciosos', () => {
    const service = new GlobalHttpStateService();

    service.iniciarPeticion('SILENT_REFRESH');

    expect(service.cargando()).toBe(true);
    expect(service.indicadorVisible()).toBe(false);

    service.finalizarPeticion('SILENT_REFRESH');

    expect(service.cargando()).toBe(false);
    expect(service.indicadorVisible()).toBe(false);
  });

  it('expone feedback global solo para operaciones visibles y lo libera al finalizar', () => {
    const service = new GlobalHttpStateService();

    service.iniciarPeticion('USER_ACTION');
    service.iniciarPeticion('CRITICAL_OPERATION');
    expect(service.indicadorVisible()).toBe(true);

    service.finalizarPeticion('USER_ACTION');
    expect(service.indicadorVisible()).toBe(true);

    service.finalizarPeticion('CRITICAL_OPERATION');
    expect(service.indicadorVisible()).toBe(false);
    expect(service.cargando()).toBe(false);
  });

  it('conserva los errores globales independientemente de la presentación de carga', () => {
    const service = new GlobalHttpStateService();
    service.notificarError(new HttpErrorResponse({
      status: 500,
      error: { detail: 'Fallo controlado' }
    }));

    expect(service.ultimoError()).toBe('Fallo controlado');
  });

  it('no expone diagnósticos, rutas ni mensajes HTTP técnicos en el aviso global', () => {
    const service = new GlobalHttpStateService();
    service.notificarError(new HttpErrorResponse({
      status: 500,
      error: { detail: 'ORA-00942 SQL failure at Oracle.Repository.Load(C:\\app\\src\\Repository.cs:22:4)' }
    }));

    expect(service.ultimoError()).toBe('No fue posible completar la solicitud. Inténtelo nuevamente.');
    expect(service.ultimoError()).not.toContain('ORA-');
    expect(service.ultimoError()).not.toContain('C:\\app');
  });

  it('usa un mensaje humano para una desconexión sin mostrar el texto técnico de Angular', () => {
    const service = new GlobalHttpStateService();
    service.notificarError(new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' }));

    expect(service.ultimoError()).toBe('No fue posible conectar con el sistema. Verifique su conexión e inténtelo nuevamente.');
  });
});
