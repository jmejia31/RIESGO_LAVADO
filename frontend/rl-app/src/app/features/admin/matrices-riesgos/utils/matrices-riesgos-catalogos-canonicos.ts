import { MATRICES_RIESGOS_CATALOGS } from './matrices-riesgos-catalogos-data.generated';

export type MatricesCatalogId = keyof typeof MATRICES_RIESGOS_CATALOGS;
export type CanonicalCatalogItem = { key: string; label: string; dbKey?: string; sortOrder: number; aliases: readonly string[]; percentage?: number; level?: number };

const CATALOG_CODE_MAP: Readonly<Record<string, MatricesCatalogId>> = {
  MR_RESPUESTA_RIESGO: 'RISK_RESPONSE',
  CAT_NIVEL_RIESGO: 'RISK_LEVEL',
  MR_FRECUENCIA_1_5: 'FREQUENCY',
  MR_IMPACTO_1_5: 'IMPACT',
  MR_TIPO_RIESGO: 'RISK_TYPE',
  MR_REGIMEN: 'REGIME',
  MR_REGIMEN_AFECTADO: 'REGIME',
  MR_TIPO_CONTROL: 'CONTROL_TYPE',
  MR_PESO_CONTROL: 'CONTROL_WEIGHT',
  CAT_EFECTIVIDAD_ESCALA: 'CONTROL_EFFECTIVENESS',
  CAT_EFECTIVIDAD_NIVEL: 'CONTROL_EFFECTIVENESS',
  CAT_EFECTIVIDAD_PORCENTAJE: 'CONTROL_EFFECTIVENESS',
  MR_EFECTIVIDAD_CONTROL: 'CONTROL_EFFECTIVENESS',
  MR_AUTOMATIZACION: 'CONTROL_AUTOMATION',
  MON_ESTADO_RIESGO: 'MONITORING_RISK_STATUS',
  MON_ESTADO_CONTROL: 'MONITORING_CONTROL_STATUS',
  MON_EFECTIVIDAD: 'MONITORING_EFFECTIVENESS'
};

type CatalogSemanticId = MatricesCatalogId | 'AREA' | 'AREA_CONSOLIDATED' | 'RESPONSIBLE_AREA';

/** Shared identity key for catalog codes across Angular, .NET and Oracle 11g. */
export function canonicalCatalogCode(code: string | null | undefined): string {
  return (code ?? '').trim().toUpperCase();
}

const DECLARED_FIELD_CATALOG_SEMANTICS: Readonly<Record<string, CatalogSemanticId>> = {
  MR_AREA_PRINCIPAL: 'AREA',
  MR_AREA_RESPONSABLE: 'RESPONSIBLE_AREA',
  MR_AREA_CONSOLIDADA: 'AREA_CONSOLIDATED',
  MR_EFECTIVIDAD_CONTROLES: 'CONTROL_EFFECTIVENESS'
};

const CANONICAL_FIELD_CATALOGS: Readonly<Record<number, CatalogSemanticId>> = {
  3: 'AREA', 4: 'AREA_CONSOLIDATED', 5: 'RISK_TYPE', 10: 'FREQUENCY', 11: 'IMPACT',
  13: 'RISK_LEVEL', 14: 'RESPONSIBLE_AREA', 15: 'REGIME', 21: 'CONTROL_EFFECTIVENESS',
  22: 'CONTROL_EFFECTIVENESS', 25: 'CONTROL_EFFECTIVENESS',
  26: 'CONTROL_EFFECTIVENESS', 29: 'CONTROL_EFFECTIVENESS',
  30: 'CONTROL_EFFECTIVENESS', 38: 'RISK_LEVEL', 39: 'RISK_RESPONSE',
  71: 'MONITORING_RISK_STATUS', 72: 'MONITORING_CONTROL_STATUS',
  75: 'MONITORING_CONTROL_STATUS', 78: 'MONITORING_CONTROL_STATUS'
};

/** Checks a catalog binding against the semantic contract of a canonical field. */
export function catalogoCanonicoCompatibleConCampo(campoCanonicoId: number | undefined, codigoCatalogo: string | undefined | null): boolean {
  if (!campoCanonicoId || !codigoCatalogo?.trim()) return false;
  const esperado = CANONICAL_FIELD_CATALOGS[campoCanonicoId];
  if (!esperado) return false;
  const codigo = canonicalCatalogCode(codigoCatalogo);
  const identidadDeclarada = DECLARED_FIELD_CATALOG_SEMANTICS[codigo];
  if (identidadDeclarada) return identidadDeclarada === esperado;
  if (esperado === 'AREA') return false;
  if (esperado === 'RESPONSIBLE_AREA') return false;
  if (esperado === 'AREA_CONSOLIDATED') return false;
  return CATALOG_CODE_MAP[codigo] === esperado;
}

function findItem(catalogId: MatricesCatalogId, value: unknown): CanonicalCatalogItem | null {
  if (typeof value !== 'string' && typeof value !== 'number') return null;
  const candidate = String(value).trim();
  const catalog = MATRICES_RIESGOS_CATALOGS[catalogId] as readonly CanonicalCatalogItem[];
  return catalog.find(item => item.key === candidate || item.label === candidate || item.dbKey === candidate || item.aliases.includes(candidate)) ?? null;
}

export function canonicalRiskLevelLabel(value: unknown): string | null {
  const number = typeof value === 'number' ? value : typeof value === 'string' && /^\d+$/.test(value.trim()) ? Number(value.trim()) : NaN;
  if (!Number.isInteger(number) || number < 1 || number > 9) return null;
  return findItem('RISK_LEVEL', String(number))?.label ?? null;
}

export function canonicalRiskResponseLabel(value: unknown): string | null {
  return canonicalCatalogLabel('RISK_RESPONSE', value);
}

export function canonicalRiskResponseKey(value: unknown): string | null {
  return normalizeCatalogKey('RISK_RESPONSE', value);
}

export function canonicalCatalogLabel(catalogIdOrCode: string, value: unknown): string | null {
  const catalogId = (CATALOG_CODE_MAP[catalogIdOrCode] ?? catalogIdOrCode) as MatricesCatalogId;
  if (!(catalogId in MATRICES_RIESGOS_CATALOGS)) return null;
  return findItem(catalogId, value)?.label ?? null;
}

/** Human labels for persisted operational states whose contract is an enum rather than a catalog. */
const OPERATIONAL_STATUS_LABELS: Readonly<Record<string, string>> = {
  ACTIVO: 'Activo',
  INACTIVO: 'Inactivo',
  PENDIENTE: 'Pendiente',
  EN_PROCESO: 'En proceso',
  CERRADO: 'Cerrado',
  COMPLETADA: 'Completada',
  VENCIDO: 'Vencido',
  FINALIZADA: 'Finalizada',
  CANCELADA: 'Cancelada',
  VIGENTE: 'Vigente',
  EN_REVISION: 'En revisión',
  APROBADA: 'Aprobada',
  BORRADOR: 'Borrador',
  CERRADA: 'Cerrada',
  OBSERVADA: 'Observada',
  RECHAZADA: 'Rechazada',
  DRAFT: 'Borrador',
  IN_REVIEW: 'En revisión',
  APPROVED: 'Aprobada',
  PUBLISHED: 'Publicada',
  RETIRED: 'Retirada',
  ARCHIVED: 'Archivada'
};

/** Returns a label only for an exact state in the existing operational contracts. */
export function canonicalOperationalStatusLabel(value: unknown): string | null {
  if (typeof value !== 'string') return null;
  return OPERATIONAL_STATUS_LABELS[value.trim().toUpperCase()] ?? null;
}

/** Keeps zero as a real percentage and prevents invalid numbers from rendering as NaN%. */
export function formatInstitutionalPercentage(value: unknown): string | null {
  if (value === null) return null;
  if (value === undefined) return 'Dato no disponible';
  if (typeof value !== 'number' || !Number.isFinite(value)) return 'Dato no disponible';
  return `${new Intl.NumberFormat('es-HN', { maximumFractionDigits: 2 }).format(value)}%`;
}

/** Prevents persisted non-finite numeric tokens from being presented as valid values. */
export function normalizeInstitutionalVisibleValue(value: unknown): string | null {
  if (typeof value !== 'string') return null;
  return /^[+-]?(?:NaN|Infinity)\s*%?$/i.test(value.trim()) ? 'Dato no disponible' : value;
}

export function normalizeCatalogKey(catalogIdOrCode: string, value: unknown): string | null {
  const catalogId = (CATALOG_CODE_MAP[catalogIdOrCode] ?? catalogIdOrCode) as MatricesCatalogId;
  if (!(catalogId in MATRICES_RIESGOS_CATALOGS)) return null;
  return findItem(catalogId, value)?.key ?? null;
}

export function canonicalCatalogOptions(catalogIdOrCode: string): Array<{ codigo: string; valor: string; orden: number }> {
  const catalogId = (CATALOG_CODE_MAP[catalogIdOrCode] ?? catalogIdOrCode) as MatricesCatalogId;
  if (!(catalogId in MATRICES_RIESGOS_CATALOGS)) return [];
  return [...MATRICES_RIESGOS_CATALOGS[catalogId] as readonly CanonicalCatalogItem[]]
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map(item => ({ codigo: item.key, valor: item.label, orden: item.sortOrder }));
}

/**
 * Snapshot institucional para persistir un catálogo dentro de una definición
 * de formulario. Mantiene por separado la clave técnica y la clave de base
 * de datos del manifest, sin crear un catálogo paralelo.
 */
export function canonicalCatalogSnapshot(catalogIdOrCode: string): Array<{ codigo: string; valor: string; orden: number; dbKey?: string }> {
  const catalogId = (CATALOG_CODE_MAP[catalogIdOrCode] ?? catalogIdOrCode) as MatricesCatalogId;
  if (!(catalogId in MATRICES_RIESGOS_CATALOGS)) return [];
  return [...MATRICES_RIESGOS_CATALOGS[catalogId] as readonly CanonicalCatalogItem[]]
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map(item => ({ codigo: item.key, valor: item.label, orden: item.sortOrder, dbKey: item.dbKey }));
}

export function canonicalCatalogSelectOptions(catalogId: MatricesCatalogId): Array<{ value: string; label: string }> {
  return [...MATRICES_RIESGOS_CATALOGS[catalogId] as readonly CanonicalCatalogItem[]]
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map(item => ({ value: item.dbKey ?? item.key, label: item.label }));
}

export function canonicalMonitoringEffectivenessOptions(): Array<{ value: number; label: string }> {
  const items = MATRICES_RIESGOS_CATALOGS.CONTROL_EFFECTIVENESS as readonly CanonicalCatalogItem[];
  return items.filter(item => (item.level ?? 0) > 0 && item.percentage !== undefined)
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map(item => ({ value: Math.round((item.percentage ?? 0) * 100), label: item.label }));
}
