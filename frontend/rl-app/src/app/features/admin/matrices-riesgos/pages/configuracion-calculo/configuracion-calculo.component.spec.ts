import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError, map } from 'rxjs';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import {
  DependenciaRecursoCalculoDto,
  FormulaDto,
  FormulaUsageDto,
  FormulaVersionDto,
  RecursoCalculoUsoDto,
  FuncionArgumentoDto,
  FuncionDto,
  FuncionVersionDto,
  ParametroDto,
  ParametroVersionDto,
  PublicacionRecursoDetalleDto
} from '../../models/calculo-configuracion.models';
import { ConfiguracionCalculoComponent } from './configuracion-calculo.component';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { CatalogoService } from '../../../../../core/configuration/catalogo.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CatalogoBibliotecaAdministracionDto, CatalogoMatrices as CatalogoBibliotecaDto } from '../../../../../core/configuration/catalogo.models';
import { ACTION_ICON_PATHS, type ActionIconName } from '../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import Swal from 'sweetalert2';

describe('ConfiguracionCalculoComponent', () => {
  let fixture: ComponentFixture<ConfiguracionCalculoComponent>;
  let component: ConfiguracionCalculoComponent;
  const config = {
    listarFormulas: vi.fn(() => of<FormulaDto[]>([{ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 1 }])),
    listarFunciones: vi.fn(() => of<FuncionDto[]>([{ id: 2, codigo: 'IF', nombre: 'Condicional', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 }])),
    listarParametros: vi.fn(() => of<ParametroDto[]>([{ id: 3, codigo: 'LIMITE', nombre: 'Límite', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 }])),
    listarFormulaVersiones: vi.fn(() => of<FormulaVersionDto[]>([])), listarFormulaUsages: vi.fn(() => of<FormulaUsageDto[]>([])),
    listarFuncionVersiones: vi.fn(() => of<FuncionVersionDto[]>([])), listarFuncionArgumentos: vi.fn(() => of<FuncionArgumentoDto[]>([])), listarRecursoUsages: vi.fn(() => of<RecursoCalculoUsoDto[]>([])),
    listarParametroVersiones: vi.fn(() => of<ParametroVersionDto[]>([])),
    listarDependenciasPublicables: vi.fn(() => of<DependenciaRecursoCalculoDto[]>([])), publicarRecurso: vi.fn(() => of({ success: true })),
    obtenerDetallePublicacion: vi.fn((tipo: 'FORMULA' | 'FUNCTION' | 'PARAMETER', versionId: number) => of<PublicacionRecursoDetalleDto>({ tipo, versionId, dependencias: [] })),
    crearFormula: vi.fn(() => of(10)), crearFormulaVersion: vi.fn(() => of(11)), actualizarFormulaBorrador: vi.fn(() => of({ success: true })), cambiarEstadoFormula: vi.fn(() => of({ success: true })), actualizarFormulaMetadata: vi.fn(() => of(true)), obtenerFormula: vi.fn(() => of({ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 2 })),
    cambiarEstadoFormulaVersion: vi.fn(() => of({ success: true })), descartarFormulaVersion: vi.fn(() => of({ success: true })), eliminarFormulaVersion: vi.fn(() => of({ success: true })),
    crearFuncion: vi.fn(() => of(12)), crearFuncionVersion: vi.fn(() => of(13)), actualizarFuncionBorrador: vi.fn(() => of({ success: true })), cambiarEstadoFuncion: vi.fn(() => of({ success: true })), cambiarEstadoFuncionVersion: vi.fn(() => of({ success: true })), descartarFuncionVersion: vi.fn(() => of({ success: true })), eliminarFuncionVersion: vi.fn(() => of({ success: true })), actualizarFuncionMetadata: vi.fn(() => of(true)), obtenerFuncion: vi.fn(() => of({ id: 2, codigo: 'IF', nombre: 'Condicional', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 2 })),
    crearParametro: vi.fn(() => of(14)), crearParametroVersion: vi.fn(() => of(15)), actualizarParametroBorrador: vi.fn(() => of({ success: true })), cambiarEstadoParametro: vi.fn(() => of({ success: true })), cambiarEstadoParametroVersion: vi.fn(() => of({ success: true })), descartarParametroVersion: vi.fn(() => of({ success: true })), eliminarParametroVersion: vi.fn(() => of({ success: true })), actualizarParametroMetadata: vi.fn(() => of(true)), obtenerParametro: vi.fn(() => of({ id: 3, codigo: 'LIMITE', nombre: 'Límite', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 2 }))
  };
  const catalogosDefault: CatalogoBibliotecaDto[] = [{
    id: 100, codigo: 'CAT_RIESGO', nombre: 'Niveles de riesgo', activo: true, version: 1, estado: 'PERSISTED', hash: 'a'.repeat(64), rolSemantico: 'CALCULO',
    elementos: [{ id: 1, codigo: 'ALTO', valor: 'Alto', orden: 1, activo: true }]
  }];
  const catalogosService = {
    matrices: vi.fn(() => of<CatalogoBibliotecaDto[]>(catalogosDefault)),
    bibliotecaMatrices: vi.fn(() => of<CatalogoBibliotecaDto[]>(catalogosDefault)),
    bibliotecaAdministracion: vi.fn(() => catalogosService.matrices().pipe(
      map((catalogos): CatalogoBibliotecaAdministracionDto => ({ flujoGobernadoDisponible: false, catalogos }))
    )),
    crearMatriz: vi.fn(() => of(200)),
    actualizarMatriz: vi.fn(() => of(true)),
    crearVersionMatriz: vi.fn(() => of(201)),
    enviarRevisionMatriz: vi.fn(() => of(true)),
    devolverBorradorMatriz: vi.fn(() => of(true)),
    aprobarMatriz: vi.fn(() => of(true)),
    retirarMatriz: vi.fn(() => of(true)), descartarBorradorMatriz: vi.fn(() => of(true)), eliminarBorradorMatriz: vi.fn(() => of(true)), activarMatriz: vi.fn(() => of(true)), desactivarMatriz: vi.fn(() => of(true)),
    crearElemento: vi.fn(() => of(300)),
    actualizarElemento: vi.fn(() => of(true)),
    reordenarElementos: vi.fn(() => of(true)),
    guardarCambiosMatriz: vi.fn((id: number) => of<CatalogoBibliotecaDto>({
      id,
      codigo: 'MR_GUARDADO',
      nombre: 'Catálogo guardado',
      activo: true,
      version: 1,
      estado: 'APPROVED',
      rolSemantico: 'CAPTURA',
      elementos: []
    }))
  };
  const confirmation = {
    confirm: vi.fn(() => Promise.resolve(true)),
    confirmThreeActions: vi.fn(() => Promise.resolve<'confirm' | 'deny' | 'cancel'>('deny'))
  };
  const auth = { tieneRol: vi.fn(() => true) };
  const notification = { notify: vi.fn().mockResolvedValue(undefined) };

  const resetSharedMocks = () => {
    config.listarFormulas.mockReset().mockImplementation(() => of<FormulaDto[]>([{ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 1 }]));
    config.listarFunciones.mockReset().mockImplementation(() => of<FuncionDto[]>([{ id: 2, codigo: 'IF', nombre: 'Condicional', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 }]));
    config.listarParametros.mockReset().mockImplementation(() => of<ParametroDto[]>([{ id: 3, codigo: 'LIMITE', nombre: 'Límite', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 }]));
    config.listarFormulaVersiones.mockReset().mockImplementation(() => of<FormulaVersionDto[]>([]));
    config.listarFormulaUsages.mockReset().mockImplementation(() => of<FormulaUsageDto[]>([]));
    config.listarFuncionVersiones.mockReset().mockImplementation(() => of<FuncionVersionDto[]>([]));
    config.listarFuncionArgumentos.mockReset().mockImplementation(() => of<FuncionArgumentoDto[]>([]));
    config.listarRecursoUsages.mockReset().mockImplementation(() => of<RecursoCalculoUsoDto[]>([]));
    config.listarParametroVersiones.mockReset().mockImplementation(() => of<ParametroVersionDto[]>([]));
    config.listarDependenciasPublicables.mockReset().mockImplementation(() => of<DependenciaRecursoCalculoDto[]>([]));
    config.publicarRecurso.mockReset().mockImplementation(() => of({ success: true }));
    config.obtenerDetallePublicacion.mockReset().mockImplementation((tipo: 'FORMULA' | 'FUNCTION' | 'PARAMETER', versionId: number) => of<PublicacionRecursoDetalleDto>({ tipo, versionId, dependencias: [] }));
    config.crearFormula.mockReset().mockImplementation(() => of(10));
    config.crearFormulaVersion.mockReset().mockImplementation(() => of(11));
    config.actualizarFormulaBorrador.mockReset().mockImplementation(() => of({ success: true }));
    config.cambiarEstadoFormula.mockReset().mockImplementation(() => of({ success: true }));
    config.actualizarFormulaMetadata.mockReset().mockImplementation(() => of(true));
    config.obtenerFormula.mockReset().mockImplementation(() => of({ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 2 }));
    config.cambiarEstadoFormulaVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.descartarFormulaVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.eliminarFormulaVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.crearFuncion.mockReset().mockImplementation(() => of(12));
    config.crearFuncionVersion.mockReset().mockImplementation(() => of(13));
    config.actualizarFuncionBorrador.mockReset().mockImplementation(() => of({ success: true }));
    config.cambiarEstadoFuncion.mockReset().mockImplementation(() => of({ success: true }));
    config.cambiarEstadoFuncionVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.descartarFuncionVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.eliminarFuncionVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.actualizarFuncionMetadata.mockReset().mockImplementation(() => of(true));
    config.obtenerFuncion.mockReset().mockImplementation(() => of({ id: 2, codigo: 'IF', nombre: 'Condicional', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 2 }));
    config.crearParametro.mockReset().mockImplementation(() => of(14));
    config.crearParametroVersion.mockReset().mockImplementation(() => of(15));
    config.actualizarParametroBorrador.mockReset().mockImplementation(() => of({ success: true }));
    config.cambiarEstadoParametro.mockReset().mockImplementation(() => of({ success: true }));
    config.cambiarEstadoParametroVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.descartarParametroVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.eliminarParametroVersion.mockReset().mockImplementation(() => of({ success: true }));
    config.actualizarParametroMetadata.mockReset().mockImplementation(() => of(true));
    config.obtenerParametro.mockReset().mockImplementation(() => of({ id: 3, codigo: 'LIMITE', nombre: 'Límite', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 2 }));

    catalogosService.matrices.mockReset().mockImplementation(() => of<CatalogoBibliotecaDto[]>(catalogosDefault));
    catalogosService.bibliotecaMatrices.mockReset().mockImplementation(() => of<CatalogoBibliotecaDto[]>(catalogosDefault));
    catalogosService.bibliotecaAdministracion.mockReset().mockImplementation(() => catalogosService.matrices().pipe(
      map((catalogos): CatalogoBibliotecaAdministracionDto => ({ flujoGobernadoDisponible: false, catalogos }))
    ));
    catalogosService.crearMatriz.mockReset().mockImplementation(() => of(200));
    catalogosService.actualizarMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.crearVersionMatriz.mockReset().mockImplementation(() => of(201));
    catalogosService.enviarRevisionMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.devolverBorradorMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.aprobarMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.retirarMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.descartarBorradorMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.eliminarBorradorMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.activarMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.desactivarMatriz.mockReset().mockImplementation(() => of(true));
    catalogosService.crearElemento.mockReset().mockImplementation(() => of(300));
    catalogosService.actualizarElemento.mockReset().mockImplementation(() => of(true));
    catalogosService.reordenarElementos.mockReset().mockImplementation(() => of(true));
    catalogosService.guardarCambiosMatriz.mockReset().mockImplementation((id: number) => of<CatalogoBibliotecaDto>({
      id,
      codigo: 'MR_GUARDADO',
      nombre: 'Catálogo guardado',
      activo: true,
      version: 1,
      estado: 'APPROVED',
      rolSemantico: 'CAPTURA',
      elementos: []
    }));
    confirmation.confirm.mockReset().mockImplementation(() => Promise.resolve(true));
    confirmation.confirmThreeActions.mockReset().mockImplementation(() => Promise.resolve<'confirm' | 'deny' | 'cancel'>('deny'));
    auth.tieneRol.mockReset().mockImplementation(() => true);
    notification.notify.mockReset().mockResolvedValue(undefined);
  };

  beforeEach(async () => {
    vi.resetAllMocks();
    resetSharedMocks();
    await TestBed.configureTestingModule({ imports: [ConfiguracionCalculoComponent], providers: [
      { provide: CalculoConfiguracionService, useValue: config },
      { provide: MatricesRiesgosService, useValue: { metodologiaVigente: vi.fn(() => of({ versionFormularioId: 1, codigo: 'FORM', version: 1, secciones: [], catalogos: [{ codigo: 'CAT_RIESGO', nombre: 'Niveles de riesgo', elementos: [{ codigo: 'ALTO', valor: 'Alto', orden: 1 }] }], reglas: [{ codigo: 'RULE_VRI', version: '1.0', algoritmoId: 'ALG_VRI' }] })) } },
      { provide: CatalogoService, useValue: catalogosService },
      { provide: AuthService, useValue: auth },
      { provide: InstitutionalConfirmationService, useValue: confirmation },
      { provide: InstitutionalNotificationService, useValue: notification }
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

  it('mantiene disponibles Fórmulas, Funciones y Parámetros aunque no exista matriz de riesgo predeterminada vigente (404)', () => {
    const matricesService = TestBed.inject(MatricesRiesgosService);
    vi.spyOn(matricesService, 'metodologiaVigente').mockReturnValue(throwError(() => ({
      status: 404,
      error: { detail: 'No existe una matriz de riesgo predeterminada con versión publicada y vigente.' }
    })));
    component.formulas.set([]);
    component.funciones.set([]);
    component.parametros.set([]);

    component.cargar();
    fixture.detectChanges();

    expect(component.error()).toBeNull();
    expect(component.formulas()).toHaveLength(1);
    expect(component.funciones()).toHaveLength(1);
    expect(component.parametros()).toHaveLength(1);
    expect(component.metodologia()).toBeNull();
    expect(component.metodologiaSinVigente()).toBe(true);

    component.tab.set('reglas');
    fixture.detectChanges();
    const textoReglas = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(textoReglas).toContain('No existe una matriz de riesgo predeterminada con versión publicada y vigente');
    expect(textoReglas).not.toContain('No se pudo cargar la metodología vigente');
  });

  it('consulta la versión exacta con la estructura de creación y todos sus controles bloqueados', async () => {
    const formulaVersion: FormulaVersionDto = {
      id: 41, formulaId: 1, version: 2, expresion: 'CALCULO_COMPLETO(VALOR, UMBRAL)', tipoResultado: 'DECIMAL',
      estado: 'PUBLISHED', hash: 'a'.repeat(64), fechaInicio: '2026-01-01', fechaFin: null, versionRow: 4
    };
    const latestFormulaVersion: FormulaVersionDto = { ...formulaVersion, id: 42, version: 3, expresion: 'EXPRESION_VIGENTE', versionRow: 5 };
    component.formulaSeleccionada.set({ id: 1, codigo: 'F_TOTAL', nombre: 'Total funcional', descripcion: 'Descripción persistida', estado: 'ACTIVE', versionRow: 1 });
    component.formulaVersiones.set([latestFormulaVersion, formulaVersion]);
    component.formulaUsages.set([{
      id: 700, versionFormularioId: 701, campoClave: 'riesgo_residual', formulaVersionId: 41,
      formulaVersion: 2, formulaCodigo: 'F_TOTAL', formulaNombre: 'Total funcional',
      formularioCodigo: 'FORMULARIO_TECNICO', formularioVersion: 2, formularioEstado: 'PUBLISHED',
      familiaNombre: 'Familia Personas', campoNombre: 'Riesgo residual'
    }]);
    component.formulaUsagesVerificadas.set(true);
    expect(fixture.nativeElement.textContent).not.toContain('Usos en formularios');
    component.abrirDetalleFormula(formulaVersion);
    fixture.detectChanges();

    let dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    const valoresControles = (target: HTMLDialogElement): string[] =>
      Array.from(target.querySelectorAll<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>('input, textarea, select'))
        .map(control => control.value);
    expect(Array.from(dialog.querySelectorAll<HTMLTextAreaElement>('textarea'))
      .some(control => control.value === formulaVersion.expresion)).toBe(true);
    expect(dialog.textContent).toContain('Total funcional');
    expect(dialog.textContent).toContain('Histórica');
    const formulaControls = Array.from(dialog.querySelectorAll<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>('input, textarea, select'));
    expect(formulaControls.length).toBeGreaterThan(0);
    expect(formulaControls.every(control => control.disabled || ('readOnly' in control && control.readOnly))).toBe(true);
    expect(dialog.querySelector('.modal-footer-institutional .modal-action-icon app-action-icon[action="exit"]')).not.toBeNull();
    expect(dialog.textContent).not.toContain('Solo lectura');
    expect(dialog.textContent).not.toContain('hash');
    expect(dialog.textContent).not.toContain('versión ID');
    expect(dialog.textContent).toContain('Usos en formularios (1)');
    expect(dialog.querySelector('[aria-label="Relaciones técnicas de la versión"]')).toBeNull();
    expect(dialog.textContent).toContain('Familia Personas');
    expect(dialog.textContent).not.toContain('FORMULARIO_TECNICO');
    expect(config.obtenerDetallePublicacion).toHaveBeenLastCalledWith('FORMULA', 41);

    component.cerrarDetalleVersion();
    const functionVersion: FuncionVersionDto = {
      id: 52, funcionId: 2, version: 4, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', signatureJson: null,
      definicionDsl: 'ARGUMENTO * 2', handlerKey: null, minArity: 1, maxArity: 1, estado: 'PUBLISHED',
      hash: 'b'.repeat(64), versionRow: 5
    };
    component.funcionSeleccionada.set({ id: 2, codigo: 'FN_ESCALA', nombre: 'Escalar', descripcion: 'Descripción vigente de la función', categoria: 'Cálculo', estado: 'ACTIVE', versionRow: 1 });
    component.funcionVersiones.set([functionVersion]);
    component.funcionUsagesVerificadas.set(true);
    component.funcionUsages.set([
      { publicacionId: 91, consumidorTipo: 'FORMULA', consumidorVersionId: 80, consumidorCodigo: 'F_TOTAL', consumidorVersion: 2, consumidorHash: 'd'.repeat(64), tipoRelacion: 'PIN_DURABLE', recursoVersionId: 52 },
      { publicacionId: 92, consumidorTipo: 'FORMULA', consumidorVersionId: 81, consumidorCodigo: 'F_TOTAL', consumidorVersion: 3, consumidorHash: 'c'.repeat(64), tipoRelacion: 'PIN_DURABLE', recursoVersionId: 52 },
      { publicacionId: 90, consumidorTipo: 'FORMULA', consumidorVersionId: 79, consumidorCodigo: 'F_TOTAL', consumidorVersion: 1, consumidorHash: 'e'.repeat(64), tipoRelacion: 'PIN_DURABLE', recursoVersionId: 51 }
    ]);
    config.listarFormulaUsages.mockReturnValueOnce(of<FormulaUsageDto[]>([
      { id: 800, versionFormularioId: 801, campoClave: 'riesgo_residual', formulaVersionId: 80, formulaVersion: 2, formulaCodigo: 'F_TOTAL', formularioVersion: 3, formularioEstado: 'PUBLISHED', familiaNombre: 'Familia vigente', campoNombre: 'Riesgo residual' },
      { id: 799, versionFormularioId: 800, campoClave: 'riesgo_residual', formulaVersionId: 79, formulaVersion: 1, formulaCodigo: 'F_TOTAL', formularioVersion: 1, formularioEstado: 'PUBLISHED', familiaNombre: 'Familia histórica', campoNombre: 'Riesgo residual' }
    ]));
    config.obtenerDetallePublicacion.mockReturnValueOnce(of<PublicacionRecursoDetalleDto>({
      tipo: 'FUNCTION', versionId: 52,
      dependencias: [{ tipo: 'PARAMETER', codigo: 'LIMITE', versionId: 63, version: 5, hash: 'f'.repeat(64) }]
    }));
    config.listarFuncionArgumentos.mockReturnValue(of<FuncionArgumentoDto[]>([{
      id: 520, funcionVersionId: 52, posicion: 1, codigo: 'ARGUMENTO', nombre: 'Valor de entrada', tipo: 'DECIMAL',
      requerido: true, variadic: false, valorDefaultJson: '7', descripcion: 'Valor que se multiplica'
    }]));
    component.abrirDetalleFuncion(functionVersion);
    await fixture.whenStable();
    fixture.detectChanges();
    dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    expect(valoresControles(dialog)).toEqual(expect.arrayContaining([
      functionVersion.definicionDsl!, 'Cálculo', 'Descripción vigente de la función', 'Valor de entrada', '7', 'Valor que se multiplica'
    ]));
    expect(dialog.textContent).toContain('Categoría');
    expect(dialog.textContent).toContain('Obligatorio');
    expect(dialog.textContent).toContain('Valor predeterminado');
    expect(dialog.textContent).toContain('Dependencias técnicas (1)');
    expect(dialog.textContent).toContain('Usos directos de la versión (1)');
    expect(dialog.textContent).toContain('Usos en formularios (1)');
    const directUsageSection = dialog.querySelector('[aria-label="Usos directos de la versión"]');
    expect(directUsageSection?.textContent).toContain('v3');
    expect(directUsageSection?.textContent).not.toContain('v2');
    expect(dialog.textContent).toContain('Familia vigente');
    expect(dialog.textContent).not.toContain('Familia histórica');
    expect(Array.from(dialog.querySelectorAll<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>('input, textarea, select')).every(control => control.disabled || ('readOnly' in control && control.readOnly))).toBe(true);
    expect(config.obtenerDetallePublicacion).toHaveBeenLastCalledWith('FUNCTION', 52);
    expect(config.listarFuncionArgumentos).toHaveBeenLastCalledWith(52);
    component.funcionSeleccionada.set({ id: 99, codigo: 'FN_OTRA', nombre: 'Otra', categoria: 'Otra categoría', estado: 'ACTIVE', versionRow: 1 });
    fixture.detectChanges();
    dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    expect(valoresControles(dialog)).toContain('Cálculo');
    expect(valoresControles(dialog)).not.toContain('Otra categoría');

    component.cerrarDetalleVersion();
    const parameterVersion: ParametroVersionDto = {
      id: 63, parametroId: 3, version: 5, tipo: 'DECIMAL', valorEntero: null, valorDecimal: 0.875,
      valorBooleano: null, valorTexto: null, valorFecha: null, estado: 'PUBLISHED', hash: 'c'.repeat(64), versionRow: 6
    };
    component.parametroSeleccionado.set({ id: 3, codigo: 'LIMITE', nombre: 'Límite institucional', descripcion: 'Descripción vigente del parámetro', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 });
    component.parametroVersiones.set([parameterVersion]);
    component.parametroUsagesVerificadas.set(true);
    component.parametroUsages.set([
      { publicacionId: 93, consumidorTipo: 'FUNCTION', consumidorVersionId: 90, consumidorCodigo: 'IF', consumidorVersion: 4, consumidorHash: 'g'.repeat(64), tipoRelacion: 'PIN_DURABLE', recursoVersionId: 63 },
      { publicacionId: 92, consumidorTipo: 'FORMULA', consumidorVersionId: 91, consumidorCodigo: 'F_TOTAL', consumidorVersion: 1, consumidorHash: 'h'.repeat(64), tipoRelacion: 'PIN_DURABLE', recursoVersionId: 62 }
    ]);
    config.listarRecursoUsages.mockReturnValueOnce(of<RecursoCalculoUsoDto[]>([
      { publicacionId: 94, consumidorTipo: 'FORMULA', consumidorVersionId: 95, consumidorCodigo: 'F_TOTAL', consumidorVersion: 3, consumidorHash: 'i'.repeat(64), tipoRelacion: 'PIN_DURABLE', recursoVersionId: 90 }
    ]));
    config.listarFormulaUsages.mockReturnValueOnce(of<FormulaUsageDto[]>([
      { id: 901, versionFormularioId: 902, campoClave: 'riesgo_residual', formulaVersionId: 95, formulaVersion: 3, formulaCodigo: 'F_TOTAL', formularioVersion: 4, formularioEstado: 'PUBLISHED', familiaNombre: 'Familia del parámetro', campoNombre: 'Riesgo residual' }
    ]));
    component.abrirDetalleParametro(parameterVersion);
    await fixture.whenStable();
    fixture.detectChanges();
    dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    expect(valoresControles(dialog)).toEqual(expect.arrayContaining([
      '0.875', 'Límite institucional', 'Descripción vigente del parámetro'
    ]));
    expect(config.obtenerDetallePublicacion).toHaveBeenLastCalledWith('PARAMETER', 63);
    expect(dialog.textContent).toContain('Usos directos de la versión (1)');
    expect(dialog.textContent).toContain('Usos en formularios (1)');
    expect(dialog.textContent).toContain('Familia del parámetro');
  });

  it('oculta el uso técnico duplicado cuando la misma versión de fórmula figura en formularios', async () => {
    const version: FuncionVersionDto = {
      id: 56, funcionId: 2, version: 1, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', signatureJson: null,
      definicionDsl: 'VALOR * 2', handlerKey: null, minArity: 1, maxArity: 1, estado: 'PUBLISHED',
      hash: 'p'.repeat(64), versionRow: 9
    };
    component.funcionSeleccionada.set({ id: 2, codigo: 'FN_ESCALA', nombre: 'Escalar', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 });
    component.funcionVersiones.set([version]);
    component.funcionUsagesVerificadas.set(true);
    component.funcionUsages.set([{
      publicacionId: 101, consumidorTipo: 'FORMULA', consumidorVersionId: 96, consumidorCodigo: 'F_TOTAL',
      consumidorVersion: 4, consumidorHash: 'q'.repeat(64), tipoRelacion: 'PIN_DURABLE', recursoVersionId: version.id
    }]);
    config.listarFormulaUsages.mockReturnValueOnce(of<FormulaUsageDto[]>([{
      id: 903, versionFormularioId: 904, campoClave: 'riesgo_residual', formulaVersionId: 96,
      formulaVersion: 4, formulaCodigo: 'F_TOTAL', formularioVersion: 5, formularioEstado: 'PUBLISHED',
      familiaNombre: 'Familia Personas', campoNombre: 'Riesgo residual'
    }]));

    component.abrirDetalleFuncion(version);
    await fixture.whenStable();
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    expect(dialog.querySelector('[aria-label="Usos directos de la versión"]')).toBeNull();
    expect(dialog.querySelector('[aria-label="Relaciones técnicas de la versión"]')).toBeNull();
    expect(dialog.textContent).toContain('Usos en formularios (1)');
    expect(dialog.textContent).toContain('Familia Personas');
  });

  it('muestra contadores cero solo después de verificar las relaciones de la versión consultada', () => {
    const version: FormulaVersionDto = {
      id: 72, formulaId: 1, version: 1, expresion: '1', tipoResultado: 'DECIMAL',
      estado: 'PUBLISHED', hash: 'j'.repeat(64), fechaInicio: '2026-01-01', fechaFin: null, versionRow: 7
    };
    component.formulaSeleccionada.set({ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 1 });
    component.formulaVersiones.set([version]);
    component.formulaUsages.set([]);
    component.formulaUsagesVerificadas.set(true);

    component.abrirDetalleFormula(version);
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    expect(dialog.textContent).toContain('Usos en formularios (0)');
    expect(dialog.querySelector('[aria-label="Relaciones técnicas de la versión"]')).toBeNull();
    expect(dialog.textContent).toContain('Sin usos en formularios registrados para esta versión.');
  });

  it('conserva usos directos cuando no se pudo verificar la asociación con formularios', async () => {
    const version: FuncionVersionDto = {
      id: 82, funcionId: 2, version: 5, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', signatureJson: null,
      definicionDsl: 'VALOR * 2', handlerKey: null, minArity: 1, maxArity: 1, estado: 'PUBLISHED',
      hash: 'm'.repeat(64), versionRow: 8
    };
    component.funcionSeleccionada.set({ id: 2, codigo: 'FN_ESCALA', nombre: 'Escalar', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 });
    component.funcionVersiones.set([version]);
    component.funcionUsagesVerificadas.set(true);
    component.funcionUsages.set([{
      publicacionId: 100, consumidorTipo: 'FORMULA', consumidorVersionId: 95, consumidorCodigo: 'F_TOTAL',
      consumidorNombre: 'Total funcional', consumidorVersion: 3, consumidorHash: 'n'.repeat(64),
      tipoRelacion: 'PIN_DURABLE', recursoVersionId: version.id
    }]);
    config.listarFormulaUsages.mockReturnValueOnce(throwError(() => new Error('ORA-00942: table or view does not exist')));

    component.abrirDetalleFuncion(version);
    await fixture.whenStable();
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    const directUsageSection = dialog.querySelector('[aria-label="Usos directos de la versión"]');
    expect(directUsageSection?.textContent).toContain('Usos directos de la versión (1)');
    expect(directUsageSection?.textContent).toContain('Total funcional');
    expect(dialog.textContent).toContain('No se pudieron verificar los usos en formularios de esta versión.');
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({ icon: 'error' }));
  });

  it('descarta respuestas tardías al cambiar rápidamente la versión consultada o cerrar el modal', () => {
    const firstVersion: FormulaVersionDto = {
      id: 73, formulaId: 1, version: 1, expresion: 'VERSION_ANTERIOR', tipoResultado: 'DECIMAL',
      estado: 'PUBLISHED', hash: 'k'.repeat(64), fechaInicio: '2026-01-01', fechaFin: null, versionRow: 8
    };
    const secondVersion: FormulaVersionDto = {
      ...firstVersion, id: 74, version: 2, expresion: 'VERSION_SELECCIONADA', versionRow: 9
    };
    const firstResponse = new Subject<PublicacionRecursoDetalleDto>();
    const secondResponse = new Subject<PublicacionRecursoDetalleDto>();
    const closedResponse = new Subject<PublicacionRecursoDetalleDto>();
    component.formulaSeleccionada.set({ id: 1, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 1 });
    component.formulaVersiones.set([firstVersion, secondVersion]);
    component.formulaUsages.set([]);
    component.formulaUsagesVerificadas.set(true);
    config.obtenerDetallePublicacion
      .mockReturnValueOnce(firstResponse)
      .mockReturnValueOnce(secondResponse)
      .mockReturnValueOnce(closedResponse);

    component.abrirDetalleFormula(firstVersion);
    component.abrirDetalleFormula(secondVersion);
    firstResponse.next({ tipo: 'FORMULA', versionId: firstVersion.id, dependencias: [] });
    firstResponse.complete();
    expect(component.detalleVersion()?.versionId).toBe(secondVersion.id);
    expect(component.detalleVersion()?.cargando).toBe(true);

    secondResponse.next({ tipo: 'FORMULA', versionId: secondVersion.id, dependencias: [] });
    secondResponse.complete();
    expect(component.detalleVersion()?.versionId).toBe(secondVersion.id);
    expect(component.detalleVersion()?.formula?.expresion).toBe(secondVersion.expresion);
    expect(component.detalleVersion()?.cargando).toBe(false);

    component.abrirDetalleFormula(firstVersion);
    component.cerrarDetalleVersion();
    closedResponse.next({ tipo: 'FORMULA', versionId: firstVersion.id, dependencias: [] });
    closedResponse.complete();
    expect(component.detalleVersion()).toBeNull();
  });

  it('resuelve nombres desde maestros cargados y muestra la revisión exacta de un catálogo', async () => {
    expect(component.nombreDependencia({ tipo: 'FORMULA', codigo: 'F_TOTAL' })).toBe('Total');
    expect(component.nombreDependencia({ tipo: 'FUNCTION', codigo: 'IF' })).toBe('Condicional');
    expect(component.nombreDependencia({ tipo: 'PARAMETER', codigo: 'LIMITE' })).toBe('Límite');
    expect(component.nombreUsoRecurso({
      publicacionId: 1, consumidorTipo: 'FUNCTION', consumidorVersionId: 2, consumidorCodigo: 'IF',
      consumidorVersion: 1, consumidorHash: 'd'.repeat(64), tipoRelacion: 'DEPENDENCY', recursoVersionId: 2
    })).toBe('Condicional');
    expect(component.nombreUsoRecurso({
      publicacionId: 1, consumidorTipo: 'FORMULARIO', consumidorVersionId: 2, consumidorCodigo: 'FORMULARIO_INTERNO',
      consumidorVersion: 2, consumidorHash: 'f'.repeat(64), tipoRelacion: 'DEPENDENCY', recursoVersionId: 2,
      formularioCodigo: 'FORMULARIO_INTERNO', familiaNombre: 'Familia Personas'
    })).toBe('Familia Personas');

    await component.seleccionarTab('catalogos');
    const catalogo = component.catalogosBiblioteca()[0];
    const catalogoHistorico = {
      ...catalogo,
      id: 101,
      version: 2,
      estadoCodigo: 'APPROVED',
      estadoRevision: 'APPROVED',
      activo: false,
      revisionCatalogoId: 501,
      elementosMaestro: [{ id: 1, codigo: 'ACTUAL', valor: 'Valor actual', orden: 1, activo: true }],
      elementosRevision: [{ id: 2, codigo: 'HISTORICO', valor: 'Valor de versión', orden: 1, activo: true }]
    };
    component.catalogosBiblioteca.set([catalogo, catalogoHistorico]);
    expect(component.nombreDependencia({ tipo: 'CATALOG', codigo: 'CAT_RIESGO' })).toBe('Niveles de riesgo');
    component.catalogoSeleccionado.set(catalogo);
    component.flujoCatalogosGobernado.set(true);
    component.abrirDetalleCatalogo(catalogoHistorico);
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    expect(dialog.textContent).toContain('Valor de versión');
    expect(dialog.textContent).toContain('Histórica');
    expect(component.catalogoEstadoDetalleEtiqueta(catalogoHistorico)).toBe('Publicada · Histórica');
    expect(dialog.textContent).not.toContain('Valor actual');
    expect(Array.from(dialog.querySelectorAll<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>('input, textarea, select')).every(control => control.disabled || ('readOnly' in control && control.readOnly))).toBe(true);
  });

  it('mantiene los errores de relaciones fuera del estado vacío y los notifica institucionalmente', () => {
    config.obtenerDetallePublicacion.mockReturnValueOnce(throwError(() => new Error('ORA-00942: table or view does not exist')));
    const version: FormulaVersionDto = {
      id: 88, formulaId: 1, version: 1, expresion: 'VALOR', tipoResultado: 'DECIMAL',
      estado: 'PUBLISHED', hash: 'e'.repeat(64), versionRow: 1
    };
    component.formulaSeleccionada.set({ id: 1, codigo: 'F_TOTAL', nombre: 'Total funcional', estado: 'ACTIVE', versionRow: 1 });
    component.formulaVersiones.set([version]);
    component.abrirDetalleFormula(version);
    fixture.detectChanges();

    const dialog = fixture.nativeElement.querySelector('dialog[aria-modal="true"]') as HTMLDialogElement;
    expect(dialog.textContent).not.toContain('ORA-00942');
    expect(dialog.textContent).toContain('No se pudieron verificar las dependencias de esta versión.');
    expect(dialog.textContent).not.toContain('Dependencias');
    expect(Array.from(dialog.querySelectorAll<HTMLTextAreaElement>('textarea'))
      .some(control => control.value === version.expresion)).toBe(true);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({ icon: 'error' }));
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

  it('identifica una sola versión vigente sin cambiar el estado de publicaciones históricas', () => {
    const versions = [
      { id: 11, version: 1, estado: 'PUBLISHED' },
      { id: 14, version: 4, estado: 'DRAFT' },
      { id: 12, version: 2, estado: 'PUBLISHED' },
      { id: 13, version: 3, estado: 'ARCHIVED' }
    ] as unknown as FormulaVersionDto[];
    expect(component.versionPublicadaVigente(versions)?.id).toBe(12);
    expect(component.etiquetaVigenciaVersion(versions[0], versions, true)).toBe('Histórica');
    expect(component.etiquetaVigenciaVersion(versions[2], versions, true)).toBe('Vigente');
    expect(component.etiquetaVigenciaVersion(versions[2], versions, false)).toBe('Histórica');
    expect(component.etiquetaVigenciaVersion(versions[1], versions, true)).toBe('');
    expect(versions.map(version => version.id)).toEqual([11, 14, 12, 13]);
  });

  it('reserva aprobación y publicación de recursos de cálculo al administrador en la interfaz', async () => {
    Object.defineProperty(component, 'esAdministrador', { value: () => false });
    const version = { id: 14, formulaId: 1, version: 2, estado: 'APPROVED', hash: 'a'.repeat(64), versionRow: 1 } as FormulaVersionDto;

    expect(component.estadosVersionPermitidos('IN_REVIEW')).toEqual(['DRAFT']);
    await component.cambiarCicloVersion('FORMULA', { ...version, estado: 'IN_REVIEW' }, 'APPROVED');
    component.prepararPublicacion('FORMULA', 'F_TOTAL', version);
    await component.publicarVersionAprobada();

    expect(config.cambiarEstadoFormulaVersion).not.toHaveBeenCalled();
    expect(component.recursoPublicacion()).toBeNull();
    expect(config.publicarRecurso).not.toHaveBeenCalled();
  });

  it('no ofrece publicación directa de versiones', () => {
    component.cambiarEstadoVersion('function', { id: 2, versionRow: 1, estado: 'APPROVED' } as never, 'PUBLISHED');
    expect(config.cambiarEstadoFuncionVersion).not.toHaveBeenCalled();
    expect(component.error()).toContain('revisión administrativa');
    expect(component.error()).not.toContain('Gate');
  });

  it('envía una versión de fórmula por revisión y no por una promoción directa', async () => {
    const version = { id: 14, formulaId: 1, version: 2, estado: 'DRAFT', hash: 'a'.repeat(64), versionRow: 1 } as const;
    notification.notify.mockClear();
    await component.cambiarCicloVersion('FORMULA', version as never, 'IN_REVIEW');
    expect(config.cambiarEstadoFormulaVersion).toHaveBeenCalledWith(14, { estado: 'IN_REVIEW', versionRow: 1 });
    expect(config.cambiarEstadoFormulaVersion).not.toHaveBeenCalledWith(14, expect.objectContaining({ estado: 'PUBLISHED' }));
    expect(notification.notify).toHaveBeenCalledTimes(1);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      message: 'La versión se envió a revisión.',
      icon: 'success'
    }));
    expect(fixture.nativeElement.querySelector('[role="status"][class*="bg-emerald"]')).toBeNull();
  });

  it('conecta el resultado de la operación con el host institucional visible', async () => {
    const institucional = new InstitutionalNotificationService({
      fire: options => Swal.fire(options),
      close: () => Swal.close()
    });
    let avisoPendiente: Promise<void> | undefined;
    notification.notify.mockImplementation(options => {
      avisoPendiente = institucional.notify(options);
      return avisoPendiente;
    });
    const version = { id: 21, formulaId: 1, version: 2, estado: 'DRAFT', hash: 'a'.repeat(64), versionRow: 1 } as const;

    await component.cambiarCicloVersion('FORMULA', version as never, 'IN_REVIEW');
    await vi.waitFor(() => expect(document.querySelector('.institutional-confirmation')).not.toBeNull());

    expect(document.querySelectorAll('.institutional-confirmation')).toHaveLength(1);
    expect(document.querySelector('.institutional-confirmation__message')?.textContent).toBe('La versión se envió a revisión.');
    document.querySelector<HTMLButtonElement>('.institutional-confirmation .swal2-confirm')?.click();
    await avisoPendiente;
  });

  it('notifica una única transición de revisión a borrador y no expone códigos internos', async () => {
    const formula: FormulaDto = { id: 501, codigo: 'UAT_N5_FORMULA_02', nombre: 'Fórmula UAT', estado: 'ACTIVE', versionRow: 1 };
    const version: FormulaVersionDto = { id: 502, formulaId: 501, version: 5, expresion: '1+1', tipoResultado: 'DECIMAL', estado: 'IN_REVIEW', hash: 'a'.repeat(64), versionRow: 2 };
    component.formulas.set([formula]);
    component.formulaVersiones.set([version]);
    component.seleccionarFormula(formula);
    component.formulaVersiones.set([version]);
    notification.notify.mockClear();

    await component.cambiarCicloVersion('FORMULA', version, 'DRAFT');
    fixture.detectChanges();

    expect(notification.notify).toHaveBeenCalledTimes(1);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      message: 'La versión volvió a borrador.',
      icon: 'success'
    }));
    expect(JSON.stringify(notification.notify.mock.calls)).not.toContain('UAT_N5_FORMULA_02');
    expect(fixture.nativeElement.querySelector('[role="status"][class*="bg-emerald"]')).toBeNull();
  });

  it('elimina un borrador con una sola confirmación y una sola notificación sin código interno', async () => {
    const formula: FormulaDto = { id: 601, codigo: 'UAT_N5_FORMULA_03', nombre: 'Fórmula temporal', estado: 'ACTIVE', versionRow: 1 };
    const draft: FormulaVersionDto = { id: 602, formulaId: 601, version: 2, expresion: '1+1', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 3 };
    component.formulas.set([formula]);
    component.seleccionarFormula(formula);
    component.formulaVersiones.set([draft]);
    confirmation.confirm.mockResolvedValueOnce(true);
    notification.notify.mockClear();

    await component.eliminarBorradorVersion('FORMULA', draft);
    fixture.detectChanges();

    expect(confirmation.confirm).toHaveBeenCalledTimes(1);
    expect(config.eliminarFormulaVersion).toHaveBeenCalledWith(602, 3);
    expect(notification.notify).toHaveBeenCalledTimes(1);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      message: 'El borrador de la fórmula se eliminó correctamente.',
      icon: 'success'
    }));
    expect(JSON.stringify(notification.notify.mock.calls)).not.toContain('UAT_N5_FORMULA_03');
    expect(fixture.nativeElement.querySelector('[role="status"][class*="bg-emerald"]')).toBeNull();
  });

  it('muestra el error de creación de catálogo en el servicio institucional y no en el banner local', async () => {
    component.flujoCatalogosGobernado.set(true);
    component.prepararNuevoCatalogo();
    component.catalogoForm.codigo = 'CAT_UAT_SOLO_FIXTURE';
    component.catalogoForm.nombre = 'Catálogo temporal de prueba';
    catalogosService.crearMatriz.mockReturnValueOnce(throwError(() => ({
      status: 500,
      error: { detail: 'ORA-01722 SQL SELECT internal database diagnostic' }
    })));
    notification.notify.mockClear();

    await component.guardarCatalogo();
    fixture.detectChanges();

    expect(notification.notify).toHaveBeenCalledTimes(1);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      title: 'No se pudo completar la operación',
      message: 'No se pudo crear el borrador del catálogo.',
      icon: 'error'
    }));
    expect(JSON.stringify(notification.notify.mock.calls)).not.toMatch(/ORA-|SELECT|internal database/i);
    expect(component.error()).toBeNull();
    expect(fixture.nativeElement.querySelector('.calculation-workspace > [role="alert"]')).toBeNull();
  });

  it('mantiene ambas tarjetas visibles permanentemente y muestra mensaje breve sin selección en las cuatro pestañas', () => {
    const layout = () => fixture.nativeElement.querySelector('.config-data-layout') as HTMLElement;
    const master = () => fixture.nativeElement.querySelector('.config-master-panel') as HTMLElement;
    const detail = () => fixture.nativeElement.querySelector('.config-detail-panel') as HTMLElement;

    expect(layout().classList.contains('has-selection')).toBe(false);
    expect(master()).not.toBeNull();
    expect(detail()).not.toBeNull();
    expect(detail().textContent).toContain('Seleccione una fórmula para consultar su información.');

    component.seleccionarFormula(component.formulas()[0]);
    fixture.detectChanges();
    expect(layout().classList.contains('has-selection')).toBe(true);

    component.seleccionarTab('funciones');
    fixture.detectChanges();
    expect(detail().textContent).toContain('Seleccione una función para consultar su información.');

    component.seleccionarTab('parametros');
    fixture.detectChanges();
    expect(layout().classList.contains('is-compact-collection')).toBe(false);
    expect(detail().textContent).toContain('Seleccione un parámetro para consultar su información.');

    component.seleccionarTab('catalogos');
    fixture.detectChanges();
    expect(master().querySelector('#buscar-catalogos')).not.toBeNull();
    expect(detail().textContent).toContain('Seleccione un catálogo para consultar su información.');
  });

  it('N5-CI-STRICT: formatea la aridad de versiones de función contemplando null, undefined, 0, fija y rango', () => {
    const base: FuncionVersionDto = {
      id: 1, funcionId: 2, version: 1, tipo: 'NATIVE', tipoResultado: 'DECIMAL',
      minArity: 1, maxArity: null, estado: 'PUBLISHED', hash: 'a'.repeat(64), versionRow: 1
    };
    expect(component.funcionResumenVersion({ ...base, minArity: 1, maxArity: null })).toBe('Función nativa · v1 · al menos 1 argumento');
    expect(component.funcionResumenVersion({ ...base, minArity: 2, maxArity: undefined })).toBe('Función nativa · v1 · al menos 2 argumentos');
    expect(component.funcionResumenVersion({ ...base, minArity: 0, maxArity: 0 })).toBe('Función nativa · v1 · 0 argumentos');
    expect(component.funcionResumenVersion({ ...base, minArity: 1, maxArity: 1 })).toBe('Función nativa · v1 · 1 argumento');
    expect(component.funcionResumenVersion({ ...base, tipo: 'COMPOSITE', version: 2, minArity: 2, maxArity: 4 })).toBe('Función compuesta · v2 · de 2 a 4 argumentos');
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
    expect(reference.textContent).toContain('Campo de la matriz');
    expect(reference.textContent).toContain('Valor del Riesgo Inherente');
    expect(reference.textContent).not.toContain('Columna L');
    expect(reference.textContent).not.toContain('Matriz Consolidada!L2');
    expect(reference.textContent).not.toContain('F01_VALOR_RIESGO_INHERENTE');
    expect(reference.querySelector('input, textarea, select')).toBeNull();

    component.prepararVersionFormula();
    fixture.detectChanges();
    reference = fixture.nativeElement.querySelector('[data-institutional-formula-reference]') as HTMLElement;
    expect(reference).not.toBeNull();
    expect(reference.textContent).toContain('Valor del Riesgo Inherente');
    expect(reference.textContent).not.toContain('Columna L');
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
    component.seleccionarCatalogo(component.catalogosBiblioteca()[0]);
    fixture.detectChanges();
    assertIconAction('Cerrar detalle del catálogo', 'Cerrar detalle');
  });

  it('UAT-UI-01: distingue activar, desactivar y retirar por geometría, color y estado', () => {
    const iconPaths = (label: string): string[] => {
      const button = fixture.nativeElement.querySelector(`button[aria-label="${label}"]`) as HTMLButtonElement;
      expect(button).not.toBeNull();
      return Array.from(button.querySelectorAll('svg path')).map(path => path.getAttribute('d') ?? '');
    };
    const assertAction = (label: string, action: ActionIconName, color: string) => {
      const button = fixture.nativeElement.querySelector(`button[aria-label="${label}"]`) as HTMLButtonElement;
      expect(button).not.toBeNull();
      expect(button.classList.contains(`config-icon-button--${color}`)).toBe(true);
      expect(iconPaths(label)).toEqual([...ACTION_ICON_PATHS[action]]);
    };

    const formulaActiva: FormulaDto = { id: 10, codigo: 'F_TOTAL', nombre: 'Total', estado: 'ACTIVE', versionRow: 1 };
    component.formulas.set([formulaActiva]);
    component.seleccionarTab('formulas');
    component.seleccionarFormula(formulaActiva);
    fixture.detectChanges();
    assertAction('Nueva versión de fórmula', 'versions', 'primary');
    assertAction('Desactivar fórmula', 'deactivate', 'warning');
    assertAction('Retirar fórmula', 'deactivate', 'danger');

    const formulaInactiva: FormulaDto = { ...formulaActiva, estado: 'INACTIVE' };
    component.formulas.set([formulaInactiva]);
    component.seleccionarFormula(formulaInactiva);
    fixture.detectChanges();
    assertAction('Activar fórmula', 'activate', 'success');
    assertAction('Retirar fórmula', 'deactivate', 'danger');

    const formulaRetirada: FormulaDto = { ...formulaActiva, estado: 'RETIRED' };
    component.formulas.set([formulaRetirada]);
    component.seleccionarFormula(formulaRetirada);
    component.formulaVersiones.set([{ id: 101, formulaId: formulaRetirada.id, version: 1, expresion: '1+1', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'a'.repeat(64), fechaInicio: null, fechaFin: null, versionRow: 1 }]);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('button[aria-label="Editar nombre y descripción de fórmula"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Activar fórmula"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Desactivar fórmula"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Retirar fórmula"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Consultar versión exacta de fórmula"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Editar borrador de fórmula"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Eliminar borrador de fórmula"]')).toBeNull();

    const funcionActiva: FuncionDto = { id: 20, codigo: 'AND', nombre: 'Conjunción', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 };
    component.funciones.set([funcionActiva]);
    component.seleccionarTab('funciones');
    component.seleccionarFuncion(funcionActiva);
    fixture.detectChanges();
    assertAction('Nueva versión de función', 'versions', 'primary');
    assertAction('Desactivar función', 'deactivate', 'warning');
    assertAction('Retirar función', 'deactivate', 'danger');

    const funcionInactiva: FuncionDto = { ...funcionActiva, estado: 'INACTIVE' };
    component.funciones.set([funcionInactiva]);
    component.seleccionarFuncion(funcionInactiva);
    fixture.detectChanges();
    assertAction('Activar función', 'activate', 'success');
    assertAction('Retirar función', 'deactivate', 'danger');

    const funcionRetirada: FuncionDto = { ...funcionActiva, estado: 'RETIRED' };
    component.funciones.set([funcionRetirada]);
    component.seleccionarFuncion(funcionRetirada);
    component.funcionVersiones.set([{ id: 201, funcionId: funcionRetirada.id, version: 1, tipo: 'COMPOSITE', tipoResultado: 'DECIMAL', signatureJson: null, definicionDsl: 'x + 1', handlerKey: null, minArity: 1, maxArity: 1, estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 1 }]);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('button[aria-label="Editar metadatos de función"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Activar función"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Desactivar función"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Retirar función"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Consultar versión exacta de función"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Eliminar borrador de función"]')).toBeNull();

    const parametroActivo: ParametroDto = { id: 30, codigo: 'PESO', nombre: 'Peso', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 };
    component.parametros.set([parametroActivo]);
    component.seleccionarTab('parametros');
    component.seleccionarParametro(parametroActivo);
    fixture.detectChanges();
    assertAction('Nueva versión de parámetro', 'versions', 'primary');
    assertAction('Desactivar parámetro', 'deactivate', 'warning');
    assertAction('Retirar parámetro', 'deactivate', 'danger');

    const parametroInactivo: ParametroDto = { ...parametroActivo, estado: 'INACTIVE' };
    component.parametros.set([parametroInactivo]);
    component.seleccionarParametro(parametroInactivo);
    fixture.detectChanges();
    assertAction('Activar parámetro', 'activate', 'success');
    assertAction('Retirar parámetro', 'deactivate', 'danger');

    const parametroRetirado: ParametroDto = { ...parametroActivo, estado: 'RETIRED' };
    component.parametros.set([parametroRetirado]);
    component.seleccionarParametro(parametroRetirado);
    component.parametroVersiones.set([{ id: 301, parametroId: parametroRetirado.id, version: 1, tipo: 'DECIMAL', valorEntero: null, valorDecimal: 0.5, valorBooleano: null, valorTexto: null, valorFecha: null, estado: 'DRAFT', hash: 'c'.repeat(64), versionRow: 1 }]);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('button[aria-label="Editar metadatos de parámetro"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Activar parámetro"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Desactivar parámetro"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Retirar parámetro"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Consultar versión exacta de parámetro"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Editar borrador de parámetro"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Eliminar borrador de parámetro"]')).toBeNull();

    component.seleccionarTab('catalogos');
    component.flujoCatalogosGobernado.set(true);
    const catalogoAprobado = { ...component.catalogosBiblioteca()[0], estadoCodigo: 'APPROVED', estadoRevision: 'APPROVED' };
    component.catalogosBiblioteca.set([catalogoAprobado]);
    component.seleccionarCatalogo(catalogoAprobado);
    fixture.detectChanges();
    assertAction('Agregar elemento al catálogo', 'create', 'primary');
    assertAction('Crear nueva versión de catálogo', 'versions', 'primary');
    assertAction('Retirar catálogo', 'deactivate', 'danger');
    assertAction('Cerrar detalle del catálogo', 'close', 'muted');
    expect(iconPaths('Retirar catálogo')).not.toEqual(iconPaths('Cerrar detalle del catálogo'));
  });

  it('A05: separa eliminación física de descarte y conserva retiro fuera de los borradores', async () => {
    const approvedDto: CatalogoBibliotecaDto = {
      id: 810, codigo: 'CAT_A05_UI', nombre: 'Catálogo A05', activo: true, version: 1, estado: 'APPROVED',
      hash: 'e'.repeat(64), rolSemantico: 'CALCULO', elementos: [{ id: 811, codigo: 'A', valor: 'A', orden: 1, activo: true }]
    };
    const draftDto: CatalogoBibliotecaDto = { ...approvedDto, id: 812, activo: false, version: 2, estado: 'DRAFT' };
    const cargarCatalogosA05 = (
      maestros: CatalogoBibliotecaDto[],
      revisiones: CatalogoBibliotecaDto[],
      seleccionarId: number
    ) => {
      catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: maestros }));
      catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(revisiones));
      config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
      component.cargarCatalogosBiblioteca(seleccionarId);
    };
    const obtenerCatalogoNormalizado = (id: number) => {
      const catalogo = component.catalogosBiblioteca().find(item => item.id === id);
      if (!catalogo) throw new Error(`No se normalizó el catálogo físico ${id}.`);
      return catalogo;
    };

    cargarCatalogosA05([approvedDto, draftDto], [approvedDto], 812);
    expect(component.flujoCatalogosGobernado()).toBe(true);
    const approved = obtenerCatalogoNormalizado(810);
    const draft = obtenerCatalogoNormalizado(812);
    expect(approved.estadoCodigo).toBe('APPROVED');
    expect(draft.estadoCodigo).toBe('DRAFT');
    expect(draft.version).toBe(2);
    expect(draft.activo).toBe(false);
    await component.seleccionarCatalogo(draft);
    expect(component.catalogoAdmiteRetiro(draft)).toBe(false);
    // The next admin response must be authoritative: the deleted v2 is gone.
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [approvedDto] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([approvedDto]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    await component.eliminarBorradorCatalogo();
    expect(catalogosService.eliminarBorradorMatriz).toHaveBeenCalledWith(812, expect.any(String), expect.any(Object), 2, null);
    expect(catalogosService.descartarBorradorMatriz).not.toHaveBeenCalled();
    expect(component.catalogosBiblioteca().some(item => item.id === 812)).toBe(false);
    expect(component.catalogoSeleccionado()?.id).toBe(810);
    expect(component.versionesCatalogoSeleccionado().map(v => v.version)).toEqual([1]);

    cargarCatalogosA05([approvedDto], [approvedDto], 810);
    const activeApproved = obtenerCatalogoNormalizado(810);
    await component.seleccionarCatalogo(activeApproved);
    await component.cambiarActivacionCatalogo();
    expect(catalogosService.desactivarMatriz).toHaveBeenCalledWith(810, expect.any(String), expect.any(Object), 1, null);

    const inactiveApprovedDto: CatalogoBibliotecaDto = { ...approvedDto, activo: false };
    cargarCatalogosA05([inactiveApprovedDto], [inactiveApprovedDto], 810);
    const inactiveApproved = obtenerCatalogoNormalizado(810);
    expect(inactiveApproved.estadoCodigo).toBe('APPROVED');
    expect(inactiveApproved.activo).toBe(false);
    await component.seleccionarCatalogo(inactiveApproved);
    await component.cambiarActivacionCatalogo();
    expect(catalogosService.activarMatriz).toHaveBeenCalledWith(810, expect.any(String), expect.any(Object), 1, null);
  });

  it('UAT-UI-02 T02-T05: abre editores sin mutar, confirma el descarte y prepara el borrador sólo al guardar', async () => {
    const approved: CatalogoBibliotecaDto = {
      id: 700, codigo: 'CAT_UAT_UI02', nombre: 'Catálogo UAT-UI-02', activo: true, version: 1, estado: 'APPROVED',
      hash: 'd'.repeat(64), rolSemantico: 'CAPTURA', elementos: [{ id: 701, codigo: 'A', valor: 'Anterior', orden: 1, activo: true }]
    };
    const draft: CatalogoBibliotecaDto = {
      ...approved, id: 702, activo: false, version: 2, estado: 'DRAFT',
      elementos: [{ id: 703, codigo: 'A', valor: 'Anterior', orden: 1, activo: true }]
    };
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [approved] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([approved]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    component.cargarCatalogosBiblioteca(700);
    confirmation.confirm.mockClear();
    catalogosService.crearVersionMatriz.mockClear();

    component.editarCatalogoBorrador();
    expect(confirmation.confirm).not.toHaveBeenCalled();
    expect(confirmation.confirmThreeActions).not.toHaveBeenCalled();
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
    component.catalogoForm.nombre = 'Catálogo UAT-UI-02 editado';
    confirmation.confirmThreeActions.mockResolvedValueOnce('cancel');
    await component.cancelarEdicionCatalogo();
    expect(confirmation.confirmThreeActions).toHaveBeenCalledTimes(1);
    expect(component.modoCatalogo()).toBe('edit');
    expect(catalogosService.guardarCambiosMatriz).not.toHaveBeenCalled();

    confirmation.confirmThreeActions.mockResolvedValueOnce('deny');
    await component.cancelarEdicionCatalogo();
    expect(component.modoCatalogo()).toBe('none');
    confirmation.confirmThreeActions.mockClear();
    component.prepararNuevoElementoCatalogo();
    expect(confirmation.confirmThreeActions).not.toHaveBeenCalled();
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
    component.elementoCatalogoForm.valor = 'Pendiente';
    confirmation.confirmThreeActions.mockResolvedValueOnce('cancel');
    await component.cancelarEdicionElementoCatalogo();
    expect(confirmation.confirmThreeActions).toHaveBeenCalledTimes(1);
    expect(component.modoElementoCatalogo()).toBe('create');
    expect(catalogosService.guardarCambiosMatriz).not.toHaveBeenCalled();

    confirmation.confirmThreeActions.mockResolvedValueOnce('deny');
    await component.cancelarEdicionElementoCatalogo();
    component.editarCatalogoBorrador();
    component.catalogoForm.nombre = 'Catálogo editado directamente';
    await component.guardarCatalogo();
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
    expect(component.catalogoTieneCambiosPendientesLocales()).toBe(true);
    const updatedApproved: CatalogoBibliotecaDto = { ...approved, nombre: 'Catálogo editado directamente' };
    catalogosService.guardarCambiosMatriz.mockReturnValueOnce(of(updatedApproved));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [updatedApproved] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([updatedApproved]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    confirmation.confirm.mockResolvedValueOnce(true);
    const savedDirect = await component.guardarCambiosCatalogoPendientes();
    expect(savedDirect).toBe(true);
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
    expect(catalogosService.guardarCambiosMatriz).toHaveBeenCalledWith(700, expect.objectContaining({
      nombre: 'Catálogo editado directamente',
      versionEsperada: 1
    }), expect.any(Object));
  });

  it('T06-UI-01: cambios pendientes usa confirmación de 3 acciones (Guardar, Descartar, Continuar) con etiquetas accesibles', async () => {
    component.seleccionarTab('catalogos');
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: catalogosDefault }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    component.cargarCatalogosBiblioteca();
    component.prepararNuevoCatalogo();
    component.catalogoForm.nombre = 'Pendiente';
    confirmation.confirmThreeActions.mockResolvedValueOnce('cancel');
    await component.cancelarEdicionCatalogo();
    expect(confirmation.confirmThreeActions).toHaveBeenCalledWith(expect.objectContaining({
      title: 'Cambios pendientes sin guardar',
      confirmLabel: 'Guardar cambios',
      denyLabel: 'Descartar cambios',
      cancelLabel: 'Continuar editando',
      confirmIcon: 'save',
      denyIcon: 'delete'
    }));
    expect(component.modoCatalogo()).toBe('create');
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
    component.seleccionarCatalogo(component.catalogosBiblioteca()[0]);
    fixture.detectChanges();
    expect(component.catalogoSeleccionado()?.codigo).toBe('CAT_RIESGO');
    expect(fixture.nativeElement.querySelector('.catalog-layout.has-selection')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Alto');
  });

  it('distingue el estado legado del estado persistido de esquemas sin gobernanza', () => {
    const legacyCatalog = { ...component.catalogosBiblioteca()[0], estadoCodigo: 'LEGACY_REVIEW' };
    const persistedCatalog = { ...component.catalogosBiblioteca()[0], estadoCodigo: 'PERSISTED', activo: true };

    expect(component.catalogoEstadoEtiqueta(legacyCatalog)).toBe('Revisión heredada');
    expect(component.catalogoEstadoEtiqueta(persistedCatalog)).toBe('Activo');
    expect(component.catalogoEstadoEtiqueta({ ...persistedCatalog, activo: false })).toBe('Inactivo');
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
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      title: 'No se pudo completar la operación',
      message: 'Falla de auditoría simulada',
      icon: 'error',
      confirmVariant: 'danger'
    }));
    expect(component.error()).toBeNull();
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
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      title: 'Operación completada',
      message: 'La versión se publicó correctamente y quedó registrada en el historial.',
      icon: 'success'
    }));
  });

  it('R01-R02: invalida generaciones de dependencias del mismo contexto y no expone un vacío no verificado', () => {
    const first = new Subject<DependenciaRecursoCalculoDto[]>();
    const second = new Subject<DependenciaRecursoCalculoDto[]>();
    config.listarDependenciasPublicables.mockReturnValueOnce(first).mockReturnValueOnce(second);
    const approved = { id: 301, formulaId: 1, version: 1, expresion: '1', tipoResultado: 'DECIMAL' as const, estado: 'APPROVED' as const, hash: 'a'.repeat(64), versionRow: 1 };

    component.prepararPublicacion('FORMULA', 'F01', approved);
    component.recargarDependenciasPublicables();
    first.error(new Error('respuesta obsoleta'));
    expect(component.dependenciasVerificadas()).toBe(false);
    expect(component.recursoPublicacion()?.version.id).toBe(301);

    second.next([]);
    expect(component.dependenciasVerificadas()).toBe(true);
    expect(component.dependenciasPublicables()).toEqual([]);
    expect(component.dependenciasError()).toBeNull();
  });

  it('R01: bloquea un motivo fuera del contrato sin emitir POST y conserva la selección aprobada', async () => {
    const approved = { id: 302, formulaId: 1, version: 1, expresion: '1', tipoResultado: 'DECIMAL' as const, estado: 'APPROVED' as const, hash: 'b'.repeat(64), versionRow: 1 };
    component.prepararPublicacion('FORMULA', 'F01', approved);
    component.motivoPublicacion = 'x'.repeat(501);
    await component.publicarVersionAprobada();
    expect(config.publicarRecurso).not.toHaveBeenCalled();
    expect(component.recursoPublicacion()?.version.estado).toBe('APPROVED');
    expect(component.error()).toContain('10 y 500');
  });

  it('R02: conserva las versiones cuando la consulta de usos durables falla y no muestra cero ficticio', () => {
    const usages = new Subject<RecursoCalculoUsoDto[]>();
    const version: FuncionVersionDto = { id: 701, funcionId: 2, version: 1, tipo: 'NATIVE', tipoResultado: 'DECIMAL', handlerKey: 'IF_V1', minArity: 2, maxArity: 3, estado: 'PUBLISHED', hash: 'c'.repeat(64), versionRow: 1 };
    config.listarFuncionVersiones.mockReturnValueOnce(of([version]));
    config.listarRecursoUsages.mockReturnValueOnce(usages);
    component.seleccionarFuncion(component.funciones()[0]);
    expect(component.funcionUsagesCargando()).toBe(true);
    usages.error(new Error('usos no disponibles'));
    expect(component.funcionVersiones()).toEqual([version]);
    expect(component.funcionUsages()).toEqual([]);
    expect(component.funcionUsagesVerificadas()).toBe(false);
    expect(component.funcionUsagesError()).toBe('usos no disponibles');
    expect(component.funcionUsagesCargando()).toBe(false);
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
    notification.notify.mockClear();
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
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      title: 'Operación completada',
      message: 'Fórmula guardada correctamente.',
      icon: 'success'
    }));
    expect(notification.notify).toHaveBeenCalledTimes(1);
    expect(JSON.stringify(notification.notify.mock.calls)).not.toContain('UAT_N5_FORMULA_01');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="status"][class*="bg-emerald"]')).toBeNull();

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
    component.funcionForm.definicionDsl = 'x+x';

    config.actualizarFuncionBorrador.mockReturnValueOnce(throwError(() => ({
      status: 409,
      error: { mensaje: 'El recurso no existe, no está en borrador o fue modificado por otra operación.' }
    })));
    await component.guardarFuncion();
    fixture.detectChanges();

    expect(component.error()).toBeNull();
    expect(component.conflictoConcurrencia()?.tipo).toBe('FUNCTION');
    expect(fixture.nativeElement.querySelector('[role="status"] button[aria-label="Recargar versión vigente"]')).not.toBeNull();
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({ title: 'La versión cambió', icon: 'warning' }));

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
    expect(notification.notify).not.toHaveBeenCalled();
  });

  it('N5-UX-CAT-UNICO: presenta una única biblioteca institucional (15 activos = 130 elementos), nombre como título, desambiguación humana de homónimos y sin apartado Información técnica', () => {
    const capturaSpec: Array<{ id: number; codigo: string; nombre: string; count: number; rev: number; rol: string | null }> = [
      { id: 26, codigo: 'MR_AREA_PRINCIPAL', nombre: 'Área principal', count: 22, rev: 1, rol: 'CAPTURA' },
      { id: 27, codigo: 'MR_AREA_RESPONSABLE', nombre: 'Área responsable', count: 35, rev: 1, rol: 'CAPTURA' },
      { id: 28, codigo: 'MR_AREA_CONSOLIDADA', nombre: 'Área consolidada', count: 1, rev: 1, rol: 'CAPTURA' },
      { id: 29, codigo: 'MR_TIPO_RIESGO', nombre: 'Tipo de riesgo', count: 12, rev: 1, rol: 'CAPTURA' },
      { id: 30, codigo: 'MR_FRECUENCIA_1_5', nombre: 'Frecuencia', count: 5, rev: 1, rol: 'CAPTURA' },
      { id: 31, codigo: 'MR_IMPACTO_1_5', nombre: 'Impacto', count: 5, rev: 1, rol: 'CAPTURA' },
      { id: 32, codigo: 'MR_REGIMEN_AFECTADO', nombre: 'Régimen afectado', count: 7, rev: 4, rol: 'CAPTURA' },
      { id: 33, codigo: 'MR_EFECTIVIDAD_CONTROLES', nombre: 'Escala de Efectividad de Controles', count: 6, rev: 1, rol: 'CAPTURA' },
      { id: 34, codigo: 'MR_RESPUESTA_RIESGO', nombre: 'Respuesta al riesgo', count: 4, rev: 1, rol: 'CAPTURA' },
      { id: 35, codigo: 'MON_ESTADO_RIESGO', nombre: 'Estado riesgo', count: 3, rev: 1, rol: 'MONITOREO' },
      { id: 36, codigo: 'MON_ESTADO_CONTROL', nombre: 'Estado control', count: 3, rev: 1, rol: 'MONITOREO' }
    ];
    const capturaMasters: CatalogoBibliotecaDto[] = capturaSpec.map((spec, idx) => ({
      id: spec.id,
      codigo: spec.codigo,
      nombre: spec.nombre,
      activo: true,
      version: 1,
      estado: 'LEGACY_REVIEW',
      hash: undefined,
      rolSemantico: null,
      elementos: Array.from({ length: spec.count }, (_, e) => ({
        id: 1000 + idx * 100 + e, codigo: String(e + 1), valor: `Valor ${e + 1}`, orden: e + 1, activo: true
      }))
    }));
    const escalas = ['Inexistente', 'Inefectivo', 'Razonable', 'Parcialmente Efectivo', 'Moderado', 'Alta Efectividad'];
    const nivelesRiesgo = ['Riesgo no significativo', 'Riesgo no significativo', 'Riesgo bajo', 'Riesgo bajo', 'Riesgo Medio', 'Riesgo Alto', 'Riesgo Alto', 'Riesgo Intolerable', 'Riesgo Intolerable'];
    const calculoMasters: CatalogoBibliotecaDto[] = [
      {
        id: 40, codigo: 'CAT_NIVEL_RIESGO', nombre: 'Nivel de Riesgo Canonico (1-9)', activo: true, version: 1, estado: 'LEGACY_REVIEW', rolSemantico: null,
        elementos: nivelesRiesgo.map((valor, i) => ({ id: 216 + i, codigo: String(i + 1), valor, orden: i + 1, activo: true }))
      },
      {
        id: 41, codigo: 'CAT_EFECTIVIDAD_ESCALA', nombre: 'Escala de Efectividad de Controles', activo: true, version: 1, estado: 'LEGACY_REVIEW', rolSemantico: null,
        elementos: escalas.map((valor, i) => ({ id: 225 + i, codigo: valor, valor, orden: i + 1, activo: true }))
      },
      {
        id: 42, codigo: 'CAT_EFECTIVIDAD_NIVEL', nombre: 'Nivel Numerico de Efectividad', activo: true, version: 1, estado: 'LEGACY_REVIEW', rolSemantico: null,
        elementos: escalas.map((codigo, i) => ({ id: 231 + i, codigo, valor: String(i), orden: i + 1, activo: true }))
      },
      {
        id: 43, codigo: 'CAT_EFECTIVIDAD_PORCENTAJE', nombre: 'Porcentaje de Efectividad', activo: true, version: 1, estado: 'LEGACY_REVIEW', rolSemantico: null,
        elementos: ['0', '0', '0.3', '0.5', '0.85', '0.9'].map((v, i) => ({ id: 237 + i, codigo: escalas[i], valor: v, orden: i + 1, activo: true }))
      }
    ];
    const inactivosMasters: CatalogoBibliotecaDto[] = [
      { id: 37, codigo: 'prue', nombre: 'Prueba 37', activo: false, version: 1, estado: 'LEGACY_REVIEW', rolSemantico: null, elementos: [{ id: 3001, codigo: 'X', valor: 'Prueba', orden: 1, activo: false }] },
      { id: 38, codigo: 'PRUE', nombre: 'Prueba 38', activo: false, version: 1, estado: 'LEGACY_REVIEW', rolSemantico: null, elementos: [{ id: 3002, codigo: 'X', valor: 'Prueba', orden: 1, activo: false }] },
      { id: 39, codigo: 'prueba', nombre: 'Prueba 39', activo: false, version: 1, estado: 'LEGACY_REVIEW', rolSemantico: null, elementos: [{ id: 3003, codigo: 'X', valor: 'Prueba', orden: 1, activo: false }] }
    ];
    const revisionesPersistidas: CatalogoBibliotecaDto[] = [
      ...capturaMasters.map((c, idx) => ({ ...c, version: capturaSpec[idx].rev, estado: 'PERSISTED', hash: 'b'.repeat(64), rolSemantico: capturaSpec[idx].rol })),
      ...calculoMasters.map(c => ({ ...c, version: 1, estado: 'PERSISTED', hash: 'c'.repeat(64), rolSemantico: 'CALCULO' }))
    ];
    const dependenciasCatalogo: DependenciaRecursoCalculoDto[] = calculoMasters.map((c, i) => ({
      tipo: 'CATALOG', codigo: c.codigo, versionId: c.id, version: 1, hash: 'c'.repeat(64), revisionCatalogoId: 18 + i, runtimeHash: 'd'.repeat(64)
    }));

    component.metodologia.set({
      versionFormularioId: 1, codigo: 'MATRIZ_RIESGOS_LAFT_V1', version: 1, secciones: [],
      catalogos: [
        { codigo: 'MR_FRECUENCIA_1_5', nombre: 'Frecuencia', elementos: [] },
        { codigo: 'MR_IMPACTO_1_5', nombre: 'Impacto', elementos: [] },
        { codigo: 'MR_NIVEL_RIESGO', nombre: 'Nivel Riesgo Snapshot', elementos: [] },
        { codigo: 'MR_RESPUESTA_RIESGO', nombre: 'Respuesta', elementos: [] }
      ],
      reglas: [{ codigo: 'CALCULO_VRI_VRR', version: '1.0', algoritmoId: 'MATRICES_VRI_ADITIVO_1_9' }]
    });
    catalogosService.matrices.mockReturnValueOnce(of([...capturaMasters, ...calculoMasters, ...inactivosMasters]));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(revisionesPersistidas));
    config.listarDependenciasPublicables.mockReturnValueOnce(of(dependenciasCatalogo));

    component.seleccionarTab('catalogos');
    fixture.detectChanges();

    const hostText = fixture.nativeElement.textContent as string;
    expect(hostText).toContain('Catálogos institucionales');
    expect(hostText).toContain('15 catálogos');
    expect(hostText).not.toContain('Captura y otros');
    expect(hostText).not.toContain('Biblioteca institucional persistida');
    expect(hostText).not.toContain('Catálogos centrales');
    expect(hostText).not.toContain('Información técnica');
    expect(hostText).not.toContain('Metodología vigente (MATRIZ_RIESGOS_LAFT_V1');

    expect(component.catalogosActivosCount()).toBe(15);
    expect(component.catalogosInactivosCount()).toBe(3);
    expect(component.catalogosFiltrados()).toHaveLength(15);
    expect(component.catalogosFiltrados().every(c => c.activo)).toBe(true);
    expect(component.catalogosFiltrados().some(c => c.codigo === 'MR_NIVEL_RIESGO')).toBe(false);
    expect(component.catalogosFiltrados().reduce((acc, c) => acc + c.elementosMaestro.length, 0)).toBe(130);
    expect(component.snapshotsSoloMetodologia()).toEqual(['MR_NIVEL_RIESGO']);
    expect(component.catalogosBiblioteca().find(c => c.codigo === 'MR_REGIMEN_AFECTADO')?.version).toBe(4);
    expect(component.catalogosBiblioteca().find(c => c.codigo === 'prue')?.version).toBeNull();
    expect(component.catalogosBiblioteca().find(c => c.codigo === 'prue')?.estadoRevision).toBeNull();

    // Los 4 de cálculo conservan internamente todos los metadatos técnicos sin exponerse como subcategorías visuales
    const calc = component.catalogosFiltrados().filter(c => c.rolSemantico === 'CALCULO');
    expect(calc.map(c => c.codigo).sort()).toEqual(['CAT_EFECTIVIDAD_ESCALA', 'CAT_EFECTIVIDAD_NIVEL', 'CAT_EFECTIVIDAD_PORCENTAJE', 'CAT_NIVEL_RIESGO']);
    expect(calc.reduce((acc, c) => acc + c.elementosMaestro.length, 0)).toBe(27);
    expect(calc.every(c => c.elegibleCalculo && c.revisionCatalogoId !== null && c.runtimeHash === 'd'.repeat(64) && c.discrepancia === null && !c.elementosRevisionDifieren)).toBe(true);

    // Homónimos de efectividad de controles se desambiguan con aclaración funcional derivada de rolSemantico, sin mostrar códigos
    const cardButtons = Array.from(fixture.nativeElement.querySelectorAll('.catalog-record')) as HTMLButtonElement[];
    expect(cardButtons).toHaveLength(15);
    const homonimos = cardButtons.filter(btn => btn.querySelector('strong')?.textContent?.trim() === 'Escala de Efectividad de Controles');
    expect(homonimos).toHaveLength(2);
    expect(homonimos.map(btn => btn.textContent).join(' ')).toContain('Opciones del formulario');
    expect(homonimos.map(btn => btn.textContent).join(' ')).toContain('Referencia de cálculo');
    expect(homonimos.map(btn => btn.textContent).join(' ')).not.toContain('MR_EFECTIVIDAD_CONTROLES');
    expect(homonimos.map(btn => btn.textContent).join(' ')).not.toContain('CAT_EFECTIVIDAD_ESCALA');

    // CAT_NOMBRE es el título principal y el detalle no incluye ningún apartado Información técnica ni códigos/hashes
    const nivelCard = cardButtons.find(btn => btn.getAttribute('aria-label') === 'Consultar catálogo Nivel de Riesgo Canonico (1-9)');
    expect(nivelCard).toBeDefined();
    expect(nivelCard!.querySelector('strong')?.textContent?.trim()).toBe('Nivel de Riesgo Canonico (1-9)');
    expect(nivelCard!.textContent).not.toContain('CAT_NIVEL_RIESGO');

    const catNivel = component.catalogosFiltrados().find(c => c.codigo === 'CAT_NIVEL_RIESGO')!;
    component.seleccionarCatalogo(catNivel);
    fixture.detectChanges();
    const detail = fixture.nativeElement.querySelector('.catalog-detail') as HTMLElement;
    expect(detail.querySelector('#catalogo-seleccionado-titulo')?.textContent?.trim()).toBe('Nivel de Riesgo Canonico (1-9)');
    expect(detail.textContent).toContain('Referencia');
    expect(detail.textContent).toContain('Riesgo Intolerable');
    expect(detail.textContent).not.toContain('Información técnica');
    expect(detail.textContent).not.toContain('CAT_NIVEL_RIESGO');
    expect(detail.textContent).not.toContain('CREV');
    expect(detail.textContent).not.toContain('c'.repeat(64));
    expect(detail.querySelector('#catalogo-info-tecnica')).toBeNull();

    // Un catálogo de captura usa numeración de orden y valores limpios
    const catResponsable = component.catalogosFiltrados().find(c => c.codigo === 'MR_AREA_RESPONSABLE')!;
    component.seleccionarCatalogo(catResponsable);
    fixture.detectChanges();
    expect(detail.querySelector('thead')?.textContent).toContain('#');
    expect(detail.querySelector('thead')?.textContent).not.toContain('Referencia');

    // Búsqueda sin acentos por nombre y por código técnico; limpia selección si sale del filtro
    component.actualizarBusquedaCatalogos('regimen');
    expect(component.catalogosFiltrados().map(c => c.codigo)).toEqual(['MR_REGIMEN_AFECTADO']);
    expect(component.catalogoSeleccionado()).toBeNull();
    component.actualizarBusquedaCatalogos('CAT_EFECTIVIDAD_PORCENTAJE');
    expect(component.catalogosFiltrados().map(c => c.codigo)).toEqual(['CAT_EFECTIVIDAD_PORCENTAJE']);
    component.actualizarBusquedaCatalogos('');

    // Inactivos visibles únicamente al activar "Incluir inactivos", marcados y sin mezclarse como activos
    component.cambiarIncluirCatalogosInactivos(true);
    fixture.detectChanges();
    expect(component.catalogosFiltrados()).toHaveLength(18);
    expect(component.catalogosFiltrados().filter(c => !c.activo)).toHaveLength(3);
    component.seleccionarCatalogo(component.catalogosFiltrados().find(c => c.codigo === 'prue')!);
    component.cambiarIncluirCatalogosInactivos(false);
    expect(component.catalogosFiltrados()).toHaveLength(15);
    expect(component.catalogoSeleccionado()).toBeNull();
  });

  it('N5-UX-DEPURACION: depura jerga técnica en Fórmulas, Funciones, Parámetros y Reglas de cálculo manteniendo tipos en español y ficha funcional verificada', () => {
    component.formulas.set([{
      id: 1,
      codigo: 'F01_VALOR_RIESGO_INHERENTE',
      nombre: 'Valor del riesgo inherente',
      descripcion: 'Traducción semántica segura de Matriz Consolidada!L2.',
      estado: 'ACTIVE',
      versionRow: 1
    }]);
    config.listarFormulaVersiones.mockReturnValueOnce(of([
      { id: 101, formulaId: 1, version: 1, expresion: 'frecuencia + impacto', tipoResultado: 'DECIMAL', estado: 'PUBLISHED', hash: 'a'.repeat(64), versionRow: 1 }
    ]));
    component.seleccionarFormula(component.formulas()[0]);
    fixture.detectChanges();
    let text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Valor del riesgo inherente');
    expect(text).toContain('Decimal');
    expect(text).not.toContain('F01_VALOR_RIESGO_INHERENTE');
    expect(text).not.toContain('Traducción semántica segura');
    expect(text).not.toContain('Matriz Consolidada!L2');
    expect(text).not.toContain('Sin descripción registrada');
    expect(text).not.toContain('aaaaaaaaaa');

    component.funciones.set([{
      id: 2, codigo: 'MAX', nombre: 'MAX', descripcion: 'Función nativa allowlist', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1
    }]);
    config.listarFuncionVersiones.mockReturnValueOnce(of([
      { id: 201, funcionId: 2, version: 1, tipo: 'NATIVE', tipoResultado: 'DECIMAL', handlerKey: 'MAX_V1', minArity: 1, maxArity: null, estado: 'PUBLISHED', hash: 'b'.repeat(64), versionRow: 1 }
    ]));
    component.seleccionarTab('funciones');
    component.seleccionarFuncion(component.funciones()[0]);
    fixture.detectChanges();
    text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Máximo (MAX)');
    expect(text).toContain('Nativa');
    expect(text).not.toContain('allowlist');
    expect(text).not.toContain('MAX_V1');
    expect(text).not.toContain('DSL');

    component.parametros.set([{
      id: 3, codigo: 'PESO_CONTROL_PREVENTIVO', nombre: 'Peso de control preventivo', descripcion: 'Ponderación institucional del control preventivo.', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1
    }]);
    config.listarParametroVersiones.mockReturnValueOnce(of([
      { id: 301, parametroId: 3, version: 1, tipo: 'DECIMAL', valorDecimal: 0.7, estado: 'PUBLISHED', hash: 'c'.repeat(64), versionRow: 1 }
    ]));
    component.seleccionarTab('parametros');
    component.seleccionarParametro(component.parametros()[0]);
    fixture.detectChanges();
    text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Peso de control preventivo');
    expect(text).toContain('Decimal');
    expect(text).not.toContain('PESO_CONTROL_PREVENTIVO');
    expect(text).not.toContain('Tipo base');

    component.metodologia.set({
      versionFormularioId: 1,
      codigo: 'MATRIZ_RIESGOS_LAFT_V1',
      version: 1,
      secciones: [],
      catalogos: [],
      reglas: [{ codigo: 'CALCULO_VRI_VRR', version: '1.0', algoritmoId: 'MATRICES_VRI_ADITIVO_1_9' }]
    });
    component.seleccionarTab('reglas');
    fixture.detectChanges();
    text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Cálculo del riesgo inherente y residual');
    expect(text).toContain('Matriz de Riesgos LA/FT');
    expect(text).toContain('Escala aditiva de riesgo (1 a 9)');
    expect(text).not.toContain('CALCULO_VRI_VRR');
    expect(text).not.toContain('MATRICES_VRI_ADITIVO_1_9');
    expect(text).not.toContain('MATRIZ_RIESGOS_LAFT_V1');
    expect(text).not.toContain('IDENTIDAD DE REGLA');
  });

  it('A05-R5-REVISION-ACTIVOS: no marca Revisar por inactivos, pero detecta diferencias verdaderas de datos y hashes', () => {
    const hash = 'b'.repeat(64);
    const maestro: CatalogoBibliotecaDto = {
      id: 44, codigo: 'CAT_PRUEBA_NIVEL5', nombre: 'Catálogo de prueba Nivel 5',
      activo: true, version: 1, estado: 'APPROVED', hash, rolSemantico: 'CALCULO',
      elementos: [
        { id: 41, codigo: 'A', valor: 'Opción A', orden: 1, activo: true },
        { id: 42, codigo: 'B', valor: 'Opción B', orden: 2, activo: true },
        { id: 43, codigo: 'C', valor: 'Opción C', orden: 3, activo: true },
        { id: 44, codigo: 'E', valor: 'Opción E', orden: 4, activo: false }
      ]
    };
    // El snapshot inmutable se construye sólo con activos y usa CREV_VERSION=5;
    // el maestro conserva CAT_VERSION=1 tras los cambios administrativos.
    const revision: CatalogoBibliotecaDto = {
      ...maestro, version: 5, elementos: maestro.elementos.filter(item => item.activo)
    };
    const cargar = (rev: CatalogoBibliotecaDto, depHash = hash) => {
      catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({
        flujoGobernadoDisponible: true, catalogos: [maestro]
      }));
      catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([rev]));
      config.listarDependenciasPublicables.mockReturnValueOnce(of([{
        tipo: 'CATALOG', codigo: maestro.codigo, versionId: maestro.id, version: 5,
        hash: depHash, revisionCatalogoId: 78, runtimeHash: 'c'.repeat(64)
      }]));
      component.cargarCatalogosBiblioteca(44);
      fixture.detectChanges();
      return component.catalogosBiblioteca()[0];
    };
    component.seleccionarTab('catalogos');
    const limpio = cargar(revision);
    expect(limpio.version).toBe(1);
    expect(limpio.elementosMaestro).toHaveLength(4);
    expect(limpio.elementosRevision).toHaveLength(3);
    expect(limpio.elementosRevisionDifieren).toBe(false);
    expect(limpio.discrepancia).toBeNull();
    expect(limpio.elegibleCalculo).toBe(true);
    expect(fixture.nativeElement.querySelector('.catalog-detail [role="alert"]')).toBeNull();
    expect((fixture.nativeElement.textContent as string)).not.toContain('Valores de la revisión persistida');

    // Una diferencia real en el valor de un elemento ACTIVO sigue siendo un bloqueo.
    const revisionAdulterada: CatalogoBibliotecaDto = {
      ...revision, elementos: revision.elementos.map(item =>
        item.codigo === 'B' ? { ...item, valor: 'Valor incompatible' } : item)
    };
    const distinto = cargar(revisionAdulterada);
    expect(distinto.elementosRevisionDifieren).toBe(true);
    expect(distinto.discrepancia).toContain('Los elementos actuales del maestro difieren');
    expect(distinto.elegibleCalculo).toBe(false);
    expect(fixture.nativeElement.querySelector('.catalog-detail [role="alert"]')?.textContent)
      .toContain('diferencia en la verificación');
    expect(fixture.nativeElement.textContent).toContain('Valores de la revisión persistida');

    // No ocultar un snapshot indebido que incluya elementos marcados inactivos.
    const snapshotInvalido = cargar({ ...revision, elementos: maestro.elementos });
    expect(snapshotInvalido.elementosRevisionDifieren).toBe(true);
    expect(snapshotInvalido.elegibleCalculo).toBe(false);

    // Hash de dependencia discrepante: permanecer fail-closed aunque los activos coincidan.
    const hashIncompatible = cargar(revision, 'f'.repeat(64));
    expect(hashIncompatible.elementosRevisionDifieren).toBe(false);
    expect(hashIncompatible.discrepancia).toContain('Hash de dependencia difiere');
    expect(hashIncompatible.elegibleCalculo).toBe(false);

    // La conciliación del catálogo no modifica Fórmulas, Funciones ni Parámetros.
    expect(component.formulas().map(item => item.codigo)).toEqual(['F_TOTAL']);
    expect(component.funciones().map(item => item.codigo)).toEqual(['IF']);
    expect(component.parametros().map(item => item.codigo)).toEqual(['LIMITE']);
  });

  it('N5-P28-VISTA: bloquea elegibilidad ante falla de revisiones con dependencia presente, duplicados, discrepancia de hash/rol/elementos/nombre y falla total', () => {
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(throwError(() => ({ status: 500, error: { mensaje: 'Falla de lectura en biblioteca Oracle' } })));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(throwError(() => new Error('Falla de lectura de revisiones')));
    component.seleccionarTab('catalogos');
    fixture.detectChanges();

    expect(component.catalogosError()).toContain('Falla de lectura en biblioteca Oracle');
    expect(component.catalogosBiblioteca()).toEqual([]);
    expect(catalogosService.matrices).not.toHaveBeenCalledWith(true, 'local');
    expect(fixture.nativeElement.querySelector('[role="alert"] button[aria-label="Reintentar carga de catálogos"]')).not.toBeNull();

    // El fallback administrativo exitoso se verifica de forma aislada y no comparte la cola anterior.
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(throwError(() => ({ status: 409, error: { mensaje: 'BasePersisted: solo lectura' } })));
    catalogosService.matrices.mockReturnValueOnce(of(catalogosDefault));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    component.cargarCatalogosBiblioteca();
    fixture.detectChanges();
    expect(component.catalogosError()).toBeNull();
    expect(component.catalogosBiblioteca()).toHaveLength(1);

    // Falla de lectura de revisiones CON dependencia presente -> NO puede marcarse elegible
    component.metodologia.set(null);
    catalogosService.matrices.mockReturnValueOnce(of(catalogosDefault));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(throwError(() => new Error('Timeout revisiones')));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([{
      tipo: 'CATALOG', codigo: 'CAT_RIESGO', versionId: 100, version: 1, hash: 'a'.repeat(64), revisionCatalogoId: 77, runtimeHash: 'e'.repeat(64)
    }]));
    component.cargarCatalogosBiblioteca();
    fixture.detectChanges();

    expect(component.catalogosError()).toBeNull();
    expect(component.catalogosAdvertencia()).toContain('No se pudo verificar completamente');
    expect(component.catalogosBiblioteca()[0].elegibleCalculo).toBe(false);
    expect(component.catalogosBiblioteca()[0].revisionCatalogoId).toBeNull();

    // Discrepancia de hash, rol y elementos entre maestro y revisión bloquea elegibilidad y alerta sin jerga técnica ni bloque Información técnica
    catalogosService.matrices.mockReturnValueOnce(of(catalogosDefault));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([{
      ...catalogosDefault[0], hash: 'a'.repeat(64), version: 1, rolSemantico: 'CAPTURA',
      elementos: [{ id: 0, codigo: 'OTRO', valor: 'Distinto', orden: 1, activo: true }]
    }]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([{
      tipo: 'CATALOG', codigo: 'CAT_RIESGO', versionId: 100, version: 1, hash: 'f'.repeat(64), revisionCatalogoId: 77, runtimeHash: 'e'.repeat(64)
    }]));
    component.cargarCatalogosBiblioteca();
    component.seleccionarCatalogo(component.catalogosBiblioteca()[0]);
    fixture.detectChanges();

    expect(component.catalogosBiblioteca()[0].discrepancia).toContain('Hash de dependencia difiere');
    expect(component.catalogosBiblioteca()[0].discrepancia).toContain('Rol semántico del maestro');
    expect(component.catalogosBiblioteca()[0].elementosRevisionDifieren).toBe(true);
    expect(component.catalogosBiblioteca()[0].elegibleCalculo).toBe(false);
    const alertText = fixture.nativeElement.querySelector('.catalog-detail [role="alert"]')?.textContent ?? '';
    expect(alertText).toContain('diferencia en la verificación de este catálogo');
    expect(fixture.nativeElement.querySelector('#catalogo-info-tecnica')).toBeNull();

    // Duplicados en revisiones reportan discrepancia explícita sin merge arbitrario
    catalogosService.matrices.mockReturnValueOnce(of(catalogosDefault));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([catalogosDefault[0], { ...catalogosDefault[0], hash: 'b'.repeat(64) }]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([{
      tipo: 'CATALOG', codigo: 'CAT_RIESGO', versionId: 100, version: 1, hash: 'a'.repeat(64), revisionCatalogoId: 77, runtimeHash: 'e'.repeat(64)
    }]));
    component.cargarCatalogosBiblioteca();
    expect(component.catalogosBiblioteca()[0].discrepancia).toContain('múltiples revisiones');
    expect(component.catalogosBiblioteca()[0].elegibleCalculo).toBe(false);

    // Maestro sin CAT_NOMBRE reporta anomalía sin inventar etiqueta
    catalogosService.matrices.mockReturnValueOnce(of([{ ...catalogosDefault[0], nombre: '   ' }]));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    component.cargarCatalogosBiblioteca();
    expect(component.catalogosBiblioteca()[0].nombreValido).toBe(false);
    expect(component.catalogosBiblioteca()[0].discrepancia).toContain('CAT_NOMBRE');
  });

  it('N5-CAT-GESTOR: distingue BasePersisted (solo lectura) de Governed (ciclo completo, cancelación sin escritura, rechazo de false y bloqueo fail-closed)', async () => {
    // 1. BasePersisted: solo consulta institucional, sin botón crear
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({
      flujoGobernadoDisponible: false,
      catalogos: catalogosDefault
    }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    component.seleccionarTab('catalogos');
    component.cargarCatalogosBiblioteca();
    fixture.detectChanges();

    expect(component.flujoCatalogosGobernado()).toBe(false);
    expect(fixture.nativeElement.querySelector('[data-catalog-readonly-notice]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('button[aria-label="Nuevo catálogo"]')).toBeNull();

    // 2. Governed: crear borrador y verificar visibilidad aunque "Incluir inactivos" esté desactivado
    const draftV1: CatalogoBibliotecaDto = {
      id: 200, codigo: 'MR_CANAL_UAT', nombre: 'Canales de atención', activo: false,
      version: 1, estado: 'DRAFT', rolSemantico: 'CAPTURA',
      elementos: [
        { id: 301, codigo: 'WEB', valor: 'Portal web', orden: 1, activo: true },
        { id: 302, codigo: 'VENT', valor: 'Ventanilla', orden: 2, activo: true }
      ]
    };
    const inReviewV1: CatalogoBibliotecaDto = { ...draftV1, estado: 'IN_REVIEW', revisionToken: 'b'.repeat(64) };
    const approvedV1: CatalogoBibliotecaDto = { ...draftV1, activo: true, estado: 'APPROVED', hash: 'a'.repeat(64) };
    const draftV2: CatalogoBibliotecaDto = { ...draftV1, id: 201, version: 2, activo: false, estado: 'DRAFT', nombre: 'Canales v2' };

    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: catalogosDefault }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    component.cargarCatalogosBiblioteca();
    fixture.detectChanges();

    expect(component.flujoCatalogosGobernado()).toBe(true);
    expect(fixture.nativeElement.querySelector('button[aria-label="Nuevo catálogo"]')).not.toBeNull();

    // Cancelar creación no invoca escritura
    catalogosService.crearMatriz.mockClear();
    component.prepararNuevoCatalogo();
    component.catalogoForm.codigo = 'MR_CANCELADO';
    component.catalogoForm.nombre = 'Cancelado';
    await component.cancelarEdicionCatalogo();
    expect(catalogosService.crearMatriz).not.toHaveBeenCalled();

    // Crear borrador gobernado
    component.prepararNuevoCatalogo();
    component.catalogoForm.codigo = 'MR_CANAL_UAT';
    component.catalogoForm.nombre = 'Canales de atención';
    component.catalogoForm.rolSemantico = 'CAPTURA';
    catalogosService.crearMatriz.mockReturnValueOnce(of(200));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [...catalogosDefault, draftV1] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    await component.guardarCatalogo();

    expect(catalogosService.crearMatriz).toHaveBeenCalledWith('MR_CANAL_UAT', 'Canales de atención', 'CAPTURA', expect.any(Object));
    expect(component.incluirCatalogosInactivos()).toBe(false);
    expect(component.catalogosFiltrados().some(c => c.id === 200 && c.estadoCodigo === 'DRAFT')).toBe(true);
    expect(component.catalogoSeleccionado()?.id).toBe(200);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({
      title: 'Operación completada',
      message: 'Borrador de catálogo creado correctamente.',
      icon: 'success'
    }));

    // A05-R5: editar cabecera no debe escribir en el endpoint legado ni crear una versión.
    // Guardar la cabecera en el editor solo deja cambios pendientes para el batch transaccional.
    notification.notify.mockClear();
    component.editarCatalogoBorrador();
    component.catalogoForm.nombre = 'Canales editados';
    await component.guardarCatalogo();
    expect(catalogosService.actualizarMatriz).not.toHaveBeenCalled();
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
    expect(catalogosService.guardarCambiosMatriz).not.toHaveBeenCalled();
    expect(component.catalogoTieneCambiosPendientesLocales()).toBe(true);
    expect(component.catalogoNombreVisibleActual(component.catalogoSeleccionado()!)).toBe('Canales editados');
    expect(notification.notify).not.toHaveBeenCalled();
    // Descartar cambios de la cabecera restaura el estado anterior sin solicitudes.
    confirmation.confirmThreeActions.mockResolvedValueOnce('deny');
    await component.cerrarDetalleCatalogo();
    expect(component.catalogoSeleccionado()).toBeNull();
    expect(catalogosService.guardarCambiosMatriz).not.toHaveBeenCalled();
    await component.seleccionarCatalogo(component.catalogosBiblioteca().find(item => item.id === 200)!);
    expect(component.catalogoNombreVisibleActual(component.catalogoSeleccionado()!)).toBe('Canales de atención');

    // Agregar elemento, reordenar y desactivar localmente -> un único guardado transaccional (A05-R5)
    component.prepararNuevoElementoCatalogo();
    component.elementoCatalogoForm = { codigo: 'APP', valor: 'Aplicación móvil', orden: 3, activo: true };
    component.guardarElementoCatalogo();
    expect(catalogosService.crearElemento).not.toHaveBeenCalled();

    component.reordenarElementoCatalogo(draftV1.elementos[0], 1);
    expect(catalogosService.reordenarElementos).not.toHaveBeenCalled();

    component.alternarEstadoElementoCatalogo(draftV1.elementos[1]);
    expect(catalogosService.actualizarElemento).not.toHaveBeenCalled();
    expect(component.catalogoTieneCambiosPendientesLocales()).toBe(true);

    catalogosService.guardarCambiosMatriz.mockReturnValueOnce(of(draftV1));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [...catalogosDefault, draftV1] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    const batchOk = await component.guardarCambiosCatalogoPendientes();
    expect(batchOk).toBe(true);
    expect(catalogosService.guardarCambiosMatriz).toHaveBeenCalledWith(200, expect.objectContaining({
      elementos: expect.arrayContaining([
        expect.objectContaining({ codigo: 'APP', valor: 'Aplicación móvil', orden: 3, activo: true })
      ])
    }), expect.any(Object));
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();

    // Enviar a revisión -> Aprobar -> Crear nueva versión v2 (conserva v1)
    catalogosService.enviarRevisionMatriz.mockReturnValueOnce(of(true));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [...catalogosDefault, inReviewV1] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    await component.enviarCatalogoARevision();
    expect(catalogosService.enviarRevisionMatriz).toHaveBeenCalledWith(200, expect.any(String), expect.any(Object));
    expect(component.catalogoSeleccionado()?.estadoCodigo).toBe('IN_REVIEW');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('button[aria-label="Devolver catálogo a borrador"]')).not.toBeNull();
    confirmation.confirm.mockResolvedValueOnce(false);
    await component.devolverCatalogoABorrador();
    expect(catalogosService.devolverBorradorMatriz).not.toHaveBeenCalled();
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [...catalogosDefault, draftV1] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    await component.devolverCatalogoABorrador();
    expect(catalogosService.devolverBorradorMatriz).toHaveBeenCalledWith(200, expect.any(String), expect.any(Object), 1, 'b'.repeat(64));
    expect(component.catalogoSeleccionado()?.id).toBe(200);
    expect(component.catalogoSeleccionado()?.estadoCodigo).toBe('DRAFT');
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [...catalogosDefault, inReviewV1] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    await component.enviarCatalogoARevision();
    expect(component.catalogoSeleccionado()?.estadoCodigo).toBe('IN_REVIEW');

    catalogosService.aprobarMatriz.mockReturnValueOnce(of(true));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [...catalogosDefault, approvedV1] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([...catalogosDefault, approvedV1]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    await component.aprobarCatalogo();
    expect(catalogosService.aprobarMatriz).toHaveBeenCalledWith(200, expect.any(String), expect.any(Object));
    expect(component.catalogoSeleccionado()?.estadoCodigo).toBe('APPROVED');

    catalogosService.crearVersionMatriz.mockReturnValueOnce(of(201));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [...catalogosDefault, approvedV1, draftV2] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([...catalogosDefault, approvedV1]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    await component.crearVersionCatalogo();
    expect(catalogosService.crearVersionMatriz).toHaveBeenCalledWith(200, expect.any(Object));
    expect(component.versionesCatalogoSeleccionado().map(v => v.id)).toEqual([201, 200]);

    // Retiro lógico sólo aplica a una revisión publicada; la versión DRAFT recién creada permanece protegida.
    const approvedForRetirement = component.catalogosBiblioteca().find(item => item.id === 200);
    if (!approvedForRetirement) throw new Error('No se normalizó la revisión aprobada requerida para probar el retiro.');
    expect(component.catalogoAdmiteRetiro(approvedForRetirement)).toBe(true);
    expect(component.catalogoAdmiteRetiro(component.catalogosBiblioteca().find(item => item.id === 201) ?? null)).toBe(false);
    await component.seleccionarCatalogo(approvedForRetirement);

    // Error de recarga post-escritura del retiro aprobado -> bloquea escritura fail-closed
    catalogosService.retirarMatriz.mockReturnValueOnce(of(true));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(throwError(() => new Error('Timeout Oracle')));
    await component.retirarCatalogo();
    expect(catalogosService.retirarMatriz).toHaveBeenCalledWith(200, expect.any(String), expect.any(Object));
    expect(component.catalogosEscrituraBloqueada()).toBe(true);
    expect(component.catalogosError()).toBe('La biblioteca no está verificada y la edición está bloqueada. Use Reintentar para volver a cargarla.');
    expect(component.catalogosError()).not.toContain('Timeout Oracle');
  });

  it('A05-R5: edita catálogo vigente en memoria sin auto-versionar, reordena sin confirmaciones, guarda en bloque y protege cambios pendientes con 3 acciones', async () => {
    const approved: CatalogoBibliotecaDto = {
      id: 510, codigo: 'CAT_VIGENTE', nombre: 'Catálogo vigente', activo: true, version: 1, estado: 'APPROVED', hash: 'b'.repeat(64), rolSemantico: 'CAPTURA',
      elementos: [
        { id: 511, codigo: 'A', valor: 'Primero', orden: 1, activo: true },
        { id: 512, codigo: 'B', valor: 'Segundo', orden: 2, activo: true }
      ]
    };
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [approved] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([approved]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    component.cargarCatalogosBiblioteca(510);
    expect(component.catalogoSeleccionado()?.id).toBe(510);

    // 1. Reordenar sin confirmaciones ni peticiones HTTP
    confirmation.confirm.mockClear();
    confirmation.confirmThreeActions.mockClear();
    catalogosService.crearVersionMatriz.mockClear();
    component.reordenarElementoCatalogo(approved.elementos[0], 1);
    expect(confirmation.confirm).not.toHaveBeenCalled();
    expect(confirmation.confirmThreeActions).not.toHaveBeenCalled();
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
    expect(catalogosService.reordenarElementos).not.toHaveBeenCalled();
    expect(component.catalogoElementosVisibles(component.catalogoSeleccionado()!).map(e => [e.codigo, e.orden])).toEqual([['B', 1], ['A', 2]]);
    expect(component.catalogoTieneCambiosPendientesLocales()).toBe(true);

    // 2. Alternar estado sin HTTP inmediato
    component.alternarEstadoElementoCatalogo(approved.elementos[1]);
    expect(catalogosService.actualizarElemento).not.toHaveBeenCalled();
    expect(component.catalogoElementosVisibles(component.catalogoSeleccionado()!)[0].activo).toBe(false);

    // 3. Descartar cambios restaura orden y estado exactos sin escrituras
    component.descartarCambiosCatalogoPendientes();
    expect(component.catalogoTieneCambiosPendientesLocales()).toBe(false);
    expect(component.catalogoElementosVisibles(component.catalogoSeleccionado()!).map(e => [e.codigo, e.orden, e.activo]))
      .toEqual([['A', 1, true], ['B', 2, true]]);

    // 4. Editar elemento + reordenar + intentar salir -> 'confirm' guarda todo junto y cierra solo tras recarga autoritativa
    component.editarElementoCatalogo(approved.elementos[0]);
    component.elementoCatalogoForm.valor = 'Actualizado';
    component.guardarElementoCatalogo();
    component.reordenarElementoCatalogo(approved.elementos[0], 1);
    const persistedDirect: CatalogoBibliotecaDto = {
      ...approved,
      elementos: [
        { id: 512, codigo: 'B', valor: 'Segundo', orden: 1, activo: true },
        { id: 511, codigo: 'A', valor: 'Actualizado', orden: 2, activo: true }
      ]
    };
    catalogosService.guardarCambiosMatriz.mockReturnValueOnce(of(persistedDirect));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({ flujoGobernadoDisponible: true, catalogos: [persistedDirect] }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([persistedDirect]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    confirmation.confirmThreeActions.mockResolvedValueOnce('confirm');
    await component.cerrarDetalleCatalogo();
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
    expect(catalogosService.guardarCambiosMatriz).toHaveBeenCalledWith(510, expect.objectContaining({
      versionEsperada: 1,
      elementos: [
        expect.objectContaining({ id: 512, codigo: 'B', orden: 1 }),
        expect.objectContaining({ id: 511, codigo: 'A', valor: 'Actualizado', orden: 2 })
      ]
    }), expect.any(Object));
    expect(component.catalogoSeleccionado()).toBeNull();

    // Conservar contrato de parámetro DRAFT
    const parametro: ParametroDto = { id: 3, codigo: 'LIMITE', nombre: 'Límite', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1, descripcion: 'Maestro' };
    const draftVersion: ParametroVersionDto = { id: 530, parametroId: 3, version: 2, tipo: 'BOOLEAN', valorEntero: null, valorDecimal: null, valorBooleano: false, valorTexto: null, valorFecha: null, estado: 'DRAFT', hash: 'c'.repeat(64), versionRow: 4 };
    component.seleccionarParametro(parametro);
    component.parametroVersiones.set([draftVersion]);
    component.prepararVersionParametro();
    expect(component.parametroForm).toEqual({ codigo: 'LIMITE', nombre: 'Límite', descripcion: 'Maestro', tipo: 'BOOLEAN', valorEntero: null, valorDecimal: null, valorBooleano: false, valorTexto: '', valorFecha: '' });
    expect(component.parametroVersionEditando()?.id).toBe(530);
    expect(component.modoParametro()).toBe('edit');
  });

  it('A05-R5-REGRESION: una revisión administrativa v2 conserva CAT_VERSION v1 y permite guardar nuevamente', async () => {
    const maestro: CatalogoBibliotecaDto = {
      id: 44, codigo: 'CAT_PRUEBA_NIVEL5', nombre: 'Catálogo de prueba Nivel 5',
      activo: true, version: 1, estado: 'APPROVED', hash: 'b'.repeat(64),
      rolSemantico: 'CAPTURA', revisionToken: 'revision-token-vigente-2',
      elementos: [
        { id: 92, codigo: 'B', valor: 'Opción B', orden: 1, activo: true },
        { id: 91, codigo: 'A', valor: 'Opción A', orden: 2, activo: true }
      ]
    };
    // La lectura de biblioteca devuelve la última CREV_VERSION=2, pero NO equivale a CAT_VERSION=1.
    const revisionPersistida: CatalogoBibliotecaDto = { ...maestro, version: 2 };
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({
      flujoGobernadoDisponible: true, catalogos: [maestro]
    }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([revisionPersistida]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    component.cargarCatalogosBiblioteca(44);

    const seleccionado = component.catalogoSeleccionado();
    expect(seleccionado?.version).toBe(1);
    expect(seleccionado?.revisionToken).toBe('revision-token-vigente-2');

    // Opción B ya ocupa el primer lugar; subir B no modifica nada.
    // Subimos la segunda opción (A) para verificar un reordenamiento real B,A -> A,B.
    expect(component.catalogoElementosVisibles(seleccionado!).map(el => el.codigo)).toEqual(['B', 'A']);
    component.reordenarElementoCatalogo(maestro.elementos[1], -1);
    expect(component.catalogoElementosVisibles(seleccionado!).map(el => [el.codigo, el.orden])).toEqual([['A', 1], ['B', 2]]);
    expect(component.catalogoTieneCambiosPendientesLocales()).toBe(true);
    catalogosService.guardarCambiosMatriz.mockReturnValueOnce(of({
      ...maestro, elementos: [
        { id: 91, codigo: 'A', valor: 'Opción A', orden: 1, activo: true },
        { id: 92, codigo: 'B', valor: 'Opción B', orden: 2, activo: true }
      ]
    }));
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({
      flujoGobernadoDisponible: true, catalogos: [{
        ...maestro, revisionToken: 'revision-token-vigente-3', elementos: [
          { id: 91, codigo: 'A', valor: 'Opción A', orden: 1, activo: true },
          { id: 92, codigo: 'B', valor: 'Opción B', orden: 2, activo: true }
        ]
      }]
    }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([{
      ...revisionPersistida, version: 3, elementos: [
        { id: 91, codigo: 'A', valor: 'Opción A', orden: 1, activo: true },
        { id: 92, codigo: 'B', valor: 'Opción B', orden: 2, activo: true }
      ]
    }]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));
    expect(await component.guardarCambiosCatalogoPendientes()).toBe(true);
    expect(catalogosService.guardarCambiosMatriz).toHaveBeenCalledWith(44, expect.objectContaining({
      versionEsperada: 1,
      revisionTokenEsperado: 'revision-token-vigente-2'
    }), expect.any(Object));
    expect(component.catalogoSeleccionado()?.version).toBe(1);
    expect(component.catalogoSeleccionado()?.revisionToken).toBe('revision-token-vigente-3');
    expect(catalogosService.crearVersionMatriz).not.toHaveBeenCalled();
  });

  it('N5-CAT-CONTADOR: catalogoPosicion y catalogosContadorTexto son coherentes con versiones agrupadas, pendientes DRAFT y búsqueda activa', () => {
    const aprobadoV1: CatalogoBibliotecaDto = {
      id: 401,
      codigo: 'MR_CANAL',
      nombre: 'Canales de atención',
      activo: true,
      version: 1,
      estado: 'APPROVED',
      hash: 'a'.repeat(64),
      rolSemantico: 'CAPTURA',
      elementos: [{ id: 1, codigo: 'WEB', valor: 'Web', orden: 1, activo: true }]
    };
    const borradorV2: CatalogoBibliotecaDto = {
      id: 402,
      codigo: 'MR_CANAL',
      nombre: 'Canales de atención',
      activo: false,
      version: 2,
      estado: 'DRAFT',
      rolSemantico: 'CAPTURA',
      elementos: [{ id: 2, codigo: 'WEB', valor: 'Web', orden: 1, activo: true }]
    };
    const pendienteB: CatalogoBibliotecaDto = {
      id: 403,
      codigo: 'MR_SEGMENTO_B',
      nombre: 'Segmento pendiente',
      activo: false,
      version: 1,
      estado: 'DRAFT',
      rolSemantico: 'CAPTURA',
      elementos: [{ id: 3, codigo: 'SEG1', valor: 'Segmento 1', orden: 1, activo: true }]
    };

    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(of({
      flujoGobernadoDisponible: true,
      catalogos: [aprobadoV1, borradorV2, pendienteB]
    }));
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of([aprobadoV1]));
    config.listarDependenciasPublicables.mockReturnValueOnce(of([]));

    component.seleccionarTab('catalogos');
    fixture.detectChanges();

    // Sin selección: 2 catálogos lógicos (MR_CANAL agrupado v1+v2 + MR_SEGMENTO_B pendiente)
    expect(component.catalogoSeleccionado()).toBeNull();
    expect(component.catalogosFiltrados()).toHaveLength(2);
    expect(component.catalogoPosicion()).toBe('2 catálogos');

    // Con búsqueda activa sobre el pendiente: 1 de 2 catálogos (nunca 1 de 1 ni 1 de 3)
    component.actualizarBusquedaCatalogos('segmento');
    expect(component.catalogosFiltrados().map(c => c.codigo)).toEqual(['MR_SEGMENTO_B']);
    expect(component.catalogoPosicion()).toBe('1 de 2 catálogos');

    // Sin filtro y con selección: muestra posición exacta 1 de 2 -> 2 de 2
    component.actualizarBusquedaCatalogos('');
    component.seleccionarCatalogo(component.catalogosFiltrados()[0]);
    expect(component.catalogoPosicion()).toBe('1 de 2');
    component.navegarCatalogo(1);
    expect(component.catalogoPosicion()).toBe('2 de 2');
  });

  it('permite consultar y gestionar la biblioteca asignada sin rol administrativo, reservando aprobación y publicación', () => {
    fixture.destroy();
    vi.clearAllMocks();
    auth.tieneRol.mockReturnValue(false);
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));
    fixture = TestBed.createComponent(ConfiguracionCalculoComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    vi.clearAllMocks();
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));

    component.cargarCatalogosBiblioteca();

    expect(catalogosService.bibliotecaAdministracion).toHaveBeenCalledTimes(1);
    expect(catalogosService.matrices).not.toHaveBeenCalledWith(true, 'local');
    expect(config.listarDependenciasPublicables).toHaveBeenCalledTimes(1);
    expect(component.catalogosBiblioteca().map(catalogo => catalogo.codigo)).toEqual(['CAT_RIESGO']);
    expect(component.flujoCatalogosGobernado()).toBe(false);
    expect(component.esAdministrador()).toBe(false);
  });

  it('permite solicitar activación ordinaria de recursos sin rol y conserva la gobernanza de publicación', async () => {
    auth.tieneRol.mockReturnValue(false);
    const formula: FormulaDto = { id: 31, codigo: 'F_INACTIVA', nombre: 'Fórmula', estado: 'INACTIVE', versionRow: 2 };
    const funcion: FuncionDto = { id: 32, codigo: 'FN_INACTIVA', nombre: 'Función', categoria: 'CALCULO', estado: 'INACTIVE', versionRow: 2 };
    const parametro: ParametroDto = { id: 33, codigo: 'P_INACTIVO', nombre: 'Parámetro', tipo: 'DECIMAL', estado: 'INACTIVE', versionRow: 2 };

    component.formulas.set([formula]);
    component.seleccionarTab('formulas');
    component.seleccionarFormula(formula);
    fixture.detectChanges();
    expect((fixture.nativeElement.querySelector('button[aria-label="Activar fórmula"]') as HTMLButtonElement).disabled).toBe(false);
    await component.cambiarEstadoFormula(formula, 'ACTIVE');
    expect(config.cambiarEstadoFormula).toHaveBeenCalledWith(formula.id, { estado: 'ACTIVE', versionRow: formula.versionRow });

    component.funciones.set([funcion]);
    component.seleccionarTab('funciones');
    component.seleccionarFuncion(funcion);
    fixture.detectChanges();
    expect((fixture.nativeElement.querySelector('button[aria-label="Activar función"]') as HTMLButtonElement).disabled).toBe(false);
    await component.cambiarEstadoFuncion(funcion, 'ACTIVE');
    expect(config.cambiarEstadoFuncion).toHaveBeenCalledWith(funcion.id, { estado: 'ACTIVE', versionRow: funcion.versionRow });

    component.parametros.set([parametro]);
    component.seleccionarTab('parametros');
    component.seleccionarParametro(parametro);
    fixture.detectChanges();
    expect((fixture.nativeElement.querySelector('button[aria-label="Activar parámetro"]') as HTMLButtonElement).disabled).toBe(false);
    await component.cambiarEstadoParametro(parametro, 'ACTIVE');
    expect(config.cambiarEstadoParametro).toHaveBeenCalledWith(parametro.id, { estado: 'ACTIVE', versionRow: parametro.versionRow });

    expect(component.esAdministrador()).toBe(false);
  });

  it('no degrada un 403 administrativo a inventario de inactivos', () => {
    auth.tieneRol.mockReturnValue(true);
    catalogosService.bibliotecaAdministracion.mockReturnValueOnce(throwError(() => ({ status: 403, error: { mensaje: 'Sin permiso' } })));
    catalogosService.matrices.mockClear();
    catalogosService.bibliotecaMatrices.mockReturnValueOnce(of(catalogosDefault));

    component.cargarCatalogosBiblioteca();
    fixture.detectChanges();

    expect(catalogosService.matrices).not.toHaveBeenCalledWith(true, 'local');
    expect(component.catalogosError()).toContain('Sin permiso');
  });

  it('UAT-FUNC-03: descarta sólo borradores con confirmación única y conserva los flujos publicados', async () => {
    const formula: FormulaDto = { id: 501, codigo: 'F_BORRADOR', nombre: 'Fórmula borrador', estado: 'ACTIVE', versionRow: 1 };
    const draft: FormulaVersionDto = { id: 502, formulaId: 501, version: 2, expresion: '1', tipoResultado: 'DECIMAL', estado: 'DRAFT', hash: 'b'.repeat(64), versionRow: 4 };
    component.formulas.set([formula]);
    component.seleccionarTab('formulas');
    component.seleccionarFormula(formula);
    component.formulaVersiones.set([draft]);
    confirmation.confirm.mockResolvedValueOnce(true);

    await component.descartarBorradorVersion('FORMULA', draft);

    expect(confirmation.confirm).toHaveBeenCalledTimes(1);
    expect(confirmation.confirm).toHaveBeenCalledWith(expect.objectContaining({ confirmLabel: 'Descartar borrador', confirmIcon: 'reject' }));
    expect(config.descartarFormulaVersion).toHaveBeenCalledWith(502, 4);
    expect(config.cambiarEstadoFormulaVersion).not.toHaveBeenCalledWith(502, expect.objectContaining({ estado: 'ARCHIVED' }));

    const catalogo = { ...component.catalogosBiblioteca()[0], id: 601, codigo: 'CAT_BORRADOR', nombre: 'Catálogo borrador', activo: false, version: 2, estadoCodigo: 'DRAFT', estadoRevision: 'DRAFT' };
    component.flujoCatalogosGobernado.set(true);
    component.catalogosBiblioteca.set([catalogo]);
    await component.seleccionarCatalogo(catalogo);
    confirmation.confirm.mockResolvedValueOnce(true);
    await component.descartarBorradorCatalogo();

    expect(catalogosService.descartarBorradorMatriz).toHaveBeenCalledWith(601, expect.stringContaining('CAT_BORRADOR v2'), expect.objectContaining({ confirmLabel: 'Descartar borrador' }));
    expect(catalogosService.retirarMatriz).not.toHaveBeenCalledWith(601, expect.anything(), expect.anything());
  });
});
