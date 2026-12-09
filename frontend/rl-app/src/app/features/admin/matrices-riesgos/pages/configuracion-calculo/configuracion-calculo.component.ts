import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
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
  FuncionArgumentoDto,
  FuncionArgumentoGuardarDto,
  FuncionDto,
  FuncionVersionDto,
  ParametroDto,
  ParametroVersionDto,
  PublicarRecursoCalculoDto
} from '../../models/calculo-configuracion.models';
import { CatalogoMatrices, MetodologiaFormulario } from '../../models/matrices-riesgos.models';
import { MATRIX_FIELDS, MatrixFieldContract } from '../../models/matriz-institucional.contract';
import { etiquetaEstadoFormula, nombreFormulaLegible, normalizarBusquedaFormula } from '../../utils/institutional-formula-label.util';

type ConfigTab = 'formulas' | 'funciones' | 'parametros' | 'reglas' | 'catalogos';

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

type TipoRecursoPublicacion = 'FORMULA' | 'FUNCTION' | 'PARAMETER';
type VersionRecursoCalculo = FormulaVersionDto | FuncionVersionDto | ParametroVersionDto;
interface RecursoAprobadoSeleccionado {
  tipo: TipoRecursoPublicacion;
  codigo: string;
  version: VersionRecursoCalculo;
}

import { ActionIconComponent, ActionIconName } from '../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';

@Component({
  selector: 'app-configuracion-calculo',
  standalone: true,
  imports: [ActionIconComponent, InstitutionalTooltipDirective, CommonModule, FormsModule],
  templateUrl: './configuracion-calculo.component.html',
  styleUrl: './configuracion-calculo.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ConfiguracionCalculoComponent implements OnInit {
  private readonly config = inject(CalculoConfiguracionService);
  private readonly matrices = inject(MatricesRiesgosService);
  private readonly confirmation = inject(InstitutionalConfirmationService);

  readonly tab = signal<ConfigTab>('formulas');
  readonly cargando = signal(true);
  readonly guardando = signal(false);
  readonly confirmando = signal(false);
  readonly cargandoDependencias = signal(false);
  private solicitudDetalleSeq = 0;
  private solicitudPublicacionSeq = 0;
  readonly error = signal<string | null>(null);
  readonly mensaje = signal<string | null>(null);
  readonly busqueda = signal('');
  readonly incluirInactivas = signal(true);
  readonly formulas = signal<FormulaDto[]>([]);
  readonly funciones = signal<FuncionDto[]>([]);
  readonly parametros = signal<ParametroDto[]>([]);
  readonly metodologia = signal<MetodologiaFormulario | null>(null);

  readonly formulaSeleccionada = signal<FormulaDto | null>(null);
  readonly formulaVersiones = signal<FormulaVersionDto[]>([]);
  readonly formulaUsages = signal<FormulaUsageDto[]>([]);
  readonly funcionSeleccionada = signal<FuncionDto | null>(null);
  readonly funcionVersiones = signal<FuncionVersionDto[]>([]);
  readonly funcionArgumentos = signal<FuncionArgumentoDto[]>([]);
  readonly parametroSeleccionado = signal<ParametroDto | null>(null);
  readonly parametroVersiones = signal<ParametroVersionDto[]>([]);
  readonly dependenciasPublicables = signal<DependenciaRecursoCalculoDto[]>([]);
  readonly dependenciasSeleccionadas = signal<string[]>([]);
  readonly recursoPublicacion = signal<RecursoAprobadoSeleccionado | null>(null);
  motivoPublicacion = '';
  readonly catalogoSeleccionado = signal<CatalogoMatrices | null>(null);
  readonly handlerKeys = ['IF_V1', 'IFERROR_V1', 'ROUND_V1', 'ROUNDDOWN_V1', 'MAX_V1', 'MIN_V1', 'MOD_V1', 'OR_V1', 'AND_V1', 'LOOKUP_V1'];

  readonly modoFormula = signal<'none' | 'create' | 'version' | 'edit'>('none');
  readonly modoFormulaMetadata = signal(false);
  readonly modoFuncion = signal<'none' | 'create' | 'version' | 'edit'>('none');
  readonly modoParametro = signal<'none' | 'create' | 'version' | 'edit'>('none');
  readonly formulaVersionEditando = signal<FormulaVersionDto | null>(null);
  readonly funcionVersionEditando = signal<FuncionVersionDto | null>(null);
  readonly parametroVersionEditando = signal<ParametroVersionDto | null>(null);

  formulaForm: FormulaDraftForm = this.nuevaFormulaForm();
  formulaMetadataForm: FormulaMetadataForm = this.nuevaFormulaMetadataForm();
  funcionForm: FunctionDraftForm = this.nuevaFuncionForm();
  parametroForm: ParameterDraftForm = this.nuevoParametroForm();
  funcionArgumentosForm: FuncionArgumentoGuardarDto[] = [];

  ngOnInit(): void { this.cargar(); }

  cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    forkJoin({
      formulas: this.config.listarFormulas(this.incluirInactivas(), 'local'),
      funciones: this.config.listarFunciones(this.incluirInactivas()),
      parametros: this.config.listarParametros(this.incluirInactivas()),
      metodologia: this.matrices.metodologiaVigente()
    }).subscribe({
      next: data => {
        this.formulas.set(data.formulas);
        this.funciones.set(data.funciones);
        this.parametros.set(data.parametros);
        this.metodologia.set(data.metodologia);
        this.cargando.set(false);
      },
      error: error => { this.cargando.set(false); this.error.set(this.mensajeError(error, 'No se pudo cargar la configuración de cálculo.')); }
    });
  }

  seleccionarTab(tab: ConfigTab): void {
    this.solicitudDetalleSeq++;
    this.tab.set(tab);
    this.busqueda.set('');
    this.mensaje.set(null);
    this.error.set(null);
    this.limpiarContextoPublicacion();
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
    this.limpiarContextoPublicacion();
    this.preservarScrollMaster(() => {
      this.formulaSeleccionada.set(item);
      this.modoFormula.set('none');
      this.modoFormulaMetadata.set(false);
    });
    forkJoin({ versiones: this.config.listarFormulaVersiones(item.id, 'local'), usos: this.config.listarFormulaUsages(item.id) }).subscribe({
      next: data => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.formulaVersiones.set(data.versiones);
        this.formulaUsages.set(data.usos);
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.error.set(this.mensajeError(error, 'No se pudo cargar el detalle de la fórmula.'));
      }
    });
  }

  seleccionarFuncion(item: FuncionDto): void {
    const seq = ++this.solicitudDetalleSeq;
    this.limpiarContextoPublicacion();
    this.preservarScrollMaster(() => {
      this.funcionSeleccionada.set(item);
      this.modoFuncion.set('none');
    });
    this.config.listarFuncionVersiones(item.id).subscribe({
      next: versiones => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.funcionVersiones.set(versiones);
        this.funcionArgumentos.set([]);
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.error.set(this.mensajeError(error, 'No se pudo cargar el detalle de la función.'));
      }
    });
  }

  seleccionarFuncionVersion(item: FuncionVersionDto): void {
    const seq = ++this.solicitudDetalleSeq;
    this.funcionVersionEditando.set(item.estado === 'DRAFT' ? item : null);
    this.config.listarFuncionArgumentos(item.id).subscribe({
      next: argumentos => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.funcionArgumentos.set(argumentos);
        if (item.estado === 'DRAFT') {
          this.funcionForm = {
            codigo: this.funcionSeleccionada()?.codigo ?? '',
            nombre: this.funcionSeleccionada()?.nombre ?? '',
            descripcion: this.funcionSeleccionada()?.descripcion ?? '',
            categoria: 'CALCULO',
            tipo: item.tipo,
            tipoResultado: item.tipoResultado,
            handlerKey: item.handlerKey ?? '',
            definicionDsl: item.definicionDsl ?? '',
            minArity: item.minArity,
            maxArity: item.maxArity ?? null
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
        this.error.set(this.mensajeError(error, 'No se pudieron cargar los argumentos de la función.'));
      }
    });
  }

  seleccionarParametro(item: ParametroDto): void {
    const seq = ++this.solicitudDetalleSeq;
    this.limpiarContextoPublicacion();
    this.preservarScrollMaster(() => {
      this.parametroSeleccionado.set(item);
      this.modoParametro.set('none');
    });
    this.config.listarParametroVersiones(item.id).subscribe({
      next: versiones => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.parametroVersiones.set(versiones);
      },
      error: error => {
        if (seq !== this.solicitudDetalleSeq) return;
        this.error.set(this.mensajeError(error, 'No se pudo cargar el detalle del parámetro.'));
      }
    });
  }

  seleccionarCatalogo(item: CatalogoMatrices): void {
    this.catalogoSeleccionado.set(item);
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
    if (version.estado !== 'DRAFT') return;
    this.parametroVersionEditando.set(version);
    this.parametroForm = {
      codigo: this.parametroSeleccionado()?.codigo ?? '',
      nombre: this.parametroSeleccionado()?.nombre ?? '',
      descripcion: this.parametroSeleccionado()?.descripcion ?? '',
      tipo: version.tipo,
      valorEntero: version.valorEntero ?? null,
      valorDecimal: version.valorDecimal ?? null,
      valorBooleano: version.valorBooleano ?? null,
      valorTexto: version.valorTexto ?? '',
      valorFecha: version.valorFecha ?? ''
    };
    this.modoParametro.set('edit');
  }

  cargarFormulaVersion(version: FormulaVersionDto): void {
    this.formulaForm = { codigo: this.formulaSeleccionada()?.codigo ?? '', nombre: this.formulaSeleccionada()?.nombre ?? '', descripcion: this.formulaSeleccionada()?.descripcion ?? '', expresion: version.expresion, tipoResultado: version.tipoResultado };
    this.formulaVersionEditando.set(version);
    this.modoFormula.set('edit');
  }

  prepararEdicionFormulaMetadata(item = this.formulaSeleccionada()): void {
    if (!item) return;
    this.formulaMetadataForm = { nombre: item.nombre, descripcion: item.descripcion ?? '', versionRow: item.versionRow };
    this.modoFormulaMetadata.set(true);
    this.modoFormula.set('none');
  }

  formulaMetadataFormularioValido(): boolean {
    return this.formulaMetadataForm.nombre.trim().length > 0
      && this.formulaMetadataForm.nombre.trim().length <= 150
      && this.formulaMetadataForm.descripcion.trim().length <= 1000;
  }

  formulaNombreVisible(item: FormulaDto): string { return nombreFormulaLegible(item); }

  prepararNuevaFormula(): void { this.formulaForm = this.nuevaFormulaForm(); this.modoFormula.set('create'); this.formulaSeleccionada.set(null); }
  prepararVersionFormula(): void { this.formulaForm = this.nuevaFormulaForm(); this.formulaVersionEditando.set(null); this.modoFormula.set('version'); }
  prepararNuevaFuncion(): void { this.funcionForm = this.nuevaFuncionForm(); this.funcionArgumentosForm = []; this.modoFuncion.set('create'); this.funcionSeleccionada.set(null); }
  prepararVersionFuncion(): void { this.funcionForm = this.nuevaFuncionForm(); this.funcionArgumentosForm = []; this.funcionVersionEditando.set(null); this.modoFuncion.set('version'); }
  prepararNuevoParametro(): void { this.parametroForm = this.nuevoParametroForm(); this.modoParametro.set('create'); this.parametroSeleccionado.set(null); }
  prepararVersionParametro(): void { this.parametroForm = this.nuevoParametroForm(); this.parametroVersionEditando.set(null); this.modoParametro.set('version'); }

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
    return this.guardando() || this.confirmando();
  }

  async guardarFormula(): Promise<void> {
    if (!this.validarFormula()) return;
    if (!await this.confirmarGuardado('Guardar fórmula', '¿Desea guardar los cambios de la fórmula?')) return;
    const versionDto = { expresion: this.formulaForm.expresion.trim(), tipoResultado: this.formulaForm.tipoResultado };
    const request = this.modoFormula() === 'create'
      ? this.config.crearFormula(this.crearFormulaDto())
      : this.modoFormula() === 'edit' && this.formulaVersionEditando()
        ? this.config.actualizarFormulaBorrador(this.formulaVersionEditando()!.id, { ...versionDto, versionRow: this.formulaVersionEditando()!.versionRow })
        : this.config.crearFormulaVersion(this.formulaSeleccionada()!.id, versionDto);
    this.ejecutar(request)
      .subscribe({ next: () => this.finalizar('Fórmula guardada correctamente.'), error: error => this.fallar(error, 'No se pudo guardar la fórmula.') });
  }

  async guardarFormulaMetadata(): Promise<void> {
    const formula = this.formulaSeleccionada();
    if (!formula || !this.formulaMetadataFormularioValido()) {
      this.error.set('El nombre descriptivo es obligatorio y la descripción no puede exceder 1000 caracteres.');
      return;
    }
    if (!await this.confirmarGuardado('Guardar metadatos de fórmula', '¿Desea guardar el nombre y la descripción de esta fórmula?')) return;
    const dto: ActualizarFormulaMetadataDto = {
      nombre: this.formulaMetadataForm.nombre.trim(),
      descripcion: this.formulaMetadataForm.descripcion.trim() || null,
      versionRow: this.formulaMetadataForm.versionRow
    };
    this.ejecutar(this.config.actualizarFormulaMetadata(formula.id, dto)).subscribe({
      next: () => {
        this.config.obtenerFormula(formula.id).subscribe({
          next: actualizada => {
            this.formulas.update(items => items.map(item => item.id === actualizada.id ? actualizada : item));
            this.formulaSeleccionada.set(actualizada);
            this.modoFormulaMetadata.set(false);
            this.guardando.set(false);
            this.mensaje.set('Metadatos descriptivos actualizados correctamente.');
          },
          error: error => this.fallar(error, 'Los metadatos se guardaron, pero no se pudo refrescar la fórmula.')
        });
      },
      error: error => this.fallar(error, 'No se pudieron actualizar los metadatos de la fórmula.')
    });
  }

  async guardarFormulaBorrador(version: FormulaVersionDto): Promise<void> {
    if (version.estado !== 'DRAFT' || !this.formulaForm.expresion.trim()) return;
    if (!await this.confirmarGuardado('Guardar borrador de fórmula', '¿Desea guardar los cambios del borrador?')) return;
    const dto: ActualizarFormulaBorradorDto = { expresion: this.formulaForm.expresion.trim(), tipoResultado: this.formulaForm.tipoResultado, versionRow: version.versionRow };
    this.ejecutar(this.config.actualizarFormulaBorrador(version.id, dto)).subscribe({ next: () => { this.finalizar('Borrador de fórmula actualizado.'); if (this.formulaSeleccionada()) this.seleccionarFormula(this.formulaSeleccionada()!); }, error: error => this.fallar(error, 'No se pudo actualizar el borrador de fórmula.') });
  }

  async cambiarEstadoFormula(item: FormulaDto, estado: 'INACTIVE' | 'ACTIVE' | 'RETIRED'): Promise<void> {
    if (!await this.confirmar(`¿Cambiar el estado de ${item.codigo}?`)) return;
    const dto: CambiarEstadoConfiguracionDto = { estado, versionRow: item.versionRow };
    this.ejecutar(this.config.cambiarEstadoFormula(item.id, dto)).subscribe({ next: () => { this.finalizar('Estado de fórmula actualizado.'); this.cargar(); }, error: error => this.fallar(error, 'No se pudo cambiar el estado de la fórmula.') });
  }

  async guardarFuncion(): Promise<void> {
    if (!this.validarFuncion()) return;
    if (!await this.confirmarGuardado('Guardar función', '¿Desea guardar los cambios de la función?')) return;
    const version: CrearFuncionVersionDto = this.crearFuncionVersionDto();
    const observable = this.modoFuncion() === 'create'
      ? this.config.crearFuncion({ codigo: this.funcionForm.codigo.trim().toUpperCase(), nombre: this.funcionForm.nombre.trim(), descripcion: this.funcionForm.descripcion.trim() || null, categoria: this.funcionForm.categoria.trim() || 'CALCULO', versionInicial: version })
      : this.modoFuncion() === 'edit' && this.funcionVersionEditando()
        ? this.config.actualizarFuncionBorrador(this.funcionVersionEditando()!.id, { ...version, versionRow: this.funcionVersionEditando()!.versionRow })
        : this.config.crearFuncionVersion(this.funcionSeleccionada()!.id, version);
    this.ejecutar(observable).subscribe({ next: () => this.finalizar('Función guardada correctamente.'), error: error => this.fallar(error, 'No se pudo guardar la función.') });
  }

  async guardarParametro(): Promise<void> {
    if (!this.validarParametro()) return;
    if (!await this.confirmarGuardado('Guardar parámetro', '¿Desea guardar los cambios del parámetro?')) return;
    const version = this.crearParametroVersionDto();
    const observable = this.modoParametro() === 'create'
      ? this.config.crearParametro({ codigo: this.parametroForm.codigo.trim().toUpperCase(), nombre: this.parametroForm.nombre.trim(), descripcion: this.parametroForm.descripcion.trim() || null, versionInicial: version })
      : this.modoParametro() === 'edit' && this.parametroVersionEditando()
        ? this.config.actualizarParametroBorrador(this.parametroVersionEditando()!.id, { ...version, versionRow: this.parametroVersionEditando()!.versionRow })
        : this.config.crearParametroVersion(this.parametroSeleccionado()!.id, version);
    this.ejecutar(observable).subscribe({ next: () => this.finalizar('Parámetro guardado correctamente.'), error: error => this.fallar(error, 'No se pudo guardar el parámetro.') });
  }

  async actualizarFuncionBorrador(version: FuncionVersionDto): Promise<void> {
    if (version.estado !== 'DRAFT' || !this.validarFuncion()) return;
    if (!await this.confirmarGuardado('Guardar borrador de función', '¿Desea guardar los cambios del borrador?')) return;
    const dto: ActualizarFuncionBorradorDto = { ...this.crearFuncionVersionDto(), versionRow: version.versionRow };
    this.ejecutar(this.config.actualizarFuncionBorrador(version.id, dto)).subscribe({ next: () => { this.finalizar('Borrador de función actualizado.'); if (this.funcionSeleccionada()) this.seleccionarFuncion(this.funcionSeleccionada()!); }, error: error => this.fallar(error, 'No se pudo actualizar el borrador de función.') });
  }

  async actualizarParametroBorrador(version: ParametroVersionDto): Promise<void> {
    if (version.estado !== 'DRAFT' || !this.validarParametro()) return;
    if (!await this.confirmarGuardado('Guardar borrador de parámetro', '¿Desea guardar los cambios del borrador?')) return;
    const dto: ActualizarParametroBorradorDto = { ...this.crearParametroVersionDto(), versionRow: version.versionRow };
    this.ejecutar(this.config.actualizarParametroBorrador(version.id, dto)).subscribe({ next: () => { this.finalizar('Borrador de parámetro actualizado.'); if (this.parametroSeleccionado()) this.seleccionarParametro(this.parametroSeleccionado()!); }, error: error => this.fallar(error, 'No se pudo actualizar el borrador de parámetro.') });
  }

  async cambiarEstadoVersion(kind: 'function' | 'parameter', item: FuncionVersionDto | ParametroVersionDto, estado: EstadoConfiguracion): Promise<void> {
    if (estado === 'PUBLISHED') { this.error.set('La publicación requiere la validación del Publication Gate único.'); return; }
    if (!await this.confirmar(`¿Cambiar el estado de la versión a ${this.estadoLabel(estado)}?`)) return;
    const dto: CambiarEstadoConfiguracionDto = { estado, versionRow: item.versionRow };
    const request = kind === 'function' ? this.config.cambiarEstadoFuncionVersion(item.id, dto) : this.config.cambiarEstadoParametroVersion(item.id, dto);
    this.ejecutar(request).subscribe({ next: () => { this.finalizar('Estado actualizado.'); if (kind === 'function' && this.funcionSeleccionada()) this.seleccionarFuncion(this.funcionSeleccionada()!); if (kind === 'parameter' && this.parametroSeleccionado()) this.seleccionarParametro(this.parametroSeleccionado()!); }, error: error => this.fallar(error, 'No se pudo cambiar el estado.') });
  }

  estadosVersionPermitidos(estado: EstadoConfiguracion): EstadoConfiguracion[] {
    if (estado === 'DRAFT') return ['IN_REVIEW'];
    if (estado === 'IN_REVIEW') return ['DRAFT', 'APPROVED'];
    if (estado === 'APPROVED') return ['DRAFT'];
    return [];
  }

  async cambiarCicloVersion(kind: TipoRecursoPublicacion, codigo: string, item: VersionRecursoCalculo, estado: EstadoConfiguracion): Promise<void> {
    if (this.operacionEnCurso() || estado === 'PUBLISHED' || !this.estadosVersionPermitidos(item.estado).includes(estado)) return;
    const seq = this.solicitudDetalleSeq;
    if (!await this.confirmar(`¿${this.estadoLabel(estado)} la versión ${codigo} v${item.version}?`)) return;
    if (seq !== this.solicitudDetalleSeq || this.guardando()) return;
    const dto: CambiarEstadoConfiguracionDto = { estado, versionRow: item.versionRow };
    const request = kind === 'FORMULA'
      ? this.config.cambiarEstadoFormulaVersion(item.id, dto)
      : kind === 'FUNCTION'
        ? this.config.cambiarEstadoFuncionVersion(item.id, dto)
        : this.config.cambiarEstadoParametroVersion(item.id, dto);
    this.ejecutar(request).subscribe({
      next: () => {
        this.finalizar(`Versión ${codigo} v${item.version}: ${this.estadoLabel(estado)}.`);
        this.recargarVersiones(kind);
      },
      error: error => this.fallar(error, 'No se pudo cambiar el estado de la versión.')
    });
  }

  prepararPublicacion(tipo: TipoRecursoPublicacion, codigo: string, version: VersionRecursoCalculo): void {
    if (version.estado !== 'APPROVED' || this.operacionEnCurso()) return;
    const seq = ++this.solicitudPublicacionSeq;
    this.error.set(null);
    this.mensaje.set(null);
    this.recursoPublicacion.set({ tipo, codigo, version });
    this.dependenciasSeleccionadas.set([]);
    this.motivoPublicacion = '';
    this.dependenciasPublicables.set([]);
    this.cargandoDependencias.set(true);
    this.config.listarDependenciasPublicables().subscribe({
      next: opciones => {
        if (seq !== this.solicitudPublicacionSeq) return;
        this.cargandoDependencias.set(false);
        this.dependenciasPublicables.set(opciones);
      },
      error: error => {
        if (seq !== this.solicitudPublicacionSeq) return;
        this.cargandoDependencias.set(false);
        this.recursoPublicacion.set(null);
        this.fallar(error, 'No se pudieron cargar las dependencias publicadas y persistidas.');
      }
    });
  }

  cancelarPublicacion(): void {
    this.limpiarContextoPublicacion();
  }

  claveDependencia(item: DependenciaRecursoCalculoDto): string {
    return `${item.tipo}|${item.versionId}|${item.revisionCatalogoId ?? ''}|${item.hash}`;
  }

  dependenciaSeleccionada(item: DependenciaRecursoCalculoDto): boolean {
    return this.dependenciasSeleccionadas().includes(this.claveDependencia(item));
  }

  seleccionarDependencia(item: DependenciaRecursoCalculoDto, checked: boolean): void {
    const key = this.claveDependencia(item);
    this.dependenciasSeleccionadas.update(items => checked
      ? items.includes(key) ? items : [...items, key]
      : items.filter(value => value !== key));
  }

  async publicarVersionAprobada(): Promise<void> {
    if (this.operacionEnCurso() || this.cargandoDependencias()) return;
    const target = this.recursoPublicacion();
    const seq = this.solicitudPublicacionSeq;
    const motivo = this.motivoPublicacion.trim();
    if (!target || target.version.estado !== 'APPROVED' || motivo.length < 10) {
      this.error.set('La publicación requiere una versión aprobada y un motivo de al menos 10 caracteres.');
      return;
    }
    const dependencies = this.dependenciasPublicables().filter(item => this.dependenciaSeleccionada(item));
    if (!await this.confirmarGuardado('Publicar versión de cálculo', `Publication Gate verificará ${target.codigo} v${target.version.version}, su hash, ${dependencies.length} pins explícitos y sus dependencias. Esta acción no publica el formulario.`)) return;
    const current = this.recursoPublicacion();
    if (seq !== this.solicitudPublicacionSeq || this.guardando() || !current
      || current.tipo !== target.tipo
      || current.version.id !== target.version.id
      || current.version.versionRow !== target.version.versionRow
      || current.version.hash !== target.version.hash) {
      return;
    }
    const dto: PublicarRecursoCalculoDto = {
      hashEsperado: target.version.hash,
      versionRow: target.version.versionRow,
      motivo,
      dependencias: dependencies
    };
    this.ejecutar(this.config.publicarRecurso(target.tipo, target.version.id, dto)).subscribe({
      next: () => {
        this.limpiarContextoPublicacion();
        this.finalizar(`La versión ${target.codigo} v${target.version.version} superó Publication Gate y se publicó con auditoría.`);
        this.recargarVersiones(target.tipo);
      },
      error: error => this.fallar(error, 'Publication Gate rechazó la versión; no se confirmó la publicación.')
    });
  }

  private recargarVersiones(tipo: TipoRecursoPublicacion): void {
    const seq = ++this.solicitudDetalleSeq;
    if (tipo === 'FORMULA' && this.formulaSeleccionada()) {
      const item = this.formulaSeleccionada()!;
      this.config.listarFormulaVersiones(item.id, 'local').subscribe({
        next: values => { if (seq === this.solicitudDetalleSeq) this.formulaVersiones.set(values); },
        error: error => { if (seq === this.solicitudDetalleSeq) this.fallar(error, 'El estado se guardó, pero no se pudo recargar la fórmula.'); }
      });
    } else if (tipo === 'FUNCTION' && this.funcionSeleccionada()) {
      const item = this.funcionSeleccionada()!;
      this.config.listarFuncionVersiones(item.id).subscribe({
        next: values => { if (seq === this.solicitudDetalleSeq) this.funcionVersiones.set(values); },
        error: error => { if (seq === this.solicitudDetalleSeq) this.fallar(error, 'El estado se guardó, pero no se pudo recargar la función.'); }
      });
    } else if (tipo === 'PARAMETER' && this.parametroSeleccionado()) {
      const item = this.parametroSeleccionado()!;
      this.config.listarParametroVersiones(item.id).subscribe({
        next: values => { if (seq === this.solicitudDetalleSeq) this.parametroVersiones.set(values); },
        error: error => { if (seq === this.solicitudDetalleSeq) this.fallar(error, 'El estado se guardó, pero no se pudo recargar el parámetro.'); }
      });
    }
  }

  private limpiarContextoPublicacion(): void {
    this.solicitudPublicacionSeq++;
    this.cargandoDependencias.set(false);
    this.recursoPublicacion.set(null);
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
  private validarFormula(): boolean { if (!this.formulaForm.expresion.trim() || (this.modoFormula() === 'create' && (!this.formulaForm.codigo.trim() || !this.formulaForm.nombre.trim()))) { this.error.set('Código, nombre y expresión son obligatorios.'); return false; } return true; }
  private validarFuncion(): boolean { if ((this.modoFuncion() === 'create' && (!this.funcionForm.codigo.trim() || !this.funcionForm.nombre.trim())) || (this.funcionForm.tipo === 'NATIVE' && !this.funcionForm.handlerKey.trim()) || (this.funcionForm.tipo === 'COMPOSITE' && !this.funcionForm.definicionDsl.trim())) { this.error.set('Completa los datos requeridos del contrato de función.'); return false; } return true; }
  private validarParametro(): boolean { if ((this.modoParametro() === 'create' && (!this.parametroForm.codigo.trim() || !this.parametroForm.nombre.trim())) || !this.parametroForm.tipo) { this.error.set('Código, nombre y tipo son obligatorios.'); return false; } return true; }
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
  private ejecutar(observable: import('rxjs').Observable<unknown>): import('rxjs').Observable<unknown> { this.guardando.set(true); this.error.set(null); return observable; }
  private finalizar(texto: string): void { this.guardando.set(false); this.mensaje.set(texto); this.cargar(); }
  private fallar(error: unknown, fallback: string): void { this.guardando.set(false); this.error.set(this.mensajeError(error, fallback)); }
  private mensajeError(error: unknown, fallback: string): string { const value = error as { error?: { mensaje?: string }; message?: string }; return value?.error?.mensaje || value?.message || fallback; }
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
  private nuevaFuncionForm(): FunctionDraftForm { return { codigo: '', nombre: '', descripcion: '', categoria: 'CALCULO', tipo: 'NATIVE', tipoResultado: 'DECIMAL', handlerKey: '', definicionDsl: '', minArity: 1, maxArity: 1 }; }
  private nuevoParametroForm(): ParameterDraftForm { return { codigo: '', nombre: '', descripcion: '', tipo: 'DECIMAL', valorEntero: null, valorDecimal: null, valorBooleano: null, valorTexto: '', valorFecha: '' }; }
  private posicion<T extends { id: number }>(items: T[], selected: T | null): string { const index = selected ? items.findIndex(item => item.id === selected.id) : -1; return index >= 0 ? `${index + 1} de ${items.length}` : `${items.length} resultados`; }
  private siguienteIndice<T extends { id: number }>(items: T[], selected: T | null, delta: -1 | 1): number | null { const index = selected ? items.findIndex(item => item.id === selected.id) : -1; const next = index < 0 ? (delta === 1 ? 0 : -1) : index + delta; return next >= 0 && next < items.length ? next : null; }
}
