import {
  CampoFormulario,
  DefinicionFormularioEditable,
  MetodologiaFormulario,
  RespuestasFormulario,
  SeccionFormulario,
  ValorRespuestaFormulario
} from '../models/matrices-riesgos.models';
import { normalizarTextoVisibleUtf8 } from './text-encoding.util';
import { obtenerCampoMitigacionVinculada } from '../models/form-builder.models';

export type TipoCampoRenderer =
  | 'texto'
  | 'numero'
  | 'fecha'
  | 'texto-largo'
  | 'selector-catalogo'
  | 'radio'
  | 'catalogo-multiple'
  | 'checkbox'
  | 'formula'
  | 'controles-vinculados'
  | 'mitigacion-vinculada'
  | 'desconocido';

export interface TipoCampoNormalizado {
  tipo: TipoCampoRenderer;
  tipoOriginal: string | null;
}

export type CampoMaestroRiesgo = 2 | 8 | 9;

function claveTecnica(valor: unknown): string {
  return textoLimpio(valor)
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]/g, '');
}

/** Identifica los campos institucionales que se leen desde RL_MR_RIESGOS. */
export function obtenerCampoMaestroRiesgo(campo: Pick<CampoFormulario, 'campoCanonicoId' | 'clave' | 'etiqueta' | 'soloLectura'>): CampoMaestroRiesgo | null {
  if (campo.campoCanonicoId === 2 || campo.campoCanonicoId === 8 || campo.campoCanonicoId === 9) {
    return campo.campoCanonicoId;
  }

  if (!campo.soloLectura) return null;

  const clave = claveTecnica(campo.clave);
  const etiqueta = claveTecnica(campo.etiqueta);
  if (['rienombre', 'riesgoinherente'].includes(clave) || etiqueta === 'riesgoinherente') {
    return 8;
  }
  if (['riedescripcion', 'evaluacionnarrativa'].includes(clave) || etiqueta === 'evaluacion') {
    return 9;
  }
  return null;
}

export function esEscalaInherente(campo: Pick<CampoFormulario, 'campoCanonicoId' | 'clave'>): boolean {
  if (campo.campoCanonicoId === 10 || campo.campoCanonicoId === 11) return true;
  return ['frecuenciainherente', 'impactoinherente'].includes(claveTecnica(campo.clave));
}

const ALIASES_TIPO: Record<string, Exclude<TipoCampoRenderer, 'desconocido'>> = {
  texto: 'texto',
  text: 'texto',
  string: 'texto',
  cadena: 'texto',
  numero: 'numero',
  numerico: 'numero',
  'numérico': 'numero',
  number: 'numero',
  decimal: 'numero',
  integer: 'numero',
  int: 'numero',
  fecha: 'fecha',
  date: 'fecha',
  'texto-largo': 'texto-largo',
  textarea: 'texto-largo',
  'long-text': 'texto-largo',
  'selector-catalogo': 'selector-catalogo',
  catalogo: 'selector-catalogo',
  catálogo: 'selector-catalogo',
  select: 'selector-catalogo',
  dropdown: 'selector-catalogo',
  radio: 'radio',
  opciones: 'radio',
  'catalogo-multiple': 'catalogo-multiple',
  'catálogo-multiple': 'catalogo-multiple',
  multiselect: 'catalogo-multiple',
  'multi-select': 'catalogo-multiple',
  checkbox: 'checkbox',
  booleano: 'checkbox',
  boolean: 'checkbox',
  bool: 'checkbox',
  sino: 'checkbox',
  formula: 'formula',
  fórmula: 'formula',
  calculado: 'formula',
  calculada: 'formula',
  'controles-vinculados': 'controles-vinculados',
  'referencia-controles': 'controles-vinculados',
  'controles-relacionados': 'controles-vinculados',
  'linked-controls': 'controles-vinculados',
  'repeater-controles': 'controles-vinculados',
  'mitigacion-vinculada': 'mitigacion-vinculada',
  'planes-vinculados': 'mitigacion-vinculada',
  'actividades-vinculadas': 'mitigacion-vinculada'
};

function comoRegistro(valor: unknown): Record<string, unknown> | null {
  return valor !== null && typeof valor === 'object' && !Array.isArray(valor)
    ? valor as Record<string, unknown>
    : null;
}

function primerValor(registro: Record<string, unknown>, claves: readonly string[]): unknown {
  for (const clave of claves) {
    if (Object.prototype.hasOwnProperty.call(registro, clave)) {
      return registro[clave];
    }
  }
  return undefined;
}

function textoLimpio(valor: unknown): string {
  if (typeof valor === 'string') return valor.trim();
  if (typeof valor === 'number' && Number.isFinite(valor)) return String(valor);
  return '';
}

function normalizarEtiquetaVisible(valor: string): string {
  return normalizarTextoVisibleUtf8(valor);
}


function numeroEnteroEnRango(valor: unknown, defecto: number, minimo: number, maximo: number): number {
  const numero = Number(valor);
  if (!Number.isFinite(numero)) return defecto;
  const entero = Math.trunc(numero);
  if (entero < minimo || entero > maximo) return defecto;
  return entero;
}

function booleanoSeguro(valor: unknown): boolean {
  if (typeof valor === 'boolean') return valor;
  if (typeof valor === 'number') return valor === 1;
  if (typeof valor === 'string') {
    const normalizado = valor.trim().toLowerCase();
    return ['true', '1', 'si', 'sí', 'yes'].includes(normalizado);
  }
  return false;
}

function noEsNulo<T>(valor: T | null): valor is T {
  return valor !== null;
}

function opcionesSeguras(valor: unknown): string[] | null {
  if (!Array.isArray(valor)) return null;

  const opciones = valor
    .map(opcion => normalizarTextoVisibleUtf8(textoLimpio(opcion)))
    .filter(Boolean);

  return opciones.length > 0 ? Array.from(new Set(opciones)) : null;
}

export function normalizarTipoCampoRenderer(tipo: unknown): TipoCampoNormalizado {
  const tipoOriginal = textoLimpio(tipo);
  if (!tipoOriginal) {
    return { tipo: 'desconocido', tipoOriginal: null };
  }

  const canonical = ALIASES_TIPO[tipoOriginal.toLowerCase()];
  return canonical
    ? { tipo: canonical, tipoOriginal }
    : { tipo: 'desconocido', tipoOriginal };
}

function normalizarCampo(valor: unknown, clavesUsadas: Set<string>): CampoFormulario | null {
  const raw = comoRegistro(valor);
  if (!raw) return null;

  const clave = textoLimpio(primerValor(raw, ['clave', 'key', 'id']));
  if (!clave) return null;

  const claveUnica = clave.toLowerCase();
  if (clavesUsadas.has(claveUnica)) return null;
  clavesUsadas.add(claveUnica);

  const tipoNormalizado = normalizarTipoCampoRenderer(primerValor(raw, ['tipo', 'type']));
  const codigoCatalogo = textoLimpio(primerValor(raw, ['codigoCatalogo', 'catalogoCodigo', 'catalogCode'])) || null;
  const formula = textoLimpio(primerValor(raw, ['formula'])) || null;
  const campoCanonicoIdRaw = Number(primerValor(raw, ['campoCanonicoId']));
  const campoCanonicoId = Number.isFinite(campoCanonicoIdRaw) && campoCanonicoIdRaw > 0
    ? Math.trunc(campoCanonicoIdRaw)
    : null;
  const esControlesVinculados = campoCanonicoId === 32 || tipoNormalizado.tipo === 'controles-vinculados';
  const definicionMitigacion = obtenerCampoMitigacionVinculada(campoCanonicoId);
  const esMitigacionVinculada = definicionMitigacion !== undefined || tipoNormalizado.tipo === 'mitigacion-vinculada';
  const etiqueta = normalizarEtiquetaVisible(
    textoLimpio(primerValor(raw, ['etiqueta', 'label']))
      || definicionMitigacion?.etiqueta
      || clave
  );
  const claveRenderizada = definicionMitigacion?.clave ?? clave;

  const soloLecturaConfigurado = booleanoSeguro(primerValor(raw, ['soloLectura', 'readOnly']));
  const esCampoMaestro = campoCanonicoId === 2 || campoCanonicoId === 8 || campoCanonicoId === 9;
  const tipoInstitucional = campoCanonicoId === 2 || campoCanonicoId === 8
    ? 'texto'
    : campoCanonicoId === 9
      ? 'texto-largo'
      : esControlesVinculados
        ? 'controles-vinculados'
      : esMitigacionVinculada
        ? 'mitigacion-vinculada'
      : tipoNormalizado.tipo;
  const soloLectura = soloLecturaConfigurado
    || esCampoMaestro
    || esControlesVinculados
    || esMitigacionVinculada
    || tipoNormalizado.tipo === 'formula'
    || tipoNormalizado.tipo === 'desconocido';

  return {
    campoCanonicoId,
    fuenteVinculada: esControlesVinculados
      ? 'RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION'
      : definicionMitigacion?.fuenteVinculada ?? (textoLimpio(primerValor(raw, ['fuenteVinculada', 'source'])) || null),
    cardinalidad: esControlesVinculados
      ? '1:N'
      : definicionMitigacion?.cardinalidad ?? (primerValor(raw, ['cardinalidad']) === '1:1' || primerValor(raw, ['cardinalidad']) === '1:N'
        ? primerValor(raw, ['cardinalidad']) as '1:1' | '1:N'
        : null),
    persistirRespuesta: esControlesVinculados || esMitigacionVinculada ? false : primerValor(raw, ['persistirRespuesta']) !== false,
    clave: claveRenderizada,
    etiqueta,
    tipo: tipoInstitucional,
    tipoOriginal: tipoInstitucional === 'desconocido' ? tipoNormalizado.tipoOriginal : null,
    codigoCatalogo,
    permiteValorManual: booleanoSeguro(primerValor(raw, ['permiteValorManual', 'allowManualValue'])),
    opciones: opcionesSeguras(primerValor(raw, ['opciones', 'options'])),
    formula,
    obligatorio: booleanoSeguro(primerValor(raw, ['obligatorio', 'required'])),
    soloLectura: soloLectura || esMitigacionVinculada,
    anchoColumnas: numeroEnteroEnRango(
      primerValor(raw, ['anchoColumnas', 'ancho', 'width']),
      1,
      1,
      6
    )
  };
}

function normalizarSecciones(valor: unknown): DefinicionFormularioEditable['secciones'] {
  if (!Array.isArray(valor)) return [];

  const clavesUsadas = new Set<string>();

  return valor
    .map((seccion, indiceSeccion) => {
      const raw = comoRegistro(seccion);
      if (!raw) return null;

      const clave = textoLimpio(primerValor(raw, ['clave', 'key', 'id'])) || `seccion_${indiceSeccion + 1}`;
      const titulo = normalizarEtiquetaVisible(textoLimpio(primerValor(raw, ['titulo', 'title'])) || `Sección ${indiceSeccion + 1}`);
      const camposRaw = primerValor(raw, ['campos', 'fields']);
      const campos = Array.isArray(camposRaw)
        ? camposRaw
          .map(campo => normalizarCampo(campo, clavesUsadas))
          .filter(noEsNulo)
        : [];

      return {
        clave,
        titulo,
        orden: numeroEnteroEnRango(primerValor(raw, ['orden', 'order']), indiceSeccion + 1, 0, 100000),
        columnasPorFila: numeroEnteroEnRango(
          primerValor(raw, ['columnasPorFila', 'columnas', 'columns']),
          2,
          1,
          6
        ),
        campos
      };
    })
    .filter(noEsNulo)
    .sort((a, b) => a.orden - b.orden);
}

function normalizarCatalogosVisibles(valor: unknown): DefinicionFormularioEditable['catalogos'] {
  if (!Array.isArray(valor)) return undefined;

  return valor
    .map((catalogo, indiceCatalogo) => {
      const raw = comoRegistro(catalogo);
      if (!raw) return null;

      const codigo = textoLimpio(primerValor(raw, ['codigo', 'code', 'identificador']));
      if (!codigo) return null;

      const elementosRaw = primerValor(raw, ['elementos', 'items', 'opciones']);
      const elementos = Array.isArray(elementosRaw)
        ? elementosRaw
          .map((elemento, indiceElemento) => {
            const rawElemento = comoRegistro(elemento);
            if (!rawElemento) return null;
            const codigoElemento = textoLimpio(primerValor(rawElemento, ['codigo', 'code', 'id']));
            if (!codigoElemento) return null;
            return {
              codigo: codigoElemento,
              valor: normalizarTextoVisibleUtf8(
                textoLimpio(primerValor(rawElemento, ['valor', 'etiqueta', 'label'])) || codigoElemento
              ),
              orden: numeroEnteroEnRango(
                primerValor(rawElemento, ['orden', 'order']),
                indiceElemento + 1,
                0,
                100000
              )
            };
          })
          .filter(noEsNulo)
        : [];

      return {
        codigo,
        nombre: normalizarTextoVisibleUtf8(
          textoLimpio(primerValor(raw, ['nombre', 'etiqueta', 'name'])) || codigo
        ),
        elementos
      };
    })
    .filter(noEsNulo);
}

function objetoDefinicion(valor: unknown): Record<string, unknown> | null {
  if (typeof valor === 'string') {
    if (!valor.trim()) return null;
    try {
      return comoRegistro(JSON.parse(valor));
    } catch {
      return null;
    }
  }

  return comoRegistro(valor);
}

export function normalizarDefinicionFormulario(
  valor: unknown,
  codigoDefecto = '',
  nombreDefecto = ''
): DefinicionFormularioEditable {
  const raw = objetoDefinicion(valor);
  if (!raw) {
    return { codigoFormulario: codigoDefecto, nombreFormulario: nombreDefecto || codigoDefecto, secciones: [] };
  }

  const seccionesRaw = primerValor(raw, ['secciones', 'sections']);
  const catalogosRaw = primerValor(raw, ['catalogos', 'catalogs']);
  const reglasRaw = primerValor(raw, ['reglas', 'reglasCalculo', 'rules']);

  return {
    codigoFormulario: textoLimpio(primerValor(raw, ['codigoFormulario', 'formCode'])) || codigoDefecto,
    nombreFormulario: normalizarTextoVisibleUtf8(
      textoLimpio(primerValor(raw, ['nombreFormulario', 'formName'])) || nombreDefecto || codigoDefecto
    ),
    secciones: normalizarSecciones(seccionesRaw),
    catalogos: normalizarCatalogosVisibles(catalogosRaw),
    reglas: Array.isArray(reglasRaw)
      ? reglasRaw as DefinicionFormularioEditable['reglas']
      : undefined
  };
}

export function normalizarMetodologiaFormulario(
  metodologia: MetodologiaFormulario | null | undefined
): DefinicionFormularioEditable {
  if (!metodologia) {
    return { codigoFormulario: '', nombreFormulario: '', secciones: [] };
  }

  return normalizarDefinicionFormulario({
    codigoFormulario: metodologia.codigo,
    nombreFormulario: metodologia.codigo,
    secciones: metodologia.secciones,
    catalogos: metodologia.catalogos,
    reglas: metodologia.reglas
  }, metodologia.codigo, metodologia.codigo);
}

export function normalizarRespuestasFormulario(valor: unknown): RespuestasFormulario {
  const raw = typeof valor === 'string'
    ? (() => {
        try {
          return comoRegistro(JSON.parse(valor));
        } catch {
          return null;
        }
      })()
    : comoRegistro(valor);

  if (!raw) return {};

  const respuestas: RespuestasFormulario = {};
  for (const [clave, respuesta] of Object.entries(raw)) {
    if (respuesta === null || typeof respuesta === 'string' || typeof respuesta === 'boolean') {
      respuestas[clave] = respuesta;
      continue;
    }

    if (typeof respuesta === 'number') {
      respuestas[clave] = Number.isFinite(respuesta) ? respuesta : null;
      continue;
    }

    if (Array.isArray(respuesta)) {
      respuestas[clave] = Array.from(new Set(
        respuesta
          .map(item => textoLimpio(item))
          .filter(Boolean)
      ));
      continue;
    }

    respuestas[clave] = null;
  }

  return respuestas;
}

export function construirRespuestasFormularioPersistibles(
  respuestas: RespuestasFormulario,
  secciones: SeccionFormulario[]
): RespuestasFormulario {
  const persistibles: RespuestasFormulario = {};
  for (const campo of secciones.flatMap(seccion => seccion.campos)) {
    if (obtenerCampoMaestroRiesgo(campo) !== null) continue;
    if (campo.campoCanonicoId === 32 || campo.tipo === 'controles-vinculados' || campo.persistirRespuesta === false) continue;
    if (Object.prototype.hasOwnProperty.call(respuestas, campo.clave)) {
      persistibles[campo.clave] = respuestas[campo.clave];
    }
  }
  return persistibles;
}

export function tieneValorRespuesta(valor: unknown): boolean {
  if (valor === null || valor === undefined) return false;
  if (Array.isArray(valor)) return valor.length > 0;
  if (typeof valor === 'string') return valor.trim() !== '';
  if (typeof valor === 'number') return Number.isFinite(valor);
  if (typeof valor === 'boolean') return true;
  return false;
}

export function normalizarArtefactoComaFlotante(valor: number): number {
  const tolerancia = Number.EPSILON * Math.max(Number.MIN_VALUE, Math.abs(valor)) * 2;
  for (let decimales = 0; decimales <= 12; decimales++) {
    const factor = 10 ** decimales;
    const escalado = valor * factor;
    if (!Number.isFinite(escalado)) break;
    const candidato = Math.round(escalado) / factor;
    if (Math.abs(valor - candidato) <= tolerancia) return candidato;
  }
  return valor;
}

function numeroPorcentaje(valor: ValorRespuestaFormulario): number | null {
  if (typeof valor === 'number') return Number.isFinite(valor) ? valor : null;
  if (typeof valor !== 'string') return null;
  const texto = valor.trim();
  if (!/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:e[+-]?\d+)?$/i.test(texto)) return null;
  const numero = Number(texto);
  return Number.isFinite(numero) ? numero : null;
}

export function formatearValorRespuesta(
  valor: ValorRespuestaFormulario | undefined,
  tipoDato?: string | null
): string {
  if (valor === null || valor === undefined) return '-';
  if (Array.isArray(valor)) return valor.length > 0 ? valor.join(', ') : '-';
  if (typeof valor === 'boolean') return valor ? 'Sí' : 'No';
  const esPorcentaje = tipoDato?.toUpperCase() === 'PERCENTAGE';
  if (esPorcentaje) {
    const numero = numeroPorcentaje(valor);
    if (numero !== null) {
      const escala = Math.abs(numero) <= 1 ? 100 : 1;
      return `${String(normalizarArtefactoComaFlotante(numero * escala))} %`;
    }
  }
  if (typeof valor === 'number') return Number.isFinite(valor) ? String(normalizarArtefactoComaFlotante(valor)) : '-';
  return valor.trim() || '-';
}
