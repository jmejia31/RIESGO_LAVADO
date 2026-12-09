import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { ConfiguracionCalculoComponent } from './configuracion-calculo.component';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';

describe('ConfiguracionCalculoComponent', () => {
  let fixture: ComponentFixture<ConfiguracionCalculoComponent>;
  let component: ConfiguracionCalculoComponent;
  const config = {
    listarFormulas: vi.fn(() => of([{ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 1 }])),
    listarFunciones: vi.fn(() => of([{ id: 2, codigo: 'IF', nombre: 'Condicional', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 }])),
    listarParametros: vi.fn(() => of([{ id: 3, codigo: 'LIMITE', nombre: 'Límite', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 }])),
    listarFormulaVersiones: vi.fn(() => of([])), listarFormulaUsages: vi.fn(() => of([])),
    listarFuncionVersiones: vi.fn(() => of([])), listarFuncionArgumentos: vi.fn(() => of([])),
    listarParametroVersiones: vi.fn(() => of([])),
    listarDependenciasPublicables: vi.fn(() => of([])), publicarRecurso: vi.fn(() => of({ success: true })),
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
    const firstDeps$ = new Subject<Array<{ tipo: 'FUNCTION' | 'PARAMETER' | 'CATALOG'; codigo: string; versionId: number; version: number; hash: string }>>();
    const secondDeps$ = new Subject<Array<{ tipo: 'FUNCTION' | 'PARAMETER' | 'CATALOG'; codigo: string; versionId: number; version: number; hash: string }>>();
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
    const dep = { tipo: 'FUNCTION' as const, codigo: 'IF', versionId: 10, version: 1, hash: 'd'.repeat(64) };
    config.listarDependenciasPublicables.mockReturnValue(of([dep]));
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
});
