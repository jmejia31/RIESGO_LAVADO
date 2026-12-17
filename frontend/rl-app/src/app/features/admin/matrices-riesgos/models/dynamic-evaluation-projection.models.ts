export type DynamicEvaluationFieldState =
  | 'VALUE'
  | 'EMPTY'
  | 'NULL'
  | 'NOT_APPLICABLE'
  | 'PENDING'
  | 'ERROR'
  | 'NOT_CAPTURED';

export interface DynamicEvaluationFieldDto {
  campoId: string;
  clave: string;
  etiqueta: string;
  tipo: string;
  orden: number;
  requerido: boolean;
  esCalculado: boolean;
  soloLectura: boolean;
  visible: boolean;
  cardinalidad: 'SCALAR' | 'MULTIPLE' | 'COLLECTION' | string;
  origen: 'CAPTURED' | 'CALCULATED' | 'MASTER' | 'SYSTEM' | string;
  valor: unknown;
  valorVisible: string | null;
  estado: DynamicEvaluationFieldState | string;
  catalogoCodigo: string | null;
  catalogoRevisionId: number | null;
  catalogoNombre: string | null;
}

export interface DynamicEvaluationSectionDto {
  seccionId: string;
  orden: number;
  titulo: string;
  descripcion: string | null;
  campos: DynamicEvaluationFieldDto[];
}

export interface DynamicEvaluationComplementaryDto {
  controlesCount: number;
  planesCount: number;
  tieneProyeccionInstitucional: boolean;
}

export interface DynamicEvaluationProjectionDto {
  evaluationId: number;
  riskId: number;
  riskCode: string;
  riskName: string;
  riskDescription: string | null;
  familyId: number;
  familyCode: string;
  familyName: string;
  familyActive: boolean;
  familyArchived: boolean;
  versionId: number;
  versionCode: string;
  versionNumber: number;
  versionState: string;
  versionHash: string;
  versionCurrent: boolean;
  registradorId: number;
  registradorNombre: string;
  registradorEmail: string | null;
  estado: string;
  fechaRegistro: string;
  versionRow: number;
  totalSecciones: number;
  totalCampos: number;
  totalCamposVisibles: number;
  esContratoInstitucional82: boolean;
  secciones: DynamicEvaluationSectionDto[];
  resumenCalculosPersistidos: Record<string, unknown>;
  datosComplementarios: DynamicEvaluationComplementaryDto;
}
