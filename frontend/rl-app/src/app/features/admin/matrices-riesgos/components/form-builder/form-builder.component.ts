import { Component, EventEmitter, Input, OnChanges, OnInit, Output, SimpleChanges, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  CampoBuilderModel,
  CatalogoBuilderModel,
  ElementoCatalogoBuilderModel,
  FormBuilderModel,
  SeccionBuilderModel,
  TIPOS_CONTROLES_DISPONIBLES,
  TIPOS_CONTROLES_BIBLIOTECA,
  TipoControlDefinicion,
  construirCampoCanonicoBuilderModel,
  duplicarSeccionBuilderModel,
  normalizarJsonABuilderModel,
  serializarBuilderModelAJson
} from '../../models/form-builder.models';
import { FormulaVersionSelectorOption } from '../../models/calculo-configuracion.models';
import { CampoFormulario, EstadoFormulario } from '../../models/matrices-riesgos.models';
import { validarFormBuilderModel, FormBuilderValidationError } from '../../utils/form-builder-validator.util';
import { FormBuilderToolbarComponent } from './toolbar/form-builder-toolbar.component';
import { FormBuilderPaletteComponent } from './palette/form-builder-palette.component';
import { FormBuilderCanvasComponent } from './canvas/form-builder-canvas.component';
import { FormBuilderInspectorComponent } from './inspector/form-builder-inspector.component';
import { FormBuilderStatusbarComponent } from './statusbar/form-builder-statusbar.component';
import { DynamicFieldRendererComponent, OpcionCampoRenderer } from '../dynamic-field-renderer/dynamic-field-renderer.component';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { CatalogoService } from '../../../../../core/configuration/catalogo.service';
import { CatalogoMatrices } from '../../../../../core/configuration/catalogo.models';
import { canonicalCatalogCode } from '../../utils/matrices-riesgos-catalogos-canonicos';
import { firstValueFrom } from 'rxjs';

export interface CatalogoEdicionForm {
  codigoOriginal: string | null;
  codigo: string;
  nombre: string;
  esNuevo: boolean;
}

export interface ElementoEdicionForm {
  codigoOriginal: string | null;
  codigo: string;
  valor: string;
  orden: number;
  indice: number | null;
}

export interface FeedbackCatalogo {
  tipo: 'error' | 'info';
  mensaje: string;
}

export interface GuardadoDefinicionBuilder {
  json: string;
  catalogosRetirar: Array<{ catalogoId: number; codigo: string; revision: number; hash: string }>;
}

export interface SolicitudRecuperacionCatalogosBuilder {
  hashEsperado: string;
  tieneCambiosLocales: boolean;
}

type EstadoCatalogoBiblioteca = 'disponible' | 'pendiente' | 'actualizable' | 'incorporado' | 'local-historico';

interface CatalogoListaUnificada {
  codigo: string;
  nombre: string;
  elementos: number;
  local: CatalogoBuilderModel | null;
  central: CatalogoMatrices | null;
  estado: EstadoCatalogoBiblioteca;
}

import { ActionIconComponent } from '../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { obtenerCampoCanonico } from '../../models/campo-canonico-registry';

@Component({
  selector: 'app-form-builder',
  standalone: true,
  imports: [ActionIconComponent, InstitutionalTooltipDirective,
    CommonModule,
    FormsModule,
    FormBuilderToolbarComponent,
    FormBuilderPaletteComponent,
    FormBuilderCanvasComponent,
    FormBuilderInspectorComponent,
    FormBuilderStatusbarComponent,
    DynamicFieldRendererComponent
  ],
  templateUrl: './form-builder.component.html',
  styleUrls: ['./form-builder.component.scss']
})
export class FormBuilderComponent implements OnInit, OnChanges {
  private readonly confirmation = inject(InstitutionalConfirmationService);
  private readonly notification = inject(InstitutionalNotificationService);
  private readonly catalogoService = inject(CatalogoService, { optional: true });
  private readonly catalogosNuevosLocales = new Set<string>();
  @Input() jsonDefinicion: string = '';
  @Input() soloLectura: boolean = false;
  @Input() esAdministrador: boolean = false;
  @Input() puedeGestionarBorrador: boolean = false;
  @Input() versionCodigo: string = 'V1.0';
  @Input() versionNumero: number = 1;
  @Input() hashVersionPersistido = '';
  @Input() estadoVersion?: EstadoFormulario;
  @Input() puedePublicar: boolean = false;
  @Input() puedeRecuperarCatalogos: boolean = false;
  @Input() procesando: boolean = false;
  @Input() operacion: 'guardar' | 'publicar' | null = null;
  @Input() formulasDisponibles: FormulaVersionSelectorOption[] = [];
  @Input() formulaCoincidencias: Readonly<Record<string, import('../../models/form-builder.models').FormulaCoincidenciaEstado>> = {};

  get puedeEditarBorrador(): boolean {
    return this.puedeGestionarBorrador || this.esAdministrador;
  }
  private readonly catalogosCentralesSignal = signal<CatalogoMatrices[]>([]);
  @Input()
  set catalogosCentrales(value: CatalogoMatrices[]) {
    this.catalogosCentralesSignal.set(Array.isArray(value) ? value : []);
  }
  get catalogosCentrales(): CatalogoMatrices[] {
    return this.catalogosCentralesSignal();
  }
  private readonly catalogosCentralesErrorSignal = signal<string | null>(null);
  @Input()
  set catalogosCentralesError(value: string | null) {
    this.catalogosCentralesErrorSignal.set(value);
  }
  get catalogosCentralesError(): string | null {
    return this.catalogosCentralesErrorSignal();
  }
  private readonly catalogosCentralesCargandoSignal = signal(false);
  @Input()
  set catalogosCentralesCargando(value: boolean) {
    this.catalogosCentralesCargandoSignal.set(value === true);
  }
  get catalogosCentralesCargando(): boolean {
    return this.catalogosCentralesCargandoSignal();
  }
  @Input() errorFeedback: string | null = null;

  @Output() guardarJson = new EventEmitter<GuardadoDefinicionBuilder>();
  @Output() publicar = new EventEmitter<string>();
  @Output() recuperarCatalogos = new EventEmitter<SolicitudRecuperacionCatalogosBuilder>();
  @Output() recargarCatalogosCentrales = new EventEmitter<void>();
  @Output() formulaCoincidenciaInvalidada = new EventEmitter<string>();
  @Output() cerrarErrorFeedback = new EventEmitter<void>();
  @Output() cerrar = new EventEmitter<void>();

  readonly model = signal<FormBuilderModel>({
    codigoFormulario: 'FORM_DINAMICO',
    nombreFormulario: 'Formulario Dinámico',
    secciones: [],
    catalogos: []
  });
  private readonly bajasCatalogoPendientes = new Map<number, { catalogoId: number; codigo: string; revision: number; hash: string }>();
  private readonly definicionCargadaValida = signal(true);
  private baselineSerializadoPersistido = '';

  ngOnChanges(changes: SimpleChanges): void {
    const hashChange = changes['hashVersionPersistido'];
    if (hashChange && !hashChange.firstChange) {
      this.bajasCatalogoPendientes.clear();
      this.catalogosNuevosLocales.clear();
      if (!changes['jsonDefinicion']) {
        this.baselineSerializadoPersistido = serializarBuilderModelAJson(this.model());
      }
    }
    const definicionChange = changes['jsonDefinicion'];
    if (definicionChange && !definicionChange.firstChange) this.cargarDefinicionRecibida();
  }

  /** Controles base conservados para el inspector y los contratos históricos. */
  readonly tiposControles: TipoControlDefinicion[] = [...TIPOS_CONTROLES_DISPONIBLES];
  /** Biblioteca completa que la paleta agrupa por los 82 campos institucionales. */
  readonly tiposControlesBiblioteca: TipoControlDefinicion[] = [...TIPOS_CONTROLES_BIBLIOTECA];
  readonly seccionActivaId = signal<string | null>(null);
  readonly campoActivo = signal<CampoBuilderModel | null>(null);
  readonly mostrarJsonAvanzado = signal<boolean>(false);
  readonly jsonAvanzadoStr = signal<string>('');
  readonly erroresValidacion = signal<FormBuilderValidationError[]>([]);
  readonly inspectorResponsiveAbierto = signal(false);

  readonly vistaActiva = signal<'secciones' | 'catalogos' | 'preview'>('secciones');
  readonly busquedaJson = signal('');
  readonly indiceBusquedaJson = signal(0);
  readonly resultadoValidacionJson = signal<'sin-validar' | 'valido' | 'invalido'>('sin-validar');
  readonly mensajeJson = signal('');

  readonly catalogoActivoCodigo = signal<string | null>(null);
  readonly catalogoCentralActivoCodigo = signal<string | null>(null);
  readonly busquedaCatalogos = signal<string>('');
  readonly catalogoEnEdicion = signal<CatalogoEdicionForm | null>(null);
  readonly elementoEnEdicion = signal<ElementoEdicionForm | null>(null);
  readonly feedbackCatalogo = signal<FeedbackCatalogo | null>(null);
  readonly seccionEnConfirmacion = signal<string | null>(null);

  readonly catalogosList = computed<CatalogoBuilderModel[]>(() => this.model().catalogos ?? []);
  readonly camposFormulario = computed<CampoBuilderModel[]>(() => this.model().secciones.flatMap(seccion => seccion.campos));

  readonly catalogosFiltrados = computed<CatalogoListaUnificada[]>(() => {
    const q = this.busquedaCatalogos().trim().toLowerCase();
    const list = this.catalogosUnificados();
    if (!q) return list;
    return list.filter(c => c.codigo.toLowerCase().includes(q) || c.nombre.toLowerCase().includes(q));
  });

  readonly catalogoActivo = computed<CatalogoBuilderModel | null>(() => {
    const cod = this.catalogoActivoCodigo();
    if (!cod) return null;
    return this.catalogosList().find(c => canonicalCatalogCode(c.codigo) === canonicalCatalogCode(cod)) ?? null;
  });

  readonly catalogoCentralActivo = computed<CatalogoMatrices | null>(() => {
    const cod = this.catalogoCentralActivoCodigo();
    if (!cod) return null;
    return this.catalogosCentralesSignal().find(c => canonicalCatalogCode(c.codigo) === canonicalCatalogCode(cod)) ?? null;
  });

  codigoCatalogoCanonico(codigo: string | null | undefined): string {
    return canonicalCatalogCode(codigo);
  }

  catalogoAclaracionHomonimo(catalogo: CatalogoBuilderModel): string | null {
    const nombreNorm = catalogo.nombre.trim().toLocaleLowerCase('es');
    const repeticiones = this.catalogosList().filter(item => item.nombre.trim().toLocaleLowerCase('es') === nombreNorm).length;
    if (repeticiones < 2) return null;
    const rol = this.extraerRolSemanticoCatalogo(catalogo)?.toUpperCase() ?? '';
    if (rol === 'CALCULO') return 'Referencia de cálculo';
    if (rol === 'CAPTURA') return 'Opciones del formulario';
    if (rol === 'MONITOREO') return 'Opciones de monitoreo';
    return null;
  }

  private extraerRolSemanticoCatalogo(catalogo: CatalogoBuilderModel): string | null {
    const meta = catalogo.metadatosOriginales;
    const nested = meta?.['metadatosOriginales'];
    if (typeof meta?.['rolSemantico'] === 'string' && meta['rolSemantico'].trim()) {
      return meta['rolSemantico'].trim();
    }
    if (nested && typeof nested === 'object' && !Array.isArray(nested)
      && typeof (nested as Record<string, unknown>)['rolSemantico'] === 'string'
      && ((nested as Record<string, unknown>)['rolSemantico'] as string).trim()) {
      return ((nested as Record<string, unknown>)['rolSemantico'] as string).trim();
    }
    return null;
  }

  private confirmandoActualizacionCatalogo = false;

  private esCatalogoCentralElegibleParaIncorporar(central: CatalogoMatrices): boolean {
    const estado = (central.estado ?? '').trim().toUpperCase();
    const version = central.version;
    const hash = (central.hash ?? '').trim();
    return central.activo
      && estado !== 'DRAFT'
      && estado !== 'IN_REVIEW'
      && estado !== 'RETIRED'
      && estado !== 'REJECTED'
      && central.id > 0
      && typeof version === 'number'
      && Number.isInteger(version)
      && version >= 1
      && /^[a-f\d]{64}$/i.test(hash)
      && Array.isArray(central.elementos)
      && central.elementos.some(e => e.activo);
  }

  private esCatalogoCentralElegibleParaCaptura(central: CatalogoMatrices): boolean {
    const rol = (central.rolSemantico ?? '').trim().toUpperCase();
    return this.esCatalogoCentralElegibleParaIncorporar(central) && rol !== 'CALCULO';
  }

  private ordenarCentralesPorElegibilidad(centrales: CatalogoMatrices[]): CatalogoMatrices[] {
    const elegibles: CatalogoMatrices[] = [];
    const pendientes: CatalogoMatrices[] = [];
    for (const c of centrales) {
      const estado = (c.estado ?? '').trim().toUpperCase();
      if (this.esCatalogoCentralElegibleParaIncorporar(c)) {
        elegibles.push(c);
      } else if (estado === 'DRAFT' || estado === 'IN_REVIEW') {
        pendientes.push(c);
      }
    }
    elegibles.sort((a, b) => (b.version ?? 0) - (a.version ?? 0) || b.id - a.id);
    pendientes.sort((a, b) => (b.version ?? 0) - (a.version ?? 0) || b.id - a.id);
    return [...elegibles, ...pendientes];
  }

  readonly catalogosDisponiblesParaCampos = computed<Array<{ codigo: string; nombre: string; cantidadElementos: number; rolSemantico?: string | null; origen?: 'formulario' | 'biblioteca'; pendienteAprobacion?: boolean }>>(() => {
    const locales = this.catalogosList().map(c => ({
      codigo: c.codigo,
      nombre: c.nombre,
      cantidadElementos: c.elementos?.length ?? 0,
      rolSemantico: this.extraerRolSemanticoCatalogo(c)
    }));
    const codigosLocales = new Set(locales.map(c => canonicalCatalogCode(c.codigo)));
    const centrales = this.ordenarCentralesPorElegibilidad(this.catalogosCentralesSignal());
    if (centrales.length === 0) return locales;
    const adicionales: Array<{ codigo: string; nombre: string; cantidadElementos: number; rolSemantico?: string | null; origen?: 'formulario' | 'biblioteca'; pendienteAprobacion?: boolean }> = [];
    const vistos = new Set<string>(codigosLocales);
    for (const c of centrales) {
      const codeKey = canonicalCatalogCode(c.codigo);
      if (!codeKey || vistos.has(codeKey)) continue;
      const estado = (c.estado ?? '').trim().toUpperCase();
      const pendiente = estado === 'DRAFT' || estado === 'IN_REVIEW';
      const elegible = this.esCatalogoCentralElegibleParaIncorporar(c);
      if (!elegible && !pendiente) continue;
      vistos.add(codeKey);
      adicionales.push({
        codigo: c.codigo,
        nombre: c.nombre,
        cantidadElementos: c.elementos?.length ?? 0,
        rolSemantico: c.rolSemantico ?? null,
        origen: 'biblioteca',
        pendienteAprobacion: pendiente
      });
    }
    return [...locales, ...adicionales];
  });

  readonly catalogosCentralesProyectados = computed<Array<{ catalogo: CatalogoMatrices; estado: Exclude<EstadoCatalogoBiblioteca, 'local-historico'> }>>(() => {
    const centrales = this.ordenarCentralesPorElegibilidad(this.catalogosCentralesSignal());
    if (centrales.length === 0) return [];
    const localesPorCodigo = new Map(this.catalogosList().map(c => [canonicalCatalogCode(c.codigo), c]));
    const items: Array<{ catalogo: CatalogoMatrices; estado: Exclude<EstadoCatalogoBiblioteca, 'local-historico'> }> = [];
    const vistos = new Set<string>();
    for (const c of centrales) {
      const key = canonicalCatalogCode(c.codigo);
      if (!key || vistos.has(key)) continue;
      const estadoRaw = (c.estado ?? '').trim().toUpperCase();
      const pendiente = estadoRaw === 'DRAFT' || estadoRaw === 'IN_REVIEW';
      const elegible = this.esCatalogoCentralElegibleParaIncorporar(c);
      if (!elegible && !pendiente) continue;
      vistos.add(key);
      const local = localesPorCodigo.get(key);
      if (!local) {
        items.push({ catalogo: c, estado: pendiente ? 'pendiente' : 'disponible' });
      } else if (elegible) {
        const meta = this.obtenerMetadatosProyeccion(local);
        const hashLocal = typeof meta?.['catalogoHash'] === 'string'
          ? meta['catalogoHash'].trim().toLowerCase()
          : (typeof meta?.['hash'] === 'string' ? meta['hash'].trim().toLowerCase() : '');
        const hashCentral = (c.hash ?? '').trim().toLowerCase();
        const revLocal = typeof meta?.['catalogoVersion'] === 'number'
          ? meta['catalogoVersion']
          : (typeof meta?.['revision'] === 'number' ? meta['revision'] : (typeof meta?.['version'] === 'number' ? meta['version'] : 0));
        const revCentral = c.version ?? 0;
        if ((hashCentral && hashLocal && hashCentral !== hashLocal) || (revCentral > 0 && revLocal > 0 && revCentral > revLocal)) {
          items.push({ catalogo: c, estado: 'actualizable' });
        } else {
          items.push({ catalogo: c, estado: 'incorporado' });
        }
      } else if (pendiente) {
        items.push({ catalogo: c, estado: 'pendiente' });
      }
    }
    return items;
  });

  readonly catalogosCentralesDisponiblesEnTab = computed<Array<{ catalogo: CatalogoMatrices; estado: Exclude<EstadoCatalogoBiblioteca, 'local-historico'> }>>(() => {
    const q = this.busquedaCatalogos().trim().toLowerCase();
    if (!q) return this.catalogosCentralesProyectados();
    return this.catalogosCentralesProyectados().filter(item =>
      item.catalogo.codigo.toLowerCase().includes(q) || item.catalogo.nombre.toLowerCase().includes(q)
    );
  });

  readonly catalogosBibliotecaCount = computed<number | null>(() => {
    if (this.catalogosCentralesCargando || this.catalogosCentralesError) return null;
    const vistos = new Set<string>();
    for (const c of this.catalogosCentralesSignal()) {
      const key = canonicalCatalogCode(c.codigo);
      if (key && this.esCatalogoCentralElegibleParaIncorporar(c)) vistos.add(key);
    }
    return vistos.size;
  });

  readonly catalogosUnificados = computed<CatalogoListaUnificada[]>(() => {
    const locales = this.catalogosList();
    if (this.catalogosCentralesCargando) {
      return locales.map(local => ({
        codigo: local.codigo,
        nombre: local.nombre,
        elementos: local.elementos.length,
        local,
        central: null,
        estado: 'local-historico'
      }));
    }
    const localesPorCodigo = new Map(locales.map(c => [canonicalCatalogCode(c.codigo), c]));
    const centrales = this.catalogosCentralesProyectados();
    const centralesPorCodigo = new Map(centrales.map(item => [canonicalCatalogCode(item.catalogo.codigo), item]));
    const claves = [...locales.map(c => canonicalCatalogCode(c.codigo)), ...centrales.map(item => canonicalCatalogCode(item.catalogo.codigo))]
      .filter((key, index, all) => key && all.indexOf(key) === index);

    return claves.map(key => {
      const local = localesPorCodigo.get(key) ?? null;
      const central = centralesPorCodigo.get(key) ?? null;
      return {
        codigo: local?.codigo ?? central!.catalogo.codigo,
        nombre: local?.nombre ?? central!.catalogo.nombre,
        elementos: local?.elementos.length ?? central!.catalogo.elementos.length,
        local,
        central: central?.catalogo ?? null,
        estado: local ? (central?.estado ?? 'local-historico') : central!.estado
      };
    });
  });

  private obtenerMetadatosProyeccion(catalogo?: CatalogoBuilderModel | null): Record<string, unknown> | undefined {
    const meta = catalogo?.metadatosOriginales;
    if (!meta || typeof meta !== 'object') return undefined;
    const nested = meta['metadatosOriginales'];
    return (nested && typeof nested === 'object' && !Array.isArray(nested))
      ? nested as Record<string, unknown>
      : meta;
  }

  private construirSnapshotDesdeCentral(central: CatalogoMatrices): CatalogoBuilderModel {
    const metadataProyeccion: Record<string, unknown> = {
      catalogoId: central.id,
      catalogoVersion: central.version!,
      catalogoHash: central.hash!.trim(),
      estadoAprobacion: central.estado!
    };
    if (central.rolSemantico) metadataProyeccion['rolSemantico'] = central.rolSemantico;
    return {
      codigo: central.codigo,
      nombre: central.nombre,
      elementos: central.elementos
        .filter(e => e.activo)
        .map(e => ({
          codigo: e.codigo,
          valor: e.valor,
          orden: e.orden,
          metadatosOriginales: { codigo: e.codigo, valor: e.valor, orden: e.orden, activo: true }
        })),
      metadatosOriginales: {
        codigo: central.codigo,
        nombre: central.nombre,
        metadatosOriginales: metadataProyeccion
      }
    };
  }

  incorporarCatalogoCentralAlBorrador(central: CatalogoMatrices): void {
    if (this.bloqueadoParaMutacion || !this.puedeEditarBorrador) return;
    if (this.catalogosCentralesCargando) {
      this.feedbackCatalogo.set({ tipo: 'info', mensaje: 'La biblioteca central se está actualizando; espere a que finalice la verificación antes de incorporar un catálogo.' });
      return;
    }
    if (this.catalogosCentralesError) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La biblioteca central no está verificada; no se permite incorporar catálogos hasta recargar correctamente.' });
      return;
    }
    if (!this.esCatalogoCentralElegibleParaIncorporar(central)) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: `El catálogo «${central.nombre}» aún no cuenta con una revisión aprobada y verificada; no puede incorporarse como ejecutable.` });
      return;
    }
    const key = canonicalCatalogCode(central.codigo);
    const current = this.model();
    const existentes = current.catalogos ?? [];
    if (existentes.some(c => canonicalCatalogCode(c.codigo) === key)) {
      this.catalogoActivoCodigo.set(central.codigo);
      return;
    }
    const snapshot = this.construirSnapshotDesdeCentral(central);
    this.model.set({ ...current, catalogos: [...existentes, snapshot] });
    this.catalogoActivoCodigo.set(snapshot.codigo);
    this.notificarResultadoCatalogo('Catálogo incorporado', `«${central.nombre}» se agregó al borrador. Guarde la definición para persistir el cambio.`);
  }

  async actualizarRevisionCatalogoDesdeBiblioteca(central: CatalogoMatrices): Promise<void> {
    if (this.bloqueadoParaMutacion || !this.puedeEditarBorrador || this.confirmandoActualizacionCatalogo) return;
    if (this.catalogosCentralesCargando) {
      this.feedbackCatalogo.set({ tipo: 'info', mensaje: 'La biblioteca central se está actualizando; espere a que finalice la verificación antes de sincronizar una revisión.' });
      return;
    }
    if (this.catalogosCentralesError) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La biblioteca central no está verificada; no se permite actualizar revisiones hasta recargar correctamente.' });
      return;
    }
    if (this.tieneCambiosLocalesSinGuardar()) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'Existen cambios locales sin guardar en el borrador. Guarde o descarte sus cambios antes de actualizar una revisión individual desde la biblioteca.' });
      return;
    }
    if (!this.esCatalogoCentralElegibleParaIncorporar(central)) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: `La revisión seleccionada de «${central.nombre}» no está verificada o aprobada; se conservó el snapshot anterior.` });
      return;
    }
    const key = canonicalCatalogCode(central.codigo);
    const current = this.model();
    const existente = (current.catalogos ?? []).find(c => canonicalCatalogCode(c.codigo) === key);
    if (!existente) return;
    const rolCentral = (central.rolSemantico ?? '').trim().toUpperCase();
    const camposEnUso = this.camposQueUsanCatalogo(central.codigo);
    if (camposEnUso.length > 0 && rolCentral === 'CALCULO') {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: `No se puede actualizar «${central.nombre}» porque su rol de cálculo es incompatible con los campos de captura que lo referencian.` });
      return;
    }

    const expectedVersionCodigo = this.versionCodigo;
    const expectedVersionNumero = this.versionNumero;
    const expectedFormHash = (this.hashVersionPersistido ?? '').trim();
    const originMeta = this.obtenerMetadatosProyeccion(existente);
    const expectedOriginHash = typeof originMeta?.['catalogoHash'] === 'string'
      ? originMeta['catalogoHash'].trim().toLowerCase()
      : (typeof originMeta?.['hash'] === 'string' ? originMeta['hash'].trim().toLowerCase() : '');
    const expectedCentralId = central.id;
    const expectedCentralVersion = central.version;
    const expectedCentralHash = (central.hash ?? '').trim().toLowerCase();

    let confirmado = false;
    this.confirmandoActualizacionCatalogo = true;
    try {
      confirmado = await this.confirmation.confirm({
        title: 'Actualizar revisión del catálogo en este borrador',
        message: `Se actualizará únicamente el snapshot de «${central.nombre}» a la revisión vigente v${central.version} en este borrador sin modificar versiones publicadas ni otros catálogos.`,
        confirmLabel: 'Actualizar revisión',
        cancelLabel: 'Cancelar',
        confirmIcon: 'sync',
        confirmVariant: 'primary'
      });
    } finally {
      this.confirmandoActualizacionCatalogo = false;
    }

    if (!confirmado || this.bloqueadoParaMutacion || !this.puedeEditarBorrador) return;
    if (this.catalogosCentralesCargando) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La biblioteca central se está recargando; se conservó el snapshot previo.' });
      return;
    }
    if (this.catalogosCentralesError) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La biblioteca central dejó de estar verificada durante la confirmación; se conservó el snapshot previo.' });
      return;
    }
    if (this.tieneCambiosLocalesSinGuardar()) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'Se detectaron cambios locales sin guardar durante la confirmación; se canceló la actualización para proteger su borrador.' });
      return;
    }
    if (
      this.versionCodigo !== expectedVersionCodigo
      || this.versionNumero !== expectedVersionNumero
      || (this.hashVersionPersistido ?? '').trim() !== expectedFormHash
    ) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La versión del borrador cambió durante la confirmación; se conservó el snapshot previo.' });
      return;
    }
    const localActual = (this.model().catalogos ?? []).find(c => canonicalCatalogCode(c.codigo) === key);
    const localMeta = this.obtenerMetadatosProyeccion(localActual);
    const localHashActual = typeof localMeta?.['catalogoHash'] === 'string'
      ? localMeta['catalogoHash'].trim().toLowerCase()
      : (typeof localMeta?.['hash'] === 'string' ? localMeta['hash'].trim().toLowerCase() : '');
    if (!localActual || localHashActual !== expectedOriginHash) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'El snapshot origen del catálogo cambió durante la confirmación; no se aplicó el reemplazo.' });
      return;
    }
    const centralVigente = this.catalogosCentralesSignal().find(c =>
      c.id === expectedCentralId
      && canonicalCatalogCode(c.codigo) === key
      && c.version === expectedCentralVersion
      && (c.hash ?? '').trim().toLowerCase() === expectedCentralHash
      && this.esCatalogoCentralElegibleParaIncorporar(c)
    );
    if (!centralVigente) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La revisión central seleccionada ya no está disponible o vigente; se conservó el snapshot anterior.' });
      return;
    }

    const snapshot = this.construirSnapshotDesdeCentral(centralVigente);
    const actualizados = (this.model().catalogos ?? []).map(c =>
      canonicalCatalogCode(c.codigo) === key ? snapshot : c
    );
    this.model.set({ ...this.model(), catalogos: actualizados });
    this.catalogoActivoCodigo.set(snapshot.codigo);
    this.notificarResultadoCatalogo('Revisión actualizada', `«${centralVigente.nombre}» se actualizó a la revisión v${centralVigente.version} en el borrador. Guarde la definición para persistir el cambio.`);
  }

  get bloqueadoParaMutacion(): boolean {
    return this.soloLectura
      || this.procesando
      || !this.definicionCargadaValida()
      || this.operacion !== null;
  }

  ngOnInit(): void {
    this.cargarDefinicionRecibida();
  }

  private cargarDefinicionRecibida(): void {
    if (!this.esDefinicionCargadaValida(this.jsonDefinicion)) {
      this.definicionCargadaValida.set(false);
      this.erroresValidacion.set([{
        campo: 'Definición del formulario',
        mensaje: 'El servidor devolvió una respuesta incompatible o incompleta. El contenido original se conserva y no se permite guardar sobre una definición vacía.'
      }]);
      return;
    }
    this.definicionCargadaValida.set(true);
    this.erroresValidacion.set([]);
    const parsed = normalizarJsonABuilderModel(this.jsonDefinicion, this.versionCodigo, 'Formulario Dinámico');
    if (!parsed.catalogos) parsed.catalogos = [];
    this.model.set(parsed);
    this.baselineSerializadoPersistido = serializarBuilderModelAJson(parsed);
    this.catalogoCentralActivoCodigo.set(null);
    if (parsed.secciones.length > 0) this.seccionActivaId.set(parsed.secciones[0].id);
    const activoActual = this.catalogoActivoCodigo();
    const coincideActivo = activoActual
      ? parsed.catalogos.find(c => canonicalCatalogCode(c.codigo) === canonicalCatalogCode(activoActual))
      : null;
    this.catalogoActivoCodigo.set(coincideActivo ? coincideActivo.codigo : (parsed.catalogos[0]?.codigo ?? null));
  }

  tieneCambiosLocalesSinGuardar(): boolean {
    if (this.bajasCatalogoPendientes.size > 0 || this.catalogosNuevosLocales.size > 0) return true;
    if (this.catalogoEnEdicion() !== null || this.elementoEnEdicion() !== null) return true;
    const actualSerializado = serializarBuilderModelAJson(this.model());
    if (this.mostrarJsonAvanzado() && this.jsonAvanzadoStr().trim() !== actualSerializado.trim()) return true;
    return this.baselineSerializadoPersistido !== '' && actualSerializado !== this.baselineSerializadoPersistido;
  }

  solicitarRecuperarCatalogosBiblioteca(): void {
    if (this.bloqueadoParaMutacion || !this.puedeEditarBorrador || !this.puedeRecuperarCatalogos) return;
    if (this.tieneCambiosLocalesSinGuardar()) {
      this.feedbackCatalogo.set({
        tipo: 'error',
        mensaje: 'Existen cambios locales sin guardar en el borrador. Guarde o descarte sus cambios antes de sincronizar catálogos desde la biblioteca institucional.'
      });
      return;
    }
    this.feedbackCatalogo.set(null);
    this.recuperarCatalogos.emit({
      hashEsperado: this.hashVersionPersistido,
      tieneCambiosLocales: false
    });
  }

  private esDefinicionCargadaValida(json: string): boolean {
    // A genuinely new draft can start empty, but a persisted version always
    // carries a hash. Treat an empty server response for an existing version
    // as a load failure and keep editing disabled.
    if (!json.trim()) return !this.hashVersionPersistido.trim();
    try {
      const root: unknown = JSON.parse(json);
      if (!root || typeof root !== 'object' || Array.isArray(root)) return false;
      const rootObject = root as Record<string, unknown>;
      if ('jsonConfig' in rootObject || 'hashEsperado' in rootObject || 'catalogosRetirar' in rootObject) return false;
      const definition = rootObject['definicionFormulario'];
      const model = definition && typeof definition === 'object' && !Array.isArray(definition)
        ? definition as Record<string, unknown>
        : rootObject;
      return Array.isArray(model['secciones']);
    } catch {
      return false;
    }
  }

  cambiarVista(vista: 'secciones' | 'catalogos' | 'preview'): void {
    this.vistaActiva.set(vista);
    if (vista !== 'secciones') this.cerrarInspectorResponsive(false);
    this.feedbackCatalogo.set(null);
    this.catalogoEnEdicion.set(null);
    this.elementoEnEdicion.set(null);

    if (vista === 'catalogos') {
      const cats = this.catalogosList();
      if (!this.catalogoActivoCodigo() && cats.length > 0) this.catalogoActivoCodigo.set(cats[0].codigo);
    }
  }

  toggleInspectorResponsive(): void {
    if (this.vistaActiva() !== 'secciones' || this.mostrarJsonAvanzado()) return;
    this.inspectorResponsiveAbierto.update(abierto => !abierto);
    if (this.inspectorResponsiveAbierto()) {
      setTimeout(() => {
        const control = document.querySelector<HTMLElement>(
          '[data-ui-form-builder-inspector-panel] button, [data-ui-form-builder-inspector-panel] input, [data-ui-form-builder-inspector-panel] select, [data-ui-form-builder-inspector-panel] textarea'
        );
        control?.focus();
      }, 0);
    }
  }

  cerrarInspectorResponsive(devolverFoco = true): void {
    if (!this.inspectorResponsiveAbierto()) return;
    this.inspectorResponsiveAbierto.set(false);
    if (devolverFoco) {
      setTimeout(() => document.querySelector<HTMLElement>('[data-ui-form-builder-inspector-toggle]')?.focus(), 0);
    }
  }

  manejarEscapeInspector(event: Event): void {
    if (!this.inspectorResponsiveAbierto()) return;
    event.preventDefault();
    this.cerrarInspectorResponsive();
  }

  agregarSeccion(): void {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    const count = current.secciones.length + 1;
    const nuevaSeccion: SeccionBuilderModel = {
      id: `sec_${Date.now()}`,
      clave: `seccion_${count}`,
      titulo: `Nueva sección ${count}`,
      orden: count,
      columnasPorFila: 2,
      campos: []
    };
    this.model.set({ ...current, secciones: [...current.secciones, nuevaSeccion] });
    this.seccionActivaId.set(nuevaSeccion.id);
  }

  async eliminarSeccion(seccionId: string): Promise<void> {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    if (current.secciones.length <= 1) return;
    if (this.seccionEnConfirmacion() !== null) return;
    const seccion = current.secciones.find(item => item.id === seccionId);
    if (!seccion) return;
    this.seccionEnConfirmacion.set(seccionId);
    const confirmed = await this.confirmation.confirm({
      title: '¿Eliminar sección?',
      message: `Se eliminará «${seccion.titulo}» del borrador actual. Esta acción no se enviará al backend hasta guardar.`,
      icon: 'warning',
      confirmLabel: 'Eliminar sección',
      cancelLabel: 'Cancelar',
      confirmIcon: 'delete',
      confirmVariant: 'danger'
    });
    this.seccionEnConfirmacion.set(null);
    if (!confirmed || this.bloqueadoParaMutacion) return;
    const filtradas = current.secciones.filter((s: SeccionBuilderModel) => s.id !== seccionId);
    this.model.set({ ...current, secciones: filtradas.map((s, index) => ({ ...s, orden: index + 1 })) });
    if (this.seccionActivaId() === seccionId && filtradas.length > 0) this.seccionActivaId.set(filtradas[0].id);
    if (this.campoActivo() && !filtradas.some(s => s.campos.some(c => c.id === this.campoActivo()?.id))) this.campoActivo.set(null);
  }

  duplicarSeccion(seccionId: string): void {
    if (this.bloqueadoParaMutacion) return;
    const resultado = duplicarSeccionBuilderModel(this.model(), seccionId);
    if (!resultado) return;
    this.model.set(resultado.model);
    this.seccionActivaId.set(resultado.seccion.id);
    this.campoActivo.set(null);
  }

  reordenarSeccion(seccionId: string, direccion: 'subir' | 'bajar'): void {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    const indice = current.secciones.findIndex(seccion => seccion.id === seccionId);
    const destino = direccion === 'subir' ? indice - 1 : indice + 1;
    if (indice < 0 || destino < 0 || destino >= current.secciones.length) return;
    const secciones = [...current.secciones];
    [secciones[indice], secciones[destino]] = [secciones[destino], secciones[indice]];
    this.model.set({ ...current, secciones: secciones.map((seccion, index) => ({ ...seccion, orden: index + 1 })) });
  }

  agregarCampoASeccion(seccionId: string, ctrlDef: TipoControlDefinicion): void {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    const seccionIndex = current.secciones.findIndex((s: SeccionBuilderModel) => s.id === seccionId);
    if (seccionIndex === -1) return;

    const seccion = current.secciones[seccionIndex];
    const totalCampos = current.secciones.reduce((acc: number, s: SeccionBuilderModel) => acc + s.campos.length, 0) + 1;
    const descriptor = obtenerCampoCanonico(ctrlDef.campoCanonicoId);
    const orden = seccion.campos.reduce((maximo, campo, indice) => {
      const ordenExistente = Number(campo.orden);
      const posicion = Number.isInteger(ordenExistente) && ordenExistente > 0 ? ordenExistente : indice + 1;
      return Math.max(maximo, posicion);
    }, 0) + 1;
    // Ningún selector genérico ni campo canónico recibe un catálogo por posición;
    // la asociación queda siempre en manos del administrador por selección explícita.
    if (descriptor && current.secciones.some(s => s.campos.some(c => c.campoCanonicoId === descriptor.campoCanonicoId))) return;
    const nuevoCampo: CampoBuilderModel = descriptor
      ? construirCampoCanonicoBuilderModel(descriptor, {
        id: `cmp_${Date.now()}_${totalCampos}`,
        orden,
        codigoCatalogo: undefined
      })
      : {
        id: `cmp_${Date.now()}_${totalCampos}`,
        clave: `campo_${totalCampos}`,
        etiqueta: `${ctrlDef.etiqueta} ${totalCampos}`,
        tipo: ctrlDef.tipo,
        codigoCatalogo: undefined,
        obligatorio: true,
        soloLectura: ctrlDef.tipo === 'formula',
        persistirRespuesta: true,
        orden,
        anchoColumnas: 1
      };

    const seccionesActualizadas = [...current.secciones];
    seccionesActualizadas[seccionIndex] = { ...seccion, campos: [...seccion.campos, nuevoCampo] };
    this.model.set({ ...current, secciones: seccionesActualizadas });
    this.seccionActivaId.set(seccionId);
    this.campoActivo.set(this.clonarCampoParaEdicion(nuevoCampo));
  }

  procesarSoltarControl(evento: { seccionId: string; tipo: string }): void {
    if (this.bloqueadoParaMutacion) return;
    const [tipo, id] = evento.tipo.split(':', 2);
    const definicion = this.tiposControlesBiblioteca.find(x => x.tipo === tipo && (!id || x.campoCanonicoId === Number(id)));
    if (!definicion) {
      return;
    }
    this.agregarCampoASeccion(evento.seccionId, definicion);
  }

  seleccionarCampo(campo: CampoBuilderModel): void {
    this.campoActivo.set(this.clonarCampoParaEdicion(campo));
  }

  alCambiarPropiedadCampo(): void {
    const activo = this.campoActivo();
    if (!activo || this.bloqueadoParaMutacion) return;
    const current = this.model();
    const previo = current.secciones.flatMap(sec => sec.campos).find(c => c.id === activo.id) ?? null;
    const prevCodeKey = canonicalCatalogCode(previo?.codigoCatalogo ?? '');
    const nextCodeKey = canonicalCatalogCode(activo.codigoCatalogo ?? '');
    const catalogoCambio = nextCodeKey !== '' && nextCodeKey !== prevCodeKey;

    let catalogosActualizados = current.catalogos ?? [];
    if (catalogoCambio) {
      const catalogoLocal = catalogosActualizados.find(c => canonicalCatalogCode(c.codigo) === nextCodeKey);
      const rolLocal = catalogoLocal ? this.extraerRolSemanticoCatalogo(catalogoLocal)?.toUpperCase() : null;
      const central = this.ordenarCentralesPorElegibilidad(this.catalogosCentralesSignal())
        .find(c => canonicalCatalogCode(c.codigo) === nextCodeKey);

      if (catalogoLocal) {
        if (rolLocal === 'CALCULO') {
          activo.codigoCatalogo = previo?.codigoCatalogo;
          this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'El catálogo seleccionado no es elegible para captura (pendiente de aprobación, sin revisión verificada o reservado a cálculo).' });
          return;
        }
      } else {
        if (this.catalogosCentralesCargando) {
          activo.codigoCatalogo = previo?.codigoCatalogo;
          this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La biblioteca central está actualizándose; se conservó la asociación anterior.' });
          return;
        }
        if (this.catalogosCentralesError) {
          activo.codigoCatalogo = previo?.codigoCatalogo;
          this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La biblioteca central no está verificada; no se puede asociar un catálogo central hasta recargar correctamente.' });
          return;
        }
        if (!central || !this.esCatalogoCentralElegibleParaCaptura(central)) {
          activo.codigoCatalogo = previo?.codigoCatalogo;
          this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'El catálogo seleccionado no es elegible para captura (pendiente de aprobación, sin revisión verificada o reservado a cálculo).' });
          return;
        }
        catalogosActualizados = [...catalogosActualizados, this.construirSnapshotDesdeCentral(central)];
      }
    }

    const secciones = current.secciones.map(sec => {
      const indiceActual = sec.campos.findIndex(c => c.id === activo.id);
      if (indiceActual < 0) return sec;

      const camposActualizados = sec.campos.map(c => c.id === activo.id ? { ...activo } : c);
      const ordenSolicitado = Number(activo.orden);
      const ordenValido = Number.isInteger(ordenSolicitado)
        ? Math.min(Math.max(ordenSolicitado, 1), camposActualizados.length)
        : indiceActual + 1;
      const camposSinActivo = camposActualizados.filter(c => c.id !== activo.id);
      camposSinActivo.splice(ordenValido - 1, 0, camposActualizados[indiceActual]);

      return { ...sec, campos: this.reindexarOrdenCampos(camposSinActivo) };
    });

    this.model.set({ ...current, secciones, catalogos: catalogosActualizados });
    const campoActualizado = secciones
      .flatMap(sec => sec.campos)
      .find(campo => campo.id === activo.id);
    if (campoActualizado) this.campoActivo.set(this.clonarCampoParaEdicion(campoActualizado));
  }

  invalidarFormulaCoincidencia(clave: string): void {
    this.formulaCoincidenciaInvalidada.emit(clave);
  }

  eliminarCampo(seccionId: string, campoId: string): void {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    const seccionIndex = current.secciones.findIndex((s: SeccionBuilderModel) => s.id === seccionId);
    if (seccionIndex === -1) return;

    const seccion = current.secciones[seccionIndex];
    const seccionesActualizadas = [...current.secciones];
    const camposRestantes = seccion.campos.filter((c: CampoBuilderModel) => c.id !== campoId);
    seccionesActualizadas[seccionIndex] = { ...seccion, campos: this.reindexarOrdenCampos(camposRestantes) };
    this.model.set({ ...current, secciones: seccionesActualizadas });
    if (this.campoActivo()?.id === campoId) this.campoActivo.set(null);
  }

  reordenarCampo(seccionId: string, campoIndex: number, direccion: 'subir' | 'bajar'): void {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    const seccionIndex = current.secciones.findIndex((s: SeccionBuilderModel) => s.id === seccionId);
    if (seccionIndex === -1) return;
    const seccion = current.secciones[seccionIndex];
    const campos = [...seccion.campos];
    const targetIndex = direccion === 'subir' ? campoIndex - 1 : campoIndex + 1;
    if (targetIndex < 0 || targetIndex >= campos.length) return;
    [campos[campoIndex], campos[targetIndex]] = [campos[targetIndex], campos[campoIndex]];
    const seccionesActualizadas = [...current.secciones];
    const camposReordenados = this.reindexarOrdenCampos(campos);
    seccionesActualizadas[seccionIndex] = { ...seccion, campos: camposReordenados };
    this.model.set({ ...current, secciones: seccionesActualizadas });
    const campoActivoId = this.campoActivo()?.id;
    if (campoActivoId) {
      const campoActivoActualizado = camposReordenados.find(campo => campo.id === campoActivoId);
      if (campoActivoActualizado) this.campoActivo.set(this.clonarCampoParaEdicion(campoActivoActualizado));
    }
  }

  private clonarCampoParaEdicion(campo: CampoBuilderModel): CampoBuilderModel {
    return {
      ...campo,
      opciones: campo.opciones ? [...campo.opciones] : campo.opciones,
      formulaManualRespaldo: campo.formulaManualRespaldo ? { ...campo.formulaManualRespaldo } : campo.formulaManualRespaldo
    };
  }

  private reindexarOrdenCampos(campos: CampoBuilderModel[]): CampoBuilderModel[] {
    return campos.map((campo, index) => ({ ...campo, orden: index + 1 }));
  }

  actualizarColumnasSeccion(seccionId: string, columnas: number): void {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    const seccionIndex = current.secciones.findIndex((s: SeccionBuilderModel) => s.id === seccionId);
    if (seccionIndex === -1) return;
    const seccionesActualizadas = [...current.secciones];
    seccionesActualizadas[seccionIndex] = { ...seccionesActualizadas[seccionIndex], columnasPorFila: Number(columnas) };
    this.model.set({ ...current, secciones: seccionesActualizadas });
  }

  actualizarTituloSeccion(seccionId: string, titulo: string): void {
    if (this.bloqueadoParaMutacion) return;
    const current = this.model();
    const seccionIndex = current.secciones.findIndex((s: SeccionBuilderModel) => s.id === seccionId);
    if (seccionIndex === -1) return;
    const seccionesActualizadas = [...current.secciones];
    seccionesActualizadas[seccionIndex] = { ...seccionesActualizadas[seccionIndex], titulo };
    this.model.set({ ...current, secciones: seccionesActualizadas });
  }

  seleccionarCatalogo(codigo: string): void {
    this.catalogoCentralActivoCodigo.set(null);
    this.catalogoActivoCodigo.set(codigo);
    this.catalogoEnEdicion.set(null);
    this.elementoEnEdicion.set(null);
    this.feedbackCatalogo.set(null);
  }

  seleccionarCatalogoCentral(catalogo: CatalogoMatrices): void {
    this.catalogoActivoCodigo.set(null);
    this.catalogoCentralActivoCodigo.set(catalogo.codigo);
    this.catalogoEnEdicion.set(null);
    this.elementoEnEdicion.set(null);
    this.feedbackCatalogo.set(null);
  }

  seleccionarCatalogoUnificado(catalogo: CatalogoListaUnificada): void {
    if (catalogo.local) {
      this.seleccionarCatalogo(catalogo.local.codigo);
      return;
    }
    if (catalogo.central) this.seleccionarCatalogoCentral(catalogo.central);
  }

  camposQueUsanCatalogo(codigoCatalogo: string): Array<{ seccionTitulo: string; campoEtiqueta: string; campoClave: string }> {
    if (!codigoCatalogo) return [];
    const codLower = canonicalCatalogCode(codigoCatalogo);
    const resultados: Array<{ seccionTitulo: string; campoEtiqueta: string; campoClave: string }> = [];
    for (const sec of this.model().secciones ?? []) {
      for (const cmp of sec.campos ?? []) {
        if (cmp.codigoCatalogo && canonicalCatalogCode(cmp.codigoCatalogo) === codLower) {
          resultados.push({ seccionTitulo: sec.titulo || sec.clave, campoEtiqueta: cmp.etiqueta || cmp.clave, campoClave: cmp.clave });
        }
      }
    }
    return resultados;
  }

  catalogoEstaEnUso(codigoCatalogo: string): boolean {
    return this.camposQueUsanCatalogo(codigoCatalogo).length > 0;
  }

  catalogoEdicionValida(): boolean {
    const edicion = this.catalogoEnEdicion();
    return !!edicion && edicion.codigo.trim().length > 0 && edicion.nombre.trim().length > 0;
  }

  elementoEdicionValido(): boolean {
    const edicion = this.elementoEnEdicion();
    return !!edicion
      && String(edicion.codigo).trim().length > 0
      && String(edicion.valor).trim().length > 0
      && Number.isInteger(Number(edicion.orden))
      && Number(edicion.orden) >= 1;
  }

  iniciarNuevoCatalogo(): void {
    if (this.bloqueadoParaMutacion) return;
    this.feedbackCatalogo.set(null);
    this.elementoEnEdicion.set(null);
    this.catalogoEnEdicion.set({ codigoOriginal: null, codigo: '', nombre: '', esNuevo: true });
  }

  iniciarNuevoCatalogoDesdeAcciones(): void {
    this.cambiarVista('catalogos');
    this.iniciarNuevoCatalogo();
  }

  iniciarEdicionCatalogo(cat: CatalogoBuilderModel): void {
    if (this.bloqueadoParaMutacion) return;
    this.feedbackCatalogo.set(null);
    this.elementoEnEdicion.set(null);
    this.catalogoEnEdicion.set({ codigoOriginal: cat.codigo, codigo: cat.codigo, nombre: cat.nombre, esNuevo: false });
  }

  cancelarEdicionCatalogo(): void {
    this.catalogoEnEdicion.set(null);
  }

  guardarEdicionCatalogo(): void {
    if (this.bloqueadoParaMutacion) return;
    const edicion = this.catalogoEnEdicion();
    if (!edicion) return;

    const codigoLimpio = edicion.codigo.trim();
    const nombreLimpio = edicion.nombre.trim();
    if (!codigoLimpio) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'El código del catálogo es obligatorio.' });
      return;
    }
    if (!nombreLimpio) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'El nombre del catálogo es obligatorio.' });
      return;
    }

    const current = this.model();
    const catalogosActuales = current.catalogos ? [...current.catalogos] : [];
    const codigoLower = canonicalCatalogCode(codigoLimpio);

    if (edicion.esNuevo) {
      if (catalogosActuales.some(c => canonicalCatalogCode(c.codigo) === codigoLower)) {
        this.feedbackCatalogo.set({ tipo: 'error', mensaje: `Ya existe un catálogo con el código "${codigoLimpio}". Los códigos deben ser únicos sin distinguir mayúsculas/minúsculas.` });
        return;
      }
      const nuevoCatalogo: CatalogoBuilderModel = { codigo: codigoLimpio, nombre: nombreLimpio, elementos: [] };
      this.model.set({ ...current, catalogos: [...catalogosActuales, nuevoCatalogo] });
      this.catalogosNuevosLocales.add(codigoLower);
      this.catalogoActivoCodigo.set(codigoLimpio);
      this.catalogoEnEdicion.set(null);
      this.notificarResultadoCatalogo('Catálogo creado', `«${nombreLimpio}» se agregó al borrador.`);
      return;
    }

    const codOriginal = edicion.codigoOriginal || edicion.codigo;
    const codOriginalLower = canonicalCatalogCode(codOriginal);
    if (codOriginalLower !== codigoLower) {
      const existeOtro = catalogosActuales.some(c => canonicalCatalogCode(c.codigo) === codigoLower && canonicalCatalogCode(c.codigo) !== codOriginalLower);
      if (existeOtro) {
        this.feedbackCatalogo.set({ tipo: 'error', mensaje: `Ya existe otro catálogo con el código "${codigoLimpio}".` });
        return;
      }
    }

    const idx = catalogosActuales.findIndex(c => canonicalCatalogCode(c.codigo) === codOriginalLower);
    if (idx === -1) return;
    const catActual = catalogosActuales[idx];
    catalogosActuales[idx] = { ...catActual, codigo: codigoLimpio, nombre: nombreLimpio };

    let seccionesActualizadas = current.secciones;
    if (codOriginalLower !== codigoLower) {
      seccionesActualizadas = current.secciones.map(sec => ({
        ...sec,
        campos: sec.campos.map(cmp => canonicalCatalogCode(cmp.codigoCatalogo) === codOriginalLower ? { ...cmp, codigoCatalogo: codigoLimpio } : cmp)
      }));
    }

    this.model.set({ ...current, catalogos: catalogosActuales, secciones: seccionesActualizadas });
    this.catalogoActivoCodigo.set(codigoLimpio);
    this.catalogoEnEdicion.set(null);
    this.notificarResultadoCatalogo('Catálogo actualizado', `Los cambios de «${nombreLimpio}» se aplicaron al borrador.`);
  }

  async eliminarCatalogo(codigo: string): Promise<void> {
    if (this.bloqueadoParaMutacion) return;
    const camposEnUso = this.camposQueUsanCatalogo(codigo);
    if (camposEnUso.length > 0) {
      const listaCampos = camposEnUso.map(c => `"${c.campoEtiqueta}" (en sección ${c.seccionTitulo})`).join(', ');
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: `No se puede eliminar el catálogo "${codigo}" porque está en uso por ${camposEnUso.length} campo(s): ${listaCampos}. Reasigna o elimina los campos antes de eliminar el catálogo.` });
      return;
    }
    const current = this.model();
    const catalogo = (current.catalogos ?? []).find(c => canonicalCatalogCode(c.codigo) === canonicalCatalogCode(codigo));
    if (!catalogo) return;
    const metadataOriginal = catalogo.metadatosOriginales ?? {};
    // Persisted library snapshots nest server-owned identity under this
    // envelope. Keep the full original metadata on the catalog, while reading
    // identity from the authoritative nested projection when present.
    const metadataAnidado = metadataOriginal['metadatosOriginales'];
    const metadata = metadataAnidado && typeof metadataAnidado === 'object' && !Array.isArray(metadataAnidado)
      ? metadataAnidado as Record<string, unknown>
      : metadataOriginal;
    let catalogoId = Number(metadata['catalogoId']);
    let revision = Number(metadata['catalogoVersion']);
    let hash = typeof metadata['catalogoHash'] === 'string' ? metadata['catalogoHash'] : '';
    let estadoBiblioteca: 'activo' | 'no-activo' | 'nuevo-local' = 'activo';
    if (!this.catalogosNuevosLocales.has(canonicalCatalogCode(catalogo.codigo))) {
      if (!this.catalogoService) {
        this.feedbackCatalogo.set({ tipo: 'error', mensaje: `No se pudo verificar la identidad institucional de “${codigo}”. No se quitó del borrador ni se solicitó una baja global.` });
        return;
      }
      try {
        const biblioteca: CatalogoMatrices[] = await firstValueFrom(this.catalogoService.bibliotecaMatrices());
        const coincidencias = biblioteca.filter(item => canonicalCatalogCode(item.codigo) === canonicalCatalogCode(catalogo.codigo));
        if (coincidencias.length > 1) {
          this.feedbackCatalogo.set({ tipo: 'error', mensaje: `La identidad institucional de “${codigo}” es ambigua. No se quitó del borrador; solicite reconciliación controlada.` });
          return;
        }
        const persistido = coincidencias[0];
        if (persistido) {
          const identidadAnterior = Number.isFinite(catalogoId) && catalogoId > 0 ? catalogoId : null;
          if (identidadAnterior !== null && identidadAnterior !== Number(persistido.id)) {
            this.feedbackCatalogo.set({ tipo: 'error', mensaje: `La identidad de “${codigo}” cambió desde que se abrió el formulario. Recargue la versión; no se quitó ni se solicitó una baja global.` });
            return;
          }
          catalogoId = Number(persistido.id);
          revision = Number(persistido.version);
          hash = typeof persistido.hash === 'string' ? persistido.hash : '';
          if (!persistido.activo || !Number.isFinite(catalogoId) || catalogoId <= 0
              || !Number.isInteger(revision) || revision < 1 || !/^[a-f\d]{64}$/i.test(hash)) {
            this.feedbackCatalogo.set({ tipo: 'error', mensaje: `No se pudo verificar una revisión activa e íntegra para “${codigo}”. No se quitó del borrador ni se solicitó una baja global.` });
            return;
          }
        } else {
          estadoBiblioteca = 'no-activo';
          catalogoId = Number.NaN;
          revision = Number.NaN;
          hash = '';
        }
      } catch {
        this.feedbackCatalogo.set({ tipo: 'error', mensaje: `No se pudo consultar la biblioteca institucional para “${codigo}”. No se quitó del borrador ni se solicitó una baja global.` });
        return;
      }
    } else if (this.catalogosNuevosLocales.has(canonicalCatalogCode(catalogo.codigo))) {
      estadoBiblioteca = 'nuevo-local';
    }
    let baja: { catalogoId: number; codigo: string; revision: number; hash: string } | null = null;
    if (Number.isFinite(catalogoId) && catalogoId > 0) {
      if (!Number.isInteger(revision) || revision < 1 || !/^[a-f\d]{64}$/i.test(hash)) {
        this.feedbackCatalogo.set({ tipo: 'error', mensaje: `No se puede retirar ${codigo}: faltan identidad, revisión o hash verificables. Recargue la versión.` });
        return;
      }
      const confirmado = await this.confirmation.confirm({
        title: 'Retirar catálogo institucional',
        message: `“${catalogo.nombre}” dejará de estar disponible en nuevas versiones y familias. El retiro se aplicará únicamente al guardar este borrador; su historial y snapshots se conservarán.`,
        confirmLabel: 'Retirar al guardar', cancelLabel: 'Cancelar', confirmIcon: 'deactivate', confirmVariant: 'danger'
      });
      if (!confirmado) return;
      baja = { catalogoId, codigo: catalogo.codigo, revision, hash };
    }
    const catalogosFiltrados = (current.catalogos ?? []).filter(c => canonicalCatalogCode(c.codigo) !== canonicalCatalogCode(codigo));
    this.model.set({ ...current, catalogos: catalogosFiltrados });
    if (canonicalCatalogCode(this.catalogoActivoCodigo()) === canonicalCatalogCode(codigo)) {
      this.catalogoActivoCodigo.set(catalogosFiltrados.length > 0 ? catalogosFiltrados[0].codigo : null);
    }
    this.catalogoEnEdicion.set(null);
    this.elementoEnEdicion.set(null);
    if (baja) this.bajasCatalogoPendientes.set(baja.catalogoId, baja);
    this.catalogosNuevosLocales.delete(canonicalCatalogCode(catalogo.codigo));
    const mensaje = baja
      ? `El retiro de «${catalogo.nombre}» quedó pendiente y se aplicará al guardar el borrador.`
      : estadoBiblioteca === 'nuevo-local'
        ? `«${catalogo.nombre}» se quitó del borrador; no se había guardado en la biblioteca.`
        : `«${catalogo.nombre}» se quitó de este borrador. La biblioteca central no lo tenía activo y no se solicitó una baja global.`;
    this.feedbackCatalogo.set(null);
    void this.notification.notify({ title: baja ? 'Retiro pendiente de guardar' : 'Catálogo quitado del borrador', message: mensaje, icon: 'info' });
  }

  iniciarNuevoElemento(): void {
    if (this.bloqueadoParaMutacion || !this.catalogoActivo()) return;
    const cat = this.catalogoActivo()!;
    this.feedbackCatalogo.set(null);
    this.elementoEnEdicion.set({ codigoOriginal: null, codigo: '', valor: '', orden: (cat.elementos?.length ?? 0) + 1, indice: null });
  }

  iniciarEdicionElemento(elem: ElementoCatalogoBuilderModel, indice: number): void {
    if (this.bloqueadoParaMutacion) return;
    this.feedbackCatalogo.set(null);
    this.elementoEnEdicion.set({ codigoOriginal: elem.codigo, codigo: elem.codigo, valor: elem.valor, orden: elem.orden, indice });
  }

  cancelarEdicionElemento(): void {
    this.elementoEnEdicion.set(null);
  }

  guardarElementoCatalogo(): void {
    if (this.bloqueadoParaMutacion) return;
    const cat = this.catalogoActivo();
    const elemEdicion = this.elementoEnEdicion();
    if (!cat || !elemEdicion) return;

    const codigoLimpio = String(elemEdicion.codigo).trim();
    const valorLimpio = String(elemEdicion.valor).trim();
    const ordenNum = Number(elemEdicion.orden);
    if (!codigoLimpio) { this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'El código del elemento es obligatorio.' }); return; }
    if (!valorLimpio) { this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'La etiqueta/valor del elemento es obligatorio.' }); return; }
    if (!Number.isInteger(ordenNum) || ordenNum < 1) { this.feedbackCatalogo.set({ tipo: 'error', mensaje: 'El orden debe ser un número entero mayor o igual a 1.' }); return; }

    const elementosActuales = cat.elementos ? [...cat.elementos] : [];
    const codigoLower = codigoLimpio.toLowerCase();
    const duplicado = elementosActuales.some((el, idx) => elemEdicion.indice === idx ? false : el.codigo.trim().toLowerCase() === codigoLower);
    if (duplicado) {
      this.feedbackCatalogo.set({ tipo: 'error', mensaje: `El código "${codigoLimpio}" ya existe dentro de este catálogo. Los códigos de elementos deben ser únicos.` });
      return;
    }

    if (elemEdicion.indice === null) {
      elementosActuales.push({ codigo: codigoLimpio, valor: valorLimpio, orden: ordenNum });
    } else {
      elementosActuales[elemEdicion.indice] = { ...elementosActuales[elemEdicion.indice], codigo: codigoLimpio, valor: valorLimpio, orden: ordenNum };
    }

    this.actualizarElementosDeCatalogoActivo(elementosActuales);
    this.elementoEnEdicion.set(null);
    const editado = elemEdicion.indice !== null;
    this.notificarResultadoCatalogo(editado ? 'Elemento actualizado' : 'Elemento agregado', `«${valorLimpio}» se ${editado ? 'actualizó' : 'agregó'} al borrador.`);
  }

  eliminarElementoCatalogo(indice: number): void {
    if (this.bloqueadoParaMutacion) return;
    const cat = this.catalogoActivo();
    if (!cat || !cat.elementos) return;
    const elementosReordenados = cat.elementos.filter((_, idx) => idx !== indice).map((el, idx) => ({ ...el, orden: idx + 1 }));
    this.actualizarElementosDeCatalogoActivo(elementosReordenados);
    this.elementoEnEdicion.set(null);
    this.notificarResultadoCatalogo('Elemento eliminado', 'El elemento se quitó del borrador. Guarde la definición para persistir el cambio.');
  }

  reordenarElementoCatalogo(indice: number, direccion: 'subir' | 'bajar'): void {
    if (this.bloqueadoParaMutacion) return;
    const cat = this.catalogoActivo();
    if (!cat || !cat.elementos) return;
    const targetIdx = direccion === 'subir' ? indice - 1 : indice + 1;
    if (targetIdx < 0 || targetIdx >= cat.elementos.length) return;
    const elementos = [...cat.elementos];
    [elementos[indice], elementos[targetIdx]] = [elementos[targetIdx], elementos[indice]];
    this.actualizarElementosDeCatalogoActivo(elementos.map((el, idx) => ({ ...el, orden: idx + 1 })));
  }

  private actualizarElementosDeCatalogoActivo(elementos: ElementoCatalogoBuilderModel[]): void {
    const codActivo = this.catalogoActivoCodigo();
    if (!codActivo) return;
    const current = this.model();
    const catalogos = (current.catalogos ?? []).map(c => c.codigo.trim().toLowerCase() === codActivo.trim().toLowerCase() ? { ...c, elementos } : c);
    this.model.set({ ...current, catalogos });
  }

  private notificarResultadoCatalogo(titulo: string, mensaje: string): void {
    this.feedbackCatalogo.set(null);
    void this.notification.notify({ title: titulo, message: mensaje, icon: 'success', confirmVariant: 'success' });
  }

  toggleModoJson(): void {
    if (!this.mostrarJsonAvanzado()) this.jsonAvanzadoStr.set(serializarBuilderModelAJson(this.model()));
    this.mostrarJsonAvanzado.set(!this.mostrarJsonAvanzado());
  }

  copiarJsonTecnico(): void {
    const texto = this.jsonAvanzadoStr();
    if (!navigator.clipboard?.writeText) {
      this.mensajeJson.set('El navegador no permite copiar al portapapeles.');
      return;
    }
    void navigator.clipboard.writeText(texto).then(
      () => this.mensajeJson.set('JSON copiado.'),
      () => this.mensajeJson.set('No se pudo copiar el JSON.')
    );
  }

  validarJsonTecnico(): void {
    try {
      JSON.parse(this.jsonAvanzadoStr());
      const temporal = normalizarJsonABuilderModel(this.jsonAvanzadoStr(), this.versionCodigo, 'Formulario Dinámico');
      const errores = validarFormBuilderModel(temporal);
      this.resultadoValidacionJson.set(errores.length === 0 ? 'valido' : 'invalido');
      this.mensajeJson.set(errores.length === 0 ? 'JSON válido y estructura compatible.' : `JSON estructuralmente inválido (${errores.length} error(es)).`);
    } catch {
      this.resultadoValidacionJson.set('invalido');
      this.mensajeJson.set('JSON sintácticamente inválido.');
    }
  }

  buscarJsonTecnico(): void {
    this.indiceBusquedaJson.set(0);
  }

  coincidenciasJson(): number[] {
    const texto = this.jsonAvanzadoStr();
    const consulta = this.busquedaJson().trim().toLowerCase();
    if (!consulta) return [];
    const posiciones: number[] = [];
    let desde = 0;
    while (desde < texto.length) {
      const posicion = texto.toLowerCase().indexOf(consulta, desde);
      if (posicion < 0) break;
      posiciones.push(posicion);
      desde = posicion + Math.max(consulta.length, 1);
    }
    return posiciones;
  }

  moverBusquedaJson(delta: number): void {
    const total = this.coincidenciasJson().length;
    if (total === 0) return;
    this.indiceBusquedaJson.set((this.indiceBusquedaJson() + delta + total) % total);
  }

  campoPreview(campo: CampoBuilderModel): CampoFormulario {
    return {
      campoCanonicoId: campo.campoCanonicoId ?? null,
      fuenteVinculada: campo.fuenteVinculada ?? null,
      cardinalidad: campo.cardinalidad ?? null,
      persistirRespuesta: campo.persistirRespuesta ?? !['controles-vinculados', 'mitigacion-vinculada'].includes(campo.tipo),
      clave: campo.clave,
      etiqueta: campo.etiqueta,
      tipo: campo.tipo,
      tipoOriginal: campo.tipoOriginal ?? null,
      codigoCatalogo: campo.codigoCatalogo ?? null,
      permiteValorManual: campo.permiteValorManual ?? false,
      opciones: campo.opciones ?? null,
      formula: campo.formula ?? null,
      obligatorio: campo.obligatorio,
      soloLectura: campo.soloLectura || campo.tipo === 'formula'
    };
  }

  opcionesPreview(campo: CampoBuilderModel): OpcionCampoRenderer[] {
    const catalogo = campo.codigoCatalogo
      ? this.catalogosList().find(item => canonicalCatalogCode(item.codigo) === canonicalCatalogCode(campo.codigoCatalogo))
      : undefined;
    return (catalogo?.elementos ?? []).map(elemento => ({ codigo: elemento.codigo, valor: elemento.valor }));
  }

  aplicarJsonAvanzado(): void {
    if (this.bloqueadoParaMutacion || !this.puedeEditarBorrador) return;
    try {
      const parsed = normalizarJsonABuilderModel(this.jsonAvanzadoStr(), this.versionCodigo, 'Formulario Dinámico');
      if (!parsed.catalogos) parsed.catalogos = [];
      this.model.set(parsed);
      this.mostrarJsonAvanzado.set(false);
      this.erroresValidacion.set([]);
      if (parsed.catalogos.length > 0 && !this.catalogoActivoCodigo()) this.catalogoActivoCodigo.set(parsed.catalogos[0].codigo);
    } catch {
      this.erroresValidacion.set([{ campo: 'JSON', mensaje: 'El formato JSON ingresado no es válido.' }]);
    }
  }

  validarYObtenerErrores(permitirSeccionesVacias = false, permitirPendientesBorrador = false): boolean {
    const errs = validarFormBuilderModel(this.model(), { permitirSeccionesVacias, permitirPendientesBorrador });
    this.erroresValidacion.set(errs);
    return errs.length === 0;
  }

  emitirGuardado(): void {
    if (this.bloqueadoParaMutacion) return;
    if (!this.validarYObtenerErrores(true, true)) return;
    this.guardarJson.emit({ json: serializarBuilderModelAJson(this.model()), catalogosRetirar: [...this.bajasCatalogoPendientes.values()] });
  }

  emitirPublicar(): void {
    if (this.bloqueadoParaMutacion || !this.puedePublicar) return;
    if (!this.validarYObtenerErrores(false)) return;
    this.publicar.emit(serializarBuilderModelAJson(this.model()));
  }
}
