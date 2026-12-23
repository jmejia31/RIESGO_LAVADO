import type { TipoControlBuilder } from './form-builder.models';

export type CampoCanonicoModo = 'SYSTEM' | 'INPUT' | 'READ_ONLY' | 'CALCULATED' | 'CONDITIONAL' | 'OPERATIONAL';
export type CampoCanonicoCardinalidad = 'SINGLE_VALUE' | 'ONE_TO_MANY' | 'ONE_TO_MANY_PER_PLAN';
export type CampoCanonicoRepresentacion = 'campo' | 'catalogo' | 'calculado' | 'lista' | 'vinculado' | 'evidencia';

export interface CampoCanonicoDescriptor {
  campoCanonicoId: number;
  bloque: number;
  bloqueEtiqueta: string;
  etiquetaCanonica: string;
  etiquetaVisiblePredeterminada: string;
  claveCanonica: string;
  claveActual: string;
  modo: CampoCanonicoModo;
  fuente: string;
  atributoFuente: string;
  cardinalidad: CampoCanonicoCardinalidad;
  tipoDato: string;
  requiredness: string;
  condicionalidad: string;
  tipoBuilder: TipoControlBuilder;
  representacion: CampoCanonicoRepresentacion;
  configurabilidad: {
    etiquetaVisible: boolean;
    descripcion: boolean;
    textoAyuda: boolean;
    fuente: false;
    atributo: false;
    cardinalidad: false;
    representacion: boolean;
    condiciones: false;
    soloLectura: boolean;
    obligatoriedad: boolean;
    orden: true;
    anchoColumnas: true;
  };
  propiedadesProtegidas: readonly string[];
}

type CampoCanonicoRaw = Omit<CampoCanonicoDescriptor, 'campoCanonicoId' | 'etiquetaVisiblePredeterminada' | 'tipoBuilder' | 'representacion' | 'configurabilidad' | 'propiedadesProtegidas'> & {
  id: number;
};

export const BLOQUE_TITULOS_VISIBLES_INSTITUCIONALES: Readonly<Record<number, string>> = Object.freeze({
  1: 'Identificación y evaluación del riesgo inherente',
  2: 'Identificación y evaluación de controles',
  3: 'Evaluación del riesgo residual y respuesta al riesgo',
  4: 'Planes de mitigación y acciones correctivas',
  5: 'Cálculos auxiliares y verificaciones matemáticas',
  6: 'Monitoreo del riesgo y efectividad de los controles'
});

export function obtenerTituloBloqueInstitucional(bloque: number): string {
  const titulo = BLOQUE_TITULOS_VISIBLES_INSTITUCIONALES[bloque];
  return titulo ? `${bloque}. ${titulo}` : `Bloque ${bloque}`;
}

export const ETIQUETAS_VISIBLES_BLOQUE_5: Readonly<Record<number, string>> = Object.freeze({
  50: 'Frecuencia residual auxiliar',
  51: 'Impacto residual auxiliar',
  52: 'Suma residual redondeada auxiliar',
  53: 'Frecuencia base auxiliar',
  54: 'Impacto base auxiliar',
  55: 'Tope de frecuencia',
  56: 'Tope de impacto',
  57: 'Capacidad de frecuencia auxiliar',
  58: 'Capacidad de impacto auxiliar',
  59: 'Resto auxiliar',
  60: 'Preferencia de impacto auxiliar',
  61: 'Incremento de impacto auxiliar',
  62: 'Incremento de frecuencia auxiliar',
  63: 'Valor del riesgo residual auxiliar',
  64: 'Verificación del riesgo residual',
  65: 'Valor del riesgo residual alternativo',
  66: 'Verificación del valor del riesgo residual alternativo',
  67: 'Verificación de la frecuencia residual',
  68: 'Verificación del impacto residual',
  69: 'Diferencia entre el VRI-VRR'
});

const CAMPOS_RAW: readonly CampoCanonicoRaw[] = [
  {
    "id": 1,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "No.",
    "claveCanonica": "numero",
    "claveActual": "ordinal",
    "modo": "SYSTEM",
    "fuente": "SYSTEM",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "SYSTEM",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_RIESGOS.RIE_CODIGO -> mapeo ordinal determinista 1..59"
  },
  {
    "id": 2,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Código de Riesgo",
    "claveCanonica": "codigoRiesgo",
    "claveActual": "rieCodigo",
    "modo": "READ_ONLY",
    "fuente": "RISK_MASTER",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "TEXT",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_RIESGOS.RIE_CODIGO"
  },
  {
    "id": 3,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Área",
    "claveCanonica": "area",
    "claveActual": "area_principal",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> area_principal"
  },
  {
    "id": 4,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Área Consolidada",
    "claveCanonica": "areaConsolidada",
    "claveActual": "area_consolidada",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_WHEN_DECLARED_IN_VERSION",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> area_consolidada"
  },
  {
    "id": 5,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Tipo de Riesgo",
    "claveCanonica": "tipoRiesgo",
    "claveActual": "tipo_riesgo",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> tipo_riesgo"
  },
  {
    "id": 6,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Procedimiento",
    "claveCanonica": "procedimiento",
    "claveActual": "procedimiento",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_WHEN_DECLARED_IN_VERSION",
    "atributoFuente": "RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> procedimiento"
  },
  {
    "id": 7,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Objetivo(s) Estratégico(s)",
    "claveCanonica": "objetivosEstrategicos",
    "claveActual": "objetivos_estrategicos",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_WHEN_DECLARED_IN_VERSION",
    "atributoFuente": "RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> objetivos_estrategicos"
  },
  {
    "id": 8,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Riesgo Inherente",
    "claveCanonica": "riesgoInherente",
    "claveActual": "rieNombre",
    "modo": "READ_ONLY",
    "fuente": "RISK_MASTER",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "TEXT",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_RIESGOS.RIE_NOMBRE"
  },
  {
    "id": 9,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Evaluación",
    "claveCanonica": "evaluacionNarrativa",
    "claveActual": "rieDescripcion",
    "modo": "READ_ONLY",
    "fuente": "RISK_MASTER",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_RIESGOS.RIE_DESCRIPCION"
  },
  {
    "id": 10,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Frecuencia",
    "claveCanonica": "frecuenciaInherente",
    "claveActual": "frecuencia_inherente",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> frecuencia_inherente"
  },
  {
    "id": 11,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Impacto",
    "claveCanonica": "impactoInherente",
    "claveActual": "impacto_inherente",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> impacto_inherente"
  },
  {
    "id": 12,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Valor del Riesgo Inherente",
    "claveCanonica": "valorRiesgoInherente",
    "claveActual": "valor_riesgo_inherente",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_PROYECCIONES_EVALUACION.PROY_VRI / RL_MR_EVALUACIONES_RIESGO.EVA_CALCULOS_JSON -> valor_riesgo_inherente"
  },
  {
    "id": 13,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Nivel de Riesgo Inherente",
    "claveCanonica": "nivelRiesgoInherente",
    "claveActual": "nivel_riesgo_inherente",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> nivel_riesgo_inherente"
  },
  {
    "id": 14,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Responsable o dueño del riesgo",
    "claveCanonica": "duenoRiesgo",
    "claveActual": "dueno_riesgo",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "TEXT",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> dueno_riesgo"
  },
  {
    "id": 15,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Régimen afectado",
    "claveCanonica": "regimenAfectado",
    "claveActual": "regimen_afectado",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_WHEN_DECLARED_IN_VERSION",
    "atributoFuente": "RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> regimen_afectado"
  },
  {
    "id": 16,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Transversalidad o Interrelación con otros Riesgos",
    "claveCanonica": "transversalidad",
    "claveActual": "transversalidad",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_WHEN_DECLARED_IN_VERSION",
    "atributoFuente": "RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> transversalidad"
  },
  {
    "id": 17,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Amenazas (Solo para riesgos de GTIC)",
    "claveCanonica": "amenazasGtic",
    "claveActual": "amenazas_gtic",
    "modo": "CONDITIONAL",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "CONDITIONAL_REQUIRED",
    "condicionalidad": "ONLY_GTIC",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> amenazas_gtic"
  },
  {
    "id": 18,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Vulnerabilidades (Solo para riesgos de GTIC)",
    "claveCanonica": "vulnerabilidadesGtic",
    "claveActual": "vulnerabilidades_gtic",
    "modo": "CONDITIONAL",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "CONDITIONAL_REQUIRED",
    "condicionalidad": "ONLY_GTIC",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> vulnerabilidades_gtic"
  },
  {
    "id": 19,
    "bloque": 1,
    "bloqueEtiqueta": "1. Identificación y Riesgo Inherente",
    "etiquetaCanonica": "Activos de Información (Solo para riesgos de GTIC)",
    "claveCanonica": "activosInformacionGtic",
    "claveActual": "activos_informacion_gtic",
    "modo": "CONDITIONAL",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "CONDITIONAL_REQUIRED",
    "condicionalidad": "ONLY_GTIC",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> activos_informacion_gtic"
  },
  {
    "id": 20,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Descripción de Control(es) Preventivo(s)",
    "claveCanonica": "descripcionControlPreventivo",
    "claveActual": "controles_preventivo",
    "modo": "INPUT",
    "fuente": "CONTROLS",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_DESCRIPCION (CON_TIPO=PREVENTIVO)"
  },
  {
    "id": 21,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Escala de efectividad de control(es) preventivo(s)",
    "claveCanonica": "escalaControlPreventivo",
    "claveActual": "escala_preventivo",
    "modo": "INPUT",
    "fuente": "CONTROLS",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_PREVENTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> escala_preventivo"
  },
  {
    "id": 22,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Nivel de efectividad de control(es) preventivo(s)",
    "claveCanonica": "nivelEfectividadControlPreventivo",
    "claveActual": "nivel_control_preventivo",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "CALCULATED",
    "condicionalidad": "ONLY_WHEN_PREVENTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> nivel_control_preventivo"
  },
  {
    "id": 23,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "% efectividad de control(es) preventivo(s)",
    "claveCanonica": "porcentajeEfectividadControlPreventivo",
    "claveActual": "porcentaje_control_preventivo",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "PERCENTAGE",
    "requiredness": "CALCULATED",
    "condicionalidad": "ONLY_WHEN_PREVENTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> porcentaje_control_preventivo"
  },
  {
    "id": 24,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Descripción de Control(es) Detectivo(s)",
    "claveCanonica": "descripcionControlDetectivo",
    "claveActual": "controles_detectivo",
    "modo": "INPUT",
    "fuente": "CONTROLS",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_DESCRIPCION (CON_TIPO=DETECTIVO)"
  },
  {
    "id": 25,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Escala de efectividad de control(es) detectivo(s)",
    "claveCanonica": "escalaControlDetectivo",
    "claveActual": "escala_detectivo",
    "modo": "INPUT",
    "fuente": "CONTROLS",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_DETECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> escala_detectivo"
  },
  {
    "id": 26,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Nivel de efectividad de control(es) detectivo(s)",
    "claveCanonica": "nivelEfectividadControlDetectivo",
    "claveActual": "nivel_control_detectivo",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "CALCULATED",
    "condicionalidad": "ONLY_WHEN_DETECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> nivel_control_detectivo"
  },
  {
    "id": 27,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "% efectividad de control detectivo",
    "claveCanonica": "porcentajeEfectividadControlDetectivo",
    "claveActual": "porcentaje_control_detectivo",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "PERCENTAGE",
    "requiredness": "CALCULATED",
    "condicionalidad": "ONLY_WHEN_DETECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> porcentaje_control_detectivo"
  },
  {
    "id": 28,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Descripción de Control(es) Correctivo(s)",
    "claveCanonica": "descripcionControlCorrectivo",
    "claveActual": "controles_correctivo",
    "modo": "INPUT",
    "fuente": "CONTROLS",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_DESCRIPCION (CON_TIPO=CORRECTIVO)"
  },
  {
    "id": 29,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Escala de efectividad de control(es) correctivo(s)",
    "claveCanonica": "escalaControlCorrectivo",
    "claveActual": "escala_correctivo",
    "modo": "INPUT",
    "fuente": "CONTROLS",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_CORRECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> escala_correctivo"
  },
  {
    "id": 30,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Nivel de efectividad de control(es) correctivo(s)",
    "claveCanonica": "nivelEfectividadControlCorrectivo",
    "claveActual": "nivel_control_correctivo",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "CALCULATED",
    "condicionalidad": "ONLY_WHEN_CORRECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> nivel_control_correctivo"
  },
  {
    "id": 31,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "% efectividad de control correctivo",
    "claveCanonica": "porcentajeEfectividadControlCorrectivo",
    "claveActual": "porcentaje_control_correctivo",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "PERCENTAGE",
    "requiredness": "CALCULATED",
    "condicionalidad": "ONLY_WHEN_CORRECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> porcentaje_control_correctivo"
  },
  {
    "id": 32,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Nivel de Automatización de los Controles",
    "claveCanonica": "nivelAutomatizacionControles",
    "claveActual": "CON_AUTOMATIZACION",
    "modo": "OPERATIONAL",
    "fuente": "CONTROLS",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_CONTROLS_EXIST",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION"
  },
  {
    "id": 33,
    "bloque": 2,
    "bloqueEtiqueta": "2. Controles",
    "etiquetaCanonica": "Efectividad Total Ponderada de los Controles",
    "claveCanonica": "efectividadTotalPonderada",
    "claveActual": "efectividad_total_ponderada",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "PERCENTAGE",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> efectividad_total_ponderada"
  },
  {
    "id": 34,
    "bloque": 3,
    "bloqueEtiqueta": "3. Riesgo Residual y Respuesta",
    "etiquetaCanonica": "Riesgo Residual",
    "claveCanonica": "riesgoResidualDescripcion",
    "claveActual": "riesgo_residual_descripcion",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "TEXT",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> riesgo_residual_descripcion"
  },
  {
    "id": 35,
    "bloque": 3,
    "bloqueEtiqueta": "3. Riesgo Residual y Respuesta",
    "etiquetaCanonica": "Frecuencia Residual",
    "claveCanonica": "frecuenciaResidual",
    "claveActual": "frecuencia_residual",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> frecuencia_residual"
  },
  {
    "id": 36,
    "bloque": 3,
    "bloqueEtiqueta": "3. Riesgo Residual y Respuesta",
    "etiquetaCanonica": "Impacto Residual",
    "claveCanonica": "impactoResidual",
    "claveActual": "impacto_residual",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> impacto_residual"
  },
  {
    "id": 37,
    "bloque": 3,
    "bloqueEtiqueta": "3. Riesgo Residual y Respuesta",
    "etiquetaCanonica": "Valor del Riesgo Residual",
    "claveCanonica": "valorRiesgoResidual",
    "claveActual": "valor_riesgo_residual",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_PROYECCIONES_EVALUACION.PROY_VRR / RL_MR_EVALUACIONES_RIESGO.EVA_CALCULOS_JSON -> valor_riesgo_residual"
  },
  {
    "id": 38,
    "bloque": 3,
    "bloqueEtiqueta": "3. Riesgo Residual y Respuesta",
    "etiquetaCanonica": "Nivel del Riesgo Residual",
    "claveCanonica": "nivelRiesgoResidual",
    "claveActual": "nivel_riesgo_residual",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> nivel_riesgo_residual"
  },
  {
    "id": 39,
    "bloque": 3,
    "bloqueEtiqueta": "3. Riesgo Residual y Respuesta",
    "etiquetaCanonica": "Respuesta al riesgo",
    "claveCanonica": "respuestaRiesgo",
    "claveActual": "respuesta_riesgo",
    "modo": "INPUT",
    "fuente": "EVALUATION",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "REQUIRED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_JSON -> respuesta_riesgo"
  },
  {
    "id": 40,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Plan de Mitigación/Acciones Correctivas",
    "claveCanonica": "planMitigacionDescripcion",
    "claveActual": "PLA_DESCRIPCION",
    "modo": "OPERATIONAL",
    "fuente": "MITIGATION_PLAN",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "TEXT",
    "requiredness": "CONDITIONAL_REQUIRED",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_PLANES.PLA_DESCRIPCION"
  },
  {
    "id": 41,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "No. Acciones de Mitigación",
    "claveCanonica": "cantidadAccionesMitigacion",
    "claveActual": "COUNT(RL_MR_PLANES)",
    "modo": "READ_ONLY",
    "fuente": "DERIVED_AGGREGATE",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "SYSTEM",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "Agregado COUNT(RL_MR_PLANES) por evaluación"
  },
  {
    "id": 42,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Actividades",
    "claveCanonica": "actividadesDescripcion",
    "claveActual": "ACT_DESCRIPCION",
    "modo": "OPERATIONAL",
    "fuente": "ACTIVITY",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_ACTIVIDADES.ACT_DESCRIPCION"
  },
  {
    "id": 43,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Cantidad de Actividades",
    "claveCanonica": "cantidadActividades",
    "claveActual": "COUNT(RL_MR_ACTIVIDADES)",
    "modo": "READ_ONLY",
    "fuente": "DERIVED_AGGREGATE",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "SYSTEM",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "Agregado COUNT(RL_MR_ACTIVIDADES) por plan"
  },
  {
    "id": 44,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Monitoreo/ Seguimiento",
    "claveCanonica": "planMonitoreoSeguimiento",
    "claveActual": "PLA_MONITOREO_SEGUIMIENTO",
    "modo": "OPERATIONAL",
    "fuente": "MITIGATION_PLAN",
    "cardinalidad": "ONE_TO_MANY_PER_PLAN",
    "tipoDato": "LONG_TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_PLANES.PLA_MONITOREO_SEGUIMIENTO"
  },
  {
    "id": 45,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Responsables",
    "claveCanonica": "planResponsables",
    "claveActual": "PLA_RESPONSABLES",
    "modo": "OPERATIONAL",
    "fuente": "MITIGATION_PLAN",
    "cardinalidad": "ONE_TO_MANY_PER_PLAN",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_PLANES.PLA_RESPONSABLES"
  },
  {
    "id": 46,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Fecha inicio",
    "claveCanonica": "planFechaInicio",
    "claveActual": "PLA_FECHA_INICIO",
    "modo": "OPERATIONAL",
    "fuente": "MITIGATION_PLAN",
    "cardinalidad": "ONE_TO_MANY_PER_PLAN",
    "tipoDato": "DATE",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_PLANES.PLA_FECHA_INICIO"
  },
  {
    "id": 47,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Fecha final",
    "claveCanonica": "planFechaFinal",
    "claveActual": "PLA_FECHA_FIN",
    "modo": "OPERATIONAL",
    "fuente": "MITIGATION_PLAN",
    "cardinalidad": "ONE_TO_MANY_PER_PLAN",
    "tipoDato": "DATE",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_PLANES.PLA_FECHA_FIN"
  },
  {
    "id": 48,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Recursos",
    "claveCanonica": "planRecursos",
    "claveActual": "PLA_RECURSOS",
    "modo": "OPERATIONAL",
    "fuente": "MITIGATION_PLAN",
    "cardinalidad": "ONE_TO_MANY_PER_PLAN",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_PLANES.PLA_RECURSOS"
  },
  {
    "id": 49,
    "bloque": 4,
    "bloqueEtiqueta": "4. Plan de Mitigación / Acciones Correctivas",
    "etiquetaCanonica": "Presupuesto",
    "claveCanonica": "planPresupuesto",
    "claveActual": "PLA_PRESUPUESTO",
    "modo": "OPERATIONAL",
    "fuente": "MITIGATION_PLAN",
    "cardinalidad": "ONE_TO_MANY_PER_PLAN",
    "tipoDato": "DECIMAL",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_MITIGATION_REQUIRED",
    "atributoFuente": "RL_MR_PLANES.PLA_PRESUPUESTO"
  },
  {
    "id": 50,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Frecuencia Residual (AUX)",
    "claveCanonica": "frecuenciaResidualAux",
    "claveActual": "frecuencia_residual_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "DECIMAL",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> frecuencia_residual_aux"
  },
  {
    "id": 51,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Impacto Residual (AUX)",
    "claveCanonica": "impactoResidualAux",
    "claveActual": "impacto_residual_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "DECIMAL",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> impacto_residual_aux"
  },
  {
    "id": 52,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Suma Residual redondeada (AUX)",
    "claveCanonica": "sumaResidualRedondeadaAux",
    "claveActual": "suma_residual_redondeada_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> suma_residual_redondeada_aux"
  },
  {
    "id": 53,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "F_base (AUX)",
    "claveCanonica": "fBaseAux",
    "claveActual": "f_base",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> f_base"
  },
  {
    "id": 54,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "I_base (AUX)",
    "claveCanonica": "iBaseAux",
    "claveActual": "i_base",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> i_base"
  },
  {
    "id": 55,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Tope F (AUX)",
    "claveCanonica": "topeFAux",
    "claveActual": "tope_f",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> tope_f"
  },
  {
    "id": 56,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Tope I (AUX)",
    "claveCanonica": "topeIAux",
    "claveActual": "tope_i",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> tope_i"
  },
  {
    "id": 57,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Capacidad F (AUX)",
    "claveCanonica": "capacidadFAux",
    "claveActual": "capacidad_f_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> capacidad_f_aux"
  },
  {
    "id": 58,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Capacidad I (AUX)",
    "claveCanonica": "capacidadIAux",
    "claveActual": "capacidad_i_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> capacidad_i_aux"
  },
  {
    "id": 59,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Resto (AUX)",
    "claveCanonica": "restoAux",
    "claveActual": "resto_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> resto_aux"
  },
  {
    "id": 60,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Prefiere I (AUX)",
    "claveCanonica": "prefiereIAux",
    "claveActual": "prefiere_i_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "BOOLEAN",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> prefiere_i_aux"
  },
  {
    "id": 61,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Inc_I (AUX)",
    "claveCanonica": "incIAux",
    "claveActual": "incremento_i_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> incremento_i_aux"
  },
  {
    "id": 62,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Inc_F (AUX)",
    "claveCanonica": "incFAux",
    "claveActual": "incremento_f_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> incremento_f_aux"
  },
  {
    "id": 63,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Valor del Riesgo Residual (AUX)",
    "claveCanonica": "valorRiesgoResidualAux",
    "claveActual": "valor_riesgo_residual_aux",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> valor_riesgo_residual_aux"
  },
  {
    "id": 64,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Verificación",
    "claveCanonica": "verificacionResidual",
    "claveActual": "verificacion",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> verificacion"
  },
  {
    "id": 65,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "VRR 2",
    "claveCanonica": "vrr2",
    "claveActual": "vrr_2",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> vrr_2"
  },
  {
    "id": 66,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Verificar VRR 2",
    "claveCanonica": "verificarVrr2",
    "claveActual": "verificar_vrr_2",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> verificar_vrr_2"
  },
  {
    "id": 67,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Verificar Frec",
    "claveCanonica": "verificarFrecuencia",
    "claveActual": "verificar_frecuencia",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> verificar_frecuencia"
  },
  {
    "id": 68,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "Verificar Impact",
    "claveCanonica": "verificarImpacto",
    "claveActual": "verificar_impacto",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> verificar_impacto"
  },
  {
    "id": 69,
    "bloque": 5,
    "bloqueEtiqueta": "5. Cálculos Auxiliares y Verificaciones",
    "etiquetaCanonica": "VRI-VRR",
    "claveCanonica": "diferenciaVriVrr",
    "claveActual": "diferencia_vri_vrr",
    "modo": "CALCULATED",
    "fuente": "EXCEL_FORMULA",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "INTEGER",
    "requiredness": "CALCULATED",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_EVALUACIONES.EVA_DATA_CALC_JSON -> diferencia_vri_vrr"
  },
  {
    "id": 70,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Señales de Alerta",
    "claveCanonica": "senalesAlerta",
    "claveActual": "ALE_INDICADOR",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_MONITORING_CYCLE",
    "atributoFuente": "RL_MR_SENALES_ALERTA.ALE_INDICADOR"
  },
  {
    "id": 71,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Estado del Riesgo",
    "claveCanonica": "estadoRiesgoMonitoreo",
    "claveActual": "MON_ESTADO_RIESGO",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_MONITORING_CYCLE",
    "atributoFuente": "RL_MR_AUTOMONITOREO.MON_ESTADO_RIESGO"
  },
  {
    "id": 72,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Estado del Control Preventivo",
    "claveCanonica": "estadoControlPreventivo",
    "claveActual": "CON_ESTADO_MONITOREO_PREVENTIVO",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_PREVENTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_ESTADO_MONITOREO (CON_TIPO=PREVENTIVO)"
  },
  {
    "id": 73,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Evaluación de la Efectividad del Control Preventivo",
    "claveCanonica": "evaluacionEfectividadControlPreventivo",
    "claveActual": "CON_EFECTIVIDAD_MONITOREO_PREVENTIVO",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "DECIMAL",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_PREVENTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_EFECTIVIDAD_MONITOREO (CON_TIPO=PREVENTIVO)"
  },
  {
    "id": 74,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Evidencia(s) del Control Preventivo",
    "claveCanonica": "evidenciasControlPreventivo",
    "claveActual": "EVIDENCIAS_PREVENTIVO",
    "modo": "OPERATIONAL",
    "fuente": "EVIDENCE",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "EVIDENCE",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_PREVENTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVIDENCIAS_VINCULOS vinculado a CONTROL PREVENTIVO"
  },
  {
    "id": 75,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Estado del Control Detectivo",
    "claveCanonica": "estadoControlDetectivo",
    "claveActual": "CON_ESTADO_MONITOREO_DETECTIVO",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_DETECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_ESTADO_MONITOREO (CON_TIPO=DETECTIVO)"
  },
  {
    "id": 76,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Evaluación de la Efectividad del Control Detectivo",
    "claveCanonica": "evaluacionEfectividadControlDetectivo",
    "claveActual": "CON_EFECTIVIDAD_MONITOREO_DETECTIVO",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "DECIMAL",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_DETECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_EFECTIVIDAD_MONITOREO (CON_TIPO=DETECTIVO)"
  },
  {
    "id": 77,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Evidencia(s) del Control Detectivo",
    "claveCanonica": "evidenciasControlDetectivo",
    "claveActual": "EVIDENCIAS_DETECTIVO",
    "modo": "OPERATIONAL",
    "fuente": "EVIDENCE",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "EVIDENCE",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_DETECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVIDENCIAS_VINCULOS vinculado a CONTROL DETECTIVO"
  },
  {
    "id": 78,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Estado del Control Correctivo",
    "claveCanonica": "estadoControlCorrectivo",
    "claveActual": "CON_ESTADO_MONITOREO_CORRECTIVO",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "CATALOG",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_CORRECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_ESTADO_MONITOREO (CON_TIPO=CORRECTIVO)"
  },
  {
    "id": 79,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Evaluación de la Efectividad del Control Correctivo",
    "claveCanonica": "evaluacionEfectividadControlCorrectivo",
    "claveActual": "CON_EFECTIVIDAD_MONITOREO_CORRECTIVO",
    "modo": "OPERATIONAL",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "DECIMAL",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_CORRECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_CONTROLES_RIESGO.CON_EFECTIVIDAD_MONITOREO (CON_TIPO=CORRECTIVO)"
  },
  {
    "id": 80,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Evidencia(s) del Control Correctivo",
    "claveCanonica": "evidenciasControlCorrectivo",
    "claveActual": "EVIDENCIAS_CORRECTIVO",
    "modo": "OPERATIONAL",
    "fuente": "EVIDENCE",
    "cardinalidad": "ONE_TO_MANY",
    "tipoDato": "EVIDENCE",
    "requiredness": "OPTIONAL",
    "condicionalidad": "ONLY_WHEN_CORRECTIVE_CONTROL_EXISTS",
    "atributoFuente": "RL_MR_EVIDENCIAS_VINCULOS vinculado a CONTROL CORRECTIVO"
  },
  {
    "id": 81,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Observaciones del Área",
    "claveCanonica": "observacionesArea",
    "claveActual": "MON_OBSERVACIONES_AREA",
    "modo": "INPUT",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_ALWAYS",
    "atributoFuente": "RL_MR_AUTOMONITOREO.MON_OBSERVACIONES_AREA"
  },
  {
    "id": 82,
    "bloque": 6,
    "bloqueEtiqueta": "6. Monitoreo, Efectividad y Observaciones",
    "etiquetaCanonica": "Observaciones UGR",
    "claveCanonica": "observacionesUgr",
    "claveActual": "MON_OBSERVACIONES_UGR",
    "modo": "INPUT",
    "fuente": "MONITORING",
    "cardinalidad": "SINGLE_VALUE",
    "tipoDato": "LONG_TEXT",
    "requiredness": "OPTIONAL",
    "condicionalidad": "APPLIES_WHEN_UGR_AUTHORIZED",
    "atributoFuente": "RL_MR_AUTOMONITOREO.MON_OBSERVACIONES_UGR"
  }
] as const;

function tipoBuilderPara(campo: CampoCanonicoRaw): TipoControlBuilder {
  if (campo.id === 32) return 'controles-vinculados';
  if (campo.id >= 40 && campo.id <= 49) return 'mitigacion-vinculada';
  if (campo.modo === 'CALCULATED') return 'formula';
  if (campo.tipoDato === 'CATALOG') return 'selector-catalogo';
  if (campo.tipoDato === 'LONG_TEXT') return 'texto-largo';
  if (campo.tipoDato === 'DATE') return 'fecha';
  if (campo.tipoDato === 'INTEGER' || campo.tipoDato === 'DECIMAL' || campo.tipoDato === 'PERCENTAGE') return 'numero';
  if (campo.tipoDato === 'BOOLEAN') return 'checkbox';
  return 'texto';
}

function representacionPara(campo: CampoCanonicoRaw): CampoCanonicoRepresentacion {
  if (campo.tipoDato === 'CATALOG') return 'catalogo';
  if (campo.modo === 'CALCULATED') return 'calculado';
  if (campo.cardinalidad !== 'SINGLE_VALUE') return campo.tipoDato === 'EVIDENCE' ? 'evidencia' : 'lista';
  if (campo.modo === 'OPERATIONAL' || campo.modo === 'READ_ONLY' || campo.modo === 'SYSTEM') return 'vinculado';
  return 'campo';
}

function esEditabilidadPermitida(campo: CampoCanonicoRaw): boolean {
  return campo.modo === 'INPUT' || campo.modo === 'CONDITIONAL';
}

function atributoFuenteBuilder(campo: CampoCanonicoRaw): string {
  return ({
    32: 'RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION',
    41: 'COUNT(RL_MR_PLANES)',
    43: 'COUNT(RL_MR_ACTIVIDADES)'
  } as Record<number, string>)[campo.id] ?? campo.atributoFuente;
}

function normalizarCardinalidadBuilder(campo: CampoCanonicoRaw): CampoCanonicoCardinalidad {
  // El manifest describe el valor escalar de automatización, pero la
  // las posiciones 32 y 43 se proyectan como colecciones operativas.
  if (campo.id === 32 || campo.id === 43) return 'ONE_TO_MANY';
  return campo.cardinalidad;
}

function propiedadesProtegidasPara(campo: CampoCanonicoRaw): readonly string[] {
  const propiedades = ['fuente', 'atributo', 'cardinalidad', 'representacion', 'condiciones'];
  if (!esEditabilidadPermitida(campo)) propiedades.push('soloLectura');
  if (campo.requiredness !== 'OPTIONAL') propiedades.push('obligatoriedad');
  if (campo.modo === 'CALCULATED' || campo.modo === 'SYSTEM') propiedades.push('tipo', 'formula');
  return propiedades;
}

export const CAMPOS_CANONICOS_82: readonly CampoCanonicoDescriptor[] = Object.freeze(
  CAMPOS_RAW.map(campo => Object.freeze({
    ...campo,
    campoCanonicoId: campo.id,
    bloqueEtiqueta: obtenerTituloBloqueInstitucional(campo.bloque),
    etiquetaVisiblePredeterminada: ETIQUETAS_VISIBLES_BLOQUE_5[campo.id] ?? campo.etiquetaCanonica,
    atributoFuente: atributoFuenteBuilder(campo),
    cardinalidad: normalizarCardinalidadBuilder(campo),
    tipoBuilder: tipoBuilderPara(campo),
    representacion: representacionPara(campo),
    configurabilidad: {
      etiquetaVisible: true,
      descripcion: true,
      textoAyuda: true,
      fuente: false,
      atributo: false,
      cardinalidad: false,
      // La representación institucional se deriva del contrato canónico y no
      // existe un selector seguro que permita cambiarla desde el inspector.
      representacion: false,
      condiciones: false,
      soloLectura: esEditabilidadPermitida(campo),
      obligatoriedad: campo.requiredness === 'OPTIONAL',
      orden: true,
      anchoColumnas: true
    } as const,
    propiedadesProtegidas: propiedadesProtegidasPara(campo)
  }))
);

/**
 * Indica si una posición canónica admite captura humana directa. Los campos
 * de solo lectura, calculados, de sistema y operativos son derivados o
 * vinculados y no deben presentar obligatoriedad editable en el constructor.
 */
const CAMPOS_GTIC_OPCIONALES_CONFIGURABLES = new Set([17, 18, 19]);

export function esCapturaManualCanonica(campo: CampoCanonicoDescriptor | undefined): boolean {
  return campo?.modo === 'INPUT' || campo?.modo === 'CONDITIONAL';
}

export function esObligatoriedadConfigurableCanonica(campo: CampoCanonicoDescriptor | undefined): boolean {
  if (!campo || !esCapturaManualCanonica(campo)) return false;
  return campo.requiredness === 'OPTIONAL' || CAMPOS_GTIC_OPCIONALES_CONFIGURABLES.has(campo.campoCanonicoId);
}

export function requiereCapturaManualCanonica(campo: CampoCanonicoDescriptor | undefined): boolean {
  if (!campo || !esCapturaManualCanonica(campo)) return false;
  return campo.requiredness !== 'OPTIONAL'
    && campo.requiredness !== 'SYSTEM'
    && !CAMPOS_GTIC_OPCIONALES_CONFIGURABLES.has(campo.campoCanonicoId);
}

const CAMPOS_POR_ID = new Map(CAMPOS_CANONICOS_82.map(campo => [campo.campoCanonicoId, campo]));
const CAMPOS_POR_CLAVE = new Map(
  CAMPOS_CANONICOS_82.flatMap(campo => [
    [campo.claveActual.toLowerCase(), campo] as const,
    [campo.claveCanonica.toLowerCase(), campo] as const
  ])
);
for (const [clave, id] of Object.entries({
  nivel_automatizacion_controles: 32,
  plan_mitigacion_descripcion: 40,
  cantidad_acciones_mitigacion: 41,
  actividades_descripcion: 42,
  cantidad_actividades: 43,
  plan_monitoreo_seguimiento: 44,
  plan_responsables: 45,
  plan_fecha_inicio: 46,
  plan_fecha_fin: 47,
  plan_recursos: 48,
  plan_presupuesto: 49
})) {
  const descriptor = CAMPOS_POR_ID.get(id);
  if (descriptor) CAMPOS_POR_CLAVE.set(clave, descriptor);
}

export function obtenerCampoCanonico(id: unknown): CampoCanonicoDescriptor | undefined {
  const numero = typeof id === 'number' && Number.isInteger(id) ? id : Number(id);
  return Number.isInteger(numero) ? CAMPOS_POR_ID.get(numero) : undefined;
}

export function obtenerCampoCanonicoPorClave(clave: unknown): CampoCanonicoDescriptor | undefined {
  if (typeof clave !== 'string' || !clave.trim()) return undefined;
  return CAMPOS_POR_CLAVE.get(clave.trim().toLowerCase());
}

export function esCampoCanonicoProtegido(campo: CampoCanonicoDescriptor | undefined): boolean {
  return !!campo && !campo.configurabilidad.soloLectura;
}

export function esFuenteOperativa(campo: CampoCanonicoDescriptor | undefined): boolean {
  return !!campo && !['SYSTEM', 'EVALUATION', 'EXCEL_FORMULA'].includes(campo.fuente);
}

export function validarRegistroCanonico(campo: CampoCanonicoDescriptor): boolean {
  return campo.campoCanonicoId >= 1
    && campo.campoCanonicoId <= 82
    && campo.claveActual.trim().length > 0
    && campo.claveCanonica.trim().length > 0
    && campo.etiquetaCanonica.trim().length > 0
    && campo.fuente.trim().length > 0
    && campo.atributoFuente.trim().length > 0
    && campo.cardinalidad.trim().length > 0;
}

