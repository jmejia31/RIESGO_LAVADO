import { CAMPO_CONTROLES_VINCULADOS, CAMPOS_MITIGACION_VINCULADOS, FormBuilderModel, obtenerCampoMitigacionVinculada, claveFormularioCanonica } from '../models/form-builder.models';
import { obtenerCampoCanonico, obtenerCampoCanonicoPorClave } from '../models/campo-canonico-registry';
import { CampoFormulario, RespuestasFormulario } from '../models/matrices-riesgos.models';
import { evaluarFormulaCampo } from './dynamic-formula-evaluator.util';
import { catalogoCanonicoCompatibleConCampo } from './matrices-riesgos-catalogos-canonicos';

export interface FormBuilderValidationError {
  campo: string;
  mensaje: string;
}

export interface FormBuilderValidationOptions {
  permitirSeccionesVacias?: boolean;
  /** Draft saves may retain catalog/formula dependencies that block publication. */
  permitirPendientesBorrador?: boolean;
}

function etiquetaVisibleValida(etiqueta: string): boolean {
  return etiqueta.length <= 160
    && !Array.from(etiqueta).some(caracter => {
      const codigo = caracter.charCodeAt(0);
      return codigo < 32 || codigo === 127;
    });
}

export function validarFormBuilderModel(model: FormBuilderModel, options: FormBuilderValidationOptions = {}): FormBuilderValidationError[] {
  const errores: FormBuilderValidationError[] = [];

  if (!model) {
    errores.push({ campo: 'Modelo', mensaje: 'La estructura del formulario no puede ser nula.' });
    return errores;
  }

  if (!model.secciones || (!options.permitirSeccionesVacias && model.secciones.length === 0)) {
    errores.push({ campo: 'Secciones', mensaje: 'El formulario debe contener al menos una sección.' });
    return errores;
  }

  const codigosCatalogo = new Set<string>();
  (model.catalogos ?? []).forEach((catalogo, catalogoIdx) => {
    const posicion = `Catálogo ${catalogoIdx + 1}`;
    const codigo = catalogo.codigo?.trim();
    const nombre = catalogo.nombre?.trim();

    if (!codigo) {
      errores.push({ campo: posicion, mensaje: 'El código técnico del catálogo es obligatorio.' });
    } else {
      const codigoLower = codigo.toLowerCase();
      if (codigosCatalogo.has(codigoLower)) {
        errores.push({ campo: codigo, mensaje: `El código de catálogo "${catalogo.codigo}" está duplicado. Debe ser único sin distinguir mayúsculas/minúsculas.` });
      } else {
        codigosCatalogo.add(codigoLower);
      }
    }

    if (!nombre) {
      errores.push({ campo: codigo || posicion, mensaje: `El catálogo "${codigo || posicion}" requiere un nombre visible.` });
    }

    const codigosElementos = new Set<string>();
    (catalogo.elementos ?? []).forEach((elemento, elementoIdx) => {
      const elementoPosicion = `${codigo || posicion}, elemento ${elementoIdx + 1}`;
      const codigoElemento = elemento.codigo?.trim();
      const valorElemento = elemento.valor?.trim();

      if (!codigoElemento) {
        errores.push({ campo: elementoPosicion, mensaje: 'El código técnico del elemento de catálogo es obligatorio.' });
      } else {
        const codigoElementoLower = codigoElemento.toLowerCase();
        if (codigosElementos.has(codigoElementoLower)) {
          errores.push({ campo: codigoElemento, mensaje: `El elemento "${elemento.codigo}" está duplicado dentro del catálogo "${codigo || posicion}".` });
        } else {
          codigosElementos.add(codigoElementoLower);
        }
      }

      if (!valorElemento) {
        errores.push({ campo: codigoElemento || elementoPosicion, mensaje: `El elemento "${codigoElemento || elementoPosicion}" requiere una etiqueta/valor visible.` });
      }

      if (!Number.isInteger(elemento.orden) || elemento.orden < 1) {
        errores.push({ campo: codigoElemento || elementoPosicion, mensaje: `El elemento "${codigoElemento || elementoPosicion}" requiere un orden entero mayor o igual a 1.` });
      }
    });
  });

  const clavesCamposVistas = new Set<string>();
  const idsCanonicosVistos = new Set<number>();

  model.secciones.forEach((sec, secIdx) => {
    if (!sec.titulo || sec.titulo.trim() === '') {
      errores.push({ campo: `Sección ${secIdx + 1}`, mensaje: `La sección ${secIdx + 1} requiere un título descriptivo.` });
    }

    if (!sec.campos || sec.campos.length === 0) {
      if (options.permitirSeccionesVacias) return;
      errores.push({ campo: sec.titulo || `Sección ${secIdx + 1}`, mensaje: `La sección "${sec.titulo || secIdx + 1}" debe tener al menos un campo configurado.` });
    } else {
      sec.campos.forEach((cmp, cmpIdx) => {
        const posicion = `Sección ${secIdx + 1}, Campo ${cmpIdx + 1}`;
        const descriptor = cmp.campoCanonicoId !== undefined
          ? obtenerCampoCanonico(cmp.campoCanonicoId)
          : cmp.claveCanonica !== undefined
            ? obtenerCampoCanonicoPorClave(cmp.clave)
            : undefined;

        if (cmp.campoCanonicoId !== undefined && !descriptor) {
          errores.push({ campo: cmp.clave || posicion, mensaje: `El campo canónico ${cmp.campoCanonicoId} no existe en la biblioteca de campos institucionales.` });
        }

        if (descriptor) {
          if (idsCanonicosVistos.has(descriptor.campoCanonicoId)) {
            errores.push({ campo: cmp.clave || posicion, mensaje: `El campo institucional ${descriptor.campoCanonicoId} está duplicado. Una posición canónica solo puede aparecer una vez por formulario.` });
          }
          idsCanonicosVistos.add(descriptor.campoCanonicoId);

          const claveEsperada = claveFormularioCanonica(descriptor);
          if (cmp.clave !== claveEsperada) {
            errores.push({ campo: cmp.clave || posicion, mensaje: `La clave del campo institucional ${descriptor.campoCanonicoId} debe ser "${claveEsperada}".` });
          }
          if (cmp.claveCanonica !== undefined && cmp.claveCanonica !== descriptor.claveCanonica) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'La clave canónica institucional no puede modificarse.' });
          }
          if (cmp.etiquetaCanonica !== undefined && cmp.etiquetaCanonica !== descriptor.etiquetaCanonica) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'La etiqueta canónica institucional no puede modificarse.' });
          }
          if (descriptor.configurabilidad.etiquetaVisible === false
            && cmp.etiqueta !== descriptor.etiquetaCanonica) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'La etiqueta visible no es configurable para este campo institucional.' });
          }
          if (cmp.fuenteInstitucional !== undefined && cmp.fuenteInstitucional !== descriptor.fuente) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'La fuente institucional declarada no está autorizada para este campo.' });
          }
          if (cmp.atributoInstitucional !== undefined && cmp.atributoInstitucional !== descriptor.atributoFuente) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El atributo de la fuente institucional no está autorizado para este campo.' });
          }
          const cardinalidadEsperada = descriptor.cardinalidad === 'SINGLE_VALUE' ? '1:1' : '1:N';
          if (cmp.cardinalidad !== undefined && cmp.cardinalidad !== cardinalidadEsperada) {
            errores.push({ campo: cmp.clave || posicion, mensaje: `La cardinalidad institucional debe ser ${cardinalidadEsperada}.` });
          }
          const protegido = descriptor.modo !== 'INPUT' && descriptor.modo !== 'CONDITIONAL';
          if (protegido && (!cmp.soloLectura || cmp.persistirRespuesta !== false)) {
            errores.push({ campo: cmp.clave || posicion, mensaje: `El campo ${descriptor.campoCanonicoId} es institucionalmente protegido: debe ser solo lectura y no persistir respuesta escalar.` });
          }
          const areaTextInitial = descriptor.campoCanonicoId === 3
            && cmp.tipo === 'texto'
            && !cmp.codigoCatalogo?.trim();
          const areaSelector = descriptor.campoCanonicoId === 3
            && cmp.tipo === 'selector-catalogo'
            && cmp.codigoCatalogo?.trim() === 'MR_AREA_PRINCIPAL';
          if ((descriptor.modo === 'CALCULATED' || descriptor.modo === 'SYSTEM')
            && cmp.tipo !== descriptor.tipoBuilder && !areaTextInitial && !areaSelector) {
            errores.push({ campo: cmp.clave || posicion, mensaje: `El tipo del campo ${descriptor.campoCanonicoId} debe conservar la representación institucional ${descriptor.tipoBuilder}.` });
          }
          if (descriptor.modo === 'CALCULATED' && cmp.permiteValorManual) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'Un campo calculado institucional no admite valores manuales.' });
          }
        }

        if (!cmp.clave || cmp.clave.trim() === '') {
          errores.push({ campo: posicion, mensaje: 'La clave técnica del campo es obligatoria.' });
        } else {
          const claveLower = cmp.clave.trim().toLowerCase();
          if (clavesCamposVistas.has(claveLower)) {
            errores.push({ campo: cmp.clave, mensaje: `La clave técnica "${cmp.clave}" está duplicada. Debe ser única en todo el formulario.` });
          } else {
            clavesCamposVistas.add(claveLower);
          }
        }

        if (!cmp.etiqueta || cmp.etiqueta.trim() === '') {
          errores.push({ campo: cmp.clave || posicion, mensaje: `El campo "${cmp.clave || posicion}" requiere una etiqueta visible.` });
        } else if (!etiquetaVisibleValida(cmp.etiqueta)) {
          errores.push({ campo: cmp.clave || posicion, mensaje: 'La etiqueta visible debe tener como máximo 160 caracteres y no contener caracteres de control.' });
        }

        if (cmp.tipo === CAMPO_CONTROLES_VINCULADOS.tipo) {
          if (cmp.campoCanonicoId !== CAMPO_CONTROLES_VINCULADOS.campoCanonicoId
            || cmp.fuenteVinculada !== CAMPO_CONTROLES_VINCULADOS.fuenteVinculada
            || cmp.cardinalidad !== CAMPO_CONTROLES_VINCULADOS.cardinalidad
            || cmp.obligatorio
            || !cmp.soloLectura
            || cmp.persistirRespuesta !== false) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo de controles vinculados debe ser el campo institucional 32, de solo lectura, cardinalidad 1:N y sin respuesta persistible.' });
          }
        }

        if (cmp.tipo === 'mitigacion-vinculada') {
          const definicion = obtenerCampoMitigacionVinculada(cmp.campoCanonicoId);
          const allowlisted = definicion && CAMPOS_MITIGACION_VINCULADOS.some(item => item.campoCanonicoId === cmp.campoCanonicoId);
          if (!allowlisted || cmp.clave !== definicion!.clave
            || cmp.fuenteVinculada !== definicion!.fuenteVinculada
            || cmp.cardinalidad !== definicion!.cardinalidad
            || cmp.obligatorio
            || !cmp.soloLectura
            || cmp.persistirRespuesta !== false) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo de mitigación vinculado debe corresponder exactamente a un campo institucional 40–49, ser de solo lectura y no persistir una respuesta escalar.' });
          }
        }

        if (cmp.tipo === 'selector-catalogo' || cmp.tipo === 'catalogo-multiple') {
          const codigoCatalogo = cmp.codigoCatalogo?.trim();
          if (!codigoCatalogo) {
            if (!options.permitirPendientesBorrador) errores.push({ campo: cmp.clave || posicion, mensaje: `El campo "${cmp.etiqueta || cmp.clave}" requiere asociar un catálogo institucional.` });
          } else if (!codigosCatalogo.has(codigoCatalogo.toLowerCase())) {
            if (!options.permitirPendientesBorrador) errores.push({ campo: cmp.clave || posicion, mensaje: `El campo "${cmp.etiqueta || cmp.clave}" referencia el catálogo inexistente "${cmp.codigoCatalogo}".` });
          } else if (cmp.campoCanonicoId && !catalogoCanonicoCompatibleConCampo(cmp.campoCanonicoId, codigoCatalogo)) {
            if (!options.permitirPendientesBorrador) errores.push({ campo: cmp.clave || posicion, mensaje: `El catálogo "${cmp.codigoCatalogo}" no es compatible con el contrato institucional del campo ${cmp.campoCanonicoId}.` });
          }
        }

        if (descriptor?.campoCanonicoId === 3) {
          const areaCode = cmp.codigoCatalogo?.trim();
          if (cmp.tipo === 'texto' && areaCode) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo 03 textual no puede conservar una asociación a catálogo.' });
          }
          if (cmp.tipo === 'selector-catalogo' && areaCode && areaCode !== 'MR_AREA_PRINCIPAL') {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo 03 solo admite el catálogo MR_AREA_PRINCIPAL.' });
          }
          if (cmp.tipo !== 'texto' && cmp.tipo !== 'selector-catalogo') {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo 03 solo puede iniciar como texto o asociarse explícitamente al selector de áreas.' });
          }
        }

        if (descriptor?.campoCanonicoId === 14) {
          const ownerCode = cmp.codigoCatalogo?.trim();
          if (cmp.tipo === 'texto' && ownerCode) {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo 14 textual no puede conservar una asociación a catálogo.' });
          }
          if (cmp.tipo === 'selector-catalogo' && ownerCode && ownerCode !== 'MR_AREA_RESPONSABLE') {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo 14 solo admite el catálogo MR_AREA_RESPONSABLE.' });
          }
          if (cmp.tipo !== 'texto' && cmp.tipo !== 'selector-catalogo') {
            errores.push({ campo: cmp.clave || posicion, mensaje: 'El campo 14 solo puede iniciar como texto o asociarse explícitamente a lista desplegable.' });
          }
        }

        const formulaCentralSeleccionada = Number.isInteger(cmp.formulaVersionId)
          && (cmp.formulaVersionId ?? 0) > 0
          && !!cmp.formulaCodigo?.trim();
        if (cmp.tipo === 'formula' && !cmp.formula?.trim() && !formulaCentralSeleccionada && !cmp.tipoOriginal && !options.permitirPendientesBorrador) {
          errores.push({ campo: cmp.clave || posicion, mensaje: `El campo calculado "${cmp.etiqueta || cmp.clave}" requiere una fórmula válida.` });
        }
      });
    }
  });

  // El Builder comparte el mismo parser seguro que el preview/runtime.
  const campos = model.secciones.flatMap(sec => sec.campos) as unknown as CampoFormulario[];
  const camposMap = new Map(campos.map(campo => [campo.clave.toLowerCase(), campo]));
  const valoresIniciales: RespuestasFormulario = Object.fromEntries(campos.map(campo => [campo.clave, 0]));
  campos.filter(campo => campo.formula?.trim() && !(
    Number.isInteger((campo as unknown as { formulaVersionId?: number }).formulaVersionId)
    && (((campo as unknown as { formulaVersionId?: number }).formulaVersionId ?? 0) > 0)
    && !!(campo as unknown as { formulaCodigo?: string }).formulaCodigo?.trim()
  )).forEach(campo => {
    const resultado = evaluarFormulaCampo(campo.formula, valoresIniciales, campo.clave, camposMap);
    // La validación del contrato comprueba sintaxis, referencias y ciclos. Los
    // errores dependientes de valores no deben invalidar un borrador con ceros
    // de previsualización; se validan al evaluar una respuesta real.
    if (!resultado.exito && resultado.codigo !== 'FORMULA_DIVISION_BY_ZERO'
      && resultado.codigo !== 'FORMULA_TYPE_MISMATCH') {
      errores.push({ campo: campo.clave, mensaje: resultado.codigo ?? 'FORMULA_SYNTAX_INVALID' });
    }
  });

  return errores;
}
