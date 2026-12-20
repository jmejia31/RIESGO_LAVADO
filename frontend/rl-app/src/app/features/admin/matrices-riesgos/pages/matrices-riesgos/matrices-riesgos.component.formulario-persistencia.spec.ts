import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { VersionFormularioDto } from '../../models/matrices-riesgos.models';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { CatalogoService } from '../../../../../core/configuration/catalogo.service';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('MatricesRiesgosComponent — Persistencia Bidireccional de Plantilla (F6.3)', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let calculoConfig: {
    listarFormulas: ReturnType<typeof vi.fn>;
    reemplazarFormulaUsos: ReturnType<typeof vi.fn>;
    registrarFormulasManuales: ReturnType<typeof vi.fn>;
  };
  let confirmation: {
    confirm: ReturnType<typeof vi.fn>;
  };
  let catalogoService: {
    bibliotecaMatrices: ReturnType<typeof vi.fn>;
    bibliotecaAdministracion: ReturnType<typeof vi.fn>;
  };
  let service: {
    obtenerVersionFormulario: ReturnType<typeof vi.fn>;
    obtenerVersionVigenteFormulario: ReturnType<typeof vi.fn>;
    listarHistorialVersionesFormulario: ReturnType<typeof vi.fn>;
    listarFamiliasFormulario: ReturnType<typeof vi.fn>;
    listarFamiliasFormularioPaginadas: ReturnType<typeof vi.fn>;
    actualizarBorradorFormulario: ReturnType<typeof vi.fn>;
    recuperarCatalogosAprobados: ReturnType<typeof vi.fn>;
    metodologiaVigente: ReturnType<typeof vi.fn>;
    metodologiaPorVersion: ReturnType<typeof vi.fn>;
    obtenerEvaluacion: ReturnType<typeof vi.fn>;
    listarRiesgos: ReturnType<typeof vi.fn>;
    listarRiesgosPaginados: ReturnType<typeof vi.fn>;
    listarEvaluaciones: ReturnType<typeof vi.fn>;
    obtenerConsolidado: ReturnType<typeof vi.fn>;
    obtenerConsolidadoPaginado: ReturnType<typeof vi.fn>;
  };

  const jsonRicoInicial = JSON.stringify({
    codigoFormulario: 'MATRIZ_LAFT_BIDIRECCIONAL',
    nombreFormulario: 'Matriz LAFT Bidireccional',
    extensionFutura: { deepMeta: 'seguro', flag: false, count: 0, ref: null },
    secciones: [
      {
        clave: 'identificacion',
        titulo: 'Identificación',
        orden: 1,
        campos: [
          { clave: 'area', etiqueta: 'Área', tipo: 'texto', obligatorio: true, soloLectura: false }
        ]
      }
    ],
    catalogos: [
      {
        codigo: 'CAT_SECTOR',
        nombre: 'Sectores Económicos',
        elementos: [
          { codigo: '001', valor: 'Sector Financiero', orden: 1 },
          { codigo: 'G-IVM', valor: 'Grupo IVM Especial', orden: 2 }
        ]
      }
    ]
  });

  const versionMock: VersionFormularioDto = {
    verId: 100,
    verFamiliaId: 1,
    verCodigo: 'MATRIZ_LAFT_BIDIRECCIONAL',
    verVersion: 1,
    verJson: jsonRicoInicial,
    verHash: 'sha_test_100',
    verEstado: 'DRAFT',
    verVigente: false,
    verFechaCreacion: '2026-08-20T10:00:00Z',
    verUsrCreacion: 1
  };

  beforeEach(async () => {
    service = {
      obtenerVersionFormulario: vi.fn().mockReturnValue(of(versionMock)),
      obtenerVersionVigenteFormulario: vi.fn().mockReturnValue(of(versionMock)),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([versionMock])),
      listarFamiliasFormulario: vi.fn().mockReturnValue(of([{
        famId: 1,
        famCodigo: 'MATRIZ_LAFT_BIDIRECCIONAL',
        famNombre: 'Familia Test',
        famDescripcion: '',
        famActivo: true
      }])),
      listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalFamilias: 0, activas: 0, inactivas: 0, archivadas: 0, totalVersiones: 0 } })),
      actualizarBorradorFormulario: vi.fn().mockReturnValue(of({ success: true, mensaje: 'Guardado' })),
      recuperarCatalogosAprobados: vi.fn().mockReturnValue(of({ agregados: 0, conflictos: [], hash: 'sha_test_100' })),
      metodologiaVigente: vi.fn().mockReturnValue(of({ versionFormularioId: 100, codigo: 'MATRIZ_LAFT_BIDIRECCIONAL', version: 1, secciones: [], catalogos: [], reglas: [] })),
      metodologiaPorVersion: vi.fn().mockReturnValue(of({ versionFormularioId: 100, codigo: 'MATRIZ_LAFT_BIDIRECCIONAL', version: 1, secciones: [], catalogos: [], reglas: [] })),
      obtenerEvaluacion: vi.fn().mockReturnValue(of(null)),
      listarRiesgos: vi.fn().mockReturnValue(of([])),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 200, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluaciones: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      obtenerConsolidado: vi.fn().mockReturnValue(of([])),
      obtenerConsolidadoPaginado: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRiesgos: 0, totalConEvaluacionOficial: 0, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } })),
    };
    calculoConfig = {
      listarFormulas: vi.fn().mockReturnValue(of([])),
      reemplazarFormulaUsos: vi.fn().mockReturnValue(of({ success: true })),
      registrarFormulasManuales: vi.fn().mockReturnValue(of([]))
    };
    confirmation = {
      confirm: vi.fn().mockResolvedValue(true)
    };
    const catalogoCentralMock = {
      id: 501,
      codigo: 'MR_CANAL_CENTRAL',
      nombre: 'Canales de atención',
      activo: true,
      version: 1,
      estado: 'APPROVED',
      hash: 'a'.repeat(64),
      rolSemantico: 'CAPTURA',
      elementos: [{ id: 1, codigo: 'WEB', valor: 'Portal web', orden: 1, activo: true }]
    };
    catalogoService = {
      bibliotecaMatrices: vi.fn().mockReturnValue(of([catalogoCentralMock])),
      bibliotecaAdministracion: vi.fn().mockReturnValue(of({ flujoGobernadoDisponible: true, catalogos: [catalogoCentralMock] }))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: AuthService, useValue: { tieneRol: vi.fn().mockReturnValue(true) } },
        { provide: MatricesRiesgosService, useValue: service },
        { provide: CalculoConfiguracionService, useValue: calculoConfig },
        { provide: InstitutionalConfirmationService, useValue: confirmation },
        { provide: CatalogoService, useValue: catalogoService }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('1. Apertura autoritativa: consulta GET /formularios/{verId} y carga el verJson autoritativo en el Builder', () => {
    const versionSeleccionada: VersionFormularioDto = {
      ...versionMock,
      verId: 100,
      verJson: '{"versionVieja": true}' // Simulación de copia stale en historial
    };

    component.abrirDefinicion(versionSeleccionada);

    expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(100);
    expect(component.versionEditando()?.verId).toBe(100);
    // Debe haber cargado la definición autoritativa retornada por el servicio, no la stale
    expect(component.definicionTecnica).toContain('MATRIZ_LAFT_BIDIRECCIONAL');
    expect(component.definicionTecnica).toContain('001');
    expect(component.definicionTecnica).toContain('G-IVM');
  });

  it('2. Apertura fail-closed: ante error HTTP en GET /formularios/{verId}, no abre el modal con datos dudosos', () => {
    service.obtenerVersionFormulario.mockReturnValueOnce(throwError(() => ({ status: 404, message: 'Not found' })));

    component.abrirDefinicion(versionMock);

    expect(component.versionEditando()).toBeNull();
    expect(component.error()).toContain('No se pudo cargar la versión autoritativa');
  });

  it('3. Flujo completo PUT -> GET mismo verId -> Equivalencia semántica -> Éxito y cierre normal', async () => {
    component.abrirDefinicion(versionMock);
    expect(component.versionEditando()).not.toBeNull();

    // Modificación controlada que preserva metadatos lossless, '001', 'G-IVM', 0, false, null
    const jsonModificado = JSON.stringify({
      codigoFormulario: 'MATRIZ_LAFT_BIDIRECCIONAL',
      nombreFormulario: 'Matriz LAFT Modificada',
      extensionFutura: { deepMeta: 'seguro', flag: false, count: 0, ref: null },
      secciones: [
        {
          clave: 'identificacion',
          titulo: 'Identificación',
          orden: 1,
          campos: [
            { clave: 'area', etiqueta: 'Área principal', tipo: 'texto', obligatorio: true, soloLectura: false }
          ]
        }
      ],
      catalogos: [
        {
          codigo: 'CAT_SECTOR',
          nombre: 'Sectores Económicos',
          elementos: [
            { codigo: '001', valor: 'Sector Financiero', orden: 1 },
            { codigo: 'G-IVM', valor: 'Grupo IVM Especial', orden: 2 }
          ]
        }
      ]
    });

    component.definicionTecnica = jsonModificado;

    // Simular que el backend guardó y al releer retorna el mismo JSON con distinto orden de propiedades
    const jsonPersistidoConClavesEnOtroOrden = JSON.stringify({
      nombreFormulario: 'Matriz LAFT Modificada',
      codigoFormulario: 'MATRIZ_LAFT_BIDIRECCIONAL',
      catalogos: [
        {
          elementos: [
            { valor: 'Sector Financiero', codigo: '001', orden: 1 },
            { valor: 'Grupo IVM Especial', codigo: 'G-IVM', orden: 2 }
          ],
          nombre: 'Sectores Económicos',
          codigo: 'CAT_SECTOR'
        }
      ],
      secciones: [
        {
          campos: [
            { soloLectura: false, obligatorio: true, tipo: 'texto', etiqueta: 'Área principal', clave: 'area' }
          ],
          orden: 1,
          titulo: 'Identificación',
          clave: 'identificacion'
        }
      ],
      extensionFutura: { count: 0, ref: null, flag: false, deepMeta: 'seguro' }
    });

    service.obtenerVersionFormulario.mockReturnValue(of({
      ...versionMock,
      verJson: jsonPersistidoConClavesEnOtroOrden
    }));

    await component.guardarDefinicion();

    expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(100, jsonModificado, 'sha_test_100', []);
    expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(100);
    // El guardado exitoso conserva el constructor abierto y reactiva Publicar.
    expect(component.versionEditando()?.verId).toBe(100);
    expect(component.versionEditando()?.verEstado).toBe('DRAFT');
    expect(component.soloLecturaDefinicion()).toBe(false);
    expect(component.guardando()).toBe(false);
    expect(component.mensajeFormBuilder()).toContain('Definición guardada correctamente');
  });

  it('4. Discrepancia semántica post-save: bloquea el cierre (fail-closed), no muestra éxito y preserva el contexto de edición', async () => {
    component.abrirDefinicion(versionMock);
    expect(component.versionEditando()).not.toBeNull();

    const jsonEnviado = JSON.stringify({
      codigoFormulario: 'MATRIZ_LAFT_BIDIRECCIONAL',
      secciones: [],
      catalogos: [{ codigo: 'CAT_SECTOR', elementos: [{ codigo: '001', valor: 'Financiero' }] }]
    });

    component.definicionTecnica = jsonEnviado;

    // Simular que el backend persistió algo diferente o incompleto (pérdida de catálogo)
    const jsonPersistidoDiscrepante = JSON.stringify({
      codigoFormulario: 'MATRIZ_LAFT_BIDIRECCIONAL',
      secciones: [],
      catalogos: [] // Catálogo ausente
    });

    service.obtenerVersionFormulario.mockReturnValue(of({
      ...versionMock,
      verJson: jsonPersistidoDiscrepante
    }));

    await component.guardarDefinicion();

    expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(100, jsonEnviado, 'sha_test_100', []);
    // No debe haber cerrado el modal
    expect(component.versionEditando()).not.toBeNull();
    expect(component.definicionTecnica).toBe(jsonEnviado);
    expect(component.errorFormBuilder()).toContain('no coincide semánticamente');
    expect(component.mensaje()).toBeFalsy();
  });

  it('5. Discrepancia de orden en array: detecta que ["001", "G-IVM"] !== ["G-IVM", "001"] y bloquea cierre', async () => {
    component.abrirDefinicion(versionMock);

    const jsonEnviado = JSON.stringify({
      codigoFormulario: 'FORM_ORDEN',
      catalogos: [{ codigo: 'CAT_A', elementos: [{ codigo: '001' }, { codigo: 'G-IVM' }] }]
    });
    component.definicionTecnica = jsonEnviado;

    // El servidor retorna el array con orden invertido
    const jsonPersistidoInvertido = JSON.stringify({
      codigoFormulario: 'FORM_ORDEN',
      catalogos: [{ codigo: 'CAT_A', elementos: [{ codigo: 'G-IVM' }, { codigo: '001' }] }]
    });

    service.obtenerVersionFormulario.mockReturnValue(of({
      ...versionMock,
      verJson: jsonPersistidoInvertido
    }));

    await component.guardarDefinicion();

    expect(component.versionEditando()).not.toBeNull();
    expect(component.errorFormBuilder()).toContain('no coincide semánticamente');
  });

  it('6. Error en GET post-save: falla de forma segura (fail-closed) sin cerrar el editor', async () => {
    component.abrirDefinicion(versionMock);

    component.definicionTecnica = JSON.stringify({ codigoFormulario: 'FORM_TEST', secciones: [] });

    // PUT exitoso pero GET falla
    service.actualizarBorradorFormulario.mockReturnValue(of({ success: true }));
    service.obtenerVersionFormulario.mockReturnValue(throwError(() => ({ status: 500, message: 'Server error' })));

    await component.guardarDefinicion();

    expect(component.versionEditando()).not.toBeNull();
    expect(component.errorFormBuilder()).toContain('No se pudo verificar la persistencia');
  });

  it('7. Ciclo cerrar -> reabrir conserva la misma definición sin pérdida', () => {
    // 1. Abrir
    component.abrirDefinicion(versionMock);
    expect(component.definicionTecnica).toContain('MATRIZ_LAFT_BIDIRECCIONAL');

    // 2. Cerrar explícitamente mediante la acción del constructor
    component.cerrarDefinicion();
    expect(component.versionEditando()).toBeNull();

    // 3. Reabrir misma versión
    component.abrirDefinicion(versionMock);
    expect(component.versionEditando()?.verId).toBe(100);
    expect(component.definicionTecnica).toContain('MATRIZ_LAFT_BIDIRECCIONAL');
    expect(component.definicionTecnica).toContain('CAT_SECTOR');
    expect(component.definicionTecnica).toContain('G-IVM');
  });

  it('8. Persiste y relee un borrador con fórmula central DRAFT sin crear un uso ejecutable', async () => {
    const jsonConFormulaPendiente = JSON.stringify({
      codigoFormulario: 'MATRIZ_LAFT_BIDIRECCIONAL',
      secciones: [{ clave: 'calculo', titulo: 'Cálculo', campos: [{
        clave: 'valor_riesgo', etiqueta: 'Valor del riesgo', tipo: 'formula', formulaModo: 'central',
        formulaCodigo: 'F01_VALOR_RIESGO_INHERENTE', formulaVersionId: 77, formulaVersion: 1,
        formulaTipoResultado: 'DECIMAL', formula: 'frecuencia * impacto'
      }] }],
      catalogos: []
    });
    service.obtenerVersionFormulario.mockReturnValue(of({ ...versionMock, verJson: jsonConFormulaPendiente }));
    component.abrirDefinicion(versionMock);
    component.definicionTecnica = jsonConFormulaPendiente;
    component.formulasCentralesMetadataDisponible.set(true);
    component.formulasCentralDisponibles.set([{
      formulaId: 1, formulaVersionId: 77, codigo: 'F01_VALOR_RIESGO_INHERENTE', nombre: 'VRI',
      version: 1, estado: 'DRAFT', estadoFormula: 'ACTIVE', tipoResultado: 'DECIMAL', hash: 'draft-hash', expresion: 'frecuencia * impacto'
    }]);

    await component.guardarDefinicion();

    expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(100, jsonConFormulaPendiente, 'sha_test_100', []);
    expect(calculoConfig.reemplazarFormulaUsos).toHaveBeenCalledWith(100, []);
    expect(service.obtenerVersionFormulario).toHaveBeenCalledTimes(2);
    expect(component.versionEditando()?.verJson).toBe(jsonConFormulaPendiente);
    expect(component.mensajeFormBuilder()).toContain('permanecen pendientes');
    expect(component.errorFormBuilder()).toBeFalsy();
  });

  it('9. Verifica la persistencia JSON aunque falle la sincronización FUS y comunica el estado parcial', async () => {
    const json = JSON.stringify({ codigoFormulario: 'FORMULA_FUS_RETRY', secciones: [], catalogos: [] });
    service.obtenerVersionFormulario.mockReturnValue(of({ ...versionMock, verJson: json }));
    calculoConfig.reemplazarFormulaUsos.mockReturnValue(throwError(() => ({ status: 409, error: { mensaje: 'FUS no disponible' } })));
    component.abrirDefinicion(versionMock);
    component.definicionTecnica = json;
    component.formulasCentralesMetadataDisponible.set(true);

    await component.guardarDefinicion();

    expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(100, json, 'sha_test_100', []);
    expect(service.obtenerVersionFormulario).toHaveBeenCalledTimes(2);
    expect(component.versionEditando()?.verJson).toBe(json);
    expect(component.errorFormBuilder()).toContain('La definición quedó guardada');
    expect(component.mensajeFormBuilder()).toBeFalsy();
  });

  it('10. N5-V1-CATALOGOS: incorpora los 4 catálogos faltantes en borrador V1 editable (11 -> 15 persistidos), detecta conflictos y bloquea versiones históricas/vigentes', async () => {
    const initial11 = Array.from({ length: 11 }, (_, idx) => ({
      codigo: `MR_CAP_${idx + 1}`,
      nombre: `Catálogo captura ${idx + 1}`,
      elementos: [{ codigo: '1', valor: 'Opción 1', orden: 1 }]
    }));
    const calc4 = [
      'CAT_NIVEL_RIESGO',
      'CAT_EFECTIVIDAD_ESCALA',
      'CAT_EFECTIVIDAD_NIVEL',
      'CAT_EFECTIVIDAD_PORCENTAJE'
    ].map(codigo => ({
      codigo,
      nombre: codigo,
      elementos: [{ codigo: '1', valor: 'Valor', orden: 1 }],
      metadatosOriginales: { rolSemantico: 'CALCULO' }
    }));
    const json11 = JSON.stringify({
      codigoFormulario: 'V1_EDITABLE',
      secciones: [{ clave: 's1', titulo: 'Sección 1', campos: [{ clave: 'tipo', etiqueta: 'Tipo', tipo: 'selector-catalogo', codigoCatalogo: 'MR_CAP_1' }] }],
      catalogos: initial11
    });
    const json15 = JSON.stringify({
      codigoFormulario: 'V1_EDITABLE',
      secciones: [{ clave: 's1', titulo: 'Sección 1', campos: [{ clave: 'tipo', etiqueta: 'Tipo', tipo: 'selector-catalogo', codigoCatalogo: 'MR_CAP_1' }] }],
      catalogos: [...initial11, ...calc4]
    });
    const v1Draft11: VersionFormularioDto = { ...versionMock, verId: 151, verVersion: 1, verJson: json11, verHash: 'hash_v1_11', verEstado: 'DRAFT', verVigente: false };
    const v1Draft15: VersionFormularioDto = { ...v1Draft11, verJson: json15, verHash: 'hash_v1_15' };

    service.obtenerVersionFormulario.mockReturnValueOnce(of(v1Draft11)).mockReturnValueOnce(of(v1Draft15));
    service.recuperarCatalogosAprobados.mockReturnValueOnce(of({ agregados: 4, conflictos: [], hash: 'hash_v1_15' }));
    component.abrirDefinicion(v1Draft11);

    await component.recuperarCatalogosDesdeBuilder(v1Draft11);

    expect(service.recuperarCatalogosAprobados).toHaveBeenCalledWith(151, 'hash_v1_11');
    expect(component.versionEditando()?.verHash).toBe('hash_v1_15');
    const parsed = JSON.parse(component.definicionTecnica) as { catalogos: Array<{ codigo: string; metadatosOriginales?: { rolSemantico?: string } }> };
    expect(parsed.catalogos).toHaveLength(15);
    expect(parsed.catalogos.filter(c => c.metadatosOriginales?.rolSemantico === 'CALCULO')).toHaveLength(4);
    expect(component.mensajeFormBuilder()).toContain('4 catálogo(s)');
    expect(component.errorFormBuilder()).toBeFalsy();

    service.recuperarCatalogosAprobados.mockReturnValueOnce(of({ agregados: 0, conflictos: ['MR_REGIMEN_AFECTADO'], hash: 'hash_v1_15' }));
    await component.recuperarCatalogosDesdeBuilder(v1Draft15);
    expect(component.errorFormBuilder()).toContain('MR_REGIMEN_AFECTADO');
    expect(component.errorFormBuilder()).toContain('Ningún catálogo fue sobrescrito');

    const mp01Historico: VersionFormularioDto = { ...v1Draft11, verId: 1, verCodigo: 'MP01', verEstado: 'PUBLISHED', verVigente: true };
    service.recuperarCatalogosAprobados.mockClear();
    await component.recuperarCatalogosDesdeBuilder(mp01Historico);
    expect(service.recuperarCatalogosAprobados).not.toHaveBeenCalled();
  });

  it('N5-SYNC-SEGURIDAD: bloquea cambios locales, cancelación, cambio de versión durante confirmación y aplica fail-closed si falla la recarga o difiere el hash', async () => {
    const jsonBase = JSON.stringify({
      codigoFormulario: 'V1_EDITABLE',
      secciones: [{ clave: 's1', titulo: 'Sección 1', campos: [] }],
      catalogos: []
    });
    const draftV1: VersionFormularioDto = { ...versionMock, verId: 151, verVersion: 1, verJson: jsonBase, verHash: 'hash_v1_clean', verEstado: 'DRAFT', verVigente: false };
    service.obtenerVersionFormulario.mockReturnValueOnce(of(draftV1));
    component.abrirDefinicion(draftV1);

    // 1. Bloqueo por cambios locales sin guardar: no confirma ni envía POST
    confirmation.confirm.mockClear();
    service.recuperarCatalogosAprobados.mockClear();
    await component.recuperarCatalogosDesdeBuilder(draftV1, { hashEsperado: 'hash_v1_clean', tieneCambiosLocales: true });
    expect(confirmation.confirm).not.toHaveBeenCalled();
    expect(service.recuperarCatalogosAprobados).not.toHaveBeenCalled();
    expect(component.errorFormBuilder()).toContain('cambios locales sin guardar');

    // 2. Cancelación en confirmación: cero escrituras
    confirmation.confirm.mockResolvedValueOnce(false);
    await component.recuperarCatalogosDesdeBuilder(draftV1, { hashEsperado: 'hash_v1_clean', tieneCambiosLocales: false });
    expect(service.recuperarCatalogosAprobados).not.toHaveBeenCalled();

    // 3. Cambio de versión o hash mientras la confirmación está abierta: aborta sin POST
    confirmation.confirm.mockImplementationOnce(async () => {
      component.versionEditando.set({ ...draftV1, verHash: 'hash_otro_borrador' });
      return true;
    });
    await component.recuperarCatalogosDesdeBuilder(draftV1, { hashEsperado: 'hash_v1_clean', tieneCambiosLocales: false });
    expect(service.recuperarCatalogosAprobados).not.toHaveBeenCalled();
    expect(component.errorFormBuilder()).toContain('cancelada para proteger la integridad');

    // 4. Falla en la recarga GET posterior al POST: bloquea solo lectura (fail-closed)
    component.versionEditando.set(draftV1);
    component.soloLecturaDefinicion.set(false);
    confirmation.confirm.mockResolvedValueOnce(true);
    service.recuperarCatalogosAprobados.mockReturnValueOnce(of({ agregados: 4, conflictos: [], hash: 'hash_v1_15' }));
    service.obtenerVersionFormulario.mockReturnValueOnce(throwError(() => new Error('Timeout Oracle')));
    await component.recuperarCatalogosDesdeBuilder(draftV1, { hashEsperado: 'hash_v1_clean', tieneCambiosLocales: false });
    expect(service.recuperarCatalogosAprobados).toHaveBeenCalledWith(151, 'hash_v1_clean');
    expect(component.soloLecturaDefinicion()).toBe(true);
    expect(component.errorFormBuilder()).toContain('bloqueó en modo solo lectura');

    // 5. Divergencia de hash en la recarga GET posterior al POST: bloquea solo lectura sin reportar éxito
    component.versionEditando.set(draftV1);
    component.soloLecturaDefinicion.set(false);
    confirmation.confirm.mockResolvedValueOnce(true);
    service.recuperarCatalogosAprobados.mockReturnValueOnce(of({ agregados: 4, conflictos: [], hash: 'hash_v1_15' }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of({ ...draftV1, verHash: 'hash_desactualizado' }));
    await component.recuperarCatalogosDesdeBuilder(draftV1, { hashEsperado: 'hash_v1_clean', tieneCambiosLocales: false });
    expect(component.soloLecturaDefinicion()).toBe(true);
    expect(component.errorFormBuilder()).toContain('no coincide con el hash persistido');

    // 6. Respuesta sin hash verificable del servidor: bloquea solo lectura fail-closed sin reportar éxito
    component.versionEditando.set(draftV1);
    component.soloLecturaDefinicion.set(false);
    confirmation.confirm.mockResolvedValueOnce(true);
    service.recuperarCatalogosAprobados.mockReturnValueOnce(of({ agregados: 1, conflictos: [], hash: '' }));
    service.obtenerVersionFormulario.mockReturnValueOnce(of({ ...draftV1, verHash: 'hash_v1_15' }));
    await component.recuperarCatalogosDesdeBuilder(draftV1, { hashEsperado: 'hash_v1_clean', tieneCambiosLocales: false });
    expect(component.soloLecturaDefinicion()).toBe(true);
    expect(component.errorFormBuilder()).toContain('no coincide con el hash persistido');
  });

  it('N5-CAT-REUTILIZACION: abrirDefinicion consulta biblioteca central sin mutar el borrador y conserva snapshots ante error de lectura', () => {
    component.abrirDefinicion(versionMock);
    expect(catalogoService.bibliotecaMatrices).toHaveBeenCalled();
    expect(component.catalogosCentralDisponibles().map(c => c.codigo)).toContain('MR_CANAL_CENTRAL');
    expect(JSON.parse(component.definicionTecnica)).toEqual(JSON.parse(jsonRicoInicial));
    expect(component.versionEditando()?.verHash).toBe('sha_test_100');
    const contenidoAntesError = component.definicionTecnica;

    // Si falla la biblioteca autoritativa (bibliotecaMatrices), bloquea incorporación central aunque bibliotecaAdministracion responda OK
    catalogoService.bibliotecaMatrices.mockReturnValueOnce(throwError(() => new Error('Oracle lento')));
    component.cargarCatalogosCentrales();
    expect(component.catalogosCentralDisponibles()).toEqual([]);
    expect(component.catalogosCentralError()).toContain('biblioteca central verificada');
    expect(component.definicionTecnica).toBe(contenidoAntesError);
    expect(JSON.parse(component.definicionTecnica)).toEqual(JSON.parse(jsonRicoInicial));
    expect(component.versionEditando()?.verHash).toBe('sha_test_100');
    expect(JSON.parse(component.definicionTecnica).catalogos).toHaveLength(1);
    expect(service.actualizarBorradorFormulario).not.toHaveBeenCalled();
  });
});
