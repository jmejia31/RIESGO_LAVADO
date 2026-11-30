import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { CampoBuilderModel, SeccionBuilderModel, TipoControlDefinicion } from '../../../models/form-builder.models';

function normalizarTexto(valor: string | undefined | null): string {
  if (!valor) return '';
  return valor
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim();
}

import { ActionIconComponent } from '../../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';

@Component({
  selector: 'app-form-builder-palette',
  standalone: true,
  imports: [ActionIconComponent, InstitutionalTooltipDirective, CommonModule, FormsModule],
  templateUrl: './form-builder-palette.component.html',
  styleUrls: ['./form-builder-palette.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class FormBuilderPaletteComponent {
  private _tiposControles: TipoControlDefinicion[] = [];
  private readonly tiposControlesVersion = signal(0);

  @Input()
  set tiposControles(value: TipoControlDefinicion[]) {
    this._tiposControles = value ?? [];
    this.tiposControlesVersion.update(version => version + 1);
  }
  get tiposControles(): TipoControlDefinicion[] {
    return this._tiposControles;
  }
  @Input() secciones: SeccionBuilderModel[] = [];
  @Input() soloLectura: boolean = false;
  @Input() seccionActivaId: string | null = null;
  @Input() campoActivoId: string | null = null;

  @Output() agregarCampo = new EventEmitter<TipoControlDefinicion>();
  @Output() seleccionarSeccion = new EventEmitter<string>();
  @Output() seleccionarCampo = new EventEmitter<CampoBuilderModel>();

  readonly terminoBusqueda = signal<string>('');

  readonly controlesFiltrados = computed(() => {
    this.tiposControlesVersion();
    const query = normalizarTexto(this.terminoBusqueda());
    if (!query) {
      return this.tiposControles;
    }
    return this.tiposControles.filter(ctrl => {
      const matchEtiqueta = normalizarTexto(ctrl.etiqueta).includes(query);
      const matchDescripcion = normalizarTexto(ctrl.descripcion).includes(query);
      const matchTipo = normalizarTexto(ctrl.tipo).includes(query);
      const matchCategoria = normalizarTexto(ctrl.categoria).includes(query);
      const matchGrupo = normalizarTexto(ctrl.grupoInstitucional).includes(query);
      const matchClave = normalizarTexto(ctrl.claveInstitucional).includes(query);
      return matchEtiqueta || matchDescripcion || matchTipo || matchCategoria || matchGrupo || matchClave;
    });
  });

  readonly controlesBasicos = computed(() =>
    this.controlesFiltrados().filter(c => c.categoria === 'basico')
  );

  readonly controlesSeleccion = computed(() =>
    this.controlesFiltrados().filter(c => c.categoria === 'seleccion')
  );

  readonly controlesAvanzados = computed(() =>
    this.controlesFiltrados().filter(c => c.categoria === 'avanzado')
  );

  readonly totalFiltrados = computed(() => this.controlesFiltrados().length);

  readonly grupos = computed(() => [
    { clave: 'basico', etiqueta: 'Básicos', controles: this.controlesBasicos() },
    { clave: 'seleccion', etiqueta: 'Selección', controles: this.controlesSeleccion() },
    { clave: 'avanzado', etiqueta: 'Avanzados', controles: this.controlesAvanzados() }
  ].filter(grupo => grupo.controles.length > 0));

  readonly gruposInstitucionales = computed(() => {
    const grupos = new Map<string, { clave: string; etiqueta: string; controles: TipoControlDefinicion[]; institucional: boolean }>();
    for (const control of this.controlesFiltrados()) {
      const clave = control.grupoInstitucional ?? `categoria:${control.categoria}`;
      const etiqueta = control.grupoInstitucional ?? ({ basico: 'Básicos', seleccion: 'Selección', avanzado: 'Avanzados' } as const)[control.categoria];
      const existente = grupos.get(clave);
      if (existente) existente.controles.push(control);
      else grupos.set(clave, { clave, etiqueta, controles: [control], institucional: !!control.grupoInstitucional });
    }
    return [...grupos.values()];
  });

  /** Estado exclusivamente visual: como máximo un grupo permanece abierto. */
  readonly grupoAbierto = signal<string | null>(null);
  private readonly grupoEstadoInicializado = signal(false);

  estaGrupoAbierto(clave: string): boolean {
    const grupoActivo = this.grupoEstadoInicializado()
      ? this.grupoAbierto()
      : this.gruposInstitucionales()[0]?.clave ?? null;
    return grupoActivo === clave;
  }

  toggleGrupo(clave: string): void {
    const grupoActivo = this.grupoEstadoInicializado()
      ? this.grupoAbierto()
      : this.gruposInstitucionales()[0]?.clave ?? null;
    this.grupoEstadoInicializado.set(true);
    this.grupoAbierto.set(grupoActivo === clave ? null : clave);
  }

  cambiarBusqueda(valor: string): void {
    this.terminoBusqueda.set(valor);
    this.grupoEstadoInicializado.set(true);

    // La búsqueda filtra el inventario sin desplegar todos los grupos. Si el
    // grupo activo deja de tener coincidencias, se muestra solo el primero
    // que sí las tiene para que el resultado siga siendo visible.
    const gruposVisibles = this.gruposInstitucionales();
    const grupoActual = this.grupoAbierto();
    if (grupoActual && gruposVisibles.some(grupo => grupo.clave === grupoActual)) return;
    this.grupoAbierto.set(gruposVisibles[0]?.clave ?? null);
  }

  limpiarBusqueda(): void {
    this.cambiarBusqueda('');
  }

  onDragStart(event: DragEvent, ctrl: TipoControlDefinicion): void {
    if (this.soloLectura || !this.seccionActivaId) {
      event.preventDefault();
      return;
    }
    if (event.dataTransfer) {
      const payload = ctrl.campoCanonicoId ? `${ctrl.tipo}:${ctrl.campoCanonicoId}` : ctrl.tipo;
      event.dataTransfer.setData('text/plain', payload);
      event.dataTransfer.setData('application/x-form-builder-control', payload);
      event.dataTransfer.effectAllowed = 'copy';
    }
  }

  onCardClick(ctrl: TipoControlDefinicion): void {
    if (!this.soloLectura && this.seccionActivaId) this.agregarCampo.emit(ctrl);
  }

  onCardKeydown(event: KeyboardEvent, ctrl: TipoControlDefinicion): void {
    if (event.key !== 'Enter' && event.key !== ' ') return;
    event.preventDefault();
    this.onCardClick(ctrl);
  }
}
