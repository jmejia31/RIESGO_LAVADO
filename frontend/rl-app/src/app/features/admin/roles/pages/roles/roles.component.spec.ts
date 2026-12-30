import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { RolesService } from '../../data-access/roles.service';
import { RolResumen, RolUsuarioAsociado } from '../../models/roles.models';
import { RolesComponent } from './roles.component';

const ROLES_FIXTURE: RolResumen[] = [
  {
    rolId: 1,
    rolNombre: 'ADMINISTRADOR',
    rolDescripcion: 'Acceso total al sistema',
    rolActivo: true,
    rolFechaCreacion: '2026-01-01T00:00:00Z',
    totalUsuarios: 3,
    usuariosActivos: 3,
    usuariosInactivos: 0,
    esReservado: true
  },
  {
    rolId: 2,
    rolNombre: 'SUPERVISOR',
    rolDescripcion: 'Supervisión operativa',
    rolActivo: true,
    rolFechaCreacion: '2026-01-01T00:00:00Z',
    totalUsuarios: 0,
    usuariosActivos: 0,
    usuariosInactivos: 0,
    esReservado: false
  },
  {
    rolId: 3,
    rolNombre: 'ANALISTA',
    rolDescripcion: 'Análisis operativo',
    rolActivo: true,
    rolFechaCreacion: '2026-01-01T00:00:00Z',
    totalUsuarios: 2,
    usuariosActivos: 2,
    usuariosInactivos: 0,
    esReservado: false
  }
];

function setup(overrides?: { confirmResult?: boolean }) {
  const listar = vi.fn().mockReturnValue(of({
    items: ROLES_FIXTURE,
    pagina: 1,
    tamanoPagina: 25,
    totalRegistros: ROLES_FIXTURE.length,
    totalPaginas: 1
  }));
  const crear = vi.fn().mockReturnValue(of({ rolId: 4, mensaje: 'Rol institucional creado correctamente.' }));
  const actualizar = vi.fn().mockReturnValue(of({ mensaje: 'Rol institucional actualizado correctamente.' }));
  const cambiarEstado = vi.fn().mockReturnValue(of({ mensaje: 'Rol institucional desactivado correctamente.' }));
  const eliminar = vi.fn().mockReturnValue(of({ mensaje: 'Rol institucional eliminado correctamente.' }));
  const obtenerUsuariosAsociados = vi.fn().mockReturnValue(of<RolUsuarioAsociado[]>([
    {
      uid: 'usr-hash-10',
      nombre: 'Ana',
      apellido: 'López',
      email: 'ana.lopez@ihss.local',
      activo: true,
      esUsuarioDominio: 1,
      dominio: 'IHSS'
    }
  ]));
  const confirm = vi.fn().mockResolvedValue(overrides?.confirmResult ?? true);
  const notify = vi.fn().mockResolvedValue(undefined);

  TestBed.configureTestingModule({
    imports: [RolesComponent],
    providers: [
      {
        provide: RolesService,
        useValue: { listar, crear, actualizar, cambiarEstado, eliminar, obtenerUsuariosAsociados }
      },
      { provide: InstitutionalConfirmationService, useValue: { confirm } },
      { provide: InstitutionalNotificationService, useValue: { notify } }
    ]
  });

  const fixture = TestBed.createComponent(RolesComponent);
  fixture.detectChanges();

  return {
    fixture,
    component: fixture.componentInstance,
    listar,
    crear,
    actualizar,
    cambiarEstado,
    eliminar,
    obtenerUsuariosAsociados,
    confirm,
    notify
  };
}

describe('RolesComponent (Gestor de Roles Institucionales)', () => {
  it('carga el listado inicial, aplica búsqueda automática, filtro por estado y limpieza de filtros', () => {
    const { component, listar } = setup();

    expect(listar).toHaveBeenCalledTimes(1);
    expect(component.roles()).toHaveLength(3);

    component.cambiarBusqueda('SUPERVISOR');
    expect(listar).toHaveBeenLastCalledWith(expect.objectContaining({
      buscar: 'SUPERVISOR',
      estado: 'todos',
      pagina: 1
    }));

    component.cambiarEstadoFiltro('inactivos');
    expect(listar).toHaveBeenLastCalledWith(expect.objectContaining({
      buscar: 'SUPERVISOR',
      estado: 'inactivos',
      pagina: 1
    }));

    component.limpiarFiltros();
    expect(component.buscar()).toBe('');
    expect(component.estadoFiltro()).toBe('todos');
    expect(listar).toHaveBeenLastCalledWith(expect.objectContaining({
      buscar: '',
      estado: 'todos',
      pagina: 1
    }));
  });

  it('protege el nombre del rol reservado ADMINISTRADOR y permite editar su descripción', async () => {
    const { component, actualizar, confirm, notify } = setup();

    component.abrirEditar(ROLES_FIXTURE[0]);
    expect(component.form.get('rolNombre')?.disabled).toBe(true);
    expect(component.puedeDesactivar(ROLES_FIXTURE[0])).toBe(false);
    expect(component.puedeEliminar(ROLES_FIXTURE[0])).toBe(false);

    component.form.patchValue({ rolDescripcion: 'Descripción actualizada del administrador' });
    await component.guardar();

    expect(confirm).toHaveBeenCalledOnce();
    expect(actualizar).toHaveBeenCalledWith(1, {
      rolNombre: 'ADMINISTRADOR',
      rolDescripcion: 'Descripción actualizada del administrador'
    });
    expect(notify).toHaveBeenCalledWith(expect.objectContaining({ title: 'Rol actualizado' }));
  });

  it('crea un rol nuevo con confirmación institucional única y recarga el listado', async () => {
    const { component, crear, listar, confirm, notify } = setup();

    component.abrirCrear();
    component.form.patchValue({
      rolNombre: 'AUDITOR_INTERNO',
      rolDescripcion: 'Rol de auditoría institucional'
    });
    await component.guardar();

    expect(confirm).toHaveBeenCalledOnce();
    expect(crear).toHaveBeenCalledWith({
      rolNombre: 'AUDITOR_INTERNO',
      rolDescripcion: 'Rol de auditoría institucional'
    });
    expect(listar).toHaveBeenCalledTimes(2);
    expect(notify).toHaveBeenCalledWith(expect.objectContaining({ title: 'Rol creado' }));
  });

  it('desactiva y elimina únicamente roles seguros sin usuarios asociados', async () => {
    const { component, cambiarEstado, eliminar } = setup();

    // ANALISTA tiene 2 usuarios activos -> bloqueado
    expect(component.puedeDesactivar(ROLES_FIXTURE[2])).toBe(false);
    expect(component.puedeEliminar(ROLES_FIXTURE[2])).toBe(false);

    // SUPERVISOR tiene 0 usuarios -> permitido
    expect(component.puedeDesactivar(ROLES_FIXTURE[1])).toBe(true);
    expect(component.puedeEliminar(ROLES_FIXTURE[1])).toBe(true);

    await component.cambiarEstado(ROLES_FIXTURE[1], false);
    expect(cambiarEstado).toHaveBeenCalledWith(2, false);

    await component.eliminar(ROLES_FIXTURE[1]);
    expect(eliminar).toHaveBeenCalledWith(2);
  });

  it('consulta los usuarios asociados en modo solo lectura', () => {
    const { component, obtenerUsuariosAsociados } = setup();

    component.abrirUsuariosAsociados(ROLES_FIXTURE[0]);
    expect(component.mostrarModalUsuarios()).toBe(true);
    expect(obtenerUsuariosAsociados).toHaveBeenCalledWith(1);
    expect(component.usuariosAsociados()).toHaveLength(1);
    expect(component.usuariosAsociados()[0].email).toBe('ana.lopez@ihss.local');

    component.cerrarModalUsuarios();
    expect(component.mostrarModalUsuarios()).toBe(false);
  });
});
