import { ChangeDetectionStrategy, Component, OnInit, signal, computed, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { mensajeErrorHttpUsuario, resumenErrorTecnico } from '../../../../../shared/notification/user-message.util';
import { FormsModule } from '@angular/forms';
import { ListasService } from '../../data-access/listas.service';
import { CoincidenciaEmpleadoDetalle, CoincidenciaEmpleadoResumen, Paginado } from '../../models/listas.models';
import { AuthService } from '../../../../../core/auth/auth.service';
import * as XLSX from '../../../../../core/utils/excel-export.util';

import { ActionIconComponent, renderActionIconSvg } from '../../../../../shared/components/action-icon/action-icon.component';
import { DataPaginationComponent } from '../../../../../shared/components/data-pagination/data-pagination.component';
import { PageSizeSelectorComponent } from '../../../../../shared/components/page-size-selector/page-size-selector.component';
import { ReportPreviewService } from '../../../../../shared/report-preview/report-preview.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { SortableTableHeaderComponent, SortDirection } from '../../../../../shared/components/sortable-table-header/sortable-table-header.component';
import { InstitutionalTooltipDirective } from '../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';

@Component({
  selector: 'app-coincidencias-empleado',
  standalone: true,
  imports: [ActionIconComponent, DataPaginationComponent, PageSizeSelectorComponent, SortableTableHeaderComponent, InstitutionalTooltipDirective, CommonModule, FormsModule],
  templateUrl: './coincidencias-empleado.component.html',
  changeDetection: ChangeDetectionStrategy.Eager
})
export class CoincidenciasEmpleadoComponent implements OnInit {
  private readonly reportPreview = inject(ReportPreviewService);
  private readonly notification = inject(InstitutionalNotificationService);
  resumen = signal<CoincidenciaEmpleadoResumen[]>([]);
  cargando = signal(true);
  
  // Búsqueda y paginación
  buscarTerm = signal('');
  paginaActual = signal(1);
  registrosPorPagina = signal(25);
  totalRegistros = signal(0);
  totalPaginasServidor = signal(0);
  
  // Detalle Modal
  mostrarModal = signal(false);
  cargandoDetalle = signal(false);
  fechaSeleccionada = signal('');
  detalleRegistros = signal<CoincidenciaEmpleadoDetalle[]>([]);
  
  // Búsqueda en el modal
  buscarTermDetalle = signal('');
  filtroCalificacion = signal<string>('Todas');
  paginaDetalleActual = signal(1);
  registrosDetallePorPagina = signal(25);
  totalRegistrosDetalle = signal(0);
  totalPaginasDetalleServidor = signal(0);
  ordenResumen = signal('id');
  direccionResumen = signal<SortDirection>('asc');
  ordenDetalle = signal('id');
  direccionDetalle = signal<SortDirection>('asc');
  private secuenciaCargaResumen = 0;
  private secuenciaCargaDetalle = 0;

  protected readonly Math = Math;

  constructor(
    private listasService: ListasService,
    private authService: AuthService,
    private confirmation: InstitutionalConfirmationService
  ) {}

  ngOnInit() {
    this.cargarResumen();
  }

  cargarResumen() {
    const solicitudId = ++this.secuenciaCargaResumen;
    this.cargando.set(true);
    this.listasService.getResumenCoincidenciasEmpleadoPaginado({ pagina: this.paginaActual(), tamanoPagina: this.registrosPorPagina(), buscar: this.buscarTerm(), orden: this.ordenResumen(), direccion: this.direccionResumen() }).subscribe({
      next: (datos) => {
        if (solicitudId !== this.secuenciaCargaResumen) return;
        this.resumen.set(datos.items);
        this.totalRegistros.set(datos.totalRegistros);
        this.totalPaginasServidor.set(datos.totalPaginas);
        this.paginaActual.set(datos.pagina);
        this.cargando.set(false);
      },
      error: (err) => {
        if (solicitudId !== this.secuenciaCargaResumen) return;
        console.error('Error al cargar resumen:', resumenErrorTecnico(err));
        this.cargando.set(false);
        this.mostrarError(
          'No se pudieron cargar las coincidencias de empleado',
          'No se pudo cargar el resumen de coincidencias de empleado.'
        );
      }
    });
  }

  // Filtrado y paginación del resumen
  resumenFiltrado = computed(() => {
    return this.resumen();
  });

  totalPaginas = computed(() => {
    return this.totalPaginasServidor();
  });

  resumenPaginado = computed(() => {
    return this.resumen();
  });

  cambiarPagina(p: number) {
    if (p >= 1 && p <= this.totalPaginas()) {
      this.paginaActual.set(p);
      this.cargarResumen();
    }
  }

  // Formateador de fechas
  formatearFechaSimple(fechaStr: string): string {
    if (!fechaStr) return '';
    try {
      const d = new Date(fechaStr);
      if (isNaN(d.getTime())) return fechaStr;
      const dia = String(d.getDate()).padStart(2, '0');
      const mes = String(d.getMonth() + 1).padStart(2, '0');
      const anio = d.getFullYear();
      return `${dia}/${mes}/${anio}`;
    } catch {
      return fechaStr;
    }
  }

  formatearFechaCompleta(fechaStr: string): string {
    if (!fechaStr) return '';
    try {
      const d = new Date(fechaStr);
      if (isNaN(d.getTime())) return fechaStr;
      return d.toLocaleString('es-HN', { hour12: false });
    } catch {
      return fechaStr;
    }
  }

  verDetalles(item: CoincidenciaEmpleadoResumen) {
    const f = item.fechaEncontro.split('T')[0];
    this.fechaSeleccionada.set(f);
    this.mostrarModal.set(true);
    this.cargandoDetalle.set(true);
    this.detalleRegistros.set([]);
    this.buscarTermDetalle.set('');
    this.filtroCalificacion.set('Todas');
    this.paginaDetalleActual.set(1);
    
    this.cargarDetalle();
  }

  cambiarBuscar(valor: string): void {
    this.buscarTerm.set(valor);
    this.paginaActual.set(1);
    this.cargarResumen();
  }

  cambiarRegistrosPorPagina(valor: number): void {
    this.registrosPorPagina.set(Number(valor));
    this.paginaActual.set(1);
    this.cargarResumen();
  }

  ordenarResumen(columna: string): void {
    if (this.ordenResumen() === columna) this.direccionResumen.set(this.direccionResumen() === 'asc' ? 'desc' : 'asc');
    else { this.ordenResumen.set(columna); this.direccionResumen.set('asc'); }
    this.paginaActual.set(1); this.cargarResumen();
  }

  cambiarBuscarDetalle(valor: string): void {
    this.buscarTermDetalle.set(valor);
    this.paginaDetalleActual.set(1);
    this.cargarDetalle();
  }

  cambiarCalificacion(valor: string): void {
    this.filtroCalificacion.set(valor);
    this.paginaDetalleActual.set(1);
    this.cargarDetalle();
  }

  cambiarRegistrosDetallePorPagina(valor: number): void {
    this.registrosDetallePorPagina.set(Number(valor));
    this.paginaDetalleActual.set(1);
    this.cargarDetalle();
  }

  private cargarDetalle(): void {
    const solicitudId = ++this.secuenciaCargaDetalle;
    this.cargandoDetalle.set(true);
    this.listasService.getDetalleCoincidenciasEmpleadoPaginado({ fecha: this.fechaSeleccionada(), pagina: this.paginaDetalleActual(), tamanoPagina: this.registrosDetallePorPagina(), buscar: this.buscarTermDetalle(), calificacion: this.filtroCalificacion() === 'Todas' ? '' : this.filtroCalificacion(), orden: this.ordenDetalle(), direccion: this.direccionDetalle() }).subscribe({
      next: (datos) => {
        if (solicitudId !== this.secuenciaCargaDetalle) return;
        this.detalleRegistros.set(datos.items);
        this.totalRegistrosDetalle.set(datos.totalRegistros);
        this.totalPaginasDetalleServidor.set(datos.totalPaginas);
        this.paginaDetalleActual.set(datos.pagina);
        this.cargandoDetalle.set(false);
      },
      error: (err) => {
        if (solicitudId !== this.secuenciaCargaDetalle) return;
        console.error('Error al cargar detalle:', resumenErrorTecnico(err));
        this.cargandoDetalle.set(false);
        this.mostrarError(
          'No se pudo cargar el detalle de coincidencias de empleado',
          'No se pudo cargar el detalle de coincidencias de empleado.'
        );
      }
    });
  }

  ordenarDetalle(columna: string): void {
    if (this.ordenDetalle() === columna) this.direccionDetalle.set(this.direccionDetalle() === 'asc' ? 'desc' : 'asc');
    else { this.ordenDetalle.set(columna); this.direccionDetalle.set('asc'); }
    this.paginaDetalleActual.set(1); this.cargarDetalle();
  }

  cerrarModal() {
    this.mostrarModal.set(false);
  }

  detalleFiltrado = computed(() => {
    return this.detalleRegistros();
  });

  totalPaginasDetalle = computed(() => {
    return this.totalPaginasDetalleServidor();
  });

  detallePaginado = computed(() => {
    return this.detalleRegistros();
  });

  cambiarPaginaDetalle(p: number) {
    if (p >= 1 && p <= this.totalPaginasDetalle()) {
      this.paginaDetalleActual.set(p);
      this.cargarDetalle();
    }
  }

  private mostrarError(title: string, text: string) {
    void this.notification.notify({ title, message: text, icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
  }

  imprimir(item: CoincidenciaEmpleadoResumen) {
    const f = item.fechaEncontro.split('T')[0];
    void this.notification.showLoading('Exportando coincidencias', 'Obteniendo registros detallados para la exportación a Excel...');
    this.listasService.getDetalleCoincidenciasEmpleadoParaExportar(f).subscribe({
        next: (registros) => {
          if (!registros || registros.length === 0) {
            this.notification.closeLoading();
            void this.notification.notify({ title: 'Sin registros para exportar', message: 'No hay registros de coincidencias para esta fecha para exportar.', icon: 'info', confirmIcon: 'view', confirmVariant: 'primary' });
            return;
          }

          // Obtener información para el encabezado del reporte
          const institucion = 'Instituto Hondureño de Seguridad Social';
          const usuario = this.authService.usuario();
          const nombreUsuario = usuario ? `${usuario.nombre} ${usuario.apellido}` : 'Sistema';
          const fechaExport = new Date().toLocaleString('es-HN', { hour12: false });
          const fechaCoincidencia = this.formatearFechaSimple(item.fechaEncontro);

          // Columnas a exportar
          const headers = [
            'ID Reporte',
            'Identidad/DNI',
            'Nombre',
            'Numero Empleado',
            'Tipo Persona',
            'Lista de Coincidencia',
            'Calificación',
            'Observación de Lista',
            'Nacionalidad',
            'Fecha Coincidencia'
          ];

          // Construcción de la matriz AOA (Array of Arrays)
          const excelData = [
            ['REPORTE DIARIO DE COINCIDENCIAS - COINCIDENCIAS EMPLEADO'],
            ['Institución:', institucion],
            ['Fecha de Coincidencias:', fechaCoincidencia],
            ['Fecha de Exportación:', fechaExport],
            ['Exportado por:', nombreUsuario],
            [], // Fila vacía de separación
            headers // Encabezados de la tabla
          ];

          // Agregar registros formateados
          registros.forEach(r => {
            excelData.push([
              r.reporteCoincidenciaId ? r.reporteCoincidenciaId.toString() : '',
              r.dni || '',
              r.nombre || '',
              r.numeroPatrono || '',
              r.tipoPersona || '',
              r.listaCoincidencia || '',
              r.tipoCalificacion || '',
              r.observacionLista || '',
              r.nacionalidad || '',
              this.formatearFechaCompleta(r.fechaEncontro)
            ]);
          });

          // Crear hoja de Excel desde AOA
          const ws = XLSX.utils.aoa_to_sheet(excelData);
          
          // Auto-ajustar ancho de columnas considerando solo la tabla (fila 7 en adelante, índice 6)
          const colWidths: any[] = [];
          headers.forEach((h, colIdx) => {
            let maxLen = h.length;
            for (let rowIdx = 6; rowIdx < excelData.length; rowIdx++) {
              const val = excelData[rowIdx][colIdx];
              const len = val ? val.toString().length : 0;
              if (len > maxLen) {
                maxLen = len;
              }
            }
            colWidths.push({ wch: Math.min(Math.max(maxLen + 2, 10), 55) });
          });
          ws['!cols'] = colWidths;

          const wb = XLSX.utils.book_new();
          XLSX.utils.book_append_sheet(wb, ws, 'Coincidencias');

          const fileName = `Coincidencias_Empleado_${fechaCoincidencia.replace(/\//g, '-')}_Export.xlsx`;
          this.listasService.registrarAuditoriaExportacion(
            'DNP_IHSS.REPORTE_COINCIDENCIAS',
            f,
            'ExportacionCoincidenciasEmpleado',
            {
              accion: 'EXPORTACION_EXCEL',
              fechaCoincidencia,
              cantidadRegistros: registros.length,
              archivo: fileName
            }
          ).subscribe({
            next: () => {
              this.notification.closeLoading();
                void this.reportPreview.openExcel(
                  wb,
                  fileName,
                  'Vista previa del reporte de coincidencias de empleados',
                  'Revise los registros de la fecha seleccionada antes de descargar el archivo.'
                );
            },
            error: err => {
              console.error('No se pudo registrar auditoría de exportación:', resumenErrorTecnico(err));
              this.notification.closeLoading();
              void this.notification.notify({ title: 'Auditoría requerida', message: 'No se pudo registrar la auditoría de exportación. La exportación fue cancelada.', icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
            }
          });
        },
        error: (err) => {
          console.error('Error al exportar:', resumenErrorTecnico(err));
          this.notification.closeLoading();
          void this.notification.notify({ title: 'No se pudieron exportar las coincidencias', message: mensajeErrorHttpUsuario(err, 'No se pudieron exportar las coincidencias a Excel. Revise los filtros e inténtelo nuevamente.'), icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
        }
      });
  }

  calificar(r: CoincidenciaEmpleadoDetalle, tipoCalificacionId: number) {
    const desc = tipoCalificacionId === 1 ? 'Positivo' : 'Falso Positivo';
    void this.confirmation.confirm({
      title: '¿Está seguro?',
      message: `Desea calificar este registro con ID ${r.reporteCoincidenciaId} como "${desc}"?`,
      icon: 'warning',
      confirmLabel: 'Sí, calificar',
      cancelLabel: 'Cancelar',
      confirmIcon: 'confirm',
      confirmVariant: 'primary'
    }).then(confirmed => {
      if (!confirmed) return;
      void this.notification.showLoading('Guardando calificación', 'Espere mientras se registra la calificación...');
      this.listasService.calificarCoincidenciaEmpleado(r.reporteCoincidenciaId, tipoCalificacionId).subscribe({
            next: () => {
              // Actualizar localmente el tipoCalificacion
              r.tipoCalificacion = desc;
              // También actualizar la lista de resumen general en background
              this.cargarResumen();
              
              this.notification.closeLoading();
              void this.notification.notify({ title: 'Registro calificado', message: `El registro ha sido calificado como ${desc}.`, icon: 'success', confirmIcon: 'confirm', confirmVariant: 'success' });
            },
            error: (err) => {
              console.error('Error al calificar:', resumenErrorTecnico(err));
              this.notification.closeLoading();
              void this.notification.notify({ title: 'No se pudo guardar la calificación', message: mensajeErrorHttpUsuario(err, 'No se pudo guardar la calificación de esta coincidencia. Compruebe que el registro siga disponible e inténtelo nuevamente.'), icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
            }
          });
    });
  }

  /**
   * Extrae los tokens significativos del nombre (palabras de más de 2 chars),
   * replicando la misma lógica que RebuildWhereClause en el backend C#.
   */
  private extraerTokens(nombre: string): string[] {
    return nombre
      .trim()
      .split(/\s+/)
      .filter(t => t.length > 2)
      .map(t => t.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')); // escapar regex
  }

  /**
   * Resalta en el HTML del detalle los tokens que coincidieron con el nombre buscado.
   * Solo resalta dentro de nodos de texto (evita romper etiquetas HTML como <br>, <b>).
   */
  private resaltarCoincidencias(html: string, tokens: string[]): string {
    if (!tokens.length || !html) return html;

    // Dividimos por etiquetas HTML para no alterar la estructura
    const partes = html.split(/(<[^>]+>)/g);
    return partes.map(parte => {
      if (parte.startsWith('<')) return parte; // es una etiqueta HTML, no tocar
      // Aplicar resaltado para cada token (case-insensitive)
      let resultado = parte;
      tokens.forEach(token => {
        const regex = new RegExp(`(${token})`, 'gi');
        resultado = resultado.replace(
          regex,
          '<mark style="background:linear-gradient(120deg,#fde68a,#fbbf24);color:#1e1e1e;border-radius:3px;padding:0 3px;font-weight:700;box-shadow:0 1px 3px rgba(251,191,36,.4)">$1</mark>'
        );
      });
      return resultado;
    }).join('');
  }

  mostrarDetalleRegistro(r: CoincidenciaEmpleadoDetalle) {
    void this.notification.showLoading('Obteniendo detalles', 'Cargando la información de la coincidencia. Espere un momento.');
    this.listasService.getResumenMatchListaEmpleado(r.dataId, r.nombre).subscribe({
        next: (detalleHtml) => {
          this.notification.closeLoading();
          // Extraer tokens del nombre del empleado (misma lógica que el backend).
          const tokens = this.extraerTokens(r.nombre || '');

          // Resaltar las coincidencias en el detalle
          const detalleResaltado = this.resaltarCoincidencias(
            detalleHtml || 'No se encontró detalle adicional en la lista de origen.',
            tokens
          );

          // Construir badge con tokens encontrados
          const tokensBadges = tokens.map(t =>
            `<span style="display:inline-block;background:#dbeafe;color:#1e40af;border:1px solid #bfdbfe;border-radius:12px;padding:1px 8px;font-size:10px;font-weight:600;margin:1px">${t}</span>`
          ).join(' ');

          const htmlContent = `
            <style>
              .det-grid { display:grid; grid-template-columns:1fr 1fr; gap:6px; margin-bottom:10px; }
              .det-field { text-align:left; font-size:11px; }
              .det-field strong { color:#374151; }
              .det-tokens { display:flex; flex-wrap:wrap; gap:3px; margin:6px 0 10px; align-items:center; }
              .det-tokens-label { font-size:10px; color:#6b7280; margin-right:4px; }
              .det-tokens-label svg { width:12px !important; height:12px !important; vertical-align:-2px; }
              .det-resumen { max-height:220px; overflow-y:auto; text-align:left; font-size:11px;
                             line-height:1.7; background:#f9fafb; border:1px solid #e5e7eb;
                             border-radius:10px; padding:10px 12px; }
              .det-footer { font-size:10px; color:#9ca3af; text-align:right; margin-top:8px; }
              .det-nombre { font-size:13px; font-weight:700; color:#111827; text-align:left; margin:6px 0; }
            </style>
            <div>
              <div class="det-grid">
                <div class="det-field"><strong>ID Reporte:</strong> ${r.reporteCoincidenciaId}</div>
                <div class="det-field"><strong>DNI / Identidad:</strong> ${r.dni || '—'}</div>
                <div class="det-field"><strong>Nro. Empleado:</strong> ${r.numeroPatrono || '---'}</div>
                <div class="det-field"><strong>Nacionalidad:</strong> ${r.nacionalidad || '—'}</div>
                <div class="det-field"><strong>Tipo Persona:</strong> ${r.tipoPersona || '—'}</div>
                <div class="det-field"><strong>Calificación:</strong> ${r.tipoCalificacion || 'Sin calificar'}</div>
              </div>
              <div class="det-nombre">${r.nombre || '—'}</div>
              <div class="det-tokens">
                <span class="det-tokens-label">${renderActionIconSvg('search')} Términos buscados:</span>
                ${tokensBadges || '<span style="font-size:10px;color:#9ca3af">—</span>'}
              </div>
              <p style="text-align:left;font-size:11px;font-weight:600;color:#374151;border-bottom:1px solid #e5e7eb;padding-bottom:4px;margin-bottom:6px">
                Detalle en lista de origen:
              </p>
              <div class="det-resumen">
                ${detalleResaltado}
              </div>
              <div class="det-footer">Fecha Coincidencia: ${this.formatearFechaCompleta(r.fechaEncontro)}</div>
            </div>
          `;

          void this.notification.showHtml({
            title: 'Detalle de coincidencia',
            html: htmlContent,
            confirmLabel: 'Cerrar',
            size: 'lg'
          });
        },
        error: (err) => {
          console.error('Error al obtener detalle dinámico:', resumenErrorTecnico(err));
          this.notification.closeLoading();
          void this.notification.notify({ title: 'No se pudo consultar el detalle', message: mensajeErrorHttpUsuario(err, 'No se pudo cargar el detalle de esta coincidencia. Inténtelo nuevamente.'), icon: 'error', confirmIcon: 'cancel', confirmVariant: 'danger' });
        }
      });
  }
}
