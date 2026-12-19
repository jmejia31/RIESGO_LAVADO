export type EstadoFormulario =
  | 'DRAFT'
  | 'IN_REVIEW'
  | 'APPROVED'
  | 'PUBLISHED'
  | 'RETIRED'
  | 'ARCHIVED';

export interface VersionFormularioDto {
  verId: number;
  verFamiliaId: number;
  verCodigo: string;
  verVersion: number;
  verJson: string;
  verHash: string;
  verEstado: EstadoFormulario;
  verVigente: boolean;
  verFechaInicio?: string | null;
  verFechaFin?: string | null;
  verFechaCreacion: string;
  verUsrCreacion: number;
}

export interface FamiliaFormularioDto {
  famId: number;
  famCodigo: string;
  famNombre: string;
  famDescripcion?: string | null;
  famActivo: boolean;
  /** Campo agregado por FP.2; opcional para compatibilidad con fixtures históricos. */
  famPredeterminada?: boolean;
  famArchivada?: boolean;
  famFechaArchivado?: string | null;
  famUsuarioArchivado?: number | null;
  famFechaCreacion: string;
  totalVersiones: number;
  tieneVersionVigente: boolean;
}

export interface ConsultaFamiliasFormularioPaginada {
  pagina?: number;
  tamanoPagina?: number;
  buscar?: string;
  estado?: 'TODAS' | 'ACTIVAS' | 'INACTIVAS';
  archivado?: 'NO_ARCHIVADAS' | 'ARCHIVADAS' | 'TODAS';
  vigencia?: 'TODAS' | 'VIGENTES' | 'SIN_VIGENTE';
  ordenarPor?: 'id' | 'codigo' | 'nombre' | 'estado' | 'fechaCreacion';
  orden?: 'asc' | 'desc';
}

export interface FamiliasFormularioPaginadasDto {
  items: FamiliaFormularioDto[];
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  totales: {
    totalFamilias: number;
    activas: number;
    inactivas: number;
    archivadas?: number;
    totalVersiones: number;
  };
}

export interface FamiliaPredeterminadaDto {
  configurada: boolean;
  familiaId?: number | null;
  familiaCodigo?: string | null;
  familiaNombre?: string | null;
  tieneVersionVigente: boolean;
  versionVigenteId?: number | null;
  versionCodigo?: string | null;
  version?: number | null;
}

export interface CrearFamiliaFormularioDto {
  famCodigo: string;
  famNombre: string;
  famDescripcion?: string | null;
}

export interface ActualizarFamiliaFormularioDto {
  famNombre: string;
  famDescripcion?: string | null;
  famActivo: boolean;
}

export interface CampoFormulario {
  campoCanonicoId?: number | null;
  fuenteVinculada?: string | null;
  cardinalidad?: '1:1' | '1:N' | null;
  persistirRespuesta?: boolean;
  clave: string;
  etiqueta: string;
  tipo: string;
  /** Conserva el tipo recibido cuando el renderer debe degradarlo a `desconocido`. */
  tipoOriginal?: string | null;
  codigoCatalogo?: string | null;
  permiteValorManual?: boolean;
  opciones?: string[] | null;
  formula?: string | null;
  obligatorio: boolean;
  soloLectura: boolean;
  anchoColumnas?: number;
}

export interface SeccionFormulario {
  clave: string;
  titulo: string;
  orden: number;
  columnasPorFila?: number;
  campos: CampoFormulario[];
}

export interface ElementoCatalogoMatrices {
  codigo: string;
  valor: string;
  orden: number;
}

export interface CatalogoMatrices {
  codigo: string;
  nombre: string;
  elementos: ElementoCatalogoMatrices[];
}

export interface ReglaCalculoMatrices {
  codigo: string;
  version: string;
  algoritmoId: string;
  parametros?: unknown;
}

export interface MetodologiaFormulario {
  versionFormularioId: number;
  codigo: string;
  version: number;
  secciones: SeccionFormulario[];
  catalogos: CatalogoMatrices[];
  reglas: ReglaCalculoMatrices[];
}

export interface EvaluacionRiesgoDto {
  evaId: number;
  evaRiesgoId: number;
  evaVersionId: number;
  evaEstado: string;
  evaDataJson: string;
  evaDataCalcJson?: string | null;
  evaVri?: number | null;
  evaVrr?: number | null;
  evaFechaEval: string;
  evaUsrEval: number;
  evaVersionRow: number;
  evaActivo: boolean;
}

export interface InstitutionalProjectionFieldDto {
  fieldNumber: number;
  fieldKey: string;
  fieldLabel: string;
  valueType: string;
  value: unknown;
  state: string;
  source: string;
}

export interface InstitutionalEvaluationProjectionDto {
  evaluationId: number;
  riskCode: string;
  fields: InstitutionalProjectionFieldDto[];
}

export interface CalculoPreviewEvaluacionDto {
  listo: boolean;
  evaDataCalcJson: string | null;
  evaVri: number | null;
  evaEtp: number | null;
  evaVrr: number | null;
  obligatoriosPendientes: string[];
}

export interface EvaluacionRiesgoResumenDto {
  evaId: number;
  evaRiesgoId: number;
  riesgoCodigo: string;
  riesgoNombre: string;
  evaVersionId: number;
  versionCodigo: string;
  versionNumero: number;
  versionEtiqueta?: string;
  versionVigente?: boolean;
  familiaId?: number;
  familiaCodigo?: string;
  familiaNombre?: string;
  familiaArchivada?: boolean;
  registradorId?: number;
  registradorNombre?: string;
  estado: string;
  evaEstado?: string;
  vri?: number | null;
  vrr?: number | null;
  nivelResidual?: string | null;
  fechaEval: string;
  evaFechaEval?: string;
}

export interface EvaluacionesPaginadasDto {
  items: EvaluacionRiesgoResumenDto[];
  pagina: number;
  registrosPorPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  modoAplicado?: ModoConsultaEvaluacionesConsolidadas;
  familiaResueltaId?: number | null;
  familiaResueltaCodigo?: string | null;
  familiaResueltaNombre?: string | null;
  sinFamiliaPredeterminada?: boolean;
  versionResueltaId?: number | null;
  opciones?: EvaluacionesConsolidadasOpciones | null;
  totalBorrador?: number;
  totalEnRevision?: number;
  totalAprobadas?: number;
}

export interface ConsultaEvaluacionPaginadaDto {
  modo?: ModoConsultaEvaluacionesConsolidadas;
  modoRegistrador?: ModoRegistradorConsulta;
  familiaId?: number | null;
  versionId?: number | null;
  riesgoId?: number;
  registradorId?: number | null;
  fechaRegistroDesde?: string | null;
  fechaRegistroHasta?: string | null;
  buscar?: string;
  estado?: string;
  area?: string;
  nivelResidual?: string;
  pagina: number;
  registrosPorPagina: number;
  ordenarPor?: 'id' | 'codigo' | 'familia' | 'version' | 'registrador' | 'estado' | 'vri' | 'vrr' | 'nivelResidual' | 'fecha';
  orden?: 'asc' | 'desc';
  incluirOpciones?: boolean;
}

export interface FlujoEvaluacionDto {
  fluId: number;
  fluEvaluacionId: number;
  fluEstado: string;
  fluMotivo?: string | null;
  fluUsrId: number;
  fluFecha: string;
}

export interface EvidenciaDto {
  eviId: number;
  eviNombreArchivo: string;
  eviExtension: string;
  eviTamano: number;
  eviHash: string;
  eviUsrCreacion: number;
  eviFechaCreacion: string;
}

export type TipoEntidadEvidencia = 'riesgo' | 'evaluacion' | 'control' | 'plan' | 'actividad' | 'alerta' | 'automonitoreo';
export interface VincularEvidenciaDto { evidenciaId: number; tipoEntidad: TipoEntidadEvidencia; entidadId: number; }
export interface DesvincularEvidenciaDto { evidenciaId: number; tipoEntidad: TipoEntidadEvidencia; entidadId: number; }

export interface RiesgoReporteFila {
  riesgoId: number;
  evaluacionId: number;
  versionFormularioId: number;
  codigoRiesgo: string;
  areaPrincipal: string | null;
  duenoRiesgo: string | null;
  vri: number | null;
  nivelInherente: string | null;
  vrr: number | null;
  nivelResidual: string | null;
  respuestaRiesgo: string | null;
  estadoEvaluacion: string;
  fechaEvaluacion: string | null;
}

export interface TransicionesEvaluacionDto {
  estadoActual: string;
  destinosPermitidos: string[];
}

export interface EstadoEvaluacionCatalogoDto {
  codigo: string;
  etiqueta: string;
}

export interface ReporteMatricesTotales {
  totalRiesgos: number;
  totalConEvaluacionOficial: number;
  totalSinEvaluacionOficial: number;
  totalAltoCritico: number;
}

export interface ReporteMatricesPaginado {
  items: RiesgoReporteFila[];
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  totales: ReporteMatricesTotales;
}

export interface FiltroReporteMatrices {
  buscar?: string;
  area?: string;
  duenoRiesgo?: string;
  estadoEvaluacion?: string;
  nivelInherente?: string;
  nivelResidual?: string;
  respuestaRiesgo?: string;
  fechaInicio?: string;
  fechaFin?: string;
  pagina?: number;
  tamanoPagina?: 10 | 20 | 50;
  ordenarPor?: string;
  orden?: 'asc' | 'desc';
}

export interface MapaTransicionCelda {
  nivelInherente: string;
  nivelResidual: string;
  total: number;
  promedioInherente: number;
  promedioResidual: number;
}

export interface MatrizRiesgoDashboardDinamico {
  fechaGeneracion: string;
  totalRiesgos: number;
  totalConEvaluacionOficial: number;
  totalSinEvaluacionOficial: number;
  mapaTransicion: MapaTransicionCelda[];
  pendientesOperativos: RiesgoReporteFila[];
}

export interface EvidenciaPoliticaDto {
  maximoMb: number;
  maximoBytes: number;
  extensionesPermitidas: string;
  tiposPermitidosTexto: string;
}

export type ValorRespuestaFormulario = string | number | boolean | string[] | null;
export type RespuestasFormulario = Record<string, ValorRespuestaFormulario>;

export interface DefinicionFormularioEditable {
  codigoFormulario: string;
  nombreFormulario: string;
  secciones: Array<{
    clave: string;
    titulo: string;
    orden: number;
    columnasPorFila?: number;
    campos: CampoFormulario[];
  }>;
  catalogos?: CatalogoMatrices[];
  reglas?: Array<{ codigo: string; version: string; algoritmoId?: string; parametros?: unknown }>;
}


export type ModoConsultaEvaluacionesConsolidadas = 'PREDETERMINADA' | 'FAMILIA' | 'TODAS_AUTORIZADAS';
export type ModoRegistradorConsulta = 'TODOS_EN_ALCANCE' | 'PROPIOS' | 'ESPECIFICO';

export interface ConsultaEvaluacionesConsolidadas {
  pagina?: number;
  registrosPorPagina?: number;
  modo?: ModoConsultaEvaluacionesConsolidadas;
  modoRegistrador?: ModoRegistradorConsulta;
  familiaId?: number | null;
  versionId?: number | null;
  riesgoId?: number | null;
  registradorId?: number | null;
  fechaRegistroDesde?: string | null;
  fechaRegistroHasta?: string | null;
  estado?: string | null;
  buscar?: string | null;
  ordenarPor?: string | null;
  orden?: 'asc' | 'desc';
  incluirOpciones?: boolean;
}

export interface EvaluacionConsolidadaItem {
  evaId: number;
  evaRiesgoId: number;
  riesgoCodigo: string;
  riesgoNombre: string;
  familiaId: number;
  familiaCodigo: string;
  familiaNombre: string;
  familiaActiva: boolean;
  familiaArchivada: boolean;
  evaVersionId: number;
  versionCodigo: string;
  versionNumero: number;
  versionEtiqueta: string;
  versionEstado: string;
  versionVigente: boolean;
  registradorId: number;
  registradorNombre: string;
  registradorEmail?: string | null;
  estado: string;
  fechaRegistro: string;
  tieneProyeccion: boolean;
  vri?: number | null;
  vrr?: number | null;
  nivelResidual?: string | null;
}

export interface FamiliaOpcionConsolidada {
  familiaId: number;
  codigo: string;
  nombre: string;
  activa: boolean;
  archivada: boolean;
  predeterminada: boolean;
  totalEvaluaciones: number;
}

export interface VersionOpcionConsolidada {
  verId: number;
  familiaId: number;
  codigo: string;
  versionNumero: number;
  versionEtiqueta: string;
  estado: string;
  vigente: boolean;
  totalEvaluaciones: number;
  incluyeIndicadoresCalculoInstitucional?: boolean;
}

export interface RegistradorOpcionConsolidada {
  registradorId: number;
  nombre: string;
}

export interface EvaluacionesConsolidadasOpciones {
  familias: FamiliaOpcionConsolidada[];
  versiones: VersionOpcionConsolidada[];
  registradores: RegistradorOpcionConsolidada[];
}

export interface EvaluacionesConsolidadasPaginadas {
  items: EvaluacionConsolidadaItem[];
  pagina: number;
  registrosPorPagina: number;
  totalEvaluaciones: number;
  totalRiesgos: number;
  totalBorrador?: number;
  totalEnRevision?: number;
  totalAprobadas?: number;
  totalRegistros: number;
  totalPaginas: number;
  modoAplicado: ModoConsultaEvaluacionesConsolidadas;
  familiaResueltaId: number | null;
  familiaResueltaCodigo: string | null;
  familiaResueltaNombre: string | null;
  sinFamiliaPredeterminada: boolean;
  versionResueltaId: number | null;
  opciones: EvaluacionesConsolidadasOpciones | null;
}
