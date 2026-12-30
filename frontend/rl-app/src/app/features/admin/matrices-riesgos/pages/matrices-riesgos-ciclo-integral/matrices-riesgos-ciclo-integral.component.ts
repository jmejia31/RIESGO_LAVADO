import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { EMPTY, Subscription, expand, map, reduce } from 'rxjs';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { MatricesRiesgosSyncService } from '../../data-access/matrices-riesgos-sync.service';
import { EvaluacionRiesgoResumenDto, EvaluacionesPaginadasDto } from '../../models/matrices-riesgos.models';
import { MatricesRiesgosGestionComponent } from '../../components/matrices-riesgos-gestion/matrices-riesgos-gestion.component';
import { MatricesRiesgosMitigacionComponent } from '../../components/matrices-riesgos-mitigacion/matrices-riesgos-mitigacion.component';
import { MatricesRiesgosMonitoreoOperativoComponent } from '../../components/matrices-riesgos-monitoreo-operativo/matrices-riesgos-monitoreo-operativo.component';
import { MatricesRiesgosComponent } from '../matrices-riesgos/matrices-riesgos.component';
import { ConfiguracionCalculoComponent } from '../configuracion-calculo/configuracion-calculo.component';
import { normalizarMojibakeVisibleUtf8 } from '../../utils/text-encoding.util';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { mensajeErrorHttpUsuario } from '../../../../../shared/notification/user-message.util';

type VistaCiclo = 'matriz' | 'riesgos' | 'mitigacion' | 'monitoreo' | 'configuracion';
type EstadoCargaOperativa = 'idle' | 'loading' | 'loaded' | 'empty' | 'error';

const TAMANO_PAGINA_OPERATIVA = 200;
const MENSAJE_CARGA_OPERATIVA = 'No se pudieron cargar las evaluaciones operativas.';

@Component({
  selector: 'app-matrices-riesgos-ciclo-integral',
  standalone: true,
  imports: [
    MatricesRiesgosComponent,
    MatricesRiesgosGestionComponent,
    MatricesRiesgosMitigacionComponent,
    MatricesRiesgosMonitoreoOperativoComponent,
    ConfiguracionCalculoComponent
  ],
  templateUrl: './matrices-riesgos-ciclo-integral.component.html',
  styleUrl: './matrices-riesgos-ciclo-integral.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class MatricesRiesgosCicloIntegralComponent implements OnInit, OnDestroy {
  private readonly service = inject(MatricesRiesgosService);
  private readonly sync = inject(MatricesRiesgosSyncService, { optional: true });
  private readonly notification = inject(InstitutionalNotificationService);
  private readonly route = inject(ActivatedRoute, { optional: true });
  private readonly router = inject(Router, { optional: true });
  private cargaEvaluaciones?: Subscription;
  private rutaQuerySub?: Subscription;
  private syncSub?: Subscription;
  private generacionCarga = 0;
  private refrescoPendiente = false;

  readonly vista = signal<VistaCiclo>('matriz');
  readonly evaluaciones = signal<EvaluacionRiesgoResumenDto[]>([]);
  readonly error = signal<string | null>(null);
  readonly estadoCarga = signal<EstadoCargaOperativa>('idle');

  ngOnInit(): void {
    this.syncSub = this.sync?.changes$.subscribe(event => {
      if ((event.source === 'evaluacion' || event.source === 'riesgos') && this.esVistaOperativa(this.vista())) {
        this.actualizarEvaluacionesOperativas();
      }
    });
    if (!this.route) return;
    this.rutaQuerySub = this.route.queryParamMap.subscribe(params => {
      const vistaParam = this.normalizarVista(params.get('vista'));
      if (vistaParam !== this.vista()) {
        this.aplicarVista(vistaParam, false);
      }
    });
  }

  seleccionarVista(vista: VistaCiclo): void {
    this.aplicarVista(vista, true);
  }

  private normalizarVista(valor: string | null): VistaCiclo {
    switch ((valor ?? '').trim().toLowerCase()) {
      case 'riesgos':
        return 'riesgos';
      case 'mitigacion':
        return 'mitigacion';
      case 'monitoreo':
        return 'monitoreo';
      case 'configuracion':
        return 'configuracion';
      default:
        return 'matriz';
    }
  }

  private aplicarVista(vista: VistaCiclo, sincronizarUrl: boolean): void {
    const vistaAnterior = this.vista();
    this.vista.set(vista);

    if (sincronizarUrl && this.router && this.route) {
      const actual = this.normalizarVista(this.route.snapshot.queryParamMap.get('vista'));
      if (actual !== vista || !this.route.snapshot.queryParamMap.has('vista')) {
        void this.router.navigate([], {
          relativeTo: this.route,
          queryParams: { vista },
          queryParamsHandling: 'merge',
          replaceUrl: true
        });
      }
    }

    if (!this.esVistaOperativa(vista)) {
      if (this.esVistaOperativa(vistaAnterior)) this.invalidarCargaOperativa();
      this.error.set(null);
      return;
    }

    this.error.set(null);
    // Reusar una petición en curso al alternar entre las vistas operativas evita
    // solicitudes duplicadas; al volver desde otra vista siempre se refresca.
    if (!this.cargaEvaluaciones || this.cargaEvaluaciones.closed) {
      this.cargarEvaluacionesOperativas();
    }
  }

  actualizarEvaluacionesOperativas(): void {
    if (!this.esVistaOperativa(this.vista())) return;
    if (this.cargaEvaluaciones && !this.cargaEvaluaciones.closed) {
      this.refrescoPendiente = true;
      return;
    }
    this.cargarEvaluacionesOperativas();
  }

  ngOnDestroy(): void {
    this.syncSub?.unsubscribe();
    this.syncSub = undefined;
    this.rutaQuerySub?.unsubscribe();
    this.rutaQuerySub = undefined;
    this.invalidarCargaOperativa();
  }

  private esVistaOperativa(vista: VistaCiclo): boolean {
    return vista === 'mitigacion' || vista === 'monitoreo';
  }

  private invalidarCargaOperativa(): void {
    this.generacionCarga += 1;
    this.cargaEvaluaciones?.unsubscribe();
    this.cargaEvaluaciones = undefined;
    this.refrescoPendiente = false;
    this.evaluaciones.set([]);
    this.error.set(null);
    this.estadoCarga.set('idle');
  }

  private cargarEvaluacionesOperativas(): void {
    this.cargaEvaluaciones?.unsubscribe();
    const generacion = ++this.generacionCarga;
    this.error.set(null);
    this.estadoCarga.set('loading');

    this.cargaEvaluaciones = this.service.listarEvaluaciones({
      pagina: 1,
      registrosPorPagina: TAMANO_PAGINA_OPERATIVA
    }).pipe(
      expand(pagina => {
        this.validarMetadatosPagina(pagina);
        return pagina.totalPaginas > pagina.pagina
          ? this.service.listarEvaluaciones({
            pagina: pagina.pagina + 1,
            registrosPorPagina: TAMANO_PAGINA_OPERATIVA
          })
          : EMPTY;
      }, 1),
      map((pagina, indice) => this.validarPagina(pagina, indice + 1)),
      reduce((paginas, pagina) => [...paginas, pagina], [] as EvaluacionesPaginadasDto[]),
      map(paginas => this.combinarPaginas(paginas))
    ).subscribe({
      next: items => {
        if (generacion !== this.generacionCarga || !this.esVistaOperativa(this.vista())) return;
        this.evaluaciones.set(items.map(item => ({
          ...item,
          riesgoNombre: normalizarMojibakeVisibleUtf8(item.riesgoNombre),
          estado: normalizarMojibakeVisibleUtf8(item.estado)
        })));
        this.error.set(null);
        this.estadoCarga.set(items.length > 0 ? 'loaded' : 'empty');
        this.finalizarCarga(generacion);
      },
      error: error => {
        if (generacion !== this.generacionCarga || !this.esVistaOperativa(this.vista())) return;
        this.evaluaciones.set([]);
        const mensaje = mensajeErrorHttpUsuario(error, MENSAJE_CARGA_OPERATIVA);
        this.error.set(mensaje);
        this.estadoCarga.set('error');
        void this.notification.notify({
          title: 'No se pudieron cargar las evaluaciones',
          message: mensaje,
          icon: 'error',
          confirmIcon: 'cancel',
          confirmLabel: 'Aceptar',
          confirmVariant: 'danger'
        });
        this.finalizarCarga(generacion);
      }
    });
  }

  private finalizarCarga(generacion: number): void {
    if (generacion !== this.generacionCarga) return;
    this.cargaEvaluaciones = undefined;
    if (!this.refrescoPendiente || !this.esVistaOperativa(this.vista())) return;
    this.refrescoPendiente = false;
    this.cargarEvaluacionesOperativas();
  }

  private validarMetadatosPagina(pagina: EvaluacionesPaginadasDto): void {
    const items = pagina?.items;
    const paginaValida = Number.isInteger(pagina?.pagina) && pagina.pagina >= 1;
    const tamanoValido = Number.isInteger(pagina?.registrosPorPagina) && pagina.registrosPorPagina > 0;
    const totalValido = Number.isInteger(pagina?.totalRegistros) && pagina.totalRegistros >= 0;
    const paginasValidas = Number.isInteger(pagina?.totalPaginas) && pagina.totalPaginas >= 0;
    if (!Array.isArray(items) || !paginaValida || !tamanoValido || !totalValido || !paginasValidas) {
      throw new Error('Error de consistencia de paginación');
    }

    const paginasEsperadas = pagina.totalRegistros === 0
      ? 0
      : Math.ceil(pagina.totalRegistros / pagina.registrosPorPagina);
    if (pagina.totalPaginas !== paginasEsperadas || pagina.pagina > Math.max(1, pagina.totalPaginas)) {
      throw new Error('Error de consistencia de paginación');
    }
  }

  private validarPagina(pagina: EvaluacionesPaginadasDto, numeroEsperado: number): EvaluacionesPaginadasDto {
    this.validarMetadatosPagina(pagina);
    const paginasPorRecorrer = Math.max(1, pagina.totalPaginas);
    const cantidadEsperada = Math.min(
      pagina.registrosPorPagina,
      Math.max(0, pagina.totalRegistros - ((numeroEsperado - 1) * pagina.registrosPorPagina))
    );
    if (pagina.pagina !== numeroEsperado || numeroEsperado > paginasPorRecorrer || pagina.items.length !== cantidadEsperada) {
      throw new Error('Error de consistencia de paginación');
    }
    return pagina;
  }

  private combinarPaginas(paginas: EvaluacionesPaginadasDto[]): EvaluacionRiesgoResumenDto[] {
    const primera = paginas[0];
    if (!primera) throw new Error('Error de consistencia de paginación');

    const paginasEsperadas = Math.max(1, primera.totalPaginas);
    if (paginas.length !== paginasEsperadas || paginas.some(pagina =>
      pagina.totalRegistros !== primera.totalRegistros ||
      pagina.totalPaginas !== primera.totalPaginas ||
      pagina.registrosPorPagina !== primera.registrosPorPagina ||
      pagina.modoAplicado !== primera.modoAplicado ||
      pagina.familiaResueltaId !== primera.familiaResueltaId ||
      pagina.familiaResueltaCodigo !== primera.familiaResueltaCodigo ||
      pagina.familiaResueltaNombre !== primera.familiaResueltaNombre ||
      pagina.sinFamiliaPredeterminada !== primera.sinFamiliaPredeterminada ||
      pagina.versionResueltaId !== primera.versionResueltaId
    )) {
      throw new Error('Error de consistencia de paginación');
    }

    const unicas = new Map<number, EvaluacionRiesgoResumenDto>();
    for (const pagina of paginas) {
      for (const item of pagina.items) {
        if (!Number.isInteger(item?.evaId) || item.evaId <= 0) {
          throw new Error('Error de consistencia de paginación');
        }
        const existente = unicas.get(item.evaId);
        if (existente && JSON.stringify(existente) !== JSON.stringify(item)) {
          throw new Error('Error de consistencia de paginación');
        }
        if (!existente) unicas.set(item.evaId, item);
      }
    }
    if (unicas.size !== primera.totalRegistros) throw new Error('Error de consistencia de paginación');
    return [...unicas.values()];
  }
}
