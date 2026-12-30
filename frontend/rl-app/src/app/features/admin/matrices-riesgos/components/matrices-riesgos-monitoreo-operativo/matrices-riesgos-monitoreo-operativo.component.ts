import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, ChangeDetectorRef, Component, EventEmitter, Input, OnChanges, OnDestroy, OnInit, Output, SimpleChanges, inject, signal } from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Observable, Subscription } from 'rxjs';
import { MatricesRiesgosSyncService } from '../../data-access/matrices-riesgos-sync.service';
import { FormsModule } from '@angular/forms';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { EstadoEvaluacionCatalogoDto, EvaluacionRiesgoDto, EvaluacionRiesgoResumenDto } from '../../models/matrices-riesgos.models';
import {
  AutomonitoreoDto,
  AutomonitoreoGuardarDto,
  ControlMonitoreoActualizarDto,
  ControlMonitoreoMatrizDto,
  MatrizBloque6Dto,
  ResumenMatricesOperativoDto,
  SenalAlertaDto,
  SenalAlertaGuardarDto
} from '../../models/matrices-riesgos-fase11.models';

import { ActionIconComponent } from '../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalFileUploadComponent } from '../../../../../shared/components/institutional-file-upload/institutional-file-upload.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';
import { INSTITUTIONAL_EVIDENCE_FILE_POLICY } from '../../../../../shared/components/institutional-file-upload/institutional-file-upload-policy';
import { BoundedSelectComponent, BoundedSelectOption } from '../../../../../shared/components/bounded-select/bounded-select.component';
import { normalizarMojibakeVisibleUtf8 } from '../../utils/text-encoding.util';
import { canonicalCatalogLabel, canonicalCatalogSelectOptions, canonicalMonitoringEffectivenessOptions, canonicalOperationalStatusLabel } from '../../utils/matrices-riesgos-catalogos-canonicos';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { mensajeUsuarioSeguro } from '../../../../../shared/notification/user-message.util';

@Component({
  selector: 'app-matrices-riesgos-monitoreo-operativo',
  standalone: true,
  imports: [ActionIconComponent, BoundedSelectComponent, InstitutionalFileUploadComponent, InstitutionalTooltipDirective, CommonModule, FormsModule],
  templateUrl: './matrices-riesgos-monitoreo-operativo.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class MatricesRiesgosMonitoreoOperativoComponent implements OnChanges, OnInit, OnDestroy {
  private readonly service = inject(MatricesRiesgosService);
  private readonly sync = inject(MatricesRiesgosSyncService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly confirmation = inject(InstitutionalConfirmationService);
  private readonly notification = inject(InstitutionalNotificationService);
  private syncSubscription: Subscription | null = null;

  @Input() evaluaciones: Array<EvaluacionRiesgoDto | EvaluacionRiesgoResumenDto> = [];
  @Input() evaluacionIdInicial: number | null = null;
  @Output() persisted = new EventEmitter<void>();

  readonly resumen = signal<ResumenMatricesOperativoDto | null>(null);
  readonly alertas = signal<SenalAlertaDto[]>([]);
  readonly automonitoreos = signal<AutomonitoreoDto[]>([]);
  readonly bloque6 = signal<MatrizBloque6Dto | null>(null);
  readonly cargando = signal(false);
  readonly guardando = signal(false);
  readonly error = signal<string | null>(null);
  readonly mensaje = signal<string | null>(null);
  readonly catalogoEstadosEvaluacion = signal<EstadoEvaluacionCatalogoDto[]>([]);
  readonly modalAlertaAbierto = signal(false);
  readonly modalAutomonitoreoAbierto = signal(false);
  readonly confirmando = signal(false);
  readonly modalVistaPreviaAbierto = signal(false);
  readonly vistaPreviaNombre = signal('');
  readonly vistaPreviaEvidenciaId = signal(0);
  readonly vistaPreviaTipo = signal<'pdf' | 'image' | 'text' | 'unsupported'>('unsupported');
  readonly vistaPreviaSafeUrl = signal<SafeResourceUrl | null>(null);
  private vistaPreviaObjectUrl: string | null = null;

  evaluacionId = 0;
  readonly estadosRiesgo = canonicalCatalogSelectOptions('MONITORING_RISK_STATUS');
  readonly estadosControl = canonicalCatalogSelectOptions('MONITORING_CONTROL_STATUS');
  readonly efectividadesMonitoreoCatalogo = canonicalMonitoringEffectivenessOptions();

  obtenerEstadoEvaluacion(evaluacion: EvaluacionRiesgoDto | EvaluacionRiesgoResumenDto): string {
    if ('evaEstado' in evaluacion && evaluacion.evaEstado) return evaluacion.evaEstado;
    if ('estado' in evaluacion && evaluacion.estado) return evaluacion.estado;
    return '';
  }

  etiquetaEstadoEvaluacion(estado: string): string {
    const codigo = estado.trim().toUpperCase();
    const catalogo = this.catalogoEstadosEvaluacion();
    return (Array.isArray(catalogo) ? catalogo : []).find(item => item.codigo === codigo)?.etiqueta
      ?? canonicalOperationalStatusLabel(codigo)
      ?? 'Estado no disponible';
  }

  get opcionesEvaluacion(): BoundedSelectOption[] {
    return this.evaluaciones.map(evaluacion => ({
      value: evaluacion.evaId,
      label: `Evaluación ID: ${evaluacion.evaId} · Riesgo ID: ${evaluacion.evaRiesgoId} · ${this.etiquetaEstadoEvaluacion(this.obtenerEstadoEvaluacion(evaluacion))}`,
      searchText: this.textoBusquedaEvaluacion(evaluacion)
    }));
  }

  private textoBusquedaEvaluacion(evaluacion: EvaluacionRiesgoDto | EvaluacionRiesgoResumenDto): string {
    if ('riesgoCodigo' in evaluacion) {
      return `${evaluacion.riesgoCodigo} ${evaluacion.riesgoNombre} ${this.obtenerEstadoEvaluacion(evaluacion)}`;
    }
    return `${evaluacion.evaRiesgoId} ${this.obtenerEstadoEvaluacion(evaluacion)}`;
  }

  readonly maxIndicadorLength = 2000;
  readonly maxResultadoLength = 2000;
  alertaEditandoId: number | null = null;
  alertaCodigo = '';
  alertaIndicador = '';
  alertaEstado: 'ACTIVO' | 'INACTIVO' = 'ACTIVO';
  automonitoreoEditandoId: number | null = null;
  monEstadoRiesgo = '';
  monEstadoControles = '';
  monResultado = '';
  observacionesArea = '';
  observacionesUgr = '';
  readonly estadoMonitoreoDrafts: Record<number, string> = {};
  readonly efectividadMonitoreoDrafts: Record<number, number | null> = {};
  readonly archivosPendientesPorControl = signal<Record<number, File[]>>({});
  private alertaSnapshot = '';
  private automonitoreoSnapshot = '';
  private seguimientoRequestId = 0;

  ngOnInit(): void {
    const cargarCatalogo = this.service.obtenerCatalogoEstadosEvaluacion;
    if (typeof cargarCatalogo === 'function') {
      cargarCatalogo.call(this.service).subscribe({
        next: estados => {
          this.catalogoEstadosEvaluacion.set(Array.isArray(estados) ? estados : []);
          this.cdr.markForCheck();
        }
      });
    }
    if (this.evaluacionIdInicial && this.evaluacionIdInicial > 0) {
      this.seleccionarEvaluacion(this.evaluacionIdInicial);
    } else {
      this.cargarResumen();
    }
    this.syncSubscription = this.sync.changes$.subscribe(event => {
      if (this.evaluacionId > 0
        && event.source !== 'monitoreo'
        && (!event.evaluationId || event.evaluationId === this.evaluacionId)) {
        this.cargarBloque6(this.evaluacionId);
      }
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['evaluaciones'] && !changes['evaluaciones'].firstChange && this.evaluacionId > 0
      && !this.evaluaciones.some(evaluacion => evaluacion.evaId === this.evaluacionId)) {
      this.seleccionarEvaluacion(0);
    }
  }

  cargarResumen(): void {
    this.service.obtenerResumenOperativo().subscribe({
      next: resumen => this.resumen.set(this.normalizarResumen(resumen)),
      error: error => this.notificarError(this.mensajeError(error, 'No se pudo cargar el resumen operativo.'))
    });
  }

  seleccionarEvaluacion(valor: number | string): void {
    this.evaluacionId = Number(valor) || 0;
    this.seguimientoRequestId++;
    this.modalAlertaAbierto.set(false);
    this.modalAutomonitoreoAbierto.set(false);
    this.alertas.set([]);
    this.automonitoreos.set([]);
    this.bloque6.set(null);
    this.cargando.set(false);
    this.error.set(null);
    this.mensaje.set(null);
    this.cdr.markForCheck();
    if (this.evaluacionId > 0) this.cargarSeguimiento();
  }

  cargarSeguimiento(preservarExitoGuardado = false): void {
    if (this.evaluacionId <= 0) return;
    const evaluacionId = this.evaluacionId;
    const requestId = ++this.seguimientoRequestId;
    this.cargando.set(true);
    this.service.listarAlertas(evaluacionId).subscribe({
      next: alertas => {
        if (requestId !== this.seguimientoRequestId || evaluacionId !== this.evaluacionId) return;
        this.alertas.set(alertas.map(alerta => ({ ...alerta, aleIndicador: normalizarMojibakeVisibleUtf8(alerta.aleIndicador) })));
        this.service.listarAutomonitoreo(evaluacionId).subscribe({
          next: automonitoreos => {
            if (requestId !== this.seguimientoRequestId || evaluacionId !== this.evaluacionId) return;
            this.automonitoreos.set(automonitoreos.map(item => ({ ...item, monEstadoRiesgo: normalizarMojibakeVisibleUtf8(item.monEstadoRiesgo), monEstadoContr: normalizarMojibakeVisibleUtf8(item.monEstadoContr), monResultado: normalizarMojibakeVisibleUtf8(item.monResultado) })));
            this.cargarBloque6(evaluacionId, requestId, preservarExitoGuardado);
          },
          error: error => {
            if (requestId === this.seguimientoRequestId && evaluacionId === this.evaluacionId) {
              this.finalizarErrorRecarga(error, 'No se pudo cargar el automonitoreo.', preservarExitoGuardado);
            }
          }
        });
      },
      error: error => {
        if (requestId === this.seguimientoRequestId && evaluacionId === this.evaluacionId) {
          this.finalizarErrorRecarga(error, 'No se pudieron cargar las señales de alerta.', preservarExitoGuardado);
        }
      }
    });
  }

  private cargarBloque6(evaluacionId = this.evaluacionId, requestId?: number, preservarExitoGuardado = false): void {
    if (evaluacionId <= 0) return;
    const activeRequestId = requestId ?? ++this.seguimientoRequestId;
    this.service.obtenerBloque6(evaluacionId).subscribe({
      next: datos => {
        if (activeRequestId !== this.seguimientoRequestId || evaluacionId !== this.evaluacionId) return;
        this.bloque6.set(datos);
        this.alertas.set(datos.senalesAlerta.map(alerta => ({ ...alerta, aleIndicador: normalizarMojibakeVisibleUtf8(alerta.aleIndicador) })));
        this.observacionesArea = datos.observacionesArea ?? '';
        this.observacionesUgr = datos.observacionesUgr ?? '';
        for (const control of datos.controles) {
          this.estadoMonitoreoDrafts[control.controlId] = this.normalizarEstadoMonitoreoOption(control.estadoMonitoreo);
          this.efectividadMonitoreoDrafts[control.controlId] =
            control.efectividadMonitoreo === null || control.efectividadMonitoreo === undefined
              ? null
              : Number(control.efectividadMonitoreo);
        }
        this.cargando.set(false);
        this.cdr.markForCheck();
      },
      error: error => {
        if (activeRequestId === this.seguimientoRequestId && evaluacionId === this.evaluacionId) {
          this.finalizarErrorRecarga(error, 'No se pudo cargar la información de monitoreo, controles y evidencias.', preservarExitoGuardado);
        }
      }
    });
  }

  private normalizarEstadoRiesgoOption(raw: string | null | undefined): string {
    const text = (raw ?? '').trim();
    if (!text) return '';
    const canon = (value: string): string =>
      value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[_\s-]+/g, ' ').trim().toUpperCase();
    const target = canon(text);
    const match = this.estadosRiesgo.find(opt => canon(opt.value) === target || canon(opt.label) === target);
    return match ? match.value : '';
  }

  private normalizarEstadoMonitoreoOption(raw: string | null | undefined): string {
    const text = (raw ?? '').trim();
    if (!text) return '';
    const canon = (value: string): string =>
      value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[_\s-]+/g, ' ').trim().toUpperCase();
    const target = canon(text);
    const match = this.estadosControl.find(opt => canon(opt.value) === target || canon(opt.label) === target);
    return match ? match.value : text;
  }

  ngOnDestroy(): void {
    this.syncSubscription?.unsubscribe();
    this.syncSubscription = null;
    this.liberarVistaPreviaObjectUrl();
  }

  private liberarVistaPreviaObjectUrl(): void {
    if (this.vistaPreviaObjectUrl) {
      URL.revokeObjectURL(this.vistaPreviaObjectUrl);
      this.vistaPreviaObjectUrl = null;
    }
    this.vistaPreviaSafeUrl.set(null);
  }

  cerrarVistaPreviaEvidencia(): void {
    this.modalVistaPreviaAbierto.set(false);
    this.vistaPreviaNombre.set('');
    this.vistaPreviaEvidenciaId.set(0);
    this.vistaPreviaTipo.set('unsupported');
    this.liberarVistaPreviaObjectUrl();
    this.cdr.markForCheck();
  }

  verEvidencia(evidenciaId: number, nombreArchivo: string): void {
    if (evidenciaId <= 0 || this.operacionEnCurso()) return;
    this.service.descargarEvidencia(evidenciaId, true).subscribe({
      next: blob => {
        this.liberarVistaPreviaObjectUrl();
        const mime = (blob.type || '').toLowerCase();
        const lowerName = (nombreArchivo || '').toLowerCase();
        const tipo: 'pdf' | 'image' | 'text' | 'unsupported' =
          mime.includes('pdf') || lowerName.endsWith('.pdf')
            ? 'pdf'
            : mime.startsWith('image/') || /\.(png|jpe?g|webp|gif)$/.test(lowerName)
              ? 'image'
              : mime.startsWith('text/') || /\.(txt|csv)$/.test(lowerName)
                ? 'text'
                : 'unsupported';

        if (tipo !== 'unsupported') {
          const url = URL.createObjectURL(blob);
          this.vistaPreviaObjectUrl = url;
          this.vistaPreviaSafeUrl.set(this.sanitizer.bypassSecurityTrustResourceUrl(url));
        }

        this.vistaPreviaEvidenciaId.set(evidenciaId);
        this.vistaPreviaNombre.set(nombreArchivo || `evidencia-${evidenciaId}`);
        this.vistaPreviaTipo.set(tipo);
        this.modalVistaPreviaAbierto.set(true);
        this.cdr.markForCheck();
      },
      error: error => this.notificarError(this.mensajeError(error, 'No se pudo abrir la vista previa de la evidencia solicitada.'))
    });
  }

  descargarEvidencia(evidenciaId: number, nombreArchivo: string): void {
    if (evidenciaId <= 0 || this.operacionEnCurso()) return;
    this.service.descargarEvidencia(evidenciaId, false).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = nombreArchivo || `evidencia-${evidenciaId}`;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 10_000);
      },
      error: error => this.notificarError(this.mensajeError(error, 'No se pudo descargar la evidencia solicitada.'))
    });
  }

  etiquetaTipoControl(value: string): string {
    return canonicalCatalogLabel('CONTROL_TYPE', value) ?? 'Etiqueta no disponible';
  }

  etiquetaEstadoAlerta(value: string): string {
    return canonicalOperationalStatusLabel(value) ?? 'Etiqueta no disponible';
  }

  esAutomonitoreoActivo(item: AutomonitoreoDto): boolean {
    return item.monActivo !== false;
  }

  etiquetaEstadoAdministrativoAutomonitoreo(item: AutomonitoreoDto): string {
    return this.esAutomonitoreoActivo(item) ? 'Activo' : 'Inactivo';
  }

  controlesDeTipo(controles: ControlMonitoreoMatrizDto[], tipo: string): ControlMonitoreoMatrizDto[] {
    return controles.filter(control => control.tipo === tipo);
  }

  async guardarMonitoreoControl(control: ControlMonitoreoMatrizDto): Promise<void> {
    if (this.operacionEnCurso()) return;
    const evaluacionId = this.evaluacionId;
    const controlId = control.controlId;
    const dto: ControlMonitoreoActualizarDto = {
      evaluacionId,
      estadoMonitoreo: this.estadoMonitoreoDrafts[control.controlId]?.trim() || null,
      efectividadMonitoreo: this.efectividadMonitoreoDrafts[control.controlId]
    };
    const confirmado = await this.confirmarGuardado(
      'Guardar seguimiento del control',
      `¿Desea guardar el estado y la efectividad del control con ID ${controlId}?`,
      'Guardar seguimiento'
    );
    if (!confirmado || evaluacionId !== this.evaluacionId) return;
    this.guardando.set(true);
    this.service.actualizarMonitoreoControl(controlId, dto).subscribe({
      next: () => {
        this.guardando.set(false);
        this.persisted.emit();
        this.sync.notifyChange('monitoreo', evaluacionId);
        if (evaluacionId !== this.evaluacionId) return;
        this.notificarExito('Seguimiento del control actualizado.');
        this.cargarBloque6(evaluacionId);
        this.service.obtenerProyeccionDinamicaEvaluacion(evaluacionId).subscribe({ next: () => undefined, error: () => undefined });
      },
      error: error => {
        this.guardando.set(false);
        if (evaluacionId === this.evaluacionId) {
          this.notificarError(this.mensajeError(error, 'No se pudo actualizar el seguimiento del control.'));
        }
      }
    });
  }

  async guardarObservacion(tipo: 'area' | 'ugr'): Promise<void> {
    if (this.operacionEnCurso()) return;
    const evaluacionId = this.evaluacionId;
    const data = this.bloque6();
    const permitido = tipo === 'area' ? data?.puedeEditarObservacionesArea : data?.puedeEditarObservacionesUgr;
    if (!permitido) {
      this.notificarError(`No tiene permiso para editar Observaciones ${tipo === 'area' ? 'del Área' : 'UGR'}.`);
      return;
    }
    const etiqueta = tipo === 'area' ? 'del Área' : 'UGR';
    const confirmado = await this.confirmarGuardado(
      `Guardar Observaciones ${etiqueta}`,
      `¿Desea guardar las Observaciones ${etiqueta}?`,
      'Guardar observaciones'
    );
    if (!confirmado || evaluacionId !== this.evaluacionId) return;
    this.guardando.set(true);
    const request = tipo === 'area'
      ? this.service.actualizarObservacionArea(evaluacionId, this.observacionesArea)
      : this.service.actualizarObservacionUgr(evaluacionId, this.observacionesUgr);
    request.subscribe({
      next: () => {
        this.guardando.set(false);
        this.persisted.emit();
        this.sync.notifyChange('monitoreo', evaluacionId);
        if (evaluacionId !== this.evaluacionId) return;
        this.notificarExito(`Observaciones ${tipo === 'area' ? 'del Área' : 'UGR'} guardadas.`);
        this.cargarBloque6(evaluacionId);
        this.service.obtenerProyeccionDinamicaEvaluacion(evaluacionId).subscribe({ next: () => undefined, error: () => undefined });
      },
      error: error => {
        this.guardando.set(false);
        if (evaluacionId !== this.evaluacionId) return;
        if ((error as { status?: number })?.status === 403) this.notificarError(`No tiene permiso para editar Observaciones ${tipo === 'area' ? 'del Área' : 'UGR'}.`);
        else this.notificarError(this.mensajeError(error, `No se pudieron guardar Observaciones ${tipo === 'area' ? 'del Área' : 'UGR'}.`));
      }
    });
  }

  cargarEvidencia(control: ControlMonitoreoMatrizDto, archivos: File[]): void {
    const archivo = archivos[0];
    if (!archivo) return;
    const evaluacionId = this.evaluacionId;
    this.archivosPendientesPorControl.update(pendientes => ({ ...pendientes, [control.controlId]: [archivo] }));
    this.guardando.set(true);
    this.service.cargarEvidencia(archivo).subscribe({
      next: evidencia => this.service.vincularEvidencia({ evidenciaId: evidencia.eviId, tipoEntidad: 'control', entidadId: control.controlId }).subscribe({
        next: () => {
          this.guardando.set(false);
          this.archivosPendientesPorControl.update(pendientes => {
            const actualizados = { ...pendientes };
            delete actualizados[control.controlId];
            return actualizados;
          });
          this.persisted.emit();
          this.sync.notifyChange('monitoreo', evaluacionId);
          if (evaluacionId !== this.evaluacionId) return;
          this.notificarExito('Evidencia cargada y vinculada al control.');
          this.cargarBloque6(evaluacionId);
          this.service.obtenerProyeccionDinamicaEvaluacion(evaluacionId).subscribe({ next: () => undefined, error: () => undefined });
        },
        error: error => this.finalizarGuardadoError(error, 'El archivo se cargó, pero no se pudo vincular al control.')
      }),
      error: error => this.finalizarGuardadoError(error, 'No se pudo cargar la evidencia.')
    });
  }

  get politicaEvidencias() {
    return INSTITUTIONAL_EVIDENCE_FILE_POLICY;
  }

  async desvincularEvidencia(control: ControlMonitoreoMatrizDto, evidenciaId: number): Promise<void> {
    if (this.operacionEnCurso()) return;
    const evaluacionId = this.evaluacionId;
    const evidencia = control.evidencias.find(item => item.id === evidenciaId);
    const nombreArchivo = evidencia?.nombreArchivo || `evidencia #${evidenciaId}`;
    const confirmado = await this.confirmarGuardado(
      'Desvincular evidencia',
      `¿Desea desvincular “${nombreArchivo}” del control #${control.controlId}? El archivo no será eliminado.`,
      'Desvincular'
    );
    if (!confirmado || evaluacionId !== this.evaluacionId) return;
    this.guardando.set(true);
    this.service.desvincularEvidencia({ evidenciaId, tipoEntidad: 'control', entidadId: control.controlId }).subscribe({
      next: () => {
        this.guardando.set(false);
        this.persisted.emit();
        if (evaluacionId !== this.evaluacionId) return;
        this.notificarExito('Evidencia desvinculada. El archivo se conserva según su ciclo de vida.');
        this.cargarBloque6(evaluacionId);
        this.service.obtenerProyeccionDinamicaEvaluacion(evaluacionId).subscribe({ next: () => undefined, error: error => { if (evaluacionId === this.evaluacionId) this.finalizarGuardadoError(error, 'No se pudo confirmar la proyección de la versión del formulario.'); } });
      },
      error: error => this.finalizarGuardadoError(error, 'No se pudo desvincular la evidencia.')
    });
  }

  private normalizarResumen(resumen: ResumenMatricesOperativoDto): ResumenMatricesOperativoDto {
    return { ...resumen };
  }

  nuevoAlerta(): void {
    this.alertaEditandoId = null;
    this.alertaCodigo = '';
    this.alertaIndicador = '';
    this.alertaEstado = 'ACTIVO';
    this.alertaSnapshot = this.estadoAlertaFormulario();
    this.modalAlertaAbierto.set(true);
  }

  editarAlerta(alerta: SenalAlertaDto): void {
    if (this.operacionEnCurso()) return;
    this.alertaEditandoId = alerta.aleId;
    this.alertaCodigo = alerta.aleCodigo;
    this.alertaIndicador = alerta.aleIndicador;
    this.alertaEstado = alerta.aleEstado === 'INACTIVO' ? 'INACTIVO' : 'ACTIVO';
    this.alertaSnapshot = this.estadoAlertaFormulario();
    this.modalAlertaAbierto.set(true);
  }

  async crearAlerta(): Promise<void> {
    if (this.operacionEnCurso()) return;
    if (this.evaluacionId <= 0 || !this.alertaCodigo.trim() || !this.alertaIndicador.trim()) {
      this.notificarError('Seleccione una evaluación y complete código e indicador de la alerta.');
      return;
    }
    if (this.alertaCodigo.trim().length > 50) {
      this.notificarError('El código de alerta no puede exceder 50 caracteres.');
      return;
    }
    if (this.alertaIndicador.trim().length > this.maxIndicadorLength) {
      this.notificarError(`El indicador debe contener entre 1 y ${this.maxIndicadorLength} caracteres.`);
      return;
    }

    const evaluacionId = this.evaluacionId;
    const editandoId = this.alertaEditandoId;
    const confirmado = await this.confirmarGuardado(
      editandoId ? 'Actualizar señal de alerta' : 'Registrar señal de alerta',
      editandoId
        ? '¿Desea guardar los cambios de esta señal de alerta?'
        : '¿Desea registrar esta señal de alerta para la evaluación seleccionada?',
      editandoId ? 'Guardar cambios' : 'Registrar alerta'
    );
    if (!confirmado || evaluacionId !== this.evaluacionId) return;

    const dto: SenalAlertaGuardarDto = {
      aleEvaluacionId: evaluacionId,
      aleCodigo: this.alertaCodigo.trim(),
      aleIndicador: this.alertaIndicador.trim(),
      aleEstado: this.alertaEstado
    };
    this.guardando.set(true);
    const request$: Observable<unknown> = editandoId
      ? this.service.actualizarAlerta(editandoId, dto)
      : this.service.crearAlerta(dto);
    request$.subscribe({
      next: () => {
        this.guardando.set(false);
        this.persisted.emit();
        this.sync.notifyChange('monitoreo', evaluacionId);
        if (evaluacionId !== this.evaluacionId) return;
        this.notificarExito(editandoId ? 'Señal de alerta actualizada correctamente.' : 'Señal de alerta registrada correctamente.');
        this.cerrarModalAlertaForzado();
        this.cargarSeguimiento(true);
        if (!this.evaluacionIdInicial) this.cargarResumen();
      },
      error: error => {
        this.guardando.set(false);
        if (evaluacionId === this.evaluacionId) {
          this.notificarError(this.mensajeError(error, editandoId ? 'No se pudo actualizar la señal de alerta.' : 'No se pudo registrar la señal de alerta.'));
        }
      }
    });
  }

  async cambiarEstado(alerta: SenalAlertaDto): Promise<void> {
    if (this.operacionEnCurso()) return;
    const evaluacionId = this.evaluacionId;
    if (!this.alertas().some(item => item.aleId === alerta.aleId)) return;
    const nuevoEstado: 'ACTIVO' | 'INACTIVO' = alerta.aleEstado === 'ACTIVO' ? 'INACTIVO' : 'ACTIVO';
    const confirmado = await this.confirmarGuardado(
      `${nuevoEstado === 'ACTIVO' ? 'Activar' : 'Inactivar'} alerta`,
      `¿Desea ${nuevoEstado === 'ACTIVO' ? 'activar' : 'inactivar'} la alerta ${alerta.aleCodigo}?`,
      nuevoEstado === 'ACTIVO' ? 'Activar alerta' : 'Inactivar alerta'
    );
    if (!confirmado || evaluacionId !== this.evaluacionId) return;
    this.guardando.set(true);
    this.service.cambiarEstadoAlerta(alerta.aleId, nuevoEstado).subscribe({
      next: () => {
        this.guardando.set(false);
        this.persisted.emit();
        this.sync.notifyChange('monitoreo', evaluacionId);
        if (evaluacionId !== this.evaluacionId) return;
        this.notificarExito(`Alerta ${nuevoEstado === 'ACTIVO' ? 'activada' : 'inactivada'} correctamente.`);
        this.cargarSeguimiento(true);
        if (!this.evaluacionIdInicial) this.cargarResumen();
      },
      error: error => {
        this.guardando.set(false);
        if (evaluacionId === this.evaluacionId) this.notificarError(this.mensajeError(error, 'No se pudo cambiar el estado de la alerta.'));
      }
    });
  }

  nuevoAutomonitoreo(): void {
    this.automonitoreoEditandoId = null;
    this.monEstadoRiesgo = '';
    this.monEstadoControles = '';
    this.monResultado = '';
    this.automonitoreoSnapshot = this.estadoAutomonitoreoFormulario();
    this.modalAutomonitoreoAbierto.set(true);
  }

  editarAutomonitoreo(item: AutomonitoreoDto): void {
    if (this.operacionEnCurso()) return;
    this.automonitoreoEditandoId = item.monId;
    this.monEstadoRiesgo = this.normalizarEstadoRiesgoOption(item.monEstadoRiesgo);
    const controlOpt = this.normalizarEstadoMonitoreoOption(item.monEstadoContr);
    this.monEstadoControles = this.estadosControl.some(opt => opt.value === controlOpt) ? controlOpt : '';
    this.monResultado = item.monResultado;
    this.automonitoreoSnapshot = this.estadoAutomonitoreoFormulario();
    this.modalAutomonitoreoAbierto.set(true);
  }

  async registrarAutomonitoreo(): Promise<void> {
    if (this.operacionEnCurso()) return;
    if (this.evaluacionId <= 0 || !this.monEstadoRiesgo.trim() || !this.monEstadoControles.trim() || !this.monResultado.trim()) {
      this.notificarError('Seleccione una evaluación y complete todos los campos del automonitoreo.');
      return;
    }
    if (this.monResultado.trim().length > this.maxResultadoLength) {
      this.notificarError(`El resultado es obligatorio y no puede exceder ${this.maxResultadoLength} caracteres.`);
      return;
    }

    const evaluacionId = this.evaluacionId;
    const editandoId = this.automonitoreoEditandoId;
    const confirmado = await this.confirmarGuardado(
      editandoId ? 'Actualizar automonitoreo' : 'Registrar automonitoreo',
      editandoId
        ? '¿Desea guardar los cambios de este registro de automonitoreo?'
        : '¿Desea registrar este resultado de automonitoreo?',
      editandoId ? 'Guardar cambios' : 'Registrar automonitoreo'
    );
    if (!confirmado || evaluacionId !== this.evaluacionId) return;

    const dto: AutomonitoreoGuardarDto = {
      monEvaluacionId: evaluacionId,
      monEstadoRiesgo: this.monEstadoRiesgo.trim(),
      monEstadoContr: this.monEstadoControles.trim(),
      monResultado: this.monResultado.trim()
    };
    this.guardando.set(true);
    const request$: Observable<unknown> = editandoId
      ? this.service.actualizarAutomonitoreo(editandoId, dto)
      : this.service.registrarAutomonitoreo(dto);
    request$.subscribe({
      next: () => {
        this.guardando.set(false);
        this.persisted.emit();
        this.sync.notifyChange('monitoreo', evaluacionId);
        if (evaluacionId !== this.evaluacionId) return;
        this.notificarExito(editandoId ? 'Automonitoreo actualizado correctamente.' : 'Automonitoreo registrado correctamente.');
        this.cerrarModalAutomonitoreoForzado();
        this.cargarSeguimiento(true);
        if (!this.evaluacionIdInicial) this.cargarResumen();
      },
      error: error => {
        this.guardando.set(false);
        if (evaluacionId === this.evaluacionId) {
          this.notificarError(this.mensajeError(error, editandoId ? 'No se pudo actualizar el automonitoreo.' : 'No se pudo registrar el automonitoreo.'));
        }
      }
    });
  }

  async cambiarEstadoAutomonitoreo(item: AutomonitoreoDto): Promise<void> {
    if (this.operacionEnCurso()) return;
    const evaluacionId = this.evaluacionId;
    if (evaluacionId <= 0 || !this.automonitoreos().some(entry => entry.monId === item.monId)) return;
    const nuevoActivo = !this.esAutomonitoreoActivo(item);
    const confirmado = await this.confirmarGuardado(
      nuevoActivo ? 'Activar automonitoreo' : 'Inactivar automonitoreo',
      nuevoActivo
        ? '¿Desea activar este automonitoreo? El registro volverá a considerarse vigente para seguimiento operativo.'
        : '¿Desea inactivar este automonitoreo? El registro permanecerá disponible para consulta histórica y podrá activarse nuevamente.',
      nuevoActivo ? 'Activar automonitoreo' : 'Inactivar automonitoreo'
    );
    if (!confirmado || evaluacionId !== this.evaluacionId) return;
    this.guardando.set(true);
    this.service.cambiarEstadoAutomonitoreo(item.monId, evaluacionId, nuevoActivo).subscribe({
      next: () => {
        this.guardando.set(false);
        this.persisted.emit();
        this.sync.notifyChange('monitoreo', evaluacionId);
        if (evaluacionId !== this.evaluacionId) return;
        this.notificarExito(nuevoActivo ? 'Automonitoreo activado correctamente.' : 'Automonitoreo inactivado correctamente.');
        this.cargarSeguimiento(true);
        if (!this.evaluacionIdInicial) this.cargarResumen();
      },
      error: error => {
        this.guardando.set(false);
        if (evaluacionId === this.evaluacionId) {
          this.notificarError(this.mensajeError(error, 'No se pudo cambiar el estado del automonitoreo.'));
        }
      }
    });
  }

  private finalizarError(error: unknown, mensaje: string): void {
    this.cargando.set(false);
    this.notificarError(this.mensajeError(error, mensaje));
  }

  private finalizarErrorRecarga(error: unknown, mensaje: string, preservarExitoGuardado: boolean): void {
    this.cargando.set(false);
    if (preservarExitoGuardado) {
      this.error.set('El registro se guardó correctamente, pero no se pudo actualizar la consulta de seguimiento en este momento. No reintente el guardado para evitar duplicados.');
      this.cdr.markForCheck();
      return;
    }
    this.notificarError(this.mensajeError(error, mensaje));
  }

  private finalizarGuardadoError(error: unknown, mensaje: string): void {
    this.guardando.set(false);
    this.notificarError(this.mensajeError(error, mensaje));
  }

  private notificarError(mensaje: string): void {
    this.error.set(mensaje);
    this.mensaje.set(null);
    void this.notification.notify({
      title: 'No se pudo completar la operación',
      message: mensaje,
      icon: 'error',
      confirmIcon: 'cancel',
      confirmLabel: 'Aceptar',
      confirmVariant: 'danger'
    });
  }

  private notificarExito(mensaje: string): void {
    this.mensaje.set(mensaje);
    this.error.set(null);
    void this.notification.notify({
      title: 'Operación completada',
      message: mensaje,
      icon: 'success',
      confirmIcon: 'confirm',
      confirmLabel: 'Aceptar',
      confirmVariant: 'success'
    });
  }

  private mensajeError(error: unknown, mensaje: string): string {
    const respuesta = error as { error?: { mensaje?: string }; message?: string };
    return mensajeUsuarioSeguro(respuesta?.error?.mensaje ?? respuesta?.message, mensaje);
  }

  operacionEnCurso(): boolean {
    return this.guardando() || this.confirmando();
  }

  alertaFormularioValido(): boolean {
    return this.evaluacionId > 0
      && this.alertaCodigo.trim().length > 0
      && this.alertaCodigo.trim().length <= 50
      && this.alertaIndicador.trim().length > 0
      && this.alertaIndicador.trim().length <= this.maxIndicadorLength;
  }

  automonitoreoFormularioValido(): boolean {
    return this.evaluacionId > 0
      && this.monEstadoRiesgo.trim().length > 0
      && this.monEstadoControles.trim().length > 0
      && this.monResultado.trim().length > 0
      && this.monResultado.trim().length <= this.maxResultadoLength;
  }

  observacionValida(tipo: 'area' | 'ugr'): boolean {
    return (tipo === 'area' ? this.observacionesArea : this.observacionesUgr).trim().length > 0;
  }

  async solicitarCierreAlerta(): Promise<void> {
    if (this.operacionEnCurso()) return;
    if (this.estadoAlertaFormulario() !== this.alertaSnapshot) {
      const confirmado = await this.confirmation.confirm({
        title: 'Descartar señal de alerta',
        message: '¿Desea descartar los datos de la señal de alerta?',
        confirmLabel: 'Descartar cambios',
        cancelLabel: 'Continuar editando',
        confirmIcon: 'delete',
        confirmVariant: 'danger',
        icon: 'warning'
      });
      if (!confirmado) return;
    }
    this.cerrarModalAlertaForzado();
  }

  async solicitarCierreAutomonitoreo(): Promise<void> {
    if (this.operacionEnCurso()) return;
    if (this.estadoAutomonitoreoFormulario() !== this.automonitoreoSnapshot) {
      const confirmado = await this.confirmation.confirm({
        title: 'Descartar automonitoreo',
        message: '¿Desea descartar los datos del automonitoreo?',
        confirmLabel: 'Descartar cambios',
        cancelLabel: 'Continuar editando',
        confirmIcon: 'delete',
        confirmVariant: 'danger',
        icon: 'warning'
      });
      if (!confirmado) return;
    }
    this.cerrarModalAutomonitoreoForzado();
  }

  private async confirmarGuardado(title: string, message: string, confirmLabel: string): Promise<boolean> {
    if (this.confirmando()) return false;
    this.confirmando.set(true);
    try {
      return await this.confirmation.confirm({
        title,
        message,
        confirmLabel,
        cancelLabel: 'Continuar editando',
        confirmIcon: 'save',
        confirmVariant: 'primary'
      });
    } finally {
      this.confirmando.set(false);
    }
  }

  private estadoAlertaFormulario(): string {
    return JSON.stringify([this.evaluacionId, this.alertaCodigo, this.alertaIndicador, this.alertaEstado]);
  }

  private estadoAutomonitoreoFormulario(): string {
    return JSON.stringify([this.evaluacionId, this.monEstadoRiesgo, this.monEstadoControles, this.monResultado]);
  }

  cerrarModalAlertaForzado(): void {
    this.modalAlertaAbierto.set(false);
    this.alertaEditandoId = null;
    this.alertaCodigo = '';
    this.alertaIndicador = '';
    this.alertaEstado = 'ACTIVO';
    this.alertaSnapshot = this.estadoAlertaFormulario();
  }

  cerrarModalAutomonitoreoForzado(): void {
    this.modalAutomonitoreoAbierto.set(false);
    this.automonitoreoEditandoId = null;
    this.monEstadoRiesgo = '';
    this.monEstadoControles = '';
    this.monResultado = '';
    this.automonitoreoSnapshot = this.estadoAutomonitoreoFormulario();
  }
}
