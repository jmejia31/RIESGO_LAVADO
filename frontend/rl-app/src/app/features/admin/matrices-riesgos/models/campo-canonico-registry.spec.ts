import { CAMPOS_CANONICOS_82, obtenerCampoCanonico, obtenerCampoCanonicoPorClave } from './campo-canonico-registry';
import { FormBuilderModel, TIPOS_CONTROLES_BIBLIOTECA, normalizarJsonABuilderModel, serializarBuilderModelAJson } from './form-builder.models';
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
});
