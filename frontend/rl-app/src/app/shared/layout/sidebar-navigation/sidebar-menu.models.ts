import { Modulo } from '../../../core/configuration/catalogo.models';

export type SidebarIconName =
  | 'users'
  | 'chart-bar'
  | 'shield'
  | 'document'
  | 'cog'
  | 'list'
  | 'upload'
  | 'folder'
  | 'layers';

export interface SidebarMenuNode {
  readonly id: string;
  readonly label: string;
  readonly icon?: string;
  readonly route?: string;
  readonly queryParams?: Readonly<Record<string, string>>;
  readonly defaultQueryValues?: Readonly<Record<string, string>>;
  readonly moduleId?: number;
  readonly children?: readonly SidebarMenuNode[];
}

export interface SidebarMenuSectionConfig {
  readonly id: string;
  readonly nombre: string;
  readonly icon: SidebarIconName;
}

const ORDEN_SECCIONES_INSTITUCIONALES: readonly SidebarMenuSectionConfig[] = [
  { id: 'sec-riesgos-laft', nombre: 'Riesgos LA/FT', icon: 'shield' },
  { id: 'sec-monitoreo-operacion', nombre: 'Monitoreo y Operación', icon: 'chart-bar' },
  { id: 'sec-listas-cautela', nombre: 'Listas de Cautela', icon: 'list' },
  { id: 'sec-seguridad-accesos', nombre: 'Seguridad y Accesos', icon: 'users' },
  { id: 'sec-configuracion-sistema', nombre: 'Configuración del Sistema', icon: 'cog' }
];

const SECCIONES_CONFIGURACION_CALCULO: readonly {
  readonly id: string;
  readonly label: string;
  readonly seccion: string;
  readonly icon: SidebarIconName;
  readonly isDefault?: boolean;
}[] = [
  { id: 'matrices-riesgos-configuracion-formulas', label: 'Fórmulas', seccion: 'formulas', icon: 'document', isDefault: true },
  { id: 'matrices-riesgos-configuracion-funciones', label: 'Funciones', seccion: 'funciones', icon: 'layers' },
  { id: 'matrices-riesgos-configuracion-parametros', label: 'Parámetros', seccion: 'parametros', icon: 'cog' },
  { id: 'matrices-riesgos-configuracion-reglas', label: 'Reglas de cálculo', seccion: 'reglas', icon: 'shield' },
  { id: 'matrices-riesgos-configuracion-catalogos', label: 'Catálogos', seccion: 'catalogos', icon: 'list' }
];

const SUBVISTAS_MATRICES_RIESGOS: readonly {
  readonly id: string;
  readonly label: string;
  readonly vista: string;
  readonly icon: SidebarIconName;
  readonly isDefault?: boolean;
}[] = [
  { id: 'matrices-riesgos-matriz', label: 'Matriz y evaluaciones', vista: 'matriz', icon: 'document', isDefault: true },
  { id: 'matrices-riesgos-riesgos', label: 'Riesgos', vista: 'riesgos', icon: 'shield' },
  { id: 'matrices-riesgos-mitigacion', label: 'Mitigación', vista: 'mitigacion', icon: 'layers' },
  { id: 'matrices-riesgos-monitoreo', label: 'Monitoreo', vista: 'monitoreo', icon: 'chart-bar' }
];

export function resolverSeccionInstitucional(ruta: string, defaultSec: string): string {
  const r = (ruta || '').toLowerCase();
  if (r.includes('matrices-riesgos')) return 'Riesgos LA/FT';
  if (
    r.includes('tipo-listas')
    || r.includes('cargar-listas')
    || r.includes('coincidencias-patrono')
    || r.includes('coincidencias-empleado')
  ) {
    return 'Listas de Cautela';
  }
  if (r.includes('monitoreo') || r.includes('listas')) return 'Monitoreo y Operación';
  if (r.includes('usuarios') || r.includes('roles') || r.includes('accesos')) return 'Seguridad y Accesos';
  if (r.includes('configuracion') || r.includes('configuració')) return 'Configuración del Sistema';
  return defaultSec || 'General';
}

function normalizarIdSeccion(nombre: string): string {
  const oficial = ORDEN_SECCIONES_INSTITUCIONALES.find(s => s.nombre === nombre);
  if (oficial) return oficial.id;
  const slug = nombre
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
  return `sec-${slug || 'general'}`;
}

function iconoSeccion(nombre: string): SidebarIconName {
  return ORDEN_SECCIONES_INSTITUCIONALES.find(s => s.nombre === nombre)?.icon ?? 'folder';
}

function crearNodoModulo(modulo: Modulo): SidebarMenuNode {
  const rutaNormalizada = normalizarRuta(modulo.modRuta);
  if (rutaNormalizada === '/matrices-riesgos') {
    return {
      id: `mod-${modulo.modId}-matrices-riesgos`,
      label: modulo.modNombre,
      icon: modulo.modIcono || 'shield',
      moduleId: modulo.modId,
      children: [
        ...SUBVISTAS_MATRICES_RIESGOS.map(sub => ({
          id: sub.id,
          label: sub.label,
          icon: sub.icon,
          route: '/matrices-riesgos',
          queryParams: { vista: sub.vista },
          defaultQueryValues: sub.isDefault ? { vista: sub.vista } : undefined,
          moduleId: modulo.modId
        })),
        {
          id: 'matrices-riesgos-configuracion',
          label: 'Configuración de cálculo',
          icon: 'cog',
          moduleId: modulo.modId,
          children: SECCIONES_CONFIGURACION_CALCULO.map(sec => ({
            id: sec.id,
            label: sec.label,
            icon: sec.icon,
            route: '/matrices-riesgos',
            queryParams: { vista: 'configuracion', seccion: sec.seccion },
            defaultQueryValues: sec.isDefault ? { seccion: sec.seccion } : undefined,
            moduleId: modulo.modId
          }))
        }
      ]
    };
  }

  return {
    id: `mod-${modulo.modId}`,
    label: modulo.modNombre,
    icon: modulo.modIcono || 'list',
    route: rutaNormalizada,
    moduleId: modulo.modId
  };
}

export interface SidebarMenuBuildOptions {
  readonly esAdministrador?: boolean;
}

export function buildHierarchicalSidebarMenu(
  modulosAutorizados: readonly Modulo[],
  options?: SidebarMenuBuildOptions
): SidebarMenuNode[] {
  if (!modulosAutorizados.length) return [];

  const seccionesMap = new Map<string, Modulo[]>();
  for (const modulo of modulosAutorizados) {
    const seccion = resolverSeccionInstitucional(modulo.modRuta, modulo.modSeccion);
    const lista = seccionesMap.get(seccion);
    if (lista) {
      lista.push(modulo);
    } else {
      seccionesMap.set(seccion, [modulo]);
    }
  }

  const ordenNombres = ORDEN_SECCIONES_INSTITUCIONALES.map(s => s.nombre);
  const puedeGestionarRoles = Boolean(options?.esAdministrador)
    && modulosAutorizados.some(m => m.modId === 2);

  return Array.from(seccionesMap.keys())
    .sort((a, b) => {
      const idxA = ordenNombres.indexOf(a);
      const idxB = ordenNombres.indexOf(b);
      if (idxA !== -1 && idxB !== -1) return idxA - idxB;
      if (idxA !== -1) return -1;
      if (idxB !== -1) return 1;
      return a.localeCompare(b);
    })
    .map(nombre => {
      const hijos = (seccionesMap.get(nombre) ?? []).map(crearNodoModulo);
      if (nombre === 'Seguridad y Accesos' && puedeGestionarRoles && !hijos.some(h => h.route === '/roles')) {
        hijos.push({
          id: 'mod-2-roles',
          label: 'Roles Institucionales',
          icon: 'shield',
          route: '/roles',
          moduleId: 2
        });
      }
      return {
        id: normalizarIdSeccion(nombre),
        label: nombre,
        icon: iconoSeccion(nombre),
        children: hijos
      };
    });
}

export function normalizarRuta(ruta?: string | null): string {
  if (!ruta) return '/';
  const sinHash = ruta.split('#')[0] ?? '';
  const soloPath = sinHash.split('?')[0] ?? '';
  const trimmed = soloPath.trim();
  if (!trimmed) return '/';
  const conSlash = trimmed.startsWith('/') ? trimmed : `/${trimmed}`;
  return conSlash.length > 1 && conSlash.endsWith('/') ? conSlash.slice(0, -1) : conSlash;
}

export function parsearUrlMenu(url?: string | null): { path: string; queryParams: Record<string, string> } {
  const sinHash = (url ?? '').split('#')[0] ?? '';
  const [rawPath, rawQuery = ''] = sinHash.split('?');
  const path = normalizarRuta(rawPath);
  const queryParams: Record<string, string> = {};
  if (rawQuery) {
    const params = new URLSearchParams(rawQuery);
    params.forEach((value, key) => {
      queryParams[key] = value;
    });
  }
  return { path, queryParams };
}

function nodoCoincideConUrl(
  node: SidebarMenuNode,
  parsed: { path: string; queryParams: Record<string, string> }
): boolean {
  if (!node.route) return false;
  const nodePath = normalizarRuta(node.route);
  const pathMatch = parsed.path === nodePath || parsed.path.startsWith(`${nodePath}/`);
  if (!pathMatch) return false;

  if (!node.queryParams) return true;
  return Object.entries(node.queryParams).every(([key, expected]) => {
    const actual = parsed.queryParams[key];
    if (actual !== undefined) {
      return actual.toLowerCase() === expected.toLowerCase();
    }
    const fallback = node.defaultQueryValues?.[key];
    return fallback !== undefined && fallback.toLowerCase() === expected.toLowerCase();
  });
}

export function resolveActiveNodePath(
  nodes: readonly SidebarMenuNode[],
  currentUrl: string
): string[] {
  const parsed = parsearUrlMenu(currentUrl);

  const dfs = (list: readonly SidebarMenuNode[], trail: string[]): string[] => {
    for (const node of list) {
      const nextTrail = [...trail, node.id];
      if (node.children?.length) {
        const childMatch = dfs(node.children, nextTrail);
        if (childMatch.length > 0) return childMatch;
      }
      if (nodoCoincideConUrl(node, parsed)) {
        return nextTrail;
      }
    }
    return [];
  };

  return dfs(nodes, []);
}

export function collectGroupIds(nodes: readonly SidebarMenuNode[]): Set<string> {
  const ids = new Set<string>();
  const walk = (list: readonly SidebarMenuNode[]): void => {
    for (const node of list) {
      if (node.children?.length) {
        ids.add(node.id);
        walk(node.children);
      }
    }
  };
  walk(nodes);
  return ids;
}

export function findNodePathById(
  nodes: readonly SidebarMenuNode[],
  targetId: string
): string[] {
  const dfs = (list: readonly SidebarMenuNode[], trail: string[]): string[] => {
    for (const node of list) {
      const nextTrail = [...trail, node.id];
      if (node.id === targetId) return nextTrail;
      if (node.children?.length) {
        const found = dfs(node.children, nextTrail);
        if (found.length > 0) return found;
      }
    }
    return [];
  };
  return dfs(nodes, []);
}

export function reconcileExpandedForActiveRoute(
  nodes: readonly SidebarMenuNode[],
  currentUrl: string
): Set<string> {
  const activePath = resolveActiveNodePath(nodes, currentUrl);
  if (activePath.length <= 1) return new Set<string>();
  // Todos los antecesores del nodo activo permanecen abiertos; grupos independientes se cierran.
  return new Set<string>(activePath.slice(0, -1));
}

export function toggleExpandedGroup(
  currentExpanded: ReadonlySet<string>,
  nodeId: string,
  nodes: readonly SidebarMenuNode[]
): Set<string> {
  const path = findNodePathById(nodes, nodeId);
  if (path.length === 0) return new Set<string>(currentExpanded);

  const next = new Set<string>(currentExpanded);
  const isCurrentlyExpanded = next.has(nodeId);

  if (isCurrentlyExpanded) {
    // Al colapsar un grupo, también se colapsan sus subgrupos descendientes.
    const targetNode = findNodeById(nodes, nodeId);
    next.delete(nodeId);
    if (targetNode?.children?.length) {
      for (const descId of collectGroupIds(targetNode.children)) {
        next.delete(descId);
      }
    }
    return next;
  }

  // Si se expande un grupo raíz (nivel 0), cerrar los otros grupos raíz independientes (acordeón principal).
  if (path.length === 1) {
    for (const root of nodes) {
      if (root.id !== nodeId && root.children?.length) {
        next.delete(root.id);
        for (const descId of collectGroupIds(root.children)) {
          next.delete(descId);
        }
      }
    }
  } else {
    // Asegurar que todos sus antecesores permanezcan abiertos.
    for (const ancestorId of path.slice(0, -1)) {
      next.add(ancestorId);
    }
  }

  next.add(nodeId);
  return next;
}

function findNodeById(nodes: readonly SidebarMenuNode[], targetId: string): SidebarMenuNode | null {
  for (const node of nodes) {
    if (node.id === targetId) return node;
    if (node.children?.length) {
      const found = findNodeById(node.children, targetId);
      if (found) return found;
    }
  }
  return null;
}
