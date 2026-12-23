export interface Rol {
  rolId: number;
  rolNombre: string;
}


export interface Dominio {
  domId: number;
  domNombre: string;
  domDescripcion?: string;
}

export interface Modulo {
  modId: number;
  modNombre: string;
  modDescripcion?: string;
  modRuta: string;
  modIcono: string;
  modSeccion: string;
}

export interface ElementoCatalogoMatrices {
  id: number;
  codigo: string;
  valor: string;
  orden: number;
  activo: boolean;
}

export interface CatalogoMatrices {
  id: number;
  codigo: string;
  nombre: string;
  activo: boolean;
  elementos: ElementoCatalogoMatrices[];
  version?: number;
  estado?: string;
  hash?: string;
  rolSemantico?: string | null;
  esSnapshotLegado?: boolean;
  fuenteVersionId?: number | null;
  fuenteVersionHash?: string | null;
  revisionToken?: string | null;
  snapshot?: Record<string, unknown> | null;
}

export interface CatalogoBibliotecaAdministracionDto {
  flujoGobernadoDisponible: boolean;
  catalogos: CatalogoMatrices[];
}

export interface ElementoCatalogoCambioDto {
  id: number | null;
  codigo: string;
  valor: string;
  orden: number;
  activo: boolean;
  eliminar?: boolean;
}

export interface GuardarCambiosCatalogoMatricesDto {
  nombre: string;
  rolSemantico: string | null;
  versionEsperada: number | null;
  revisionTokenEsperado: string | null;
  elementos: ElementoCatalogoCambioDto[];
}
