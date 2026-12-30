import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActionIconComponent } from '../../../../../shared/components/action-icon/action-icon.component';
import { DataPaginationComponent } from '../../../../../shared/components/data-pagination/data-pagination.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { PageSizeSelectorComponent } from '../../../../../shared/components/page-size-selector/page-size-selector.component';
import { SortDirection, SortableTableHeaderComponent } from '../../../../../shared/components/sortable-table-header/sortable-table-header.component';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { mensajeErrorHttpUsuario } from '../../../../../shared/notification/user-message.util';
import { RolesService } from '../../data-access/roles.service';
import { EstadoRolFiltro, RolResumen, RolUsuarioAsociado } from '../../models/roles.models';

@Component({
  selector: 'app-roles-institucionales',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    ActionIconComponent,
    DataPaginationComponent,
    PageSizeSelectorComponent,
    SortableTableHeaderComponent,
    InstitutionalTooltipDirective
  ],
  templateUrl: './roles.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class RolesComponent implements OnInit {
  private readonly rolesService = inject(RolesService);
  private readonly fb = inject(FormBuilder);
  private readonly confirmation = inject(InstitutionalConfirmationService);
  private readonly notification = inject(InstitutionalNotificationService);

  readonly roles = signal<RolResumen[]>([]);
  readonly totalRegistros = signal(0);
  readonly paginaActual = signal(1);
  readonly registrosPorPagina = signal(25);
  readonly buscar = signal('');
  readonly estadoFiltro = signal<EstadoRolFiltro>('todos');
  readonly orden = signal('nombre');
  readonly direccion = signal<SortDirection>('asc');
  readonly totalPaginas = computed(() =>
    this.totalRegistros() === 0 ? 0 : Math.ceil(this.totalRegistros() / this.registrosPorPagina())
  );

  readonly cargando = signal(true);
  readonly errorListado = signal<string | null>(null);

  // Modal Crear / Editar
  readonly mostrarModalForm = signal(false);
  readonly editando = signal(false);
  readonly rolEnEdicion = signal<RolResumen | null>(null);
  readonly guardando = signal(false);
  readonly errorGuardar = signal<string | null>(null);

  // Modal Usuarios Asociados
  readonly mostrarModalUsuarios = signal(false);
  readonly rolConsultaUsuarios = signal<RolResumen | null>(null);
  readonly usuariosAsociados = signal<RolUsuarioAsociado[]>([]);
  readonly cargandoUsuarios = signal(false);
  readonly errorUsuarios = signal<string | null>(null);

  readonly operandoRolId = signal<number | null>(null);

  form!: FormGroup;
  private secuenciaCarga = 0;

  ngOnInit(): void {
    this.form = this.fb.group({
      rolNombre: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(50)]],
      rolDescripcion: ['', [Validators.maxLength(200)]]
    });
    this.cargar();
  }

  cargar(): void {
    const solicitudId = ++this.secuenciaCarga;
    this.cargando.set(true);
    this.errorListado.set(null);

    this.rolesService.listar({
      pagina: this.paginaActual(),
      tamanoPagina: this.registrosPorPagina(),
      buscar: this.buscar(),
      estado: this.estadoFiltro(),
      orden: this.orden(),
      direccion: this.direccion()
    }).subscribe({
      next: res => {
        if (solicitudId !== this.secuenciaCarga) return;
        this.roles.set(res.items);
        this.totalRegistros.set(res.totalRegistros);
        this.paginaActual.set(res.pagina);
        this.cargando.set(false);
      },
      error: err => {
        if (solicitudId !== this.secuenciaCarga) return;
        this.roles.set([]);
        this.totalRegistros.set(0);
        this.errorListado.set(mensajeErrorHttpUsuario(err, 'No se pudo cargar el listado de roles institucionales.'));
        this.cargando.set(false);
      }
    });
  }

  cambiarBusqueda(valor: string): void {
    this.buscar.set(valor);
    this.paginaActual.set(1);
    this.cargar();
  }

  cambiarEstadoFiltro(valor: EstadoRolFiltro): void {
    this.estadoFiltro.set(valor);
    this.paginaActual.set(1);
    this.cargar();
  }

  limpiarFiltros(): void {
    if (!this.buscar().trim() && this.estadoFiltro() === 'todos') return;
    this.buscar.set('');
    this.estadoFiltro.set('todos');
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
    if (this.orden() === columna) {
      this.direccion.set(this.direccion() === 'asc' ? 'desc' : 'asc');
    } else {
      this.orden.set(columna);
      this.direccion.set('asc');
    }
    this.paginaActual.set(1);
    this.cargar();
  }

  abrirCrear(): void {
    this.editando.set(false);
    this.rolEnEdicion.set(null);
    this.errorGuardar.set(null);
    this.form.reset({ rolNombre: '', rolDescripcion: '' });
    this.form.get('rolNombre')?.enable();
    this.mostrarModalForm.set(true);
  }

  abrirEditar(rol: RolResumen): void {
    this.editando.set(true);
    this.rolEnEdicion.set(rol);
    this.errorGuardar.set(null);
    this.form.reset({
      rolNombre: rol.rolNombre,
      rolDescripcion: rol.rolDescripcion ?? ''
    });
    if (rol.esReservado) {
      this.form.get('rolNombre')?.disable();
    } else {
      this.form.get('rolNombre')?.enable();
    }
    this.mostrarModalForm.set(true);
  }

  cerrarModalForm(): void {
    this.mostrarModalForm.set(false);
    this.editando.set(false);
    this.rolEnEdicion.set(null);
    this.errorGuardar.set(null);
    this.form.get('rolNombre')?.enable();
    this.form.reset({ rolNombre: '', rolDescripcion: '' });
  }

  esInvalido(campo: string): boolean {
    const ctrl = this.form.get(campo);
    return !!ctrl && ctrl.invalid && (ctrl.dirty || ctrl.touched);
  }

  async guardar(): Promise<void> {
    if (this.guardando()) return;
    const raw = this.form.getRawValue() as { rolNombre: string; rolDescripcion: string };
    const nombre = (raw.rolNombre ?? '').trim();
    const descripcion = (raw.rolDescripcion ?? '').trim();

    if (this.form.invalid || nombre.length < 2 || nombre.length > 50 || descripcion.length > 200) {
      this.form.markAllAsTouched();
      return;
    }

    this.errorGuardar.set(null);
    const actual = this.rolEnEdicion();
    const confirmado = await this.confirmation.confirm({
      title: this.editando() ? 'Guardar cambios del rol' : 'Crear rol institucional',
      message: this.editando()
        ? `Se actualizará la información del rol «${actual?.rolNombre ?? nombre}».`
        : `Se registrará el rol institucional «${nombre}» en estado activo.`,
      confirmLabel: 'Sí, guardar',
      cancelLabel: 'Cancelar',
      confirmIcon: 'save',
      confirmVariant: 'primary'
    });
    if (!confirmado) return;

    this.guardando.set(true);
    const esEdicion = this.editando() && !!actual;
    const payload = {
      rolNombre: actual?.esReservado ? actual.rolNombre : nombre,
      rolDescripcion: descripcion || null
    };
    const obs = esEdicion && actual
      ? this.rolesService.actualizar(actual.rolId, payload)
      : this.rolesService.crear(payload);

    obs.subscribe({
      next: resp => {
        this.guardando.set(false);
        this.cerrarModalForm();
        this.cargar();
        void this.notification.notify({
          title: esEdicion ? 'Rol actualizado' : 'Rol creado',
          message: resp.mensaje || 'Operación completada exitosamente.',
          icon: 'success',
          confirmIcon: 'confirm',
          confirmVariant: 'primary'
        });
      },
      error: err => {
        this.guardando.set(false);
        this.errorGuardar.set(mensajeErrorHttpUsuario(err, 'No se pudo guardar el rol institucional.'));
      }
    });
  }

  puedeDesactivar(rol: RolResumen): boolean {
    return !rol.esReservado && rol.rolActivo && rol.usuariosActivos === 0;
  }

  motivoNoDesactivar(rol: RolResumen): string {
    if (rol.esReservado) return 'El rol institucional ADMINISTRADOR no puede desactivarse.';
    if (rol.usuariosActivos > 0) return `No puede desactivarse mientras tenga ${rol.usuariosActivos} usuario(s) activo(s).`;
    return 'Desactivar rol';
  }

  puedeEliminar(rol: RolResumen): boolean {
    return !rol.esReservado && rol.totalUsuarios === 0;
  }

  motivoNoEliminar(rol: RolResumen): string {
    if (rol.esReservado) return 'El rol institucional ADMINISTRADOR no puede eliminarse.';
    if (rol.totalUsuarios > 0) return `No puede eliminarse porque tiene ${rol.totalUsuarios} usuario(s) asociado(s).`;
    return 'Eliminar rol';
  }

  async cambiarEstado(rol: RolResumen, activar: boolean): Promise<void> {
    if (this.operandoRolId() !== null) return;
    if (!activar && !this.puedeDesactivar(rol)) return;

    const confirmado = await this.confirmation.confirm({
      title: activar ? 'Activar rol institucional' : 'Desactivar rol institucional',
      message: activar
        ? `El rol «${rol.rolNombre}» volverá a estar disponible para asignación en Usuarios del Sistema.`
        : `El rol «${rol.rolNombre}» dejará de estar disponible para nuevas asignaciones.`,
      confirmLabel: activar ? 'Sí, activar' : 'Sí, desactivar',
      cancelLabel: 'Cancelar',
      confirmIcon: activar ? 'activate' : 'deactivate',
      confirmVariant: activar ? 'primary' : 'danger'
    });
    if (!confirmado) return;

    this.operandoRolId.set(rol.rolId);
    this.rolesService.cambiarEstado(rol.rolId, activar).subscribe({
      next: resp => {
        this.operandoRolId.set(null);
        this.cargar();
        void this.notification.notify({
          title: activar ? 'Rol activado' : 'Rol desactivado',
          message: resp.mensaje,
          icon: 'success',
          confirmIcon: 'confirm',
          confirmVariant: 'primary'
        });
      },
      error: err => {
        this.operandoRolId.set(null);
        void this.notification.notify({
          title: 'No se pudo actualizar el estado del rol',
          message: mensajeErrorHttpUsuario(err, 'Ocurrió un error al actualizar el estado del rol.'),
          icon: 'error',
          confirmIcon: 'cancel',
          confirmVariant: 'danger'
        });
      }
    });
  }

  async eliminar(rol: RolResumen): Promise<void> {
    if (this.operandoRolId() !== null || !this.puedeEliminar(rol)) return;

    const confirmado = await this.confirmation.confirm({
      title: 'Eliminar rol institucional',
      message: `¿Desea eliminar definitivamente el rol «${rol.rolNombre}»? Esta operación solo procede porque no tiene usuarios asociados y quedará registrada en auditoría.`,
      confirmLabel: 'Sí, eliminar',
      cancelLabel: 'Cancelar',
      confirmIcon: 'delete',
      confirmVariant: 'danger'
    });
    if (!confirmado) return;

    this.operandoRolId.set(rol.rolId);
    this.rolesService.eliminar(rol.rolId).subscribe({
      next: resp => {
        this.operandoRolId.set(null);
        this.cargar();
        void this.notification.notify({
          title: 'Rol eliminado',
          message: resp.mensaje,
          icon: 'success',
          confirmIcon: 'confirm',
          confirmVariant: 'primary'
        });
      },
      error: err => {
        this.operandoRolId.set(null);
        void this.notification.notify({
          title: 'No se pudo eliminar el rol',
          message: mensajeErrorHttpUsuario(err, 'Ocurrió un error al eliminar el rol.'),
          icon: 'error',
          confirmIcon: 'cancel',
          confirmVariant: 'danger'
        });
      }
    });
  }

  abrirUsuariosAsociados(rol: RolResumen): void {
    this.rolConsultaUsuarios.set(rol);
    this.usuariosAsociados.set([]);
    this.errorUsuarios.set(null);
    this.cargandoUsuarios.set(true);
    this.mostrarModalUsuarios.set(true);

    this.rolesService.obtenerUsuariosAsociados(rol.rolId).subscribe({
      next: lista => {
        this.usuariosAsociados.set(lista);
        this.cargandoUsuarios.set(false);
      },
      error: err => {
        this.errorUsuarios.set(mensajeErrorHttpUsuario(err, 'No se pudieron consultar los usuarios asociados al rol.'));
        this.cargandoUsuarios.set(false);
      }
    });
  }

  cerrarModalUsuarios(): void {
    this.mostrarModalUsuarios.set(false);
    this.rolConsultaUsuarios.set(null);
    this.usuariosAsociados.set([]);
    this.errorUsuarios.set(null);
  }
}
