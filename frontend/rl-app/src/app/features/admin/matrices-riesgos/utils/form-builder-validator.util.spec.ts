import { describe, expect, it } from 'vitest';
import { construirCampoCanonicoBuilderModel } from '../models/form-builder.models';
import type { FormBuilderModel } from '../models/form-builder.models';
import { obtenerCampoCanonico } from '../models/campo-canonico-registry';
import { validarFormBuilderModel } from './form-builder-validator.util';

function modelFor(fieldId: number, catalogCode: string): FormBuilderModel {
  const descriptor = obtenerCampoCanonico(fieldId);
  if (!descriptor) throw new Error(`Missing canonical field ${fieldId}`);
  return {
    codigoFormulario: 'SYNTHETIC_CATALOG_CONTRACT',
    nombreFormulario: 'Synthetic catalog contract',
    secciones: [{
      id: 'section-controls', clave: 'controls', titulo: 'Controls', orden: 1,
      columnasPorFila: 3,
      campos: [construirCampoCanonicoBuilderModel(descriptor, { id: `field-${fieldId}`, orden: 1, codigoCatalogo: catalogCode })]
    }],
    catalogos: [{
      codigo: catalogCode,
      nombre: 'Synthetic snapshot',
      elementos: [{ codigo: 'SYNTHETIC_1', valor: 'Synthetic option', orden: 1 }]
    }]
  };
}

describe('form-builder-validator canonical catalog contracts', () => {
  it('permite guardar un borrador sin secciones y mantiene la publicación bloqueada hasta que tenga estructura', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'EMPTY_DRAFT',
      nombreFormulario: 'Empty draft',
      secciones: [],
      catalogos: []
    };

    expect(validarFormBuilderModel(model).some(error => error.campo === 'Secciones')).toBe(true);
    expect(validarFormBuilderModel(model, { permitirSeccionesVacias: true, permitirPendientesBorrador: true })).toEqual([]);
  });

  it.each([21, 25, 29])('rejects AREA in canonical effectiveness field %s', fieldId => {
    const errors = validarFormBuilderModel(modelFor(fieldId, 'AREA'));
    expect(errors.some(error => error.mensaje.includes('no es compatible'))).toBe(true);
  });

  it.each([21, 25, 29])('accepts a canonical effectiveness catalog code in field %s', fieldId => {
    const errors = validarFormBuilderModel(modelFor(fieldId, 'MR_EFECTIVIDAD_CONTROL'));
    expect(errors.some(error => error.mensaje.includes('no es compatible'))).toBe(false);
  });

  it.each([21, 25, 29])('keeps an incompatible catalog as a draft dependency but blocks publication for field %s', fieldId => {
    const model = modelFor(fieldId, 'AREA');
    const publishErrors = validarFormBuilderModel(model);
    const draftErrors = validarFormBuilderModel(model, {
      permitirSeccionesVacias: true,
      permitirPendientesBorrador: true
    });

    expect(publishErrors.some(error => error.mensaje.includes('no es compatible'))).toBe(true);
    expect(draftErrors.some(error => error.mensaje.includes('no es compatible'))).toBe(false);
  });

  it('allows saving a draft with unassigned institutional catalogs and formulas while publication remains strict', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'SYNTHETIC_DRAFT_DEPENDENCIES',
      nombreFormulario: 'Synthetic draft dependencies',
      secciones: [{
        id: 'section-draft', clave: 'draft', titulo: 'Draft', orden: 1,
        columnasPorFila: 2,
        campos: [
          { id: 'catalog-field', clave: 'regimen_afectado', etiqueta: 'Régimen afectado', tipo: 'selector-catalogo', obligatorio: false, soloLectura: false, anchoColumnas: 1 },
          { id: 'formula-field', clave: 'valor_riesgo_inherente', etiqueta: 'Valor del Riesgo Inherente', tipo: 'formula', obligatorio: false, soloLectura: true, anchoColumnas: 1 }
        ]
      }],
      catalogos: []
    };

    expect(validarFormBuilderModel(model).some(error => error.mensaje.includes('requiere asociar'))).toBe(true);
    expect(validarFormBuilderModel(model).some(error => error.mensaje.includes('requiere una fórmula'))).toBe(true);
    expect(validarFormBuilderModel(model, {
      permitirSeccionesVacias: true,
      permitirPendientesBorrador: true
    })).toEqual([]);
  });

  it('permite campo 14 textual inicial o selector con MR_AREA_RESPONSABLE y rechaza catálogos incompatibles, inexistentes o en texto', () => {
    const descriptor14 = obtenerCampoCanonico(14)!;
    const baseField = construirCampoCanonicoBuilderModel(descriptor14, { id: 'field-14', orden: 1 });
    const textModel: FormBuilderModel = {
      codigoFormulario: 'SYNTHETIC_FIELD14',
      nombreFormulario: 'Synthetic field 14',
      secciones: [{ id: 'sec-1', clave: 'identificacion', titulo: 'Identificación', orden: 1, columnasPorFila: 2, campos: [baseField] }],
      catalogos: [{ codigo: 'MR_AREA_RESPONSABLE', nombre: 'Áreas responsables', elementos: [{ codigo: 'GTIC', valor: 'GTIC', orden: 1 }] }]
    };
    expect(validarFormBuilderModel(textModel)).toEqual([]);

    baseField.tipo = 'selector-catalogo';
    expect(validarFormBuilderModel(textModel).some(error => error.mensaje.includes('requiere asociar'))).toBe(true);

    baseField.codigoCatalogo = 'MR_AREA_RESPONSABLE';
    baseField.permiteValorManual = true;
    expect(validarFormBuilderModel(textModel)).toEqual([]);

    baseField.codigoCatalogo = 'MR_AREA_PRINCIPAL';
    expect(validarFormBuilderModel(textModel).some(error => error.mensaje.includes('MR_AREA_RESPONSABLE'))).toBe(true);

    baseField.codigoCatalogo = 'NO_EXISTE';
    textModel.catalogos = [];
    expect(validarFormBuilderModel(textModel).some(error => error.mensaje.includes('inexistente'))).toBe(true);

    baseField.tipo = 'texto';
    baseField.codigoCatalogo = 'MR_AREA_RESPONSABLE';
    expect(validarFormBuilderModel(textModel).some(error => error.mensaje.includes('textual no puede conservar'))).toBe(true);
  });
});
