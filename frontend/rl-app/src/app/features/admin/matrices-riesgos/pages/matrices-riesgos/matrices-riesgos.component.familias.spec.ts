import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpClientTestingModule } from '@angular/common/http/testing';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { GlobalHttpStateService } from '../../../../../core/services/global-http-state.service';
import { FamiliaFormularioDto, VersionFormularioDto } from '../../models/matrices-riesgos.models';
import { Subject, of, throwError } from 'rxjs';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosComponent — F6.5.FAM.2 + UI-FAM.QA Gestor de Familias', () => {
  let component: MatricesRiesgosComponent;
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let service: MatricesRiesgosService;

  const authMock = {
    tieneRol: vi.fn(() => true)
  };
  const confirmationMock = {
    confirm: vi.fn(() => Promise.resolve(true))
  };

  const mockFamilias: FamiliaFormularioDto[] = [
    {
      famId: 1,
      famCodigo: 'EMPLEADOS',
      famNombre: 'Familia Empleados',
      famDescripcion: 'Descripción de prueba para detalle',
      famActivo: true,
      famFechaCreacion: '2026-01-15T00:00:00',
      totalVersiones: 2,
      tieneVersionVigente: true
    },
    {
      famId: 2,
      famCodigo: 'QA_TEST',
      famNombre: 'Familia QA Test',
      famDescripcion: 'Familia sin versiones',
      famActivo: true,
      famFechaCreacion: '2026-02-20T00:00:00',
      totalVersiones: 0,
      tieneVersionVigente: false
    },
    {
      famId: 3,
      famCodigo: 'INACTIVA_FAM',
      famNombre: 'Familia Inactiva',
      famDescripcion: 'Familia inactiva de prueba',
      famActivo: false,
      famFechaCreacion: '2026-03-10T00:00:00',
      totalVersiones: 0,
      tieneVersionVigente: false
    }
  ];

  const paginadoFamilias = (items: FamiliaFormularioDto[], pagina = 1) => ({
    items,
    pagina,
    tamanoPagina: 10,
    totalRegistros: items.length,
    totalPaginas: items.length ? 1 : 0,
    totales: {
      totalFamilias: items.length,
      activas: items.filter(familia => familia.famActivo).length,
      inactivas: items.filter(familia => !familia.famActivo).length,
      totalVersiones: items.reduce((total, familia) => total + (familia.totalVersiones ?? 0), 0)
    }
  });

  beforeEach(async () => {
    authMock.tieneRol.mockReturnValue(true);

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent, HttpClientTestingModule],
      providers: [
        MatricesRiesgosService,
        GlobalHttpStateService,
        {
          provide: AuthService,
          useValue: authMock
        },
        { provide: InstitutionalConfirmationService, useValue: confirmationMock }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    service = TestBed.inject(MatricesRiesgosService);

    vi.spyOn(service, 'listarFamiliasFormularioPaginadas').mockImplementation((consulta: any) => {
      const buscar = String(consulta?.buscar ?? '').trim().toLowerCase();
      let items = mockFamilias.filter(familia =>
        (!buscar || familia.famCodigo.toLowerCase().includes(buscar) || familia.famNombre.toLowerCase().includes(buscar)) &&
        (consulta?.estado === 'ACTIVAS' ? familia.famActivo : consulta?.estado === 'INACTIVAS' ? !familia.famActivo : true) &&
        (consulta?.vigencia === 'VIGENTES' ? familia.tieneVersionVigente : consulta?.vigencia === 'SIN_VIGENTE' ? !familia.tieneVersionVigente : true)
      );
      return of(paginadoFamilias(items));
    });
    vi.spyOn(service, 'listarHistorialVersionesFormulario').mockReturnValue(of([]));
    vi.spyOn(service, 'obtenerVersionVigenteFormulario').mockReturnValue(of({
      verId: 1,
      verFamiliaId: 1,
      verCodigo: 'EMPLEADOS',
      verVersion: 1,
      verJson: '{}',
      verHash: 'hash',
      verEstado: 'PUBLISHED',
      verVigente: true,
      verFechaCreacion: '2026-01-01',
      verUsrCreacion: 1
    }));
    vi.spyOn(service, 'obtenerFamiliaPredeterminada').mockReturnValue(of({
      configurada: false,
      tieneVersionVigente: false
    }));

    component.familias.set(mockFamilias);
    component.abrirModalGestorFamilias();
    fixture.detectChanges();
  });

  afterEach(() => {
    component.cerrarModalVerFamilia();
  });

  const mostrarGestorPrincipal = (): void => {
    component.cerrarModalGestorFamilias();
    component.tab.set('plantillas');
    fixture.detectChanges();
  };

  it('1. Renderiza el botón Administrar Familias y abre el modal gestor', () => {
    expect(component.modalGestorFamiliasAbierto()).toBe(true);
    const compiled = fixture.nativeElement as HTMLElement;
    const modalTitle = compiled.querySelector('#titulo-modal-gestor-familias');
    expect(modalTitle?.textContent).toContain('Administrar Matrices de Riesgos');
  });

  it('2. Verifica las columnas finales en la tabla: Código, Nombre, Estado, Versiones, Vigente, Fecha de Creación y Acciones', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    const headers = Array.from(compiled.querySelectorAll('dialog thead th')).map(th => th.textContent?.trim());
    expect(headers).toEqual(['Código', 'Nombre', 'Estado', 'Versiones', 'Vigente', 'Fecha de Creación', 'Acciones']);
    expect(headers).not.toContain('Descripción');
  });

  it('3. Renderiza botones iconográficos compactos con aria-label accesibles', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    const firstRowButtons = compiled.querySelectorAll('tbody tr:first-child button');
    const ariaLabels = Array.from(firstRowButtons).map(b => b.getAttribute('aria-label'));

    expect(ariaLabels).toContain('Ver detalle');
    expect(ariaLabels).toContain('Editar');
    expect(ariaLabels).toContain('Desactivar');
    expect(ariaLabels).toContain('Ver versiones');
  });

  it('4. Muestra la fecha formateada en español dd/MM/yyyy', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    const firstRowDate = compiled.querySelector('tbody tr:first-child td:nth-child(6)')?.textContent?.trim();
    expect(firstRowDate).toBe('15/01/2026');
  });

  it('5. Muestra el botón Eliminar únicamente para familias con totalVersiones === 0', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    const firstRowDeleteBtn = compiled.querySelector('tbody tr:first-child button[aria-label="Eliminar"]');
    const secondRowDeleteBtn = compiled.querySelector('tbody tr:nth-child(2) button[aria-label="Eliminar"]');

    expect(firstRowDeleteBtn).toBeNull();
    expect(secondRowDeleteBtn).not.toBeNull();
  });

  it('6. Búsqueda por texto, filtro por estado y botón Limpiar', () => {
    component.cambiarBuscarFamilia('QA_TEST');
    fixture.detectChanges();
    expect(component.familiasFiltradas().length).toBe(1);

    component.limpiarFiltrosFamilias();
    fixture.detectChanges();
    expect(component.filtroBuscarFamilia()).toBe('');
    expect(component.filtroEstadoFamilia()).toBe('TODAS');
    expect(component.familiasFiltradas().length).toBe(3);
  });

  it('7. Los filtros visibles del gestor ejecutan la consulta al cambiar', () => {
    mostrarGestorPrincipal();

    const compiled = fixture.nativeElement as HTMLElement;
    const buscar = compiled.querySelector<HTMLInputElement>('#gestor-buscar-familia');
    const estado = compiled.querySelector<HTMLSelectElement>('#gestor-estado-familia');
    const vigencia = compiled.querySelector<HTMLSelectElement>('#gestor-vigencia-familia');
    const buscarSpy = vi.spyOn(component, 'cambiarBuscarFamilia');
    const estadoSpy = vi.spyOn(component, 'cambiarEstadoFamilia');
    const vigenciaSpy = vi.spyOn(component, 'cambiarVigenciaFamilia');

    expect(buscar).not.toBeNull();
    expect(estado).not.toBeNull();
    expect(vigencia).not.toBeNull();

    buscar!.value = 'QA_TEST';
    buscar!.dispatchEvent(new Event('input'));
    estado!.value = 'ACTIVAS';
    estado!.dispatchEvent(new Event('change'));
    vigencia!.value = 'VIGENTES';
    vigencia!.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    expect(buscarSpy).toHaveBeenCalledWith('QA_TEST');
    expect(estadoSpy).toHaveBeenCalledWith('ACTIVAS');
    expect(vigenciaSpy).toHaveBeenCalledWith('VIGENTES');
  });

  it('8. Ver detalle usa el nuevo modal UI-FAM.2 y consulta la familia por su famId', () => {
    vi.spyOn(service, 'obtenerFamiliaFormularioPorId').mockReturnValue(of(mockFamilias[0]));

    component.abrirModalVerFamilia(mockFamilias[0]);

    expect(component.detalleFamiliaDinamicoAbierto()).toBe(true);
    expect(service.obtenerFamiliaFormularioPorId).toHaveBeenCalledWith(1);
    expect(fixture.nativeElement.querySelector('dialog[aria-labelledby="titulo-modal-ver-familia"]')).toBeNull();
    expect(document.body.querySelector('[data-ui-fam-detail="modal"]')).not.toBeNull();
    expect(document.body.textContent).toContain('Descripción de prueba para detalle');

    component.cerrarModalVerFamilia();
    expect(component.detalleFamiliaDinamicoAbierto()).toBe(false);
    expect(document.body.querySelector('[data-ui-fam-detail="modal"]')).toBeNull();
  });

  it('mantiene la familia de Nueva Evaluación con un único owner visual en el selector', async () => {
    const familiaPrueba: FamiliaFormularioDto = {
      ...mockFamilias[0],
      famCodigo: 'PRUEBA_FORMULARIO',
      famNombre: 'Prueba de Formulario',
      tieneVersionVigente: true
    };
    component.cerrarModalGestorFamilias();
    component.familias.set([familiaPrueba]);
    component.familiaPredeterminada.set({
      configurada: true,
      familiaId: familiaPrueba.famId,
      familiaCodigo: familiaPrueba.famCodigo,
      familiaNombre: familiaPrueba.famNombre,
      tieneVersionVigente: true,
      versionVigenteId: 1,
      versionCodigo: 'PRUEBA_FORMULARIO',
      version: 4
    });

    component.nuevaEvaluacion();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('[data-modal="nueva-evaluacion"]') as HTMLElement;
    const header = dialog.querySelector('#titulo-modal-nueva-eval')?.parentElement;
    const selector = dialog.querySelector('#modal-selector-familia') as HTMLSelectElement;
    const selectedOption = Array.from(selector.options).find(option => option.value === 'PRUEBA_FORMULARIO');
    const trigger = dialog.querySelector('[data-ui-bounded-select-trigger]') as HTMLButtonElement;
    const visibleDialog = dialog.cloneNode(true) as HTMLElement;
    visibleDialog.querySelectorAll('[aria-hidden="true"]').forEach(element => element.remove());
    const visibleDialogText = visibleDialog.textContent ?? '';

    expect(header?.textContent).not.toContain('Prueba de Formulario');
    expect(visibleDialogText.match(/Prueba de Formulario/g)).toHaveLength(1);
    expect(visibleDialogText).not.toContain('(PRUEBA_FORMULARIO)');
    expect(selectedOption?.textContent?.trim()).toBe('Prueba de Formulario');
    expect(selector.value).toBe('PRUEBA_FORMULARIO');
    expect(trigger.textContent?.trim()).toBe('Prueba de Formulario');
  });

  it('9. Confirmar activación y desactivación llaman al servicio Angular', () => {
    vi.spyOn(service, 'desactivarFamiliaFormulario').mockReturnValue(of(true));
    vi.spyOn(service, 'activarFamiliaFormulario').mockReturnValue(of(true));

    component.desactivarFamilia(mockFamilias[0]);
    expect(service.desactivarFamiliaFormulario).toHaveBeenCalledWith(1, 'local');

    component.activarFamilia(mockFamilias[2]);
    expect(service.activarFamiliaFormulario).toHaveBeenCalledWith(3, 'local');
  });

  it('10. Manejo de error cuando backend rechaza desactivar o eliminar', () => {
    vi.spyOn(service, 'desactivarFamiliaFormulario').mockReturnValue(throwError(() => ({
      error: { detail: 'La familia posee versiones vigentes.' }
    })));

    component.desactivarFamilia(mockFamilias[0]);
    expect(component.error()).toBe('La familia posee versiones vigentes.');
  });

  it('11. UI-FAM.QA carga familias desde backend y finaliza el estado loading', () => {
    const respuesta = new Subject<ReturnType<typeof paginadoFamilias>>();
    vi.mocked(service.listarFamiliasFormularioPaginadas).mockReturnValueOnce(respuesta);
    component.familias.set([]);

    component.cargarFamilias();
    expect(component.cargandoFamilias()).toBe(true);

    respuesta.next(paginadoFamilias(mockFamilias));
    respuesta.complete();

    expect(service.listarFamiliasFormularioPaginadas).toHaveBeenCalled();
    expect(component.familias()).toEqual(mockFamilias);
    expect(component.cargandoFamilias()).toBe(false);
    expect(component.errorFamilias()).toBeNull();
  });

  it('11b. normaliza items nulos del paginado sin romper selección, KPIs ni loading', () => {
    component.familiaSeleccionada.set('EMPLEADOS');
    vi.mocked(service.listarFamiliasFormularioPaginadas).mockReturnValueOnce(of({
      ...paginadoFamilias([]),
      items: null as never
    }));

    expect(() => component.cargarFamilias()).not.toThrow();

    expect(component.familias()).toEqual([]);
    expect(component.familiaSeleccionada()).toBe('');
    expect(component.cargandoFamilias()).toBe(false);
    expect(component.errorFamilias()).toBeNull();
    expect(component.totalRegistrosFamilias()).toBe(0);
  });

  it('12. UI-FAM.QA calcula correctamente los cuatro KPI del gestor', () => {
    mostrarGestorPrincipal();

    expect(component.totalFamilias()).toBe(3);
    expect(component.totalFamiliasActivas()).toBe(2);
    expect(component.totalFamiliasInactivas()).toBe(1);
    expect(component.totalVersionesFamilias()).toBe(2);

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('[data-ui-fam-kpi="total"]')?.textContent?.trim()).toBe('3');
    expect(compiled.querySelector('[data-ui-fam-kpi="activas"]')?.textContent?.trim()).toBe('2');
    expect(compiled.querySelector('[data-ui-fam-kpi="inactivas"]')?.textContent?.trim()).toBe('1');
    expect(compiled.querySelector('[data-ui-fam-kpi="versiones"]')?.textContent?.trim()).toBe('2');
  });

  it('13. UI-FAM.QA filtra familias activas', () => {
    component.cambiarEstadoFamilia('ACTIVAS');
    expect(component.familiasFiltradas().map(f => f.famId)).toEqual([1, 2]);
  });

  it('14. UI-FAM.QA filtra familias inactivas', () => {
    component.cambiarEstadoFamilia('INACTIVAS');
    expect(component.familiasFiltradas().map(f => f.famId)).toEqual([3]);
  });

  it('15. UI-FAM.QA filtra familias con versión vigente', () => {
    component.cambiarVigenciaFamilia('VIGENTES');
    expect(component.familiasFiltradas().map(f => f.famId)).toEqual([1]);
  });

  it('16. UI-FAM.QA filtra familias sin versión vigente', () => {
    component.cambiarVigenciaFamilia('SIN_VIGENTE');
    expect(component.familiasFiltradas().map(f => f.famId)).toEqual([2, 3]);
  });

  it('17. UI-FAM.QA muestra estado vacío cuando búsqueda y filtros no tienen coincidencias', () => {
    mostrarGestorPrincipal();
    component.cambiarBuscarFamilia('NO_EXISTE_999');
    fixture.detectChanges();

    expect(component.familias()).toEqual([]);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No hay matrices de riesgos que coincidan con los filtros.');
  });

  it('18. UI-FAM.QA conserva la gestión ordinaria sin rol administrativo y bloquea activación con publicación vigente', () => {
    authMock.tieneRol.mockReturnValue(false);
    const componenteSinPermiso = TestBed.runInInjectionContext(() => new MatricesRiesgosComponent());
    expect(componenteSinPermiso.esAdministrador()).toBe(false);
    expect(authMock.tieneRol).toHaveBeenCalledWith(['ADMINISTRADOR']);

    Object.defineProperty(component, 'esAdministrador', {
      configurable: true,
      value: () => false
    });
    component.familias.set(mockFamilias.map(familia => familia.famId === 3
      ? { ...familia, totalVersiones: 1, tieneVersionVigente: true }
      : familia));
    mostrarGestorPrincipal();

    const compiled = fixture.nativeElement as HTMLElement;
    const tabla = compiled.querySelector('[data-ui-fam-table="principal"]');
    const filas = Array.from(tabla?.querySelectorAll('tbody tr') ?? []);
    const familiaOrdinaria = filas.find(fila => fila.textContent?.includes('Familia Empleados'));
    const familiaConVigente = filas.find(fila => fila.textContent?.includes('Familia Inactiva'));
    expect(familiaOrdinaria).toBeDefined();
    expect(familiaConVigente).toBeDefined();
    expect(familiaOrdinaria?.querySelector('button[aria-label="Editar matriz de riesgo"]')).not.toBeNull();
    expect(familiaConVigente?.querySelector('button[aria-label="Editar matriz de riesgo"]')).not.toBeNull();
    expect(familiaConVigente?.querySelector('button[aria-label="Activar matriz de riesgo"]')).toBeNull();
  });

  it('19. UI-FAM.QA conserva contrato responsive para desktop y resolución reducida', () => {
    mostrarGestorPrincipal();
    const compiled = fixture.nativeElement as HTMLElement;
    const container = compiled.querySelector('[data-ui-fam="gestor-principal"]');
    const tablaResponsive = container?.querySelector('.overflow-x-auto');
    const indicadores = (fixture.nativeElement as HTMLElement).querySelector('[data-ui-kpis-context]');

    expect(container).not.toBeNull();
    expect(tablaResponsive).not.toBeNull();
    expect(indicadores?.className).toContain('grid-cols-1');
    expect(indicadores?.className).toContain('sm:grid-cols-2');
    expect(indicadores?.className).toContain('xl:grid-cols-4');
  });

  it('20. valida paginación y tamaño de página del gestor', () => {
    expect(component.paginaFamilias()).toBe(1);
    component.cambiarPaginaFamilias(0);
    component.cambiarPaginaFamilias(99);
    expect(component.paginaFamilias()).toBe(1);

    component.cambiarRegistrosPorPaginaFamilias(20);
    expect(component.registrosPorPaginaFamilias()).toBe(20);
    expect(component.paginaFamilias()).toBe(1);
    component.cambiarRegistrosPorPaginaFamilias(15);
    expect(component.registrosPorPaginaFamilias()).toBe(20);
  });

  it('21. conserva la selección válida y corrige una página fuera de rango al cargar familias', () => {
    component.familiaSeleccionada.set('QA_TEST');
    component.paginaFamilias.set(99);
    component.cargarFamilias();

    expect(component.familiaSeleccionada()).toBe('QA_TEST');
    expect(component.paginaFamilias()).toBe(1);
    expect(component.cargandoFamilias()).toBe(false);
  });

  it('22. cubre guardar familia nueva y edición con éxito y error del backend', async () => {
    const crear = vi.spyOn(service, 'crearFamiliaFormulario').mockReturnValue(of(99));
    component.nuevaFamiliaCodigo = 'NUEVA';
    component.nuevaFamiliaNombre = 'Nueva familia';
    component.nuevaFamiliaDescripcion = 'Descripción';
    component.modoEdicionFamilia.set(false);
    await component.guardarFamilia();
    expect(crear).toHaveBeenCalledWith({ famCodigo: 'NUEVA', famNombre: 'Nueva familia', famDescripcion: 'Descripción' });
    expect(component.guardando()).toBe(false);

    const actualizar = vi.spyOn(service, 'actualizarFamiliaFormulario').mockReturnValue(throwError(() => ({ error: { detail: 'No se pudo actualizar.' } })));
    component.modoEdicionFamilia.set(true);
    component.familiaIdEditando = 1;
    await component.guardarFamilia();
    expect(actualizar).toHaveBeenCalledWith(1, expect.objectContaining({ famNombre: 'Nueva familia' }));
    expect(component.errorModal()).toBe('No se pudo actualizar.');
    expect(component.guardando()).toBe(false);
  });

  it('23. cubre activar y eliminar familia en éxito y error', () => {
    const activar = vi.spyOn(service, 'activarFamiliaFormulario').mockReturnValue(of(true));
    component.activarFamilia(mockFamilias[2]);
    expect(activar).toHaveBeenCalledWith(3, 'local');
    expect(component.guardando()).toBe(false);

    const eliminar = vi.spyOn(service, 'eliminarFamiliaFormulario').mockReturnValue(throwError(() => ({ error: { detail: 'No se puede eliminar.' } })));
    component.eliminarFamilia(mockFamilias[1]);
    expect(eliminar).toHaveBeenCalledWith(2);
    expect(component.error()).toBe('No se puede eliminar.');
    expect(component.guardando()).toBe(false);
  });

  it('24. calcula secciones y guardabilidad desde la versión activa', () => {
    component.riesgoId.set(4);
    component.versionVigente.set({ verJson: JSON.stringify({ secciones: [{ clave: 's', campos: [{ clave: 'c', obligatorio: true }] }] }) } as never);
    expect(component.secciones()).toHaveLength(1);
    expect(component.totalCampos()).toBe(1);
    expect(component.puedeGuardar()).toBe(false);
    component.respuestas.set({ c: 'valor' });
    expect(component.puedeGuardar()).toBe(true);
    expect(component.totalCompletados()).toBe(1);
  });

  it('25. representa la ausencia de familia predeterminada como configuración pendiente', () => {
    component.familiaPredeterminada.set({ configurada: false, tieneVersionVigente: false });
    component.errorFormulario.set(null);
    component.tab.set('evaluaciones');
    fixture.detectChanges();

    expect(component.configuracionFamiliaPredeterminadaPendiente()).toBe(true);
    expect(fixture.nativeElement.querySelector('[data-ui-default-family-state]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[data-ui-default-family-state]').className).toContain('bg-sky-50');
  });

  it('26. preselecciona la familia predeterminada y carga version/metodologia por identificador exacto', () => {
    const version = {
      verId: 77,
      verFamiliaId: 1,
      verCodigo: 'EMPLEADOS_V2',
      verVersion: 2,
      verJson: JSON.stringify({ secciones: [] }),
      verHash: 'hash-77',
      verEstado: 'PUBLISHED',
      verVigente: true,
      verFechaCreacion: '2026-08-01',
      verUsrCreacion: 1
    } as VersionFormularioDto;
    vi.spyOn(service, 'obtenerVersionVigenteFormulario').mockReturnValue(of(version));
    const metodologia = { versionFormularioId: 77, codigo: 'EMPLEADOS_V2', version: 2, secciones: [], catalogos: [], reglas: [] };
    vi.spyOn(service, 'metodologiaPorVersion').mockReturnValue(of(metodologia));
    component.familiaPredeterminada.set({ configurada: true, familiaCodigo: 'EMPLEADOS', versionVigenteId: 77, tieneVersionVigente: true });

    component.nuevaEvaluacion();

    expect(component.familiaSeleccionada()).toBe('EMPLEADOS');
    expect(component.versionVigente()?.verId).toBe(77);
    expect(component.metodologia()?.versionFormularioId).toBe(77);
    expect(service.metodologiaPorVersion).toHaveBeenCalledWith(77);
  });

  it('27. sin predeterminada permite selección manual de una familia elegible', () => {
    const version = { verId: 88, verFamiliaId: 1, verCodigo: 'EMPLEADOS', verVersion: 1, verJson: '{}', verHash: 'h', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-01-01', verUsrCreacion: 1 } as VersionFormularioDto;
    vi.spyOn(service, 'obtenerVersionVigenteFormulario').mockReturnValue(of(version));
    vi.spyOn(service, 'metodologiaPorVersion').mockReturnValue(of({ versionFormularioId: 88, codigo: 'EMPLEADOS', version: 1, secciones: [], catalogos: [], reglas: [] }));
    component.familiaPredeterminada.set({ configurada: false, tieneVersionVigente: false });

    component.nuevaEvaluacion();
    expect(component.familiaSeleccionada()).toBe('');
    component.seleccionarFamilia('EMPLEADOS');

    expect(component.familiaSeleccionada()).toBe('EMPLEADOS');
    expect(component.versionVigente()?.verId).toBe(88);
  });

  it('28. confirma una sola vez el cambio de familia predeterminada', () => {
    const establecer = vi.spyOn(service, 'establecerFamiliaPredeterminada').mockReturnValue(of(true));
    component.familias.set([{ ...mockFamilias[0], famPredeterminada: false }]);
    component.abrirConfirmacionFamiliaPredeterminada(component.familias()[0]);
    expect(component.modalConfirmarPredeterminadaAbierto()).toBe(true);

    component.confirmarFamiliaPredeterminada();
    component.confirmarFamiliaPredeterminada();

    expect(establecer).toHaveBeenCalledTimes(1);
    expect(component.modalConfirmarPredeterminadaAbierto()).toBe(false);
  });
});
