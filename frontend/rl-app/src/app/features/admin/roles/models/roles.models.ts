export type EstadoRolFiltro = 'todos' | 'activos' | 'inactivos';

export interface RolResumen {
  rolId: number;
  rolNombre: string;
  rolDescripcion?: string | null;
  rolActivo: boolean;
  rolFechaCreacion: string;
  esReservado: boolean;
  totalUsuarios: number;
  usuariosActivos: number;
  usuariosInactivos: number;
}

export interface RolUsuarioAsociado {
  uid: string;
  nombre: string;
  apellido: string;
  email: string;
  activo: boolean;
  esUsuarioDominio: number;
  usuarioDominio?: string | null;
  dominio?: string | null;
}

export interface RolesPaginados {
  items: RolResumen[];
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
}

export interface ConsultaRoles {
  pagina: number;
  tamanoPagina: number;
  buscar: string;
  estado: EstadoRolFiltro;
  orden: string;
  direccion: 'asc' | 'desc';
}

export interface GuardarRolPayload {
  rolNombre: string;
  rolDescripcion?: string | null;
}
