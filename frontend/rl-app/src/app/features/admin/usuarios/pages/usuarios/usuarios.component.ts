import { ChangeDetectionStrategy, Component, OnInit, OnDestroy, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { Subscription } from 'rxjs';
import { UsuarioInfo as UsuarioInfoDto } from '../../../../../core/auth/auth.models';
import { CatalogoService } from '../../../../../core/configuration/catalogo.service';
import { environment } from '../../../../../../environments/environment';
import { Rol, Dominio, Modulo } from '../../../../../core/configuration/catalogo.models';
import { ActiveDirectorioService } from '../../data-access/active-directorio.service';
import { ResultadoValidacionAd } from '../../models/active-directorio.models';

type EstadoAd = 'idle' | 'verificando' | 'valido' | 'no-existe' | 'bloqueado' | 'inactivo' | 'error';

import { ActionIconComponent } from '../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { DataPaginationComponent } from '../../../../../shared/components/data-pagination/data-pagination.component';
import { PageSizeSelectorComponent } from '../../../../../shared/components/page-size-selector/page-size-selector.component';
import { createHttpErrorScopeContext } from '../../../../../core/http/http-error-scope';
import { CONFIRMACION_CAMBIOS_HEADER } from '../../../../../core/interceptors/confirmacion-cambios.interceptor';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { mensajeErrorHttpUsuario, mensajeUsuarioSeguro, resumenErrorTecnico, textoUsuarioSeguro } from '../../../../../shared/notification/user-message.util';
import { SortableTableHeaderComponent, SortDirection } from '../../../../../shared/components/sortable-table-header/sortable-table-header.component';

@Component({
  selector:    'app-usuarios',
  standalone:  true,
  imports:     [ActionIconComponent, DataPaginationComponent, PageSizeSelectorComponent, SortableTableHeaderComponent, InstitutionalTooltipDirective, CommonModule, FormsModule, ReactiveFormsModule],
  templateUrl: './usuarios.component.html',
  changeDetection: ChangeDetectionStrategy.Eager
})
export class UsuariosComponent implements OnInit, OnDestroy {
  protected readonly Math = Math;
  usuarios     = signal<UsuarioInfoDto[]>([]);
  totalRegistros = signal(0);
  paginaActual = signal(1);
  registrosPorPagina = signal(25);
  buscar = signal('');
  totalPaginas = computed(() => this.totalRegistros() === 0 ? 0 : Math.ceil(this.totalRegistros() / this.registrosPorPagina()));
  roles        = signal<Rol[]>([]);
  cargando     = signal(true);
  mostrarForm  = signal(false);
  guardando    = signal(false);
  errorGuardar = signal<string | null>(null);
  errorListado = signal<string | null>(null);
  errorCatalogos = signal<string | null>(null);
  orden = signal('id');
  direccion = signal<SortDirection>('asc');
  
  editando             = signal(false);
  usuarioUidParaEditar = signal<string | null>(null);

  listaDominios = signal<Dominio[]>([]);
  listaModulos = signal<Modulo[]>([]);

  // Estado de la validación AD
  estadoAd   = signal<EstadoAd>('idle');
  resultadoAd = signal<ResultadoValidacionAd | null>(null);

  form!: FormGroup;

  private subs = new Subscription();
  private secuenciaCarga = 0;

  constructor(
    private http: HttpClient,
    private cat:  CatalogoService,
    private fb:   FormBuilder,
    private ad:   ActiveDirectorioService,
    private confirmation: InstitutionalConfirmationService,
    private readonly notification: InstitutionalNotificationService
  ) {}

  ngOnInit() {
    this.construirForm();
    this.cargar();
    this.cat.roles().subscribe(r => this.roles.set(r));
    this.cat.dominios().subscribe({
      next:  d => {
        this.listaDominios.set(d);
      },
      error: e => {
        console.error('Error cargando dominios:', resumenErrorTecnico(e));
        const mensaje = 'Error al cargar la lista de dominios.';
        this.errorCatalogos.set(mensaje);
        void this.notification.notify({ title: 'No se pudieron cargar los dominios', message: mensaje, icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
      }
    });
    this.cat.modulos('local').subscribe({
      next: m => this.listaModulos.set(m),
      error: e => {
        console.error('Error cargando módulos:', resumenErrorTecnico(e));
        const mensaje = 'Error al cargar los módulos del sistema.';
        this.errorCatalogos.set(mensaje);
        void this.notification.notify({ title: 'No se pudieron cargar los módulos', message: mensaje, icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
      }
    });
  }

  ngOnDestroy() {
    this.subs.unsubscribe();
  }

  construirForm() {
    this.form = this.fb.group({
      nombre:          ['', Validators.required],
      apellido:        ['', Validators.required],
      email:           ['', [Validators.required, Validators.email]],
      password:        [''],
      rolId:           [null, Validators.required],
      esUsuarioDominio: [0],
      usuarioDominio:  [''],
      dominioId:       [null],
      modulosIds:      [[], [Validators.required, Validators.minLength(1)]]
    });

    // Si el checkbox se marca: campo requerido + dispara validación AD al escribir
    this.form.get('esUsuarioDominio')?.valueChanges.subscribe(val => {
      const ctrl = this.form.get('usuarioDominio');
      const dominioCtrl = this.form.get('dominioId');
      const passwordCtrl = this.form.get('password');

      if (Number(val) === 1) {
        ctrl?.setValidators([Validators.required]);
        dominioCtrl?.setValidators([Validators.required]);
        passwordCtrl?.clearValidators();
        passwordCtrl?.setValue('');
      } else {
        ctrl?.clearValidators();
        ctrl?.setValue('');
        dominioCtrl?.clearValidators();
        dominioCtrl?.setValue(null);
        passwordCtrl?.clearValidators();
        this.estadoAd.set('idle');
        this.resultadoAd.set(null);
      }
      ctrl?.updateValueAndValidity();
      dominioCtrl?.updateValueAndValidity();
      passwordCtrl?.updateValueAndValidity();
    });
  }

  validarAd() {
    if (!this.esDominio) return;
    const valor = (this.form.get('usuarioDominio')?.value ?? '').trim();
    if (valor.length < 2) {
      this.estadoAd.set('idle');
      this.resultadoAd.set(null);
      return;
    }
    const domId = this.form.get('dominioId')?.value;
    const dom = this.listaDominios().find(d => d.domId === Number(domId));
    const dominioNombre = dom ? dom.domNombre : '';
    this.estadoAd.set('verificando');
    this.ad.validarUsuario(valor, dominioNombre).subscribe({
      next: resp => {
        const d = resp.datos;
        this.resultadoAd.set(d);
        if (!d.existe)        this.estadoAd.set('no-existe');
        else if (d.bloqueado) this.estadoAd.set('bloqueado');
        else if (!d.activo)   this.estadoAd.set('inactivo');
        else                  this.estadoAd.set('valido');

        const ctrl = this.form.get('usuarioDominio');
        if (d.existe && !d.bloqueado && d.activo) ctrl?.setErrors(null);
        else ctrl?.setErrors({ adInvalido: true });
      },
      error: () => {
        this.estadoAd.set('error');
        this.resultadoAd.set(null);
      }
    });
  }

  get esDominio(): boolean {
    return Number(this.form.get('esUsuarioDominio')?.value) === 1;
  }

  cargar() {
    const solicitudId = ++this.secuenciaCarga;
    this.cargando.set(true);
    this.errorListado.set(null);
    this.http.get<{ success: boolean; datos: { items: UsuarioInfoDto[]; pagina: number; tamanoPagina: number; totalRegistros: number; totalPaginas: number } }>(`${environment.apiUrl}/auth/usuarios/paginado`, {
      params: { pagina: this.paginaActual(), tamanoPagina: this.registrosPorPagina(), buscar: this.buscar(), orden: this.orden(), direccion: this.direccion() },
      context: createHttpErrorScopeContext('local')
    })
      .subscribe({
        next:  r => { if (solicitudId !== this.secuenciaCarga) return; this.usuarios.set(r.datos.items); this.totalRegistros.set(r.datos.totalRegistros); this.paginaActual.set(r.datos.pagina); this.cargando.set(false); },
        error: (err) => {
          if (solicitudId !== this.secuenciaCarga) return;
          this.usuarios.set([]);
          this.totalRegistros.set(0);
          const mensaje = mensajeErrorHttpUsuario(err, 'No se pudo cargar el listado de usuarios.');
          this.errorListado.set(mensaje);
          void this.notification.notify({ title: 'No se pudo cargar el listado de usuarios', message: mensaje, icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
          this.cargando.set(false);
        }
      });
  }

  cambiarBusqueda(valor: string): void {
    this.buscar.set(valor);
    this.paginaActual.set(1);
    this.cargar();
  }

  limpiarFiltros(): void {
    if (!this.buscar()) return;
    this.buscar.set('');
    this.paginaActual.set(1);
    this.cargar();
  }

  cambiarPagina(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginas()) return;
    this.paginaActual.set(pagina);
    this.cargar();
  }

  cambiarRegistrosPorPagina(valor: number): void {
    if (![10, 25, 50].includes(Number(valor))) return;
    this.registrosPorPagina.set(Number(valor));
    this.paginaActual.set(1);
    this.cargar();
  }

  ordenar(columna: string): void {
    if (this.orden() === columna) this.direccion.set(this.direccion() === 'asc' ? 'desc' : 'asc');
    else { this.orden.set(columna); this.direccion.set('asc'); }
    this.paginaActual.set(1);
    this.cargar();
  }

  cancelar() {
    this.mostrarForm.set(false);
    this.editando.set(false);
    this.usuarioUidParaEditar.set(null);
    this.form.reset({ esUsuarioDominio: 0, modulosIds: [] });
    this.estadoAd.set('idle');
    this.resultadoAd.set(null);
  }

  prepararEdicion(u: UsuarioInfoDto) {
    this.editando.set(true);
    this.usuarioUidParaEditar.set(u.uid);
    this.mostrarForm.set(true);

    this.form.patchValue({
      nombre:           u.nombre,
      apellido:         u.apellido,
      email:            u.email,
      rolId:            u.rolId,
      esUsuarioDominio: u.esUsuarioDominio,
      usuarioDominio:   u.usuarioDominio,
      dominioId:        u.dominioId,
      modulosIds:       u.modulosIds || []
    });

    this.form.get('password')?.clearValidators();
    this.form.get('password')?.updateValueAndValidity();

    if (u.esUsuarioDominio === 1) {
      this.estadoAd.set('valido');
    }
  }

  prepararNuevo() {
    this.editando.set(false);
    this.usuarioUidParaEditar.set(null);
    this.mostrarForm.set(true);
    this.form.reset({ esUsuarioDominio: 0, modulosIds: [] });
    
    this.form.get('password')?.clearValidators();
    this.form.get('password')?.updateValueAndValidity();
    
    this.estadoAd.set('idle');
  }

  async guardar(): Promise<void> {
    if (this.guardando()) return;
    if (this.esDominio && (this.estadoAd() === 'verificando' || this.estadoAd() === 'no-existe' || this.estadoAd() === 'bloqueado' || this.estadoAd() === 'inactivo')) {
      return;
    }
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.errorGuardar.set(null);

    const confirmado = await this.confirmation.confirm({
      title: this.editando() ? 'Guardar cambios del usuario' : 'Registrar usuario',
      message: this.editando()
        ? 'Se actualizarán los datos, rol y permisos del usuario seleccionado.'
        : 'Se registrará el nuevo usuario con los permisos diligenciados.',
      confirmLabel: 'Sí, guardar',
      cancelLabel: 'Cancelar',
      confirmIcon: 'save',
      confirmVariant: 'primary'
    });
    if (!confirmado) return;

    this.guardando.set(true);

    const requestOptions = {
      context: createHttpErrorScopeContext('local'),
      headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' }
    };
    const obs = this.editando()
        ? this.http.put<{ success: boolean; mensaje: string }>(`${environment.apiUrl}/auth/usuarios/${this.usuarioUidParaEditar()}`, this.form.value, requestOptions)
        : this.http.post<{ success: boolean; mensaje: string }>(`${environment.apiUrl}/auth/usuarios`, this.form.value, requestOptions);

    obs.subscribe({
      next:  () => {
        this.cancelar();
        this.cargar();
        this.guardando.set(false);
      },
      error: (err) => {
        this.guardando.set(false);
        const errorData = err?.error;
        const erroresValidacion = Array.isArray(errorData?.errores)
          ? errorData.errores
              .map((mensaje: unknown): string | null => textoUsuarioSeguro(mensaje))
              .filter((mensaje: string | null): mensaje is string => mensaje !== null)
          : [];
        const detalle = erroresValidacion.length > 0 ? erroresValidacion.join(', ') : errorData?.mensaje;
        const msg = mensajeUsuarioSeguro(detalle, 'No se pudo guardar el usuario.');

        this.errorGuardar.set(msg);
        void this.notification.notify({
          title: 'No se pudo guardar el usuario',
          message: msg,
          icon: 'error',
          confirmIcon: 'cancel',
          confirmVariant: 'danger'
        });
      }
    });
  }

  reiniciarPassword(u: UsuarioInfoDto) {
    void this.confirmation.confirm({
      title: '¿Reiniciar contraseña?',
      message: `Se generará una nueva contraseña provisional y se enviará por correo electrónico a ${u.email}.`,
      icon: 'warning',
      confirmLabel: 'Sí, reiniciar',
      cancelLabel: 'Cancelar',
      confirmIcon: 'lock',
      confirmVariant: 'primary'
    }).then(confirmed => {
      if (!confirmed) return;
      void this.notification.showLoading('Procesando reinicio', 'Por favor, espere mientras se genera la nueva clave provisional.');
      this.http.post<{ success: boolean; mensaje: string }>(
            `${environment.apiUrl}/auth/recuperar-password`,
            { email: u.email },
            {
              context: createHttpErrorScopeContext('local'),
              headers: { [CONFIRMACION_CAMBIOS_HEADER]: '1' }
            }).subscribe({
            next: (resp) => {
              this.notification.closeLoading();
              void this.notification.notify({ title: 'Contraseña reiniciada', message: 'Se ha enviado la nueva clave provisional al correo electrónico del usuario.', icon: 'success', confirmIcon: 'confirm', confirmVariant: 'success' });
            },
            error: (err) => {
              this.notification.closeLoading();
              void this.notification.notify({ title: 'No se pudo reiniciar la contraseña', message: mensajeErrorHttpUsuario(err, 'No se pudo reiniciar la contraseña.'), icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
            }
          });
    });
  }

  ctrl(name: string) { return this.form.get(name)!; }
  esInvalido(name: string) { const c = this.ctrl(name); return c.invalid && c.touched; }

  onModuloChange(modId: number, event: Event) {
    const checked = (event.target as HTMLInputElement).checked;
    const ctrl = this.form.get('modulosIds');
    const currentIds: number[] = ctrl?.value || [];
    if (checked) {
      if (!currentIds.includes(modId)) {
        ctrl?.setValue([...currentIds, modId]);
      }
    } else {
      ctrl?.setValue(currentIds.filter(id => id !== modId));
    }
    ctrl?.markAsTouched();
    ctrl?.updateValueAndValidity();
  }

  isModuloSelected(modId: number): boolean {
    const ids: number[] = this.form.get('modulosIds')?.value || [];
    return ids.includes(modId);
  }
}
