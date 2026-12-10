import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import {
  DependenciaRecursoCalculoDto,
  FormulaDto,
  FormulaUsageDto,
  FormulaVersionDto,
  FuncionArgumentoDto,
  FuncionDto,
  FuncionVersionDto,
  ParametroDto,
  ParametroVersionDto
} from '../../models/calculo-configuracion.models';
import { ConfiguracionCalculoComponent } from './configuracion-calculo.component';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';

describe('ConfiguracionCalculoComponent', () => {
  let fixture: ComponentFixture<ConfiguracionCalculoComponent>;
  let component: ConfiguracionCalculoComponent;
  const config = {
    listarFormulas: vi.fn(() => of<FormulaDto[]>([{ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 1 }])),
    listarFunciones: vi.fn(() => of<FuncionDto[]>([{ id: 2, codigo: 'IF', nombre: 'Condicional', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 }])),
    listarParametros: vi.fn(() => of<ParametroDto[]>([{ id: 3, codigo: 'LIMITE', nombre: 'Límite', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 }])),
    listarFormulaVersiones: vi.fn(() => of<FormulaVersionDto[]>([])), listarFormulaUsages: vi.fn(() => of<FormulaUsageDto[]>([])),
    listarFuncionVersiones: vi.fn(() => of<FuncionVersionDto[]>([])), listarFuncionArgumentos: vi.fn(() => of<FuncionArgumentoDto[]>([])),
    listarParametroVersiones: vi.fn(() => of<ParametroVersionDto[]>([])),
    listarDependenciasPublicables: vi.fn(() => of<DependenciaRecursoCalculoDto[]>([])), publicarRecurso: vi.fn(() => of({ success: true })),
    crearFormula: vi.fn(() => of(10)), crearFormulaVersion: vi.fn(() => of(11)), actualizarFormulaBorrador: vi.fn(() => of({ success: true })), cambiarEstadoFormula: vi.fn(() => of({ success: true })),
    cambiarEstadoFormulaVersion: vi.fn(() => of({ success: true })),
    crearFuncion: vi.fn(() => of(12)), crearFuncionVersion: vi.fn(() => of(13)), actualizarFuncionBorrador: vi.fn(() => of({ success: true })), cambiarEstadoFuncionVersion: vi.fn(() => of({ success: true })),
    crearParametro: vi.fn(() => of(14)), crearParametroVersion: vi.fn(() => of(15)), actualizarParametroBorrador: vi.fn(() => of({ success: true })), cambiarEstadoParametroVersion: vi.fn(() => of({ success: true }))
  };
  const confirmation = { confirm: vi.fn(() => Promise.resolve(true)) };

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [ConfiguracionCalculoComponent], providers: [
      { provide: CalculoConfiguracionService, useValue: config },
      { provide: MatricesRiesgosService, useValue: { metodologiaVigente: vi.fn(() => of({ versionFormularioId: 1, codigo: 'FORM', version: 1, secciones: [], catalogos: [{ codigo: 'CAT_RIESGO', nombre: 'Niveles de riesgo', elementos: [{ codigo: 'ALTO', valor: 'Alto', orden: 1 }] }], reglas: [{ codigo: 'RULE_VRI', version: '1.0', algoritmoId: 'ALG_VRI' }] })) } },
      { provide: InstitutionalConfirmationService, useValue: confirmation }
    ] }).compileComponents();
    fixture = TestBed.createComponent(ConfiguracionCalculoComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('carga los tres dominios mediante un único workspace', () => {
    expect(component.formulas()).toHaveLength(1);
    expect(component.funciones()).toHaveLength(1);
    expect(component.parametros()).toHaveLength(1);
    expect(fixture.nativeElement.textContent).toContain('Configuración de cálculo');
  });

  it('mantiene el contrato NATIVE/COMPOSITE fail-closed en la UX', async () => {
    component.prepararNuevaFuncion();
    component.funcionForm.codigo = 'CLAMP';
    component.funcionForm.nombre = 'Clamp';
    component.funcionForm.handlerKey = '';
    await component.guardarFuncion();
    expect(component.error()).toContain('contrato de función');
    component.funcionForm.tipo = 'COMPOSITE';
    component.funcionForm.definicionDsl = 'x * 2';
    component.funcionForm.handlerKey = '';
    await component.guardarFuncion();
    expect(config.crearFuncion).toHaveBeenCalled();
  });

  it('no ofrece publicación directa de versiones', () => {
    component.cambiarEstadoVersion('function', { id: 2, versionRow: 1, estado: 'APPROVED' } as never, 'PUBLISHED');
    expect(config.cambiarEstadoFuncionVersion).not.toHaveBeenCalled();
    expect(component.error()).toContain('Publication Gate');
  });

  it('envía una versión de fórmula por revisión y no por una promoción directa', async () => {
    const version = { id: 14, formulaId: 1, version: 2, estado: 'DRAFT', hash: 'a'.repeat(64), versionRow: 1 } as const;
    await component.cambiarCicloVersion('FORMULA', 'F_TOTAL', version as never, 'IN_REVIEW');
    expect(config.cambiarEstadoFormulaVersion).toHaveBeenCalledWith(14, { estado: 'IN_REVIEW', versionRow: 1 });
    expect(config.cambiarEstadoFormulaVersion).not.toHaveBeenCalledWith(14, expect.objectContaining({ estado: 'PUBLISHED' }));
  });

  it('reserva el detalle solo cuando existe una selección', () => {
    const layout = () => fixture.nativeElement.querySelector('.config-data-layout') as HTMLElement;
    expect(layout().classList.contains('has-selection')).toBe(false);
    component.seleccionarFormula(component.formulas()[0]);
    fixture.detectChanges();
    expect(layout().classList.contains('has-selection')).toBe(true);
  });

  it('muestra trazabilidad institucional de solo lectura en detalle y al preparar una versión', () => {
    const formula = {
      id: 1,
      codigo: 'F01_VALOR_RIESGO_INHERENTE',
      nombre: 'F01_VALOR_RIESGO_INHERENTE',
      estado: 'ACTIVE',
      versionRow: 1,
      referenciaInstitucional: {
        numero: 1,
        targetField: 'valor_riesgo_inherente',
        sourceCell: 'Matriz Consolidada!L2',
        excelColumn: 'L'
      }
    };
    component.formulas.set([formula]);
    component.seleccionarFormula(formula);
    fixture.detectChanges();

    let reference = fixture.nativeElement.querySelector('[data-institutional-formula-reference]') as HTMLElement;
    expect(reference.textContent).toContain('Campo matriz');
    expect(reference.textContent).toContain('Valor del Riesgo Inherente');
    expect(reference.textContent).toContain('Columna L');
    expect(reference.textContent).toContain('Matriz Consolidada!L2');
    expect(reference.textContent).toContain('Fórmula institucional');
    expect(reference.textContent).toContain('01');
    expect(reference.querySelector('input, textarea, select')).toBeNull();

    component.prepararVersionFormula();
    fixture.detectChanges();
    reference = fixture.nativeElement.querySelector('[data-institutional-formula-reference]') as HTMLElement;
    expect(reference).not.toBeNull();
    expect(reference.textContent).toContain('Columna L');
  });

  it('no inventa referencia institucional para fórmulas administrables personalizadas', () => {
    const formula = { id: 3, codigo: 'CUSTOM_RULE', nombre: 'Regla personalizada', estado: 'ACTIVE', versionRow: 1 };
    component.formulas.set([formula]);
    component.seleccionarFormula(formula);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-institutional-formula-reference]')).toBeNull();
    expect(component.referenciaInstitucionalFormula(formula)).toBeNull();
  });

  it('permite buscar una fórmula institucional por el nombre semántico del campo matriz', () => {
    const formula = {
      id: 1,
      codigo: 'F01_VALOR_RIESGO_INHERENTE',
      nombre: 'Fórmula institucional 01',
      estado: 'ACTIVE',
      versionRow: 1,
      referenciaInstitucional: { numero: 1, targetField: 'valor_riesgo_inherente', sourceCell: 'Matriz Consolidada!L2', excelColumn: 'L' }
    };
    component.formulas.set([formula]);
    component.busqueda.set('valor del riesgo inherente');
    expect(component.formulasFiltradas()).toEqual([formula]);
  });

  it('muestra resultados sin selección y oculta la navegación contextual', () => {
    expect(component.formulaPosicion()).toBe('1 resultados');
    const navigation = fixture.nativeElement.querySelector('.config-record-navigation') as HTMLElement;
    expect(navigation.textContent).toContain('1 resultados');
    expect(navigation.querySelectorAll('button')).toHaveLength(0);

    component.seleccionarFormula(component.formulas()[0]);
    fixture.detectChanges();
    expect(component.formulaPosicion()).toBe('1 de 1');
    expect(navigation.querySelectorAll('button')).toHaveLength(2);
  });

  it('mantiene las acciones operativas como icon-buttons accesibles', () => {
    const assertIconAction = (label: string, title = label) => {
      const button = fixture.nativeElement.querySelector(`button[aria-label="${label}"]`) as HTMLButtonElement;
      expect(button).not.toBeNull();
      expect(button.textContent?.trim()).toBe('');
      expect(button.title).toBe(title);
      expect(button.querySelector('svg')).not.toBeNull();
    };

    assertIconAction('Nueva fórmula');
    component.seleccionarFormula(component.formulas()[0]);
    fixture.detectChanges();
    assertIconAction('Nueva versión de fórmula', 'Nueva versión');
    assertIconAction('Desactivar fórmula', 'Desactivar');
    assertIconAction('Retirar fórmula', 'Retirar');

    component.seleccionarTab('funciones');
    fixture.detectChanges();
    assertIconAction('Nueva función');
    component.seleccionarTab('parametros');
    fixture.detectChanges();
    assertIconAction('Nuevo parámetro');

    component.seleccionarTab('catalogos');
    component.seleccionarCatalogo(component.metodologia()!.catalogos[0]);
    fixture.detectChanges();
    assertIconAction('Cerrar detalle del catálogo', 'Cerrar detalle');
  });

  it('no repite metadata genérica de funciones cuando código y nombre coinciden', () => {
    component.funciones.set([{ id: 20, codigo: 'AND', nombre: 'AND', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 }]);
    component.seleccionarTab('funciones');
    fixture.detectChanges();

    const content = fixture.nativeElement.textContent as string;
    expect(content).not.toContain('Configuración versionada');
    expect(content).not.toContain('CALCULO');
    expect(content.match(/AND/g)?.length).toBe(1);
  });

  it('restaura el scroll del master después de abrir el detalle', () => {
    vi.useFakeTimers();
    try {
      const master = fixture.nativeElement.querySelector('.config-panel-view section:first-child > .divide-y') as HTMLElement;
      master.scrollTop = 40;
      component.seleccionarFormula(component.formulas()[0]);
      fixture.detectChanges();
      vi.runAllTimers();
      expect(master.scrollTop).toBe(40);
    } finally {
      vi.useRealTimers();
    }
  });

  it('mantiene listas y detalle como panes independientes en las colecciones', () => {
    const tabs: Array<'formulas' | 'funciones' | 'parametros'> = ['formulas', 'funciones', 'parametros'];

    for (const tab of tabs) {
      component.seleccionarTab(tab);
      fixture.detectChanges();
      const layout = fixture.nativeElement.querySelector('.calculation-workspace > div.grid') as HTMLElement;

      expect(layout).not.toBeNull();
      expect(layout.querySelector('section:first-child > div.divide-y')).not.toBeNull();
      expect(layout.querySelector('section:nth-child(2)')).not.toBeNull();
    }
  });

  it('presenta catálogos como master/detail con sus elementos reales', () => {
    component.seleccionarTab('catalogos');
    component.seleccionarCatalogo(component.metodologia()!.catalogos[0]);
    fixture.detectChanges();
    expect(component.catalogoSeleccionado()?.codigo).toBe('CAT_RIESGO');
    expect(fixture.nativeElement.querySelector('.catalog-layout.has-selection')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Alto');
  });

  it('navega dentro del resultado filtrado sin perder la selección lógica', () => {
    component.formulas.set([
      { id: 10, codigo: 'F_RIESGO_01', nombre: 'Riesgo uno', estado: 'ACTIVE', versionRow: 1 },
      { id: 11, codigo: 'F_RIESGO_02', nombre: 'Riesgo dos', estado: 'ACTIVE', versionRow: 1 },
      { id: 12, codigo: 'F_OTRA', nombre: 'Otra fórmula', estado: 'ACTIVE', versionRow: 1 }
    ]);
    component.busqueda.set('riesgo');
    component.seleccionarFormula(component.formulas()[0]);
    fixture.detectChanges();

    expect(component.formulaPosicion()).toBe('1 de 2');
    expect(component.puedeNavegar(component.formulasFiltradas(), component.formulaSeleccionada(), 1)).toBe(true);
    component.navegarFormula(1);
    fixture.detectChanges();

    expect(component.formulaSeleccionada()?.id).toBe(11);
    expect(component.formulaPosicion()).toBe('2 de 2');
    expect(component.puedeNavegar(component.formulasFiltradas(), component.formulaSeleccionada(), 1)).toBe(false);
    expect(fixture.nativeElement.querySelector('.config-detail-panel')).not.toBeNull();
  });

  it('mantiene navegación independiente para funciones y parámetros', () => {
    component.funciones.set([
      { id: 20, codigo: 'AND', nombre: 'AND', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 },
      { id: 21, codigo: 'OR', nombre: 'OR', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 }
    ]);
    component.parametros.set([
      { id: 30, codigo: 'P_ONE', nombre: 'Uno', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 },
      { id: 31, codigo: 'P_TWO', nombre: 'Dos', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 }
    ]);

    component.seleccionarFuncion(component.funciones()[0]);
    component.navegarFuncion(1);
    expect(component.funcionSeleccionada()?.id).toBe(21);
    expect(component.funcionPosicion()).toBe('2 de 2');

    component.seleccionarTab('parametros');
    component.seleccionarParametro(component.parametros()[0]);
    component.navegarParametro(1);
    expect(component.parametroSeleccionado()?.id).toBe(31);
    expect(component.parametroPosicion()).toBe('2 de 2');
  });

  it('garantiza roles accesibles, contraste WCAG y diferenciacion visual activa/inactiva en pestanas', () => {
    fixture.detectChanges();
    const nav = fixture.nativeElement.querySelector('nav[role="tablist"]');
    expect(nav).not.toBeNull();
    const tabs = Array.from(fixture.nativeElement.querySelectorAll('button[role="tab"]')) as HTMLButtonElement[];
    expect(tabs).toHaveLength(5);
    expect(tabs.map(t => t.textContent?.trim())).toEqual(['Fórmulas', 'Funciones', 'Parámetros', 'Reglas de cálculo', 'Catálogos']);

    const activeTab = tabs[0];
    expect(activeTab.getAttribute('aria-selected')).toBe('true');
    expect(activeTab.getAttribute('id')).toBe('tab-formulas');
    expect(activeTab.classList.contains('institutional-selection__item')).toBe(true);

    const inactiveTab = tabs[1];
    expect(inactiveTab.getAttribute('aria-selected')).toBe('false');
    expect(inactiveTab.getAttribute('id')).toBe('tab-funciones');
    expect(inactiveTab.classList.contains('institutional-selection__item')).toBe(true);

    tabs[1].click();
    fixture.detectChanges();
    expect(tabs[1].getAttribute('aria-selected')).toBe('true');
    expect(tabs[1].classList.contains('institutional-selection__item')).toBe(true);
    expect(tabs[0].getAttribute('aria-selected')).toBe('false');
    expect(tabs[0].classList.contains('institutional-selection__item')).toBe(true);
  });

  it('ignora respuestas obsoletas de dependencias al cancelar o cambiar de selección', () => {
    const firstDeps$ = new Subject<DependenciaRecursoCalculoDto[]>();
    const secondDeps$ = new Subject<DependenciaRecursoCalculoDto[]>();
    config.listarDependenciasPublicables.mockReturnValueOnce(firstDeps$).mockReturnValueOnce(secondDeps$);

    const v1 = { id: 101, formulaId: 1, version: 1, expresion: '1+1', tipoResultado: 'DECIMAL', estado: 'APPROVED' as const, hash: 'a'.repeat(64), versionRow: 3 };
    const v2 = { id: 102, formulaId: 1, version: 2, expresion: '2+2', tipoResultado: 'DECIMAL', estado: 'APPROVED' as const, hash: 'b'.repeat(64), versionRow: 2 };

    component.prepararPublicacion('FORMULA', 'F01', v1);
    expect(component.cargandoDependencias()).toBe(true);

    component.prepararPublicacion('FORMULA', 'F02', v2);
    firstDeps$.next([{ tipo: 'FUNCTION', codigo: 'STALE_FN', versionId: 99, version: 1, hash: 'c'.repeat(64) }]);
    expect(component.dependenciasPublicables()).toEqual([]);
    expect(component.cargandoDependencias()).toBe(true);

    secondDeps$.next([{ tipo: 'FUNCTION', codigo: 'IF', versionId: 10, version: 1, hash: 'd'.repeat(64) }]);
    expect(component.cargandoDependencias()).toBe(false);
    expect(component.dependenciasPublicables()).toHaveLength(1);
    expect(component.dependenciasPublicables()[0].codigo).toBe('IF');

    component.cancelarPublicacion();
    expect(component.recursoPublicacion()).toBeNull();
    expect(component.dependenciasPublicables()).toEqual([]);
  });

  it('protege publicación contra cambio de selección durante confirmación y contra error persistido', async () => {
    config.publicarRecurso.mockClear();
    const dep: DependenciaRecursoCalculoDto = { tipo: 'FUNCTION', codigo: 'IF', versionId: 10, version: 1, hash: 'd'.repeat(64) };
    config.listarDependenciasPublicables.mockReturnValueOnce(of([dep])).mockReturnValueOnce(of([dep]));
    const approved = { id: 201, formulaId: 1, version: 1, expresion: 'IF(TRUE,1,0)', tipoResultado: 'DECIMAL', estado: 'APPROVED' as const, hash: 'a'.repeat(64), versionRow: 3 };

    let resolveConfirm!: (value: boolean) => void;
    confirmation.confirm.mockImplementationOnce(() => new Promise<boolean>(resolve => { resolveConfirm = resolve; }));

    component.prepararPublicacion('FORMULA', 'F01', approved);
    component.seleccionarDependencia(dep, true);
    component.motivoPublicacion = 'Publicación gobernada de prueba';

    const pending = component.publicarVersionAprobada();
    // Change selection while confirmation dialog is open
    component.cancelarPublicacion();
    resolveConfirm(true);
    await pending;
    expect(config.publicarRecurso).not.toHaveBeenCalled();

    // Now test server rejection: does not clear error or pretend PUBLISHED
    confirmation.confirm.mockResolvedValueOnce(true);
    config.publicarRecurso.mockReturnValueOnce(throwError(() => ({ error: { mensaje: 'Falla de auditoría simulada' } })));
    component.prepararPublicacion('FORMULA', 'F01', approved);
    component.seleccionarDependencia(dep, true);
    component.motivoPublicacion = 'Publicación gobernada de prueba';
    await component.publicarVersionAprobada();

    expect(config.publicarRecurso).toHaveBeenCalledTimes(1);
    expect(component.error()).toContain('Falla de auditoría simulada');
    expect(component.recursoPublicacion()?.version.estado).toBe('APPROVED');

    // Now test persisted success sends exact payload
    confirmation.confirm.mockResolvedValueOnce(true);
    config.publicarRecurso.mockReturnValueOnce(of({ success: true }));
    await component.publicarVersionAprobada();

    expect(config.publicarRecurso).toHaveBeenCalledWith('FORMULA', 201, {
      hashEsperado: 'a'.repeat(64),
      versionRow: 3,
      motivo: 'Publicación gobernada de prueba',
      dependencias: [dep]
    });
    expect(component.recursoPublicacion()).toBeNull();
    expect(component.mensaje()).toContain('Publication Gate');
  });

  it('N5-P29-SYNC FORMULA: crea v2, edita dos veces con versionRow incrementada, cancela cambios no guardados y preserva v1 PUBLISHED', async () => {
    config.crearFormulaVersion.mockClear();
    config.actualizarFormulaBorrador.mockClear();
    const master: FormulaDto = { id: 41, codigo: 'UAT_N5_FORMULA_01', nombre: 'Fórmula UAT', estado: 'ACTIVE', versionRow: 4 };
    const v1Published: FormulaVersionDto = { id: 410, formulaId: 41, version: 1, expresion: '2+3', tipoResultado: 'DECIMAL', estado: 'PUBLISHED', hash: 'a'.repeat(64), versionRow: 4 };
    const v2Row1: FormulaVersionDto = { id: 411, formulaId: 41, version: 2, expresion: '2+3', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 1 };
    const v2Row2: FormulaVersionDto = { id: 411, formulaId: 41, version: 2, expresion: '2+4', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'c'.repeat(64), versionRow: 2 };
    const v2Row3: FormulaVersionDto = { id: 411, formulaId: 41, version: 2, expresion: '2+6', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'd'.repeat(64), versionRow: 3 };

    component.formulas.set([master]);
    component.busqueda.set('UAT_N5');
    config.listarFormulaVersiones.mockReturnValueOnce(of([v1Published]));
    config.listarFormulaUsages.mockReturnValueOnce(of([]));
    component.seleccionarFormula(master);

    // Crear v2 DRAFT
    component.prepararVersionFormula();
    component.formulaForm.expresion = '2+3';
    config.crearFormulaVersion.mockReturnValueOnce(of(411));
    config.listarFormulas.mockReturnValueOnce(of([master]));
    config.listarFormulaVersiones.mockReturnValueOnce(of([v2Row1, v1Published]));
    config.listarFormulaUsages.mockReturnValueOnce(of([]));
    await component.guardarFormula();

    expect(component.modoFormula()).toBe('none');
    expect(component.formulaVersiones()).toEqual([v2Row1, v1Published]);
    expect(component.busqueda()).toBe('UAT_N5');
    expect(component.error()).toBeNull();
    expect(component.mensaje()).toBe('Fórmula guardada correctamente.');

    // Primera edición de v2 (versionRow 1 -> 2)
    component.cargarFormulaVersion(component.formulaVersiones()[0]);
    component.formulaForm.expresion = '2+4';
    config.actualizarFormulaBorrador.mockReturnValueOnce(of({ success: true }));
    config.listarFormulas.mockReturnValueOnce(of([master]));
    config.listarFormulaVersiones.mockReturnValueOnce(of([v2Row2, v1Published]));
    config.listarFormulaUsages.mockReturnValueOnce(of([]));
    await component.guardarFormula();

    expect(config.actualizarFormulaBorrador).toHaveBeenNthCalledWith(1, 411, { expresion: '2+4', tipoResultado: 'DECIMAL', versionRow: 1 });
    expect(component.formulaVersiones()[0].versionRow).toBe(2);
    expect(component.formulaVersiones()[0].expresion).toBe('2+4');

    // Segunda edición consecutiva de v2 (versionRow 2 -> 3)
    component.cargarFormulaVersion(component.formulaVersiones()[0]);
    component.formulaForm.expresion = '2+6';
    config.actualizarFormulaBorrador.mockReturnValueOnce(of({ success: true }));
    config.listarFormulas.mockReturnValueOnce(of([master]));
    config.listarFormulaVersiones.mockReturnValueOnce(of([v2Row3, v1Published]));
    config.listarFormulaUsages.mockReturnValueOnce(of([]));
    await component.guardarFormula();

    expect(config.actualizarFormulaBorrador).toHaveBeenNthCalledWith(2, 411, { expresion: '2+6', tipoResultado: 'DECIMAL', versionRow: 2 });
    expect(component.formulaVersiones()[0].versionRow).toBe(3);

    // Tercera edición cancelada: descarta 2+9 y al reabrir recupera 2+6 persistido y v1 PUBLISHED intacta
    component.cargarFormulaVersion(component.formulaVersiones()[0]);
    component.formulaForm.expresion = '2+9';
    component.cancelarEdicionFormula();
    expect(component.modoFormula()).toBe('none');
    expect(component.formulaVersionEditando()).toBeNull();

    component.cargarFormulaVersion(component.formulaVersiones()[0]);
    expect(component.formulaForm.expresion).toBe('2+6');
    expect(component.formulaVersionEditando()?.versionRow).toBe(3);
    expect(component.formulaVersiones().find(v => v.id === 410)?.estado).toBe('PUBLISHED');
    expect(component.formulaVersiones().find(v => v.id === 410)?.expresion).toBe('2+3');
  });

  it('N5-P29-SYNC FUNCTION: recarga versiones y argumentos con versionRow incrementada, descarta cancelación y preserva v1 PUBLISHED', async () => {
    config.crearFuncionVersion.mockClear();
    config.actualizarFuncionBorrador.mockClear();
    const master: FuncionDto = { id: 41, codigo: 'UAT_N5_FUNCION_01', nombre: 'Doble de un valor', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 4 };
    const v1Published: FuncionVersionDto = { id: 510, funcionId: 41, version: 1, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', definicionDsl: 'x*2', minArity: 1, maxArity: 1, estado: 'PUBLISHED', hash: 'a'.repeat(64), versionRow: 4 };
    const v2Row1: FuncionVersionDto = { id: 511, funcionId: 41, version: 2, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', definicionDsl: 'x*2', minArity: 1, maxArity: 1, estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 1 };
    const v2Row2: FuncionVersionDto = { id: 511, funcionId: 41, version: 2, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', definicionDsl: 'x*x', minArity: 1, maxArity: 1, estado: 'DRAFT', hash: 'c'.repeat(64), versionRow: 2 };
    const v2Row3: FuncionVersionDto = { id: 511, funcionId: 41, version: 2, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', definicionDsl: 'x+x', minArity: 1, maxArity: 1, estado: 'DRAFT', hash: 'd'.repeat(64), versionRow: 3 };
    const argX: FuncionArgumentoDto = { id: 901, funcionVersionId: 511, posicion: 1, codigo: 'X', nombre: 'Valor X', tipo: 'DECIMAL', requerido: true, variadic: false, valorDefaultJson: null, descripcion: null };
    const argXEditado: FuncionArgumentoDto = { ...argX, nombre: 'Valor X actualizado' };

    component.seleccionarTab('funciones');
    component.funciones.set([master]);
    config.listarFuncionVersiones.mockReturnValueOnce(of([v1Published]));
    component.seleccionarFuncion(master);

    // Crear v2 DRAFT
    component.prepararVersionFuncion();
    component.funcionForm.tipo = 'COMPOSITE';
    component.funcionForm.definicionDsl = 'x*2';
    component.funcionArgumentosForm = [{ posicion: 1, codigo: 'X', nombre: 'Valor X', tipo: 'DECIMAL', requerido: true, variadic: false, valorDefaultJson: null, descripcion: null }];
    config.crearFuncionVersion.mockReturnValueOnce(of(511));
    config.listarFunciones.mockReturnValueOnce(of([master]));
    config.listarFuncionVersiones.mockReturnValueOnce(of([v2Row1, v1Published]));
    config.listarFuncionArgumentos.mockReturnValueOnce(of([argX]));
    await component.guardarFuncion();

    expect(component.funcionVersiones()).toEqual([v2Row1, v1Published]);
    expect(component.funcionArgumentos()).toEqual([argX]);
    expect(component.modoFuncion()).toBe('none');

    // Primera edición de v2 (versionRow 1 -> 2)
    config.listarFuncionArgumentos.mockReturnValueOnce(of([argX]));
    component.seleccionarFuncionVersion(component.funcionVersiones()[0]);
    component.funcionForm.definicionDsl = 'x*x';
    component.funcionArgumentosForm[0].nombre = 'Valor X actualizado';
    config.actualizarFuncionBorrador.mockReturnValueOnce(of({ success: true }));
    config.listarFunciones.mockReturnValueOnce(of([master]));
    config.listarFuncionVersiones.mockReturnValueOnce(of([v2Row2, v1Published]));
    config.listarFuncionArgumentos.mockReturnValueOnce(of([argXEditado]));
    await component.guardarFuncion();

    expect(config.actualizarFuncionBorrador).toHaveBeenNthCalledWith(1, 511, expect.objectContaining({ definicionDsl: 'x*x', versionRow: 1 }));
    expect(component.funcionVersiones()[0].versionRow).toBe(2);
    expect(component.funcionArgumentos()[0].nombre).toBe('Valor X actualizado');

    // Segunda edición consecutiva de v2 (versionRow 2 -> 3)
    config.listarFuncionArgumentos.mockReturnValueOnce(of([argXEditado]));
    component.seleccionarFuncionVersion(component.funcionVersiones()[0]);
    component.funcionForm.definicionDsl = 'x+x';
    config.actualizarFuncionBorrador.mockReturnValueOnce(of({ success: true }));
    config.listarFunciones.mockReturnValueOnce(of([master]));
    config.listarFuncionVersiones.mockReturnValueOnce(of([v2Row3, v1Published]));
    config.listarFuncionArgumentos.mockReturnValueOnce(of([argXEditado]));
    await component.guardarFuncion();

    expect(config.actualizarFuncionBorrador).toHaveBeenNthCalledWith(2, 511, expect.objectContaining({ definicionDsl: 'x+x', versionRow: 2 }));
    expect(component.funcionVersiones()[0].versionRow).toBe(3);

    // Tercera edición cancelada (x*5 descartado) y reapertura con dato persistido
    config.listarFuncionArgumentos.mockReturnValueOnce(of([argXEditado]));
    component.seleccionarFuncionVersion(component.funcionVersiones()[0]);
    component.funcionForm.definicionDsl = 'x*5';
    component.agregarArgumento();
    component.cancelarEdicionFuncion();

    config.listarFuncionArgumentos.mockReturnValueOnce(of([argXEditado]));
    component.seleccionarFuncionVersion(component.funcionVersiones()[0]);
    expect(component.funcionForm.definicionDsl).toBe('x+x');
    expect(component.funcionArgumentosForm).toHaveLength(1);
    expect(component.funcionVersionEditando()?.versionRow).toBe(3);
    expect(component.funcionVersiones().find(v => v.id === 510)?.estado).toBe('PUBLISHED');
  });

  it('N5-P29-SYNC PARAMETER: crea v2, edita dos veces con versionRow incrementada, cancela tercera edición y preserva v1 PUBLISHED', async () => {
    config.crearParametroVersion.mockClear();
    config.actualizarParametroBorrador.mockClear();
    const master: ParametroDto = { id: 21, codigo: 'UAT_N5_PARAMETRO_01', nombre: 'Parámetro UAT', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 5 };
    const v1Published: ParametroVersionDto = { id: 610, parametroId: 21, version: 1, tipo: 'DECIMAL', valorDecimal: 0.5, estado: 'PUBLISHED', hash: 'a'.repeat(64), versionRow: 5 };
    const v2Row1: ParametroVersionDto = { id: 611, parametroId: 21, version: 2, tipo: 'DECIMAL', valorDecimal: 0.5, estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 1 };
    const v2Row2: ParametroVersionDto = { id: 611, parametroId: 21, version: 2, tipo: 'DECIMAL', valorDecimal: 0.6, estado: 'DRAFT', hash: 'c'.repeat(64), versionRow: 2 };
    const v2Row3: ParametroVersionDto = { id: 611, parametroId: 21, version: 2, tipo: 'DECIMAL', valorDecimal: 0.75, estado: 'DRAFT', hash: 'd'.repeat(64), versionRow: 3 };

    component.seleccionarTab('parametros');
    component.parametros.set([master]);
    config.listarParametroVersiones.mockReturnValueOnce(of([v1Published]));
    component.seleccionarParametro(master);

    // Crear v2 DRAFT
    component.prepararVersionParametro();
    component.parametroForm.tipo = 'DECIMAL';
    component.parametroForm.valorDecimal = 0.5;
    config.crearParametroVersion.mockReturnValueOnce(of(611));
    config.listarParametros.mockReturnValueOnce(of([master]));
    config.listarParametroVersiones.mockReturnValueOnce(of([v2Row1, v1Published]));
    await component.guardarParametro();

    expect(component.parametroVersiones()).toEqual([v2Row1, v1Published]);
    expect(component.modoParametro()).toBe('none');

    // Primera edición (versionRow 1 -> 2)
    component.cargarParametroVersion(component.parametroVersiones()[0]);
    component.parametroForm.valorDecimal = 0.6;
    config.actualizarParametroBorrador.mockReturnValueOnce(of({ success: true }));
    config.listarParametros.mockReturnValueOnce(of([master]));
    config.listarParametroVersiones.mockReturnValueOnce(of([v2Row2, v1Published]));
    await component.guardarParametro();

    expect(config.actualizarParametroBorrador).toHaveBeenNthCalledWith(1, 611, expect.objectContaining({ valorDecimal: 0.6, versionRow: 1 }));
    expect(component.parametroVersiones()[0].versionRow).toBe(2);

    // Segunda edición consecutiva (versionRow 2 -> 3)
    component.cargarParametroVersion(component.parametroVersiones()[0]);
    component.parametroForm.valorDecimal = 0.75;
    config.actualizarParametroBorrador.mockReturnValueOnce(of({ success: true }));
    config.listarParametros.mockReturnValueOnce(of([master]));
    config.listarParametroVersiones.mockReturnValueOnce(of([v2Row3, v1Published]));
    await component.guardarParametro();

    expect(config.actualizarParametroBorrador).toHaveBeenNthCalledWith(2, 611, expect.objectContaining({ valorDecimal: 0.75, versionRow: 2 }));
    expect(component.parametroVersiones()[0].versionRow).toBe(3);

    // Tercera edición cancelada (0.99 descartado) y reapertura con 0.75 persistido
    component.cargarParametroVersion(component.parametroVersiones()[0]);
    component.parametroForm.valorDecimal = 0.99;
    component.cancelarEdicionParametro();

    component.cargarParametroVersion(component.parametroVersiones()[0]);
    expect(component.parametroForm.valorDecimal).toBe(0.75);
    expect(component.parametroVersionEditando()?.versionRow).toBe(3);
    expect(component.parametroVersiones().find(v => v.id === 610)?.estado).toBe('PUBLISHED');
  });

  it('N5-P29-SYNC: evita mensajes contradictorios ante conflicto 409 genuino, bloquea reenvío obsoleto y ofrece recarga explícita', async () => {
    config.actualizarFuncionBorrador.mockClear();
    const master: FuncionDto = { id: 41, codigo: 'UAT_N5_FUNCION_01', nombre: 'Doble de un valor', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 4 };
    const v2Stale: FuncionVersionDto = { id: 511, funcionId: 41, version: 2, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', definicionDsl: 'x*2', minArity: 1, maxArity: 1, estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 2 };
    const v2Server: FuncionVersionDto = { ...v2Stale, definicionDsl: 'x*3', versionRow: 5 };

    component.seleccionarTab('funciones');
    component.funciones.set([master]);
    config.listarFuncionVersiones.mockReturnValueOnce(of([v2Stale]));
    component.seleccionarFuncion(master);

    config.listarFuncionArgumentos.mockReturnValueOnce(of([]));
    component.seleccionarFuncionVersion(v2Stale);
    component.mensaje.set('Función guardada correctamente.');
    component.funcionForm.definicionDsl = 'x+x';

    config.actualizarFuncionBorrador.mockReturnValueOnce(throwError(() => ({
      status: 409,
      error: { mensaje: 'El recurso no existe, no está en borrador o fue modificado por otra operación.' }
    })));
    await component.guardarFuncion();
    fixture.detectChanges();

    expect(component.mensaje()).toBeNull();
    expect(component.error()).toBe('El recurso no existe, no está en borrador o fue modificado por otra operación.');
    expect(component.conflictoConcurrencia()?.tipo).toBe('FUNCTION');
    expect(fixture.nativeElement.querySelector('[role="status"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Recargar versión vigente');

    // No debe permitir reenvío obsoleto ni reintento automático mientras exista conflicto
    await component.guardarFuncion();
    expect(config.actualizarFuncionBorrador).toHaveBeenCalledTimes(1);

    // Recarga explícita trae la versión vigente del servidor y cierra el editor obsoleto
    config.listarFunciones.mockReturnValueOnce(of([master]));
    config.listarFuncionVersiones.mockReturnValueOnce(of([v2Server]));
    config.listarFuncionArgumentos.mockReturnValueOnce(of([]));
    component.recargarTrasConflicto();
    fixture.detectChanges();

    expect(component.conflictoConcurrencia()).toBeNull();
    expect(component.error()).toBeNull();
    expect(component.modoFuncion()).toBe('none');
    expect(component.funcionVersiones()[0].versionRow).toBe(5);
    expect(component.funcionVersiones()[0].definicionDsl).toBe('x*3');
  });

  it('N5-P29-SYNC: bloquea acciones durante sincronización y descarta respuestas tardías al cambiar de selección', async () => {
    const f1: FormulaDto = { id: 1, codigo: 'F_UNO', nombre: 'Uno', estado: 'ACTIVE', versionRow: 1 };
    const f2: FormulaDto = { id: 2, codigo: 'F_DOS', nombre: 'Dos', estado: 'ACTIVE', versionRow: 1 };
    const v1F1: FormulaVersionDto = { id: 101, formulaId: 1, version: 1, expresion: '1+1', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'a'.repeat(64), versionRow: 1 };
    const v1F2: FormulaVersionDto = { id: 201, formulaId: 2, version: 1, expresion: '9+9', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 1 };

    const lateFormulas$ = new Subject<FormulaDto[]>();
    const lateVersiones$ = new Subject<FormulaVersionDto[]>();
    const lateUsos$ = new Subject<FormulaUsageDto[]>();

    component.formulas.set([f1, f2]);
    config.listarFormulaVersiones.mockReturnValueOnce(of([v1F1]));
    config.listarFormulaUsages.mockReturnValueOnce(of([]));
    component.seleccionarFormula(f1);

    component.cargarFormulaVersion(v1F1);
    component.formulaForm.expresion = '1+2';
    config.actualizarFormulaBorrador.mockReturnValueOnce(of({ success: true }));
    config.listarFormulas.mockReturnValueOnce(lateFormulas$);
    config.listarFormulaVersiones.mockReturnValueOnce(lateVersiones$);
    config.listarFormulaUsages.mockReturnValueOnce(lateUsos$);

    await component.guardarFormula();
    expect(component.sincronizando()).toBe(true);
    expect(component.operacionEnCurso()).toBe(true);

    // Usuario cambia de fórmula mientras la sincronización previa sigue pendiente
    config.listarFormulaVersiones.mockReturnValueOnce(of([v1F2]));
    config.listarFormulaUsages.mockReturnValueOnce(of([]));
    component.seleccionarFormula(f2);
    expect(component.formulaSeleccionada()?.id).toBe(2);
    expect(component.formulaVersiones()).toEqual([v1F2]);

    // La respuesta tardía de f1 se completa después y debe descartarse
    lateFormulas$.next([f1, f2]);
    lateFormulas$.complete();
    lateVersiones$.next([{ ...v1F1, expresion: '1+2', versionRow: 2 }]);
    lateVersiones$.complete();
    lateUsos$.next([]);
    lateUsos$.complete();

    expect(component.formulaSeleccionada()?.id).toBe(2);
    expect(component.formulaVersiones()).toEqual([v1F2]);
    expect(component.mensaje()).toBeNull();
  });
});
