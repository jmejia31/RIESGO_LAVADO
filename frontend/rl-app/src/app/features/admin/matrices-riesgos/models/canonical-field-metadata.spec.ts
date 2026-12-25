import { CATALOGO_RESPUESTA_RIESGO, MATRIX_FIELDS } from './canonical-field-metadata';

describe('biblioteca de metadatos canónicos reutilizables', () => {
  it('mantiene identidades positivas, etiquetas y columnas únicas sin imponer estructura de formulario', () => {
    expect(MATRIX_FIELDS.length).toBeGreaterThan(0);
    expect(MATRIX_FIELDS.every(field => Number.isInteger(field.ordinal) && field.ordinal > 0)).toBe(true);
    expect(new Set(MATRIX_FIELDS.map(field => field.ordinal)).size).toBe(MATRIX_FIELDS.length);
    expect(MATRIX_FIELDS.every(field => field.label.trim().length > 0)).toBe(true);
    expect(new Set(MATRIX_FIELDS.map(field => field.excelColumn)).size).toBe(MATRIX_FIELDS.length);
    expect(MATRIX_FIELDS.every(field =>
      !Object.prototype.hasOwnProperty.call(field, 'block')
      && !Object.prototype.hasOwnProperty.call(field, 'implemented'))).toBe(true);
  });

  it('conserva etiquetas canónicas reutilizadas por el constructor de fórmulas', () => {
    expect(MATRIX_FIELDS.find(field => field.key === 'area_principal')?.label).toBe('Área');
    expect(MATRIX_FIELDS.find(field => field.key === 'valor_riesgo_inherente')?.mode).toBe('COMPUTED');
    expect(MATRIX_FIELDS.find(field => field.key === 'diferencia_vri_vrr')?.label).toBe('VRI-VRR');
  });

  it('expone las respuestas de riesgo como metadatos reutilizables', () => {
    expect(CATALOGO_RESPUESTA_RIESGO).toEqual(['EVITAR', 'MITIGAR', 'TRANSFERIR', 'ACEPTAR']);
  });
});
