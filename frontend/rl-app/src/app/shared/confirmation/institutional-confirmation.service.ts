import { Inject, Injectable, InjectionToken } from '@angular/core';
import Swal, { SweetAlertIcon, SweetAlertOptions, SweetAlertResult } from 'sweetalert2';
import { ActionIconName, renderActionIconSvg } from '../components/action-icon/action-icon.component';
import { mensajeUsuarioSeguro } from '../notification/user-message.util';

export interface InstitutionalConfirmationOptions {
  title: string;
  message: string;
  confirmLabel: string;
  cancelLabel: string;
  confirmIcon: ActionIconName;
  confirmVariant?: 'primary' | 'danger' | 'success';
  icon?: SweetAlertIcon;
  allowEscapeKey?: boolean;
}

export interface InstitutionalConfirmationInputOptions extends InstitutionalConfirmationOptions {
  inputLabel: string;
  inputPlaceholder: string;
  inputMaxLength: number;
  inputValidator: (value: string) => string | null | Promise<string | null>;
}

export interface InstitutionalThreeActionOptions extends InstitutionalConfirmationOptions {
  denyLabel: string;
  denyIcon: ActionIconName;
  denyVariant?: 'primary' | 'danger' | 'success';
}

export type InstitutionalThreeActionResult = 'confirm' | 'deny' | 'cancel';

export interface InstitutionalConfirmationDialog {
  fire(options: SweetAlertOptions): Promise<SweetAlertResult>;
  close?: () => void;
}

export const INSTITUTIONAL_CONFIRMATION_DIALOG = new InjectionToken<InstitutionalConfirmationDialog>(
  'INSTITUTIONAL_CONFIRMATION_DIALOG',
  { providedIn: 'root', factory: () => ({ fire: options => Swal.fire(options), close: () => Swal.close() }) }
);

function escapeHtml(value: string): string {
  return value.replace(/[&<>"']/g, character => ({
    '&': '&amp;',
    '<': '&lt;',
    '>': '&gt;',
    '"': '&quot;',
    "'": '&#39;'
  })[character] ?? character);
}

@Injectable({ providedIn: 'root' })
export class InstitutionalConfirmationService {
  constructor(@Inject(INSTITUTIONAL_CONFIRMATION_DIALOG) private readonly dialog: InstitutionalConfirmationDialog) {}

  async confirm(options: InstitutionalConfirmationOptions): Promise<boolean> {
    const result = await this.dialog.fire(this.createDialogOptions(options));
    return result.isConfirmed;
  }

  async confirmThreeActions(options: InstitutionalThreeActionOptions): Promise<InstitutionalThreeActionResult> {
    const denyVariant = options.denyVariant ?? 'danger';
    const base = this.createDialogOptions(options);
    const baseCustomClass = (base.customClass ?? {}) as Record<string, string>;
    const baseDidOpen = base.didOpen;
    const result = await this.dialog.fire({
      ...base,
      showDenyButton: true,
      denyButtonText: renderActionIconSvg(options.denyIcon),
      denyButtonAriaLabel: options.denyLabel,
      customClass: {
        ...baseCustomClass,
        denyButton: `modal-action-icon modal-action-icon--${denyVariant}`
      },
      didOpen: popup => {
        if (typeof baseDidOpen === 'function') baseDidOpen(popup);
        const denyButton = popup.querySelector<HTMLButtonElement>('.swal2-deny');
        if (denyButton) {
          denyButton.type = 'button';
          denyButton.disabled = false;
          denyButton.title = options.denyLabel;
        }
      }
    });
    if (result.isConfirmed) return 'confirm';
    if (result.isDenied) return 'deny';
    return 'cancel';
  }

  async confirmWithInput(options: InstitutionalConfirmationInputOptions): Promise<string | null> {
    const result = await this.dialog.fire({
      ...this.createDialogOptions(options),
      input: 'textarea',
      inputLabel: options.inputLabel,
      inputPlaceholder: options.inputPlaceholder,
      inputAttributes: {
        maxlength: String(options.inputMaxLength),
        'aria-label': options.inputLabel
      },
      inputValidator: async value => {
        const validationMessage = await options.inputValidator(value);
        return validationMessage
          ? mensajeUsuarioSeguro(validationMessage, 'Revise el dato ingresado.')
          : null;
      }
    });

    if (!result.isConfirmed || typeof result.value !== 'string') return null;
    const value = result.value.trim();
    return value.length > 0 ? value : null;
  }

  private createDialogOptions(options: InstitutionalConfirmationOptions): SweetAlertOptions {
    const confirmVariant = options.confirmVariant ?? 'primary';
    const encabezado = options.icon === 'warning' ? 'Confirmación requerida' : 'Confirmación institucional';
    const safeTitle = mensajeUsuarioSeguro(options.title, 'Confirmar operación');
    const safeMessage = mensajeUsuarioSeguro(options.message, 'Confirme si desea continuar.');
    return {
      title: `<span class="modal-header-icon" aria-hidden="true">${renderActionIconSvg(options.confirmIcon)}</span><span class="institutional-confirmation__copy"><span data-modal-eyebrow>${encabezado}</span><span class="institutional-confirmation__heading">${escapeHtml(safeTitle)}</span><span class="institutional-confirmation__message">${escapeHtml(safeMessage)}</span></span>`,
      showCancelButton: true,
      showDenyButton: false,
      showCloseButton: false,
      buttonsStyling: false,
      allowOutsideClick: false,
      allowEscapeKey: options.allowEscapeKey ?? true,
      returnFocus: true,
      focusCancel: true,
      reverseButtons: true,
      confirmButtonText: renderActionIconSvg(options.confirmIcon),
      cancelButtonText: renderActionIconSvg('cancel'),
      confirmButtonAriaLabel: options.confirmLabel,
      cancelButtonAriaLabel: options.cancelLabel,
      customClass: {
        container: 'modal-backdrop-overlay institutional-confirmation-overlay',
        popup: 'modal-container-card modal-size-md institutional-confirmation',
        title: 'modal-header-institutional institutional-confirmation__header',
        actions: 'modal-footer-institutional institutional-confirmation__footer',
        confirmButton: `modal-action-icon modal-action-icon--${confirmVariant}`,
        cancelButton: 'modal-action-icon modal-action-icon--neutral'
      },
      didOpen: popup => {
        popup.querySelector('.swal2-actions')?.classList.remove('swal2-loading');
        const confirmButton = popup.querySelector<HTMLButtonElement>('.swal2-confirm');
        const cancelButton = popup.querySelector<HTMLButtonElement>('.swal2-cancel');
        if (confirmButton) {
          confirmButton.type = 'button';
          confirmButton.disabled = false;
          confirmButton.title = options.confirmLabel;
        }
        if (cancelButton) {
          cancelButton.type = 'button';
          cancelButton.disabled = false;
          cancelButton.title = options.cancelLabel;
        }
      }
    };
  }
}
