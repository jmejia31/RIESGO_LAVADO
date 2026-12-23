import { ChangeDetectionStrategy, ChangeDetectorRef, Component, EventEmitter, Input, Output, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { CAMPO_CONTROLES_VINCULADOS, CampoBuilderModel, FormulaCoincidenciaEstado, TipoControlBuilder, TipoControlDefinicion, obtenerCampoMitigacionVinculada, claveFormularioCanonica } from '../../../models/form-builder.models';
import { CampoCanonicoDescriptor, esObligatoriedadConfigurableCanonica, obtenerCampoCanonico, requiereCapturaManualCanonica } from '../../../models/campo-canonico-registry';
import { CampoFormulario, RespuestasFormulario } from '../../../models/matrices-riesgos.models';
import { FormulaVersionSelectorOption } from '../../../models/calculo-configuracion.models';
import { evaluarFormulaCampo, FormulaErrorCode, ResultadoEvaluacionFormula } from '../../../utils/dynamic-formula-evaluator.util';
import { catalogoCanonicoCompatibleConCampo } from '../../../utils/matrices-riesgos-catalogos-canonicos';

export interface InspectorCatalogoOption {
  codigo: string;
  nombre: string;
  cantidadElementos: number;
  rolSemantico?: string | null;
  origen?: 'formulario' | 'biblioteca';
  pendienteAprobacion?: boolean;
}

import { ActionIconComponent } from '../../../../../../shared/components/action-icon/action-icon.component';
import { BoundedSelectComponent, BoundedSelectOption } from '../../../../../../shared/components/bounded-select/bounded-select.component';
import { InstitutionalTooltipDirective } from '../../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { InstitutionalConfirmationService } from '../../../../../../shared/confirmation/institutional-confirmation.service';
import { campoMatrizFormula, esFormulaCentralVinculada, etiquetaFormulaVersion, etiquetaReferenciaFormulaCentral, formulaVersionVinculada, nombreFormulaLegible, normalizarBusquedaFormula } from '../../../utils/institutional-formula-label.util';

@Component({
  selector: 'app-form-builder-inspector',
  standalone: true,
  imports: [ActionIconComponent, BoundedSelectComponent, InstitutionalTooltipDirective, CommonModule, FormsModule],
  templateUrl: './form-builder-inspector.component.html',
  styleUrls: ['./form-builder-inspector.component.scss', './form-builder-inspector.component.responsive.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class FormBuilderInspectorComponent {
  private cdr = inject(ChangeDetectorRef);
  private readonly confirmation = inject(InstitutionalConfirmationService);
  readonly nombreFormulaLegible = nombreFormulaLegible;
  readonly etiquetaFormulaVersion = etiquetaFormulaVersion;
  readonly campoMatrizFormula = campoMatrizFormula;
  readonly formulaVersionVinculada = formulaVersionVinculada;

  private _campoActivo: CampoBuilderModel | null = null;
  @Input()
  set campoActivo(val: CampoBuilderModel | null) {
    this._campoActivo = val;
    this.cdr.markForCheck();
  }
  get campoActivo(): CampoBuilderModel | null {
    return this._campoActivo;
  }

  @Input() soloLectura: boolean = false;
  @Input() tiposControles: TipoControlDefinicion[] = [];
  @Input() catalogosDisponibles: InspectorCatalogoOption[] = [];
  @Input() formulaVersionesDisponibles: FormulaVersionSelectorOption[] = [];
  @Input() camposFormulario: CampoBuilderModel[] = [];
  @Input() formulaCoincidencias: Readonly<Record<string, FormulaCoincidenciaEstado>> = {};

  @Output() propiedadCambiada = new EventEmitter<void>();
  @Output() formulaCoincidenciaInvalidada = new EventEmitter<string>();
  @Output() navegarCatalogos = new EventEmitter<void>();

  // Estado UI de acordeones colapsables (exclusivo de UI, nunca persistido)
  seccionesAbiertas: Record<'general' | 'reglas' | 'datos' | 'presentacion' | 'condiciones' | 'ayuda', boolean> = {
    general: true,
    reglas: false,
    datos: false,
    presentacion: false,
    condiciones: false,
    ayuda: false
  };

  informacionInstitucionalAbierta = false;

  nuevaOpcionTexto = '';

  toggleInformacionInstitucional(): void {
    this.informacionInstitucionalAbierta = !this.informacionInstitucionalAbierta;
    this.cdr.markForCheck();
  }

  toggleSeccion(seccion: 'general' | 'reglas' | 'datos' | 'presentacion' | 'condiciones' | 'ayuda'): void {
    const estabaAbierta = this.seccionesAbiertas[seccion];
    this.seccionesAbiertas = {
      general: !estabaAbierta && seccion === 'general',
      reglas: !estabaAbierta && seccion === 'reglas',
      datos: !estabaAbierta && seccion === 'datos',
      presentacion: !estabaAbierta && seccion === 'presentacion',
      condiciones: !estabaAbierta && seccion === 'condiciones',
      ayuda: !estabaAbierta && seccion === 'ayuda'
    };
    this.cdr.markForCheck();
  }

  get definicionTipoActual(): TipoControlDefinicion | undefined {
    if (!this.campoActivo) return undefined;
    return this.tiposControles.find(t => t.tipo === this.campoActivo?.tipo);
  }

  get campoCanonicoActual(): CampoCanonicoDescriptor | undefined {
    return obtenerCampoCanonico(this.campoActivo?.campoCanonicoId);
  }

  get esCampoCanonico(): boolean {
    return !!this.campoCanonicoActual;
  }

  get campoCanonicoProtegido(): boolean {
    const modo = this.campoCanonicoActual?.modo;
    return !!modo && modo !== 'INPUT' && modo !== 'CONDITIONAL';
  }

  get obligatoriedadProtegida(): boolean {
    const descriptor = this.campoCanonicoActual;
    if (!descriptor) return false;
    return this.campoCanonicoProtegido || !esObligatoriedadConfigurableCanonica(descriptor);
  }

  get propiedadesProtegidasTexto(): string {
    return this.campoCanonicoActual?.propiedadesProtegidas.join(', ') ?? '';
  }

  get bloqueInstitucionalTexto(): string {
    const descriptor = this.campoCanonicoActual;
    return descriptor ? `Bloque ${descriptor.bloque} · ${descriptor.bloqueEtiqueta}` : '';
  }

  get fuenteInstitucionalTexto(): string {
    return this.campoCanonicoActual?.fuente ?? this.campoActivo?.fuenteInstitucional ?? '';
  }

  get fuenteInstitucionalLegible(): string {
    const etiquetas: Record<string, string> = {
      SYSTEM: 'Dato generado por el sistema',
      EVALUATION: 'Información de la evaluación',
      RISK_MASTER: 'Catálogo institucional de riesgos',
      EXCEL_FORMULA: 'Cálculo institucional',
      OPERATIONAL: 'Registro operativo institucional'
    };
    const fuente = this.fuenteInstitucionalTexto;
    return etiquetas[fuente] ?? (fuente || 'Fuente institucional');
  }

  get atributoInstitucionalTexto(): string {
    return this.campoCanonicoActual?.atributoFuente ?? this.campoActivo?.atributoInstitucional ?? '';
  }

  get cardinalidadInstitucionalTexto(): string {
    const cardinalidad = this.campoCanonicoActual?.cardinalidad;
    return cardinalidad === 'SINGLE_VALUE' ? '1:1 · valor único' : cardinalidad === 'ONE_TO_MANY_PER_PLAN' ? '1:N · por plan' : cardinalidad === 'ONE_TO_MANY' ? '1:N · colección' : this.campoActivo?.cardinalidad ?? '';
  }

  get condicionalidadInstitucionalTexto(): string {
    const condicionalidad = this.campoCanonicoActual?.condicionalidad ?? this.campoActivo?.condicionalidad ?? '';
    const etiquetas: Record<string, string> = {
      APPLIES_ALWAYS: 'Aplica siempre',
      APPLIES_WHEN_DECLARED_IN_VERSION: 'Aplica cuando se declara en la versión',
      APPLIES_WHEN_RISK_RESPONSE_REQUIRES: 'Aplica cuando la respuesta al riesgo lo requiere',
      APPLIES_WHEN_MITIGATION_APPLIES: 'Aplica cuando la mitigación corresponde',
      ONLY_GTIC: 'Aplica únicamente para GTIC',
      ONLY_WHEN_PREVENTIVE_CONTROL_EXISTS: 'Aplica cuando existe al menos un control preventivo',
      ONLY_WHEN_DETECTIVE_CONTROL_EXISTS: 'Aplica cuando existe al menos un control detectivo',
      ONLY_WHEN_CORRECTIVE_CONTROL_EXISTS: 'Aplica cuando existe al menos un control correctivo',
      ONLY_WHEN_CONTROLS_EXIST: 'Aplica cuando existen controles',
      ONLY_WHEN_MITIGATION_REQUIRED: 'Aplica cuando la mitigación es requerida',
      ONLY_MONITORING_CYCLE: 'Aplica únicamente durante el ciclo de monitoreo',
      APPLIES_WHEN_UGR_AUTHORIZED: 'Aplica cuando UGR lo autoriza'
    };
    return etiquetas[condicionalidad] ?? (condicionalidad ? 'Condición institucional específica' : 'Condición institucional no especificada');
  }

  get requiereCatalogo(): boolean {
    if (!this.campoActivo) return false;
    return this.definicionTipoActual?.requiereCatalogo ?? false;
  }

  get requiereOpciones(): boolean {
    if (!this.campoActivo) return false;
    return this.definicionTipoActual?.requiereOpciones ?? false;
  }

  get requiereFormula(): boolean {
    if (!this.campoActivo) return false;
    return this.definicionTipoActual?.requiereFormula ?? false;
  }

  get permiteAlternarTextoSelector(): boolean {
    const canonicalId = this.campoCanonicoActual?.campoCanonicoId;
    return canonicalId === 3 || canonicalId === 14;
  }

  get permiteValorManualCanonico(): boolean {
    return this.campoCanonicoActual?.campoCanonicoId === 14;
  }

  get catalogosCompatibles(): InspectorCatalogoOption[] {
    const elegiblesCaptura = this.catalogosDisponibles.filter(catalogo => catalogo.rolSemantico?.trim().toUpperCase() !== 'CALCULO');
    const canonicalId = this.campoCanonicoActual?.campoCanonicoId;
    if (!canonicalId) return elegiblesCaptura;
    if (canonicalId === 3) return elegiblesCaptura.filter(catalogo => catalogo.codigo === 'MR_AREA_PRINCIPAL');
    if (canonicalId === 14) return elegiblesCaptura.filter(catalogo => catalogo.codigo === 'MR_AREA_RESPONSABLE');
    return elegiblesCaptura.filter(catalogo => catalogoCanonicoCompatibleConCampo(canonicalId, catalogo.codigo));
  }

  get tiposControlCampoActivo(): TipoControlDefinicion[] {
    if (!this.permiteAlternarTextoSelector) return this.tiposControles;
    return this.tiposControles.filter(tipo => tipo.tipo === 'texto' || tipo.tipo === 'selector-catalogo');
  }

  get catalogoActualIncompatible(): InspectorCatalogoOption | null {
    const code = this.campoActivo?.codigoCatalogo;
    if (!code) return null;
    const actual = this.catalogosDisponibles.find(catalogo => catalogo.codigo === code);
    const esCalculo = actual?.rolSemantico?.trim().toUpperCase() === 'CALCULO';
    if (!esCalculo && (!this.campoCanonicoActual || catalogoCanonicoCompatibleConCampo(this.campoCanonicoActual.campoCanonicoId, code))) return null;
    return actual ?? {
      codigo: code,
      nombre: code,
      cantidadElementos: 0
    };
  }

  get catalogoCompatiblePendiente(): boolean {
    return !!this.campoCanonicoActual && this.catalogosCompatibles.length === 0;
  }

  get esFormula(): boolean {
    return this.campoActivo?.tipo === 'formula';
  }

  get esControlesVinculados(): boolean {
    return this.campoActivo?.tipo === CAMPO_CONTROLES_VINCULADOS.tipo;
  }

  get esMitigacionVinculada(): boolean {
    return this.campoActivo?.tipo === 'mitigacion-vinculada'
      && !!obtenerCampoMitigacionVinculada(this.campoActivo.campoCanonicoId);
  }

  get etiquetaVisibleConfigurable(): boolean {
    return this.campoCanonicoActual?.configurabilidad.etiquetaVisible !== false;
  }

  get formulaModoActual(): 'central' | 'manual' {
    return this.campoActivo?.formulaModo
      ?? (this.campoActivo?.formulaVersionId ? 'central' : 'manual');
  }

  /**
   * Datos sintéticos controlados para que el editor muestre el resultado sin
   * ejecutar fórmulas arbitrarias ni depender de respuestas institucionales.
   */
  get formulaRespuestasSinteticas(): RespuestasFormulario {
    const respuestas: RespuestasFormulario = {
      frecuencia_inherente: 2,
      impacto_inherente: 3,
      control_preventivo: 1,
      control_detectivo: 1,
      control_correctivo: 1
    };
    const campos = [...this.camposFormulario, ...(this.campoActivo ? [this.campoActivo] : [])];
    for (const campo of campos) {
      const clave = campo.clave.trim().toLowerCase();
      if (!clave || clave in respuestas) continue;
      respuestas[clave] = campo.tipo === 'checkbox' ? true : campo.tipo === 'numero' || campo.tipo === 'formula' ? 2 : 'VALOR_SINTETICO';
    }
    return respuestas;
  }

  get formulaCamposMap(): Map<string, CampoFormulario> {
    const campos = [...this.camposFormulario, ...(this.campoActivo ? [this.campoActivo] : [])];
    return new Map(campos.filter(campo => !!campo.clave.trim()).map(campo => [campo.clave.trim().toLowerCase(), campo as CampoFormulario]));
  }

  get formulaPreviewResult(): ResultadoEvaluacionFormula | null {
    if (this.formulaModoActual !== 'manual' || !this.campoActivo?.formula?.trim()) return null;
    return evaluarFormulaCampo(
      this.campoActivo.formula,
      this.formulaRespuestasSinteticas,
      this.campoActivo.clave,
      this.formulaCamposMap
    );
  }

  get formulaCoincidenciaActual(): FormulaCoincidenciaEstado {
    const clave = this.campoActivo?.clave.trim().toLowerCase();
    if (!clave) return 'pendiente';
    return this.formulaCoincidencias[clave] ?? 'pendiente';
  }

  get formulaCoincidenciaTexto(): string {
    switch (this.formulaCoincidenciaActual) {
      case 'reutilizada': return 'Coincidencia central elegible detectada; la fórmula sigue manual hasta seleccionar la versión exacta.';
      case 'creada': return 'Nueva fórmula central registrada como DRAFT; requiere aprobación antes de ser ejecutable.';
      default: return 'Pendiente: se resolverá al guardar y confirmar el registro de la fórmula manual.';
    }
  }

  mensajeFormulaPreview(result: ResultadoEvaluacionFormula | null): string {
    if (!result || result.exito) return '';
    const mensajes: Partial<Record<FormulaErrorCode, string>> = {
      FORMULA_SYNTAX_INVALID: 'La sintaxis DSL no es válida.',
      FORMULA_OPERATOR_UNSUPPORTED: 'La expresión contiene un operador no permitido.',
      FORMULA_FUNCTION_UNSUPPORTED: 'La expresión contiene una función no autorizada.',
      FORMULA_REFERENCE_UNKNOWN: 'La expresión referencia un campo inexistente.',
      FORMULA_SELF_REFERENCE: 'La fórmula no puede referenciarse a sí misma.',
      FORMULA_CYCLE: 'La expresión contiene una dependencia circular.',
      FORMULA_TYPE_MISMATCH: 'Los tipos de los operandos no son compatibles.',
      FORMULA_DIVISION_BY_ZERO: 'La vista previa detectó una división por cero.',
      FORMULA_ARGUMENT_INVALID: 'La cantidad o tipo de argumentos no es válida.',
      FORMULA_LIMIT_EXCEEDED: 'La expresión excede los límites institucionales.'
    };
    return mensajes[result.codigo ?? 'FORMULA_SYNTAX_INVALID'] ?? result.error ?? 'La expresión no pudo validarse.';
  }

  readonly tiposResultadoFormula = ['DECIMAL', 'INTEGER', 'BOOLEAN', 'TEXT', 'DATE'];

  get formulaVersionSeleccionada(): FormulaVersionSelectorOption | null {
    return formulaVersionVinculada(this.campoActivo, this.formulaVersionesDisponibles);
  }

  get formulaCentralVinculada(): boolean {
    return esFormulaCentralVinculada(this.campoActivo);
  }

  get formulaCentralReferenciaTexto(): string {
    return etiquetaReferenciaFormulaCentral(this.campoActivo, this.formulaVersionesDisponibles);
  }

  get formulaExpresionTecnica(): string | null {
    if (this.formulaVersionSeleccionada) return this.formulaVersionSeleccionada.expresion;
    if (this.formulaCentralVinculada) return null;
    return this.campoActivo?.formula?.trim() || null;
  }

  get formulaVersionSelectOptions(): readonly BoundedSelectOption[] {
    return this.formulaVersionesDisponibles.map(option => {
      const campoMatriz = campoMatrizFormula(option)?.label ?? '';
      const label = etiquetaFormulaVersion(option);
      return {
        value: option.formulaVersionId,
        label,
        searchText: normalizarBusquedaFormula(`${label} ${option.codigo} ${campoMatriz} ${option.version} ${option.estado} ${option.descripcion ?? ''} ${option.expresion}`)
      };
    });
  }

  seleccionarFormulaCentral(versionId: string | number | null): void {
    if (this.soloLectura || !this.campoActivo) return;
    const normalizedVersionId = versionId === null || versionId === '' ? null : Number(versionId);
    if (normalizedVersionId !== null && !Number.isInteger(normalizedVersionId)) return;
    if (normalizedVersionId === null) {
      this.campoActivo.formulaId = undefined;
      this.campoActivo.formulaVersionId = undefined;
      this.campoActivo.formulaCodigo = undefined;
      this.campoActivo.formulaVersion = undefined;
      this.campoActivo.formula = undefined;
      this.campoActivo.formulaFuente = undefined;
      this.campoActivo.formulaModo = undefined;
      this.campoActivo.formulaManualRespaldo = undefined;
      this.formulaCoincidenciaInvalidada.emit(this.campoActivo.clave.trim().toLowerCase());
      this.cdr.markForCheck();
      this.propiedadCambiada.emit();
      return;
    }
    const option = this.formulaVersionesDisponibles.find(item => item.formulaVersionId === normalizedVersionId);
    if (!option) return;
    if (this.campoActivo.formulaModo === 'manual' && this.campoActivo.formula?.trim()) {
      this.campoActivo.formulaManualRespaldo = {
        expresion: this.campoActivo.formula,
        nombre: this.campoActivo.formulaNombre,
        tipoResultado: this.campoActivo.formulaTipoResultado
      };
    }
    this.campoActivo.formulaId = option.formulaId;
    this.campoActivo.formulaVersionId = option.formulaVersionId;
    this.campoActivo.formulaCodigo = option.codigo;
    this.campoActivo.formulaVersion = option.version;
    this.campoActivo.formula = option.expresion;
    this.campoActivo.formulaFuente = 'formula';
    this.campoActivo.formulaModo = 'central';
    this.campoActivo.formulaTipoResultado = option.tipoResultado;
    this.formulaCoincidenciaInvalidada.emit(this.campoActivo.clave.trim().toLowerCase());
    this.cdr.markForCheck();
    this.propiedadCambiada.emit();
  }

  cambiarModoFormula(modo: 'central' | 'manual'): void {
    if (this.soloLectura || !this.campoActivo || this.formulaModoActual === modo) return;
    const campo = this.campoActivo;
    if (modo === 'manual') {
      campo.formulaModo = 'manual';
      campo.formulaFuente = 'formula';
      campo.formulaNombre ??= campo.etiqueta;
      campo.formulaTipoResultado ??= 'DECIMAL';
      const respaldo = campo.formulaManualRespaldo;
      campo.formula = campo.formula ?? respaldo?.expresion ?? '';
      campo.formulaNombre = campo.formulaNombre ?? respaldo?.nombre;
      campo.formulaTipoResultado = campo.formulaTipoResultado ?? respaldo?.tipoResultado;
      campo.formulaId = undefined;
      campo.formulaVersionId = undefined;
      campo.formulaCodigo = undefined;
      campo.formulaVersion = undefined;
      campo.formulaValidacion = 'sin-validar';
      this.formulaCoincidenciaInvalidada.emit(campo.clave.trim().toLowerCase());
      this.cdr.markForCheck();
      this.propiedadCambiada.emit();
      return;
    }

    const tieneFormulaManual = !!campo.formula?.trim() && !campo.formulaVersionId;
    const confirmarCambio = tieneFormulaManual
      ? this.confirmation.confirm({
        title: 'Cambiar fuente de fórmula',
        message: 'La expresión manual quedará conservada como intención del editor, pero no se vinculará hasta seleccionar una versión central.',
        icon: 'warning',
        confirmLabel: 'Continuar',
        cancelLabel: 'Cancelar',
        confirmIcon: 'configure',
        confirmVariant: 'primary'
      })
      : Promise.resolve(true);
    void confirmarCambio.then(confirmado => {
      if (!confirmado || !this.campoActivo) return;
      const actual = this.campoActivo;
      if (actual.formula?.trim()) actual.formulaManualRespaldo = {
        expresion: actual.formula,
        nombre: actual.formulaNombre,
        tipoResultado: actual.formulaTipoResultado
      };
      actual.formula = undefined;
      actual.formulaModo = 'central';
      actual.formulaValidacion = 'sin-validar';
      this.formulaCoincidenciaInvalidada.emit(actual.clave.trim().toLowerCase());
      this.cdr.markForCheck();
      this.propiedadCambiada.emit();
    });
  }

  validarFormulaManual(): void {
    if (this.soloLectura || !this.campoActivo) return;
    const expression = this.campoActivo.formula?.trim() ?? '';
    const result = expression.length > 0 && expression.length <= 4096
      ? this.formulaPreviewResult
      : { exito: false } as ResultadoEvaluacionFormula;
    this.campoActivo.formulaValidacion = result?.exito ? 'valida' : 'invalida';
    this.cdr.markForCheck();
  }

  alCambiarFormulaManual(): void {
    if (this.soloLectura || !this.campoActivo) return;
    this.campoActivo.formulaValidacion = 'sin-validar';
    this.formulaCoincidenciaInvalidada.emit(this.campoActivo.clave.trim().toLowerCase());
    this.alCambiarPropiedad();
  }

  get soportaPlaceholder(): boolean {
    if (!this.campoActivo) return false;
    return ['texto', 'numero', 'texto-largo'].includes(this.campoActivo.tipo)
      || (this.campoActivo.tipo === 'selector-catalogo' && !!this.campoActivo.permiteValorManual);
  }

  alCambiarTipo(nuevoTipo: TipoControlBuilder): void {
    if (this.soloLectura || !this.campoActivo) return;
    if (this.permiteAlternarTextoSelector) {
      if (nuevoTipo !== 'texto' && nuevoTipo !== 'selector-catalogo') return;
      this.campoActivo.tipo = nuevoTipo;
      if (nuevoTipo === 'texto') {
        this.campoActivo.codigoCatalogo = undefined;
        this.campoActivo.catalogoFuente = undefined;
        if (this.campoCanonicoActual?.campoCanonicoId === 14) {
          this.campoActivo.permiteValorManual = undefined;
        }
      }
      this.cdr.markForCheck();
      this.propiedadCambiada.emit();
      return;
    }
    if (this.campoCanonicoActual && nuevoTipo !== this.campoCanonicoActual.tipoBuilder) {
      this.aplicarInvariantesCampoCanonico();
      this.cdr.markForCheck();
      return;
    }
    this.campoActivo.tipo = nuevoTipo;

    if (nuevoTipo === CAMPO_CONTROLES_VINCULADOS.tipo) {
      this.aplicarInvariantesControlesVinculados();
    }
    if (nuevoTipo === 'mitigacion-vinculada') {
      this.aplicarInvariantesMitigacionVinculada();
    }

    // Invariante formula soloLectura
    if (nuevoTipo === 'formula') {
      this.campoActivo.soloLectura = true;
    }

    // Regla Hidden != Delete: no borrar propiedades contractuales al cambiar de tipo
    this.cdr.markForCheck();
    this.propiedadCambiada.emit();
  }

  alCambiarPropiedad(): void {
    if (this.soloLectura || !this.campoActivo) return;
    this.aplicarInvariantesCampoCanonico();
    if (this.esControlesVinculados) this.aplicarInvariantesControlesVinculados();
    if (this.esMitigacionVinculada) this.aplicarInvariantesMitigacionVinculada();
    if (this.campoActivo.tipo === 'formula') {
      this.campoActivo.soloLectura = true;
      if (!this.campoActivo.formulaModo && !this.campoActivo.formulaVersionId) this.campoActivo.formulaModo = 'manual';
    }
    this.cdr.markForCheck();
    this.propiedadCambiada.emit();
  }

  private aplicarInvariantesControlesVinculados(): void {
    if (!this.campoActivo) return;
    this.campoActivo.clave = CAMPO_CONTROLES_VINCULADOS.clave;
    this.campoActivo.etiquetaCanonica = CAMPO_CONTROLES_VINCULADOS.etiqueta;
    this.campoActivo.campoCanonicoId = CAMPO_CONTROLES_VINCULADOS.campoCanonicoId;
    this.campoActivo.fuenteVinculada = CAMPO_CONTROLES_VINCULADOS.fuenteVinculada;
    this.campoActivo.cardinalidad = CAMPO_CONTROLES_VINCULADOS.cardinalidad;
    this.campoActivo.persistirRespuesta = false;
    this.campoActivo.obligatorio = false;
    this.campoActivo.soloLectura = true;
  }

  private aplicarInvariantesCampoCanonico(): void {
    if (!this.campoActivo || !this.campoCanonicoActual) return;
    const descriptor = this.campoCanonicoActual;
    this.campoActivo.campoCanonicoId = descriptor.campoCanonicoId;
    this.campoActivo.clave = claveFormularioCanonica(descriptor);
    this.campoActivo.etiquetaCanonica = descriptor.etiquetaCanonica;
    this.campoActivo.claveCanonica = descriptor.claveCanonica;
    this.campoActivo.fuenteInstitucional = descriptor.fuente;
    this.campoActivo.atributoInstitucional = descriptor.atributoFuente;
    this.campoActivo.fuenteVinculada = descriptor.atributoFuente;
    this.campoActivo.cardinalidad = descriptor.cardinalidad === 'SINGLE_VALUE' ? '1:1' : '1:N';
    this.campoActivo.modoInstitucional = descriptor.modo;
    this.campoActivo.tipoDatoInstitucional = descriptor.tipoDato;
    this.campoActivo.condicionalidad = descriptor.condicionalidad;
    this.campoActivo.representacion = descriptor.representacion;
    const expectedDualCatalog = descriptor.campoCanonicoId === 3
      ? 'MR_AREA_PRINCIPAL'
      : descriptor.campoCanonicoId === 14
        ? 'MR_AREA_RESPONSABLE'
        : null;
    if (!expectedDualCatalog) {
      this.campoActivo.tipo = descriptor.tipoBuilder;
    } else if (this.campoActivo.tipo === 'texto') {
      this.campoActivo.codigoCatalogo = undefined;
      this.campoActivo.catalogoFuente = undefined;
      if (descriptor.campoCanonicoId === 14) this.campoActivo.permiteValorManual = undefined;
    } else {
      this.campoActivo.tipo = 'selector-catalogo';
      if (this.campoActivo.codigoCatalogo !== expectedDualCatalog) {
        this.campoActivo.codigoCatalogo = undefined;
        this.campoActivo.catalogoFuente = undefined;
      }
    }
    if (this.campoCanonicoProtegido) {
      this.campoActivo.persistirRespuesta = false;
      this.campoActivo.obligatorio = false;
      this.campoActivo.soloLectura = true;
    } else if (requiereCapturaManualCanonica(descriptor)) {
      this.campoActivo.obligatorio = true;
    }
    if (descriptor.campoCanonicoId === 32) this.aplicarInvariantesControlesVinculados();
    if (descriptor.campoCanonicoId >= 40 && descriptor.campoCanonicoId <= 49) this.aplicarInvariantesMitigacionVinculada();
  }

  private aplicarInvariantesMitigacionVinculada(): void {
    if (!this.campoActivo) return;
    const vinculacion = obtenerCampoMitigacionVinculada(this.campoActivo.campoCanonicoId);
    if (!vinculacion) return;
    this.campoActivo.clave = vinculacion.clave;
    this.campoActivo.etiquetaCanonica = vinculacion.etiqueta;
    this.campoActivo.campoCanonicoId = vinculacion.campoCanonicoId;
    this.campoActivo.fuenteVinculada = vinculacion.fuenteVinculada;
    this.campoActivo.cardinalidad = vinculacion.cardinalidad;
    this.campoActivo.persistirRespuesta = false;
    this.campoActivo.obligatorio = false;
    this.campoActivo.soloLectura = true;
  }

  agregarOpcion(): void {
    if (this.soloLectura || !this.campoActivo) return;
    const texto = this.nuevaOpcionTexto.trim();
    if (!texto) return;

    this.campoActivo.opciones = [...(this.campoActivo.opciones || []), texto];
    this.nuevaOpcionTexto = '';
    this.cdr.markForCheck();
    this.propiedadCambiada.emit();
  }

  eliminarOpcion(index: number): void {
    if (this.soloLectura || !this.campoActivo || !this.campoActivo.opciones) return;
    this.campoActivo.opciones = this.campoActivo.opciones.filter((_, i) => i !== index);
    this.cdr.markForCheck();
    this.propiedadCambiada.emit();
  }
}
