import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DomSanitizer } from '@angular/platform-browser';
import { of, throwError } from 'rxjs';
import { ConfiguracionService } from '../../../../../core/configuration/configuracion.service';
import { ListasService } from '../../data-access/listas.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MonitoreoListasComponent } from './monitoreo-listas.component';

describe('MonitoreoListasComponent', () => {
  let fixture: ComponentFixture<MonitoreoListasComponent>;
  let component: MonitoreoListasComponent;
  let service: Record<string, ReturnType<typeof vi.fn>>;
  let confirmation: { confirm: ReturnType<typeof vi.fn>; confirmWithInput: ReturnType<typeof vi.fn> };
  let notification: {
    notify: ReturnType<typeof vi.fn>;
    showLoading: ReturnType<typeof vi.fn>;
    closeLoading: ReturnType<typeof vi.fn>;
  };
  let createObjectUrl: ReturnType<typeof vi.fn>;
  let revokeObjectUrl: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    service = {
      getJuridicas: vi.fn(() => of([])),
      getNaturales: vi.fn(() => of([])),
      getEmpleados: vi.fn(() => of([])),
      getJuridicasPaginadas: vi.fn(() => of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRegistros: 0, pendientes: 0, conMotivo: 0, manuales: 0, cerradosPasivos: 0 } })),
      getJuridicasParaExportar: vi.fn(() => of([])),
      getNaturalesPaginadas: vi.fn(() => of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRegistros: 0, pendientes: 0, conMotivo: 0, manuales: 0, cerradosPasivos: 0 } })),
      getNaturalesParaExportar: vi.fn(() => of([])),
      getEmpleadosPaginadas: vi.fn(() => of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRegistros: 0, pendientes: 0, conMotivo: 0, manuales: 0, cerradosPasivos: 0 } })),
      getEmpleadosParaExportar: vi.fn(() => of([])),
      getTiposDocumento: vi.fn(() => of([])),
      getTiposListasCautela: vi.fn(() => of([])),
      getPoliticaEvidencias: vi.fn(() => of({
        maximoMb: 10,
        maximoBytes: 10 * 1024 * 1024,
        extensionesPermitidas: [],
        tiposPermitidosTexto: 'Archivos permitidos'
      })),
      getSeguimientos: vi.fn(() => of([])),
      registrarPositivo: vi.fn(() => of({ mensaje: 'Registrado' })),
      registrarSeguimiento: vi.fn(() => of({ mensaje: 'Seguimiento registrado' })),
      actualizarSeguimiento: vi.fn(() => of({ mensaje: 'Seguimiento actualizado' })),
      eliminarEvidencia: vi.fn(() => of({ mensaje: 'Evidencia eliminada' })),
      eliminarSeguimiento: vi.fn(() => of({ mensaje: 'Seguimiento eliminado' })),
      descargarEvidenciaBlob: vi.fn(() => of(new Blob())),
      getPositivoPorDocumento: vi.fn(() => of(null)),
      getDetalleNatural: vi.fn(() => of([])),
      getDetalleEmpleado: vi.fn(() => of([])),
      registrarAuditoriaImpresion: vi.fn(() => of({ success: true })),
      registrarAuditoriaExportacion: vi.fn(() => of({ success: true }))
    };
    confirmation = { confirm: vi.fn().mockResolvedValue(true), confirmWithInput: vi.fn().mockResolvedValue(null) };
    notification = {
      notify: vi.fn().mockResolvedValue(undefined),
      showLoading: vi.fn().mockResolvedValue(undefined),
      closeLoading: vi.fn()
    };
    createObjectUrl = vi.fn(() => 'blob:evidencia-prueba');
    revokeObjectUrl = vi.fn();
    Object.defineProperty(URL, 'createObjectURL', { configurable: true, value: createObjectUrl });
    Object.defineProperty(URL, 'revokeObjectURL', { configurable: true, value: revokeObjectUrl });

    await TestBed.configureTestingModule({
      imports: [MonitoreoListasComponent],
      providers: [
        { provide: ListasService, useValue: service },
        { provide: InstitutionalConfirmationService, useValue: confirmation },
        { provide: InstitutionalNotificationService, useValue: notification },
        { provide: ConfiguracionService, useValue: { configSistema: vi.fn(() => null) } },
        { provide: DomSanitizer, useValue: { bypassSecurityTrustResourceUrl: vi.fn(value => value) } }
      ]
    })
      .overrideComponent(MonitoreoListasComponent, { set: { template: '' } })
      .compileComponents();

    fixture = TestBed.createComponent(MonitoreoListasComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    fixture.destroy();
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  it('carga las coincidencias juridicas y finaliza el indicador', () => {
    const juridicas = [{ numeroPatrono: 'P-01', nombre: 'Empresa Uno' }];
    service['getJuridicasPaginadas'].mockReturnValue(of({ items: juridicas, pagina: 1, tamanoPagina: 10, totalRegistros: juridicas.length, totalPaginas: 1, totales: { totalRegistros: juridicas.length, pendientes: 0, conMotivo: 0, manuales: 0, cerradosPasivos: 0 } }));

    component.cargarDatos();

    expect(service['getJuridicasPaginadas']).toHaveBeenCalledOnce();
    expect(component.juridicasRaw()).toEqual(juridicas);
    expect(component.cargando()).toBe(false);
  });

  it('cambia a personas naturales, limpia la busqueda y recarga el servicio correcto', () => {
    const naturales = [{ numeroIdentificacion: '0801', nombre: 'Ana' }];
    service['getNaturalesPaginadas'].mockReturnValue(of({ items: naturales, pagina: 1, tamanoPagina: 10, totalRegistros: naturales.length, totalPaginas: 1, totales: { totalRegistros: naturales.length, pendientes: 0, conMotivo: 0, manuales: 0, cerradosPasivos: 0 } }));
    component.busqueda.set('anterior');
    component.paginaActual.set(4);

    component.cambiarTipo('natural');

    expect(component.tipoActivo()).toBe('natural');
    expect(component.busqueda()).toBe('');
    expect(component.paginaActual()).toBe(1);
    expect(service['getNaturalesPaginadas']).toHaveBeenCalledOnce();
    expect(component.naturalesRaw()).toEqual(naturales);
  });

  it('no repite la misma consulta al volver a la categoría con el mismo contexto', () => {
    const naturales = [{ numeroIdentificacion: '0801', nombre: 'Ana' }];
    service['getNaturalesPaginadas'].mockReturnValue(of({ items: naturales, pagina: 1, tamanoPagina: 10, totalRegistros: naturales.length, totalPaginas: 1, totales: { totalRegistros: naturales.length, pendientes: 0, conMotivo: 0, manuales: 0, cerradosPasivos: 0 } }));

    component.cambiarTipo('natural');
    component.busqueda.set('ana');
    component.cambiarTipo('natural');

    expect(service['getNaturalesPaginadas']).toHaveBeenCalledOnce();
    expect(component.naturalesRaw()).toEqual(naturales);
    expect(component.busqueda()).toBe('');
    expect(component.cargando()).toBe(false);
  });

  it('permite una recarga explícita después de una mutación', () => {
    component.cargarDatos();
    component.cargarDatos({ force: true, mostrarLoader: false });

    expect(service['getJuridicasPaginadas']).toHaveBeenCalledTimes(2);
    expect(component.cargando()).toBe(false);
  });

  it('M1: permite consultar por separado marcadores sin identificación y conserva el filtro en exportación', () => {
    component.cambiarTipo('natural');
    component.cambiarCategoriaIdentidad('sin_identificacion');

    expect(component.categoriaIdentidad()).toBe('sin_identificacion');
    expect(service['getNaturalesPaginadas']).toHaveBeenLastCalledWith(
      expect.objectContaining({ categoriaIdentidad: 'sin_identificacion' })
    );
    expect(component.obtenerConsultaMonitoreoActual().categoriaIdentidad).toBe('sin_identificacion');

    component.limpiarFiltrosPrincipales();
    expect(component.categoriaIdentidad()).toBe('identificadas');
  });

  it('M1: filtra empleados por planilla sin alterar el período de la coincidencia', () => {
    component.cambiarTipo('empleado');
    component.cambiarPeriodoPlanilla('2026-07');
    expect(component.periodoPlanilla()).toBe('2026-07');
    expect(service['getEmpleadosPaginadas']).toHaveBeenLastCalledWith(
      expect.objectContaining({ periodoPlanilla: '2026-07-01' })
    );
    expect(component.obtenerConsultaMonitoreoActual().periodoPlanilla).toBe('2026-07-01');

    component.cambiarPeriodoPlanilla('2026-99');
    expect(component.periodoPlanilla()).toBe('2026-07');
  });

  it('M1: rango historico inclusivo aplica a listado y exportacion sin multiplicar coincidencias', () => {
    component.cambiarTipo('empleado');
    component.cambiarRangoPlanilla('desde', '2026-01');
    component.cambiarRangoPlanilla('hasta', '2026-07');
    expect(component.rangoPlanillaInvalido()).toBe(false);
    expect(component.periodoPlanilla()).toBe('');
    expect(service['getEmpleadosPaginadas']).toHaveBeenLastCalledWith(
      expect.objectContaining({ periodoPlanilla: null, periodoPlanillaDesde: '2026-01-01', periodoPlanillaHasta: '2026-07-01' })
    );
    expect(component.obtenerConsultaMonitoreoActual()).toEqual(
      expect.objectContaining({ periodoPlanillaDesde: '2026-01-01', periodoPlanillaHasta: '2026-07-01' })
    );
    component.cambiarPeriodoPlanilla('2026-03');
    expect(component.periodoPlanillaDesde()).toBe('');
    expect(component.periodoPlanillaHasta()).toBe('');
    expect(component.obtenerConsultaMonitoreoActual().periodoPlanilla).toBe('2026-03-01');
  });

  it('M1: rango invertido no envia consulta ni devuelve lista vacia falsa', () => {
    component.cambiarTipo('empleado');
    component.cambiarRangoPlanilla('desde', '2026-09');
    const consultas = service['getEmpleadosPaginadas'].mock.calls.length;
    component.cambiarRangoPlanilla('hasta', '2026-07');
    expect(component.rangoPlanillaInvalido()).toBe(true);
    expect(component.errorMonitoreo()).toContain('mes inicial');
    expect(service['getEmpleadosPaginadas']).toHaveBeenCalledTimes(consultas);
    component.cambiarRangoPlanilla('hasta', '2026-10');
    expect(component.rangoPlanillaInvalido()).toBe(false);
    expect(component.errorMonitoreo()).toBeNull();
    expect(service['getEmpleadosPaginadas']).toHaveBeenLastCalledWith(
      expect.objectContaining({ periodoPlanillaDesde: '2026-09-01', periodoPlanillaHasta: '2026-10-01' })
    );
  });

  it('M1: la ficha manual conserva la referencia real de origen incluso con N/A(3)', () => {
    component.tipoActivo.set('natural');
    const fila = {
      numeroIdentificacion: 'N/A(3)',
      nombre: 'Registro fuente',
      idRegistroFuente: 72,
      tipoFuente: 'MANUAL_CUMPLIMIENTO',
      esManual: true
    } as never;
    service['getDetalleNatural'].mockReturnValue(of([
      { numeroIdentificacion: 'N/A(3)', nombresPersona: 'Registro fuente' }
    ]));

    component.abrirDetalle(fila);
    expect(service['getDetalleNatural']).toHaveBeenCalledWith(
      'N/A(3)', 'local', 72, 'MANUAL_CUMPLIMIENTO'
    );
    expect(component.modalDetalleAbierto()).toBe(true);
    expect(component.detallesNatural()).toHaveLength(1);
  });

  it('conserva resultados de empleados y expone el error cuando el servicio falla', () => {
    component.tipoActivo.set('empleado');
    component.empleadosRaw.set([{ identidad: '01' }] as never);
    service['getEmpleadosPaginadas'].mockReturnValue(throwError(() => new Error('API no disponible')));

    component.cargarDatos();

    expect(component.empleadosRaw()).toEqual([{ identidad: '01' }]);
    expect(component.errorMonitoreo()).toContain('No se pudieron cargar');
    expect(component.cargando()).toBe(false);
  });

  it('consulta seguimientos con el rango seleccionado y actualiza el historial', () => {
    const seguimientos = [{ detalleListaId: 12, motivoIngreso: 'Revision' }];
    component.filtroSeguimientoDesde.set('2026-07-01');
    component.filtroSeguimientoHasta.set('2026-07-15');
    service['getSeguimientos'].mockReturnValue(of(seguimientos));

    component.cargarSeguimientos('0801');

    expect(service['getSeguimientos']).toHaveBeenCalledWith('0801', '2026-07-01', '2026-07-15');
    expect(component.listaSeguimientos()).toEqual(seguimientos);
    expect(component.cargandoSeguimiento()).toBe(false);
  });

  it('conserva el historial y expone el error si falla la consulta de seguimientos', () => {
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    component.listaSeguimientos.set([{ detalleListaId: 12 }] as never);
    service['getSeguimientos'].mockReturnValue(throwError(() => new Error('Fallo controlado')));

    component.cargarSeguimientos('0801');

    expect(component.listaSeguimientos()).toEqual([{ detalleListaId: 12 }]);
    expect(component.seguimientoError()).toContain('No se pudo cargar');
    expect(component.cargandoSeguimiento()).toBe(false);
    expect(consoleError).toHaveBeenCalled();
    consoleError.mockRestore();
  });

  it('inicializa datos, catalogos y conserva extensiones seguras por defecto', () => {
    const tiposDocumento = [{ tipoDocumentoId: 1, descripcion: 'Identidad' }];
    const tiposLista = [{ tipoListaCautelaId: 2, descripcion: 'PEP' }];
    service['getTiposDocumento'].mockReturnValue(of(tiposDocumento));
    service['getTiposListasCautela'].mockReturnValue(of(tiposLista));

    component.ngOnInit();

    expect(service['getJuridicasPaginadas']).toHaveBeenCalledOnce();
    expect(component.listaTiposDocumento()).toEqual(tiposDocumento);
    expect(component.listaTiposListasCautela()).toEqual(tiposLista);
    expect(component.politicaEvidencias().extensionesPermitidas).toContain('.pdf');
  });

  it('bloquea un registro manual incompleto antes de invocar el servicio', async () => {
    component.agregarPositivoManual();
    component.formManualNombre.set('Persona Manual');

    component.guardarMotivo();

    await vi.waitFor(() => expect(notification.notify).toHaveBeenCalled());
    expect(service['registrarPositivo']).not.toHaveBeenCalled();
    expect(component.guardandoMotivo()).toBe(false);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({ title: 'Campos requeridos', icon: 'warning' }));
  });

  it('registra un positivo manual valido y refresca la lista', async () => {
    component.agregarPositivoManual();
    component.formManualNombre.set('Persona Manual');
    component.formManualNoDocumento.set('0801199900010');
    component.formManualTipoPositivoId.set(2);
    component.formTipoDocId.set(1);
    component.formTipoListaCautelaId.set(3);
    component.formMotivo.set('Revision de cumplimiento');

    component.guardarMotivo();

    await vi.waitFor(() => expect(service['registrarPositivo']).toHaveBeenCalledOnce());
    expect(service['registrarPositivo']).toHaveBeenCalledWith({
      tipoDocumentoId: 1,
      tipoPositivoId: 2,
      noDocumento: '0801199900010',
      nombreCompleto: 'Persona Manual',
      motivoIngreso: 'Revision de cumplimiento',
      tipoListaCautelaId: 3,
      origenRegistro: 'MANUAL_CUMPLIMIENTO'
    });
    expect(component.guardandoMotivo()).toBe(false);
    expect(component.modalMotivoAbierto()).toBe(false);
    expect(service['getJuridicasPaginadas']).toHaveBeenCalled();
  });

  it('registra un seguimiento nuevo y recarga su historial', async () => {
    component.entidadSeleccionada.set({ noDocumento: '0801', nombreCompleto: 'Ana', tipoPositivoId: 2 });
    component.formComentarioSeguimiento.set('Seguimiento mensual');
    const evidencia = new File(['contenido'], 'soporte.pdf', { type: 'application/pdf' });
    component.archivosSeleccionados.set([evidencia]);

    component.guardarSeguimiento();

    await vi.waitFor(() => expect(service['registrarSeguimiento']).toHaveBeenCalledOnce());
    expect(service['registrarSeguimiento']).toHaveBeenCalledWith('0801', 'Seguimiento mensual', [evidencia], 2, undefined);
    expect(service['getSeguimientos']).toHaveBeenCalledWith('0801', '', '', 2, undefined);
    expect(component.guardandoSeguimiento()).toBe(false);
    expect(component.modoEdicion()).toBe(false);
  });

  it('recupera el indicador y conserva la edicion cuando falla una actualizacion', async () => {
    service['actualizarSeguimiento'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Actualizacion rechazada' } })));
    component.entidadSeleccionada.set({ noDocumento: '0801', nombreCompleto: 'Ana', tipoPositivoId: 2 });
    component.formComentarioSeguimiento.set('Nota corregida');
    component.modoEdicion.set(true);
    component.seguimientoEditandoId.set(44);

    component.guardarSeguimiento();

    await vi.waitFor(() => expect(service['actualizarSeguimiento']).toHaveBeenCalledOnce());
    expect(service['actualizarSeguimiento']).toHaveBeenCalledWith(44, 'Nota corregida', []);
    expect(component.guardandoSeguimiento()).toBe(false);
    expect(component.modoEdicion()).toBe(true);
    expect(notification.notify).toHaveBeenLastCalledWith(expect.objectContaining({
      title: 'No se pudo guardar el seguimiento', message: 'Actualizacion rechazada', icon: 'error'
    }));
  });

  it('entrega la política de evidencias del backend al uploader compartido', () => {
    component.politicaEvidencias.set({
      maximoMb: 0.000005,
      maximoBytes: 5,
      extensionesPermitidas: ['.pdf'],
      tiposPermitidosTexto: 'PDF'
    });
    expect(component.politicaCargaArchivos).toEqual({
      allowedExtensions: ['.pdf'],
      allowedTypesText: 'PDF',
      maxFileSizeBytes: 5
    });
  });

  it('conserva la selección emitida por el uploader sin duplicar validación de archivos', () => {
    const selected = [new File(['12'], 'nota.pdf', { type: 'application/pdf' })];
    component.onSeguimientoFilesSelected(selected);
    component.onManualSeguimientoFilesSelected(selected);
    expect(component.archivosSeleccionados()).toEqual(selected);
    expect(component.archivosSeguimiento()).toEqual(selected);
    expect(notification.notify).not.toHaveBeenCalled();
  });

  it('cancela la eliminacion de evidencia sin invocar el servicio', async () => {
    confirmation.confirmWithInput.mockResolvedValueOnce(null);

    component.eliminarEvidenciaExistente({ evidenciaId: 8, nombreArchivo: 'soporte.pdf' } as never);

    await vi.waitFor(() => expect(confirmation.confirmWithInput).toHaveBeenCalledOnce());
    expect(service['eliminarEvidencia']).not.toHaveBeenCalled();
  });

  it('elimina logicamente una evidencia y la retira de las colecciones locales', async () => {
    const eliminada = { evidenciaId: 8, nombreArchivo: 'duplicada.pdf' };
    const conservada = { evidenciaId: 9, nombreArchivo: 'vigente.pdf' };
    component.evidenciasExistentes.set([eliminada, conservada] as never);
    component.listaSeguimientos.set([{
      detalleListaId: 4, motivoIngreso: 'Revision', evidencias: [eliminada, conservada]
    }] as never);
    confirmation.confirmWithInput.mockResolvedValueOnce('Archivo duplicado');

    component.eliminarEvidenciaExistente(eliminada as never);

    await vi.waitFor(() => expect(service['eliminarEvidencia']).toHaveBeenCalledOnce());
    expect(service['eliminarEvidencia']).toHaveBeenCalledWith(8, 'Archivo duplicado');
    expect(confirmation.confirmWithInput).toHaveBeenCalledWith(expect.objectContaining({
      confirmIcon: 'delete',
      confirmVariant: 'danger',
      inputLabel: 'Motivo de eliminación',
      inputMaxLength: 1000
    }));
    expect(component.evidenciasExistentes()).toEqual([conservada]);
    expect(component.listaSeguimientos()[0].evidencias).toEqual([conservada]);
    expect(notification.notify).toHaveBeenLastCalledWith(expect.objectContaining({ title: 'Evidencia eliminada', icon: 'success' }));
  });

  it('elimina un seguimiento, cancela su edicion y refresca el historial', async () => {
    const seguimiento = { detalleListaId: 44, motivoIngreso: 'Nota anterior' };
    component.entidadSeleccionada.set({ noDocumento: '0801', nombreCompleto: 'Ana', tipoPositivoId: 2 });
    component.modoEdicion.set(true);
    component.seguimientoEditandoId.set(44);
    confirmation.confirmWithInput.mockResolvedValueOnce('Registro sustituido');

    component.eliminarSeguimiento(seguimiento as never);

    await vi.waitFor(() => expect(service['eliminarSeguimiento']).toHaveBeenCalledOnce());
    expect(service['eliminarSeguimiento']).toHaveBeenCalledWith(44, 'Registro sustituido');
    expect(component.modoEdicion()).toBe(false);
    expect(component.seguimientoEditandoId()).toBeNull();
    expect(service['getSeguimientos']).toHaveBeenCalledWith('0801', '', '', 2, undefined);
  });

  it('conserva el seguimiento si la eliminacion logica es rechazada', async () => {
    service['eliminarSeguimiento'].mockReturnValue(throwError(() => ({ error: { mensaje: 'Seguimiento protegido' } })));
    const seguimiento = { detalleListaId: 55, motivoIngreso: 'Nota protegida' };
    component.modoEdicion.set(true);
    component.seguimientoEditandoId.set(55);
    confirmation.confirmWithInput.mockResolvedValueOnce('Depuracion');

    component.eliminarSeguimiento(seguimiento as never);

    await vi.waitFor(() => expect(service['eliminarSeguimiento']).toHaveBeenCalledOnce());
    expect(component.modoEdicion()).toBe(true);
    expect(component.seguimientoEditandoId()).toBe(55);
    expect(notification.notify).toHaveBeenLastCalledWith(expect.objectContaining({
      title: 'No se pudo eliminar el seguimiento', message: 'Seguimiento protegido', icon: 'error'
    }));
  });

  it('abre una evidencia PDF usando una URL temporal simulada', async () => {
    const archivo = new Blob(['pdf'], { type: 'application/pdf' });
    const abrir = vi.spyOn(window, 'open').mockImplementation(() => null);
    service['descargarEvidenciaBlob'].mockReturnValue(of(archivo));

    component.descargarEvidencia({
      evidenciaId: 71, nombreArchivo: 'evidencia.pdf', tipoMime: 'application/pdf'
    } as never);

    await vi.waitFor(() => expect(service['descargarEvidenciaBlob']).toHaveBeenCalledOnce());
    expect(service['descargarEvidenciaBlob']).toHaveBeenCalledWith(71);
    expect(createObjectUrl).toHaveBeenCalledWith(archivo);
    expect(abrir).toHaveBeenCalledWith('blob:evidencia-prueba', '_blank');
    expect(notification.closeLoading).toHaveBeenCalled();
  });

  it('descarga una evidencia no visualizable mediante un enlace temporal', async () => {
    const archivo = new Blob(['doc'], { type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document' });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    const abrir = vi.spyOn(window, 'open').mockImplementation(() => null);
    service['descargarEvidenciaBlob'].mockReturnValue(of(archivo));

    component.descargarEvidencia({
      evidenciaId: 72, nombreArchivo: 'informe.docx', tipoMime: archivo.type
    } as never);

    await vi.waitFor(() => expect(click).toHaveBeenCalledOnce());
    expect(createObjectUrl).toHaveBeenCalledWith(archivo);
    expect(abrir).not.toHaveBeenCalled();
    expect(notification.closeLoading).toHaveBeenCalled();
  });

  it('muestra un error controlado cuando no puede descargar la evidencia', async () => {
    service['descargarEvidenciaBlob'].mockReturnValue(throwError(() => new Error('Descarga no disponible')));

    component.descargarEvidencia({
      evidenciaId: 73, nombreArchivo: 'fallida.pdf', tipoMime: 'application/pdf'
    } as never);

    await vi.waitFor(() => expect(service['descargarEvidenciaBlob']).toHaveBeenCalledOnce());
    expect(createObjectUrl).not.toHaveBeenCalled();
    expect(notification.closeLoading).toHaveBeenCalled();
    expect(notification.notify).toHaveBeenLastCalledWith(expect.objectContaining({
      title: 'No se pudo cargar la evidencia', message: 'No se pudo cargar el archivo de evidencia.', icon: 'error'
    }));
  });

  it('permite exportar un reporte vacío cuando la consulta terminó correctamente', () => {
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    component.juridicasRaw.set([]);

    component.exportarListaPrincipal();

    expect(service['registrarAuditoriaExportacion']).toHaveBeenCalledOnce();
  });

  it('audita y abre la vista previa de la lista principal juridica con los datos filtrados', async () => {
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    component.juridicasRaw.set([{
      numeroPatrono: 'P-100', rtn: '08019000123456', nombre: 'Empresa Segura',
      listaCoincidencia: 'Lista Uno', esProveedorIhss: 'Si', fechaEncontro: '2026-07-10'
    }] as never);
    service['getJuridicasParaExportar'].mockReturnValue(of(component.juridicasRaw()));

    component.exportarListaPrincipal();

    expect(service['registrarAuditoriaExportacion']).toHaveBeenCalledWith(
      'RL_LISTA_POSITIVOS',
      'juridica',
      'ExportacionMonitoreoListas',
      expect.objectContaining({ tipo: 'juridica', cantidadRegistros: 1 })
    );
    await vi.waitFor(() => expect((component as any).reportPreview.state()).not.toBeNull());
    expect((component as any).reportPreview.state().kind).toBe('excel');
    expect(click).not.toHaveBeenCalled();
  });

  it('cancela la exportacion principal si no puede registrar la auditoria', async () => {
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    service['registrarAuditoriaExportacion'].mockReturnValue(throwError(() => new Error('Auditoria fuera de linea')));
    component.juridicasRaw.set([{
      numeroPatrono: 'P-101', rtn: '08019000123457', nombre: 'Empresa Dos', listaCoincidencia: 'Lista Uno'
    }] as never);
    service['getJuridicasParaExportar'].mockReturnValue(of(component.juridicasRaw()));

    component.exportarListaPrincipal();

    await vi.waitFor(() => expect(notification.notify).toHaveBeenCalled());
    expect(click).not.toHaveBeenCalled();
    expect(component.cargando()).toBe(false);
    expect(notification.notify).toHaveBeenLastCalledWith(expect.objectContaining({ title: 'Auditoría requerida', icon: 'error' }));
    expect(consoleError).toHaveBeenCalled();
  });

  it('genera la vista previa de una ficha de patrono solamente despues de auditarla', async () => {
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    service['getPositivoPorDocumento'].mockReturnValue(of({
      motivoIngreso: 'Coincidencia validada', origenRegistro: 'DNP_LISTAS'
    }));
    service['getSeguimientos'].mockReturnValue(of([{
      detalleListaId: 1, motivoIngreso: 'Revision mensual', fechaCreacion: '2026-07-10', evidencias: []
    }]));
    const patrono = {
      numeroPatrono: 'P-200', rtn: '08019000123458', nombre: 'Patrono Auditado',
      listaCoincidencia: 'Lista Dos', tieneMotivo: true
    } as never;

    component.exportarFichaExcelPatrono(patrono);

    expect(service['registrarAuditoriaExportacion']).toHaveBeenCalledWith(
      'RL_LISTA_POSITIVOS',
      'P-200',
      'ExportacionFichaPerfil',
      expect.objectContaining({ tipo: 'juridica', cantidadSeguimientos: 1 })
    );
    await vi.waitFor(() => expect((component as any).reportPreview.state()).not.toBeNull());
    expect((component as any).reportPreview.state().fileName).toBe('Ficha_Patrono_P-200.xlsx');
    expect(click).not.toHaveBeenCalled();
    expect(component.cargando()).toBe(false);
  });

  it('genera el reporte de una persona con marcador N/A(3) usando la fila disponible', () => {
    const generarPdf = vi.spyOn(component, 'generarPdfNatural').mockImplementation(() => undefined);
    const natural = {
      numeroIdentificacion: 'N/A(3)',
      nombre: 'Persona sin identificación',
      listaCoincidencia: 'PEPS',
      totalRepetidos: 3,
      tieneMotivo: false,
      estadoIdentidad: 'AMBIGUOUS',
      estadoAsociacion: 'AMBIGUOUS'
    } as never;

    component.imprimirReporteNatural(natural);

    expect(generarPdf).toHaveBeenCalledWith(
      natural,
      [],
      null,
      [],
      expect.objectContaining({ texto: expect.any(String) })
    );
    expect(service['registrarAuditoriaImpresion']).toHaveBeenCalledWith(
      'N/A(3)',
      expect.objectContaining({ tipoReporte: 'PDF_PERFIL_FICHA' })
    );
    expect(component.cargando()).toBe(false);
  });

  it('solo habilita seguimiento juridico con identidad y asociación verificadas', () => {
    const patrono = {
      numeroPatrono: '08011999123456', rtn: '08011999123456', nombre: 'Empresa E2E',
      listaCoincidencia: 'Lista de prueba', tieneMotivo: true, esManual: false
    };

    expect(component.puedeDarSeguimiento({
      ...patrono, estadoIdentidad: 'VERIFIED', estadoAsociacion: 'VERIFIED'
    })).toBe(true);
    expect(component.puedeDarSeguimiento({
      ...patrono, estadoIdentidad: 'VERIFIED', estadoAsociacion: 'UNVERIFIED_ASSOCIATION'
    })).toBe(true);
    expect(component.puedeDarSeguimiento({
      ...patrono, estadoIdentidad: 'AMBIGUOUS', estadoAsociacion: 'AMBIGUOUS'
    })).toBe(true);
    expect(component.puedeDarSeguimiento({ ...patrono, tieneMotivo: false })).toBe(false);
  });

  it('no genera la ficha de patrono cuando falla su auditoria obligatoria', async () => {
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    service['registrarAuditoriaExportacion'].mockReturnValue(throwError(() => new Error('Auditoria rechazada')));
    const patrono = {
      numeroPatrono: 'P-201', rtn: '08019000123459', nombre: 'Patrono Restringido',
      listaCoincidencia: 'Lista Dos', tieneMotivo: false
    } as never;

    component.exportarFichaExcelPatrono(patrono);

    await vi.waitFor(() => expect(notification.notify).toHaveBeenCalled());
    expect(click).not.toHaveBeenCalled();
    expect(component.cargando()).toBe(false);
    expect(notification.notify).toHaveBeenLastCalledWith(expect.objectContaining({ title: 'Auditoría requerida', icon: 'error' }));
    expect(consoleError).toHaveBeenCalled();
  });
  it('explica la accion de seguimiento universal segun la presencia de motivo', () => {
    const validado = { tieneMotivo: true, estadoIdentidad: 'VERIFIED', estadoAsociacion: 'VERIFIED' };
    expect(component.obtenerTextoAccionSeguimiento(validado)).toBe('Dar seguimiento');
    expect(component.obtenerTextoAccionSeguimiento({ ...validado, tieneMotivo: false })).toBe('Debe registrar un motivo antes del seguimiento');
    expect(component.obtenerTextoAccionSeguimiento({ ...validado, estadoIdentidad: 'AMBIGUOUS' })).toBe('Dar seguimiento');
    expect(component.obtenerTextoAccionSeguimiento({ ...validado, estadoAsociacion: 'AMBIGUOUS' })).toBe('Dar seguimiento');
    expect(component.obtenerEtiquetaIdentidad({ ...validado, estadoAsociacion: 'AMBIGUOUS' })).toBe('Asociación ambigua');
    expect(component.obtenerTextoAccionSeguimiento({ ...validado, estadoAsociacion: 'UNVERIFIED_ASSOCIATION' })).toBe('Dar seguimiento');
    expect(component.obtenerTextoAccionSeguimiento({ ...validado, esManual: true })).toBe('Dar seguimiento');
    expect(component.obtenerTextoAccionSeguimiento({ ...validado, esManual: true, tieneMotivo: false })).toBe('Debe registrar un motivo antes del seguimiento');
  });

  it('permite reporte PDF de un natural no identificado consultando su expediente tecnico SRC:id', () => {
    const row = {
      numeroIdentificacion: 'N/A(3)', nombre: 'Origen N/A', listaCoincidencia: 'LISTA X',
      idRegistroFuente: 501, tipoFuente: 'DNP_COINCIDENCIA', tieneMotivo: true,
      estadoIdentidad: 'AMBIGUOUS', estadoAsociacion: 'AMBIGUOUS'
    };
    const generar = vi.spyOn(component, 'generarPdfNatural').mockImplementation(() => undefined);

    component.imprimirReporteNatural(row as never);

    expect(service['getDetalleNatural']).toHaveBeenCalledWith('N/A(3)', 'local', 501, 'DNP_COINCIDENCIA');
    expect(service['getPositivoPorDocumento']).toHaveBeenCalledWith('SRC:501', 2, 501);
    expect(service['getSeguimientos']).toHaveBeenCalledWith('SRC:501', undefined, undefined, 2, 501);
    expect(service['registrarAuditoriaImpresion']).toHaveBeenCalledOnce();
    expect(generar).toHaveBeenCalledWith(row, [], null, [], expect.anything());
    expect(component.cargando()).toBe(false);
  });

  it('incorpora motivo y seguimiento de un empleado universalmente en su PDF aun con asociacion no verificada', () => {
    const row = {
      identidad: '08011999123456', nombre: 'Empleado de origen', listaCoincidencia: 'LISTA Y',
      idRegistroFuente: 502, tipoFuente: 'DNP_COINCIDENCIA', tieneMotivo: true,
      estadoIdentidad: 'VERIFIED', estadoAsociacion: 'UNVERIFIED_ASSOCIATION'
    };
    const generar = vi.spyOn(component, 'generarPdfEmpleado').mockImplementation(() => undefined);

    component.imprimirReporteEmpleado(row as never);

    expect(service['getDetalleEmpleado']).toHaveBeenCalledWith('08011999123456', 'local', 502, 'DNP_COINCIDENCIA', undefined);
    expect(service['getPositivoPorDocumento']).toHaveBeenCalledWith('08011999123456', 3, 502);
    expect(service['getSeguimientos']).toHaveBeenCalledWith('08011999123456', undefined, undefined, 3, 502);
    expect(service['registrarAuditoriaImpresion']).toHaveBeenCalledOnce();
    expect(generar).toHaveBeenCalledWith(row, [], null, [], expect.anything());
    expect(component.cargando()).toBe(false);
  });

  it('M1-02/M1-17/M1-18/M1-25: exportacion general PDF y Excel de naturales agrupados consulta el universo filtrado completo e incluye conteo de coincidencias', async () => {
    component.tipoActivo.set('natural');
    const filasAgrupadas = [
      {
        numeroIdentificacion: '0801-1981-00002',
        nombre: 'MARIA MULTI',
        listaCoincidencia: 'OFAC (+1)',
        totalRepetidos: 5,
        idRegistroFuente: 91002,
        tipoFuente: 'DNP_COINCIDENCIA',
        categoriaIdentidad: 'IDENTIFICADA',
        tieneMotivo: false,
        esManual: false,
        estadoIdentidad: 'VERIFIED',
        estadoAsociacion: 'AMBIGUOUS'
      }
    ];
    service['getNaturalesParaExportar'].mockReturnValue(of(filasAgrupadas));

    const pdf = component.construirReporteListaPrincipalPdf(filasAgrupadas as never);
    expect(pdf?.title).toContain('Agrupado por DNI');
    expect(pdf?.headers).toContain('Coincidencias');
    expect(pdf?.headers).toContain('Identidad / Asociación');
    expect(pdf?.rows[0]).toContain('5');
    expect(pdf?.rows[0]).toContain('Asociación ambigua');

    component.exportarListaPrincipal();
    expect(service['getNaturalesParaExportar']).toHaveBeenCalledOnce();
    expect(service['registrarAuditoriaExportacion']).toHaveBeenCalledWith(
      'RL_LISTA_POSITIVOS',
      'natural',
      'ExportacionMonitoreoListas',
      expect.objectContaining({ tipo: 'natural', cantidadRegistros: 1 })
    );
    await vi.waitFor(() => expect((component as any).reportPreview.state()).not.toBeNull());
    expect((component as any).reportPreview.state().kind).toBe('excel');
  });

  it('M1-02/M1-13: abrirDetalle de grupo DNI conserva multiples coincidencias y cambiar a empleados no contamina totales ni filas', () => {
    const grupoNatural = {
      numeroIdentificacion: '0801-1981-00002',
      nombre: 'MARIA MULTI',
      listaCoincidencia: 'OFAC (+1)',
      totalRepetidos: 3,
      idRegistroFuente: 91002,
      tipoFuente: 'DNP_COINCIDENCIA',
      estadoIdentidad: 'VERIFIED',
      estadoAsociacion: 'AMBIGUOUS'
    };
    service['getNaturalesPaginadas'].mockReturnValue(of({
      items: [grupoNatural], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1,
      totales: { totalRegistros: 1, totalCoincidenciasFuente: 3, pendientes: 1, conMotivo: 0, manuales: 0, cerradosPasivos: 0 }
    }));
    service['getEmpleadosPaginadas'].mockReturnValue(of({
      items: [{
        identidad: '0801-1990-00010', nombre: 'PEDRO EMPLEADO', listaCoincidencia: 'OFAC (+1)',
        totalRepetidos: 2, idRegistroFuente: 91011, tipoFuente: 'DNP_COINCIDENCIA',
        estadoIdentidad: 'VERIFIED', estadoAsociacion: 'AMBIGUOUS'
      }],
      pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1,
      totales: { totalRegistros: 1, totalCoincidenciasFuente: 2, pendientes: 1, conMotivo: 0, manuales: 0, cerradosPasivos: 0 }
    }));
    service['getDetalleNatural'].mockReturnValue(of([
      { idRegistroFuente: 91002, numeroIdentificacion: '0801-1981-00002', nombresPersona: 'MARIA MULTI', listaCoincidencia: 'OFAC', nombreEmpresa: 'EMPRESA ALPHA SA' },
      { idRegistroFuente: 91003, numeroIdentificacion: '0801-1981-00002', nombresPersona: 'MARIA MULTI', listaCoincidencia: 'PEPS', nombreEmpresa: 'EMPRESA BETA SA' },
      { idRegistroFuente: 91004, numeroIdentificacion: '0801-1981-00002', nombresPersona: 'MARIA MULTI', listaCoincidencia: 'OFAC', nombreEmpresa: 'EMPRESA ALPHA SA' }
    ]));

    component.cambiarTipo('natural');
    expect(component.totalGeneral()).toBe(1);
    expect(component.totalCoincidenciasFuente()).toBe(3);

    component.abrirDetalle(grupoNatural as never);
    expect(component.detallesNatural()).toHaveLength(3);
    expect(component.totalCoincidencias()).toBe(3);
    expect(component.empresasUnicas()).toBe(2);

    component.cambiarTipo('empleado');
    expect(component.totalGeneral()).toBe(1);
    expect(component.totalCoincidenciasFuente()).toBe(2);
    expect(component.empleadosPaginadas()).toHaveLength(1);
    expect(component.naturalesPaginadas()).toHaveLength(0);
  });

  it('permite filtrar por los 6 estados canónicos y preserva simetría entre tarjetas y tabla', () => {
    service['getNaturalesPaginadas'].mockReturnValue(of({
      items: [{ numeroIdentificacion: '0801-1980-00001', nombre: 'JUAN PRUEBA' }],
      pagina: 1,
      tamanoPagina: 10,
      totalRegistros: 1,
      totalPaginas: 1,
      totales: {
        totalRegistros: 10,
        totalCoincidenciasFuente: 15,
        coincidenciasActivas: 10,
        pendientes: 4,
        conMotivo: 5,
        manuales: 2,
        cerradosPasivos: 0
      }
    }));

    component.cambiarTipo('natural');
    expect(component.coincidenciasActivasGeneral()).toBe(10);
    expect(component.pendientesGeneral()).toBe(4);
    expect(component.conMotivoGeneral()).toBe(5);
    expect(component.positivosManualesGeneral()).toBe(2);
    expect(component.cerradosPasivosGeneral()).toBe(0);
    expect(component.totalRegistrosTabla()).toBe(1);

    const estadosValidos: Array<'todos' | 'activos' | 'pendiente' | 'con_motivo' | 'manual' | 'cerrado_pasivo'> = [
      'todos', 'activos', 'pendiente', 'con_motivo', 'manual', 'cerrado_pasivo'
    ];

    estadosValidos.forEach(estado => {
      component.cambiarEstado(estado);
      expect(component.filtroEstado()).toBe(estado);
    });
  });

  describe('Modal Detalle de coincidencia — búsqueda automática institucional (patronos/socios y empleados)', () => {
    it('filtra coincidencias de patronos/socios por nombre, empresa, número patronal con ceros, fecha, identificador, PEP, tildes y limpia sin alterar contadores operativos', () => {
      const detalles = [
        {
          idRegistroFuente: 901,
          numeroIdentificacion: '0801199012345',
          nombresPersona: 'José Ángel Ramírez',
          tipoCondicionActuaDesc: 'Socio Fundador',
          numeroPatronal: '001234',
          nombreEmpresa: 'Compañía Atlántida S.A.',
          esPep: 'SI',
          listaCoincidencia: 'LISTA OFAC',
          fechaCoincidencia: '2026-03-15T10:00:00',
          fechaCalifico: '2026-03-20T14:30:00'
        },
        {
          idRegistroFuente: 902,
          numeroIdentificacion: '0801199012345',
          nombresPersona: 'José Ángel Ramírez',
          tipoCondicionActuaDesc: 'Representante Legal',
          numeroPatronal: '009876',
          nombreEmpresa: 'Inversiones del Norte',
          esPep: 'NO',
          listaCoincidencia: 'LISTA ONU',
          fechaCoincidencia: '2026-07-04T09:15:00',
          fechaCalifico: '2026-07-10T11:00:00'
        }
      ];
      service['getDetalleNatural'].mockReturnValue(of(detalles));

      component.tipoActivo.set('natural');
      component.abrirDetalle({
        numeroIdentificacion: '0801199012345',
        nombre: 'José Ángel Ramírez',
        listaCoincidencia: 'LISTA OFAC',
        totalRepetidos: 2
      });

      expect(component.detallesNatural()).toHaveLength(2);
      expect(component.detallesNaturalFiltrados()).toHaveLength(2);
      expect(component.totalCoincidencias()).toBe(2);
      expect(component.empresasUnicas()).toBe(2);
      expect(component.coincidenciasPep()).toBe(1);

      // Empresa sin tildes y minúsculas (coincidencia parcial)
      component.actualizarBusquedaDetalle('compania atlantida');
      expect(component.detallesNaturalFiltrados()).toHaveLength(1);
      expect(component.detallesNaturalFiltrados()[0].idRegistroFuente).toBe(901);
      expect(component.totalDetallesFiltrados()).toBe(1);
      // Contadores operativos preservan valores reales sin alterarse
      expect(component.totalCoincidencias()).toBe(2);
      expect(component.empresasUnicas()).toBe(2);
      expect(component.coincidenciasPep()).toBe(1);

      // Número patronal preservando ceros iniciales
      component.actualizarBusquedaDetalle('009876');
      expect(component.detallesNaturalFiltrados()).toHaveLength(1);
      expect(component.detallesNaturalFiltrados()[0].nombreEmpresa).toBe('Inversiones del Norte');

      // Fecha de coincidencia (dd/MM/yyyy)
      component.actualizarBusquedaDetalle('15/03/2026');
      expect(component.detallesNaturalFiltrados()).toHaveLength(1);
      expect(component.detallesNaturalFiltrados()[0].idRegistroFuente).toBe(901);

      // Fecha de calificación
      component.actualizarBusquedaDetalle('10/07/2026');
      expect(component.detallesNaturalFiltrados()).toHaveLength(1);
      expect(component.detallesNaturalFiltrados()[0].idRegistroFuente).toBe(902);

      // Identificador de origen con # y sin #
      component.actualizarBusquedaDetalle('#901');
      expect(component.detallesNaturalFiltrados()).toHaveLength(1);
      expect(component.detallesNaturalFiltrados()[0].idRegistroFuente).toBe(901);

      // Nombre con mayúsculas/minúsculas y sin tildes
      component.actualizarBusquedaDetalle('ANGEL RAMIREZ');
      expect(component.detallesNaturalFiltrados()).toHaveLength(2);

      // Condición actual y lista
      component.actualizarBusquedaDetalle('representante');
      expect(component.detallesNaturalFiltrados()).toHaveLength(1);
      component.actualizarBusquedaDetalle('ofac');
      expect(component.detallesNaturalFiltrados()).toHaveLength(1);

      // Búsqueda sin resultados
      component.actualizarBusquedaDetalle('valor-inexistente-xyz');
      expect(component.detallesNaturalFiltrados()).toHaveLength(0);
      expect(component.totalDetallesFiltrados()).toBe(0);
      expect(component.detallesNatural()).toHaveLength(2);

      // Limpieza restaura todos los registros
      component.limpiarBusquedaDetalle();
      expect(component.busquedaDetalle()).toBe('');
      expect(component.detallesNaturalFiltrados()).toHaveLength(2);
      expect(component.totalDetallesFiltrados()).toBe(2);

      // Cerrar modal reinicia el buscador
      component.actualizarBusquedaDetalle('ofac');
      component.cerrarModal();
      expect(component.busquedaDetalle()).toBe('');
      expect(component.detallesNatural()).toHaveLength(0);
    });

    it('filtra coincidencias de empleados por nombre, empresa, razón social, período de planilla, número patronal, identidad con ceros y muchos registros', () => {
      const muchosDetalles = Array.from({ length: 30 }, (_, index) => ({
        idRegistroFuente: 1000 + index,
        identidad: '0501198800123',
        periodo: index === 25 ? '2026-11-01' : '2026-01-01',
        nombre: index === 25 ? 'María José Pérez' : `Empleado Histórico ${index + 1}`,
        tipoCondicionActuaDesc: index === 25 ? 'Cotizante Activo' : 'Planilla Regular',
        numeroPatrono: index === 25 ? '000777' : `00${100 + index}`,
        nombreEmpresa: index === 25 ? 'Hospital del Sur' : `Empresa ${index + 1}`,
        razoSoci: index === 25 ? 'Servicios Médicos Integrados S. de R.L.' : `Razón Social ${index + 1}`,
        listaCoincidencia: index === 25 ? 'LISTA INTERPOL' : 'LISTA INTERNA',
        fechaCoincidencia: index === 25 ? '2026-11-22T08:00:00' : '2026-02-01T08:00:00',
        fechaCalifico: index === 25 ? '2026-11-25T16:00:00' : '2026-02-05T16:00:00'
      }));
      service['getDetalleEmpleado'].mockReturnValue(of(muchosDetalles));

      component.tipoActivo.set('empleado');
      component.abrirDetalleEmpleado({
        identidad: '0501198800123',
        nombre: 'María José Pérez',
        listaCoincidencia: 'LISTA INTERPOL',
        totalRepetidos: 30
      });

      expect(component.detallesEmpleado()).toHaveLength(30);
      expect(component.totalCoincidencias()).toBe(30);

      // Búsqueda por nombre sin tildes
      component.actualizarBusquedaDetalle('maria jose perez');
      expect(component.detallesEmpleadoFiltrados()).toHaveLength(1);
      expect(component.detallesEmpleadoFiltrados()[0].idRegistroFuente).toBe(1025);

      // Búsqueda por razón social sin tildes
      component.actualizarBusquedaDetalle('servicios medicos');
      expect(component.detallesEmpleadoFiltrados()).toHaveLength(1);

      // Búsqueda por período de planilla MM/yyyy
      component.actualizarBusquedaDetalle('11/2026');
      expect(component.detallesEmpleadoFiltrados()).toHaveLength(1);

      // Búsqueda por número patronal con ceros iniciales
      component.actualizarBusquedaDetalle('000777');
      expect(component.detallesEmpleadoFiltrados()).toHaveLength(1);

      // Búsqueda por identidad con ceros iniciales (coincide con todos los 30)
      component.actualizarBusquedaDetalle('0501198800123');
      expect(component.detallesEmpleadoFiltrados()).toHaveLength(30);

      // Contadores operativos permanecen intactos mientras filtra
      component.actualizarBusquedaDetalle('interpol');
      expect(component.totalDetallesFiltrados()).toBe(1);
      expect(component.totalCoincidencias()).toBe(30);
      expect(component.empresasUnicas()).toBe(30);

      // Limpiar búsqueda restaura los 30 registros
      component.limpiarBusquedaDetalle();
      expect(component.totalDetallesFiltrados()).toBe(30);
    });
  });

});
