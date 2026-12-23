import { ReglaCalculoMatrices } from './matrices-riesgos.models';
import { normalizarTextoVisibleUtf8 } from '../utils/text-encoding.util';
import {
  CampoCanonicoCardinalidad,
  CampoCanonicoDescriptor,
  CampoCanonicoModo,
  CampoCanonicoRepresentacion,
  CAMPOS_CANONICOS_82,
  obtenerCampoCanonico,
  obtenerCampoCanonicoPorClave,
  esCapturaManualCanonica,
  esObligatoriedadConfigurableCanonica,
  requiereCapturaManualCanonica
} from './campo-canonico-registry';

export type TipoControlBuilder =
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
  | 'mitigacion-vinculada';

export const CAMPO_CONTROLES_VINCULADOS = {
  tipo: 'controles-vinculados' as const,
  campoCanonicoId: 32,
  clave: 'nivel_automatizacion_controles',
  etiqueta: obtenerCampoCanonico(32)?.etiquetaCanonica ?? 'Nivel de Automatización de los Controles',
  fuenteVinculada: obtenerCampoCanonico(32)?.atributoFuente ?? 'RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION',
  cardinalidad: '1:N' as const
};

export type CampoMitigacionCanonicoId = 40 | 41 | 42 | 43 | 44 | 45 | 46 | 47 | 48 | 49;

export interface CampoMitigacionVinculadaDefinicion {
  tipo: 'mitigacion-vinculada';
  campoCanonicoId: CampoMitigacionCanonicoId;
  clave: string;
  etiqueta: string;
  fuenteVinculada: string;
  cardinalidad: '1:1' | '1:N';
}

const cardinalidadBuilder = (cardinalidad: CampoCanonicoCardinalidad): '1:1' | '1:N' =>
  cardinalidad === 'SINGLE_VALUE' ? '1:1' : '1:N';

const CLAVES_FORMULARIO_LEGACY: Readonly<Record<number, string>> = Object.freeze({
  32: 'nivel_automatizacion_controles',
  40: 'plan_mitigacion_descripcion',
  41: 'cantidad_acciones_mitigacion',
  42: 'actividades_descripcion',
  43: 'cantidad_actividades',
  44: 'plan_monitoreo_seguimiento',
  45: 'plan_responsables',
  46: 'plan_fecha_inicio',
  47: 'plan_fecha_fin',
  48: 'plan_recursos',
  49: 'plan_presupuesto'
});

export function claveFormularioCanonica(campo: CampoCanonicoDescriptor): string {
  return CLAVES_FORMULARIO_LEGACY[campo.campoCanonicoId] ?? campo.claveActual;
}

export function descriptorCampoBuilder(campoCanonicoId: unknown): CampoCanonicoDescriptor | undefined {
  return obtenerCampoCanonico(campoCanonicoId);
}

/**
 * Allowlist única de los vínculos del Bloque 4. Cada entrada representa una
 * posición institucional y no es editable por el usuario del constructor.
 */
export const CAMPOS_MITIGACION_BLOQUE_4: readonly CampoMitigacionVinculadaDefinicion[] = Object.freeze(
  CAMPOS_CANONICOS_82
    .filter(campo => campo.campoCanonicoId >= 40 && campo.campoCanonicoId <= 49)
    .map(campo => ({
      tipo: 'mitigacion-vinculada' as const,
      campoCanonicoId: campo.campoCanonicoId as CampoMitigacionCanonicoId,
      clave: claveFormularioCanonica(campo),
      etiqueta: campo.etiquetaCanonica,
      fuenteVinculada: campo.atributoFuente,
      cardinalidad: cardinalidadBuilder(campo.cardinalidad)
    }))
);

export function obtenerCampoMitigacionVinculada(id: unknown): CampoMitigacionVinculadaDefinicion | undefined {
  const numero = typeof id === 'number' && Number.isInteger(id) ? id : Number(id);
  return CAMPOS_MITIGACION_BLOQUE_4.find(campo => campo.campoCanonicoId === numero);
}

export type JsonObject = Record<string, unknown>;

export interface TipoControlDefinicion {
  tipo: TipoControlBuilder;
  etiqueta: string;
  descripcion: string;
  icono: string;
  categoria: 'basico' | 'seleccion' | 'avanzado';
  grupoInstitucional?: string;
  bloqueInstitucional?: number;
  requiereCatalogo: boolean;
  requiereOpciones: boolean;
  requiereFormula: boolean;
  campoCanonicoId?: number;
  claveInstitucional?: string;
  etiquetaCanonica?: string;
  fuenteVinculada?: string;
  cardinalidad?: '1:1' | '1:N';
  modoInstitucional?: CampoCanonicoModo;
  tipoDatoInstitucional?: string;
  condicionalidad?: string;
  representacionInstitucional?: CampoCanonicoRepresentacion;
  propiedadesProtegidas?: readonly string[];
}

export interface ElementoCatalogoBuilderModel {
  codigo: string;
  valor: string;
  orden: number;
  metadatosOriginales?: JsonObject;
}

export interface CatalogoBuilderModel {
  codigo: string;
  nombre: string;
  elementos: ElementoCatalogoBuilderModel[];
  metadatosOriginales?: JsonObject;
  elementosFuente?: 'elementos' | 'elementosRespaldo';
}

/** Estado de la conciliación de una expresión manual con el catálogo central. */
export type FormulaCoincidenciaEstado = 'pendiente' | 'reutilizada' | 'creada';

export interface CampoBuilderModel {
  id: string;
  clave: string;
  etiqueta: string;
  etiquetaCanonica?: string;
  claveCanonica?: string;
  descripcion?: string;
  tipo: TipoControlBuilder;
  /** Tipo exacto recibido cuando se usó un alias o un tipo aún no editable en el Builder. */
  tipoOriginal?: string;
  campoCanonicoId?: number;
  fuenteVinculada?: string;
  fuenteInstitucional?: string;
  atributoInstitucional?: string;
  modoInstitucional?: CampoCanonicoModo;
  tipoDatoInstitucional?: string;
  condicionalidad?: string;
  cardinalidad?: '1:1' | '1:N';
  representacion?: CampoCanonicoRepresentacion;
  persistirRespuesta?: boolean;
  claveFuente?: 'clave' | 'rutaDatos' | 'identificador';
  catalogoFuente?: 'codigoCatalogo' | 'catalogoCodigo' | 'catalogo';
  formulaFuente?: 'formula' | 'calculo' | 'referenciaCalculo';
  formulaId?: number;
  formulaVersionId?: number;
  formulaCodigo?: string;
  formulaVersion?: number;
  formulaModo?: 'central' | 'manual';
  formulaNombre?: string;
  formulaTipoResultado?: string;
  /** Estado de validación exclusivamente visual; nunca se persiste. */
  formulaValidacion?: 'sin-validar' | 'valida' | 'invalida';
  formulaManualRespaldo?: { expresion: string; nombre?: string; tipoResultado?: string };
  codigoCatalogo?: string;
  permiteValorManual?: boolean;
  opciones?: string[];
  formula?: string;
  obligatorio: boolean;
  soloLectura: boolean;
  placeholder?: string;
  textoAyuda?: string;
  orden?: number;
  anchoColumnas: number; // 1 a 6
  metadatosOriginales?: JsonObject;
}

export interface SeccionBuilderModel {
  id: string;
  clave: string;
  claveFuente?: 'clave' | 'identificador';
  titulo: string;
  orden: number;
  columnasPorFila: number; // 1 a 6
  campos: CampoBuilderModel[];
  metadatosOriginales?: JsonObject;
}

export interface FormBuilderModel {
  codigoFormulario: string;
  nombreFormulario: string;
  descripcion?: string;
  secciones: SeccionBuilderModel[];
  catalogos?: CatalogoBuilderModel[];
  reglas?: ReglaCalculoMatrices[];
  metadatosOriginales?: JsonObject;
  definicionAnidada?: boolean;
  codigoFuente?: 'codigoFormulario' | 'identificador';
  nombreFuente?: 'nombreFormulario' | 'nombre';
  catalogosUbicacion?: 'definicion' | 'raiz';
  catalogosFormaOriginal?: 'array' | 'map';
  reglasFuente?: 'reglas' | 'reglasCalculo';
}

export interface CampoCanonicoBuilderOptions {
  id: string;
  orden: number;
  codigoCatalogo?: string;
  anchoColumnas?: number;
}

/**
 * Construye una posición institucional desde el registro canónico único.
 * La semántica del campo no se duplica en cada consumidor del constructor:
 * clave, representación, fuente, cardinalidad y restricciones salen del
 * manifest 1..82.
 */
export function construirCampoCanonicoBuilderModel(
  descriptor: CampoCanonicoDescriptor,
  opciones: CampoCanonicoBuilderOptions
): CampoBuilderModel {
  const esControlesVinculados = descriptor.campoCanonicoId === CAMPO_CONTROLES_VINCULADOS.campoCanonicoId;
  const mitigacion = obtenerCampoMitigacionVinculada(descriptor.campoCanonicoId);
  const esMitigacionVinculada = mitigacion !== undefined;
  const esProtegido = descriptor.modo !== 'INPUT' && descriptor.modo !== 'CONDITIONAL';
  const clave = esControlesVinculados
    ? CAMPO_CONTROLES_VINCULADOS.clave
    : mitigacion?.clave ?? claveFormularioCanonica(descriptor);
  // Fields 03 and 14 start as normal text inputs. The administrator may explicitly
  // switch them to their authorized institutional selector later in the inspector.
  const tipo = descriptor.campoCanonicoId === 3 || descriptor.campoCanonicoId === 14 ? 'texto' : descriptor.tipoBuilder;
  const obligatorio = esControlesVinculados || esMitigacionVinculada
    ? false
    : requiereCapturaManualCanonica(descriptor);

  return {
    id: opciones.id,
    clave,
    etiqueta: esControlesVinculados
      ? CAMPO_CONTROLES_VINCULADOS.etiqueta
      : mitigacion?.etiqueta ?? descriptor.etiquetaVisiblePredeterminada,
    etiquetaCanonica: descriptor.etiquetaCanonica,
    claveCanonica: descriptor.claveCanonica,
    tipo,
    codigoCatalogo: opciones.codigoCatalogo,
    catalogoFuente: opciones.codigoCatalogo ? 'codigoCatalogo' : undefined,
    permiteValorManual: descriptor.tipoDato === 'CATALOG' ? false : undefined,
    campoCanonicoId: descriptor.campoCanonicoId,
    fuenteVinculada: esControlesVinculados
      ? CAMPO_CONTROLES_VINCULADOS.fuenteVinculada
      : mitigacion?.fuenteVinculada ?? descriptor.atributoFuente,
    fuenteInstitucional: descriptor.fuente,
    atributoInstitucional: descriptor.atributoFuente,
    modoInstitucional: descriptor.modo,
    tipoDatoInstitucional: descriptor.tipoDato,
    condicionalidad: descriptor.condicionalidad,
    representacion: descriptor.representacion,
    cardinalidad: esControlesVinculados
      ? CAMPO_CONTROLES_VINCULADOS.cardinalidad
      : mitigacion?.cardinalidad ?? cardinalidadBuilder(descriptor.cardinalidad),
    persistirRespuesta: esControlesVinculados || esMitigacionVinculada || esProtegido ? false : true,
    obligatorio,
    soloLectura: esControlesVinculados || esMitigacionVinculada || esProtegido || tipo === 'formula',
    orden: opciones.orden,
    anchoColumnas: Math.min(Math.max(opciones.anchoColumnas ?? 1, 1), 6)
  };
}

function siguienteIdentificador(base: string, usados: Set<string>, separador = '_copia'): string {
  const limpio = base.trim() || 'elemento';
  let candidato = `${limpio}${separador}`;
  let indice = 2;
  while (usados.has(candidato.toLowerCase())) {
    candidato = `${limpio}${separador}_${indice}`;
    indice += 1;
  }
  usados.add(candidato.toLowerCase());
  return candidato;
}

/** Duplica una sección dentro del modelo sin compartir referencias ni identificadores técnicos. */
export function duplicarSeccionBuilderModel(model: FormBuilderModel, seccionId: string): { model: FormBuilderModel; seccion: SeccionBuilderModel } | null {
  const indiceOrigen = model.secciones.findIndex(seccion => seccion.id === seccionId);
  if (indiceOrigen < 0) return null;

  const clavesSeccion = new Set(model.secciones.map(seccion => seccion.clave.toLowerCase()));
  const idsSeccion = new Set(model.secciones.map(seccion => seccion.id.toLowerCase()));
  const origen = model.secciones[indiceOrigen];
  const clave = siguienteIdentificador(origen.clave, clavesSeccion);
  const id = siguienteIdentificador(origen.id, idsSeccion, '_copy');
  const clavesCampo = new Set(model.secciones.flatMap(seccion => seccion.campos.map(campo => campo.clave.toLowerCase())));
  const idsCampo = new Set(model.secciones.flatMap(seccion => seccion.campos.map(campo => campo.id.toLowerCase())));
  const campos = origen.campos.map((campo, indice) => {
    const descriptor = descriptorCampoBuilder(campo.campoCanonicoId)
      ?? (campo.claveCanonica ? obtenerCampoCanonicoPorClave(campo.claveCanonica) : undefined);
    return {
      ...clonarJson(campo),
      id: siguienteIdentificador(campo.id || `field_${indice + 1}`, idsCampo, '_copy'),
      // Las posiciones canónicas son reutilizables, pero no pueden recibir una
      // clave técnica alternativa: el validador rechazará la segunda instancia
      // hasta que el administrador decida cuál sección la conserva.
      clave: descriptor ? claveFormularioCanonica(descriptor) : siguienteIdentificador(campo.clave || `campo_${indice + 1}`, clavesCampo),
      orden: campo.orden ?? indice + 1
    };
  });
  const seccion: SeccionBuilderModel = {
    ...clonarJson(origen),
    id,
    clave,
    titulo: `${origen.titulo} (copia)`,
    orden: indiceOrigen + 2,
    campos
  };
  const secciones = [...model.secciones];
  secciones.splice(indiceOrigen + 1, 0, seccion);
  const seccionesOrdenadas = secciones.map((item, indice) => ({ ...item, orden: indice + 1 }));
  return { model: { ...model, secciones: seccionesOrdenadas }, seccion: seccionesOrdenadas[indiceOrigen + 1] };
}

export const TIPOS_CONTROLES_DISPONIBLES: TipoControlDefinicion[] = [
  { tipo: 'texto', etiqueta: 'Texto', descripcion: 'Entrada de texto corto', icono: 'font-size', categoria: 'basico', requiereCatalogo: false, requiereOpciones: false, requiereFormula: false },
  { tipo: 'numero', etiqueta: 'Número', descripcion: 'Valores numéricos enteros o decimales', icono: 'hashtag', categoria: 'basico', requiereCatalogo: false, requiereOpciones: false, requiereFormula: false },
  { tipo: 'fecha', etiqueta: 'Fecha', descripcion: 'Selector de fecha (dd/mm/aaaa)', icono: 'calendar', categoria: 'basico', requiereCatalogo: false, requiereOpciones: false, requiereFormula: false },
  { tipo: 'texto-largo', etiqueta: 'Texto largo', descripcion: 'Área de texto de múltiples líneas', icono: 'align-left', categoria: 'basico', requiereCatalogo: false, requiereOpciones: false, requiereFormula: false },
  { tipo: 'selector-catalogo', etiqueta: 'Lista desplegable', descripcion: 'Selección única desde un catálogo', icono: 'chevron-down-circle', categoria: 'seleccion', requiereCatalogo: true, requiereOpciones: false, requiereFormula: false },
  { tipo: 'radio', etiqueta: 'Opciones de radio', descripcion: 'Botones de selección exclusiva', icono: 'radio-button-checked', categoria: 'seleccion', requiereCatalogo: false, requiereOpciones: true, requiereFormula: false },
  { tipo: 'catalogo-multiple', etiqueta: 'Lista de checkbox', descripcion: 'Selección múltiple de elementos', icono: 'check-square-list', categoria: 'seleccion', requiereCatalogo: true, requiereOpciones: false, requiereFormula: false },
  { tipo: 'checkbox', etiqueta: 'Checkbox simple', descripcion: 'Casilla de verificación Sí/No', icono: 'check-box', categoria: 'seleccion', requiereCatalogo: false, requiereOpciones: false, requiereFormula: false },
  { tipo: 'formula', etiqueta: 'Fórmula', descripcion: 'Campo calculado automáticamente', icono: 'function', categoria: 'avanzado', requiereCatalogo: false, requiereOpciones: false, requiereFormula: true },
  { tipo: 'controles-vinculados', etiqueta: 'Controles vinculados', descripcion: 'Proyección de controles asociados a la evaluación, solo lectura', icono: 'list', categoria: 'avanzado', requiereCatalogo: false, requiereOpciones: false, requiereFormula: false, campoCanonicoId: 32, claveInstitucional: CAMPO_CONTROLES_VINCULADOS.clave, fuenteVinculada: CAMPO_CONTROLES_VINCULADOS.fuenteVinculada, cardinalidad: CAMPO_CONTROLES_VINCULADOS.cardinalidad },
  ...CAMPOS_MITIGACION_BLOQUE_4.map(campo => ({
    tipo: campo.tipo,
    etiqueta: campo.etiqueta,
    descripcion: `Vínculo institucional de solo lectura · ${campo.fuenteVinculada}`,
    icono: 'list',
    categoria: 'avanzado' as const,
    requiereCatalogo: false,
    requiereOpciones: false,
    requiereFormula: false,
    campoCanonicoId: campo.campoCanonicoId,
    claveInstitucional: campo.clave,
    fuenteVinculada: campo.fuenteVinculada,
    cardinalidad: campo.cardinalidad
  }))
];

function iconoParaCampoCanonico(campo: CampoCanonicoDescriptor): string {
  if (campo.tipoBuilder === 'formula') return 'function';
  if (campo.tipoBuilder === 'selector-catalogo') return 'chevron-down-circle';
  if (campo.tipoBuilder === 'fecha') return 'calendar';
  if (campo.tipoBuilder === 'numero') return 'hashtag';
  if (campo.tipoBuilder === 'texto-largo') return 'align-left';
  if (campo.tipoBuilder === 'controles-vinculados' || campo.tipoBuilder === 'mitigacion-vinculada') return 'list';
  return 'font-size';
}

function categoriaParaCampoCanonico(campo: CampoCanonicoDescriptor): TipoControlDefinicion['categoria'] {
  if (campo.tipoBuilder === 'selector-catalogo' || campo.tipoBuilder === 'radio' || campo.tipoBuilder === 'catalogo-multiple' || campo.tipoBuilder === 'checkbox') return 'seleccion';
  if (campo.tipoBuilder === 'formula' || campo.tipoBuilder === 'controles-vinculados' || campo.tipoBuilder === 'mitigacion-vinculada' || campo.modo !== 'INPUT') return 'avanzado';
  return 'basico';
}

function tipoDefinicionCanonica(campo: CampoCanonicoDescriptor): TipoControlDefinicion {
  return {
    tipo: campo.tipoBuilder,
    etiqueta: campo.etiquetaVisiblePredeterminada,
    descripcion: `${campo.modo === 'INPUT' || campo.modo === 'CONDITIONAL' ? 'Campo configurable' : 'Campo institucional protegido'} · ${campo.fuente}`,
    icono: iconoParaCampoCanonico(campo),
    categoria: categoriaParaCampoCanonico(campo),
    grupoInstitucional: `B${campo.bloque} · ${campo.bloqueEtiqueta}`,
    bloqueInstitucional: campo.bloque,
    requiereCatalogo: campo.tipoBuilder === 'selector-catalogo',
    requiereOpciones: false,
    requiereFormula: campo.tipoBuilder === 'formula',
    campoCanonicoId: campo.campoCanonicoId,
    claveInstitucional: claveFormularioCanonica(campo),
    etiquetaCanonica: campo.etiquetaCanonica,
    fuenteVinculada: campo.atributoFuente,
    cardinalidad: cardinalidadBuilder(campo.cardinalidad),
    modoInstitucional: campo.modo,
    tipoDatoInstitucional: campo.tipoDato,
    condicionalidad: campo.condicionalidad,
    representacionInstitucional: campo.representacion,
    propiedadesProtegidas: campo.propiedadesProtegidas
  };
}

/** Catálogo institucional completo. Las definiciones se derivan del registro 82/82. */
export const CAMPOS_CANONICOS_DISPONIBLES: readonly TipoControlDefinicion[] = Object.freeze(
  CAMPOS_CANONICOS_82.map(tipoDefinicionCanonica)
);

/** Biblioteca usada por el constructor: controles genéricos más los 82 campos canónicos. */
export const TIPOS_CONTROLES_BIBLIOTECA: readonly TipoControlDefinicion[] = Object.freeze([
  // Los controles genéricos no representan posiciones institucionales. Los
  // vínculos 32 y 40–49 que se mantuvieron en TIPOS_CONTROLES_DISPONIBLES
  // por compatibilidad del inspector no deben desplazar sus descriptores
  // canónicos ni aparecer como campos avanzados sin bloque.
  ...TIPOS_CONTROLES_DISPONIBLES.filter(control => control.campoCanonicoId === undefined),
  ...CAMPOS_CANONICOS_DISPONIBLES
]);

function esObjeto(value: unknown): value is JsonObject {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function clonarJson<T>(value: T): T {
  if (value === undefined || value === null) return value;
  return JSON.parse(JSON.stringify(value)) as T;
}

function texto(value: unknown): string | undefined {
  return typeof value === 'string' && value.trim() !== '' ? value : undefined;
}

function textoVisible(value: unknown): string | undefined {
  const valor = texto(value);
  return valor ? normalizarTextoVisibleUtf8(valor) : undefined;
}

function etiquetaVisiblePermitida(
  etiqueta: unknown,
  descriptor: CampoCanonicoDescriptor | undefined,
  fallback: string
): string {
  const etiquetaNormalizada = textoVisible(etiqueta);
  return descriptor?.configurabilidad.etiquetaVisible !== false && etiquetaNormalizada
    ? etiquetaNormalizada
    : fallback;
}

function numeroEnteroPositivo(value: unknown, fallback: number): number {
  return typeof value === 'number' && Number.isInteger(value) && value > 0 ? value : fallback;
}

function normalizarTipoBuilder(value: unknown): { tipo: TipoControlBuilder; tipoOriginal?: string } {
  const original = texto(value) ?? 'texto';
  const normalizado = original.trim().toLowerCase().replace(/_/g, '-');
  let tipo: TipoControlBuilder;

  switch (normalizado) {
    case 'texto': tipo = 'texto'; break;
    case 'numero':
    case 'numérico':
    case 'numerico':
    case 'entero':
    case 'decimal': tipo = 'numero'; break;
    case 'fecha': tipo = 'fecha'; break;
    case 'texto-largo':
    case 'textarea':
    case 'area-texto': tipo = 'texto-largo'; break;
    case 'selector-catalogo':
    case 'catalogo':
    case 'select':
    case 'seleccion': tipo = 'selector-catalogo'; break;
    case 'radio':
    case 'opciones': tipo = 'radio'; break;
    case 'catalogo-multiple':
    case 'multiselect':
    case 'seleccion-multiple': tipo = 'catalogo-multiple'; break;
    case 'checkbox':
    case 'sino':
    case 'bool':
    case 'booleano': tipo = 'checkbox'; break;
    case 'formula':
    case 'calculado':
    case 'calculo-sistema':
    case 'texto-calculado': tipo = 'formula'; break;
    case 'controles-vinculados':
    case 'referencia-controles':
    case 'controles-relacionados':
    case 'linked-controls':
    case 'repeater-controles': tipo = 'controles-vinculados'; break;
    case 'mitigacion-vinculada':
    case 'planes-vinculados':
    case 'actividades-vinculadas': tipo = 'mitigacion-vinculada'; break;
    default: tipo = 'texto'; break;
  }

  return original === tipo ? { tipo } : { tipo, tipoOriginal: original };
}

function serializarTipo(campo: CampoBuilderModel): string {
  if (campo.tipo === CAMPO_CONTROLES_VINCULADOS.tipo) return CAMPO_CONTROLES_VINCULADOS.tipo;
  if (campo.tipo === 'mitigacion-vinculada') return 'mitigacion-vinculada';
  if (!campo.tipoOriginal) return campo.tipo;
  return normalizarTipoBuilder(campo.tipoOriginal).tipo === campo.tipo ? campo.tipoOriginal : campo.tipo;
}

function normalizarCatalogos(rawCatalogos: unknown): { catalogos?: CatalogoBuilderModel[]; forma?: 'array' | 'map' } {
  if (Array.isArray(rawCatalogos)) {
    return {
      forma: 'array',
      catalogos: rawCatalogos
        .map((raw, index) => normalizarCatalogo(raw, undefined, index))
        .filter((catalogo): catalogo is CatalogoBuilderModel => catalogo !== null)
    };
  }

  if (esObjeto(rawCatalogos)) {
    return {
      forma: 'map',
      catalogos: Object.entries(rawCatalogos)
        .map(([codigo, raw], index) => normalizarCatalogo(raw, codigo, index))
        .filter((catalogo): catalogo is CatalogoBuilderModel => catalogo !== null)
    };
  }

  return {};
}

function normalizarCatalogo(raw: unknown, codigoMapa: string | undefined, index: number): CatalogoBuilderModel | null {
  if (!esObjeto(raw)) return null;

  const codigo = texto(raw['codigo']) ?? texto(raw['identificador']) ?? codigoMapa ?? `CATALOGO_${index + 1}`;
  const nombre = textoVisible(raw['nombre']) ?? textoVisible(raw['etiqueta']) ?? textoVisible(raw['descripcion']) ?? codigo;
  const elementosFuente: 'elementos' | 'elementosRespaldo' = Array.isArray(raw['elementos']) ? 'elementos' : 'elementosRespaldo';
  const rawElementos = Array.isArray(raw[elementosFuente]) ? raw[elementosFuente] as unknown[] : [];
  const elementos: ElementoCatalogoBuilderModel[] = rawElementos
    .filter(esObjeto)
    .map((elemento, elementoIndex) => ({
      codigo: texto(elemento['codigo']) ?? `ELEMENTO_${elementoIndex + 1}`,
      valor: textoVisible(elemento['valor']) ?? textoVisible(elemento['etiqueta']) ?? texto(elemento['codigo']) ?? `Elemento ${elementoIndex + 1}`,
      orden: numeroEnteroPositivo(elemento['orden'], elementoIndex + 1),
      metadatosOriginales: clonarJson(elemento)
    }));

  return {
    codigo,
    nombre,
    elementos,
    elementosFuente,
    metadatosOriginales: clonarJson(raw)
  };
}

function serializarCatalogo(catalogo: CatalogoBuilderModel, forma: 'array' | 'map'): JsonObject {
  const raw = clonarJson(catalogo.metadatosOriginales ?? {});

  if ('identificador' in raw && !('codigo' in raw)) raw['identificador'] = catalogo.codigo;
  else raw['codigo'] = catalogo.codigo;

  if ('nombre' in raw || forma === 'array') raw['nombre'] = catalogo.nombre;
  else if ('etiqueta' in raw) raw['etiqueta'] = catalogo.nombre;
  else if ('descripcion' in raw && raw['descripcion'] !== null) raw['descripcion'] = catalogo.nombre;

  const fuente = catalogo.elementosFuente ?? 'elementos';
  raw[fuente] = catalogo.elementos.map((elemento, index) => {
    const original = clonarJson(elemento.metadatosOriginales ?? {});
    original['codigo'] = elemento.codigo;
    if ('valor' in original || !('etiqueta' in original)) original['valor'] = elemento.valor;
    if ('etiqueta' in original) original['etiqueta'] = elemento.valor;
    if ('orden' in original || forma === 'array') original['orden'] = elemento.orden || index + 1;
    return original;
  });

  return raw;
}

function construirModeloVacio(defaultCodigo: string, defaultNombre: string): FormBuilderModel {
  return {
    codigoFormulario: defaultCodigo,
    nombreFormulario: defaultNombre,
    secciones: [{ id: 'sec_1', clave: 'general', titulo: 'Datos Generales', orden: 1, columnasPorFila: 2, campos: [] }]
  };
}

export function normalizarJsonABuilderModel(jsonStr: string, defaultCodigo: string = 'FORM_DINAMICO', defaultNombre: string = 'Formulario Dinámico'): FormBuilderModel {
  if (!jsonStr || jsonStr.trim() === '') return construirModeloVacio(defaultCodigo, defaultNombre);

  try {
    const parsed = JSON.parse(jsonStr) as unknown;
    if (!esObjeto(parsed)) return construirModeloVacio(defaultCodigo, defaultNombre);

    const rawRaiz = parsed;
    const definicionAnidada = esObjeto(rawRaiz['definicionFormulario']);
    const rawDefinicion = definicionAnidada ? rawRaiz['definicionFormulario'] as JsonObject : rawRaiz;
    const seccionesRaw = Array.isArray(rawDefinicion['secciones']) ? rawDefinicion['secciones'] as unknown[] : [];

    const secciones: SeccionBuilderModel[] = seccionesRaw.filter(esObjeto).map((sec, secIdx) => {
      const camposRaw = Array.isArray(sec['campos']) ? sec['campos'] as unknown[] : [];
      const campos: CampoBuilderModel[] = camposRaw.filter(esObjeto).map((cmp, cmpIdx) => {
        const claveFuente: CampoBuilderModel['claveFuente'] = texto(cmp['clave']) ? 'clave' : texto(cmp['rutaDatos']) ? 'rutaDatos' : 'identificador';
        const descriptor = descriptorCampoBuilder(cmp['campoCanonicoId'])
          ?? (typeof cmp['claveCanonica'] === 'string' && cmp['claveCanonica'].trim()
            ? obtenerCampoCanonicoPorClave(cmp['claveCanonica'])
            : undefined);
        const tipoNormalizado = normalizarTipoBuilder(cmp['tipo']);
        const tipoResuelto = descriptor?.campoCanonicoId === 3 || descriptor?.campoCanonicoId === 14
          ? tipoNormalizado
          : descriptor
            ? { tipo: descriptor.tipoBuilder as TipoControlBuilder }
            : tipoNormalizado;
        const esControlesVinculados = tipoResuelto.tipo === CAMPO_CONTROLES_VINCULADOS.tipo;
        const definicionMitigacion = tipoResuelto.tipo === 'mitigacion-vinculada'
          ? obtenerCampoMitigacionVinculada(descriptor?.campoCanonicoId ?? cmp['campoCanonicoId'])
          : undefined;
        const esMitigacionVinculada = definicionMitigacion !== undefined;
        const clave = descriptor
          ? claveFormularioCanonica(descriptor)
          : texto(cmp[claveFuente]) ?? (esControlesVinculados
            ? CAMPO_CONTROLES_VINCULADOS.clave
            : definicionMitigacion?.clave ?? `campo_${cmpIdx + 1}`);
        const esProtegido = !!descriptor && descriptor.modo !== 'INPUT' && descriptor.modo !== 'CONDITIONAL';
        const catalogoFuente: CampoBuilderModel['catalogoFuente'] | undefined = texto(cmp['codigoCatalogo']) ? 'codigoCatalogo' : texto(cmp['catalogoCodigo']) ? 'catalogoCodigo' : texto(cmp['catalogo']) ? 'catalogo' : undefined;
        const formulaFuente: CampoBuilderModel['formulaFuente'] | undefined = texto(cmp['formula']) ? 'formula' : texto(cmp['calculo']) ? 'calculo' : texto(cmp['referenciaCalculo']) ? 'referenciaCalculo' : undefined;

        return {
          id: `field_${texto(cmp['identificador']) ?? clave}`,
          clave,
          claveFuente,
          etiqueta: etiquetaVisiblePermitida(
            cmp['etiqueta'],
            descriptor,
            esControlesVinculados
              ? CAMPO_CONTROLES_VINCULADOS.etiqueta
              : esMitigacionVinculada
                ? definicionMitigacion.etiqueta
                : descriptor?.etiquetaVisiblePredeterminada ?? `Campo ${cmpIdx + 1}`
          ),
          etiquetaCanonica: descriptor?.etiquetaCanonica,
          claveCanonica: descriptor?.claveCanonica,
          descripcion: textoVisible(cmp['descripcion']),
          tipo: tipoResuelto.tipo,
          tipoOriginal: tipoResuelto.tipoOriginal,
          catalogoFuente,
          formulaFuente,
          codigoCatalogo: catalogoFuente ? texto(cmp[catalogoFuente]) : undefined,
          permiteValorManual: cmp['permiteValorManual'] === true,
          opciones: Array.isArray(cmp['opciones'])
            ? (cmp['opciones'] as unknown[])
              .filter((opcion): opcion is string => typeof opcion === 'string')
              .map(opcion => normalizarTextoVisibleUtf8(opcion))
            : undefined,
          formula: formulaFuente ? texto(cmp[formulaFuente]) : undefined,
          formulaId: typeof cmp['formulaId'] === 'number' ? cmp['formulaId'] : undefined,
          formulaVersionId: typeof cmp['formulaVersionId'] === 'number' ? cmp['formulaVersionId'] : undefined,
          formulaCodigo: texto(cmp['formulaCodigo']),
          formulaVersion: typeof cmp['formulaVersion'] === 'number' ? cmp['formulaVersion'] : undefined,
          formulaModo: cmp['formulaModo'] === 'manual' || cmp['formulaModo'] === 'central'
            ? cmp['formulaModo']
            : (typeof cmp['formulaVersionId'] === 'number' && cmp['formulaVersionId'] > 0 ? 'central' : formulaFuente ? 'manual' : undefined),
          formulaNombre: textoVisible(cmp['formulaNombre']),
          formulaTipoResultado: texto(cmp['formulaTipoResultado'])?.toUpperCase(),
          campoCanonicoId: descriptor?.campoCanonicoId ?? (typeof cmp['campoCanonicoId'] === 'number'
            ? cmp['campoCanonicoId']
            : esControlesVinculados
              ? CAMPO_CONTROLES_VINCULADOS.campoCanonicoId
              : definicionMitigacion?.campoCanonicoId),
          fuenteVinculada: esControlesVinculados
            ? CAMPO_CONTROLES_VINCULADOS.fuenteVinculada
            : definicionMitigacion?.fuenteVinculada ?? texto(cmp['fuenteVinculada']),
          fuenteInstitucional: descriptor?.fuente,
          atributoInstitucional: descriptor?.atributoFuente,
          modoInstitucional: descriptor?.modo,
          tipoDatoInstitucional: descriptor?.tipoDato,
          condicionalidad: descriptor?.condicionalidad,
          representacion: descriptor?.representacion,
          cardinalidad: esControlesVinculados
            ? CAMPO_CONTROLES_VINCULADOS.cardinalidad
            : definicionMitigacion?.cardinalidad ?? (descriptor ? (descriptor.cardinalidad === 'SINGLE_VALUE' ? '1:1' : '1:N') : (cmp['cardinalidad'] === '1:1' || cmp['cardinalidad'] === '1:N' ? cmp['cardinalidad'] : undefined)),
          persistirRespuesta: descriptor ? !esProtegido : esControlesVinculados || esMitigacionVinculada ? false : (cmp['persistirRespuesta'] !== false),
          obligatorio: descriptor
            ? esControlesVinculados || esMitigacionVinculada
              ? false
              : esObligatoriedadConfigurableCanonica(descriptor)
                ? cmp['obligatorio'] === true
                : requiereCapturaManualCanonica(descriptor)
            : esControlesVinculados || esMitigacionVinculada ? false : !!cmp['obligatorio'],
          soloLectura: descriptor ? esProtegido || !!cmp['soloLectura'] || tipoResuelto.tipo === 'formula' : esControlesVinculados || esMitigacionVinculada || !!cmp['soloLectura'] || tipoResuelto.tipo === 'formula',
          placeholder: textoVisible(cmp['placeholder']),
          textoAyuda: textoVisible(cmp['textoAyuda']),
          orden: numeroEnteroPositivo(cmp['orden'], cmpIdx + 1),
          anchoColumnas: typeof cmp['anchoColumnas'] === 'number' && cmp['anchoColumnas'] >= 1 && cmp['anchoColumnas'] <= 6 ? cmp['anchoColumnas'] : 1,
          metadatosOriginales: clonarJson(cmp)
        };
      });

      const claveFuente: SeccionBuilderModel['claveFuente'] = texto(sec['clave']) ? 'clave' : 'identificador';
      const clave = texto(sec[claveFuente]) ?? `seccion_${secIdx + 1}`;
      return {
        id: `sec_${texto(sec['identificador']) ?? clave}`,
        clave,
        claveFuente,
        titulo: textoVisible(sec['titulo']) ?? `Sección ${secIdx + 1}`,
        orden: numeroEnteroPositivo(sec['orden'], secIdx + 1),
        columnasPorFila: typeof sec['columnasPorFila'] === 'number' && sec['columnasPorFila'] >= 1 && sec['columnasPorFila'] <= 6 ? sec['columnasPorFila'] : 2,
        campos,
        metadatosOriginales: clonarJson(sec)
      };
    });

    const catalogosUbicacion: FormBuilderModel['catalogosUbicacion'] = rawDefinicion['catalogos'] !== undefined ? 'definicion' : rawRaiz['catalogos'] !== undefined ? 'raiz' : undefined;
    const rawCatalogos = catalogosUbicacion === 'definicion' ? rawDefinicion['catalogos'] : catalogosUbicacion === 'raiz' ? rawRaiz['catalogos'] : undefined;
    const catalogosNormalizados = normalizarCatalogos(rawCatalogos);

    const reglasFuente: FormBuilderModel['reglasFuente'] = Array.isArray(rawDefinicion['reglas']) ? 'reglas' : Array.isArray(rawDefinicion['reglasCalculo']) ? 'reglasCalculo' : undefined;
    const reglas = reglasFuente ? clonarJson(rawDefinicion[reglasFuente] as ReglaCalculoMatrices[]) : undefined;
    const codigoFuente: FormBuilderModel['codigoFuente'] = texto(rawDefinicion['codigoFormulario']) ? 'codigoFormulario' : 'identificador';
    const nombreFuente: FormBuilderModel['nombreFuente'] = texto(rawDefinicion['nombreFormulario']) ? 'nombreFormulario' : 'nombre';

    return {
      codigoFormulario: texto(rawDefinicion[codigoFuente]) ?? defaultCodigo,
      nombreFormulario: textoVisible(rawDefinicion[nombreFuente]) ?? normalizarTextoVisibleUtf8(defaultNombre),
      descripcion: textoVisible(rawDefinicion['descripcion']),
      secciones: secciones.length > 0 ? secciones : construirModeloVacio(defaultCodigo, defaultNombre).secciones,
      catalogos: catalogosNormalizados.catalogos,
      reglas,
      metadatosOriginales: clonarJson(rawRaiz),
      definicionAnidada,
      codigoFuente,
      nombreFuente,
      catalogosUbicacion,
      catalogosFormaOriginal: catalogosNormalizados.forma,
      reglasFuente
    };
  } catch {
    return construirModeloVacio(defaultCodigo, defaultNombre);
  }
}

function serializarCampo(campo: CampoBuilderModel, index: number): JsonObject {
  const esNuevo = !campo.metadatosOriginales;
  const raw = clonarJson(campo.metadatosOriginales ?? {});
  const descriptor = descriptorCampoBuilder(campo.campoCanonicoId)
    ?? (campo.claveCanonica ? obtenerCampoCanonicoPorClave(campo.claveCanonica) : undefined);
  const claveFuente = campo.claveFuente ?? 'clave';
  const esControlesVinculados = campo.tipo === CAMPO_CONTROLES_VINCULADOS.tipo;
  const definicionMitigacion = campo.tipo === 'mitigacion-vinculada'
    ? obtenerCampoMitigacionVinculada(campo.campoCanonicoId)
    : undefined;
  const esMitigacionVinculada = definicionMitigacion !== undefined;
  raw[claveFuente] = descriptor
    ? claveFormularioCanonica(descriptor)
    : esControlesVinculados
    ? CAMPO_CONTROLES_VINCULADOS.clave
    : esMitigacionVinculada
      ? definicionMitigacion.clave
    : campo.clave;
  raw['etiqueta'] = etiquetaVisiblePermitida(
    campo.etiqueta,
    descriptor,
    esControlesVinculados
      ? CAMPO_CONTROLES_VINCULADOS.etiqueta
      : esMitigacionVinculada
        ? definicionMitigacion.etiqueta
        : descriptor?.etiquetaVisiblePredeterminada ?? campo.etiqueta
  );
  raw['tipo'] = descriptor?.campoCanonicoId === 3
    ? campo.tipo === 'texto' && !campo.codigoCatalogo ? 'texto' : descriptor.tipoBuilder
    : descriptor?.campoCanonicoId === 14
      ? campo.tipo === 'selector-catalogo' ? 'selector-catalogo' : 'texto'
      : descriptor ? descriptor.tipoBuilder : serializarTipo(campo);
  const campoProtegido = !!descriptor && !esCapturaManualCanonica(descriptor);
  raw['obligatorio'] = esControlesVinculados || esMitigacionVinculada || campoProtegido
    ? false
    : descriptor && requiereCapturaManualCanonica(descriptor)
      ? true
      : !!campo.obligatorio;
  raw['soloLectura'] = esControlesVinculados || esMitigacionVinculada || campoProtegido || campo.soloLectura;

  if (descriptor) {
    raw['campoCanonicoId'] = descriptor.campoCanonicoId;
    raw['claveCanonica'] = descriptor.claveCanonica;
    raw['etiquetaCanonica'] = descriptor.etiquetaCanonica;
    raw['fuenteInstitucional'] = descriptor.fuente;
    raw['atributoInstitucional'] = descriptor.atributoFuente;
    raw['fuenteVinculada'] = descriptor.atributoFuente;
    raw['cardinalidad'] = descriptor.cardinalidad === 'SINGLE_VALUE' ? '1:1' : '1:N';
    raw['modoInstitucional'] = descriptor.modo;
    raw['tipoDatoInstitucional'] = descriptor.tipoDato;
    raw['condicionalidad'] = descriptor.condicionalidad;
    raw['representacion'] = campo.representacion ?? descriptor.representacion;
    if (campoProtegido) raw['persistirRespuesta'] = false;
    else if (esCapturaManualCanonica(descriptor)) raw['persistirRespuesta'] = true;
  }

  // Las vinculaciones no persisten respuestas escalares, pero sí pueden
  // conservar las propiedades de presentación autorizadas por la plantilla.
  // Esto debe ocurrir antes de cualquier limpieza específica del vínculo.
  if ('orden' in raw || campo.orden !== undefined) raw['orden'] = campo.orden ?? index + 1;
  if (esNuevo || 'anchoColumnas' in raw || campo.anchoColumnas !== 1) raw['anchoColumnas'] = campo.anchoColumnas;
  if (campo.descripcion !== undefined || 'descripcion' in raw) raw['descripcion'] = campo.descripcion ?? raw['descripcion'];
  if (campo.textoAyuda !== undefined || 'textoAyuda' in raw) raw['textoAyuda'] = campo.textoAyuda ?? raw['textoAyuda'];

  if (esControlesVinculados || esMitigacionVinculada) {
    const vinculacion = esControlesVinculados ? CAMPO_CONTROLES_VINCULADOS : definicionMitigacion!;
    raw['campoCanonicoId'] = vinculacion.campoCanonicoId;
    raw['fuenteVinculada'] = vinculacion.fuenteVinculada;
    raw['cardinalidad'] = vinculacion.cardinalidad;
    raw['persistirRespuesta'] = false;
    for (const propiedad of [
      'valor', 'valorInicial', 'valorPorDefecto', 'defaultValue',
      'formula', 'calculo', 'referenciaCalculo', 'formulaId',
      'formulaVersionId', 'formulaCodigo', 'formulaVersion', 'formulaModo',
      'formulaNombre', 'formulaTipoResultado', 'codigoCatalogo',
      'catalogoCodigo', 'catalogo', 'opciones', 'permiteValorManual'
    ]) {
      delete raw[propiedad];
    }
    delete raw['placeholder'];
    return raw;
  }

  if ('orden' in raw || campo.orden !== undefined) raw['orden'] = campo.orden ?? index + 1;
  if (esNuevo || 'anchoColumnas' in raw || campo.anchoColumnas !== 1) raw['anchoColumnas'] = campo.anchoColumnas;
  if (campo.descripcion !== undefined || 'descripcion' in raw) raw['descripcion'] = campo.descripcion ?? raw['descripcion'];
  if (campo.placeholder !== undefined || 'placeholder' in raw) raw['placeholder'] = campo.placeholder ?? raw['placeholder'];
  if (campo.textoAyuda !== undefined || 'textoAyuda' in raw) raw['textoAyuda'] = campo.textoAyuda ?? raw['textoAyuda'];

  const catalogoFuente = campo.catalogoFuente ?? ('codigoCatalogo' in raw ? 'codigoCatalogo' : 'catalogo' in raw ? 'catalogo' : 'codigoCatalogo');
  const esDualTextoSelector = descriptor?.campoCanonicoId === 3 || descriptor?.campoCanonicoId === 14;
  if (esDualTextoSelector && campo.tipo === 'texto') {
    delete raw['codigoCatalogo'];
    delete raw['catalogoCodigo'];
    delete raw['catalogo'];
    if (descriptor?.campoCanonicoId === 14) delete raw['permiteValorManual'];
  } else if (esDualTextoSelector && campo.codigoCatalogo) {
    for (const key of ['codigoCatalogo', 'catalogoCodigo', 'catalogo']) {
      if (key !== catalogoFuente) delete raw[key];
    }
    raw[catalogoFuente] = campo.codigoCatalogo;
  } else if (campo.codigoCatalogo) {
    raw[catalogoFuente] = campo.codigoCatalogo;
  } else if (esNuevo || catalogoFuente in raw) {
    raw[catalogoFuente] = null;
  }
  if (descriptor?.tipoDato === 'CATALOG' && esCapturaManualCanonica(descriptor)) {
    raw['permiteValorManual'] = false;
  } else if (descriptor?.campoCanonicoId === 14 && campo.tipo === 'texto') {
    delete raw['permiteValorManual'];
  } else if (campo.permiteValorManual || 'permiteValorManual' in raw) {
    raw['permiteValorManual'] = !!campo.permiteValorManual;
  }

  if (campo.opciones && campo.opciones.length > 0) raw['opciones'] = campo.opciones;
  else if (esNuevo || 'opciones' in raw) raw['opciones'] = null;

  const formulaFuente = campo.formulaFuente ?? ('formula' in raw ? 'formula' : 'calculo' in raw ? 'calculo' : 'formula');
  const formulaCentralSeleccionada = Number.isInteger(campo.formulaVersionId) && (campo.formulaVersionId ?? 0) > 0
    && !!campo.formulaCodigo?.trim();
  if (formulaCentralSeleccionada) {
    // La vinculación RL_MR_FORMULA_USOS es la única fuente ejecutable de una
    // fórmula central. El texto se mantiene en memoria para la vista previa,
    // pero nunca se duplica en la definición persistida.
    delete raw['formula'];
    delete raw['calculo'];
    delete raw['referenciaCalculo'];
    raw['formulaModo'] = 'central';
    delete raw['formulaNombre'];
    delete raw['formulaTipoResultado'];
  } else if (campo.formula) raw[formulaFuente] = campo.formula;
  else if (esNuevo || formulaFuente in raw) raw[formulaFuente] = null;
  if (!formulaCentralSeleccionada && campo.formula) {
    raw['formulaModo'] = 'manual';
    if (campo.formulaNombre?.trim()) raw['formulaNombre'] = campo.formulaNombre.trim();
    else delete raw['formulaNombre'];
    if (campo.formulaTipoResultado?.trim()) raw['formulaTipoResultado'] = campo.formulaTipoResultado.trim().toUpperCase();
    else delete raw['formulaTipoResultado'];
  }
  const centralFormulaKeys = ['formulaId', 'formulaVersionId', 'formulaCodigo', 'formulaVersion'];
  if (formulaCentralSeleccionada) {
    const centralValues: Array<[string, unknown]> = [
      ['formulaId', campo.formulaId],
      ['formulaVersionId', campo.formulaVersionId],
      ['formulaCodigo', campo.formulaCodigo],
      ['formulaVersion', campo.formulaVersion]
    ];
    for (const [key, value] of centralValues) {
      if (value !== undefined) raw[key] = value;
      else delete raw[key];
    }
  } else {
    // A manual expression must not carry stale central identity metadata from
    // a previous selection; only a published central binding is executable.
    for (const key of centralFormulaKeys) delete raw[key];
  }

  return raw;
}

function serializarSeccion(seccion: SeccionBuilderModel, index: number): JsonObject {
  const esNueva = !seccion.metadatosOriginales;
  const raw = clonarJson(seccion.metadatosOriginales ?? {});
  raw[seccion.claveFuente ?? 'clave'] = seccion.clave;
  raw['titulo'] = seccion.titulo;
  raw['orden'] = seccion.orden || index + 1;
  if (esNueva || 'columnasPorFila' in raw || seccion.columnasPorFila !== 2) raw['columnasPorFila'] = seccion.columnasPorFila;
  raw['campos'] = seccion.campos.map((campo, index) => serializarCampo(campo, index));
  return raw;
}

export function serializarBuilderModelAJson(model: FormBuilderModel): string {
  const raiz = clonarJson(model.metadatosOriginales ?? {});
  const definicion = model.definicionAnidada && esObjeto(raiz['definicionFormulario'])
    ? clonarJson(raiz['definicionFormulario'] as JsonObject)
    : model.definicionAnidada ? {} : raiz;

  definicion[model.codigoFuente ?? 'codigoFormulario'] = model.codigoFormulario;
  definicion[model.nombreFuente ?? 'nombreFormulario'] = model.nombreFormulario;
  if (model.descripcion !== undefined || 'descripcion' in definicion) definicion['descripcion'] = model.descripcion ?? definicion['descripcion'];
  definicion['secciones'] = model.secciones.map((seccion, index) => serializarSeccion(seccion, index));

  if (model.catalogos) {
    const forma = model.catalogosFormaOriginal ?? 'array';
    const serializados = model.catalogos.map(catalogo => serializarCatalogo(catalogo, forma));
    const valorCatalogos: unknown = forma === 'map'
      ? Object.fromEntries(model.catalogos.map((catalogo, index) => [catalogo.codigo, serializados[index]]))
      : serializados;

    if (model.catalogosUbicacion === 'raiz' && model.definicionAnidada) raiz['catalogos'] = valorCatalogos;
    else definicion['catalogos'] = valorCatalogos;
  }

  if (model.reglas) definicion[model.reglasFuente ?? 'reglas'] = clonarJson(model.reglas);

  if (model.definicionAnidada) raiz['definicionFormulario'] = definicion;
  return JSON.stringify(model.definicionAnidada ? raiz : definicion, null, 2);
}
