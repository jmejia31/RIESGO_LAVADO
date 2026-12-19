import { InstitutionalConfirmationDialog, INSTITUTIONAL_CONFIRMATION_DIALOG } from '../confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from './institutional-notification.service';
import Swal from 'sweetalert2';

describe('InstitutionalNotificationService', () => {
  let dialog: InstitutionalConfirmationDialog & { fire: ReturnType<typeof vi.fn> };
  let service: InstitutionalNotificationService;

  beforeEach(() => {
    dialog = { fire: vi.fn().mockResolvedValue({ isConfirmed: true }) };
    service = new InstitutionalNotificationService(dialog);
  });

  it('usa el shell institucional centrado y no el modo toast', async () => {
    await service.notify({
      title: 'Riesgo actualizado',
      message: 'El riesgo R-001 fue actualizado correctamente.',
      icon: 'success',
      confirmIcon: 'confirm',
      confirmLabel: 'Aceptar',
      confirmVariant: 'success'
    });

    expect(dialog.fire).toHaveBeenCalledWith(expect.objectContaining({
      showCancelButton: false,
      showConfirmButton: true,
      customClass: expect.objectContaining({
        container: expect.stringContaining('institutional-confirmation-overlay'),
        popup: expect.stringContaining('modal-size-md'),
        title: expect.stringContaining('modal-header-institutional'),
        actions: expect.stringContaining('modal-footer-institutional')
      })
    }));
    const options = dialog.fire.mock.calls[0][0] as { title: string };
    expect(options.title).toContain('Notificación institucional');
    expect(options).not.toHaveProperty('toast');
    expect(options.title).not.toContain('toast');
  });

  it('renderiza la operación en el host institucional real y la cierra con su acción', async () => {
    const renderedService = new InstitutionalNotificationService({
      fire: options => Swal.fire(options),
      close: () => Swal.close()
    });
    const pending = renderedService.notify({
      title: 'Fórmula guardada correctamente',
      message: 'Los cambios se guardaron y verificaron correctamente.',
      icon: 'success',
      confirmVariant: 'success'
    });

    await vi.waitFor(() => expect(document.querySelector('.institutional-confirmation')).not.toBeNull());
    expect(document.querySelectorAll('.institutional-confirmation')).toHaveLength(1);
    const host = document.querySelector<HTMLElement>('.institutional-confirmation');
    expect(host?.querySelector('.institutional-confirmation__heading')?.textContent).toBe('Fórmula guardada correctamente');
    expect(host?.querySelector('.institutional-confirmation__message')?.textContent).toBe('Los cambios se guardaron y verificaron correctamente.');
    expect(host?.querySelector('.institutional-confirmation__footer .swal2-confirm')).not.toBeNull();
    host?.querySelector<HTMLButtonElement>('.swal2-confirm')?.click();
    await pending;
    expect(document.querySelector('.institutional-confirmation')).toBeNull();
  });

  it('escapa texto dinámico antes de incrustarlo en el encabezado institucional', async () => {
    await service.notify({
      title: '<script>alert(1)</script>',
      message: 'Mensaje con <marcado>',
      icon: 'error'
    });

    const options = dialog.fire.mock.calls[0][0] as { title: string };
    expect(options.title).toContain('&lt;script&gt;alert(1)&lt;/script&gt;');
    expect(options.title).toContain('Mensaje con &lt;marcado&gt;');
    expect(options.title).not.toContain('<script>');
  });

  it('expone el token institucional como transporte compartido', () => {
    expect(INSTITUTIONAL_CONFIRMATION_DIALOG).toBeDefined();
  });

  it('reemplaza diagnósticos técnicos por un mensaje seguro para las notificaciones', async () => {
    await service.notify({
      title: 'No se pudo guardar',
      message: 'ORA-00942 SQL failure at Riesgo.Repository.Save(C:\\app\\src\\Repo.cs:12:3)',
      icon: 'error'
    });

    const options = dialog.fire.mock.calls[0][0] as { title: string };
    expect(options.title).toContain('No fue posible completar la operación. Inténtelo nuevamente.');
    expect(options.title).not.toContain('ORA-');
    expect(options.title).not.toContain('C:\\app');
  });

  it('separa el icono de error del icono de cancelar y usa salida al descartar el aviso', async () => {
    await service.notify({
      title: 'No se pudo guardar',
      message: 'Revise la información e inténtelo nuevamente.',
      icon: 'error',
      confirmIcon: 'cancel',
      confirmLabel: 'Aceptar'
    });

    const options = dialog.fire.mock.calls[0][0] as { title: string; confirmButtonText: string; confirmButtonAriaLabel: string };
    expect(options.title).toContain('M9 9l6 6m0-6-6 6');
    expect(options.title).not.toContain('M5.64 5.64l12.72 12.72');
    expect(options.confirmButtonText).toContain('M17 16l4-4');
    expect(options.confirmButtonAriaLabel).toBe('Aceptar');
  });

  it('cierra los diálogos informativos con el icono institucional de salida', async () => {
    await service.showHtml({ title: 'Detalle', html: '<p>Información</p>' });

    const options = dialog.fire.mock.calls[0][0] as { confirmButtonText: string };
    expect(options.confirmButtonText).toContain('M17 16l4-4');
  });
});
