import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import {
  DynamicEvaluationFieldDto,
  DynamicEvaluationProjectionDto
} from '../../models/dynamic-evaluation-projection.models';
import { obtenerCampoCanonico, obtenerCampoCanonicoPorClave } from '../../models/campo-canonico-registry';
import { canonicalCatalogLabel, canonicalOperationalStatusLabel, formatInstitutionalPercentage, normalizeInstitutionalVisibleValue } from '../../utils/matrices-riesgos-catalogos-canonicos';
import { normalizarArtefactoComaFlotante } from '../../utils/dynamic-form-renderer.util';

@Component({
  selector: 'app-evaluacion-detalle-dinamico',
  standalone: true,
  imports: [CommonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (proyeccion(); as data) {
      <div class="space-y-6" data-dynamic-evaluation-detail [attr.data-eva-id]="data.evaluationId" [attr.data-ver-id]="data.versionId">
        <dl class="grid grid-cols-1 gap-3 rounded-xl border border-slate-200 bg-slate-50/80 p-4 text-xs sm:grid-cols-2 lg:grid-cols-4" data-dynamic-metadata>
          <div>
            <dt class="font-semibold text-gray-500">Matriz de Riesgo</dt>
            <dd class="mt-0.5 font-bold text-gray-900">{{ data.familyName }}</dd>
          </div>
          <div>
            <dt class="font-semibold text-gray-500">Versión histórica</dt>
            <dd class="mt-0.5 font-bold text-gray-900">
              v{{ data.versionNumber }}
              <span class="ml-1 inline-flex rounded bg-ihss-50 px-1.5 py-0.5 text-[10px] font-semibold text-ihss-700">{{ etiquetaEstadoVersion(data.versionState) }}</span>
            </dd>
          </div>
          <div>
            <dt class="font-semibold text-gray-500">Registrador</dt>
            <dd class="mt-0.5 font-bold text-gray-900">{{ data.registradorNombre }}</dd>
          </div>
          <div>
            <dt class="font-semibold text-gray-500">Estructura del formulario</dt>
            <dd class="mt-0.5 font-bold text-gray-900">{{ data.totalSecciones }} secciones · {{ data.totalCampos }} campos ({{ data.totalCamposVisibles }} visibles)</dd>
          </div>
        </dl>

        @for (seccion of data.secciones; track seccion.seccionId) {
          <section class="space-y-3" [attr.data-dynamic-section]="seccion.seccionId" [attr.aria-labelledby]="'dyn-sec-' + seccion.seccionId">
            <div>
              <h3 [attr.id]="'dyn-sec-' + seccion.seccionId" class="text-base font-bold text-ihss-900">
                {{ seccion.orden }}. {{ seccion.titulo }}
              </h3>
              @if (seccion.descripcion) {
                <p class="mt-0.5 text-xs text-gray-500">{{ seccion.descripcion }}</p>
              }
            </div>

            <dl [class]="clasesGridSeccion(seccion.columnasPorFila)" [attr.data-section-columns]="columnasSeccion(seccion.columnasPorFila)">
              @for (campo of seccion.campos; track campo.clave) {
                <div
                  class="min-w-0 rounded-xl border p-3.5"
                  [ngClass]="clasesSpanCampo(campo.anchoColumnas, seccion.columnasPorFila)"
                  [class.border-gray-200]="campo.visible"
                  [class.bg-white]="campo.visible"
                  [class.border-dashed]="!campo.visible"
                  [class.border-slate-200]="!campo.visible"
                  [class.bg-slate-50]="!campo.visible"
                  [attr.data-dynamic-field]="campo.clave"
                  [attr.data-dynamic-field-state]="campo.estado">
                  <dt class="flex flex-wrap items-center justify-between gap-1 text-xs font-bold leading-5 text-gray-700" [attr.id]="'dyn-lbl-' + seccion.seccionId + '-' + campo.clave">
                    <span>{{ campo.etiqueta }}</span>
                    @if (campo.esCalculado) {
                      <span class="rounded bg-indigo-50 px-1.5 py-0.5 text-[10px] font-semibold text-indigo-700">Calculado persistido</span>
                    }
                  </dt>
                  <dd
                    class="mt-1.5 whitespace-pre-wrap break-words text-sm text-gray-900"
                    [attr.aria-labelledby]="'dyn-lbl-' + seccion.seccionId + '-' + campo.clave"
                    aria-readonly="true">
                    @if (campo.estado === 'VALUE' || tieneValorPresentable(campo)) {
                      @if (esListaDeElementos(campo)) {
                        <ul class="list-disc space-y-1 pl-4 text-sm text-gray-900">
                          @for (item of listaDeElementos(campo); track $index) {
                            <li>{{ item }}</li>
                          }
                        </ul>
                      } @else {
                        <span>{{ textoValor(campo) }}</span>
                      }
                    } @else {
                      <span class="inline-flex rounded-md px-2 py-0.5 text-xs font-semibold" [ngClass]="claseEstado(campo.estado)">
                        {{ etiquetaEstadoCampo(campo) }}
                      </span>
                    }
                  </dd>
                  @if (campo.catalogoNombre) {
                    <span class="mt-1 block text-[11px] text-gray-500">
                      Catálogo histórico: {{ campo.catalogoNombre }}
                    </span>
                  }
                </div>
              }
            </dl>
          </section>
        }

        @if (calculosPersistidosEntradas().length > 0) {
          <section class="space-y-3 rounded-xl border border-indigo-100 bg-indigo-50/40 p-4" data-dynamic-calculations>
            <h3 class="text-sm font-bold text-indigo-950">Resultados matemáticos persistidos (solo lectura)</h3>
            <dl class="grid grid-cols-1 gap-2 text-xs sm:grid-cols-2 lg:grid-cols-3">
              @for (entry of calculosPersistidosEntradas(); track entry.clave) {
                <div class="rounded-lg border border-indigo-100 bg-white p-2.5">
                  <dt class="font-semibold text-gray-600">{{ entry.etiqueta }}</dt>
                  <dd class="mt-0.5 font-bold text-gray-900">{{ entry.valor }}</dd>
                </div>
              }
            </dl>
          </section>
        }

        @if (controlesProyectados().length > 0) {
          <section class="space-y-3 rounded-xl border border-slate-200 bg-white p-4" data-dynamic-control-effectiveness>
            <h3 class="text-sm font-bold text-ihss-900">Controles y efectividad registrada</h3>
            @for (control of controlesProyectados(); track control.controlId) {
              <article class="space-y-2 rounded-lg border border-slate-200 bg-slate-50/60 p-3" data-dynamic-control>
                <div class="flex flex-wrap items-start justify-between gap-2">
                  <div class="min-w-0">
                    <h4 class="text-sm font-semibold text-gray-900">
                      {{ tipoControlVisible(control.tipo) }} · {{ automatizacionVisible(control.automatizacion) }}
                    </h4>
                    <p class="mt-0.5 text-[11px] text-gray-500">ID de control: {{ control.controlId }}</p>
                    @if (control.descripcion) {
                      <p class="mt-0.5 whitespace-pre-wrap text-xs text-gray-600">{{ control.descripcion }}</p>
                    }
                  </div>
                  <span class="rounded bg-emerald-50 px-2 py-0.5 text-xs font-semibold text-emerald-800">
                    {{ estadoControlVisible(control.estado) }}
                  </span>
                </div>

                <div class="grid grid-cols-1 gap-2 sm:grid-cols-2">
                  <div class="rounded border border-slate-200 bg-white p-2 text-xs">
                    <dt class="font-semibold text-gray-600">Efectividad registrada (mitigación)</dt>
                    @if (control.historialEfectividad.length > 0) {
                      <dd class="mt-1 space-y-1">
                        @for (registro of control.historialEfectividad; track registro.id) {
                          <div class="font-semibold text-gray-900">
                            {{ porcentajeVisible(registro.efectividad) }}
                            @if (registro.comentario) {
                              <p class="font-normal text-gray-600">{{ registro.comentario }}</p>
                            }
                          </div>
                        }
                      </dd>
                    } @else {
                      <dd class="mt-1 text-gray-500">No se ha registrado efectividad para este control.</dd>
                    }
                  </div>
                  <div class="rounded border border-slate-200 bg-white p-2 text-xs">
                    <dt class="font-semibold text-gray-600">Estado y efectividad de monitoreo</dt>
                    <dd class="mt-1 text-gray-900">
                      {{ control.estadoMonitoreo ? estadoControlVisible(control.estadoMonitoreo) : 'Sin registro de estado' }}
                      · {{ control.efectividadMonitoreo === null ? 'Sin registro de efectividad' : porcentajeVisible(control.efectividadMonitoreo) }}
                    </dd>
                  </div>
                </div>
              </article>
            }
          </section>
        }
      </div>
    }
  `
})
export class EvaluacionDetalleDinamicoComponent {
  readonly proyeccion = input<DynamicEvaluationProjectionDto | null>(null);
  readonly controlesProyectados = computed(() => this.proyeccion()?.controles ?? []);

  readonly calculosPersistidosEntradas = computed(() => {
    const raw = this.proyeccion()?.resumenCalculosPersistidos;
    if (!raw || typeof raw !== 'object') return [];
    const fields = this.proyeccion()?.secciones.flatMap(section => section.campos) ?? [];
    return Object.entries(raw).map(([clave, valor]) => {
      const field = fields.find(candidate => candidate.clave.toLocaleLowerCase() === clave.toLocaleLowerCase()
        || candidate.campoId.toLocaleLowerCase() === clave.toLocaleLowerCase());
      const declaredLabel = field?.etiqueta.trim();
      const labelIsTechnical = !declaredLabel || declaredLabel.toLocaleLowerCase() === clave.toLocaleLowerCase()
        || declaredLabel.toLocaleLowerCase() === field?.campoId.toLocaleLowerCase();
      const canonical = obtenerCampoCanonico(field?.campoCanonicoId) ?? obtenerCampoCanonicoPorClave(clave);
      const canonicalLabel = canonical?.etiquetaCanonica;
      const isPercentage = canonical?.tipoDato === 'PERCENTAGE';
      let formattedValue: string;
      if (typeof valor === 'number' && !Number.isFinite(valor)) {
        formattedValue = 'Dato no disponible';
      } else if (isPercentage && typeof valor === 'number') {
        const pct = Math.abs(valor) <= 1 ? Math.round(valor * 10000) / 100 : valor;
        formattedValue = formatInstitutionalPercentage(pct) ?? String(valor);
      } else if (typeof valor === 'number') {
        formattedValue = String(normalizarArtefactoComaFlotante(valor));
      } else {
        formattedValue = normalizeInstitutionalVisibleValue(valor)
          ?? (valor === null || valor === undefined ? 'Sin dato registrado' : typeof valor === 'object' ? JSON.stringify(valor) : String(valor));
      }
      return {
        clave,
        etiqueta: !labelIsTechnical ? declaredLabel : canonicalLabel ?? 'Resultado calculado',
        valor: formattedValue
      };
    });
  });

  columnasSeccion(columnas?: number | null): 1 | 2 | 3 | 4 {
    const n = Number(columnas);
    if (n === 1) return 1;
    if (n === 3) return 3;
    if (n === 4) return 4;
    return 2;
  }

  clasesGridSeccion(columnas?: number | null): string {
    switch (this.columnasSeccion(columnas)) {
      case 1: return 'grid grid-cols-1 gap-3';
      case 3: return 'grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3';
      case 4: return 'grid grid-cols-1 gap-3 md:grid-cols-2 xl:grid-cols-4';
      default: return 'grid grid-cols-1 gap-3 md:grid-cols-2';
    }
  }

  clasesSpanCampo(ancho?: number | null, columnasSeccion?: number | null): string {
    const cols = this.columnasSeccion(columnasSeccion);
    const span = Math.min(Math.max(Number(ancho) || 1, 1), cols);
    if (span <= 1) return '';
    if (span === 2) return 'md:col-span-2';
    if (span === 3) return cols === 3 ? 'md:col-span-2 lg:col-span-3' : 'md:col-span-2 xl:col-span-3';
    return 'md:col-span-2 xl:col-span-4';
  }

  tipoControlVisible(tipo: string): string {
    const label = canonicalCatalogLabel('CONTROL_TYPE', tipo);
    return label ? `Control ${label.toLocaleLowerCase('es-HN')}` : 'Etiqueta no disponible';
  }

  automatizacionVisible(automatizacion: string): string {
    return canonicalCatalogLabel('CONTROL_AUTOMATION', automatizacion) ?? 'Etiqueta no disponible';
  }

  estadoControlVisible(estado: string): string {
    return canonicalOperationalStatusLabel(estado)
      ?? canonicalCatalogLabel('MONITORING_CONTROL_STATUS', estado)
      ?? 'Etiqueta no disponible';
  }

  porcentajeVisible(value: number | null | undefined): string {
    return formatInstitutionalPercentage(value) ?? 'Sin registro de efectividad';
  }

  etiquetaEstadoVersion(value: string): string {
    return canonicalOperationalStatusLabel(value) ?? 'Estado no disponible';
  }

  esListaDeElementos(campo: DynamicEvaluationFieldDto): boolean {
    return Array.isArray(campo.valor) && campo.valor.length > 0;
  }

  listaDeElementos(campo: DynamicEvaluationFieldDto): string[] {
    if (!Array.isArray(campo.valor)) return [];
    if (campo.valorVisible && campo.cardinalidad === 'MULTIPLE') {
      return campo.valorVisible.split(',').map(v => v.trim()).filter(Boolean);
    }
    return campo.valor.map(item => this.textoElemento(item));
  }

  tieneValorPresentable(campo: DynamicEvaluationFieldDto): boolean {
    return this.tieneContenido(campo.valorVisible) || this.tieneContenido(campo.valor);
  }

  private tieneContenido(valor: unknown): boolean {
    if (valor === null || valor === undefined) return false;
    if (typeof valor === 'string') return valor.trim().length > 0;
    if (Array.isArray(valor)) return valor.length > 0;
    return true;
  }

  textoValor(campo: DynamicEvaluationFieldDto): string {
    if (campo.valorVisible !== null && campo.valorVisible !== undefined) {
      return normalizeInstitutionalVisibleValue(campo.valorVisible) ?? campo.valorVisible;
    }
    if (normalizeInstitutionalVisibleValue(campo.valor) === 'Dato no disponible') return 'Dato no disponible';
    if (campo.valor === 0) return '0';
    if (campo.valor === false) return 'No';
    if (campo.valor === true) return 'Sí';
    if (campo.catalogoCodigo && typeof campo.valor === 'string') return 'Etiqueta no disponible';
    if (typeof campo.valor === 'number' && !Number.isFinite(campo.valor)) return 'Dato no disponible';
    return campo.valor === null || campo.valor === undefined ? '' : String(campo.valor);
  }

  etiquetaEstadoCampo(campo: Pick<DynamicEvaluationFieldDto, 'campoCanonicoId' | 'estado'>): string {
    if (campo.campoCanonicoId === 42 && campo.estado === 'LEGIT_BLANK') {
      return 'Sin actividades registradas';
    }
    return this.etiquetaEstado(campo.estado);
  }

  etiquetaEstado(estado: string): string {
    switch (estado) {
      case 'EMPTY': return 'Vacío';
      case 'NULL': return 'Sin dato registrado';
      case 'NOT_APPLICABLE': return 'No aplica';
      case 'PENDING': return 'Pendiente';
      case 'ERROR': return 'Error de integridad';
      case 'NOT_CAPTURED': return 'No capturado';
      case 'LEGIT_BLANK': return 'Sin dato';
      case 'LEGIT_FORMULA_BLANK': return 'Sin dato';
      case 'OPERATIONAL_PENDING': return 'Pendiente de información operativa';
      case 'CALCULATION_PENDING': return 'Pendiente de cálculo';
      case 'ABSENT_CONTROL_PROJECTED': return 'Sin controles registrados';
      default: return 'Estado no disponible';
    }
  }

  claseEstado(estado: string): string {
    switch (estado) {
      case 'ERROR': return 'bg-red-50 text-red-700 border border-red-200';
      case 'NOT_APPLICABLE': return 'bg-slate-100 text-slate-600';
      case 'PENDING': return 'bg-amber-50 text-amber-800';
      default: return 'bg-gray-100 text-gray-600';
    }
  }

  private textoElemento(item: unknown): string {
    if (item === null || item === undefined) return 'Sin dato';
    if (typeof item !== 'object' || Array.isArray(item)) return String(item);

    const record = item as Record<string, unknown>;
    if (Object.prototype.hasOwnProperty.call(record, 'value')) {
      const value = record['value'];
      const position = record['planOrdinalIndex'];
      const prefix = typeof position === 'number' ? `Plan ${position}: ` : '';
      return `${prefix}${this.formatearValorPlan(value)}`;
    }

    return JSON.stringify(item);
  }

  private formatearValorPlan(value: unknown): string {
    if (value === null || value === undefined || value === '') return 'Sin dato';
    if (typeof value === 'number') {
      return Number.isFinite(value) ? String(normalizarArtefactoComaFlotante(value)) : 'Dato no disponible';
    }
    const text = String(value).trim();
    if (!text) return 'Sin dato';
    const isoMatch = text.match(/^(\d{4})-(\d{2})-(\d{2})(?:T.*)?$/);
    if (isoMatch) return `${isoMatch[3]}/${isoMatch[2]}/${isoMatch[1]}`;
    return text;
  }
}
