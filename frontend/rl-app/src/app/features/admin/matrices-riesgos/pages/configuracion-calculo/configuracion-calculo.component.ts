import { ChangeDetectionStrategy, Component, HostListener, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { Observable, Subscription, catchError, firstValueFrom, forkJoin, from, map, of, switchMap, throwError } from 'rxjs';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CatalogoMutationConfirmation, CatalogoService } from '../../../../../core/configuration/catalogo.service';
import {
  CatalogoBibliotecaAdministracionDto,
  CatalogoMatrices as CatalogoBibliotecaDto,
  ElementoCatalogoCambioDto,
  ElementoCatalogoMatrices,
  GuardarCambiosCatalogoMatricesDto
} from '../../../../../core/configuration/catalogo.models';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { MatricesRiesgosSyncService } from '../../data-access/matrices-riesgos-sync.service';
import {
  ActualizarFormulaBorradorDto,
  ActualizarFormulaMetadataDto,
  ActualizarFuncionBorradorDto,
  ActualizarParametroBorradorDto,
  CambiarEstadoConfiguracionDto,
  CrearFormulaDto,
  CrearFuncionDto,
  CrearFuncionVersionDto,
  CrearParametroDto,
  CrearParametroVersionDto,
  EstadoConfiguracion,
  DependenciaRecursoCalculoDto,
  FormulaDto,
  FormulaUsageDto,
  FormulaVersionDto,
  RecursoCalculoUsoDto,
  FuncionArgumentoDto,
  FuncionArgumentoGuardarDto,
  FuncionDto,
  FuncionVersionDto,
  ParametroDto,
  ParametroVersionDto,
  PublicacionRecursoDetalleDto,
  PublicarRecursoCalculoDto
} from '../../models/calculo-configuracion.models';
import { MetodologiaFormulario } from '../../models/matrices-riesgos.models';
import { MATRIX_FIELDS, MatrixFieldContract } from '../../models/canonical-field-metadata';
import { etiquetaEstadoFormula, nombreFormulaLegible, normalizarBusquedaFormula } from '../../utils/institutional-formula-label.util';

type ConfigTab = 'formulas' | 'funciones' | 'parametros' | 'reglas' | 'catalogos';

export interface CatalogoBibliotecaCentralItem {
  id: number;
  codigo: string;
  nombre: string;
  nombreValido: boolean;
  activo: boolean;
  estadoMaestro: 'Activo' | 'Inactivo';
  estadoCodigo: string;
  elementos: ElementoCatalogoMatrices[];
  elementosMaestro: ElementoCatalogoMatrices[];
  elementosRevision: ElementoCatalogoMatrices[] | null;
  elementosRevisionDifieren: boolean;
  elementosMaestroCount: number;
  elementosRevisionCount: number | null;
  version: number | null;
  estadoRevision: string | null;
  hash: string | null;
  rolSemantico: string | null;
  categoriaFinalidad: 'calculo' | 'captura';
  etiquetaFinalidad: string;
  origenRevision: string;
  elegibleCalculo: boolean;
  revisionCatalogoId: number | null;
  runtimeHash: string | null;
  revisionToken: string | null;
  discrepancia: string | null;
}

interface FormulaDraftForm {
  codigo: string;
  nombre: string;
  descripcion: string;
  expresion: string;
  tipoResultado: string;
}

interface FormulaMetadataForm {
  nombre: string;
  descripcion: string;
  versionRow: number;
}

interface RecursoMetadataForm {
  nombre: string;
  descripcion: string;
  versionRow: number;
}

interface FunctionDraftForm {
  codigo: string;
  nombre: string;
  descripcion: string;
  categoria: string;
  tipo: 'NATIVE' | 'COMPOSITE';
  tipoResultado: string;
  handlerKey: string;
  definicionDsl: string;
  minArity: number;
  maxArity: number | null;
}

interface ParameterDraftForm {
  codigo: string;
  nombre: string;
  descripcion: string;
  tipo: string;
  valorEntero: number | null;
  valorDecimal: number | null;
  valorBooleano: boolean | null;
  valorTexto: string;
  valorFecha: string;
}

interface CatalogDraftForm {
  codigo: string;
  nombre: string;
  rolSemantico: string;
}

interface CatalogElementDraftForm {
  codigo: string;
  valor: string;
  orden: number;
  activo: boolean;
}

type TipoRecursoPublicacion = 'FORMULA' | 'FUNCTION' | 'PARAMETER';
type TipoDetalleVersion = TipoRecursoPublicacion | 'CATALOG';
type VersionRecursoCalculo = FormulaVersionDto | FuncionVersionDto | ParametroVersionDto;
interface RecursoAprobadoSeleccionado {
  tipo: TipoRecursoPublicacion;
  codigo: string;
  version: VersionRecursoCalculo;
}

interface PublicacionIntentSnapshot {
  tipo: TipoRecursoPublicacion;
  codigo: string;
  versionId: number;
  versionRow: number;
  version: number;
  hash: string;
  masterId: number;
  motivo: string;
  dependenciaKeys: string[];
  generacionDependencias: number;
  generacionDetalle: number;
}

interface FormulaMetadataTarget {
  id: number;
  versionRow: number;
}

interface VersionDetailView {
  tipo: TipoDetalleVersion;
  versionId: number;
  codigo: string;
  nombre: string;
  descripcion: string | null;
  categoria: string | null;
  version: number | null;
  estado: string;
  vigencia: string;
  formula: FormulaVersionDto | null;
  funcion: FuncionVersionDto | null;
  parametro: ParametroVersionDto | null;
  catalogo: CatalogoBibliotecaCentralItem | null;
  argumentos: FuncionArgumentoDto[];
  argumentosError: string | null;
  publicacion: PublicacionRecursoDetalleDto | null;
  publicacionError: string | null;
  usosFormula: FormulaUsageDto[];
  usosRecurso: RecursoCalculoUsoDto[];
  usosRecursoVerificados: boolean;
  usosRecursoError: string | null;
  usosFormularioVerificados: boolean;
  usosFormularioError: string | null;
  cargando: boolean;
  error: string | null;
}

interface VersionRelationsView {
  usosRecurso: RecursoCalculoUsoDto[];
  usosFormulario: FormulaUsageDto[];
  usosRecursoError: string | null;
  usosFormularioError: string | null;
}

import { ActionIconComponent, ActionIconName } from '../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { mensajeUsuarioSeguro } from '../../../../../shared/notification/user-message.util';

@Component({
  selector: 'app-configuracion-calculo',
  standalone: true,
  imports: [ActionIconComponent, InstitutionalTooltipDirective, CommonModule, FormsModule],
  templateUrl: './configuracion-calculo.component.html',
  styleUrl: './configuracion-calculo.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ConfiguracionCalculoComponent implements OnInit, OnDestroy {
  private readonly config = inject(CalculoConfiguracionService);
  private readonly sync = inject(MatricesRiesgosSyncService, { optional: true });
  private readonly matrices = inject(MatricesRiesgosService);
  private readonly catalogosService = inject(CatalogoService);
  private readonly authService = inject(AuthService);
  private readonly confirmation = inject(InstitutionalConfirmationService);
  private readonly notification = inject(InstitutionalNotificationService);
  private readonly route = inject(ActivatedRoute, { optional: true });
  private queryParamSub?: Subscription;

  readonly esAdministrador = computed(() => this.authService.tieneRol(['ADMINISTRADOR']));

  readonly tab = signal<ConfigTab>('formulas');
  readonly seccionActivaTitulo = computed(() => {
    switch (this.tab()) {
      case 'funciones': return 'Funciones';
      case 'parametros': return 'Parámetros';
      case 'reglas': return 'Reglas de cálculo';
      case 'catalogos': return 'Catálogos';
      default: return 'Fórmulas';
    }
  });
  readonly cargando = signal(true);
  readonly guardando = signal(false);
  readonly confirmando = signal(false);
  readonly sincronizando = signal(false);
  readonly cargandoDependencias = signal(false);
  readonly dependenciasVerificadas = signal(false);
  readonly dependenciasError = signal<string | null>(null);
  readonly dependenciasInconsistentes = signal(false);
  private solicitudCargaSeq = 0;
  private solicitudCatalogosSeq = 0;
  private solicitudDetalleSeq = 0;
  private solicitudVersionDetalleSeq = 0;
  private generacionDependencias = 0;
  private publicacionIntento: PublicacionIntentSnapshot | null = null;
  private solicitudPublicacionSeq = 0;
  readonly error = signal<string | null>(null);
  readonly conflictoConcurrencia = signal<{ tipo: TipoRecursoPublicacion; mensaje: string } | null>(null);
  readonly busqueda = signal('');
  readonly incluirInactivas = signal(true);
  readonly formulas = signal<FormulaDto[]>([]);
  readonly funciones = signal<FuncionDto[]>([]);
  readonly parametros = signal<ParametroDto[]>([]);
  readonly metodologia = signal<MetodologiaFormulario | null>(null);
  readonly metodologiaSinVigente = signal(false);
  readonly metodologiaError = signal<string | null>(null);

  readonly formulaSeleccionada = signal<FormulaDto | null>(null);
  readonly formulaVersiones = signal<FormulaVersionDto[]>([]);
  readonly formulaUsages = signal<FormulaUsageDto[]>([]);
  readonly formulaUsagesVerificadas = signal(false);
  readonly funcionUsages = signal<RecursoCalculoUsoDto[]>([]);
  readonly funcionUsagesCargando = signal(false);
  readonly funcionUsagesVerificadas = signal(false);
  readonly funcionUsagesError = signal<string | null>(null);
  readonly funcionSeleccionada = signal<FuncionDto | null>(null);
  readonly funcionVersiones = signal<FuncionVersionDto[]>([]);
  readonly funcionArgumentos = signal<FuncionArgumentoDto[]>([]);
  readonly parametroSeleccionado = signal<ParametroDto | null>(null);
  readonly parametroVersiones = signal<ParametroVersionDto[]>([]);
  readonly parametroUsages = signal<RecursoCalculoUsoDto[]>([]);
  readonly parametroUsagesCargando = signal(false);
  readonly parametroUsagesVerificadas = signal(false);
  readonly parametroUsagesError = signal<string | null>(null);
  readonly dependenciasPublicables = signal<DependenciaRecursoCalculoDto[]>([]);
  readonly dependenciasSeleccionadas = signal<string[]>([]);
  readonly recursoPublicacion = signal<RecursoAprobadoSeleccionado | null>(null);
  readonly detalleVersion = signal<VersionDetailView | null>(null);
  motivoPublicacion = '';
  readonly catalogosBiblioteca = signal<CatalogoBibliotecaCentralItem[]>([]);
  readonly flujoCatalogosGobernado = signal(false);
  readonly catalogosEscrituraBloqueada = signal(false);
  readonly catalogosCargando = signal(false);
  readonly catalogosCargados = signal(false);
  readonly catalogosError = signal<string | null>(null);
  readonly catalogosAdvertencia = signal<string | null>(null);
  readonly incluirCatalogosInactivos = signal(false);
  readonly busquedaCatalogos = signal('');
  readonly catalogoSeleccionado = signal<CatalogoBibliotecaCentralItem | null>(null);
  readonly catalogoUsages = signal<RecursoCalculoUsoDto[]>([]);
  readonly catalogoUsagesCargando = signal(false);
  readonly catalogoUsagesVerificadas = signal(false);
  readonly catalogoUsagesError = signal<string | null>(null);
  readonly modoCatalogo = signal<'none' | 'create' | 'edit'>('none');
  readonly modoElementoCatalogo = signal<'none' | 'create' | 'edit'>('none');
  readonly elementoCatalogoEditando = signal<ElementoCatalogoMatrices | null>(null);
  readonly catalogoGuardando = signal(false);
  readonly catalogoEdicionLocal = signal<{
    catalogoId: number;
    nombre: string;
    rolSemantico: string;
    elementos: ElementoCatalogoCambioDto[];
  } | null>(null);
  private catalogoConfirmando = false;
  catalogoForm: CatalogDraftForm = { codigo: '', nombre: '', rolSemantico: 'CAPTURA' };
  elementoCatalogoForm: CatalogElementDraftForm = { codigo: '', valor: '', orden: 1, activo: true };
  private catalogoFormularioInicial: CatalogDraftForm | null = null;
  private elementoCatalogoFormularioInicial: CatalogElementDraftForm | null = null;
  readonly handlerKeys = ['IF_V1', 'IFERROR_V1', 'ROUND_V1', 'ROUNDDOWN_V1', 'MAX_V1', 'MIN_V1', 'MOD_V1', 'OR_V1', 'AND_V1', 'LOOKUP_V1'];

  readonly modoFormula = signal<'none' | 'create' | 'version' | 'edit'>('none');
  readonly modoFormulaMetadata = signal(false);
  readonly formulaMetadataTarget = signal<FormulaMetadataTarget | null>(null);
  readonly modoFuncion = signal<'none' | 'create' | 'version' | 'edit'>('none');
  readonly modoParametro = signal<'none' | 'create' | 'version' | 'edit'>('none');
  readonly modoFuncionMetadata = signal(false);
  readonly modoParametroMetadata = signal(false);
  readonly funcionMetadataTarget = signal<{ id: number; versionRow: number } | null>(null);
  readonly parametroMetadataTarget = signal<{ id: number; versionRow: number } | null>(null);
  readonly formulaVersionEditando = signal<FormulaVersionDto | null>(null);
  readonly funcionVersionEditando = signal<FuncionVersionDto | null>(null);
  readonly parametroVersionEditando = signal<ParametroVersionDto | null>(null);

  formulaForm: FormulaDraftForm = this.nuevaFormulaForm();
  formulaMetadataForm: FormulaMetadataForm = this.nuevaFormulaMetadataForm();
  funcionMetadataForm: RecursoMetadataForm = this.nuevoRecursoMetadataForm();
  parametroMetadataForm: RecursoMetadataForm = this.nuevoRecursoMetadataForm();
  funcionForm: FunctionDraftForm = this.nuevaFuncionForm();
  parametroForm: ParameterDraftForm = this.nuevoParametroForm();
  funcionArgumentosForm: FuncionArgumentoGuardarDto[] = [];

  ngOnInit(): void {
    this.cargar();
    if (this.route) {
      this.queryParamSub = this.route.queryParamMap.subscribe(params => {
        const seccion = this.normalizarSeccion(params.get('seccion'));
        if (seccion !== this.tab()) {
          void this.seleccionarTab(seccion);
        } else if (seccion === 'catalogos' && !this.catalogosCargados() && !this.catalogosCargando()) {
          this.cargarCatalogosBiblioteca();
        }
      });
    }
  }

  ngOnDestroy(): void {
    this.queryParamSub?.unsubscribe();
    this.queryParamSub = undefined;
  }

  private normalizarSeccion(valor: string | null): ConfigTab {
    switch ((valor ?? '').trim().toLowerCase()) {
      case 'funciones': return 'funciones';
      case 'parametros': return 'parametros';
      case 'reglas': return 'reglas';
      case 'catalogos': return 'catalogos';
      default: return 'formulas';
    }
  }

  cargar(): void {
    const seq = ++this.solicitudCargaSeq;
    this.cargando.set(true);
    this.error.set(null);
    this.metodologiaSinVigente.set(false);
    this.metodologiaError.set(null);
    const metodologia$ = this.matrices.metodologiaVigente().pipe(
      map(metodologia => ({ metodologia, sinVigente: false, error: null as string | null })),
      catchError(error => {
        const status = (error as { status?: number } | null)?.status;
        if (status === 404) {
          return of({ metodologia: null as MetodologiaFormulario | null, sinVigente: true, error: null as string | null });
        }
        return of({
          metodologia: null as MetodologiaFormulario | null,
          sinVigente: false,
          error: this.mensajeError(error, 'No se pudo cargar la metodología vigente.')
        });
      })
    );
    forkJoin({
      formulas: this.config.listarFormulas(this.incluirInactivas(), 'local'),
      funciones: this.config.listarFunciones(this.incluirInactivas()),
      parametros: this.config.listarParametros(this.incluirInactivas()),
      metodologiaEstado: metodologia$
    }).subscribe({
      next: data => {
        if (seq !== this.solicitudCargaSeq) return;
        this.formulas.set(data.formulas);
        this.funciones.set(data.funciones);
        this.parametros.set(data.parametros);
        const formulaId = this.formulaSeleccionada()?.id;
        const funcionId = this.funcionSeleccionada()?.id;
        const parametroId = this.parametroSeleccionado()?.id;
        this.formulaSeleccionada.set(data.formulas.find(item => item.id === formulaId) ?? null);
        this.funcionSeleccionada.set(data.funciones.find(item => item.id === funcionId) ?? null);
        this.parametroSeleccionado.set(data.parametros.find(item => item.id === parametroId) ?? null);
        this.metodologia.set(data.metodologiaEstado.metodologia);
        this.metodologiaSinVigente.set(data.metodologiaEstado.sinVigente);
        this.metodologiaError.set(data.metodologiaEstado.error);
        this.cargando.set(false);
      },
      error: error => {
        if (seq !== this.solicitudCargaSeq) return;
        this.cargando.set(false);
        this.establecerError(this.mensajeError(error, 'No se pudo cargar la configuración de cálculo.'));
      }
    });
  }

  seleccionarTab(tab: ConfigTab): Promise<void> {
    const decision = this.confirmarSalidaEditorSiNecesario();
    if (decision === true) {
      this.aplicarSeleccionTab(tab);
      return Promise.resolve();
    }
    return Promise.resolve(decision).then(permitido => {
      if (permitido) this.aplicarSeleccionTab(tab);
    });
  }

  private aplicarSeleccionTab(tab: ConfigTab): void {
    this.catalogoEdicionLocal.set(null);
    this.solicitudDetalleSeq++;
    this.sincronizando.set(false);
    this.conflictoConcurrencia.set(null);
    this.tab.set(tab);
    this.busqueda.set('');
    this.limpiarMensajes();
    this.cerrarEditorFormulaSinLimpiarMensajes();
    this.modoFormulaMetadata.set(false);
    this.formulaMetadataTarget.set(null);
    this.cerrarEditorFuncionSinLimpiarMensajes();
    this.modoFuncionMetadata.set(false);
    this.funcionMetadataTarget.set(null);
    this.cerrarEditorParametroSinLimpiarMensajes();
    this.modoParametroMetadata.set(false);
    this.parametroMetadataTarget.set(null);
    this.limpiarContextoPublicacion();
    if (tab === 'catalogos' && !this.catalogosCargados() && !this.catalogosCargando()) {
      this.cargarCatalogosBiblioteca();
    }
  }

  cargarCatalogosBiblioteca(seleccionarIdTrasCarga?: number | null, mensajeExito?: string | null, trasEscritura = false, despuesDeCargar?: (item: CatalogoBibliotecaCentralItem | null) => void): void {
    if (trasEscritura) {
      this.sync?.notifyChange('configuracion');
    }
    const seq = ++this.solicitudCatalogosSeq;
    this.catalogosCargando.set(true);
    this.catalogosError.set(null);
    this.catalogosAdvertencia.set(null);
    const puedeConsultarBiblioteca = typeof this.catalogosService.bibliotecaAdministracion === 'function';
    const admin$: Observable<CatalogoBibliotecaAdministracionDto> = puedeConsultarBiblioteca
      ? this.catalogosService.bibliotecaAdministracion('local').pipe(
          map(res => Array.isArray(res) ? { flujoGobernadoDisponible: false, catalogos: res } : res),
          catchError(err => {
            const detalleTecnico = typeof err?.error?.mensaje === 'string'
              ? err.error.mensaje
              : typeof err?.error?.detail === 'string' ? err.error.detail : '';
            const esBasePersisted = err?.status === 409
              && /BasePersisted|esquema base|solo lectura/i.test(detalleTecnico);
            return !trasEscritura && esBasePersisted
              ? this.catalogosService.matrices(true, 'local').pipe(
                  map(catalogos => ({ flujoGobernadoDisponible: false, catalogos }))
                )
              : throwError(() => err);
          })
        )
      : of({ flujoGobernadoDisponible: false, catalogos: [] as CatalogoBibliotecaDto[] });
    const dependencias$ = this.config.listarDependenciasPublicables().pipe(catchError(() => of<DependenciaRecursoCalculoDto[] | null>(null)));
    forkJoin({
      admin: admin$,
      revisiones: this.catalogosService.bibliotecaMatrices().pipe(catchError(() => of<CatalogoBibliotecaDto[] | null>(null))),
      dependencias: dependencias$
    }).subscribe({
      next: data => {
        if (seq !== this.solicitudCatalogosSeq) return;
        this.flujoCatalogosGobernado.set(Boolean(data.admin.flujoGobernadoDisponible));
        this.catalogosEscrituraBloqueada.set(false);
        const maestros = data.admin.catalogos ?? [];
        const revisionesDisponibles = data.revisiones !== null;
        const dependenciasDisponibles = data.dependencias !== null;
        const revisionPorId = new Map<number, CatalogoBibliotecaDto>();
        const revisionDuplicadaIds = new Set<number>();
        for (const rev of data.revisiones ?? []) {
          if (revisionPorId.has(rev.id)) revisionDuplicadaIds.add(rev.id);
          else revisionPorId.set(rev.id, rev);
        }
        const dependenciaPorId = new Map<number, DependenciaRecursoCalculoDto>();
        const dependenciaDuplicadaIds = new Set<number>();
        for (const dep of data.dependencias ?? []) {
          if (dep.tipo !== 'CATALOG') continue;
          if (dependenciaPorId.has(dep.versionId)) dependenciaDuplicadaIds.add(dep.versionId);
          else dependenciaPorId.set(dep.versionId, dep);
        }
        const normalizarElementosComparables = (items: ElementoCatalogoMatrices[]) => items
          .map(e => `${e.orden}|${e.codigo.trim()}|${e.valor.trim()}|${e.activo ? '1' : '0'}`)
          .sort();
        const items: CatalogoBibliotecaCentralItem[] = maestros.map(maestro => {
          const estadoCodigo = (maestro.estado ?? (maestro.activo ? 'LEGACY_REVIEW' : 'INACTIVE')).trim().toUpperCase();
          const revision = revisionesDisponibles && !revisionDuplicadaIds.has(maestro.id) ? (revisionPorId.get(maestro.id) ?? null) : null;
          const dependencia = dependenciasDisponibles && !dependenciaDuplicadaIds.has(maestro.id) ? (dependenciaPorId.get(maestro.id) ?? null) : null;
          const discrepancias: string[] = [];
          if (revisionDuplicadaIds.has(maestro.id)) {
            discrepancias.push('La lectura de biblioteca devolvió múltiples revisiones para la misma identidad física.');
          }
          if (dependenciaDuplicadaIds.has(maestro.id)) {
            discrepancias.push('La lectura de dependencias devolvió múltiples entradas para la misma identidad física.');
          }
          if (revision && revision.codigo.trim().toUpperCase() !== maestro.codigo.trim().toUpperCase()) {
            discrepancias.push(`Código de revisión (${revision.codigo}) difiere del maestro (${maestro.codigo}).`);
          }
          if (dependencia && dependencia.codigo.trim().toUpperCase() !== maestro.codigo.trim().toUpperCase()) {
            discrepancias.push(`Código de dependencia (${dependencia.codigo}) difiere del maestro (${maestro.codigo}).`);
          }
          if (revision && dependencia && typeof revision.version === 'number' && dependencia.version !== revision.version) {
            discrepancias.push(`Versión de dependencia (v${dependencia.version}) difiere de revisión (v${revision.version}).`);
          }
          if (revision?.hash && dependencia?.hash && revision.hash.toLowerCase() !== dependencia.hash.toLowerCase()) {
            discrepancias.push('Hash de dependencia difiere del hash de revisión persistida.');
          }
          const rolMaestro = maestro.rolSemantico?.trim() ? maestro.rolSemantico.trim().toUpperCase() : null;
          const rolRevision = revision?.rolSemantico?.trim() ? revision.rolSemantico.trim().toUpperCase() : null;
          if (rolMaestro && rolRevision && rolMaestro !== rolRevision) {
            discrepancias.push(`Rol semántico del maestro (${rolMaestro}) difiere del rol de revisión (${rolRevision}).`);
          }
          const elementosMaestro = maestro.elementos;
          const elementosRevision = revision ? revision.elementos : null;
          let elementosRevisionDifieren = false;
          if (elementosRevision !== null) {
            // La revisión aprobada contiene únicamente las opciones activas; los inactivos del maestro
            // permanecen administrables, pero NO forman parte del snapshot publicable.
            // No filtrar elementosRevision: una opción inactiva dentro del snapshot sí sería una anomalía.
            const cmpMaestro = normalizarElementosComparables(elementosMaestro.filter(elemento => elemento.activo));
            const cmpRevision = normalizarElementosComparables(elementosRevision);
            elementosRevisionDifieren = cmpMaestro.length !== cmpRevision.length || cmpMaestro.some((v, idx) => v !== cmpRevision[idx]);
            if (elementosRevisionDifieren) {
              discrepancias.push('Los elementos actuales del maestro difieren del snapshot de la revisión persistida.');
            }
          }
          const nombreLimpio = (maestro.nombre ?? '').trim();
          const nombreValido = nombreLimpio.length > 0;
          if (!nombreValido) {
            discrepancias.push('El maestro físico carece de un nombre institucional válido (CAT_NOMBRE).');
          }
          const discrepancia = discrepancias.length > 0 ? discrepancias.join(' ') : null;
          const rolSemantico = rolMaestro ?? rolRevision;
          const esCalculo = rolSemantico === 'CALCULO';
          const etiquetaFinalidad = esCalculo
            ? 'Cálculo'
            : rolSemantico
              ? rolSemantico
              : 'Rol no declarado (esquema base)';
          // La revisión inmutable CREV_VERSION cambia con cada guardado directo; CAT_VERSION sólo cambia al crear una versión explícita.
          // En modo gobernado, los comandos deben usar CAT_VERSION para no disparar 409 falsos después del primer guardado.
          const version = data.admin.flujoGobernadoDisponible
            ? (typeof maestro.version === 'number' ? maestro.version : null)
            : (dependencia?.version ?? revision?.version ?? (typeof maestro.version === 'number' && estadoCodigo !== 'LEGACY_REVIEW' ? maestro.version : null));
          const estadoRevision = revision?.estado ?? (maestro.estado && estadoCodigo !== 'LEGACY_REVIEW' ? maestro.estado : null);
          const conciliacionCompleta = revisionesDisponibles && dependenciasDisponibles && !discrepancia;
          const elegibleCalculo = conciliacionCompleta && revision !== null && dependencia !== null && Boolean(revision.hash) && Boolean(dependencia.hash);
          const origenRevision = !revisionesDisponibles || !dependenciasDisponibles
            ? 'Maestro físico (metadatos de revisión/elegibilidad no verificados)'
            : discrepancia
              ? 'Discrepancia detectada entre maestro, revisión o dependencia'
              : elegibleCalculo
                ? 'Revisión persistida elegible para pin de cálculo (RL_MR_CATALOGOS_REVISIONES)'
                : revision
                  ? 'Revisión persistida verificada (RL_MR_CATALOGOS_REVISIONES)'
                  : 'Maestro físico sin revisión acreditada en biblioteca (RL_MR_CATALOGOS)';
          return {
            id: maestro.id,
            codigo: maestro.codigo,
            nombre: nombreLimpio,
            nombreValido,
            activo: maestro.activo,
            estadoMaestro: maestro.activo ? 'Activo' : 'Inactivo',
            estadoCodigo,
            elementos: elementosMaestro,
            elementosMaestro,
            elementosRevision,
            elementosRevisionDifieren,
            elementosMaestroCount: elementosMaestro.length,
            elementosRevisionCount: elementosRevision !== null ? elementosRevision.length : null,
            version,
            estadoRevision,
            hash: (!discrepancia && revisionesDisponibles ? (dependencia?.hash ?? revision?.hash ?? maestro.hash ?? null) : null),
            rolSemantico,
            categoriaFinalidad: esCalculo ? 'calculo' : 'captura',
            etiquetaFinalidad,
            origenRevision,
            elegibleCalculo,
            revisionCatalogoId: elegibleCalculo ? (dependencia?.revisionCatalogoId ?? null) : null,
            runtimeHash: elegibleCalculo ? (dependencia?.runtimeHash ?? null) : null,
            revisionToken: maestro.revisionToken ?? null,
            discrepancia
          };
        });
        this.catalogosBiblioteca.set(items);
        const targetId = seleccionarIdTrasCarga !== undefined ? seleccionarIdTrasCarga : (this.catalogoSeleccionado()?.id ?? null);
        if (targetId !== null) {
          this.catalogoSeleccionado.set(items.find(item => item.id === targetId) ?? null);
        } else if (seleccionarIdTrasCarga === null) {
          // null is an explicit "close" instruction; do not keep a DRAFT
          // that the server already deleted in the selected detail panel.
          this.aplicarCierreDetalleCatalogo();
        }
        // Una selección explícita tras recarga debe poder administrar incluso un catálogo inactivo.
        // El filtro de la biblioteca no invalida una identidad física seleccionada explícitamente.
        if (seleccionarIdTrasCarga === undefined) this.sincronizarSeleccionCatalogo();
        if (data.revisiones === null || data.dependencias === null) {
          this.catalogosAdvertencia.set('No se pudo verificar completamente la revisión de los catálogos. Recargue o contacte al administrador.');
        }
        this.catalogosCargando.set(false);
        this.catalogosCargados.set(true);
        if (mensajeExito) this.establecerMensaje(mensajeExito);
        despuesDeCargar?.(this.catalogoSeleccionado());
      },
      error: error => {
        if (seq !== this.solicitudCatalogosSeq) return;
        this.catalogosCargando.set(false);
        if (trasEscritura) {
          this.catalogosEscrituraBloqueada.set(true);
          const mensaje = 'El cambio se envió, pero no se pudo verificar la biblioteca. La edición permanece bloqueada hasta recargar correctamente.';
          this.catalogosError.set('La biblioteca no está verificada y la edición está bloqueada. Use Reintentar para volver a cargarla.');
          void this.notification.notify({ title: 'No se pudo verificar el catálogo', message: mensaje, icon: 'warning' });
          return;
        }
        this.catalogosBiblioteca.set([]);
        this.cerrarDetalleCatalogo();
        this.catalogosCargados.set(false);
        this.catalogosError.set(this.mensajeError(error, 'No se pudieron cargar los catálogos institucionales. Recargue o contacte al administrador.'));
      }
    });
  }

  cambiarIncluirCatalogosInactivos(incluir: boolean): void {
    this.incluirCatalogosInactivos.set(incluir);
    this.sincronizarSeleccionCatalogo();
  }

  actualizarBusquedaCatalogos(valor: string): void {
    this.busquedaCatalogos.set(valor);
    this.sincronizarSeleccionCatalogo();
  }

  catalogosActivosCount(): number {
    return this.catalogosBiblioteca().filter(item => item.activo).length;
  }

  catalogosInactivosCount(): number {
    return this.catalogosBiblioteca().filter(item => !item.activo).length;
  }

  catalogosContadorTexto(): string {
    const visibles = this.catalogosFiltrados().length;
    const totalBase = this.catalogosBaseSinBusqueda().length;
    if (this.busquedaCatalogos().trim()) {
      return `${visibles} de ${totalBase} ${totalBase === 1 ? 'catálogo' : 'catálogos'}`;
    }
    return `${visibles} ${visibles === 1 ? 'catálogo' : 'catálogos'}`;
  }

  private catalogosBaseSinBusqueda(): CatalogoBibliotecaCentralItem[] {
    const todos = this.catalogosBiblioteca();
    const esBorradorORevision = (item: CatalogoBibliotecaCentralItem) =>
      item.estadoCodigo === 'DRAFT' || item.estadoCodigo === 'IN_REVIEW';
    let candidatos: CatalogoBibliotecaCentralItem[];
    if (this.flujoCatalogosGobernado()) {
      const grupos = new Map<string, CatalogoBibliotecaCentralItem[]>();
      for (const item of todos) {
        const key = item.codigo.trim().toUpperCase();
        const lista = grupos.get(key) ?? [];
        lista.push(item);
        grupos.set(key, lista);
      }
      candidatos = [];
      for (const grupo of grupos.values()) {
        const activo = grupo.find(i => i.activo);
        const pendiente = grupo
          .filter(esBorradorORevision)
          .sort((a, b) => (b.version ?? 0) - (a.version ?? 0) || b.id - a.id)[0];
        const retirado = grupo
          .slice()
          .sort((a, b) => (b.version ?? 0) - (a.version ?? 0) || b.id - a.id)[0];
        if (activo) candidatos.push(activo);
        else if (pendiente) candidatos.push(pendiente);
        else if (this.incluirCatalogosInactivos() && retirado) candidatos.push(retirado);
      }
    } else {
      candidatos = this.incluirCatalogosInactivos()
        ? todos
        : todos.filter(item => item.activo || esBorradorORevision(item));
    }
    return candidatos
      .slice()
      .sort((a, b) => {
        const aVisible = a.activo || esBorradorORevision(a);
        const bVisible = b.activo || esBorradorORevision(b);
        if (aVisible !== bVisible) return aVisible ? -1 : 1;
        const nombreA = a.nombreValido ? a.nombre : a.codigo;
        const nombreB = b.nombreValido ? b.nombre : b.codigo;
        const byName = nombreA.localeCompare(nombreB, 'es', { sensitivity: 'base' });
        return byName !== 0 ? byName : a.codigo.localeCompare(b.codigo, 'es', { sensitivity: 'base' });
      });
  }

  catalogosFiltrados(): CatalogoBibliotecaCentralItem[] {
    const base = this.catalogosBaseSinBusqueda();
    const q = normalizarBusquedaFormula(this.busquedaCatalogos());
    if (!q) return base;
    return base.filter(item => [item.nombre, item.codigo]
      .some(value => normalizarBusquedaFormula(value).includes(q)));
  }

  versionesCatalogoSeleccionado(): CatalogoBibliotecaCentralItem[] {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.flujoCatalogosGobernado()) return [];
    const key = sel.codigo.trim().toUpperCase();
    return this.catalogosBiblioteca()
      .filter(item => item.codigo.trim().toUpperCase() === key)
      .sort((a, b) => (b.version ?? 0) - (a.version ?? 0) || b.id - a.id);
  }

  versionesCatalogoParaConsulta(catalogo: CatalogoBibliotecaCentralItem): CatalogoBibliotecaCentralItem[] {
    const versiones = this.versionesCatalogoSeleccionado();
    return versiones.length > 0 ? versiones : [catalogo];
  }

  catalogoElementosVersion(catalogo: CatalogoBibliotecaCentralItem): ElementoCatalogoMatrices[] {
    return (catalogo.elementosRevision ?? catalogo.elementosMaestro)
      .slice()
      .sort((a, b) => a.orden - b.orden || a.codigo.localeCompare(b.codigo, 'es', { sensitivity: 'base' }));
  }

  catalogoPosicion(): string {
    const items = this.catalogosFiltrados();
    const sel = this.catalogoSeleccionado();
    if (!sel) return this.catalogosContadorTexto();
    const idx = items.findIndex(item => item.id === sel.id || (this.flujoCatalogosGobernado() && item.codigo.trim().toUpperCase() === sel.codigo.trim().toUpperCase()));
    return idx >= 0 ? `${idx + 1} de ${items.length}` : this.catalogosContadorTexto();
  }

  navegarCatalogo(delta: -1 | 1): void {
    const items = this.catalogosFiltrados();
    const sel = this.catalogoSeleccionado();
    if (!sel) return;
    const idx = items.findIndex(item => item.id === sel.id || (this.flujoCatalogosGobernado() && item.codigo.trim().toUpperCase() === sel.codigo.trim().toUpperCase()));
    const next = idx + delta;
    if (idx >= 0 && next >= 0 && next < items.length) this.seleccionarCatalogo(items[next]);
  }

  puedeNavegarCatalogo(delta: -1 | 1): boolean {
    const items = this.catalogosFiltrados();
    const sel = this.catalogoSeleccionado();
    if (!sel) return false;
    const idx = items.findIndex(item => item.id === sel.id || (this.flujoCatalogosGobernado() && item.codigo.trim().toUpperCase() === sel.codigo.trim().toUpperCase()));
    return idx >= 0 && idx + delta >= 0 && idx + delta < items.length;
  }

  catalogoEstadoEtiqueta(item: CatalogoBibliotecaCentralItem): string {
    switch (item.estadoCodigo) {
      case 'DRAFT': return 'Borrador';
      case 'IN_REVIEW': return 'En revisión';
      case 'APPROVED': return 'Aprobado';
      case 'LEGACY_REVIEW': return 'Revisión heredada';
      case 'RETIRED': return 'Retirado';
      case 'REJECTED': return 'Rechazado';
      default: return item.activo ? 'Activo' : 'Inactivo';
    }
  }

  catalogoEstadoDetalleEtiqueta(item: CatalogoBibliotecaCentralItem): string {
    const estado = (item.estadoRevision ?? item.estadoCodigo).trim().toUpperCase();
    if (estado === 'ARCHIVED') return 'Archivada';
    if (estado === 'PUBLISHED' || estado === 'APPROVED') return `Publicada · ${item.activo ? 'Vigente' : 'Histórica'}`;
    return this.catalogoEstadoEtiqueta(item);
  }

  catalogoEsBorradorEditable(item: CatalogoBibliotecaCentralItem | null): boolean {
    return Boolean(item && this.flujoCatalogosGobernado() && !this.catalogosEscrituraBloqueada() && item.estadoCodigo === 'DRAFT' && !item.activo);
  }

  catalogoEnRevision(item: CatalogoBibliotecaCentralItem | null): boolean {
    return Boolean(item && this.flujoCatalogosGobernado() && !this.catalogosEscrituraBloqueada() && item.estadoCodigo === 'IN_REVIEW' && !item.activo);
  }

  catalogoAdmiteNuevaVersion(item: CatalogoBibliotecaCentralItem | null): boolean {
    return Boolean(item && this.flujoCatalogosGobernado() && !this.catalogosEscrituraBloqueada() && item.activo && (item.estadoCodigo === 'APPROVED' || item.estadoCodigo === 'LEGACY_REVIEW'));
  }

  catalogoAdmiteRetiro(item: CatalogoBibliotecaCentralItem | null): boolean {
    return Boolean(item && this.flujoCatalogosGobernado() && !this.catalogosEscrituraBloqueada()
      && (item.estadoCodigo === 'APPROVED' || item.estadoCodigo === 'LEGACY_REVIEW'));
  }

  catalogoAdmiteActivacion(item: CatalogoBibliotecaCentralItem | null): boolean {
    return Boolean(item && this.flujoCatalogosGobernado() && !this.catalogosEscrituraBloqueada()
      && (item.estadoCodigo === 'APPROVED' || item.estadoCodigo === 'LEGACY_REVIEW'));
  }

  catalogoPuedeAbrirEditor(item: CatalogoBibliotecaCentralItem | null): boolean {
    if (!item || !this.flujoCatalogosGobernado() || this.catalogosEscrituraBloqueada()) return false;
    return this.catalogoEsBorradorEditable(item)
      || (item.activo && (item.estadoCodigo === 'APPROVED' || item.estadoCodigo === 'LEGACY_REVIEW'));
  }

  private clonarElementosLocal(item: CatalogoBibliotecaCentralItem): ElementoCatalogoCambioDto[] {
    return item.elementosMaestro
      .slice()
      .sort((a, b) => a.orden - b.orden || a.codigo.localeCompare(b.codigo, 'es', { sensitivity: 'base' }))
      .map((el, index) => ({
        id: el.id,
        codigo: el.codigo,
        valor: el.valor,
        orden: el.orden > 0 ? el.orden : index + 1,
        activo: el.activo,
        eliminar: false
      }));
  }

  private asegurarEdicionLocal(item: CatalogoBibliotecaCentralItem): {
    catalogoId: number;
    nombre: string;
    rolSemantico: string;
    elementos: ElementoCatalogoCambioDto[];
  } {
    const actual = this.catalogoEdicionLocal();
    if (actual && actual.catalogoId === item.id) {
      return {
        catalogoId: actual.catalogoId,
        nombre: actual.nombre,
        rolSemantico: actual.rolSemantico,
        elementos: actual.elementos.map(el => ({ ...el }))
      };
    }
    return {
      catalogoId: item.id,
      nombre: item.nombreValido ? item.nombre : item.codigo,
      rolSemantico: item.rolSemantico ?? 'CAPTURA',
      elementos: this.clonarElementosLocal(item)
    };
  }

  catalogoNombreVisibleActual(catalogo: CatalogoBibliotecaCentralItem): string {
    const local = this.catalogoEdicionLocal();
    if (local && local.catalogoId === catalogo.id) return local.nombre;
    return catalogo.nombreValido ? catalogo.nombre : 'Sin nombre registrado';
  }

  catalogoElementosVisibles(catalogo: CatalogoBibliotecaCentralItem): ElementoCatalogoMatrices[] {
    const local = this.catalogoEdicionLocal();
    if (local && local.catalogoId === catalogo.id) {
      return local.elementos
        .filter(el => !el.eliminar)
        .map((el, index) => ({
          id: el.id ?? -(index + 1),
          codigo: el.codigo,
          valor: el.valor,
          orden: el.orden,
          activo: el.activo
        }));
    }
    return catalogo.elementosMaestro;
  }

  catalogoTieneCambiosPendientesLocales(): boolean {
    const sel = this.catalogoSeleccionado();
    const local = this.catalogoEdicionLocal();
    if (!sel || !local || local.catalogoId !== sel.id) return false;
    const nombreBase = sel.nombreValido ? sel.nombre : sel.codigo;
    const rolBase = (sel.rolSemantico ?? 'CAPTURA').trim().toUpperCase();
    if (local.nombre.trim() !== nombreBase.trim()) return true;
    if (local.rolSemantico.trim().toUpperCase() !== rolBase) return true;
    if (local.elementos.some(el => el.eliminar)) return true;
    const baseElementos = this.clonarElementosLocal(sel);
    if (local.elementos.length !== baseElementos.length) return true;
    for (let i = 0; i < baseElementos.length; i++) {
      const a = baseElementos[i];
      const b = local.elementos[i];
      if ((a.id ?? null) !== (b.id ?? null)
        || a.codigo.trim().toUpperCase() !== b.codigo.trim().toUpperCase()
        || a.valor.trim() !== b.valor.trim()
        || a.orden !== b.orden
        || a.activo !== b.activo) {
        return true;
      }
    }
    return false;
  }

  private catalogoFormularioTieneCambios(): boolean {
    const inicial = this.catalogoFormularioInicial;
    if (!inicial) return false;
    return inicial.codigo !== this.catalogoForm.codigo
      || inicial.nombre !== this.catalogoForm.nombre
      || inicial.rolSemantico !== this.catalogoForm.rolSemantico;
  }

  private elementoFormularioTieneCambios(): boolean {
    const inicial = this.elementoCatalogoFormularioInicial;
    if (!inicial) return false;
    return inicial.codigo !== this.elementoCatalogoForm.codigo
      || inicial.valor !== this.elementoCatalogoForm.valor
      || inicial.orden !== this.elementoCatalogoForm.orden
      || inicial.activo !== this.elementoCatalogoForm.activo;
  }

  private limpiarContextoEditorCatalogo(): void {
    this.catalogoFormularioInicial = null;
    this.elementoCatalogoFormularioInicial = null;
  }

  editorCatalogoTieneCambios(): boolean {
    return this.catalogoTieneCambiosPendientesLocales()
      || (this.modoCatalogo() !== 'none' && this.catalogoFormularioTieneCambios())
      || (this.modoElementoCatalogo() !== 'none' && this.elementoFormularioTieneCambios());
  }

  @HostListener('window:beforeunload', ['$event'])
  protegerSalidaNavegador(event: BeforeUnloadEvent): void {
    if (this.editorCatalogoTieneCambios()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  private confirmarSalidaEditorSiNecesario(): boolean | Promise<boolean> {
    if (!this.editorCatalogoTieneCambios()) return true;
    return this.confirmarSalidaEditorConCambiosAsync();
  }

  private async confirmarSalidaEditorConCambiosAsync(): Promise<boolean> {
    if (typeof this.confirmation.confirmThreeActions !== 'function') {
      const descartar = await this.confirmation.confirm({
        title: 'Cambios pendientes sin guardar',
        message: 'Hay cambios pendientes que todavía no se han guardado. ¿Desea descartarlos?',
        confirmLabel: 'Descartar cambios',
        cancelLabel: 'Continuar editando',
        confirmIcon: 'reject',
        confirmVariant: 'danger'
      });
      if (descartar) this.descartarCambiosCatalogoPendientes();
      return descartar;
    }

    const decision = await this.confirmation.confirmThreeActions({
      title: 'Cambios pendientes sin guardar',
      message: 'Tiene cambios pendientes en el catálogo. ¿Desea guardarlos antes de salir?',
      confirmLabel: 'Guardar cambios',
      denyLabel: 'Descartar cambios',
      cancelLabel: 'Continuar editando',
      confirmIcon: 'save',
      denyIcon: 'delete',
      confirmVariant: 'primary',
      denyVariant: 'danger',
      icon: 'warning'
    });

    if (decision === 'cancel') return false;
    if (decision === 'deny') {
      this.descartarCambiosCatalogoPendientes();
      return true;
    }

    // decision === 'confirm': guardar cambios y permitir salida solo tras persistencia confirmada
    if (this.modoCatalogo() === 'create') {
      if (!this.catalogoFormularioValido()) {
        this.establecerError('Complete el código y nombre del catálogo antes de guardar.');
        return false;
      }
      return this.ejecutarCreacionCatalogoAsync(true);
    }
    if (this.modoCatalogo() === 'edit' && this.catalogoFormularioTieneCambios()) {
      if (!this.catalogoFormularioValido()) {
        this.establecerError('Complete el nombre del catálogo antes de guardar.');
        return false;
      }
      this.aplicarCabeceraCatalogoEnLocal();
    }
    if (this.modoElementoCatalogo() !== 'none' && this.elementoFormularioTieneCambios()) {
      if (!this.elementoCatalogoFormularioValido()) {
        this.establecerError('Complete los datos del elemento antes de guardar.');
        return false;
      }
      if (!this.aplicarElementoEnLocal()) return false;
    }
    return this.guardarCambiosCatalogoPendientes(true);
  }

  private confirmacionMutacion(title: string, message: string, confirmLabel: string, icon: 'question' | 'warning' = 'question'): CatalogoMutationConfirmation {
    return { title, message, confirmLabel, icon };
  }

  private async confirmarOperacionCatalogo(options: { title: string; message: string; confirmLabel: string; confirmIcon: ActionIconName; confirmVariant?: 'primary' | 'danger' | 'success' }): Promise<CatalogoMutationConfirmation | null> {
    if (this.catalogoConfirmando || this.catalogoGuardando() || this.catalogosCargando() || this.catalogosEscrituraBloqueada()) return null;
    const seleccion = this.catalogoSeleccionado();
    const modo = this.modoCatalogo();
    const modoElemento = this.modoElementoCatalogo();
    const elemento = this.elementoCatalogoEditando();
    this.catalogoConfirmando = true;
    try {
      const confirmado = await this.confirmation.confirm({ ...options, cancelLabel: 'Cancelar' });
      if (!confirmado || this.catalogoGuardando() || this.catalogosCargando() || this.catalogosEscrituraBloqueada()
          || seleccion !== this.catalogoSeleccionado() || modo !== this.modoCatalogo()
          || modoElemento !== this.modoElementoCatalogo() || elemento !== this.elementoCatalogoEditando()) return null;
      return this.confirmacionMutacion(options.title, options.message, options.confirmLabel, options.confirmVariant === 'danger' ? 'warning' : 'question');
    } finally {
      this.catalogoConfirmando = false;
    }
  }

  catalogoSeleccionadoCoincide(item: CatalogoBibliotecaCentralItem): boolean {
    const sel = this.catalogoSeleccionado();
    if (!sel) return false;
    if (sel.id === item.id) return true;
    return this.flujoCatalogosGobernado() && sel.codigo.trim().toUpperCase() === item.codigo.trim().toUpperCase();
  }

  catalogoNombreDuplicado(item: CatalogoBibliotecaCentralItem): boolean {
    if (!item.nombreValido) return false;
    const clave = normalizarBusquedaFormula(item.nombre);
    let coincidencias = 0;
    for (const candidate of this.catalogosFiltrados()) {
      if (candidate.nombreValido && normalizarBusquedaFormula(candidate.nombre) === clave) {
        coincidencias++;
        if (coincidencias > 1) return true;
      }
    }
    return false;
  }

  catalogoAclaracionHomonimo(item: CatalogoBibliotecaCentralItem): string | null {
    if (!this.catalogoNombreDuplicado(item)) return null;
    return item.rolSemantico === 'CALCULO' ? 'Referencia de cálculo' : 'Opciones del formulario';
  }

  catalogoMuestraClaveFuncional(catalogo: CatalogoBibliotecaCentralItem): boolean {
    return catalogo.rolSemantico === 'CALCULO'
      && catalogo.elementosMaestro.some(el => el.codigo.trim().toLowerCase() !== el.valor.trim().toLowerCase());
  }

  tipoDatoLegible(tipo: string | null | undefined): string {
    const map: Record<string, string> = {
      DECIMAL: 'Decimal',
      INTEGER: 'Entero',
      BOOLEAN: 'Sí o no',
      TEXT: 'Texto',
      DATE: 'Fecha'
    };
    const key = (tipo ?? '').trim().toUpperCase();
    return map[key] ?? (tipo ?? '');
  }

  formulaDescripcionFuncional(item: FormulaDto): string | null {
    const desc = (item.descripcion ?? '').trim();
    if (!desc || /traducción semántica segura|matriz consolidada!/i.test(desc)) return null;
    return desc;
  }

  etiquetaCampoUso(campoClave: string): string {
    return MATRIX_FIELDS.find(field => field.key === campoClave)?.label ?? '';
  }

  abrirDetalleFormula(version: FormulaVersionDto): void {
    const master = this.formulaSeleccionada();
    if (!master) return;
    const target: VersionDetailView = {
      tipo: 'FORMULA', versionId: version.id, codigo: master.codigo, nombre: master.nombre, descripcion: master.descripcion ?? null,
      categoria: null,
      version: version.version, estado: version.estado,
      vigencia: this.etiquetaVigenciaVersion(version, this.formulaVersiones(), master.estado === 'ACTIVE'),
      formula: version, funcion: null, parametro: null, catalogo: null, argumentos: [], argumentosError: null, publicacion: null, publicacionError: null,
      usosFormula: this.formulaUsages().filter(usage => usage.formulaVersionId === version.id), usosRecurso: [],
      usosRecursoVerificados: true, usosRecursoError: null,
      usosFormularioVerificados: false, usosFormularioError: null,
      cargando: true, error: null
    };
    this.cargarDetalleVersion(target, this.config.obtenerDetallePublicacion('FORMULA', version.id),
      this.cargarRelacionesFormulaVersion(master.id, version.id));
  }

  abrirDetalleFuncion(version: FuncionVersionDto): void {
    const master = this.funcionSeleccionada();
    if (!master) return;
    const usosRecursoVerificados = this.funcionUsagesVerificadas();
    const usosRecurso = this.funcionUsages().filter(usage => usage.recursoVersionId === version.id);
    const relaciones = this.cargarRelacionesRecursoVersion('FUNCTION', master.id, version.id, this.funcionUsages(), usosRecursoVerificados);
    const target: VersionDetailView = {
      tipo: 'FUNCTION', versionId: version.id, codigo: master.codigo, nombre: master.nombre, descripcion: master.descripcion ?? null,
      categoria: master.categoria ?? null,
      version: version.version, estado: version.estado,
      vigencia: this.etiquetaVigenciaVersion(version, this.funcionVersiones(), master.estado === 'ACTIVE'),
      formula: null, funcion: version, parametro: null, catalogo: null, argumentos: [], argumentosError: null, publicacion: null, publicacionError: null,
      usosFormula: [], usosRecurso,
      usosRecursoVerificados, usosRecursoError: this.funcionUsagesError(),
      usosFormularioVerificados: false, usosFormularioError: null,
      cargando: true, error: null
    };
    const seq = ++this.solicitudVersionDetalleSeq;
    let publicacionError: string | null = null;
    let argumentosError: string | null = null;
    this.detalleVersion.set(target);
    forkJoin({
      publicacion: this.config.obtenerDetallePublicacion('FUNCTION', version.id).pipe(catchError(error => {
        publicacionError = this.mensajeError(error, 'No se pudieron verificar las dependencias de esta versión.');
        return of(null);
      })),
      argumentos: this.config.listarFuncionArgumentos(version.id).pipe(catchError(error => {
        argumentosError = this.mensajeError(error, 'No se pudieron consultar los argumentos de esta versión.');
        return of([] as FuncionArgumentoDto[]);
      })),
      relaciones
    }).subscribe({
      next: data => {
        if (seq !== this.solicitudVersionDetalleSeq) return;
        this.detalleVersion.set({ ...target, publicacion: data.publicacion, publicacionError, argumentos: data.argumentos, argumentosError,
          usosRecurso: data.relaciones.usosRecurso,
          usosRecursoVerificados: !data.relaciones.usosRecursoError,
          usosRecursoError: data.relaciones.usosRecursoError,
          usosFormula: data.relaciones.usosFormulario,
          usosFormularioVerificados: !data.relaciones.usosRecursoError && !data.relaciones.usosFormularioError,
          usosFormularioError: data.relaciones.usosFormularioError, cargando: false });
        if (publicacionError || argumentosError || data.relaciones.usosRecursoError || data.relaciones.usosFormularioError) this.notificarErrorDetalleVersion();
      },
      error: error => { if (seq === this.solicitudVersionDetalleSeq) this.detalleVersion.set({ ...target, cargando: false, error: this.mensajeError(error, 'No se pudo consultar la versión exacta de la función.') }); }
    });
  }

  abrirDetalleParametro(version: ParametroVersionDto): void {
    const master = this.parametroSeleccionado();
    if (!master) return;
    const usosRecursoVerificados = this.parametroUsagesVerificadas();
    const usosRecurso = this.parametroUsages().filter(usage => usage.recursoVersionId === version.id);
    const relaciones = this.cargarRelacionesRecursoVersion('PARAMETER', master.id, version.id, this.parametroUsages(), usosRecursoVerificados);
    const target: VersionDetailView = {
      tipo: 'PARAMETER', versionId: version.id, codigo: master.codigo, nombre: master.nombre, descripcion: master.descripcion ?? null,
      categoria: null,
      version: version.version, estado: version.estado,
      vigencia: this.etiquetaVigenciaVersion(version, this.parametroVersiones(), master.estado === 'ACTIVE'),
      formula: null, funcion: null, parametro: version, catalogo: null, argumentos: [], argumentosError: null, publicacion: null, publicacionError: null,
      usosFormula: [], usosRecurso,
      usosRecursoVerificados, usosRecursoError: this.parametroUsagesError(),
      usosFormularioVerificados: false, usosFormularioError: null,
      cargando: true, error: null
    };
    this.cargarDetalleVersion(target, this.config.obtenerDetallePublicacion('PARAMETER', version.id), relaciones);
  }

  private cargarDetalleVersion(target: VersionDetailView, request: Observable<PublicacionRecursoDetalleDto>,
    relaciones: Observable<VersionRelationsView> = of({
      usosRecurso: target.usosRecurso, usosFormulario: target.usosFormula,
      usosRecursoError: target.usosRecursoError, usosFormularioError: target.usosFormularioError
    })): void {
    const seq = ++this.solicitudVersionDetalleSeq;
    let publicacionError: string | null = null;
    this.detalleVersion.set(target);
    forkJoin({
      publicacion: request.pipe(catchError(error => {
        publicacionError = this.mensajeError(error, 'No se pudieron verificar las dependencias de esta versión.');
        return of(null);
      })),
      relaciones
    }).subscribe({
      next: data => {
        if (seq !== this.solicitudVersionDetalleSeq) return;
        this.detalleVersion.set({ ...target, publicacion: data.publicacion, publicacionError,
          usosRecurso: data.relaciones.usosRecurso,
          usosRecursoVerificados: !data.relaciones.usosRecursoError,
          usosRecursoError: data.relaciones.usosRecursoError,
          usosFormula: data.relaciones.usosFormulario,
          usosFormularioVerificados: !data.relaciones.usosRecursoError
            && (target.usosFormularioVerificados || !data.relaciones.usosFormularioError),
          usosFormularioError: data.relaciones.usosFormularioError, cargando: false });
        if (publicacionError || data.relaciones.usosRecursoError || data.relaciones.usosFormularioError) this.notificarErrorDetalleVersion();
      },
      error: error => {
        if (seq !== this.solicitudVersionDetalleSeq) return;
        this.detalleVersion.set({ ...target, publicacionError: this.mensajeError(error, 'No se pudieron verificar las dependencias de esta versión.'), cargando: false });
        this.notificarErrorDetalleVersion();
      }
    });
  }

  abrirDetalleCatalogo(catalogo: CatalogoBibliotecaCentralItem): void {
    this.cerrarDetalleVersion();
    this.detalleVersion.set({
      tipo: 'CATALOG', versionId: catalogo.id, codigo: catalogo.codigo,
      nombre: catalogo.nombreValido ? catalogo.nombre : '', descripcion: null,
      categoria: catalogo.etiquetaFinalidad, version: catalogo.version,
      estado: this.catalogoEstadoEtiqueta(catalogo), vigencia: '',
      formula: null, funcion: null, parametro: null, catalogo,
      argumentos: [], argumentosError: null, publicacion: null, publicacionError: null,
      usosFormula: [],
      usosRecurso: this.catalogoUsages().filter(usage => usage.recursoVersionId === catalogo.id
        && (usage.revisionCatalogoId ?? null) === (catalogo.revisionCatalogoId ?? null)),
      usosRecursoVerificados: this.catalogoUsagesVerificadas(), usosRecursoError: this.catalogoUsagesError(),
      usosFormularioVerificados: false, usosFormularioError: null,
      cargando: false, error: null
    });
  }

  private notificarErrorDetalleVersion(): void {
    void this.notification.notify({
      title: 'No se pudo cargar toda la información',
      message: 'Intente consultar la versión nuevamente. La información no verificada se mantiene fuera del detalle.',
      icon: 'error'
    });
  }

  cerrarDetalleVersion(): void {
    this.solicitudVersionDetalleSeq++;
    this.detalleVersion.set(null);
  }

  nombreDependencia(dependencia: { tipo?: string; codigo?: string; nombreFuncional?: string | null }): string {
    return dependencia.nombreFuncional?.trim()
      || this.nombreMaestroCalculo(dependencia.tipo, dependencia.codigo)
      || '';
  }

  nombreUsoRecurso(uso: RecursoCalculoUsoDto): string {
    if (uso.consumidorTipo === 'FORMULARIO') {
      return uso.familiaNombre?.trim() || '';
    }
    return uso.consumidorNombre?.trim() || this.nombreMaestroCalculo(uso.consumidorTipo, uso.consumidorCodigo) || '';
  }

  usosRecursoVersion(detalle: VersionDetailView): RecursoCalculoUsoDto[] {
    const versionesFormulaEnFormularios = detalle.usosFormularioVerificados && !detalle.usosFormularioError
      ? new Set(detalle.usosFormula.map(uso => uso.formulaVersionId))
      : null;

    return detalle.usosRecurso.filter(uso => {
      if (uso.consumidorTipo.trim().toUpperCase() === 'FORMULARIO') return false;
      if (uso.consumidorTipo.trim().toUpperCase() !== 'FORMULA' || !versionesFormulaEnFormularios) return true;
      return !versionesFormulaEnFormularios.has(uso.consumidorVersionId);
    });
  }

  private cargarRelacionesRecursoVersion(
    tipo: 'FUNCTION' | 'PARAMETER',
    masterId: number,
    versionId: number,
    usosCache: RecursoCalculoUsoDto[],
    cacheVerificada: boolean
  ): Observable<VersionRelationsView> {
    const fuente = cacheVerificada ? of(usosCache) : this.config.listarRecursoUsages(tipo, masterId);
    return fuente.pipe(
      map(usos => usos.filter(uso => uso.recursoVersionId === versionId)),
      switchMap(usosRecurso => this.usosFormularioPorDependencias(usosRecurso).pipe(
        map(usosFormulario => ({ usosRecurso, usosFormulario, usosRecursoError: null, usosFormularioError: null })),
        catchError(error => of({
          usosRecurso,
          usosFormulario: [],
          usosRecursoError: null,
          usosFormularioError: this.mensajeError(error, 'No se pudieron verificar los usos en formularios de esta versión.')
        }))
      )),
      catchError(error => of({
        usosRecurso: [],
        usosFormulario: [],
        usosRecursoError: this.mensajeError(error, 'No se pudieron verificar los usos de esta versión.'),
        usosFormularioError: null
      }))
    );
  }

  private cargarRelacionesFormulaVersion(formulaId: number, versionId: number): Observable<VersionRelationsView> {
    const fuente = this.formulaUsagesVerificadas() ? of(this.formulaUsages()) : this.config.listarFormulaUsages(formulaId);
    return fuente.pipe(
      map(usos => ({
        usosRecurso: [],
        usosFormulario: usos.filter(uso => uso.formulaVersionId === versionId),
        usosRecursoError: null,
        usosFormularioError: null
      })),
      catchError(error => of({
        usosRecurso: [],
        usosFormulario: [],
        usosRecursoError: null,
        usosFormularioError: this.mensajeError(error, 'No se pudieron verificar los usos en formularios de esta versión.')
      }))
    );
  }

  private usosFormularioPorDependencias(usos: RecursoCalculoUsoDto[]): Observable<FormulaUsageDto[]> {
    return from(this.recolectarUsosFormulario(usos));
  }

  private async recolectarUsosFormulario(usos: RecursoCalculoUsoDto[]): Promise<FormulaUsageDto[]> {
    const versionesFormulaPorId = new Map<number, Set<number>>();
    const usosRecursoPorMaestro = new Map<string, Promise<RecursoCalculoUsoDto[]>>();
    const versionesRecursoVisitadas = new Set<string>();
    let pendientes = [...usos];

    while (pendientes.length > 0) {
      const siguientes: RecursoCalculoUsoDto[] = [];
      for (const uso of pendientes) {
        const tipo = uso.consumidorTipo.trim().toUpperCase();
        const codigo = uso.consumidorCodigo.trim().toUpperCase();
        if (tipo === 'FORMULA') {
          const formula = this.formulas().find(item => item.codigo.trim().toUpperCase() === codigo);
          if (!formula) throw new Error('No se pudo resolver una fórmula relacionada con esta versión.');
          const versiones = versionesFormulaPorId.get(formula.id) ?? new Set<number>();
          versiones.add(uso.consumidorVersionId);
          versionesFormulaPorId.set(formula.id, versiones);
          continue;
        }
        if (tipo !== 'FUNCTION' && tipo !== 'PARAMETER') continue;

        const versionKey = `${tipo}:${uso.consumidorVersionId}`;
        if (versionesRecursoVisitadas.has(versionKey)) continue;
        versionesRecursoVisitadas.add(versionKey);
        const maestro = tipo === 'FUNCTION'
          ? this.funciones().find(item => item.codigo.trim().toUpperCase() === codigo)
          : this.parametros().find(item => item.codigo.trim().toUpperCase() === codigo);
        if (!maestro) throw new Error('No se pudo resolver un recurso relacionado con esta versión.');

        const masterKey = `${tipo}:${maestro.id}`;
        let consulta = usosRecursoPorMaestro.get(masterKey);
        if (!consulta) {
          consulta = firstValueFrom(this.config.listarRecursoUsages(tipo, maestro.id));
          usosRecursoPorMaestro.set(masterKey, consulta);
        }
        const relaciones = await consulta;
        siguientes.push(...relaciones.filter(relacion => relacion.recursoVersionId === uso.consumidorVersionId));
      }
      pendientes = siguientes;
    }

    const grupos = await Promise.all([...versionesFormulaPorId].map(async ([formulaId, versionIds]) => {
      const relaciones = await firstValueFrom(this.config.listarFormulaUsages(formulaId));
      return relaciones.filter(relacion => versionIds.has(relacion.formulaVersionId));
    }));
    return [...new Map(grupos.flat().map(uso => [uso.id, uso])).values()];
  }

  nombreFormulaUso(uso: FormulaUsageDto): string {
    return uso.formulaNombre?.trim()
      || this.formulas().find(item => item.codigo.trim().toUpperCase() === uso.formulaCodigo.trim().toUpperCase())?.nombre?.trim()
      || '';
  }

  nombreCampoUso(uso: FormulaUsageDto): string {
    return uso.campoNombre?.trim()
      || MATRIX_FIELDS.find(field => field.key === uso.campoClave)?.label
      || '';
  }

  private nombreMaestroCalculo(tipo: string | null | undefined, codigo: string | null | undefined): string | null {
    const key = codigo?.trim().toUpperCase();
    if (!key) return null;
    switch ((tipo ?? '').trim().toUpperCase()) {
      case 'FORMULA': {
        const item = this.formulas().find(formula => formula.codigo.trim().toUpperCase() === key);
        return item ? this.formulaNombreVisible(item) : null;
      }
      case 'FUNCTION': {
        const item = this.funciones().find(funcion => funcion.codigo.trim().toUpperCase() === key);
        return item ? this.funcionNombreVisible(item) : null;
      }
      case 'PARAMETER': return this.parametros().find(item => item.codigo.trim().toUpperCase() === key)?.nombre?.trim() || null;
      case 'CATALOG': {
        const item = this.catalogosBiblioteca().find(catalogo => catalogo.codigo.trim().toUpperCase() === key);
        return item ? this.catalogoNombreVisibleActual(item) : null;
      }
      default: return null;
    }
  }

  funcionNombreVisible(item: FuncionDto): string {
    const codigo = item.codigo.trim();
    const nombre = (item.nombre ?? '').trim();
    if (nombre && nombre.toUpperCase() !== codigo.toUpperCase()) return nombre;
    const nombres: Record<string, string> = {
      IF: 'Condicional (IF)',
      IFERROR: 'Control de error (IFERROR)',
      ROUND: 'Redondeo (ROUND)',
      ROUNDDOWN: 'Redondeo hacia abajo (ROUNDDOWN)',
      MAX: 'Máximo (MAX)',
      MIN: 'Mínimo (MIN)',
      MOD: 'Residuo (MOD)',
      OR: 'Disyunción lógica (OR)',
      AND: 'Conjunción lógica (AND)',
      LOOKUP: 'Consulta en catálogo (LOOKUP)'
    };
    return nombres[codigo.toUpperCase()] ?? (nombre || codigo);
  }

  funcionDescripcionFuncional(item: FuncionDto): string | null {
    const desc = (item.descripcion ?? '').trim();
    if (!desc || /allowlist|handler|\bdsl\b/i.test(desc)) return null;
    return desc;
  }

  funcionTipoLegible(tipo: string): string {
    return tipo === 'NATIVE' ? 'Nativa' : tipo === 'COMPOSITE' ? 'Compuesta' : tipo;
  }

  funcionResumenVersion(version: FuncionVersionDto): string {
    const tipo = this.funcionTipoLegible(version.tipo);
    const rango = (version.maxArity === null || version.maxArity === undefined)
      ? (version.minArity === 1 ? 'al menos 1 argumento' : `al menos ${version.minArity} argumentos`)
      : version.minArity === version.maxArity
        ? (version.minArity === 1 ? '1 argumento' : `${version.minArity} argumentos`)
        : `de ${version.minArity} a ${version.maxArity} argumentos`;
    return `Función ${tipo.toLowerCase()} · v${version.version} · ${rango}`;
  }

  metodologiaNombreVisible(met: MetodologiaFormulario): string {
    return met.codigo.toUpperCase().startsWith('MATRIZ_RIESGOS_LAFT')
      ? 'Matriz de Riesgos LA/FT'
      : 'Metodología vigente';
  }

  reglaPresentacion(regla: { codigo: string; version: string; algoritmoId: string }): {
    nombre: string;
    proposito: string;
    enfoque: string | null;
  } {
    const codigo = regla.codigo.trim().toUpperCase();
    const algoritmo = regla.algoritmoId.trim().toUpperCase();
    if (codigo === 'CALCULO_VRI_VRR') {
      return {
        nombre: 'Cálculo del riesgo inherente y residual',
        proposito: 'Calcula el valor del riesgo inherente (VRI), la efectividad total ponderada de controles y el valor del riesgo residual (VRR) conforme a la metodología vigente.',
        enfoque: algoritmo === 'MATRICES_VRI_ADITIVO_1_9'
          ? 'Escala aditiva de riesgo (1 a 9) con ponderación de controles'
          : null
      };
    }
    return {
      nombre: 'Regla de cálculo configurada',
      proposito: 'Regla declarada por la metodología vigente.',
      enfoque: null
    };
  }

  private sincronizarSeleccionCatalogo(): void {
    const seleccionado = this.catalogoSeleccionado();
    if (!seleccionado) return;
    const visibles = this.catalogosFiltrados();
    const coincide = visibles.some(item =>
      item.id === seleccionado.id
      || (this.flujoCatalogosGobernado() && item.codigo.trim().toUpperCase() === seleccionado.codigo.trim().toUpperCase())
    );
    if (!coincide) {
      this.cerrarDetalleCatalogo();
    }
  }

  snapshotsSoloMetodologia(): string[] {
    const snaps = this.metodologia()?.catalogos ?? [];
    if (snaps.length === 0) return [];
    const fisicos = new Set(this.catalogosBiblioteca().map(item => item.codigo.trim().toUpperCase()));
    return snaps.map(item => item.codigo).filter(code => !fisicos.has(code.trim().toUpperCase()));
  }

  cambiarInactivas(): void { this.cargar(); }

  formulasFiltradas(): FormulaDto[] {
    const q = normalizarBusquedaFormula(this.busqueda());
    if (!q) return this.formulas();
    return this.formulas().filter(item => [
      item.codigo,
      item.nombre,
      nombreFormulaLegible(item),
      item.descripcion ?? '',
      item.estado ?? '',
      item.referenciaInstitucional ? 'FI' : '',
      this.referenciaInstitucionalFormula(item)?.field.label ?? ''
    ].some(value => normalizarBusquedaFormula(value).includes(q)));
  }
  referenciaInstitucionalFormula(item: FormulaDto): { field: MatrixFieldContract; referencia: NonNullable<FormulaDto['referenciaInstitucional']> } | null {
    const referencia = item.referenciaInstitucional;
    if (!referencia) return null;
    const candidates = MATRIX_FIELDS.filter(field => field.key === referencia.targetField);
    if (candidates.length !== 1 || candidates[0].excelColumn !== referencia.excelColumn) return null;
    return { field: candidates[0], referencia };
  }
  referenciaInstitucionalSeleccionada(): ReturnType<ConfiguracionCalculoComponent['referenciaInstitucionalFormula']> {
    const selected = this.formulaSeleccionada();
    return selected ? this.referenciaInstitucionalFormula(selected) : null;
  }
  funcionesFiltradas(): FuncionDto[] { return this.filtrar(this.funciones()); }
  parametrosFiltrados(): ParametroDto[] { return this.filtrar(this.parametros()); }

  seleccionarFormula(item: FormulaDto): void {
    const seq = ++this.solicitudDetalleSeq;
    this.sincronizando.set(false);
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
    this.limpiarContextoPublicacion();
    this.formulaUsages.set([]);
    this.formulaUsagesVerificadas.set(false);
    this.preservarScrollMaster(() => {
      this.formulaSeleccionada.set(item);
      this.cerrarEditorFormulaSinLimpiarMensajes();
      this.modoFormulaMetadata.set(false);
      this.formulaMetadataTarget.set(null);
    });
    forkJoin({ versiones: this.config.listarFormulaVersiones(item.id, 'local'), usos: this.config.listarFormulaUsages(item.id) }).subscribe({
      next: data => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.formulaVersiones.set(data.versiones);
        this.formulaUsages.set(data.usos);
        this.formulaUsagesVerificadas.set(true);
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        const message = this.mensajeError(error, 'No se pudo cargar el detalle de la fórmula.');
        this.establecerError(message);
      }
    });
  }

  seleccionarFuncion(item: FuncionDto): void {
    const seq = ++this.solicitudDetalleSeq;
    this.sincronizando.set(false);
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
    this.limpiarContextoPublicacion();
    this.preservarScrollMaster(() => {
      this.funcionSeleccionada.set(item);
      this.cerrarEditorFuncionSinLimpiarMensajes();
      this.modoFuncionMetadata.set(false);
      this.funcionMetadataTarget.set(null);
    });
    this.funcionVersiones.set([]);
    this.funcionUsages.set([]);
    this.funcionUsagesError.set(null);
    this.funcionUsagesVerificadas.set(false);
    this.cargarUsagesRecurso('FUNCTION', item.id, seq);
    this.config.listarFuncionVersiones(item.id).subscribe({
      next: versiones => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.funcionVersiones.set(versiones);
        this.funcionArgumentos.set([]);
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.establecerError(this.mensajeError(error, 'No se pudo cargar el detalle de la función.'));
      }
    });
  }

  seleccionarFuncionVersion(item: FuncionVersionDto): void {
    if (this.operacionEnCurso()) return;
    const actual = this.funcionVersiones().find(version => version.id === item.id) ?? item;
    const maestroRetirado = this.funcionSeleccionada()?.estado === 'RETIRED';
    const seq = ++this.solicitudDetalleSeq;
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
    this.sincronizando.set(true);
    this.config.listarFuncionArgumentos(actual.id).subscribe({
      next: argumentos => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.sincronizando.set(false);
        this.funcionArgumentos.set(argumentos);
        const vigente = this.funcionVersiones().find(version => version.id === actual.id) ?? actual;
        this.funcionVersionEditando.set(!maestroRetirado && vigente.estado === 'DRAFT' ? vigente : null);
        if (!maestroRetirado && vigente.estado === 'DRAFT') {
          this.funcionForm = {
            codigo: this.funcionSeleccionada()?.codigo ?? '',
            nombre: this.funcionSeleccionada()?.nombre ?? '',
            descripcion: this.funcionSeleccionada()?.descripcion ?? '',
            categoria: this.funcionSeleccionada()?.categoria || 'CALCULO',
            tipo: vigente.tipo,
            tipoResultado: vigente.tipoResultado,
            handlerKey: vigente.handlerKey ?? '',
            definicionDsl: vigente.definicionDsl ?? '',
            minArity: vigente.minArity,
            maxArity: vigente.maxArity ?? null
          };
          this.funcionArgumentosForm = argumentos.map(argumento => ({
            posicion: argumento.posicion,
            codigo: argumento.codigo,
            nombre: argumento.nombre,
            tipo: argumento.tipo,
            requerido: argumento.requerido,
            variadic: argumento.variadic,
            valorDefaultJson: argumento.valorDefaultJson,
            descripcion: argumento.descripcion
          }));
          this.modoFuncion.set('edit');
        }
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.fallar(error, 'No se pudieron cargar los argumentos de la función.');
      }
    });
  }

  seleccionarParametro(item: ParametroDto): void {
    const seq = ++this.solicitudDetalleSeq;
    this.sincronizando.set(false);
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
    this.limpiarContextoPublicacion();
    this.preservarScrollMaster(() => {
      this.parametroSeleccionado.set(item);
      this.cerrarEditorParametroSinLimpiarMensajes();
      this.modoParametroMetadata.set(false);
      this.parametroMetadataTarget.set(null);
    });
    this.parametroVersiones.set([]);
    this.parametroUsages.set([]);
    this.parametroUsagesError.set(null);
    this.parametroUsagesVerificadas.set(false);
    this.cargarUsagesRecurso('PARAMETER', item.id, seq);
    this.config.listarParametroVersiones(item.id).subscribe({
      next: versiones => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.parametroVersiones.set(versiones);
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.establecerError(this.mensajeError(error, 'No se pudo cargar el detalle del parámetro.'));
      }
    });
  }

  seleccionarCatalogo(item: CatalogoBibliotecaCentralItem): Promise<void> {
    if (this.catalogoSeleccionado()?.id === item.id) return Promise.resolve();
    const decision = this.confirmarSalidaEditorSiNecesario();
    if (decision === true) {
      this.aplicarSeleccionCatalogo(item);
      return Promise.resolve();
    }
    return Promise.resolve(decision).then(permitido => {
      if (permitido) this.aplicarSeleccionCatalogo(item);
    });
  }

  private aplicarSeleccionCatalogo(item: CatalogoBibliotecaCentralItem): void {
    const seq = ++this.solicitudDetalleSeq;
    this.modoCatalogo.set('none');
    this.modoElementoCatalogo.set('none');
    this.elementoCatalogoEditando.set(null);
    this.catalogoEdicionLocal.set(null);
    this.limpiarContextoEditorCatalogo();
    this.limpiarMensajes();
    this.catalogoSeleccionado.set(item);
    this.catalogoUsages.set([]);
    this.catalogoUsagesCargando.set(false);
    this.catalogoUsagesVerificadas.set(false);
    this.catalogoUsagesError.set(null);
    this.cargarUsagesRecurso('CATALOG', item.id, seq);
  }

  private cargarUsagesRecurso(tipo: 'FUNCTION' | 'PARAMETER' | 'CATALOG', id: number, seq: number): void {
    if (tipo === 'FUNCTION') {
      this.funcionUsagesCargando.set(false);
      this.funcionUsagesError.set(null);
    } else if (tipo === 'PARAMETER') {
      this.parametroUsagesCargando.set(false);
      this.parametroUsagesError.set(null);
    } else {
      this.catalogoUsagesCargando.set(false);
      this.catalogoUsagesError.set(null);
    }
    if (tipo === 'FUNCTION') this.funcionUsagesCargando.set(true);
    if (tipo === 'PARAMETER') this.parametroUsagesCargando.set(true);
    if (tipo === 'CATALOG') this.catalogoUsagesCargando.set(true);
    this.config.listarRecursoUsages(tipo, id).subscribe({
      next: usos => {
        if (seq !== this.solicitudDetalleSeq) return;
        if (tipo === 'FUNCTION') { this.funcionUsages.set(usos); this.funcionUsagesCargando.set(false); this.funcionUsagesVerificadas.set(true); }
        if (tipo === 'PARAMETER') { this.parametroUsages.set(usos); this.parametroUsagesCargando.set(false); this.parametroUsagesVerificadas.set(true); }
        if (tipo === 'CATALOG') { this.catalogoUsages.set(usos); this.catalogoUsagesCargando.set(false); this.catalogoUsagesVerificadas.set(true); }
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        const message = this.mensajeError(error, `No se pudieron consultar los usos durables del ${tipo.toLowerCase()}.`);
        if (tipo === 'FUNCTION') { this.funcionUsagesCargando.set(false); this.funcionUsagesVerificadas.set(false); this.funcionUsagesError.set(message); }
        if (tipo === 'PARAMETER') { this.parametroUsagesCargando.set(false); this.parametroUsagesVerificadas.set(false); this.parametroUsagesError.set(message); }
        if (tipo === 'CATALOG') { this.catalogoUsagesCargando.set(false); this.catalogoUsagesVerificadas.set(false); this.catalogoUsagesError.set(message); }
      }
    });
  }

  cerrarDetalleCatalogo(): Promise<void> {
    const decision = this.confirmarSalidaEditorSiNecesario();
    if (decision === true) {
      this.aplicarCierreDetalleCatalogo();
      return Promise.resolve();
    }
    return Promise.resolve(decision).then(permitido => {
      if (permitido) this.aplicarCierreDetalleCatalogo();
    });
  }

  private aplicarCierreDetalleCatalogo(): void {
    this.modoCatalogo.set('none');
    this.modoElementoCatalogo.set('none');
    this.elementoCatalogoEditando.set(null);
    this.catalogoEdicionLocal.set(null);
    this.limpiarContextoEditorCatalogo();
    this.catalogoSeleccionado.set(null);
  }

  prepararNuevoCatalogo(): void {
    if (!this.flujoCatalogosGobernado() || this.catalogosEscrituraBloqueada() || this.catalogoGuardando()) return;
    this.limpiarMensajes();
    this.modoElementoCatalogo.set('none');
    this.elementoCatalogoEditando.set(null);
    this.catalogoEdicionLocal.set(null);
    this.catalogoForm = { codigo: '', nombre: '', rolSemantico: 'CAPTURA' };
    this.catalogoFormularioInicial = { ...this.catalogoForm };
    this.elementoCatalogoFormularioInicial = null;
    this.modoCatalogo.set('create');
  }

  editarCatalogoBorrador(): void {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoPuedeAbrirEditor(sel)) return;
    const local = this.asegurarEdicionLocal(sel);
    this.limpiarMensajes();
    this.modoElementoCatalogo.set('none');
    this.elementoCatalogoEditando.set(null);
    this.catalogoForm = { codigo: sel.codigo, nombre: local.nombre, rolSemantico: local.rolSemantico };
    this.catalogoFormularioInicial = { ...this.catalogoForm };
    this.elementoCatalogoFormularioInicial = null;
    this.modoCatalogo.set('edit');
  }

  async cancelarEdicionCatalogo(): Promise<void> {
    if (!(await this.confirmarSalidaEditorSiNecesario())) return;
    this.modoCatalogo.set('none');
    this.limpiarContextoEditorCatalogo();
    this.limpiarMensajes();
  }

  catalogoFormularioValido(): boolean {
    const nombreValido = this.catalogoForm.nombre.trim().length > 0 && this.catalogoForm.nombre.trim().length <= 150;
    if (this.modoCatalogo() === 'create') {
      return this.catalogoForm.codigo.trim().length > 0 && this.catalogoForm.codigo.trim().length <= 50 && nombreValido;
    }
    return nombreValido;
  }

  private aplicarCabeceraCatalogoEnLocal(): void {
    const sel = this.catalogoSeleccionado();
    if (!sel) return;
    const local = this.asegurarEdicionLocal(sel);
    local.nombre = this.catalogoForm.nombre.trim();
    local.rolSemantico = (this.catalogoForm.rolSemantico.trim() || 'CAPTURA').toUpperCase();
    this.catalogoEdicionLocal.set(local);
    this.modoCatalogo.set('none');
    this.limpiarContextoEditorCatalogo();
  }

  private async ejecutarCreacionCatalogoAsync(omitirConfirmacion = false): Promise<boolean> {
    const rol = this.catalogoForm.rolSemantico.trim() || null;
    const codigo = this.catalogoForm.codigo.trim().toUpperCase();
    const nombre = this.catalogoForm.nombre.trim();
    const confirmation = omitirConfirmacion
      ? this.confirmacionMutacion('Crear borrador de catálogo', `Se creará el borrador «${codigo}» sin publicar cambios automáticamente.`, 'Guardar cambios')
      : await this.confirmarOperacionCatalogo({
          title: 'Crear borrador de catálogo',
          message: `Se creará el borrador «${codigo}» sin publicar cambios automáticamente.`,
          confirmLabel: 'Guardar cambios',
          confirmIcon: 'save',
          confirmVariant: 'primary'
        });
    if (!confirmation || this.catalogoGuardando()) return false;
    this.catalogoGuardando.set(true);
    try {
      const nuevoId = await firstValueFrom(this.catalogosService.crearMatriz(codigo, nombre, rol, confirmation));
      this.catalogoGuardando.set(false);
      if (!Number.isInteger(nuevoId) || nuevoId <= 0) {
        this.fallar(null, 'No se pudo crear el borrador del catálogo.', undefined, 'error');
        return false;
      }
      this.modoCatalogo.set('none');
      this.limpiarContextoEditorCatalogo();
      return await this.recargarCatalogosAutoritativoAsync(nuevoId, 'Borrador de catálogo creado correctamente.');
    } catch (error) {
      this.catalogoGuardando.set(false);
      this.fallar(error, 'No se pudo crear el borrador del catálogo.', undefined, 'error');
      return false;
    }
  }

  async guardarCatalogo(): Promise<void> {
    if (!this.flujoCatalogosGobernado() || this.catalogosEscrituraBloqueada() || this.catalogoGuardando() || !this.catalogoFormularioValido()) return;
    this.limpiarMensajes();
    if (this.modoCatalogo() === 'create') {
      await this.ejecutarCreacionCatalogoAsync(false);
      return;
    }
    if (this.modoCatalogo() !== 'edit') return;
    if (!this.catalogoFormularioTieneCambios()) {
      this.modoCatalogo.set('none');
      this.limpiarContextoEditorCatalogo();
      return;
    }
    this.aplicarCabeceraCatalogoEnLocal();
  }

  prepararNuevoElementoCatalogo(): void {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoPuedeAbrirEditor(sel)) return;
    const visibles = this.catalogoElementosVisibles(sel);
    this.limpiarMensajes();
    const siguienteOrden = visibles.reduce((max, el) => Math.max(max, el.orden), 0) + 1;
    this.elementoCatalogoEditando.set(null);
    this.elementoCatalogoForm = { codigo: '', valor: '', orden: siguienteOrden, activo: true };
    this.elementoCatalogoFormularioInicial = { ...this.elementoCatalogoForm };
    this.catalogoFormularioInicial = null;
    this.modoElementoCatalogo.set('create');
  }

  editarElementoCatalogo(el: ElementoCatalogoMatrices): void {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoPuedeAbrirEditor(sel)) return;
    const visibles = this.catalogoElementosVisibles(sel);
    const editable = visibles.find(item => item.codigo.trim().toUpperCase() === el.codigo.trim().toUpperCase());
    if (!editable) { this.establecerError('No se encontró el elemento por su código estable.'); return; }
    this.limpiarMensajes();
    this.elementoCatalogoEditando.set(editable);
    this.elementoCatalogoForm = { codigo: editable.codigo, valor: editable.valor, orden: editable.orden, activo: editable.activo };
    this.elementoCatalogoFormularioInicial = { ...this.elementoCatalogoForm };
    this.catalogoFormularioInicial = null;
    this.modoElementoCatalogo.set('edit');
  }

  async cancelarEdicionElementoCatalogo(): Promise<void> {
    if (this.modoElementoCatalogo() !== 'none' && this.elementoFormularioTieneCambios()) {
      if (!(await this.confirmarSalidaEditorSiNecesario())) return;
    }
    this.modoElementoCatalogo.set('none');
    this.elementoCatalogoEditando.set(null);
    this.limpiarContextoEditorCatalogo();
    this.limpiarMensajes();
  }

  elementoCatalogoFormularioValido(): boolean {
    const valorValido = this.elementoCatalogoForm.valor.trim().length > 0 && this.elementoCatalogoForm.valor.trim().length <= 255;
    const ordenValido = Number.isInteger(Number(this.elementoCatalogoForm.orden)) && Number(this.elementoCatalogoForm.orden) >= 1;
    if (this.modoElementoCatalogo() === 'create') {
      return this.elementoCatalogoForm.codigo.trim().length > 0 && this.elementoCatalogoForm.codigo.trim().length <= 50 && valorValido && ordenValido;
    }
    return valorValido && ordenValido;
  }

  private normalizarOrdenesLocales(elementos: ElementoCatalogoCambioDto[]): ElementoCatalogoCambioDto[] {
    let seq = 1;
    return elementos.map(el => el.eliminar ? { ...el } : { ...el, orden: seq++ });
  }

  private aplicarElementoEnLocal(): boolean {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoPuedeAbrirEditor(sel) || !this.elementoCatalogoFormularioValido()) return false;
    const local = this.asegurarEdicionLocal(sel);
    const ordenSolicitado = Number(this.elementoCatalogoForm.orden);
    const valor = this.elementoCatalogoForm.valor.trim();
    const activo = this.elementoCatalogoForm.activo;

    if (this.modoElementoCatalogo() === 'create') {
      const codigo = this.elementoCatalogoForm.codigo.trim().toUpperCase();
      if (local.elementos.some(e => !e.eliminar && e.codigo.trim().toUpperCase() === codigo)) {
        this.establecerError(`Ya existe un elemento con la clave «${codigo}» en este catálogo.`);
        return false;
      }
      const visibles = local.elementos.filter(e => !e.eliminar);
      const eliminados = local.elementos.filter(e => e.eliminar);
      const insertAt = Math.max(0, Math.min(ordenSolicitado - 1, visibles.length));
      visibles.splice(insertAt, 0, { id: null, codigo, valor, orden: ordenSolicitado, activo: true, eliminar: false });
      local.elementos = [...this.normalizarOrdenesLocales(visibles), ...eliminados];
      this.catalogoEdicionLocal.set(local);
      this.modoElementoCatalogo.set('none');
      this.elementoCatalogoEditando.set(null);
      this.limpiarContextoEditorCatalogo();
      return true;
    }

    const editando = this.elementoCatalogoEditando();
    if (this.modoElementoCatalogo() === 'edit' && editando) {
      const visibles = local.elementos.filter(e => !e.eliminar);
      const eliminados = local.elementos.filter(e => e.eliminar);
      const idx = visibles.findIndex(e => e.codigo.trim().toUpperCase() === editando.codigo.trim().toUpperCase());
      if (idx < 0) {
        this.establecerError('No se encontró el elemento a actualizar en el estado local.');
        return false;
      }
      const actualizado = { ...visibles[idx], valor, activo };
      visibles.splice(idx, 1);
      const destino = Math.max(0, Math.min(ordenSolicitado - 1, visibles.length));
      visibles.splice(destino, 0, actualizado);
      local.elementos = [...this.normalizarOrdenesLocales(visibles), ...eliminados];
      this.catalogoEdicionLocal.set(local);
      this.modoElementoCatalogo.set('none');
      this.elementoCatalogoEditando.set(null);
      this.limpiarContextoEditorCatalogo();
      return true;
    }
    return false;
  }

  guardarElementoCatalogo(): void {
    const sel = this.catalogoSeleccionado();
    if (!this.catalogoPuedeAbrirEditor(sel) || this.catalogoGuardando() || !sel || !this.elementoCatalogoFormularioValido()) return;
    if (this.modoElementoCatalogo() === 'edit' && !this.elementoFormularioTieneCambios()) {
      this.modoElementoCatalogo.set('none');
      this.elementoCatalogoEditando.set(null);
      this.limpiarContextoEditorCatalogo();
      return;
    }
    this.limpiarMensajes();
    this.aplicarElementoEnLocal();
  }

  reordenarElementoCatalogo(el: ElementoCatalogoMatrices, delta: -1 | 1): void {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoPuedeAbrirEditor(sel) || this.catalogoGuardando()) return;
    const local = this.asegurarEdicionLocal(sel);
    const visibles = local.elementos.filter(item => !item.eliminar);
    const eliminados = local.elementos.filter(item => item.eliminar);
    const idx = visibles.findIndex(item => item.codigo.trim().toUpperCase() === el.codigo.trim().toUpperCase());
    const destino = idx + delta;
    if (idx < 0 || destino < 0 || destino >= visibles.length) return;
    const [movido] = visibles.splice(idx, 1);
    visibles.splice(destino, 0, movido);
    local.elementos = [...this.normalizarOrdenesLocales(visibles), ...eliminados];
    this.limpiarMensajes();
    this.catalogoEdicionLocal.set(local);
  }

  alternarEstadoElementoCatalogo(el: ElementoCatalogoMatrices): void {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoPuedeAbrirEditor(sel) || this.catalogoGuardando()) return;
    const local = this.asegurarEdicionLocal(sel);
    const idx = local.elementos.findIndex(item => !item.eliminar && item.codigo.trim().toUpperCase() === el.codigo.trim().toUpperCase());
    if (idx < 0) return;
    local.elementos[idx] = { ...local.elementos[idx], activo: !local.elementos[idx].activo };
    this.limpiarMensajes();
    this.catalogoEdicionLocal.set(local);
  }

  eliminarElementoCatalogoLocal(el: ElementoCatalogoMatrices): void {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoEsBorradorEditable(sel) || this.catalogoGuardando()) return;
    const local = this.asegurarEdicionLocal(sel);
    const visibles = local.elementos.filter(item => !item.eliminar);
    const eliminados = local.elementos.filter(item => item.eliminar);
    const idx = visibles.findIndex(item => item.codigo.trim().toUpperCase() === el.codigo.trim().toUpperCase());
    if (idx < 0) return;
    const [objetivo] = visibles.splice(idx, 1);
    if (objetivo.id !== null && objetivo.id > 0) {
      eliminados.push({ ...objetivo, eliminar: true });
    }
    local.elementos = [...this.normalizarOrdenesLocales(visibles), ...eliminados];
    this.limpiarMensajes();
    this.catalogoEdicionLocal.set(local);
  }

  descartarCambiosCatalogoPendientes(): void {
    this.catalogoEdicionLocal.set(null);
    this.modoCatalogo.set('none');
    this.modoElementoCatalogo.set('none');
    this.elementoCatalogoEditando.set(null);
    this.limpiarContextoEditorCatalogo();
    this.limpiarMensajes();
  }

  private recargarCatalogosAutoritativoAsync(seleccionarId: number, mensajeExito: string): Promise<boolean> {
    return new Promise<boolean>(resolve => {
      this.cargarCatalogosBiblioteca(seleccionarId, mensajeExito, true, cargado => {
        if (cargado && !this.catalogosError() && !this.catalogosEscrituraBloqueada()) {
          this.catalogoEdicionLocal.set(null);
          resolve(true);
        } else {
          resolve(false);
        }
      });
    });
  }

  async guardarCambiosCatalogoPendientes(omitirConfirmacion = false): Promise<boolean> {
    const sel = this.catalogoSeleccionado();
    const local = this.catalogoEdicionLocal();
    if (!sel || !local || local.catalogoId !== sel.id || !this.catalogoTieneCambiosPendientesLocales() || this.catalogoGuardando()) {
      return true;
    }
    const confirmation = omitirConfirmacion
      ? this.confirmacionMutacion('Guardar cambios del catálogo', `Se guardarán conjuntamente los cambios pendientes de «${local.nombre}».`, 'Guardar cambios')
      : await this.confirmarOperacionCatalogo({
          title: 'Guardar cambios del catálogo',
          message: `Se guardarán conjuntamente todos los cambios pendientes de «${local.nombre}» conservando su identidad y versión actual.`,
          confirmLabel: 'Guardar cambios',
          confirmIcon: 'save',
          confirmVariant: 'primary'
        });
    if (!confirmation || this.catalogoGuardando()) return false;

    const payload: GuardarCambiosCatalogoMatricesDto = {
      nombre: local.nombre.trim(),
      rolSemantico: local.rolSemantico.trim() || null,
      versionEsperada: sel.version,
      revisionTokenEsperado: sel.revisionToken ?? null,
      elementos: local.elementos.map(el => ({
        id: el.id,
        codigo: el.codigo.trim().toUpperCase(),
        valor: el.valor.trim(),
        orden: el.orden,
        activo: el.activo,
        eliminar: Boolean(el.eliminar)
      }))
    };

    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    try {
      const guardado = await firstValueFrom(this.catalogosService.guardarCambiosMatriz(sel.id, payload, confirmation));
      this.catalogoGuardando.set(false);
      if (!guardado || guardado.id !== sel.id) {
        this.fallar(null, 'No se pudo confirmar el guardado del catálogo.', undefined, 'error');
        return false;
      }
      return await this.recargarCatalogosAutoritativoAsync(sel.id, 'Cambios del catálogo guardados correctamente.');
    } catch (error) {
      this.catalogoGuardando.set(false);
      this.fallar(error, 'No se pudieron guardar los cambios del catálogo.', undefined, 'error');
      return false;
    }
  }

  async crearVersionCatalogo(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!this.catalogoAdmiteNuevaVersion(sel) || this.catalogoGuardando() || !sel) return;
    const versionConfirmation = await this.confirmarOperacionCatalogo({
      title: 'Crear nueva versión de catálogo',
      message: `Se creará un nuevo borrador versionado de «${sel.nombreValido ? sel.nombre : sel.codigo}» sin modificar la revisión publicada ni los formularios existentes.`,
      confirmLabel: 'Crear versión',
      confirmIcon: 'versions',
      confirmVariant: 'primary'
    });
    if (!versionConfirmation || this.catalogoGuardando()) return;
    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    this.catalogosService.crearVersionMatriz(sel.id, versionConfirmation).subscribe({
      next: nuevaId => {
        this.catalogoGuardando.set(false);
        if (!Number.isInteger(nuevaId) || nuevaId <= 0) {
          this.fallar(null, 'No se pudo crear una nueva versión del catálogo.', undefined, 'error');
          return;
        }
        this.cargarCatalogosBiblioteca(nuevaId, 'Nueva versión borrador creada correctamente.', true);
      },
      error: error => {
        this.catalogoGuardando.set(false);
        this.fallar(error, 'No se pudo crear una nueva versión del catálogo.', undefined, 'error');
      }
    });
  }

  async enviarCatalogoARevision(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!this.catalogoEsBorradorEditable(sel) || this.catalogoGuardando() || !sel) return;
    if (!sel.elementosMaestro.some(el => el.activo)) {
      this.establecerError('Agregue al menos un elemento activo antes de enviar el catálogo a revisión.');
      return;
    }
    const revisionConfirmation = await this.confirmarOperacionCatalogo({
      title: 'Enviar catálogo a revisión',
      message: `El borrador «${sel.nombreValido ? sel.nombre : sel.codigo}» pasará a estado En revisión y quedará listo para aprobación administrativa.`,
      confirmLabel: 'Enviar a revisión',
      confirmIcon: 'validate',
      confirmVariant: 'primary'
    });
    if (!revisionConfirmation || this.catalogoGuardando()) return;
    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    this.catalogosService.enviarRevisionMatriz(sel.id, 'Enviado a revisión desde Configuración de cálculo', revisionConfirmation).subscribe({
      next: ok => {
        this.catalogoGuardando.set(false);
        if (ok !== true) {
          this.fallar(null, 'No se pudo enviar el catálogo a revisión.', undefined, 'error');
          return;
        }
        this.cargarCatalogosBiblioteca(sel.id, 'Catálogo enviado a revisión correctamente.', true);
      },
      error: error => {
        this.catalogoGuardando.set(false);
        this.fallar(error, 'No se pudo enviar el catálogo a revisión.', undefined, 'error');
      }
    });
  }

  async devolverCatalogoABorrador(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.catalogoEnRevision(sel) || this.catalogoGuardando()) return;
    const confirmation = await this.confirmarOperacionCatalogo({
      title: 'Devolver catálogo a borrador',
      message: `«${sel.nombreValido ? sel.nombre : sel.codigo}» v${sel.version ?? '—'} regresará a borrador para permitir correcciones. Conservará su identidad, elementos y número de versión; no se alterará el catálogo vigente.`,
      confirmLabel: 'Devolver a borrador',
      confirmIcon: 'back',
      confirmVariant: 'primary'
    });
    if (!confirmation || this.catalogoGuardando() || this.catalogoSeleccionado() !== sel || !this.catalogoEnRevision(sel)) return;
    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    this.catalogosService.devolverBorradorMatriz(sel.id, 'Devuelto a borrador para correcciones desde Configuración de cálculo', confirmation, sel.version, sel.revisionToken).subscribe({
      next: ok => {
        this.catalogoGuardando.set(false);
        if (ok !== true) { this.fallar(null, 'No se pudo devolver el catálogo a borrador.', undefined, 'error'); return; }
        this.cargarCatalogosBiblioteca(sel.id, 'Catálogo devuelto a borrador correctamente.', true);
      },
      error: error => {
        this.catalogoGuardando.set(false);
        this.fallar(error, 'No se pudo devolver el catálogo a borrador.', undefined, 'error');
      }
    });
  }

  async aprobarCatalogo(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!sel || !this.esAdministrador() || !this.catalogoEnRevision(sel) || this.catalogoGuardando()) return;
    const approveConfirmation = await this.confirmarOperacionCatalogo({
      title: 'Aprobar y publicar catálogo',
      message: `Se aprobará y publicará «${sel.nombreValido ? sel.nombre : sel.codigo}» generando su revisión inmutable. Las versiones anteriores y formularios publicados permanecerán intactos.`,
      confirmLabel: 'Aprobar y publicar',
      confirmIcon: 'approve',
      confirmVariant: 'primary'
    });
    if (!approveConfirmation || this.catalogoGuardando()) return;
    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    this.catalogosService.aprobarMatriz(sel.id, 'Aprobado desde Configuración de cálculo', approveConfirmation).subscribe({
      next: ok => {
        this.catalogoGuardando.set(false);
        if (ok !== true) {
          this.fallar(null, 'No se pudo aprobar el catálogo.', undefined, 'error');
          return;
        }
        this.cargarCatalogosBiblioteca(sel.id, 'Catálogo aprobado y publicado correctamente.', true);
      },
      error: error => {
        this.catalogoGuardando.set(false);
        this.fallar(error, 'No se pudo aprobar el catálogo.', undefined, 'error');
      }
    });
  }

  async retirarCatalogo(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!this.catalogoAdmiteRetiro(sel) || this.catalogoGuardando() || !sel) return;
    const retireConfirmation = await this.confirmarOperacionCatalogo({
      title: 'Retirar catálogo lógicamente',
      message: `Se retirará lógicamente «${sel.nombreValido ? sel.nombre : sel.codigo}». No podrá asociarse a nuevos campos; el historial persistido se conserva intacto.`,
      confirmLabel: 'Retirar catálogo',
      confirmIcon: 'deactivate',
      confirmVariant: 'danger'
    });
    if (!retireConfirmation || this.catalogoGuardando()) return;
    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    this.catalogosService.retirarMatriz(sel.id, 'Retiro lógico desde Configuración de cálculo', retireConfirmation).subscribe({
      next: ok => {
        this.catalogoGuardando.set(false);
        if (ok !== true) {
          this.fallar(null, 'No se pudo retirar el catálogo.', undefined, 'error');
          return;
        }
        this.cargarCatalogosBiblioteca(null, 'Catálogo retirado lógicamente.', true);
      },
      error: error => {
        this.catalogoGuardando.set(false);
        this.fallar(error, 'No se pudo retirar el catálogo.', undefined, 'error');
      }
    });
  }

  async descartarBorradorCatalogo(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!this.catalogoEsBorradorEditable(sel) || this.catalogoGuardando() || !sel) return;
    const codigo = sel.codigo.trim().toUpperCase();
    const version = sel.version;
    const confirmation = await this.confirmarOperacionCatalogo({
      title: 'Descartar borrador de catálogo',
      message: `Se descartará el borrador «${sel.nombreValido ? sel.nombre : codigo}» v${version ?? '—'}. La revisión publicada, sus elementos, dependencias e historial permanecerán intactos.`,
      confirmLabel: 'Descartar borrador',
      confirmIcon: 'reject',
      confirmVariant: 'danger'
    });
    if (!confirmation || this.catalogoGuardando()) return;
    const current = this.catalogoSeleccionado();
    if (!current || current.id !== sel.id || current.codigo.trim().toUpperCase() !== codigo || current.version !== version || !this.catalogoEsBorradorEditable(current)) return;
    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    this.catalogosService.descartarBorradorMatriz(sel.id, `Descarte del borrador ${codigo} v${version ?? '—'} desde Configuración de cálculo`, confirmation).subscribe({
      next: ok => {
        this.catalogoGuardando.set(false);
        if (ok !== true) { this.fallar(null, 'No se pudo descartar el borrador del catálogo.', undefined, 'error'); return; }
        this.cargarCatalogosBiblioteca(null, 'Borrador de catálogo descartado; la revisión publicada permanece intacta.', true);
      },
      error: error => { this.catalogoGuardando.set(false); this.fallar(error, 'No se pudo descartar el borrador del catálogo.', undefined, 'error'); }
    });
  }

  async eliminarBorradorCatalogo(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!this.catalogoEsBorradorEditable(sel) || this.catalogoGuardando() || !sel) return;
    const codigo = sel.codigo.trim().toUpperCase();
    const version = sel.version;
    const confirmation = await this.confirmarOperacionCatalogo({
      title: 'Eliminar borrador de catálogo',
      message: `Se eliminará físicamente el borrador «${sel.nombreValido ? sel.nombre : codigo}» v${version ?? '—'} y sus elementos. La revisión publicada y el historial permanecerán intactos.`,
      confirmLabel: 'Eliminar borrador',
      confirmIcon: 'delete',
      confirmVariant: 'danger'
    });
    if (!confirmation || this.catalogoGuardando()) return;
    const current = this.catalogoSeleccionado();
    if (!current || current.id !== sel.id || current.version !== version || !this.catalogoEsBorradorEditable(current)) return;
    this.catalogoGuardando.set(true);
    this.limpiarMensajes();
    this.catalogosService.eliminarBorradorMatriz(sel.id, `Eliminación física del borrador ${codigo} v${version ?? '—'} desde Configuración de cálculo`, confirmation, sel.version, sel.revisionToken).subscribe({
      next: ok => {
        this.catalogoGuardando.set(false);
        if (ok !== true) { this.fallar(null, 'No se pudo eliminar el borrador del catálogo.', undefined, 'error'); return; }
        // The deleted DRAFT is no longer selectable. Prefer the existing
        // approved/legacy active version after an authoritative reload.
        const vigenteId = this.catalogosBiblioteca().find(item =>
          item.id !== sel.id
          && item.codigo.trim().toUpperCase() === codigo
          && item.activo
          && (item.estadoCodigo === 'APPROVED' || item.estadoCodigo === 'LEGACY_REVIEW'))?.id ?? null;
        this.aplicarCierreDetalleCatalogo();
        this.cargarCatalogosBiblioteca(vigenteId, 'Borrador de catálogo eliminado; la revisión publicada permanece intacta.', true);
      },
      error: error => { this.catalogoGuardando.set(false); this.fallar(error, 'No se pudo eliminar el borrador del catálogo.', undefined, 'error'); }
    });
  }

  async cambiarActivacionCatalogo(): Promise<void> {
    const sel = this.catalogoSeleccionado();
    if (!this.catalogoAdmiteActivacion(sel) || this.catalogoGuardando() || !sel || sel.estadoCodigo === 'RETIRED') return;
    const activar = !sel.activo;
    if (activar && !this.esAdministrador()) return;
    const confirmation = await this.confirmarOperacionCatalogo({
      title: activar ? 'Activar catálogo' : 'Desactivar catálogo',
      message: activar
        ? `Se activará «${sel.nombreValido ? sel.nombre : sel.codigo}» sin crear una revisión ni modificar su historial.`
        : `Se desactivará «${sel.nombreValido ? sel.nombre : sel.codigo}». Sus revisiones, dependencias e historial permanecerán intactos.`,
      confirmLabel: activar ? 'Activar catálogo' : 'Desactivar catálogo',
      confirmIcon: activar ? 'activate' : 'deactivate',
      confirmVariant: activar ? 'success' : 'danger'
    });
    if (!confirmation || this.catalogoGuardando()) return;
    const current = this.catalogoSeleccionado();
    if (!current || current.id !== sel.id || current.activo !== sel.activo) return;
    this.catalogoGuardando.set(true);
    const request = activar
      ? this.catalogosService.activarMatriz(sel.id, `Activación de ${sel.codigo}`, confirmation, sel.version, sel.revisionToken)
      : this.catalogosService.desactivarMatriz(sel.id, `Desactivación de ${sel.codigo}`, confirmation, sel.version, sel.revisionToken);
    request.subscribe({
      next: ok => { this.catalogoGuardando.set(false); if (ok !== true) { this.fallar(null, 'No se pudo cambiar la activación del catálogo.', undefined, 'error'); return; } this.cargarCatalogosBiblioteca(sel.id, activar ? 'Catálogo activado.' : 'Catálogo desactivado.', true); },
      error: error => { this.catalogoGuardando.set(false); this.fallar(error, 'No se pudo cambiar la activación del catálogo.', undefined, 'error'); }
    });
  }

  formulaPosicion(): string {
    return this.posicion(this.formulasFiltradas(), this.formulaSeleccionada());
  }

  funcionPosicion(): string {
    return this.posicion(this.funcionesFiltradas(), this.funcionSeleccionada());
  }

  parametroPosicion(): string {
    return this.posicion(this.parametrosFiltrados(), this.parametroSeleccionado());
  }

  navegarFormula(delta: -1 | 1): void {
    const items = this.formulasFiltradas();
    const next = this.siguienteIndice(items, this.formulaSeleccionada(), delta);
    if (next !== null) this.seleccionarFormula(items[next]);
  }

  navegarFuncion(delta: -1 | 1): void {
    const items = this.funcionesFiltradas();
    const next = this.siguienteIndice(items, this.funcionSeleccionada(), delta);
    if (next !== null) this.seleccionarFuncion(items[next]);
  }

  navegarParametro(delta: -1 | 1): void {
    const items = this.parametrosFiltrados();
    const next = this.siguienteIndice(items, this.parametroSeleccionado(), delta);
    if (next !== null) this.seleccionarParametro(items[next]);
  }

  puedeNavegar<T extends { id: number }>(items: T[], selected: T | null, delta: -1 | 1): boolean {
    return this.siguienteIndice(items, selected, delta) !== null;
  }

  cargarParametroVersion(version: ParametroVersionDto): void {
    if (this.operacionEnCurso() || this.parametroSeleccionado()?.estado === 'RETIRED') return;
    const vigente = this.parametroVersiones().find(item => item.id === version.id) ?? version;
    if (vigente.estado !== 'DRAFT') return;
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
    this.parametroVersionEditando.set(vigente);
    this.parametroForm = {
      codigo: this.parametroSeleccionado()?.codigo ?? '',
      nombre: this.parametroSeleccionado()?.nombre ?? '',
      descripcion: this.parametroSeleccionado()?.descripcion ?? '',
      tipo: vigente.tipo,
      valorEntero: vigente.valorEntero ?? null,
      valorDecimal: vigente.valorDecimal ?? null,
      valorBooleano: vigente.valorBooleano ?? null,
      valorTexto: vigente.valorTexto ?? '',
      valorFecha: vigente.valorFecha ?? ''
    };
    this.modoParametro.set('edit');
  }

  cargarFormulaVersion(version: FormulaVersionDto): void {
    if (this.operacionEnCurso() || this.formulaSeleccionada()?.estado === 'RETIRED') return;
    const vigente = this.formulaVersiones().find(item => item.id === version.id) ?? version;
    if (vigente.estado !== 'DRAFT') return;
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
    this.formulaForm = { codigo: this.formulaSeleccionada()?.codigo ?? '', nombre: this.formulaSeleccionada()?.nombre ?? '', descripcion: this.formulaSeleccionada()?.descripcion ?? '', expresion: vigente.expresion, tipoResultado: vigente.tipoResultado };
    this.formulaVersionEditando.set(vigente);
    this.modoFormula.set('edit');
  }

  cancelarEdicionFormula(): void {
    if (this.operacionEnCurso()) return;
    this.cerrarEditorFormulaSinLimpiarMensajes();
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
  }

  cancelarEdicionFuncion(): void {
    if (this.operacionEnCurso()) return;
    this.cerrarEditorFuncionSinLimpiarMensajes();
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
  }

  cancelarEdicionParametro(): void {
    if (this.operacionEnCurso()) return;
    this.cerrarEditorParametroSinLimpiarMensajes();
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
  }

  prepararEdicionFormulaMetadata(item = this.formulaSeleccionada()): void {
    if (!item || item.estado === 'RETIRED') return;
    this.formulaMetadataForm = { nombre: item.nombre, descripcion: item.descripcion ?? '', versionRow: item.versionRow };
    this.formulaMetadataTarget.set({ id: item.id, versionRow: item.versionRow });
    this.modoFormulaMetadata.set(true);
    this.modoFormula.set('none');
  }

  cancelarEdicionFormulaMetadata(): void {
    if (this.operacionEnCurso()) return;
    this.modoFormulaMetadata.set(false);
    this.formulaMetadataTarget.set(null);
  }

  formulaMetadataFormularioValido(): boolean {
    return this.formulaMetadataForm.nombre.trim().length > 0
      && this.formulaMetadataForm.nombre.trim().length <= 150
      && this.formulaMetadataForm.descripcion.trim().length <= 1000;
  }

  formulaNombreVisible(item: FormulaDto): string { return nombreFormulaLegible(item); }

  // Match the runtime default: the highest surviving PUBLISHED version.
  // Historical publications remain resolvable by explicit immutable pins.
  versionPublicadaVigente<T extends VersionRecursoCalculo>(versions: readonly T[]): T | undefined {
    return versions.filter(version => version.estado === 'PUBLISHED').sort((a, b) => b.version - a.version)[0];
  }

  etiquetaVigenciaVersion(version: VersionRecursoCalculo, versions: readonly VersionRecursoCalculo[], maestroActivo: boolean): string {
    if (version.estado !== 'PUBLISHED') return '';
    return maestroActivo && this.versionPublicadaVigente(versions)?.id === version.id ? 'Vigente' : 'Histórica';
  }

  prepararNuevaFormula(): void { this.conflictoConcurrencia.set(null); this.limpiarMensajes(); this.formulaForm = this.nuevaFormulaForm(); this.formulaVersionEditando.set(null); this.modoFormula.set('create'); this.formulaSeleccionada.set(null); }
  prepararVersionFormula(): void {
    const selected = this.formulaSeleccionada();
    if (selected?.estado === 'RETIRED' || selected?.estado === 'INACTIVE') return;
    const drafts = this.formulaVersiones().filter(version => version.estado === 'DRAFT');
    if (drafts.length > 1) { this.establecerError('Existen varios borradores de fórmula; recargue para resolver la selección de forma segura.'); return; }
    if (drafts.length === 1) { this.cargarFormulaVersion(drafts[0]); return; }
    if (this.formulaVersiones().some(version => version.estado === 'IN_REVIEW')) { this.establecerError('La fórmula tiene una versión en revisión; continúe ese ciclo sin crear otro borrador.'); return; }
    const vigente = this.versionPublicadaVigente(this.formulaVersiones())
      ?? this.formulaVersiones().find(version => version.estado === 'APPROVED');
    this.conflictoConcurrencia.set(null); this.limpiarMensajes(); this.formulaVersionEditando.set(null);
    this.formulaForm = vigente
      ? { codigo: selected?.codigo ?? '', nombre: selected?.nombre ?? '', descripcion: selected?.descripcion ?? '', expresion: vigente.expresion, tipoResultado: vigente.tipoResultado }
      : this.nuevaFormulaForm();
    this.modoFormula.set('version');
  }
  prepararNuevaFuncion(): void { this.conflictoConcurrencia.set(null); this.limpiarMensajes(); this.funcionForm = this.nuevaFuncionForm(); this.funcionArgumentosForm = []; this.funcionVersionEditando.set(null); this.modoFuncion.set('create'); this.funcionSeleccionada.set(null); }
  prepararVersionFuncion(): void {
    const selected = this.funcionSeleccionada();
    if (selected?.estado === 'RETIRED' || selected?.estado === 'INACTIVE') return;
    const drafts = this.funcionVersiones().filter(version => version.estado === 'DRAFT');
    if (drafts.length > 1) { this.establecerError('Existen varios borradores de función; recargue para resolver la selección de forma segura.'); return; }
    const borrador = drafts[0];
    if (borrador) { this.seleccionarFuncionVersion(borrador); return; }
    if (this.funcionVersiones().some(version => version.estado === 'IN_REVIEW')) { this.establecerError('La función tiene una versión en revisión; continúe ese ciclo sin crear otro borrador.'); return; }
    const vigente = this.versionPublicadaVigente(this.funcionVersiones())
      ?? this.funcionVersiones().find(version => version.estado === 'APPROVED');
    this.conflictoConcurrencia.set(null); this.limpiarMensajes(); this.funcionVersionEditando.set(null); this.modoFuncion.set('version');
    if (!vigente) { this.funcionForm = this.nuevaFuncionForm(); this.funcionArgumentosForm = []; return; }
    this.funcionForm = {
      codigo: this.funcionSeleccionada()?.codigo ?? '', nombre: this.funcionSeleccionada()?.nombre ?? '',
      descripcion: this.funcionSeleccionada()?.descripcion ?? '', categoria: this.funcionSeleccionada()?.categoria || 'CALCULO',
      tipo: vigente.tipo, tipoResultado: vigente.tipoResultado, handlerKey: vigente.handlerKey ?? '',
      definicionDsl: vigente.definicionDsl ?? '', minArity: vigente.minArity, maxArity: vigente.maxArity ?? null
    };
    const seq = ++this.solicitudDetalleSeq;
    this.sincronizando.set(true);
    this.config.listarFuncionArgumentos(vigente.id).subscribe({
      next: argumentos => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.sincronizando.set(false);
        this.funcionArgumentosForm = argumentos.map(argumento => ({ posicion: argumento.posicion, codigo: argumento.codigo, nombre: argumento.nombre, tipo: argumento.tipo, requerido: argumento.requerido, variadic: argumento.variadic, valorDefaultJson: argumento.valorDefaultJson, descripcion: argumento.descripcion }));
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.sincronizando.set(false);
        this.modoFuncion.set('none');
        this.funcionVersionEditando.set(null);
        this.funcionArgumentosForm = [];
        this.fallar(error, 'No se pudieron cargar los argumentos de la función.');
      }
    });
  }
  prepararNuevoParametro(): void { this.conflictoConcurrencia.set(null); this.limpiarMensajes(); this.parametroForm = this.nuevoParametroForm(); this.parametroVersionEditando.set(null); this.modoParametro.set('create'); this.parametroSeleccionado.set(null); }
  prepararVersionParametro(): void {
    const selected = this.parametroSeleccionado();
    if (selected?.estado === 'RETIRED' || selected?.estado === 'INACTIVE') return;
    const drafts = this.parametroVersiones().filter(version => version.estado === 'DRAFT');
    if (drafts.length > 1) { this.establecerError('Existen varios borradores de parámetro; recargue para resolver la selección de forma segura.'); return; }
    const borrador = drafts[0];
    this.conflictoConcurrencia.set(null); this.limpiarMensajes();
    if (borrador) {
      this.cargarParametroVersion(borrador);
      return;
    }
    if (this.parametroVersiones().some(version => version.estado === 'IN_REVIEW')) { this.establecerError('El parámetro tiene una versión en revisión; continúe ese ciclo sin crear otro borrador.'); return; }
    const vigente = this.versionPublicadaVigente(this.parametroVersiones())
      ?? this.parametroVersiones().find(version => version.estado === 'APPROVED');
    this.parametroVersionEditando.set(null); this.modoParametro.set('version');
    this.parametroForm = vigente ? {
      codigo: this.parametroSeleccionado()?.codigo ?? '', nombre: this.parametroSeleccionado()?.nombre ?? '',
      descripcion: this.parametroSeleccionado()?.descripcion ?? '', tipo: vigente.tipo,
      valorEntero: vigente.valorEntero ?? null, valorDecimal: vigente.valorDecimal ?? null,
      valorBooleano: vigente.valorBooleano ?? null, valorTexto: vigente.valorTexto ?? '', valorFecha: vigente.valorFecha ?? ''
    } : this.nuevoParametroForm();
  }

  prepararEdicionFuncionMetadata(item = this.funcionSeleccionada()): void {
    if (!item || item.estado === 'RETIRED') return;
    this.funcionMetadataForm = { nombre: item.nombre, descripcion: item.descripcion ?? '', versionRow: item.versionRow };
    this.funcionMetadataTarget.set({ id: item.id, versionRow: item.versionRow });
    this.modoFuncionMetadata.set(true);
  }

  prepararEdicionParametroMetadata(item = this.parametroSeleccionado()): void {
    if (!item || item.estado === 'RETIRED') return;
    this.parametroMetadataForm = { nombre: item.nombre, descripcion: item.descripcion ?? '', versionRow: item.versionRow };
    this.parametroMetadataTarget.set({ id: item.id, versionRow: item.versionRow });
    this.modoParametroMetadata.set(true);
  }

  metadataFormularioValido(form: RecursoMetadataForm): boolean {
    return form.nombre.trim().length > 0 && form.nombre.trim().length <= 150 && form.descripcion.trim().length <= 1000;
  }

  async guardarFuncionMetadata(): Promise<void> {
    const item = this.funcionSeleccionada();
    const target = this.funcionMetadataTarget();
    const seq = this.solicitudDetalleSeq;
    if (!item || !target || !this.modoFuncionMetadata() || item.id !== target.id || item.versionRow !== target.versionRow || item.estado === 'RETIRED' || !this.metadataFormularioValido(this.funcionMetadataForm) || this.operacionEnCurso()) return;
    const payload = { nombre: this.funcionMetadataForm.nombre.trim(), descripcion: this.funcionMetadataForm.descripcion.trim() || null, versionRow: target.versionRow };
    if (!await this.confirmarGuardado('Guardar metadatos de función', '¿Desea guardar el nombre y la descripción de esta función?')) return;
    if (seq !== this.solicitudDetalleSeq || !this.modoFuncionMetadata() || this.funcionMetadataTarget()?.id !== target.id || this.funcionMetadataTarget()?.versionRow !== target.versionRow || this.funcionSeleccionada()?.id !== target.id || this.funcionSeleccionada()?.versionRow !== target.versionRow || this.funcionSeleccionada()?.estado === 'RETIRED' || this.funcionMetadataForm.versionRow !== target.versionRow) return;
    const expectedId = target.id;
    this.ejecutar(this.config.actualizarFuncionMetadata(expectedId, payload)).subscribe({
      next: () => this.config.obtenerFuncion(expectedId).subscribe({
        next: actualizada => { if (this.funcionSeleccionada()?.id !== expectedId) { this.guardando.set(false); return; } this.funciones.update(items => items.map(value => value.id === expectedId ? actualizada : value)); this.funcionSeleccionada.set(actualizada); this.modoFuncionMetadata.set(false); this.finalizar('Metadatos de función actualizados.'); },
        error: error => this.fallar(error, 'Los metadatos se guardaron, pero no se pudo actualizar la vista.', undefined, 'warning')
      }),
      error: error => this.fallar(error, 'No se pudieron actualizar los metadatos de la función.', 'FUNCTION', 'error')
    });
  }

  async guardarParametroMetadata(): Promise<void> {
    const item = this.parametroSeleccionado();
    const target = this.parametroMetadataTarget();
    const seq = this.solicitudDetalleSeq;
    if (!item || !target || !this.modoParametroMetadata() || item.id !== target.id || item.versionRow !== target.versionRow || item.estado === 'RETIRED' || !this.metadataFormularioValido(this.parametroMetadataForm) || this.operacionEnCurso()) return;
    const payload = { nombre: this.parametroMetadataForm.nombre.trim(), descripcion: this.parametroMetadataForm.descripcion.trim() || null, versionRow: target.versionRow };
    if (!await this.confirmarGuardado('Guardar metadatos de parámetro', '¿Desea guardar el nombre y la descripción de este parámetro?')) return;
    if (seq !== this.solicitudDetalleSeq || !this.modoParametroMetadata() || this.parametroMetadataTarget()?.id !== target.id || this.parametroMetadataTarget()?.versionRow !== target.versionRow || this.parametroSeleccionado()?.id !== target.id || this.parametroSeleccionado()?.versionRow !== target.versionRow || this.parametroSeleccionado()?.estado === 'RETIRED' || this.parametroMetadataForm.versionRow !== target.versionRow) return;
    const expectedId = target.id;
    this.ejecutar(this.config.actualizarParametroMetadata(expectedId, payload)).subscribe({
      next: () => this.config.obtenerParametro(expectedId).subscribe({
        next: actualizado => { if (this.parametroSeleccionado()?.id !== expectedId) { this.guardando.set(false); return; } this.parametros.update(items => items.map(value => value.id === expectedId ? actualizado : value)); this.parametroSeleccionado.set(actualizado); this.modoParametroMetadata.set(false); this.finalizar('Metadatos de parámetro actualizados.'); },
        error: error => this.fallar(error, 'Los metadatos se guardaron, pero no se pudo actualizar la vista.', undefined, 'warning')
      }),
      error: error => this.fallar(error, 'No se pudieron actualizar los metadatos del parámetro.', 'PARAMETER', 'error')
    });
  }

  async cambiarEstadoFuncion(item: FuncionDto, estado: 'INACTIVE' | 'ACTIVE' | 'RETIRED'): Promise<void> {
    const seq = this.solicitudDetalleSeq;
    if (item.estado === 'RETIRED' || this.operacionEnCurso() || !await this.confirmar(`¿Cambiar el estado de ${item.codigo}?`)) return;
    if (seq !== this.solicitudDetalleSeq || this.funcionSeleccionada()?.id !== item.id) return;
    this.ejecutar(this.config.cambiarEstadoFuncion(item.id, { estado, versionRow: item.versionRow })).subscribe({ next: () => { this.refrescarTrasGuardado('FUNCTION', item.id, null, 'El estado de la función se actualizó correctamente.', seq); }, error: error => this.fallar(error, 'No se pudo cambiar el estado de la función.', 'FUNCTION', 'error') });
  }

  async cambiarEstadoParametro(item: ParametroDto, estado: 'INACTIVE' | 'ACTIVE' | 'RETIRED'): Promise<void> {
    const seq = this.solicitudDetalleSeq;
    if (item.estado === 'RETIRED' || this.operacionEnCurso() || !await this.confirmar(`¿Cambiar el estado de ${item.codigo}?`)) return;
    if (seq !== this.solicitudDetalleSeq || this.parametroSeleccionado()?.id !== item.id) return;
    this.ejecutar(this.config.cambiarEstadoParametro(item.id, { estado, versionRow: item.versionRow })).subscribe({ next: () => { this.refrescarTrasGuardado('PARAMETER', item.id, null, 'El estado del parámetro se actualizó correctamente.', seq); }, error: error => this.fallar(error, 'No se pudo cambiar el estado del parámetro.', 'PARAMETER', 'error') });
  }

  formulaFormularioValido(): boolean {
    return !!this.formulaForm.expresion.trim()
      && (this.modoFormula() !== 'create' || (!!this.formulaForm.codigo.trim() && !!this.formulaForm.nombre.trim()));
  }

  funcionFormularioValido(): boolean {
    if (this.modoFuncion() === 'create' && (!this.funcionForm.codigo.trim() || !this.funcionForm.nombre.trim())) return false;
    if (this.funcionForm.tipo === 'NATIVE') return !!this.funcionForm.handlerKey.trim();
    return !!this.funcionForm.definicionDsl.trim();
  }

  parametroFormularioValido(): boolean {
    if (!this.parametroForm.tipo) return false;
    if (this.modoParametro() === 'create' && (!this.parametroForm.codigo.trim() || !this.parametroForm.nombre.trim())) return false;
    if (this.parametroForm.tipo === 'TEXT') return !!this.parametroForm.valorTexto.trim();
    if (this.parametroForm.tipo === 'DATE') return !!this.parametroForm.valorFecha;
    if (this.parametroForm.tipo === 'INTEGER') return this.parametroForm.valorEntero !== null && this.parametroForm.valorEntero !== undefined;
    if (this.parametroForm.tipo === 'DECIMAL') return this.parametroForm.valorDecimal !== null && this.parametroForm.valorDecimal !== undefined;
    return this.parametroForm.valorBooleano !== null && this.parametroForm.valorBooleano !== undefined;
  }

  operacionEnCurso(): boolean {
    return this.guardando() || this.confirmando() || this.sincronizando();
  }

  async guardarFormula(): Promise<void> {
    if (this.operacionEnCurso() || this.conflictoConcurrencia()) return;
    if (!this.validarFormula()) return;
    const modo = this.modoFormula();
    const formulaActual = this.formulaSeleccionada();
    const versionActual = this.formulaVersionEditando();
    if (formulaActual?.estado === 'RETIRED' && modo !== 'create') return;
    if (modo === 'edit' && (!formulaActual || !versionActual)) return;
    if (modo === 'version' && !formulaActual) return;
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmarGuardado('Guardar fórmula', '¿Desea guardar los cambios de la fórmula?')) return;
    if (seq !== this.solicitudDetalleSeq || this.operacionEnCurso() || this.modoFormula() !== modo) return;
    if (modo === 'edit' && (this.formulaSeleccionada()?.id !== formulaActual?.id || this.formulaVersionEditando()?.id !== versionActual?.id || this.formulaVersionEditando()?.versionRow !== versionActual?.versionRow)) return;
    if (modo === 'version' && this.formulaSeleccionada()?.id !== formulaActual?.id) return;
    const versionDto = { expresion: this.formulaForm.expresion.trim(), tipoResultado: this.formulaForm.tipoResultado };
    if (modo === 'create') {
      this.ejecutar(this.config.crearFormula(this.crearFormulaDto())).subscribe({
        next: createdId => this.refrescarTrasGuardado('FORMULA', typeof createdId === 'number' ? createdId : null, null, 'Fórmula guardada correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar la fórmula.', 'FORMULA', seq)
      });
      return;
    }
    if (modo === 'edit' && formulaActual && versionActual) {
      this.ejecutar(this.config.actualizarFormulaBorrador(versionActual.id, { ...versionDto, versionRow: versionActual.versionRow })).subscribe({
        next: () => this.refrescarTrasGuardado('FORMULA', formulaActual.id, versionActual.id, 'Fórmula guardada correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar la fórmula.', 'FORMULA', seq)
      });
      return;
    }
    if (formulaActual) {
      this.ejecutar(this.config.crearFormulaVersion(formulaActual.id, versionDto)).subscribe({
        next: createdVersionId => this.refrescarTrasGuardado('FORMULA', formulaActual.id, typeof createdVersionId === 'number' ? createdVersionId : null, 'Fórmula guardada correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar la fórmula.', 'FORMULA', seq)
      });
    }
  }

  async guardarFormulaMetadata(): Promise<void> {
    const formula = this.formulaSeleccionada();
    const target = this.formulaMetadataTarget();
    const seq = this.solicitudDetalleSeq;
    if (!formula || !target || !this.modoFormulaMetadata() || formula.id !== target.id || formula.versionRow !== target.versionRow || formula.estado === 'RETIRED' || !this.formulaMetadataFormularioValido() || this.operacionEnCurso()) {
      this.establecerError('El nombre descriptivo es obligatorio y la descripción no puede exceder 1000 caracteres.');
      return;
    }
    const dto: ActualizarFormulaMetadataDto = {
      nombre: this.formulaMetadataForm.nombre.trim(),
      descripcion: this.formulaMetadataForm.descripcion.trim() || null,
      versionRow: target.versionRow
    };
    if (!await this.confirmarGuardado('Guardar metadatos de fórmula', '¿Desea guardar el nombre y la descripción de esta fórmula?')) return;
    if (seq !== this.solicitudDetalleSeq || !this.modoFormulaMetadata() || this.formulaMetadataTarget()?.id !== target.id || this.formulaMetadataTarget()?.versionRow !== target.versionRow || this.formulaSeleccionada()?.id !== target.id || this.formulaSeleccionada()?.versionRow !== target.versionRow || this.formulaSeleccionada()?.estado === 'RETIRED' || this.formulaMetadataForm.versionRow !== target.versionRow) return;
    const expectedId = target.id;
    this.ejecutar(this.config.actualizarFormulaMetadata(expectedId, dto)).subscribe({
      next: () => {
        this.config.obtenerFormula(expectedId).subscribe({
          next: actualizada => {
            if (this.formulaSeleccionada()?.id !== expectedId || this.formulaMetadataTarget()?.versionRow !== target.versionRow) { this.guardando.set(false); return; }
            this.formulas.update(items => items.map(item => item.id === actualizada.id ? actualizada : item));
            this.formulaSeleccionada.set(actualizada);
            this.modoFormulaMetadata.set(false);
            this.formulaMetadataTarget.set(null);
            this.finalizar('Metadatos descriptivos actualizados correctamente.');
          },
          error: error => this.fallar(error, 'Los metadatos se guardaron, pero no se pudo actualizar la vista.', undefined, 'warning')
        });
      },
      error: error => this.fallar(error, 'No se pudieron actualizar los metadatos de la fórmula.', 'FORMULA', 'error')
    });
  }

  async guardarFormulaBorrador(version: FormulaVersionDto): Promise<void> {
    if (this.operacionEnCurso() || this.conflictoConcurrencia() || version.estado !== 'DRAFT' || !this.formulaForm.expresion.trim()) return;
    const formulaActual = this.formulaSeleccionada();
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmarGuardado('Guardar borrador de fórmula', '¿Desea guardar los cambios del borrador?')) return;
    if (seq !== this.solicitudDetalleSeq || this.operacionEnCurso()) return;
    const dto: ActualizarFormulaBorradorDto = { expresion: this.formulaForm.expresion.trim(), tipoResultado: this.formulaForm.tipoResultado, versionRow: version.versionRow };
    this.ejecutar(this.config.actualizarFormulaBorrador(version.id, dto)).subscribe({
      next: () => this.refrescarTrasGuardado('FORMULA', formulaActual?.id ?? version.formulaId, version.id, 'Borrador de fórmula actualizado.', seq),
      error: error => this.manejarErrorGuardado(error, 'No se pudo actualizar el borrador de fórmula.', 'FORMULA', seq)
    });
  }

  async cambiarEstadoFormula(item: FormulaDto, estado: 'INACTIVE' | 'ACTIVE' | 'RETIRED'): Promise<void> {
    const seq = this.solicitudDetalleSeq;
    if (item.estado === 'RETIRED' || this.operacionEnCurso()) return;
    if (!await this.confirmar(`¿Cambiar el estado de ${item.codigo}?`)) return;
    if (seq !== this.solicitudDetalleSeq || this.formulaSeleccionada()?.id !== item.id) return;
    const dto: CambiarEstadoConfiguracionDto = { estado, versionRow: item.versionRow };
    this.ejecutar(this.config.cambiarEstadoFormula(item.id, dto)).subscribe({ next: () => { this.refrescarTrasGuardado('FORMULA', item.id, null, 'El estado de la fórmula se actualizó correctamente.', seq); }, error: error => this.fallar(error, 'No se pudo cambiar el estado de la fórmula.', 'FORMULA', 'error') });
  }

  async guardarFuncion(): Promise<void> {
    if (this.operacionEnCurso() || this.conflictoConcurrencia()) return;
    if (!this.validarFuncion()) return;
    const modo = this.modoFuncion();
    const funcionActual = this.funcionSeleccionada();
    const versionActual = this.funcionVersionEditando();
    if (funcionActual?.estado === 'RETIRED' && modo !== 'create') return;
    if (modo === 'edit' && (!funcionActual || !versionActual)) return;
    if (modo === 'version' && !funcionActual) return;
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmarGuardado('Guardar función', '¿Desea guardar los cambios de la función?')) return;
    if (seq !== this.solicitudDetalleSeq || this.operacionEnCurso() || this.modoFuncion() !== modo) return;
    if (modo === 'edit' && (this.funcionSeleccionada()?.id !== funcionActual?.id || this.funcionVersionEditando()?.id !== versionActual?.id || this.funcionVersionEditando()?.versionRow !== versionActual?.versionRow)) return;
    if (modo === 'version' && this.funcionSeleccionada()?.id !== funcionActual?.id) return;
    const version: CrearFuncionVersionDto = this.crearFuncionVersionDto();
    if (modo === 'create') {
      const dto: CrearFuncionDto = {
        codigo: this.funcionForm.codigo.trim().toUpperCase(),
        nombre: this.funcionForm.nombre.trim(),
        descripcion: this.funcionForm.descripcion.trim() || null,
        categoria: this.funcionForm.categoria.trim() || 'CALCULO',
        versionInicial: version
      };
      this.ejecutar(this.config.crearFuncion(dto)).subscribe({
        next: createdId => this.refrescarTrasGuardado('FUNCTION', typeof createdId === 'number' ? createdId : null, null, 'Función guardada correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar la función.', 'FUNCTION', seq)
      });
      return;
    }
    if (modo === 'edit' && funcionActual && versionActual) {
      this.ejecutar(this.config.actualizarFuncionBorrador(versionActual.id, { ...version, versionRow: versionActual.versionRow })).subscribe({
        next: () => this.refrescarTrasGuardado('FUNCTION', funcionActual.id, versionActual.id, 'Función guardada correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar la función.', 'FUNCTION', seq)
      });
      return;
    }
    if (funcionActual) {
      this.ejecutar(this.config.crearFuncionVersion(funcionActual.id, version)).subscribe({
        next: createdVersionId => this.refrescarTrasGuardado('FUNCTION', funcionActual.id, typeof createdVersionId === 'number' ? createdVersionId : null, 'Función guardada correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar la función.', 'FUNCTION', seq)
      });
    }
  }

  async guardarParametro(): Promise<void> {
    if (this.operacionEnCurso() || this.conflictoConcurrencia()) return;
    if (!this.validarParametro()) return;
    const modo = this.modoParametro();
    const parametroActual = this.parametroSeleccionado();
    const versionActual = this.parametroVersionEditando();
    if (parametroActual?.estado === 'RETIRED' && modo !== 'create') return;
    if (modo === 'edit' && (!parametroActual || !versionActual)) return;
    if (modo === 'version' && !parametroActual) return;
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmarGuardado('Guardar parámetro', '¿Desea guardar los cambios del parámetro?')) return;
    if (seq !== this.solicitudDetalleSeq || this.operacionEnCurso() || this.modoParametro() !== modo) return;
    if (modo === 'edit' && (this.parametroSeleccionado()?.id !== parametroActual?.id || this.parametroVersionEditando()?.id !== versionActual?.id || this.parametroVersionEditando()?.versionRow !== versionActual?.versionRow)) return;
    if (modo === 'version' && this.parametroSeleccionado()?.id !== parametroActual?.id) return;
    const version = this.crearParametroVersionDto();
    if (modo === 'create') {
      const dto: CrearParametroDto = {
        codigo: this.parametroForm.codigo.trim().toUpperCase(),
        nombre: this.parametroForm.nombre.trim(),
        descripcion: this.parametroForm.descripcion.trim() || null,
        versionInicial: version
      };
      this.ejecutar(this.config.crearParametro(dto)).subscribe({
        next: createdId => this.refrescarTrasGuardado('PARAMETER', typeof createdId === 'number' ? createdId : null, null, 'Parámetro guardado correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar el parámetro.', 'PARAMETER', seq)
      });
      return;
    }
    if (modo === 'edit' && parametroActual && versionActual) {
      this.ejecutar(this.config.actualizarParametroBorrador(versionActual.id, { ...version, versionRow: versionActual.versionRow })).subscribe({
        next: () => this.refrescarTrasGuardado('PARAMETER', parametroActual.id, versionActual.id, 'Parámetro guardado correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar el parámetro.', 'PARAMETER', seq)
      });
      return;
    }
    if (parametroActual) {
      this.ejecutar(this.config.crearParametroVersion(parametroActual.id, version)).subscribe({
        next: createdVersionId => this.refrescarTrasGuardado('PARAMETER', parametroActual.id, typeof createdVersionId === 'number' ? createdVersionId : null, 'Parámetro guardado correctamente.', seq),
        error: error => this.manejarErrorGuardado(error, 'No se pudo guardar el parámetro.', 'PARAMETER', seq)
      });
    }
  }

  async actualizarFuncionBorrador(version: FuncionVersionDto): Promise<void> {
    if (this.operacionEnCurso() || this.conflictoConcurrencia() || version.estado !== 'DRAFT' || !this.validarFuncion()) return;
    const funcionActual = this.funcionSeleccionada();
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmarGuardado('Guardar borrador de función', '¿Desea guardar los cambios del borrador?')) return;
    if (seq !== this.solicitudDetalleSeq || this.operacionEnCurso()) return;
    const dto: ActualizarFuncionBorradorDto = { ...this.crearFuncionVersionDto(), versionRow: version.versionRow };
    this.ejecutar(this.config.actualizarFuncionBorrador(version.id, dto)).subscribe({
      next: () => this.refrescarTrasGuardado('FUNCTION', funcionActual?.id ?? version.funcionId, version.id, 'Borrador de función actualizado.', seq),
      error: error => this.manejarErrorGuardado(error, 'No se pudo actualizar el borrador de función.', 'FUNCTION', seq)
    });
  }

  async actualizarParametroBorrador(version: ParametroVersionDto): Promise<void> {
    if (this.operacionEnCurso() || this.conflictoConcurrencia() || version.estado !== 'DRAFT' || !this.validarParametro()) return;
    const parametroActual = this.parametroSeleccionado();
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmarGuardado('Guardar borrador de parámetro', '¿Desea guardar los cambios del borrador?')) return;
    if (seq !== this.solicitudDetalleSeq || this.operacionEnCurso()) return;
    const dto: ActualizarParametroBorradorDto = { ...this.crearParametroVersionDto(), versionRow: version.versionRow };
    this.ejecutar(this.config.actualizarParametroBorrador(version.id, dto)).subscribe({
      next: () => this.refrescarTrasGuardado('PARAMETER', parametroActual?.id ?? version.parametroId, version.id, 'Borrador de parámetro actualizado.', seq),
      error: error => this.manejarErrorGuardado(error, 'No se pudo actualizar el borrador de parámetro.', 'PARAMETER', seq)
    });
  }

  async cambiarEstadoVersion(kind: 'function' | 'parameter', item: FuncionVersionDto | ParametroVersionDto, estado: EstadoConfiguracion): Promise<void> {
    if ((kind === 'function' ? this.funcionSeleccionada()?.estado : this.parametroSeleccionado()?.estado) === 'RETIRED') return;
    if (estado === 'PUBLISHED') { this.establecerError('La publicación debe completarse mediante el proceso de revisión administrativa.'); return; }
    if (!await this.confirmar(`¿Cambiar el estado de la versión a ${this.estadoLabel(estado)}?`)) return;
    const dto: CambiarEstadoConfiguracionDto = { estado, versionRow: item.versionRow };
    const request = kind === 'function' ? this.config.cambiarEstadoFuncionVersion(item.id, dto) : this.config.cambiarEstadoParametroVersion(item.id, dto);
    const tipo: TipoRecursoPublicacion = kind === 'function' ? 'FUNCTION' : 'PARAMETER';
    this.ejecutar(request).subscribe({ next: () => { this.finalizar(`El estado de ${this.etiquetaRecurso(tipo)} se actualizó correctamente.`); if (kind === 'function' && this.funcionSeleccionada()) this.seleccionarFuncion(this.funcionSeleccionada()!); if (kind === 'parameter' && this.parametroSeleccionado()) this.seleccionarParametro(this.parametroSeleccionado()!); }, error: error => this.fallar(error, 'No se pudo cambiar el estado.', tipo, 'error') });
  }

  estadosVersionPermitidos(estado: EstadoConfiguracion): EstadoConfiguracion[] {
    if (estado === 'DRAFT') return ['IN_REVIEW'];
    if (estado === 'IN_REVIEW') return this.esAdministrador() ? ['DRAFT', 'APPROVED'] : ['DRAFT'];
    if (estado === 'APPROVED') return ['DRAFT'];
    return [];
  }

  async cambiarCicloVersion(kind: TipoRecursoPublicacion, item: VersionRecursoCalculo, estado: EstadoConfiguracion): Promise<void> {
    const masterRetirado = kind === 'FORMULA'
      ? this.formulaSeleccionada()?.estado === 'RETIRED'
      : kind === 'FUNCTION'
        ? this.funcionSeleccionada()?.estado === 'RETIRED'
        : this.parametroSeleccionado()?.estado === 'RETIRED';
    if (masterRetirado) return;
    if (this.operacionEnCurso() || estado === 'PUBLISHED' || !this.estadosVersionPermitidos(item.estado).includes(estado)) return;
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmar(`¿${this.etiquetaAccionEstado(estado)} la versión ${item.version} de este recurso?`)) return;
    if (seq !== this.solicitudDetalleSeq || this.guardando()) return;
    const dto: CambiarEstadoConfiguracionDto = { estado, versionRow: item.versionRow };
    const request = kind === 'FORMULA'
      ? this.config.cambiarEstadoFormulaVersion(item.id, dto)
      : kind === 'FUNCTION'
        ? this.config.cambiarEstadoFuncionVersion(item.id, dto)
        : this.config.cambiarEstadoParametroVersion(item.id, dto);
    this.ejecutar(request).subscribe({
      next: () => {
        this.finalizar(this.mensajeEstadoVersion(estado));
        this.recargarVersiones(kind);
      },
      error: error => this.fallar(error, 'No se pudo cambiar el estado de la versión.', kind, 'error')
    });
  }

  async descartarBorradorVersion(kind: TipoRecursoPublicacion, item: VersionRecursoCalculo): Promise<void> {
    if (this.operacionEnCurso() || item.estado !== 'DRAFT') return;
    const masterRetirado = kind === 'FORMULA'
      ? this.formulaSeleccionada()?.estado === 'RETIRED'
      : kind === 'FUNCTION'
        ? this.funcionSeleccionada()?.estado === 'RETIRED'
        : this.parametroSeleccionado()?.estado === 'RETIRED';
    if (masterRetirado) return;
    const current = kind === 'FORMULA'
      ? this.formulaVersiones().find(version => version.id === item.id)
      : kind === 'FUNCTION'
        ? this.funcionVersiones().find(version => version.id === item.id)
        : this.parametroVersiones().find(version => version.id === item.id);
    if (!current || current.estado !== 'DRAFT' || current.versionRow !== item.versionRow) return;
    const selectedId = kind === 'FORMULA'
      ? this.formulaSeleccionada()?.id
      : kind === 'FUNCTION'
        ? this.funcionSeleccionada()?.id
        : this.parametroSeleccionado()?.id;
    const masterId = kind === 'FORMULA'
      ? this.formulaVersiones().find(version => version.id === item.id)?.formulaId
      : kind === 'FUNCTION'
        ? this.funcionVersiones().find(version => version.id === item.id)?.funcionId
        : this.parametroVersiones().find(version => version.id === item.id)?.parametroId;
    if (selectedId !== masterId || this.confirmando()) return;
    this.confirmando.set(true);
    let confirmado = false;
    try {
      confirmado = await this.confirmation.confirm({
        title: 'Descartar borrador',
        message: `Se descartará el borrador de ${this.etiquetaRecurso(kind)} v${item.version}. Las versiones publicadas, sus dependencias y el historial permanecerán intactos.`,
        icon: 'warning',
        confirmLabel: 'Descartar borrador',
        cancelLabel: 'Cancelar',
        confirmIcon: 'reject',
        confirmVariant: 'danger'
      });
    } finally {
      this.confirmando.set(false);
    }
    if (!confirmado || this.operacionEnCurso()) return;
    const stillCurrent = kind === 'FORMULA'
      ? this.formulaVersiones().find(version => version.id === item.id)
      : kind === 'FUNCTION'
        ? this.funcionVersiones().find(version => version.id === item.id)
        : this.parametroVersiones().find(version => version.id === item.id);
    if (!stillCurrent || stillCurrent.estado !== 'DRAFT' || stillCurrent.versionRow !== item.versionRow) return;
    const request = kind === 'FORMULA'
      ? this.config.descartarFormulaVersion(item.id, item.versionRow)
      : kind === 'FUNCTION'
        ? this.config.descartarFuncionVersion(item.id, item.versionRow)
        : this.config.descartarParametroVersion(item.id, item.versionRow);
    this.ejecutar(request).subscribe({
      next: () => { this.finalizar(`El borrador de ${this.etiquetaRecurso(kind)} se descartó correctamente.`); this.recargarVersiones(kind); },
      error: error => this.fallar(error, 'No se pudo descartar el borrador.', kind, 'error')
    });
  }

  async eliminarBorradorVersion(kind: TipoRecursoPublicacion, item: VersionRecursoCalculo): Promise<void> {
    if (this.operacionEnCurso() || item.estado !== 'DRAFT') return;
    const masterRetirado = kind === 'FORMULA'
      ? this.formulaSeleccionada()?.estado === 'RETIRED'
      : kind === 'FUNCTION'
        ? this.funcionSeleccionada()?.estado === 'RETIRED'
        : this.parametroSeleccionado()?.estado === 'RETIRED';
    if (masterRetirado) return;
    const selectedId = kind === 'FORMULA' ? this.formulaSeleccionada()?.id : kind === 'FUNCTION' ? this.funcionSeleccionada()?.id : this.parametroSeleccionado()?.id;
    const masterId = kind === 'FORMULA' ? (item as FormulaVersionDto).formulaId : kind === 'FUNCTION' ? (item as FuncionVersionDto).funcionId : (item as ParametroVersionDto).parametroId;
    if (selectedId !== masterId || this.confirmando()) return;
    this.confirmando.set(true);
    let confirmado = false;
    try {
      confirmado = await this.confirmation.confirm({
        title: 'Eliminar borrador',
        message: `Se eliminará el borrador de ${this.etiquetaRecurso(kind)} v${item.version}. Las versiones publicadas, sus dependencias y el historial permanecerán intactos.`,
        icon: 'warning', confirmLabel: 'Eliminar borrador', cancelLabel: 'Cancelar', confirmIcon: 'delete', confirmVariant: 'danger'
      });
    } finally { this.confirmando.set(false); }
    if (!confirmado || this.operacionEnCurso()) return;
    const request = kind === 'FORMULA'
      ? this.config.eliminarFormulaVersion(item.id, item.versionRow)
      : kind === 'FUNCTION'
        ? this.config.eliminarFuncionVersion(item.id, item.versionRow)
        : this.config.eliminarParametroVersion(item.id, item.versionRow);
    this.ejecutar(request).subscribe({
      next: () => { this.finalizar(`El borrador de ${this.etiquetaRecurso(kind)} se eliminó correctamente.`); this.recargarVersiones(kind); },
      error: error => this.fallar(error, 'No se pudo eliminar el borrador.', kind, 'error')
    });
  }

  prepararPublicacion(tipo: TipoRecursoPublicacion, codigo: string, version: VersionRecursoCalculo): void {
    const masterRetirado = tipo === 'FORMULA'
      ? this.formulaSeleccionada()?.estado === 'RETIRED'
      : tipo === 'FUNCTION'
        ? this.funcionSeleccionada()?.estado === 'RETIRED'
        : this.parametroSeleccionado()?.estado === 'RETIRED';
    if (masterRetirado) return;
    if (!this.esAdministrador() || version.estado !== 'APPROVED' || this.operacionEnCurso()) return;
    const seq = ++this.solicitudPublicacionSeq;
    this.generacionDependencias = seq;
    this.error.set(null);
    this.recursoPublicacion.set({ tipo, codigo, version });
    this.publicacionIntento = null;
    this.dependenciasSeleccionadas.set([]);
    this.motivoPublicacion = '';
    this.dependenciasPublicables.set([]);
    this.cargarDependenciasPublicables(seq);
  }

  recargarDependenciasPublicables(): void {
    const recurso = this.recursoPublicacion();
    if (!recurso || this.operacionEnCurso()) return;
    const seq = ++this.solicitudPublicacionSeq;
    this.generacionDependencias = seq;
    this.cargarDependenciasPublicables(seq);
  }

  cancelarPublicacion(): void {
    this.limpiarContextoPublicacion();
  }

  claveDependencia(item: DependenciaRecursoCalculoDto): string {
    return `${item.tipo}|${item.codigo.trim().toUpperCase()}|${item.versionId}|${item.version}|${item.hash.toUpperCase()}|${item.revisionCatalogoId ?? ''}|${item.runtimeHash ?? ''}`;
  }

  dependenciaSeleccionada(item: DependenciaRecursoCalculoDto): boolean {
    return this.dependenciasSeleccionadas().includes(this.claveDependencia(item));
  }

  usoClave(usage: RecursoCalculoUsoDto): string {
    return `${usage.publicacionId ?? ''}|${usage.versionFormularioId ?? ''}|${usage.consumidorVersionId}|${usage.campoClave ?? ''}|${usage.revisionCatalogoId ?? ''}`;
  }

  seleccionarDependencia(item: DependenciaRecursoCalculoDto, checked: boolean): void {
    const key = this.claveDependencia(item);
    this.dependenciasSeleccionadas.update(items => checked
      ? items.includes(key) ? items : [...items, key]
      : items.filter(value => value !== key));
  }

  async publicarVersionAprobada(): Promise<void> {
    if (!this.esAdministrador() || this.operacionEnCurso() || this.cargandoDependencias() || !this.dependenciasVerificadas() || this.dependenciasError() || this.dependenciasInconsistentes()) return;
    const target = this.recursoPublicacion();
    const seq = this.solicitudPublicacionSeq;
    const motivo = this.motivoPublicacion.trim();
    if (!target || target.version.estado !== 'APPROVED' || motivo.length < 10 || motivo.length > 500) {
      this.establecerError('La publicación requiere una versión aprobada y un motivo entre 10 y 500 caracteres.');
      return;
    }
    const proposedDependencies = this.dependenciasPublicables().filter(item => this.dependenciaSeleccionada(item));
    const masterId = target.tipo === 'FORMULA' ? (target.version as FormulaVersionDto).formulaId : target.tipo === 'FUNCTION' ? (target.version as FuncionVersionDto).funcionId : (target.version as ParametroVersionDto).parametroId;
    const intent: PublicacionIntentSnapshot = {
      tipo: target.tipo,
      codigo: target.codigo,
      versionId: target.version.id,
      versionRow: target.version.versionRow,
      version: target.version.version,
      hash: target.version.hash,
      masterId,
      motivo,
      dependenciaKeys: proposedDependencies.map(item => this.claveDependencia(item)).sort(),
      generacionDependencias: this.generacionDependencias,
      generacionDetalle: this.solicitudDetalleSeq
    };
    this.publicacionIntento = intent;
    if (!await this.confirmarGuardado('Publicar versión de cálculo', `Se verificará la integridad de la versión y sus ${proposedDependencies.length} dependencias. Esta acción no publica el formulario.`)) return;
    const current = this.recursoPublicacion();
    if (seq !== this.solicitudPublicacionSeq || this.guardando() || !current || this.publicacionIntento !== intent
      || current.tipo !== intent.tipo || current.codigo !== intent.codigo
      || current.version.id !== intent.versionId || current.version.versionRow !== intent.versionRow
      || current.version.version !== intent.version || current.version.hash !== intent.hash
      || this.motivoPublicacion.trim() !== intent.motivo || this.solicitudDetalleSeq !== intent.generacionDetalle
      || this.generacionDependencias !== intent.generacionDependencias) {
      return;
    }
    const currentDependencies = this.dependenciasPublicables();
    const selectedKeys = this.dependenciasSeleccionadas();
    const dependencies = currentDependencies.filter(item => this.dependenciaSeleccionada(item));
    const currentKeys = currentDependencies.map(item => this.claveDependencia(item));
    if (selectedKeys.length !== dependencies.length || new Set(currentKeys).size !== currentDependencies.length
      || selectedKeys.slice().sort().join('\n') !== intent.dependenciaKeys.join('\n')) {
      this.dependenciasInconsistentes.set(true);
      this.establecerError('La lista de dependencias cambió o contiene identidades ambiguas; recárguela y confirme nuevamente.');
      return;
    }
    const dto: PublicarRecursoCalculoDto = {
      hashEsperado: intent.hash,
      versionRow: intent.versionRow,
      motivo: intent.motivo,
      dependencias: dependencies
    };
    this.ejecutar(this.config.publicarRecurso(target.tipo, target.version.id, dto)).subscribe({
      next: () => {
        if (this.solicitudPublicacionSeq !== intent.generacionDependencias || this.solicitudDetalleSeq !== intent.generacionDetalle || this.publicacionIntento !== intent) {
          this.guardando.set(false);
          return;
        }
        this.limpiarContextoPublicacion();
        this.refrescarTrasGuardado(intent.tipo, intent.masterId, intent.versionId, 'La versión se publicó correctamente y quedó registrada en el historial.', intent.generacionDetalle);
      },
      error: error => {
        if (this.solicitudPublicacionSeq !== intent.generacionDependencias || this.solicitudDetalleSeq !== intent.generacionDetalle || this.publicacionIntento !== intent) {
          this.guardando.set(false);
          return;
        }
        this.fallar(error, 'No se pudo publicar la versión. Revise los requisitos e inténtelo nuevamente.', intent.tipo, 'error');
      }
    });
  }

  private cargarDependenciasPublicables(seq: number): void {
    this.cargandoDependencias.set(true);
    this.dependenciasVerificadas.set(false);
    this.dependenciasError.set(null);
    this.dependenciasInconsistentes.set(false);
    this.config.listarDependenciasPublicables().subscribe({
      next: opciones => {
        if (seq !== this.solicitudPublicacionSeq || !this.recursoPublicacion()) return;
        const keys = opciones.map(item => this.claveDependencia(item));
        const duplicate = new Set(keys).size !== keys.length;
        const selectedMissing = this.dependenciasSeleccionadas().some(key => !keys.includes(key));
        this.cargandoDependencias.set(false);
        this.dependenciasPublicables.set(opciones);
        this.dependenciasInconsistentes.set(duplicate || selectedMissing);
        this.dependenciasVerificadas.set(true);
        if (duplicate || selectedMissing) this.establecerError('La lista de dependencias cambió o contiene identidades ambiguas; resuelva la selección antes de publicar.');
      },
      error: error => {
        if (seq !== this.solicitudPublicacionSeq || !this.recursoPublicacion()) return;
        this.cargandoDependencias.set(false);
        this.dependenciasVerificadas.set(false);
        this.dependenciasError.set(this.mensajeError(error, 'No se pudieron cargar las dependencias publicadas y persistidas.'));
        this.establecerError(this.dependenciasError()!);
      }
    });
  }

  private recargarVersiones(tipo: TipoRecursoPublicacion): void {
    const seq = ++this.solicitudDetalleSeq;
    if (tipo === 'FORMULA' && this.formulaSeleccionada()) {
      const item = this.formulaSeleccionada()!;
      this.config.listarFormulaVersiones(item.id, 'local').subscribe({
        next: values => { if (seq === this.solicitudDetalleSeq) this.formulaVersiones.set(values); },
        error: error => { if (seq === this.solicitudDetalleSeq) this.fallar(error, 'El cambio se guardó, pero no se pudo actualizar la vista.', undefined, 'warning'); }
      });
    } else if (tipo === 'FUNCTION' && this.funcionSeleccionada()) {
      const item = this.funcionSeleccionada()!;
      this.config.listarFuncionVersiones(item.id).subscribe({
        next: values => { if (seq === this.solicitudDetalleSeq) this.funcionVersiones.set(values); },
        error: error => { if (seq === this.solicitudDetalleSeq) this.fallar(error, 'El cambio se guardó, pero no se pudo actualizar la vista.', undefined, 'warning'); }
      });
    } else if (tipo === 'PARAMETER' && this.parametroSeleccionado()) {
      const item = this.parametroSeleccionado()!;
      this.config.listarParametroVersiones(item.id).subscribe({
        next: values => { if (seq === this.solicitudDetalleSeq) this.parametroVersiones.set(values); },
        error: error => { if (seq === this.solicitudDetalleSeq) this.fallar(error, 'El cambio se guardó, pero no se pudo actualizar la vista.', undefined, 'warning'); }
      });
    }
  }

  private limpiarContextoPublicacion(): void {
    this.solicitudPublicacionSeq++;
    this.cargandoDependencias.set(false);
    this.dependenciasVerificadas.set(false);
    this.dependenciasError.set(null);
    this.dependenciasInconsistentes.set(false);
    this.recursoPublicacion.set(null);
    this.publicacionIntento = null;
    this.dependenciasSeleccionadas.set([]);
    this.dependenciasPublicables.set([]);
    this.motivoPublicacion = '';
  }

  agregarArgumento(): void { this.funcionArgumentosForm = [...this.funcionArgumentosForm, { posicion: this.funcionArgumentosForm.length + 1, codigo: `ARG_${this.funcionArgumentosForm.length + 1}`, nombre: '', tipo: 'DECIMAL', requerido: true, variadic: false, descripcion: null }]; }
  quitarArgumento(index: number): void { this.funcionArgumentosForm = this.funcionArgumentosForm.filter((_, i) => i !== index).map((item, i) => ({ ...item, posicion: i + 1 })); }

  valorParametro(version: ParametroVersionDto): string {
    const value = version.valorEntero ?? version.valorDecimal ?? version.valorBooleano ?? version.valorTexto ?? version.valorFecha;
    return value === null || value === undefined ? '—' : String(value);
  }

  estadoLabel(estado: string): string { return etiquetaEstadoFormula(estado); }
  esPublicado(estado: string): boolean { return estado === 'PUBLISHED'; }
  etiquetaAccionEstado(estado: EstadoConfiguracion): string {
    return estado === 'IN_REVIEW' ? 'Enviar a revisión' : estado === 'APPROVED' ? 'Aprobar' : estado === 'DRAFT' ? 'Devolver a borrador' : this.estadoLabel(estado);
  }
  iconoAccionEstado(estado: EstadoConfiguracion): ActionIconName {
    return estado === 'APPROVED' ? 'approve' : estado === 'DRAFT' ? 'back' : estado === 'IN_REVIEW' ? 'validate' : 'confirm';
  }

  private crearFormulaDto(): CrearFormulaDto { return { codigo: this.formulaForm.codigo.trim().toUpperCase(), nombre: this.formulaForm.nombre.trim(), descripcion: this.formulaForm.descripcion.trim() || null, versionInicial: { expresion: this.formulaForm.expresion.trim(), tipoResultado: this.formulaForm.tipoResultado } }; }
  private crearFuncionVersionDto(): CrearFuncionVersionDto { return { tipo: this.funcionForm.tipo, tipoResultado: this.funcionForm.tipoResultado, handlerKey: this.funcionForm.tipo === 'NATIVE' ? this.funcionForm.handlerKey.trim() : null, definicionDsl: this.funcionForm.tipo === 'COMPOSITE' ? this.funcionForm.definicionDsl.trim() : null, minArity: Number(this.funcionForm.minArity), maxArity: this.funcionForm.maxArity === null ? null : Number(this.funcionForm.maxArity), argumentos: this.funcionArgumentosForm }; }
  private crearParametroVersionDto(): CrearParametroVersionDto { const f = this.parametroForm; return { tipo: f.tipo, valorEntero: f.tipo === 'INTEGER' ? f.valorEntero : null, valorDecimal: f.tipo === 'DECIMAL' ? f.valorDecimal : null, valorBooleano: f.tipo === 'BOOLEAN' ? f.valorBooleano : null, valorTexto: f.tipo === 'TEXT' ? f.valorTexto : null, valorFecha: f.tipo === 'DATE' ? f.valorFecha || null : null }; }
  recargarTrasConflicto(): void {
    const conflicto = this.conflictoConcurrencia();
    if (!conflicto || this.operacionEnCurso()) return;
    const masterId = conflicto.tipo === 'FORMULA'
      ? this.formulaSeleccionada()?.id ?? null
      : conflicto.tipo === 'FUNCTION'
        ? this.funcionSeleccionada()?.id ?? null
        : this.parametroSeleccionado()?.id ?? null;
    const versionId = conflicto.tipo === 'FUNCTION' ? this.funcionVersionEditando()?.id ?? null : null;
    this.conflictoConcurrencia.set(null);
    this.limpiarMensajes();
    const seq = this.solicitudDetalleSeq;
    this.refrescarTrasGuardado(
      conflicto.tipo,
      masterId,
      versionId,
      'Se recargó la versión vigente desde el servidor. Revise los datos antes de guardar nuevamente.',
      seq
    );
  }

  private refrescarTrasGuardado(
    tipo: TipoRecursoPublicacion,
    masterId: number | null,
    versionId: number | null,
    textoExito: string,
    seqEsperada: number
  ): void {
    this.guardando.set(false);
    if (seqEsperada !== this.solicitudDetalleSeq) return;
    this.sincronizando.set(true);
    const refreshSeq = ++this.solicitudDetalleSeq;
    if (tipo === 'FORMULA') {
      if (masterId !== null) {
        forkJoin({
          formulas: this.config.listarFormulas(this.incluirInactivas(), 'local'),
          versiones: this.config.listarFormulaVersiones(masterId, 'local'),
          usos: this.config.listarFormulaUsages(masterId)
        }).subscribe({
          next: data => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.formulas.set(data.formulas);
            const master = data.formulas.find(item => item.id === masterId) ?? this.formulaSeleccionada();
            if (master) this.formulaSeleccionada.set(master);
            this.formulaVersiones.set(data.versiones);
            this.formulaUsages.set(data.usos);
            this.formulaUsagesVerificadas.set(true);
            this.cerrarEditorFormulaSinLimpiarMensajes();
            this.sincronizando.set(false);
            this.establecerMensaje(textoExito);
          },
          error: error => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.formulaUsagesVerificadas.set(false);
            this.cerrarEditorFormulaSinLimpiarMensajes();
            this.fallar(error, 'Los cambios se guardaron, pero no se pudo actualizar la vista de la fórmula.', undefined, 'warning');
          }
        });
      } else {
        this.config.listarFormulas(this.incluirInactivas(), 'local').subscribe({
          next: formulas => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.formulas.set(formulas);
            this.cerrarEditorFormulaSinLimpiarMensajes();
            this.sincronizando.set(false);
            this.establecerMensaje(textoExito);
          },
          error: error => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.cerrarEditorFormulaSinLimpiarMensajes();
            this.fallar(error, 'Los cambios se guardaron, pero no se pudo actualizar la lista de fórmulas.', undefined, 'warning');
          }
        });
      }
      return;
    }
    if (tipo === 'FUNCTION') {
      if (masterId !== null) {
        this.funcionUsagesCargando.set(true);
        forkJoin({
          funciones: this.config.listarFunciones(this.incluirInactivas()),
          versiones: this.config.listarFuncionVersiones(masterId),
          argumentos: versionId !== null ? this.config.listarFuncionArgumentos(versionId) : of<FuncionArgumentoDto[]>([]),
          usos: this.config.listarRecursoUsages('FUNCTION', masterId).pipe(catchError(() => of<RecursoCalculoUsoDto[] | null>(null)))
        }).subscribe({
          next: data => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.funciones.set(data.funciones);
            const master = data.funciones.find(item => item.id === masterId) ?? this.funcionSeleccionada();
            if (master) this.funcionSeleccionada.set(master);
            this.funcionVersiones.set(data.versiones);
            this.funcionArgumentos.set(data.argumentos);
            this.funcionUsages.set(data.usos ?? []);
            this.funcionUsagesCargando.set(false);
            this.funcionUsagesError.set(data.usos === null ? 'No se pudieron verificar las dependencias publicadas de la función.' : null);
            this.funcionUsagesVerificadas.set(data.usos !== null);
            this.cerrarEditorFuncionSinLimpiarMensajes();
            this.sincronizando.set(false);
            this.establecerMensaje(textoExito);
          },
          error: error => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.funcionUsagesCargando.set(false);
            this.cerrarEditorFuncionSinLimpiarMensajes();
            this.fallar(error, 'Los cambios se guardaron, pero no se pudo actualizar la vista de la función.', undefined, 'warning');
          }
        });
      } else {
        this.config.listarFunciones(this.incluirInactivas()).subscribe({
          next: funciones => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.funciones.set(funciones);
            this.cerrarEditorFuncionSinLimpiarMensajes();
            this.sincronizando.set(false);
            this.establecerMensaje(textoExito);
          },
          error: error => {
            if (refreshSeq !== this.solicitudDetalleSeq) return;
            this.cerrarEditorFuncionSinLimpiarMensajes();
            this.fallar(error, 'Los cambios se guardaron, pero no se pudo actualizar la lista de funciones.', undefined, 'warning');
          }
        });
      }
      return;
    }
    if (masterId !== null) {
      this.parametroUsagesCargando.set(true);
      forkJoin({
        parametros: this.config.listarParametros(this.incluirInactivas()),
        versiones: this.config.listarParametroVersiones(masterId),
        usos: this.config.listarRecursoUsages('PARAMETER', masterId).pipe(catchError(() => of<RecursoCalculoUsoDto[] | null>(null)))
      }).subscribe({
        next: data => {
          if (refreshSeq !== this.solicitudDetalleSeq) return;
          this.parametros.set(data.parametros);
          const master = data.parametros.find(item => item.id === masterId) ?? this.parametroSeleccionado();
          if (master) this.parametroSeleccionado.set(master);
          this.parametroVersiones.set(data.versiones);
          this.parametroUsages.set(data.usos ?? []);
          this.parametroUsagesCargando.set(false);
          this.parametroUsagesError.set(data.usos === null ? 'No se pudieron verificar las dependencias publicadas del parámetro.' : null);
          this.parametroUsagesVerificadas.set(data.usos !== null);
          this.cerrarEditorParametroSinLimpiarMensajes();
          this.sincronizando.set(false);
          this.establecerMensaje(textoExito);
        },
        error: error => {
          if (refreshSeq !== this.solicitudDetalleSeq) return;
          this.parametroUsagesCargando.set(false);
          this.cerrarEditorParametroSinLimpiarMensajes();
          this.fallar(error, 'Los cambios se guardaron, pero no se pudo actualizar la vista del parámetro.', undefined, 'warning');
        }
      });
    } else {
      this.config.listarParametros(this.incluirInactivas()).subscribe({
        next: parametros => {
          if (refreshSeq !== this.solicitudDetalleSeq) return;
          this.parametros.set(parametros);
          this.cerrarEditorParametroSinLimpiarMensajes();
          this.sincronizando.set(false);
          this.establecerMensaje(textoExito);
        },
        error: error => {
          if (refreshSeq !== this.solicitudDetalleSeq) return;
          this.cerrarEditorParametroSinLimpiarMensajes();
          this.fallar(error, 'Los cambios se guardaron, pero no se pudo actualizar la lista de parámetros.', undefined, 'warning');
        }
      });
    }
  }

  private manejarErrorGuardado(error: unknown, fallback: string, tipo: TipoRecursoPublicacion, seqEsperada: number): void {
    this.guardando.set(false);
    if (seqEsperada !== this.solicitudDetalleSeq) return;
    this.fallar(error, fallback, tipo, 'error');
  }

  private cerrarEditorFormulaSinLimpiarMensajes(): void {
    this.modoFormula.set('none');
    this.formulaVersionEditando.set(null);
    this.formulaForm = this.nuevaFormulaForm();
  }

  private cerrarEditorFuncionSinLimpiarMensajes(): void {
    this.modoFuncion.set('none');
    this.funcionVersionEditando.set(null);
    this.funcionForm = this.nuevaFuncionForm();
    this.funcionArgumentosForm = [];
  }

  private cerrarEditorParametroSinLimpiarMensajes(): void {
    this.modoParametro.set('none');
    this.parametroVersionEditando.set(null);
    this.parametroForm = this.nuevoParametroForm();
  }

  private validarFormula(): boolean { if (!this.formulaForm.expresion.trim() || (this.modoFormula() === 'create' && (!this.formulaForm.codigo.trim() || !this.formulaForm.nombre.trim()))) { this.establecerError('Código, nombre y expresión son obligatorios.'); return false; } return true; }
  private validarFuncion(): boolean { if ((this.modoFuncion() === 'create' && (!this.funcionForm.codigo.trim() || !this.funcionForm.nombre.trim())) || (this.funcionForm.tipo === 'NATIVE' && !this.funcionForm.handlerKey.trim()) || (this.funcionForm.tipo === 'COMPOSITE' && !this.funcionForm.definicionDsl.trim())) { this.establecerError('Completa los datos requeridos del contrato de función.'); return false; } return true; }
  private validarParametro(): boolean { if ((this.modoParametro() === 'create' && (!this.parametroForm.codigo.trim() || !this.parametroForm.nombre.trim())) || !this.parametroForm.tipo) { this.establecerError('Código, nombre y tipo son obligatorios.'); return false; } return true; }
  private filtrar<T extends { codigo: string; nombre: string; descripcion?: string | null; estado?: string }>(items: T[]): T[] {
    const q = normalizarBusquedaFormula(this.busqueda());
    if (!q) return items;
    return items.filter(item => [item.codigo, item.nombre, item.descripcion ?? '', item.estado ?? '']
      .some(value => normalizarBusquedaFormula(value).includes(q)));
  }
  private preservarScrollMaster(action: () => void): void {
    const pane = typeof document === 'undefined' ? null : document.querySelector<HTMLElement>('.calculation-workspace > div.grid > section:first-child > .divide-y');
    const scrollTop = pane?.scrollTop ?? 0;
    action();
    if (pane && scrollTop > 0) setTimeout(() => { if (pane.isConnected) pane.scrollTop = scrollTop; }, 50);
  }
  private limpiarMensajes(): void { this.error.set(null); }
  private establecerError(texto: string): void { this.error.set(texto); }
  private establecerMensaje(texto: string): void {
    this.error.set(null);
    this.conflictoConcurrencia.set(null);
    void this.notification.notify({ title: 'Operación completada', message: texto, icon: 'success', confirmVariant: 'success' });
  }
  private esConflictoConcurrencia(error: unknown): boolean { return (error as { status?: number })?.status === 409; }
  private ejecutar<T>(observable: Observable<T>): Observable<T> { this.guardando.set(true); this.limpiarMensajes(); this.conflictoConcurrencia.set(null); return observable; }
  private finalizar(texto: string): void { this.guardando.set(false); this.establecerMensaje(texto); this.sync?.notifyChange('configuracion'); this.cargar(); }
  private fallar(error: unknown, fallback: string, tipoConflicto?: TipoRecursoPublicacion, resultadoOperacion?: 'error' | 'warning'): void {
    this.guardando.set(false);
    this.sincronizando.set(false);
    const texto = this.mensajeError(error, fallback);
    const conflicto = Boolean(tipoConflicto && this.esConflictoConcurrencia(error));
    if (conflicto) {
      const mensajeConflicto = 'El borrador cambió en el servidor. Revise la versión vigente antes de guardar nuevamente.';
      this.error.set(null);
      this.conflictoConcurrencia.set({ tipo: tipoConflicto!, mensaje: mensajeConflicto });
      void this.notification.notify({ title: 'La versión cambió', message: mensajeConflicto, icon: 'warning' });
      return;
    }
    this.conflictoConcurrencia.set(null);
    if (resultadoOperacion) {
      this.error.set(null);
      void this.notification.notify({
        title: resultadoOperacion === 'warning' ? 'Cambios guardados con una actualización pendiente' : 'No se pudo completar la operación',
        message: texto,
        icon: resultadoOperacion,
        confirmVariant: resultadoOperacion === 'warning' ? 'primary' : 'danger'
      });
      return;
    }
    this.establecerError(texto);
  }

  private mensajeEstadoVersion(estado: EstadoConfiguracion): string {
    if (estado === 'IN_REVIEW') return 'La versión se envió a revisión.';
    if (estado === 'DRAFT') return 'La versión volvió a borrador.';
    return `El estado de la versión se actualizó a ${this.estadoLabel(estado).toLowerCase()}.`;
  }

  private etiquetaRecurso(tipo: TipoRecursoPublicacion): string {
    return tipo === 'FORMULA' ? 'la fórmula' : tipo === 'FUNCTION' ? 'la función' : 'el parámetro';
  }
  private mensajeError(error: unknown, fallback: string): string { const value = error as { error?: { mensaje?: string; detail?: string }; message?: string }; return mensajeUsuarioSeguro(value?.error?.mensaje ?? value?.error?.detail ?? value?.message, fallback); }
  private confirmar(text: string): Promise<boolean> {
    return this.confirmarGuardado('Confirmar cambio', text);
  }

  private async confirmarGuardado(title: string, message: string): Promise<boolean> {
    if (this.confirmando()) return false;
    this.confirmando.set(true);
    try {
      return await this.confirmation.confirm({
        title,
        message,
        icon: 'warning',
        confirmLabel: 'Guardar cambios',
        cancelLabel: 'Cancelar',
        confirmIcon: 'save'
      });
    } finally {
      this.confirmando.set(false);
    }
  }
  private nuevaFormulaForm(): FormulaDraftForm { return { codigo: '', nombre: '', descripcion: '', expresion: '', tipoResultado: 'DECIMAL' }; }
  private nuevaFormulaMetadataForm(): FormulaMetadataForm { return { nombre: '', descripcion: '', versionRow: 0 }; }
  private nuevoRecursoMetadataForm(): RecursoMetadataForm { return { nombre: '', descripcion: '', versionRow: 0 }; }
  private nuevaFuncionForm(): FunctionDraftForm { return { codigo: '', nombre: '', descripcion: '', categoria: 'CALCULO', tipo: 'NATIVE', tipoResultado: 'DECIMAL', handlerKey: '', definicionDsl: '', minArity: 1, maxArity: 1 }; }
  private nuevoParametroForm(): ParameterDraftForm { return { codigo: '', nombre: '', descripcion: '', tipo: 'DECIMAL', valorEntero: null, valorDecimal: null, valorBooleano: null, valorTexto: '', valorFecha: '' }; }
  private posicion<T extends { id: number }>(items: T[], selected: T | null): string { const index = selected ? items.findIndex(item => item.id === selected.id) : -1; return index >= 0 ? `${index + 1} de ${items.length}` : `${items.length} resultados`; }
  private siguienteIndice<T extends { id: number }>(items: T[], selected: T | null, delta: -1 | 1): number | null { const index = selected ? items.findIndex(item => item.id === selected.id) : -1; const next = index < 0 ? (delta === 1 ? 0 : -1) : index + delta; return next >= 0 && next < items.length ? next : null; }
}
