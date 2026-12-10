import { FormulaDto } from '../models/calculo-configuracion.models';
import {
  INSTITUTIONAL_FORMULA_NAMES,
  campoMatrizFormula,
  etiquetaEstadoFormula,
  etiquetaFormulaVersion,
  nombreFormulaLegible,
  normalizarBusquedaFormula
} from './institutional-formula-label.util';

describe('etiquetas institucionales de fórmulas', () => {
  const EXPECTED_N1_NAMES: Readonly<Record<string, string>> = {
    F01_VALOR_RIESGO_INHERENTE: 'Valor del riesgo inherente',
    F02_NIVEL_RIESGO_INHERENTE: 'Nivel del riesgo inherente',
    F03_NIVEL_CONTROL_PREVENTIVO: 'Nivel de efectividad del control preventivo',
    F04_PORCENTAJE_CONTROL_PREVENTIVO: 'Porcentaje de efectividad del control preventivo',
    F05_NIVEL_CONTROL_DETECTIVO: 'Nivel de efectividad del control detectivo',
    F06_PORCENTAJE_CONTROL_DETECTIVO: 'Porcentaje de efectividad del control detectivo',
    F07_NIVEL_CONTROL_CORRECTIVO: 'Nivel de efectividad del control correctivo',
    F08_PORCENTAJE_CONTROL_CORRECTIVO: 'Porcentaje de efectividad del control correctivo',
    F09_EFECTIVIDAD_TOTAL_PONDERADA: 'Efectividad total ponderada',
    F10_RIESGO_RESIDUAL_DESCRIPCION: 'Descripción del riesgo residual',
    F11_FRECUENCIA_RESIDUAL: 'Frecuencia residual',
    F12_IMPACTO_RESIDUAL: 'Impacto residual',
    F13_VALOR_RIESGO_RESIDUAL: 'Valor del riesgo residual',
    F14_NIVEL_RIESGO_RESIDUAL: 'Nivel del riesgo residual',
    F15_FRECUENCIA_RESIDUAL_AUX: 'Frecuencia residual auxiliar',
    F16_IMPACTO_RESIDUAL_AUX: 'Impacto residual auxiliar',
    F17_SUMA_RESIDUAL_REDONDEADA_AUX: 'Suma residual redondeada auxiliar',
    F18_F_BASE_AUX: 'Frecuencia base auxiliar',
    F19_I_BASE_AUX: 'Impacto base auxiliar',
    F20_TOPE_F_AUX: 'Tope de frecuencia',
    F21_TOPE_I_AUX: 'Tope de impacto',
    F22_CAPACIDAD_F_AUX: 'Capacidad de frecuencia auxiliar',
    F23_CAPACIDAD_I_AUX: 'Capacidad de impacto auxiliar',
    F24_RESTO_AUX: 'Resto auxiliar',
    F25_PREFIERE_I_AUX: 'Preferencia de impacto auxiliar',
    F26_INCREMENTO_I_AUX: 'Incremento de impacto auxiliar',
    F27_INCREMENTO_F_AUX: 'Incremento de frecuencia auxiliar',
    F28_VALOR_RIESGO_RESIDUAL_AUX: 'Valor del riesgo residual auxiliar',
    F29_VERIFICACION_RIESGO_RESIDUAL: 'Verificación del riesgo residual',
    F30_VRR_2: 'Valor del riesgo residual alternativo',
    F31_VERIFICAR_VRR_2: 'Verificación del valor del riesgo residual alternativo',
    F32_VERIFICAR_FRECUENCIA: 'Verificación de la frecuencia residual',
    F33_VERIFICAR_IMPACTO: 'Verificación del impacto residual',
    F34_DIFERENCIA_VRI_VRR: 'Diferencia entre el VRI-VRR'
  };

  it('resuelve exactamente los 34 nombres N1 sin abreviaturas y con F34 oficial', () => {
    const entries = Object.entries(EXPECTED_N1_NAMES);
    expect(entries).toHaveLength(34);
    expect(Object.keys(INSTITUTIONAL_FORMULA_NAMES)).toHaveLength(34);
    for (const [index, [code, expectedName]] of entries.entries()) {
      const formula: FormulaDto = {
        id: index + 1,
        codigo: code,
        nombre: code,
        estado: 'ACTIVE',
        versionRow: 1
      };
      expect(INSTITUTIONAL_FORMULA_NAMES[code]).toBe(expectedName);
      expect(nombreFormulaLegible(formula)).toBe(expectedName);
    }
    expect(INSTITUTIONAL_FORMULA_NAMES['F34_DIFERENCIA_VRI_VRR']).toBe('Diferencia entre el VRI-VRR');
  });

  it('prioriza el nombre descriptivo o personalizado administrado aunque contenga guiones o mayúsculas', () => {
    const customNames = ['VRI institucional', 'VRI-VRR_PERSONALIZADO', 'MI_FORMULA_ADMIN'];
    for (const custom of customNames) {
      const formula: FormulaDto = { id: 1, codigo: 'F01_VALOR_RIESGO_INHERENTE', nombre: custom, estado: 'ACTIVE', versionRow: 1 };
      expect(nombreFormulaLegible(formula)).toBe(custom);
    }
  });

  it('reemplaza placeholders genéricos institucionales por el diccionario N1 sin alterar la referencia Excel', () => {
    const formula: FormulaDto = { id: 1, codigo: 'F01_VALOR_RIESGO_INHERENTE', nombre: '  fórmula   institucional 01 ', estado: 'ACTIVE', versionRow: 1 };
    expect(nombreFormulaLegible(formula)).toBe('Valor del riesgo inherente');
    expect(campoMatrizFormula(formula)?.label).toBe('Valor del Riesgo Inherente');

    const f34: FormulaDto = { id: 34, codigo: 'F34_DIFERENCIA_VRI_VRR', nombre: 'FI 34', estado: 'ACTIVE', versionRow: 1 };
    expect(nombreFormulaLegible(f34)).toBe('Diferencia entre el VRI-VRR');
  });

  it('muestra FI y conserva versión/estado reales en una opción institucional', () => {
    expect(etiquetaFormulaVersion({
      formulaId: 10,
      formulaVersionId: 11,
      codigo: 'F10_RIESGO_RESIDUAL_DESCRIPCION',
      nombre: 'Formula institucional 10',
      version: 1,
      estado: 'DRAFT',
      tipoResultado: 'TEXT',
      hash: 'a'.repeat(64),
      expresion: 'x'
    })).toBe('Descripción del riesgo residual · FI · v1 · Borrador');
  });

  it('no convierte fórmulas manuales ni no institucionales aunque usen mayúsculas o prefijo F01', () => {
    const formula: FormulaDto = { id: 99, codigo: 'F01_FORMULA_UAT', nombre: 'Fórmula UAT', estado: 'DRAFT', versionRow: 1 };
    expect(nombreFormulaLegible(formula)).toBe('Fórmula UAT');
    expect(campoMatrizFormula(formula)).toBeNull();

    const customUpper: FormulaDto = { id: 100, codigo: 'REGLA_PROPIA_01', nombre: 'REGLA_PROPIA_01', estado: 'DRAFT', versionRow: 1 };
    expect(nombreFormulaLegible(customUpper)).toBe('REGLA_PROPIA_01');
  });

  it('solo expone el campo matriz cuando la referencia institucional coincide', () => {
    const formula: FormulaDto = {
      id: 1,
      codigo: 'F01_VALOR_RIESGO_INHERENTE',
      nombre: 'Fórmula institucional 1',
      estado: 'ACTIVE',
      versionRow: 1,
      referenciaInstitucional: { numero: 1, targetField: 'valor_riesgo_inherente', sourceCell: 'Matriz Consolidada!L2', excelColumn: 'L' }
    };
    expect(campoMatrizFormula(formula)?.label).toBe('Valor del Riesgo Inherente');
    expect(campoMatrizFormula({ ...formula, referenciaInstitucional: { numero: 1, targetField: 'diferencia_vri_vrr', sourceCell: 'Matriz Consolidada!BQ2', excelColumn: 'BQ' } })).toBeNull();
  });

  it('normaliza búsqueda con acentos y estado institucional', () => {
    expect(normalizarBusquedaFormula('  Porcentaje de EFECTIVIDAD  ')).toBe('porcentaje de efectividad');
    expect(etiquetaEstadoFormula('DRAFT')).toBe('Borrador');
  });
});
