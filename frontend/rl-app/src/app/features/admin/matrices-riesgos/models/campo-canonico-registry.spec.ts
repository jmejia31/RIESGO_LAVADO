import {
  BLOQUE_TITULOS_VISIBLES_INSTITUCIONALES,
  CAMPOS_CANONICOS_82,
  ETIQUETAS_VISIBLES_BLOQUE_5,
  obtenerCampoCanonico,
  obtenerCampoCanonicoPorClave,
  obtenerTituloBloqueInstitucional,
  requiereCapturaManualCanonica
} from './campo-canonico-registry';
import {
  FormBuilderModel,
  TIPOS_CONTROLES_BIBLIOTECA,
  construirCampoCanonicoBuilderModel,
  normalizarJsonABuilderModel,
  serializarBuilderModelAJson
} from './form-builder.models';
import { INSTITUTIONAL_FORMULA_NAMES } from '../utils/institutional-formula-label.util';
import { validarFormBuilderModel } from '../utils/form-builder-validator.util';

describe('Registro institucional de campos canónicos — Issue #58', () => {
  it('clasifica exactamente las 82 posiciones en orden y sin identificadores duplicados', () => {
    expect(CAMPOS_CANONICOS_82).toHaveLength(82);
    expect(CAMPOS_CANONICOS_82.map(campo => campo.campoCanonicoId)).toEqual(Array.from({ length: 82 }, (_, index) => index + 1));
    expect(new Set(CAMPOS_CANONICOS_82.map(campo => campo.claveCanonica)).size).toBe(82);
  });

  it('mantiene la representación institucional fija y protegida contra edición', () => {
    expect(CAMPOS_CANONICOS_82.every(campo => campo.configurabilidad.representacion === false)).toBe(true);
    expect(CAMPOS_CANONICOS_82.every(campo => campo.propiedadesProtegidas.includes('representacion'))).toBe(true);
  });

  it('trata un descriptor canónico ausente como no requerido sin romper el tipado estricto', () => {
    expect(requiereCapturaManualCanonica(undefined)).toBe(false);
  });

  it('expone toda la biblioteca reutilizable sin prefijos ordinales en sus nombres visibles', () => {
    const canónicos = TIPOS_CONTROLES_BIBLIOTECA.filter(control => control.campoCanonicoId !== undefined);
    expect(canónicos).toHaveLength(82);
    expect(canónicos.every(control => !/^\d+\s·/.test(control.etiqueta))).toBe(true);
    expect(canónicos.find(control => control.campoCanonicoId === 32)?.tipo).toBe('controles-vinculados');
    expect(canónicos.find(control => control.campoCanonicoId === 40)?.tipo).toBe('mitigacion-vinculada');
  });

  it('mantiene B1 a B6 completos y sin duplicar posiciones canónicas en la paleta', () => {
    const canónicos = TIPOS_CONTROLES_BIBLIOTECA.filter(control => control.campoCanonicoId !== undefined);
    const porBloque = new Map<number, number>();
    for (const control of canónicos) {
      const bloque = control.bloqueInstitucional!;
      porBloque.set(bloque, (porBloque.get(bloque) ?? 0) + 1);
    }
    expect([...porBloque.entries()]).toEqual([[1, 19], [2, 14], [3, 6], [4, 10], [5, 20], [6, 13]]);
    expect(new Set(canónicos.map(control => control.campoCanonicoId)).size).toBe(82);
    expect(TIPOS_CONTROLES_BIBLIOTECA.filter(control => control.campoCanonicoId === undefined)).toHaveLength(9);
  });

  it('conserva la compatibilidad de las claves históricas de 32 y 40–49', () => {
    expect(obtenerCampoCanonico(32)?.claveActual).toBe('CON_AUTOMATIZACION');
    expect(obtenerCampoCanonicoPorClave('nivel_automatizacion_controles')?.campoCanonicoId).toBe(32);
    expect(obtenerCampoCanonicoPorClave('plan_mitigacion_descripcion')?.campoCanonicoId).toBe(40);
  });

  it('persiste y recupera identidad, fuente, representación y orden canónicos', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'SINTETICA_58',
      nombreFormulario: 'Matriz sintética Issue 58',
      secciones: [{
        id: 'sec_1', clave: 'bloque_1', titulo: 'Bloque 1', orden: 1, columnasPorFila: 2,
        campos: [{
          id: 'cmp_8', clave: 'rieNombre', etiqueta: 'Nombre del riesgo visible', etiquetaCanonica: 'Riesgo Inherente', claveCanonica: 'riesgoInherente',
          tipo: 'texto', campoCanonicoId: 8, fuenteInstitucional: 'RISK_MASTER', atributoInstitucional: 'RL_MR_RIESGOS.RIE_NOMBRE',
          fuenteVinculada: 'RL_MR_RIESGOS.RIE_NOMBRE', modoInstitucional: 'READ_ONLY', tipoDatoInstitucional: 'TEXT',
          condicionalidad: 'APPLIES_ALWAYS', cardinalidad: '1:1', representacion: 'vinculado', persistirRespuesta: false,
          obligatorio: false, soloLectura: true, orden: 3, anchoColumnas: 2
        }]
      }]
    };
    const recovered = normalizarJsonABuilderModel(serializarBuilderModelAJson(model));
    const field = recovered.secciones[0].campos[0];
    expect(field.campoCanonicoId).toBe(8);
    expect(field.clave).toBe('rieNombre');
    expect(field.atributoInstitucional).toBe('RL_MR_RIESGOS.RIE_NOMBRE');
    expect(field.orden).toBe(3);
    expect(field.anchoColumnas).toBe(2);
  });

  it('rechaza una segunda instancia de la misma posición canónica', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'DUPLICADO_58', nombreFormulario: 'Duplicado',
      secciones: [{
        id: 'sec_1', clave: 's1', titulo: 'Sección', orden: 1, columnasPorFila: 2,
        campos: [
          { id: 'a', clave: 'rieNombre', etiqueta: 'Riesgo', tipo: 'texto', campoCanonicoId: 8, soloLectura: true, persistirRespuesta: false, obligatorio: false, anchoColumnas: 1 },
          { id: 'b', clave: 'rieNombre', etiqueta: 'Riesgo duplicado', tipo: 'texto', campoCanonicoId: 8, soloLectura: true, persistirRespuesta: false, obligatorio: false, anchoColumnas: 1 }
        ]
      }]
    };
    expect(validarFormBuilderModel(model).some(error => error.mensaje.includes('duplicado'))).toBe(true);
  });

  it('expone las 20 etiquetas visibles N2 del Bloque 5 y los 6 títulos N3 sin alterar la trazabilidad Excel', () => {
    const expectedN2: Readonly<Record<number, [string, string]>> = {
      50: ['frecuencia_residual_aux', 'Frecuencia residual auxiliar'],
      51: ['impacto_residual_aux', 'Impacto residual auxiliar'],
      52: ['suma_residual_redondeada_aux', 'Suma residual redondeada auxiliar'],
      53: ['f_base', 'Frecuencia base auxiliar'],
      54: ['i_base', 'Impacto base auxiliar'],
      55: ['tope_f', 'Tope de frecuencia'],
      56: ['tope_i', 'Tope de impacto'],
      57: ['capacidad_f_aux', 'Capacidad de frecuencia auxiliar'],
      58: ['capacidad_i_aux', 'Capacidad de impacto auxiliar'],
      59: ['resto_aux', 'Resto auxiliar'],
      60: ['prefiere_i_aux', 'Preferencia de impacto auxiliar'],
      61: ['incremento_i_aux', 'Incremento de impacto auxiliar'],
      62: ['incremento_f_aux', 'Incremento de frecuencia auxiliar'],
      63: ['valor_riesgo_residual_aux', 'Valor del riesgo residual auxiliar'],
      64: ['verificacion', 'Verificación del riesgo residual'],
      65: ['vrr_2', 'Valor del riesgo residual alternativo'],
      66: ['verificar_vrr_2', 'Verificación del valor del riesgo residual alternativo'],
      67: ['verificar_frecuencia', 'Verificación de la frecuencia residual'],
      68: ['verificar_impacto', 'Verificación del impacto residual'],
      69: ['diferencia_vri_vrr', 'Diferencia entre el VRI-VRR']
    };

    expect(Object.keys(ETIQUETAS_VISIBLES_BLOQUE_5)).toHaveLength(20);
    for (const [idStr, [expectedKey, expectedLabel]] of Object.entries(expectedN2)) {
      const id = Number(idStr);
      const descriptor = obtenerCampoCanonico(id)!;
      expect(descriptor.claveActual).toBe(expectedKey);
      expect(descriptor.etiquetaVisiblePredeterminada).toBe(expectedLabel);

      const paletteItem = TIPOS_CONTROLES_BIBLIOTECA.find(control => control.campoCanonicoId === id)!;
      expect(paletteItem.etiqueta).toBe(expectedLabel);
      expect(paletteItem.etiquetaCanonica).toBe(descriptor.etiquetaCanonica);

      const built = construirCampoCanonicoBuilderModel(descriptor, { id: `field_${expectedKey}`, orden: id });
      expect(built.etiqueta).toBe(expectedLabel);
      expect(built.etiquetaCanonica).toBe(descriptor.etiquetaCanonica);
      expect(built.clave).toBe(expectedKey);
    }

    // Coherencia exacta entre campo 69 y fórmula F34
    expect(obtenerCampoCanonico(69)?.etiquetaVisiblePredeterminada).toBe('Diferencia entre el VRI-VRR');
    expect(obtenerCampoCanonico(69)?.etiquetaCanonica).toBe('VRI-VRR');
    expect(INSTITUTIONAL_FORMULA_NAMES['F34_DIFERENCIA_VRI_VRR']).toBe('Diferencia entre el VRI-VRR');

    // Los 6 títulos N3
    expect(BLOQUE_TITULOS_VISIBLES_INSTITUCIONALES).toEqual({
      1: 'Identificación y evaluación del riesgo inherente',
      2: 'Identificación y evaluación de controles',
      3: 'Evaluación del riesgo residual y respuesta al riesgo',
      4: 'Planes de mitigación y acciones correctivas',
      5: 'Cálculos auxiliares y verificaciones matemáticas',
      6: 'Monitoreo del riesgo y efectividad de los controles'
    });
    expect(obtenerTituloBloqueInstitucional(5)).toBe('5. Cálculos auxiliares y verificaciones matemáticas');
  });

  it('preserva etiquetas y títulos personalizados e históricos en roundtrip JSON y aplica default N2 solo si falta etiqueta', () => {
    const rawJson = JSON.stringify({
      metadatoExtraRaiz: 'conservado',
      definicionFormulario: {
        codigoFormulario: 'HIST_N5',
        nombreFormulario: 'Borrador histórico N5',
        secciones: [{
          clave: 'bloque_5',
          titulo: 'Título personalizado del administrador',
          orden: 5,
          columnasPorFila: 2,
          campos: [
            { clave: 'diferencia_vri_vrr', campoCanonicoId: 69, etiqueta: 'VRI-VRR histórico', tipo: 'formula', metadatoDesconocido: 42 },
            { clave: 'vrr_2', campoCanonicoId: 65, tipo: 'formula' }
          ]
        }]
      }
    });

    const normalized = normalizarJsonABuilderModel(rawJson);
    expect(normalized.secciones[0].titulo).toBe('Título personalizado del administrador');
    expect(normalized.secciones[0].campos[0].etiqueta).toBe('VRI-VRR histórico');
    expect(normalized.secciones[0].campos[1].etiqueta).toBe('Valor del riesgo residual alternativo');

    const roundtripped = normalizarJsonABuilderModel(serializarBuilderModelAJson(normalized));
    expect(roundtripped.secciones[0].titulo).toBe('Título personalizado del administrador');
    expect(roundtripped.secciones[0].campos[0].etiqueta).toBe('VRI-VRR histórico');
    expect(roundtripped.secciones[0].campos[1].etiqueta).toBe('Valor del riesgo residual alternativo');
    expect(roundtripped.metadatosOriginales?.['metadatoExtraRaiz']).toBe('conservado');
    expect(roundtripped.secciones[0].campos[0].metadatosOriginales?.['metadatoDesconocido']).toBe(42);
  });
});
