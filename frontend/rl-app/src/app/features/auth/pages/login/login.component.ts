import { ChangeDetectionStrategy, Component, computed, signal, OnInit, OnDestroy, inject } from '@angular/core';
import { CommonModule }      from '@angular/common';
import { Router, ActivatedRoute } from '@angular/router';
import { FormBuilder, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import { AuthService } from '../../../../core/auth/auth.service';
import { ConfiguracionService } from '../../../../core/configuration/configuracion.service';
import { LoginSlide } from '../../../../core/configuration/configuracion.models';
import { ActionIconComponent, renderActionIconSvg } from '../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { InstitutionalNotificationService } from '../../../../shared/notification/institutional-notification.service';
import { mensajeUsuarioSeguro } from '../../../../shared/notification/user-message.util';

@Component({
  selector:    'app-login',
  standalone:  true,
  imports:     [ActionIconComponent, InstitutionalTooltipDirective, CommonModule, ReactiveFormsModule],
  templateUrl: './login.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class LoginComponent implements OnInit, OnDestroy {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);
  public configService = inject(ConfiguracionService);
  private route = inject(ActivatedRoute);
  private notification = inject(InstitutionalNotificationService);

  form: FormGroup;
  cargando  = signal(false);
  error     = signal('');
  mostrarPw = signal(false);

  // Carrusel: estado de presentación local gestionado con Signals.
  readonly slideActual = signal(0);
  readonly slides = signal<LoginSlide[]>([]);
  readonly slideSeleccionado = computed(() => {
    const items = this.slides();
    if (items.length === 0) return null;
    return items[Math.min(this.slideActual(), items.length - 1)] ?? null;
  });
  private intervalo: ReturnType<typeof setInterval> | null = null;

  readonly currentYear = new Date().getFullYear();

  constructor() {
    this.form = this.fb.group({
      email:    ['', [Validators.required]],
      password: ['', [Validators.required, Validators.minLength(6)]],
      remember: [false]
    });
  }

  ngOnInit(): void {
    // Limpiar cualquier sesión previa para evitar tokens obsoletos
    localStorage.removeItem('access_token');
    localStorage.removeItem('token_expira');

    this.cargarSlides();
    this.configService.CargarConfiguracion().subscribe();
    this.verificarExpiracion();
  }

  verificarExpiracion() {
    const razon = this.route.snapshot.queryParamMap.get('razon');
    if (razon === 'expirada') {
      void this.notification.notify({ title: 'Sesión expirada', message: 'Su sesión ha caducado por inactividad. Por favor, ingrese de nuevo.', icon: 'info', confirmIcon: 'refresh', confirmVariant: 'primary' });
    } else if (razon === 'renovacion-rechazada') {
      void this.notification.notify({ title: 'No se pudo renovar la sesión', message: 'El servidor rechazó la renovación. Inicie sesión nuevamente.', icon: 'warning', confirmIcon: 'refresh', confirmVariant: 'primary' });
    } else if (razon === 'sesion-cerrada') {
      void this.notification.notify({ title: 'Sesión cerrada', message: 'La sesión se cerró desde otra pestaña o dispositivo. Inicie sesión nuevamente.', icon: 'info', confirmIcon: 'refresh', confirmVariant: 'primary' });
    } else if (razon === 'cambio-password') {
      void this.notification.notify({ title: 'Cambio de contraseña requerido', message: 'Debe iniciar sesión y completar el cambio de contraseña provisional antes de acceder al sistema.', icon: 'warning', confirmIcon: 'lock', confirmVariant: 'primary' });
    }
  }

  cargarSlides() {
    this.configService.ObtenerSlides().subscribe({
      next: (data) => {
        this.slides.set(data);
        this.ajustarSlideActual();
        if (data.length > 1) this.iniciarCarrusel();
      },
      error: () => {
        // Fallback en caso de error
        this.slides.set([
          { id: 1, imagenUrl: 'assets/login/slide1.png', titulo: 'Prevención de Lavado de Activos', descripcion: 'Gestión integral de riesgos y alertas para proteger la institución.', orden: 1, activo: true },
          { id: 2, imagenUrl: 'assets/login/slide2.png', titulo: 'Monitoreo de Listas', descripcion: 'Detección oportuna de personas expuestas políticamente o de interés.', orden: 2, activo: true },
          { id: 3, imagenUrl: 'assets/login/slide3.png', titulo: 'Cumplimiento Normativo IHSS', descripcion: 'Alineación institucional con regulaciones de transparencia y control interno.', orden: 3, activo: true }
        ]);
        this.ajustarSlideActual();
      }
    });
  }

  ngOnDestroy(): void {
    if (this.intervalo) {
      clearInterval(this.intervalo);
      this.intervalo = null;
    }
  }

  iniciarCarrusel(): void {
    if (this.intervalo) clearInterval(this.intervalo);
    if (this.slides().length <= 1) {
      this.intervalo = null;
      return;
    }
    this.intervalo = setInterval(() => {
      const total = this.slides().length;
      if (total > 1) this.slideActual.update(val => (val + 1) % total);
    }, 5000);
  }

  seleccionarSlide(idx: number): void {
    if (idx < 0 || idx >= this.slides().length) return;
    this.slideActual.set(idx);
    this.iniciarCarrusel();
  }

  private ajustarSlideActual(): void {
    const total = this.slides().length;
    if (total === 0) {
      this.slideActual.set(0);
      return;
    }
    if (this.slideActual() >= total) this.slideActual.set(total - 1);
  }

  onSubmit() {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }

    this.cargando.set(true);
    this.error.set('');

    this.auth.login(this.form.value).subscribe({
      next: (res) => {
        const usuario = res.datos.usuario;
        if (usuario?.debeCambiarPassword) {
          this.cargando.set(false);
          this.forzarCambioPassword(this.form.value.password);
        } else {
          this.cargando.set(false);
          this.router.navigate(['/home']);
        }
      },
      error: err => {
        if (err.status === 429) {
          this.error.set('Demasiados intentos. Su IP ha sido bloqueada temporalmente. Intente en 1 minuto.');
        } else {
          // La pantalla de acceso no debe mostrar mensajes recibidos de infraestructura.
          // El backend ya los sanitiza; este texto fijo es una segunda barrera de seguridad.
          this.error.set('No fue posible iniciar sesión. Verifique sus credenciales o contacte al administrador del sistema.');
        }
        this.cargando.set(false);
      }
    });
  }

  forzarCambioPassword(passwordActual: string) {
    import('sweetalert2').then(Swal => {
      Swal.default.fire({
        allowOutsideClick: false,
        title: `<span class="modal-header-icon" aria-hidden="true">${renderActionIconSvg('lock')}</span><span class="institutional-confirmation__copy"><span data-modal-eyebrow>Seguridad de la cuenta</span><span class="institutional-confirmation__heading">Cambio de contraseña obligatorio</span><span class="institutional-confirmation__message">Por seguridad, debe cambiar la contraseña provisional que se le asignó.</span></span>`,
        html: `
          <div class="space-y-4 text-left">
            <div>
              <label class="block text-xs font-bold text-gray-500 uppercase mb-1">Nueva Contraseña</label>
              <div class="relative">
                <input id="swal-new-password" type="password" class="w-full p-3 pr-12 border rounded-xl focus:outline-none focus:ring-2 focus:ring-ihss-500" placeholder="Mínimo 8 caracteres" style="margin-bottom: 15px; width: 100%;">
                <button type="button" id="toggle-new-pw" class="modal-action-icon modal-action-icon--neutral absolute right-2 top-2" aria-label="Mostrar contraseña" title="Mostrar contraseña">
                  ${renderActionIconSvg('show-password')}
                </button>
              </div>
            </div>
            <div>
              <label class="block text-xs font-bold text-gray-500 uppercase mb-1">Confirmar Nueva Contraseña</label>
              <div class="relative">
                <input id="swal-confirm-password" type="password" class="w-full p-3 pr-12 border rounded-xl focus:outline-none focus:ring-2 focus:ring-ihss-500" placeholder="Repita la contraseña" style="width: 100%;">
                <button type="button" id="toggle-confirm-pw" class="modal-action-icon modal-action-icon--neutral absolute right-2 top-2" aria-label="Mostrar contraseña" title="Mostrar contraseña">
                  ${renderActionIconSvg('show-password')}
                </button>
              </div>
            </div>
          </div>
        `,
        focusConfirm: false,
        allowEscapeKey: false,
        buttonsStyling: false,
        confirmButtonText: renderActionIconSvg('save'),
        confirmButtonAriaLabel: 'Actualizar contraseña',
        customClass: {
          container: 'modal-backdrop-overlay institutional-confirmation-overlay',
          popup: 'modal-container-card modal-size-md institutional-confirmation',
          title: 'modal-header-institutional institutional-confirmation__header',
          actions: 'modal-footer-institutional institutional-confirmation__footer',
          confirmButton: 'modal-action-icon modal-action-icon--primary'
        },
        showLoaderOnConfirm: true,
        didOpen: () => {
          const toggleNew = document.getElementById('toggle-new-pw');
          const toggleConfirm = document.getElementById('toggle-confirm-pw');
          const newPwInput = document.getElementById('swal-new-password') as HTMLInputElement;
          const confirmPwInput = document.getElementById('swal-confirm-password') as HTMLInputElement;

          const eyeOpen = renderActionIconSvg('show-password');

          const eyeClosed = renderActionIconSvg('hide-password');

          toggleNew?.addEventListener('click', () => {
            const isPassword = newPwInput.type === 'password';
            newPwInput.type = isPassword ? 'text' : 'password';
            toggleNew.innerHTML = isPassword ? eyeClosed : eyeOpen;
            toggleNew.setAttribute('aria-label', isPassword ? 'Ocultar contraseña' : 'Mostrar contraseña');
            toggleNew.title = isPassword ? 'Ocultar contraseña' : 'Mostrar contraseña';
          });

          toggleConfirm?.addEventListener('click', () => {
            const isPassword = confirmPwInput.type === 'password';
            confirmPwInput.type = isPassword ? 'text' : 'password';
            toggleConfirm.innerHTML = isPassword ? eyeClosed : eyeOpen;
            toggleConfirm.setAttribute('aria-label', isPassword ? 'Ocultar contraseña' : 'Mostrar contraseña');
            toggleConfirm.title = isPassword ? 'Ocultar contraseña' : 'Mostrar contraseña';
          });

          const confirmButton = document.querySelector<HTMLButtonElement>('.swal2-confirm');
          if (confirmButton) {
            confirmButton.type = 'button';
            confirmButton.title = 'Actualizar contraseña';
          }
        },
        preConfirm: () => {
          const newPassword = (document.getElementById('swal-new-password') as HTMLInputElement).value;
          const confirmPassword = (document.getElementById('swal-confirm-password') as HTMLInputElement).value;

          if (!newPassword || newPassword.length < 8) {
            Swal.default.showValidationMessage('La nueva contraseña debe tener al menos 8 caracteres.');
            return false;
          }
          if (newPassword !== confirmPassword) {
            Swal.default.showValidationMessage('Las contraseñas no coinciden.');
            return false;
          }
          if (newPassword === passwordActual) {
            Swal.default.showValidationMessage('La nueva contraseña no puede ser igual a la provisional.');
            return false;
          }

          return this.auth.cambiarPassword(passwordActual, newPassword).toPromise()
            .then(
              response => {
                if (!response?.success) {
                  throw new Error(response?.mensaje || 'Error al actualizar la contraseña.');
                }
                return { success: true, newPassword };
              },
              error => {
                Swal.default.showValidationMessage(mensajeUsuarioSeguro(error?.error?.mensaje, 'No fue posible actualizar la contraseña. Inténtelo nuevamente.'));
                return false;
              }
            );
        }
      }).then((result) => {
        if (result.isConfirmed && result.value) {
          void this.notification.notify({
            title: 'Contraseña actualizada',
            message: 'Su contraseña ha sido cambiada con éxito. Iniciando sesión...',
            icon: 'success',
            confirmIcon: 'confirm',
            confirmVariant: 'success'
          }).then(() => {
            const nuevaPass = (result.value as any).newPassword;
            const email = this.form.value.email;

            this.cargando.set(true);
            this.auth.login({ email, password: nuevaPass }).subscribe({
              next: () => {
                this.cargando.set(false);
                this.router.navigate(['/home']);
              },
              error: () => {
                this.cargando.set(false);
                this.auth.logout();
              }
            });
          });
        }
      });
    });
  }

  abrirRecuperacionPassword() {
    import('sweetalert2').then(Swal => {
      Swal.default.fire({
        allowOutsideClick: false,
        title: `<span class="modal-header-icon" aria-hidden="true">${renderActionIconSvg('reset-password')}</span><span class="institutional-confirmation__copy"><span data-modal-eyebrow>Acceso a la cuenta</span><span class="institutional-confirmation__heading">Recuperar contraseña</span><span class="institutional-confirmation__message">Ingrese su correo electrónico institucional para enviarle una clave provisional.</span></span>`,
        input: 'email',
        inputPlaceholder: 'ejemplo@ihss.hn',
        showCancelButton: true,
        buttonsStyling: false,
        confirmButtonText: renderActionIconSvg('reset-password'),
        cancelButtonText: renderActionIconSvg('cancel'),
        confirmButtonAriaLabel: 'Enviar clave provisional',
        cancelButtonAriaLabel: 'Cancelar recuperación de contraseña',
        customClass: {
          container: 'modal-backdrop-overlay institutional-confirmation-overlay',
          popup: 'modal-container-card modal-size-md institutional-confirmation',
          title: 'modal-header-institutional institutional-confirmation__header',
          actions: 'modal-footer-institutional institutional-confirmation__footer',
          confirmButton: 'modal-action-icon modal-action-icon--primary',
          cancelButton: 'modal-action-icon modal-action-icon--neutral'
        },
        showLoaderOnConfirm: true,
        didOpen: popup => {
          const confirmButton = popup.querySelector<HTMLButtonElement>('.swal2-confirm');
          const cancelButton = popup.querySelector<HTMLButtonElement>('.swal2-cancel');
          if (confirmButton) {
            confirmButton.type = 'button';
            confirmButton.disabled = false;
            confirmButton.title = 'Enviar clave provisional';
          }
          if (cancelButton) {
            cancelButton.type = 'button';
            cancelButton.disabled = false;
            cancelButton.title = 'Cancelar recuperación de contraseña';
          }
        },
        preConfirm: (email) => {
          if (!email) {
            Swal.default.showValidationMessage('El correo electrónico es requerido.');
            return false;
          }
          return this.auth.recuperarPassword(email).toPromise()
            .then(
              response => {
                if (!response?.success) {
                  throw new Error(response?.mensaje || 'Error al enviar el correo.');
                }
                return response;
              },
              error => {
                Swal.default.showValidationMessage(mensajeUsuarioSeguro(error?.error?.mensaje, 'No fue posible procesar la solicitud. Inténtelo nuevamente.'));
                return false;
              }
            );
        }
      }).then((result) => {
        if (result.isConfirmed && result.value) {
          void this.notification.notify({
            title: 'Correo enviado',
            message: result.value.mensaje || 'Se ha enviado una clave provisional a su correo electrónico.',
            icon: 'success',
            confirmIcon: 'confirm',
            confirmVariant: 'success'
          });
        }
      });
    });
  }

  get emailCtrl()    { return this.form.get('email')!; }
  get passwordCtrl() { return this.form.get('password')!; }
}
