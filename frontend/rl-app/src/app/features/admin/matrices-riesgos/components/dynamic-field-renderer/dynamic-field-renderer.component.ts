import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnChanges, Output, SimpleChanges, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActionIconComponent } from '../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { CampoFormulario, ValorRespuestaFormulario } from '../../models/matrices-riesgos.models';
import { obtenerCampoCanonico, obtenerCampoCanonicoPorClave } from '../../models/campo-canonico-registry';
import { DynamicEvaluationProjectionDto } from '../../models/dynamic-evaluation-projection.models';
import { ControlRiesgoDto, MitigacionBloque4Dto, PlanMitigacionDto } from '../../models/matrices-riesgos-fase11.models';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import {
  TipoCampoRenderer,
  esEscalaInherente,
  formatearValorRespuesta,
  normalizarTipoCampoRenderer,
  tieneValorRespuesta
} from '../../utils/dynamic-form-renderer.util';
import { canonicalCatalogLabel, canonicalCatalogSelectOptions } from '../../utils/matrices-riesgos-catalogos-canonicos';

export interface OpcionCampoRenderer {
  codigo: string;
  valor: string;
}

@Component({
  selector: 'app-dynamic-field-renderer',
  standalone: true,
  imports: [ActionIconComponent, CommonModule, FormsModule, InstitutionalTooltipDirective],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="space-y-1" [attr.data-renderer-type]="tipo">
      @if (tipo === 'mitigacion-vinculada') {
        <div [id]="idControl"
             class="space-y-2 rounded-xl border border-gray-200 bg-gray-50 px-3 py-2"
             [attr.data-field-key]="campo.clave"
             [attr.data-matrix-field]="campo.campoCanonicoId ?? null"
             aria-readonly="true">
          <span class="block text-xs font-bold text-gray-700">{{ campo.etiqueta }}</span>
          @if (!evaluacionId) {
            <p class="text-xs font-medium text-gray-600">Se obtiene automáticamente de los planes y actividades de mitigación de la evaluación.</p>
          } @else if (mitigacionCargando()) {
            <p class="text-xs font-medium text-gray-600" role="status">Cargando información operativa de mitigación…</p>
          } @else if (mitigacionError()) {
            <div class="flex items-center justify-between gap-3 text-xs text-red-700" role="alert">
              <span>{{ mitigacionError() }}</span>
              <button type="button"
                      class="rounded-lg border border-red-200 bg-white px-2 py-1 font-semibold text-red-700"
                      aria-label="Reintentar carga de mitigación"
                      title="Reintentar carga de mitigación"
                      (click)="cargarMitigacionVinculada()">
                <app-action-icon action="retry"></app-action-icon>
                <span class="sr-only">Reintentar carga de mitigación</span>
              </button>
            </div>
          } @else if (estadoProyeccionMitigacion === 'NOT_APPLICABLE') {
            <p class="text-xs font-medium text-gray-600">No aplica según la respuesta al riesgo y el nivel residual.</p>
          } @else if (!mitigacionBloque4()?.planes?.length) {
            <p class="text-xs font-medium text-gray-600">Sin planes de mitigación registrados; estado operativo pendiente.</p>
          } @else if (campo.campoCanonicoId === 41) {
            <p class="text-sm font-bold text-gray-800">{{ mitigacionBloque4()!.planes.length }}</p>
          } @else {
            <div class="space-y-2" [attr.aria-label]="campo.etiqueta">
              @for (plan of mitigacionBloque4()!.planes; track plan.plaId) {
                <div class="rounded-lg border border-gray-200 bg-white px-3 py-2 text-xs text-gray-700">
                  <p class="font-bold">Plan #{{ plan.plaId }}</p>
                  @if (campo.campoCanonicoId === 42) {
                    <ul class="mt-1 list-disc space-y-1 pl-4">
                      @for (actividad of plan.actividades ?? []; track actividad.actId) {
                        <li>{{ actividad.actDescripcion }}</li>
                      } @empty {
                        <li class="list-none pl-0 text-gray-500">Sin actividades registradas. Registre actividades vinculadas desde el panel «Mitigación y controles» seleccionando el plan.</li>
                      }
                    </ul>
                  } @else if (campo.campoCanonicoId === 43) {
                    <span>{{ cantidadVisible(plan) }}</span>
                  } @else {
                    <span>{{ valorCampoMitigacion(plan) }}</span>
                  }
                </div>
              }
            </div>
          }
        </div>
      } @else if (tipo === 'controles-vinculados') {
        <div [id]="idControl"
             class="space-y-2 rounded-xl border border-gray-200 bg-gray-50 px-3 py-2"
             [attr.data-field-key]="campo.clave"
             [attr.data-matrix-field]="campo.campoCanonicoId === 32 ? '32' : null"
             [attr.data-matrix-field-mode]="campo.cardinalidad === '1:N' ? 'repeater' : null"
             aria-readonly="true">
          <span class="block text-xs font-bold text-gray-700">{{ campo.etiqueta }}</span>
          @if (!evaluacionId) {
            <p class="text-xs font-medium text-gray-600">Se obtiene automáticamente de los controles registrados para cada evaluación</p>
          } @else if (controlesVinculadosCargando()) {
            <p class="text-xs font-medium text-gray-600" role="status">Cargando controles registrados…</p>
          } @else if (controlesVinculadosError()) {
            <div class="flex items-center justify-between gap-3 text-xs text-red-700" role="alert">
              <span>{{ controlesVinculadosError() }}</span>
              <button type="button"
                      class="rounded-lg border border-red-200 bg-white px-2 py-1 font-semibold text-red-700"
                      aria-label="Reintentar carga de controles vinculados"
                      title="Reintentar carga de controles vinculados"
                      (click)="cargarControlesVinculados()">
                <app-action-icon action="retry"></app-action-icon>
                <span class="sr-only">Reintentar carga de controles</span>
              </button>
            </div>
          } @else if (controlesVinculados().length === 0) {
            <p class="text-xs font-medium text-gray-600">Sin controles registrados</p>
          } @else {
            <ul class="space-y-1" aria-label="Controles vinculados">
              @for (control of controlesVinculados(); track control.conId) {
                <li class="rounded-lg border border-gray-200 bg-white px-3 py-2 text-xs text-gray-700">
                  <span class="font-bold">ID de control: {{ control.conId }}</span>
                  <span class="mx-1 text-gray-400">·</span>
                  <span>{{ etiquetaTipoControl(control.conTipo) }}</span>
                  <span class="mx-1 text-gray-400">·</span>
                  <span class="font-semibold">{{ etiquetaAutomatizacion(control.conAutomatizacion) }}</span>
                </li>
              }
            </ul>
          }
        </div>
      } @else if (modoLectura) {
        <span class="block text-xs font-bold text-gray-600">
          {{ campo.etiqueta }}
          @if (campo.obligatorio) { <span class="text-red-500" aria-hidden="true">*</span> }
        </span>
        <div class="min-h-[38px] whitespace-pre-wrap px-3 py-2 bg-gray-50 border border-gray-200 rounded-lg text-xs font-medium text-gray-800"
             [attr.data-field-key]="campo.clave">
          {{ textoLectura }}
        </div>
        @if (tipo === 'desconocido') {
          <p class="mt-1 text-[11px] font-semibold text-amber-700" role="status">
            Tipo de campo no soportado: {{ tipoOriginalVisible }}. Se muestra en modo seguro de solo lectura.
          </p>
        }
      } @else if (tipo === 'radio') {
        <fieldset [id]="idControl"
                  class="space-y-2"
                  [attr.aria-required]="campo.obligatorio ? 'true' : null"
                  [attr.aria-invalid]="validationError ? 'true' : null"
                  [attr.aria-describedby]="validationError ? errorId : null"
                  [attr.data-field-key]="campo.clave">
          <legend class="block text-xs font-bold text-gray-700">
            {{ campo.etiqueta }}
            @if (campo.obligatorio) { <span class="text-red-500" aria-hidden="true">*</span> }
          </legend>
          @if (opcionesDisponibles.length > 0) {
            <div class="flex flex-wrap gap-x-4 gap-y-2">
              @for (opcion of opcionesDisponibles; track opcion.codigo; let indice = $index) {
                <label class="inline-flex items-center gap-2 text-xs font-medium text-gray-700"
                       [for]="idOpcion(indice)">
                  <input type="radio"
                         class="h-4 w-4 border-gray-300 text-ihss-600 focus:ring-ihss-500"
                         [id]="idOpcion(indice)"
                         [name]="idControl"
                         [value]="opcion.codigo"
                         [required]="campo.obligatorio"
                         [attr.aria-invalid]="validationError ? 'true' : null"
                         [attr.aria-describedby]="validationError ? errorId : null"
                         [disabled]="campo.soloLectura"
                         [ngModel]="valorEscalar"
                         (ngModelChange)="emitirSeleccion($event)" />
                  <span>{{ opcion.valor }}</span>
                </label>
              }
            </div>
          } @else {
            <p class="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-xs font-semibold text-amber-800" role="status">
              No hay opciones configuradas; ingrese un valor de forma segura.
            </p>
            <input [id]="idControl + '-fallback'"
                   type="text"
                   class="w-full rounded-xl border border-gray-200 bg-white px-3 py-2 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none"
                   [required]="campo.obligatorio"
                   [attr.aria-invalid]="validationError ? 'true' : null"
                   [attr.aria-describedby]="validationError ? errorId : null"
                   [attr.aria-label]="campo.etiqueta + ' valor'"
                   [readOnly]="campo.soloLectura"
                   [value]="valorEscalar ?? ''"
                   (input)="emitirTexto($any($event.target).value)" />
          }
        </fieldset>
      } @else if (tipo === 'catalogo-multiple') {
        <fieldset [id]="idControl"
                  class="space-y-2"
                  [attr.aria-required]="campo.obligatorio ? 'true' : null"
                  [attr.aria-invalid]="validationError ? 'true' : null"
                  [attr.aria-describedby]="validationError ? errorId : null"
                  [attr.data-field-key]="campo.clave">
          <legend class="block text-xs font-bold text-gray-700">
            {{ campo.etiqueta }}
            @if (campo.obligatorio) { <span class="text-red-500" aria-hidden="true">*</span> }
          </legend>
          @if (opcionesDisponibles.length > 0) {
            <div class="grid grid-cols-1 gap-2 sm:grid-cols-2">
              @for (opcion of opcionesDisponibles; track opcion.codigo; let indice = $index) {
                <label class="flex items-center gap-2 rounded-lg border border-gray-100 bg-gray-50/70 px-3 py-2 text-xs font-medium text-gray-700"
                       [for]="idOpcion(indice)">
                  <input type="checkbox"
                         class="h-4 w-4 rounded border-gray-300 text-ihss-600 focus:ring-ihss-500"
                         [id]="idOpcion(indice)"
                         [attr.aria-invalid]="validationError ? 'true' : null"
                         [attr.aria-describedby]="validationError ? errorId : null"
                         [disabled]="campo.soloLectura"
                         [checked]="opcionSeleccionada(opcion.codigo)"
                         (change)="alternarOpcion(opcion.codigo, $event)" />
                  <span>{{ opcion.valor }}</span>
                </label>
              }
            </div>
          } @else {
            <p class="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-xs font-semibold text-amber-800" role="status">
              No hay opciones configuradas para este campo.
            </p>
          }
        </fieldset>
      } @else {
        <label [for]="idControl" class="block text-xs font-bold text-gray-700">
          {{ campo.etiqueta }}
          @if (campo.obligatorio) { <span class="text-red-500" aria-hidden="true">*</span> }
        </label>

        @switch (tipo) {
          @case ('texto') {
            <input [id]="idControl"
                   type="text"
                   class="w-full rounded-xl border border-gray-200 bg-white px-3 py-2 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none disabled:bg-gray-100 disabled:text-gray-500"
                   [required]="campo.obligatorio"
                   [attr.aria-invalid]="validationError ? 'true' : null"
                   [attr.aria-describedby]="validationError ? errorId : null"
                   [attr.aria-required]="campo.obligatorio ? 'true' : null"
                   [readOnly]="campo.soloLectura"
                   [value]="valorEscalar ?? ''"
                   (input)="emitirTexto($any($event.target).value)" />
          }
          @case ('numero') {
            @if (esOrdinalSistema) {
              <div [id]="idControl"
                   class="rounded-xl border border-gray-200 bg-gray-50 px-3 py-2 text-xs font-semibold text-gray-800"
                   role="status"
                   aria-readonly="true"
                   data-system-field="ordinal">
                @if (tieneValorActual) {
                  <span>{{ textoLectura }}</span>
                } @else {
                  <span>Número automático</span>
                  <small class="mt-1 block text-[11px] font-medium text-gray-500">Asignado por el sistema al seleccionar el riesgo.</small>
                }
              </div>
            } @else {
              <input [id]="idControl"
                     type="number"
                     class="w-full rounded-xl border border-gray-200 bg-white px-3 py-2 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none disabled:bg-gray-100 disabled:text-gray-500"
                     [required]="campo.obligatorio"
                     [attr.aria-required]="campo.obligatorio ? 'true' : null"
                     [attr.aria-invalid]="validationError ? 'true' : null"
                     [attr.aria-describedby]="validationError ? errorId : null"
                     [readOnly]="campo.soloLectura"
                     [value]="valorEscalar ?? ''"
                     (input)="emitirNumero($any($event.target).value)" />
            }
          }
          @case ('fecha') {
            <input [id]="idControl"
                   type="date"
                   class="w-full rounded-xl border border-gray-200 bg-white px-3 py-2 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none disabled:bg-gray-100 disabled:text-gray-500"
                   [required]="campo.obligatorio"
                   [attr.aria-required]="campo.obligatorio ? 'true' : null"
                   [attr.aria-invalid]="validationError ? 'true' : null"
                   [attr.aria-describedby]="validationError ? errorId : null"
                   [readOnly]="campo.soloLectura"
                   [value]="valorEscalar ?? ''"
                   (input)="emitirTexto($any($event.target).value)" />
          }
          @case ('texto-largo') {
            <textarea [id]="idControl"
                      rows="3"
                      class="min-h-24 w-full rounded-xl border border-gray-200 bg-white p-2.5 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none disabled:cursor-not-allowed disabled:bg-gray-100 disabled:text-gray-500"
                   [required]="campo.obligatorio"
                   [attr.aria-required]="campo.obligatorio ? 'true' : null"
                   [attr.aria-invalid]="validationError ? 'true' : null"
                   [attr.aria-describedby]="validationError ? errorId : null"
                      [disabled]="campo.soloLectura"
                      [value]="valorEscalar ?? ''"
                      (input)="emitirTexto($any($event.target).value)"></textarea>
            @if (campo.soloLectura && (campo.campoCanonicoId === 81 || campo.campoCanonicoId === 82)) {
              <p class="mt-1 text-[11px] font-medium text-gray-500">
                Solo lectura: no cuenta con autorización efectiva para editar este campo.
              </p>
            }
          }
          @case ('selector-catalogo') {
            @if (campo.permiteValorManual) {
              <select [id]="idControl"
                      class="w-full rounded-xl border border-gray-200 bg-white px-3 py-2 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none disabled:bg-gray-100 disabled:text-gray-500"
                      [required]="campo.obligatorio"
                      [attr.aria-required]="campo.obligatorio ? 'true' : null"
                      [attr.aria-invalid]="validationError ? 'true' : null"
                      [attr.aria-describedby]="validationError ? errorId : null"
                      [disabled]="campo.soloLectura"
                      [value]="valorSeleccionSelectorFlexible"
                      (change)="cambiarSelectorFlexible($any($event.target).value)">
                <option value="" [selected]="valorSeleccionSelectorFlexible === ''">Seleccione una opción</option>
                @for (opcion of opcionesDisponibles; track opcion.codigo) {
                  <option [value]="opcion.codigo" [selected]="opcion.codigo === valorSeleccionSelectorFlexible">{{ opcion.valor }}</option>
                }
                <option value="__MANUAL__" [selected]="valorSeleccionSelectorFlexible === '__MANUAL__'">Otro / Escribir manualmente…</option>
              </select>
              @if (mostrarEntradaManualSelectorFlexible) {
                <input [id]="idControl + '-manual'"
                       type="text"
                       class="mt-2 w-full rounded-xl border border-gray-200 bg-white px-3 py-2 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none disabled:bg-gray-100 disabled:text-gray-500"
                       [required]="campo.obligatorio"
                       [attr.aria-required]="campo.obligatorio ? 'true' : null"
                       [attr.aria-invalid]="validationError ? 'true' : null"
                       [attr.aria-describedby]="validationError ? errorId : null"
                       [attr.aria-label]="campo.etiqueta + ' - valor manual'"
                       [readOnly]="campo.soloLectura"
                       [value]="valorManualSelectorFlexible"
                       (input)="emitirTexto($any($event.target).value)" />
              }
              <p class="mt-1 text-[11px] font-medium text-gray-500">
                Seleccione un valor administrado o elija “Otro / Escribir manualmente…”.
              </p>
            } @else {
              <select [id]="idControl"
                      class="w-full rounded-xl border border-gray-200 bg-white px-3 py-2 text-xs font-medium text-gray-800 shadow-sm focus:ring-2 focus:ring-ihss-600 focus:outline-none disabled:bg-gray-100 disabled:text-gray-500"
                      [required]="campo.obligatorio"
                      [attr.aria-required]="campo.obligatorio ? 'true' : null"
                      [attr.aria-invalid]="validationError ? 'true' : null"
                      [attr.aria-describedby]="validationError ? errorId : null"
                      [disabled]="campo.soloLectura || opcionesDisponibles.length === 0"
                      [value]="valorEscalar ?? ''"
                      (change)="emitirSeleccion($any($event.target).value)">
                <option value="" [selected]="!valorEscalar">Seleccione una opción</option>
                @for (opcion of opcionesDisponibles; track opcion.codigo) {
                  <option [value]="opcion.codigo" [selected]="opcion.codigo === valorEscalarComoTexto">{{ opcion.valor }}</option>
                }
                @if (campo.soloLectura && valorEscalarComoTexto && !opcionesDisponibles.some(o => o.codigo === valorEscalarComoTexto)) {
                  <option [value]="valorEscalarComoTexto" [selected]="true">{{ valorEscalarComoTexto }}</option>
                }
              </select>
              @if (opcionesDisponibles.length === 0) {
                <p class="mt-1 text-[11px] font-semibold text-amber-700" role="status">No hay opciones disponibles.</p>
              }
            }
          }
          @case ('checkbox') {
            <div class="mt-2 flex items-center gap-2">
              <input [id]="idControl"
                     type="checkbox"
                     class="h-4 w-4 rounded border-gray-300 text-ihss-600 focus:ring-ihss-500"
                     [required]="campo.obligatorio"
                     [attr.aria-required]="campo.obligatorio ? 'true' : null"
                     [attr.aria-invalid]="validationError ? 'true' : null"
                     [attr.aria-describedby]="validationError ? errorId : null"
                     [disabled]="campo.soloLectura"
                     [checked]="valorBooleano"
                     (change)="emitirBooleano($any($event.target).checked)" />
              <span class="text-xs font-medium text-gray-600">Marcar como afirmativo</span>
            </div>
          }
          @case ('formula') {
            <div [id]="idControl"
                  class="form-builder-long-content flex min-w-0 items-start justify-between gap-3 rounded-xl border border-gray-200 bg-gray-50 px-3 py-2 text-xs font-bold text-ihss-900 shadow-inner"
                 aria-readonly="true">
               <span class="min-w-0 flex-1 form-builder-long-content">{{ textoLectura === '-' ? 'Calculado automáticamente' : textoLectura }}</span>
               <span class="min-w-0 flex-1 rounded-md border border-ihss-100 bg-ihss-50 px-2 py-0.5 text-[10px] font-semibold text-ihss-700 form-builder-long-content">
                {{ campo.formula || 'Fórmula calculada' }}
              </span>
            </div>
          }
          @case ('desconocido') {
            <div [id]="idControl"
                 class="rounded-xl border border-amber-200 bg-amber-50 px-3 py-2 text-xs text-amber-900"
                 role="status"
                 aria-readonly="true">
              <p class="font-bold">Tipo de campo no soportado: {{ tipoOriginalVisible }}</p>
              <p class="mt-1">El control permanece bloqueado para evitar guardar información con una semántica incorrecta.</p>
              @if (tieneValorActual) {
                <p class="mt-1 font-medium">Valor existente: {{ textoLectura }}</p>
              }
            </div>
          }
        }
      }
      @if (validationError) {
        <p class="text-xs font-medium text-red-700" role="alert" [id]="errorId">{{ validationError }}</p>
      }
    </div>
  `
})
export class DynamicFieldRendererComponent implements OnChanges {
  private readonly matricesRiesgosService = inject(MatricesRiesgosService, { optional: true });
  private linkedRequestSequence = 0;
  readonly controlesVinculados = signal<ControlRiesgoDto[]>([]);
  readonly controlesVinculadosCargando = signal(false);
  readonly controlesVinculadosError = signal<string | null>(null);
  readonly mitigacionBloque4 = signal<MitigacionBloque4Dto | null>(null);
  readonly mitigacionCargando = signal(false);
  readonly mitigacionError = signal<string | null>(null);
  private mitigationRequestSequence = 0;

  @Input() campo: CampoFormulario = {
    clave: '',
    etiqueta: '',
    tipo: 'desconocido',
    obligatorio: false,
    soloLectura: true
  };
  @Input() valor: ValorRespuestaFormulario = null;
  @Input() opcionesCatalogo: ReadonlyArray<OpcionCampoRenderer> = [];
  @Input() modoLectura = false;
  @Input() idPrefix = 'campo';
  @Input() validationError: string | null = null;
  @Input() evaluacionId: number | null = null;
  @Input() controlesRevision = 0;
  @Input() proyeccion: DynamicEvaluationProjectionDto | null = null;
  @Output() readonly valorChange = new EventEmitter<ValorRespuestaFormulario>();

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['campo'] || changes['evaluacionId'] || changes['controlesRevision']) {
      this.cargarControlesVinculados();
      this.cargarMitigacionVinculada();
    }
  }

  cargarMitigacionVinculada(): void {
    if (this.tipo !== 'mitigacion-vinculada') {
      this.mitigacionBloque4.set(null);
      this.mitigacionCargando.set(false);
      this.mitigacionError.set(null);
      return;
    }

    const requestSequence = ++this.mitigationRequestSequence;
    const evaluationId = this.evaluacionId;
    this.mitigacionBloque4.set(null);
    this.mitigacionError.set(null);
    if (!evaluationId || !this.matricesRiesgosService) {
      this.mitigacionCargando.set(false);
      return;
    }

    this.mitigacionCargando.set(true);
    this.matricesRiesgosService.obtenerMitigacionBloque4(evaluationId).subscribe({
      next: bloque4 => {
        if (requestSequence !== this.mitigationRequestSequence || evaluationId !== this.evaluacionId) return;
        this.mitigacionBloque4.set({ cantidadAcciones: bloque4?.cantidadAcciones ?? 0, planes: [...(bloque4?.planes ?? [])] });
        this.mitigacionCargando.set(false);
      },
      error: () => {
        if (requestSequence !== this.mitigationRequestSequence || evaluationId !== this.evaluacionId) return;
        this.mitigacionCargando.set(false);
        this.mitigacionError.set('No se pudo cargar la información operativa de mitigación.');
      }
    });
  }

  get estadoProyeccionMitigacion(): string {
    const canonicalId = this.campo?.campoCanonicoId;
    const key = this.campo?.clave?.trim().toLocaleLowerCase('es-HN');
    const field = this.proyeccion?.secciones.flatMap(section => section.campos)
      .find(item => (canonicalId !== null && canonicalId !== undefined && item.campoCanonicoId === canonicalId)
        || item.clave.trim().toLocaleLowerCase('es-HN') === key);
    return field?.estado ?? '';
  }

  cantidadVisible(plan: Pick<PlanMitigacionDto, 'cantidadActividades' | 'actividades'>): number | string {
    return plan.cantidadActividades ?? plan.actividades?.length ?? 'Dato no disponible';
  }

  valorCampoMitigacion(plan: PlanMitigacionDto): string {
    switch (this.campo?.campoCanonicoId) {
      case 40: return plan.plaDescripcion || 'Sin descripción registrada';
      case 44: return plan.plaMonitoreoSeguimiento || 'Sin monitoreo/seguimiento registrado';
      case 45: return plan.plaResponsables || 'Sin responsables registrados';
      case 46: return this.formatearFechaMitigacion(plan.plaFechaInicio, 'Sin fecha de inicio registrada');
      case 47: return this.formatearFechaMitigacion(plan.plaFechaFin, 'Sin fecha final registrada');
      case 48: return plan.plaRecursos || 'Sin recursos registrados';
      case 49: return plan.plaPresupuesto === null || plan.plaPresupuesto === undefined
        ? 'Sin presupuesto registrado'
        : Number(plan.plaPresupuesto).toLocaleString('es-HN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
      default: return 'Sin dato';
    }
  }

  private formatearFechaMitigacion(valor: string | null | undefined, fallback: string): string {
    if (!valor || !valor.trim()) return fallback;
    const match = valor.trim().match(/^(\d{4})-(\d{2})-(\d{2})/);
    return match ? `${match[3]}/${match[2]}/${match[1]}` : valor.trim();
  }

  cargarControlesVinculados(): void {
    if (this.tipo !== 'controles-vinculados') return;

    const requestSequence = ++this.linkedRequestSequence;
    const evaluationId = this.evaluacionId;
    this.controlesVinculadosError.set(null);
    this.controlesVinculados.set([]);

    if (!evaluationId || !this.matricesRiesgosService) {
      this.controlesVinculadosCargando.set(false);
      return;
    }

    this.controlesVinculadosCargando.set(true);
    this.matricesRiesgosService.listarControles(evaluationId).subscribe({
      next: controles => {
        if (requestSequence !== this.linkedRequestSequence || evaluationId !== this.evaluacionId) return;
        this.controlesVinculados.set([...(Array.isArray(controles) ? controles : [])].sort((a, b) => a.conId - b.conId));
        this.controlesVinculadosCargando.set(false);
      },
      error: () => {
        if (requestSequence !== this.linkedRequestSequence || evaluationId !== this.evaluacionId) return;
        this.controlesVinculadosCargando.set(false);
        this.controlesVinculadosError.set('No se pudieron cargar los controles vinculados.');
      }
    });
  }

  etiquetaAutomatizacion(valor: unknown): string {
    const codigo = typeof valor === 'string' ? valor.trim().toUpperCase() : '';
    const opcion = canonicalCatalogSelectOptions('CONTROL_AUTOMATION').find(item => item.value === codigo);
    return opcion?.label ?? 'Etiqueta no disponible';
  }

  etiquetaTipoControl(valor: unknown): string {
    return canonicalCatalogLabel('CONTROL_TYPE', valor) ?? 'Etiqueta no disponible';
  }

  get tipo(): TipoCampoRenderer {
    return normalizarTipoCampoRenderer(this.campo?.tipo).tipo;
  }

  get tipoOriginalVisible(): string {
    return this.campo?.tipoOriginal?.trim()
      || normalizarTipoCampoRenderer(this.campo?.tipo).tipoOriginal
      || 'sin tipo';
  }

  get esOrdinalSistema(): boolean {
    return this.campo?.campoCanonicoId === 1 && this.tipo === 'numero';
  }

  get idControl(): string {
    const clave = (this.campo?.clave || 'sin-clave')
      .replace(/[^A-Za-z0-9_-]+/g, '-')
      .replace(/^-+|-+$/g, '') || 'sin-clave';
    const prefijo = (this.idPrefix || 'campo')
      .replace(/[^A-Za-z0-9_-]+/g, '-')
      .replace(/^-+|-+$/g, '') || 'campo';
    return `${prefijo}-${clave}`;
  }

  get errorId(): string {
    return `${this.idControl}-error`;
  }

  private modoManualSelectorFlexible = false;

  get valorSeleccionSelectorFlexible(): string {
    if (this.opcionesDisponibles.length === 0) return '__MANUAL__';
    if (!tieneValorRespuesta(this.valor) || Array.isArray(this.valor)) {
      return this.modoManualSelectorFlexible ? '__MANUAL__' : '';
    }

    const valorActual = String(this.valor);
    return this.opcionesDisponibles.some(opcion => opcion.codigo === valorActual)
      ? valorActual
      : '__MANUAL__';
  }

  get mostrarEntradaManualSelectorFlexible(): boolean {
    if (this.opcionesDisponibles.length === 0 || this.modoManualSelectorFlexible) return true;
    if (!tieneValorRespuesta(this.valor) || Array.isArray(this.valor)) return false;
    return !this.opcionesDisponibles.some(opcion => opcion.codigo === String(this.valor));
  }

  get valorManualSelectorFlexible(): string {
    if (!this.mostrarEntradaManualSelectorFlexible || !tieneValorRespuesta(this.valor) || Array.isArray(this.valor)) return '';
    return String(this.valor);
  }

  get valorEscalar(): string | number | boolean | null {
    return Array.isArray(this.valor) ? null : this.valor;
  }

  get valorEscalarComoTexto(): string {
    return this.valorEscalar === null || this.valorEscalar === undefined
      ? ''
      : String(this.valorEscalar);
  }

  get valorBooleano(): boolean {
    return this.valor === true;
  }

  get valorMultiple(): string[] {
    if (Array.isArray(this.valor)) return this.valor.map(valor => String(valor));
    if (!tieneValorRespuesta(this.valor)) return [];
    return [String(this.valor)];
  }

  get opcionesDisponibles(): OpcionCampoRenderer[] {
    const opcionesCatalogo = this.opcionesCatalogo
      .map(opcion => ({ codigo: String(opcion.codigo), valor: String(opcion.valor) }))
      .filter(opcion => opcion.codigo.trim() !== '');

    if (opcionesCatalogo.length > 0) {
      return this.deduplicarOpciones(opcionesCatalogo);
    }

    const opcionesInline = (this.campo?.opciones ?? [])
      .map(opcion => String(opcion).trim())
      .filter(Boolean)
      .map(opcion => ({ codigo: opcion, valor: opcion }));

    return this.deduplicarOpciones(opcionesInline);
  }

  get textoLectura(): string {
    if (this.esOrdinalSistema && !tieneValorRespuesta(this.valor)) return 'Número automático';

    if (this.tipo === 'checkbox') {
      return this.valor === null || this.valor === undefined
        ? '-'
        : this.valor === true ? 'Sí' : 'No';
    }

    if (this.tipo === 'selector-catalogo' || this.tipo === 'radio') {
      if (!tieneValorRespuesta(this.valor) || Array.isArray(this.valor)) return '-';
      return this.etiquetaOpcion(String(this.valor));
    }

    if (this.tipo === 'catalogo-multiple') {
      const valores = this.valorMultiple;
      return valores.length > 0
        ? valores.map(valor => this.etiquetaOpcion(valor)).join(', ')
        : '-';
    }

    const tipoDato = (obtenerCampoCanonico(this.campo?.campoCanonicoId) ?? obtenerCampoCanonicoPorClave(this.campo?.clave))?.tipoDato;
    return formatearValorRespuesta(this.valor, tipoDato);
  }

  get tieneValorActual(): boolean {
    return tieneValorRespuesta(this.valor);
  }

  idOpcion(indice: number): string {
    return `${this.idControl}-opcion-${indice + 1}`;
  }

  opcionSeleccionada(codigo: string): boolean {
    return this.valorMultiple.includes(String(codigo));
  }

  emitirTexto(valor: unknown): void {
    this.valorChange.emit(valor === null || valor === undefined ? null : String(valor));
  }

  emitirNumero(valor: unknown): void {
    if (valor === null || valor === undefined || valor === '') {
      this.valorChange.emit(null);
      return;
    }

    const numero = Number(valor);
    this.valorChange.emit(Number.isFinite(numero) ? numero : null);
  }

  emitirBooleano(valor: unknown): void {
    this.valorChange.emit(Boolean(valor));
  }

  emitirSeleccion(valor: unknown): void {
    if (esEscalaInherente(this.campo)) {
      const numero = Number(valor);
      this.valorChange.emit(Number.isInteger(numero) && numero >= 1 && numero <= 5 ? numero : null);
      return;
    }
    this.valorChange.emit(valor === null || valor === undefined || valor === '' ? null : String(valor));
  }

  cambiarSelectorFlexible(valor: unknown): void {
    const seleccionado = valor === null || valor === undefined ? '' : String(valor);
    if (seleccionado === '__MANUAL__') {
      this.modoManualSelectorFlexible = true;
      if (this.opcionesDisponibles.some(opcion => opcion.codigo === String(this.valor ?? ''))) {
        this.valorChange.emit(null);
      }
      return;
    }

    this.modoManualSelectorFlexible = false;
    this.emitirSeleccion(seleccionado);
  }

  alternarOpcion(codigo: string, event: Event): void {
    const input = event.target as HTMLInputElement | null;
    if (!input || this.campo.soloLectura) return;

    const codigoNormalizado = String(codigo);
    const actuales = this.valorMultiple.filter(valor => valor !== codigoNormalizado);
    const nuevos = input.checked ? [...actuales, codigoNormalizado] : actuales;
    this.valorChange.emit(Array.from(new Set(nuevos)));
  }

  private etiquetaOpcion(codigo: string): string {
    const opcion = this.opcionesDisponibles.find(item => item.codigo === codigo);
    return opcion?.valor ?? (this.campo?.codigoCatalogo || this.opcionesCatalogo.length > 0
      ? 'Etiqueta no disponible'
      : codigo);
  }

  private deduplicarOpciones(opciones: OpcionCampoRenderer[]): OpcionCampoRenderer[] {
    const vistos = new Set<string>();
    return opciones.filter(opcion => {
      if (vistos.has(opcion.codigo)) return false;
      vistos.add(opcion.codigo);
      return true;
    });
  }
}
