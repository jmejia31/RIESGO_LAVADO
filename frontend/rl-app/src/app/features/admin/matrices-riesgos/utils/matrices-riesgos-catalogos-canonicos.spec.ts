import { describe, expect, it } from 'vitest';
import { canonicalCatalogCode, canonicalCatalogLabel, canonicalCatalogSelectOptions, canonicalCatalogSnapshot, canonicalMonitoringEffectivenessOptions, canonicalOperationalStatusLabel, canonicalRiskLevelLabel, canonicalRiskResponseKey, canonicalRiskResponseLabel, catalogoCanonicoCompatibleConCampo, formatInstitutionalPercentage, normalizeCatalogKey, normalizeInstitutionalVisibleValue } from './matrices-riesgos-catalogos-canonicos';

describe('matrices-riesgos-catalogos-canonicos', () => {
  it('normaliza una identidad de catálogo con trim y mayúsculas invariantes', () => {
    expect(canonicalCatalogCode('  prue ')).toBe(canonicalCatalogCode('PRUE'));
    expect(canonicalCatalogCode(null)).toBe('');
  });
  it.each([
    [1, 'Riesgo no significativo'], [2, 'Riesgo no significativo'],
    [3, 'Riesgo bajo'], [4, 'Riesgo bajo'], [5, 'Riesgo Medio'],
    [6, 'Riesgo Alto'], [7, 'Riesgo Alto'], [8, 'Riesgo Intolerable'], [9, 'Riesgo Intolerable']
  ])('mapea nivel %s al label institucional', (value, label) => {
    expect(canonicalRiskLevelLabel(value)).toBe(label);
  });

  it('presenta ROP-CUMP-59 con el mapeo VRI=3 y VRR=1', () => {
    expect(canonicalRiskLevelLabel(3)).toBe('Riesgo bajo');
    expect(canonicalRiskLevelLabel(1)).toBe('Riesgo no significativo');
  });

  it.each([
    ['Transferir', 'TRANSFERIR', 'Transferir/Compartir'],
    ['Reducir', 'MITIGAR', 'Mitigar']
  ])('normaliza el alias de respuesta %s', (input, key, label) => {
    expect(canonicalRiskResponseKey(input)).toBe(key);
    expect(canonicalRiskResponseLabel(input)).toBe(label);
  });

  it('UnknownCatalogValue_FailsClosed sin fuzzy matching', () => {
    expect(canonicalRiskLevelLabel(10)).toBeNull();
    expect(canonicalRiskResponseKey('Transferir ya')).toBeNull();
  });

  it('normaliza únicamente los aliases aprobados de efectividad y automatización', () => {
    expect(normalizeCatalogKey('CONTROL_EFFECTIVENESS', 'Es inefectivo')).toBe('INEFECTIVO');
    expect(normalizeCatalogKey('CONTROL_AUTOMATION', 'Semi-Automatizado')).toBe('SEMIAUTOMATIZADO');
    expect(normalizeCatalogKey('CONTROL_AUTOMATION', 'Semi automatizado')).toBeNull();
  });

  it('provee listas operativas de automatización y monitoreo desde el contrato', () => {
    expect(canonicalCatalogSelectOptions('CONTROL_AUTOMATION')).toEqual([
      { value: 'AUTOMATICO', label: 'Automatizado' },
      { value: 'SEMIAUTOMATICO', label: 'Semiautomatizado' },
      { value: 'MANUAL', label: 'Manual' }
    ]);
    expect(canonicalCatalogSelectOptions('MONITORING_RISK_STATUS').map(item => item.label)).toEqual(['Vigente', 'Mitigado', 'Nuevo']);
    expect(canonicalCatalogSelectOptions('MONITORING_CONTROL_STATUS').map(item => item.label)).toEqual(['Se mantiene', 'No se mantiene', 'Requiere actualización']);
    expect(canonicalMonitoringEffectivenessOptions()).toEqual([
      { value: 0, label: 'Inefectivo' }, { value: 30, label: 'Razonable' },
      { value: 50, label: 'Parcialmente Efectivo' }, { value: 85, label: 'Moderado' }, { value: 90, label: 'Alta Efectividad' }
    ]);
  });

  it('resuelve etiquetas visibles desde los catálogos y estados institucionales exactos', () => {
    expect(canonicalCatalogLabel('CONTROL_TYPE', 'PREVENTIVO')).toBe('Preventivo');
    expect(canonicalCatalogLabel('CONTROL_AUTOMATION', 'AUTOMATICO')).toBe('Automatizado');
    expect(canonicalCatalogLabel('MONITORING_CONTROL_STATUS', 'REQUIERE_ACTUALIZACIÓN')).toBe('Requiere actualización');
    expect(canonicalOperationalStatusLabel('EN_PROCESO')).toBe('En proceso');
    expect(canonicalOperationalStatusLabel('PUBLISHED')).toBe('Publicada');
    expect(canonicalOperationalStatusLabel('APROBADA')).toBe('Aprobada');
    expect(canonicalOperationalStatusLabel('estado-desconocido')).toBeNull();
  });

  it('presenta porcentajes finitos, conserva cero y distingue ausencia de valor inválido', () => {
    expect(formatInstitutionalPercentage(4)).toBe('4%');
    expect(formatInstitutionalPercentage(0)).toBe('0%');
    expect(formatInstitutionalPercentage(null)).toBeNull();
    expect(formatInstitutionalPercentage(undefined)).toBe('Dato no disponible');
    expect(formatInstitutionalPercentage(Number.NaN)).toBe('Dato no disponible');
    expect(formatInstitutionalPercentage(Number.POSITIVE_INFINITY)).toBe('Dato no disponible');
    expect(normalizeInstitutionalVisibleValue('NaN%')).toBe('Dato no disponible');
    expect(normalizeInstitutionalVisibleValue('Infinity %')).toBe('Dato no disponible');
    expect(normalizeInstitutionalVisibleValue('4%')).toBe('4%');
  });

  it('expone el snapshot institucional AREA con clave técnica y dbKey separados', () => {
    const snapshot = canonicalCatalogSnapshot('AREA');
    expect(snapshot.length).toBeGreaterThan(0);
    expect(snapshot[0]).toMatchObject({ codigo: 'G-IVM', orden: 1 });
    expect(snapshot[0].dbKey).toBe('Gerencia del Régimen de Invalidez, Vejez y Muerte');
    expect(snapshot.map(item => item.orden)).toEqual([...snapshot].sort((a, b) => a.orden - b.orden).map(item => item.orden));
  });

  it('aplica las identidades canónicas de catálogo por campo y rechaza asociaciones semánticamente incompatibles', () => {
    expect(catalogoCanonicoCompatibleConCampo(3, 'MR_AREA_PRINCIPAL')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(3, 'AREA')).toBe(false);
    expect(canonicalCatalogSnapshot('MR_AREA_PRINCIPAL')).toEqual([]);
    expect(catalogoCanonicoCompatibleConCampo(4, 'MR_AREA_CONSOLIDADA')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(4, 'AREA')).toBe(false);
    expect(canonicalCatalogSnapshot('MR_AREA_CONSOLIDADA')).toEqual([]);
    expect(catalogoCanonicoCompatibleConCampo(14, 'MR_AREA_RESPONSABLE')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(14, 'MR_AREA_PRINCIPAL')).toBe(false);
    expect(catalogoCanonicoCompatibleConCampo(14, 'AREA')).toBe(false);
    expect(catalogoCanonicoCompatibleConCampo(3, 'MR_AREA_RESPONSABLE')).toBe(false);
    expect(catalogoCanonicoCompatibleConCampo(5, 'MR_TIPO_RIESGO')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(5, ' mr_tipo_riesgo ')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(10, 'MR_FRECUENCIA_1_5')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(11, 'MR_IMPACTO_1_5')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(15, 'MR_REGIMEN_AFECTADO')).toBe(true);
    expect(catalogoCanonicoCompatibleConCampo(39, 'MR_RESPUESTA_RIESGO')).toBe(true);
    for (const fieldId of [21, 25, 29]) {
      expect(catalogoCanonicoCompatibleConCampo(fieldId, 'AREA')).toBe(false);
      expect(catalogoCanonicoCompatibleConCampo(fieldId, 'MR_EFECTIVIDAD_CONTROL')).toBe(true);
      expect(catalogoCanonicoCompatibleConCampo(fieldId, 'MR_EFECTIVIDAD_CONTROLES')).toBe(true);
      expect(catalogoCanonicoCompatibleConCampo(fieldId, 'CAT_EFECTIVIDAD_ESCALA')).toBe(true);
    }
    expect(canonicalCatalogSnapshot('MR_EFECTIVIDAD_CONTROLES')).toEqual([]);
    expect(catalogoCanonicoCompatibleConCampo(25, 'UNKNOWN_EFFECTIVENESS')).toBe(false);
  });
});
