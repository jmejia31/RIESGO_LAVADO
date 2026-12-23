import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormBuilderComponent } from './form-builder.component';
import { serializarBuilderModelAJson } from '../../models/form-builder.models';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { CatalogoMatrices } from '../../../../../core/configuration/catalogo.models';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('FormBuilderComponent — fuente de verdad de catálogos', () => {
  let fixture: ComponentFixture<FormBuilderComponent>;
  let component: FormBuilderComponent;
  const confirmation = { confirm: vi.fn(() => Promise.resolve(true)) };

  beforeEach(async () => {
    confirmation.confirm.mockReset();
    confirmation.confirm.mockResolvedValue(true);
    await TestBed.configureTestingModule({
      imports: [FormBuilderComponent],
      providers: [
        { provide: InstitutionalConfirmationService, useValue: confirmation },
        { provide: InstitutionalNotificationService, useValue: { notify: () => Promise.resolve(undefined) } }
      ]
    }).compileComponents();
  });

  function crearComponente(jsonDefinicion: string): void {
    fixture = TestBed.createComponent(FormBuilderComponent);
    component = fixture.componentInstance;
    component.jsonDefinicion = jsonDefinicion;
    component.esAdministrador = true;
    fixture.detectChanges();
  }

  function catalogosDelModelo() {
    const catalogos = component.model().catalogos;
    if (!catalogos) throw new Error('El modelo debe exponer la colección de catálogos para esta regresión.');
    return catalogos;
  }

  function campoActivoVigente() {
    const campo = component.campoActivo();
    if (!campo) throw new Error('La prueba requiere un campo activo vigente.');
    return campo;
  }

  it('usa únicamente los catálogos declarados por la plantilla', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_FUENTE_CATALOGOS',
      nombreFormulario: 'Fuente de catálogos',
      secciones: [],
      catalogos: [
        {
          codigo: 'CAT_REAL',
          nombre: 'Catálogo real',
          elementos: [{ codigo: '001', valor: 'Opción real', orden: 1 }]
        }
      ]
    }));

    expect(component.catalogosDisponiblesParaCampos()).toEqual([
      { codigo: 'CAT_REAL', nombre: 'Catálogo real', cantidadElementos: 1, rolSemantico: null }
    ]);
    expect(component.catalogosDisponiblesParaCampos().some(c => c.codigo === 'MR_IMPACTO_1_5')).toBe(false);
    expect(component.catalogosDisponiblesParaCampos().some(c => c.codigo === 'CAT_TIPO_LISTA')).toBe(false);
  });

  it('no inventa una referencia de catálogo cuando la plantilla no tiene catálogos', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_SIN_CATALOGOS',
      nombreFormulario: 'Sin catálogos',
      secciones: [
        {
          id: 'sec_1',
          clave: 'sec_1',
          titulo: 'Sección',
          orden: 1,
          columnasPorFila: 1,
          campos: []
        }
      ],
      catalogos: []
    }));

    expect(component.catalogosDisponiblesParaCampos()).toEqual([]);

    const selector = component.tiposControles.find(tipo => tipo.tipo === 'selector-catalogo');
    expect(selector).toBeTruthy();

    component.agregarCampoASeccion(component.model().secciones[0].id, selector!);

    const campoCreado = component.model().secciones[0].campos[0];
    expect(campoCreado.codigoCatalogo).toBeUndefined();
    expect(component.validarYObtenerErrores()).toBe(false);
    expect(component.erroresValidacion().some(error => error.mensaje.toLowerCase().includes('catálogo'))).toBe(true);
  });

  it('proyecta explícitamente rolSemantico CALCULO desde snapshot real normalizado por el constructor', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_CON_CALCULO',
      nombreFormulario: 'Con cálculo',
      secciones: [],
      catalogos: [
        {
          codigo: 'MR_AREA_PRINCIPAL',
          nombre: 'Área principal',
          elementos: [{ codigo: '01', valor: 'Gerencia', orden: 1 }]
        },
        {
          codigo: 'CAT_NIVEL_RIESGO',
          nombre: 'Nivel de Riesgo Canonico (1-9)',
          elementos: [{ codigo: '1', valor: 'Riesgo no significativo', orden: 1 }],
          metadatosOriginales: { rolSemantico: 'CALCULO' }
        }
      ]
    }));

    expect(component.catalogosDisponiblesParaCampos()).toEqual([
      { codigo: 'MR_AREA_PRINCIPAL', nombre: 'Área principal', cantidadElementos: 1, rolSemantico: null },
      { codigo: 'CAT_NIVEL_RIESGO', nombre: 'Nivel de Riesgo Canonico (1-9)', cantidadElementos: 1, rolSemantico: 'CALCULO' }
    ]);
  });

  it('conserva el snapshot íntegro de una revisión central y lo desvincula sin mutar la biblioteca', async () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_REFERENCIA_CENTRAL',
      nombreFormulario: 'Formulario de referencia central',
      secciones: [],
      catalogos: []
    }));
    const central: CatalogoMatrices = {
      id: 901,
      codigo: 'CAT_CENTRAL_COMPLETO',
      nombre: 'Catálogo central completo',
      activo: true,
      version: 3,
      estado: 'APPROVED',
      hash: 'a'.repeat(64),
      rolSemantico: 'CAPTURA',
      elementos: [
        { id: 11, codigo: 'A', valor: 'Activo', orden: 1, activo: true },
        { id: 12, codigo: 'B', valor: 'Inactivo', orden: 2, activo: false }
      ],
      snapshot: {
        codigo: 'CAT_CENTRAL_COMPLETO',
        nombre: 'Catálogo central completo',
        propiedadFuente: { mantener: true },
        metadatosOriginales: { propietarioOriginal: 'biblioteca' },
        elementos: [
          { id: 11, codigo: 'A', valor: 'Activo', orden: 1, activo: true, atributoFuente: 'primero' },
          { id: 12, codigo: 'B', valor: 'Inactivo', orden: 2, activo: false, atributoFuente: 'segundo' }
        ]
      }
    };
    component.catalogosCentrales = [central];

    component.incorporarCatalogoCentralAlBorrador(central);

    const vinculado = JSON.parse(serializarBuilderModelAJson(component.model())) as {
      catalogos: Array<Record<string, unknown>>;
    };
    expect(component.esReferenciaCatalogoCentral(catalogosDelModelo()[0])).toBe(true);
    expect(vinculado.catalogos[0]['propiedadFuente']).toEqual({ mantener: true });
    expect(vinculado.catalogos[0]['metadatosOriginales']).toEqual(expect.objectContaining({
      propietarioOriginal: 'biblioteca',
      catalogoId: 901,
      catalogoVersion: 3,
      catalogoHash: 'a'.repeat(64)
    }));
    expect(vinculado.catalogos[0]['elementos']).toEqual(central.snapshot?.['elementos']);

    component.iniciarEdicionCatalogo(catalogosDelModelo()[0]);
    expect(component.catalogoEnEdicion()).toBeNull();
    component.iniciarNuevoElemento();
    expect(component.elementoEnEdicion()).toBeNull();

    const emitted = vi.fn();
    component.guardarJson.subscribe(emitted);
    await component.eliminarCatalogo(central.codigo);
    component.emitirGuardado();

    expect(component.model().catalogos).toEqual([]);
    expect(emitted).toHaveBeenCalledWith(expect.objectContaining({ catalogosRetirar: [] }));
    expect(confirmation.confirm).not.toHaveBeenCalled();
  });

  it('prioriza CAT_NOMBRE como título en la pestaña Catálogos del constructor y expone sincronización solo para borradores editables', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_V1_EDITABLE',
      nombreFormulario: 'Formulario V1',
      secciones: [],
      catalogos: [
        {
          codigo: 'MR_TIPO_RIESGO',
          nombre: 'Tipos de Riesgo',
          elementos: [{ codigo: '1', valor: 'Operativo', orden: 1 }]
        },
        {
          codigo: 'CAT_NIVEL_RIESGO',
          nombre: 'Nivel de Riesgo Canonico (1-9)',
          elementos: [{ codigo: '1', valor: 'Riesgo no significativo', orden: 1 }],
          metadatosOriginales: { rolSemantico: 'CALCULO' }
        }
      ]
    }));
    component.puedeRecuperarCatalogos = true;
    component.cambiarVista('catalogos');
    fixture.detectChanges();

    const item = fixture.nativeElement.querySelector('#item-catalogo-MR_TIPO_RIESGO') as HTMLElement;
    expect(item).not.toBeNull();
    expect(item.getAttribute('aria-label')).toBe('Seleccionar catálogo Tipos de Riesgo');
    expect(item.querySelector('p')?.textContent?.trim()).toBe('Tipos de Riesgo');
    expect(item.textContent).not.toContain('MR_TIPO_RIESGO');
    const detailHeading = fixture.nativeElement.querySelector('main h3') as HTMLElement;
    expect(detailHeading.textContent?.trim()).toBe('Tipos de Riesgo');
    expect(detailHeading.parentElement?.textContent).not.toContain('MR_TIPO_RIESGO');

    const emitted = vi.fn();
    component.recuperarCatalogos.subscribe(emitted);
    const syncBtn = fixture.nativeElement.querySelector('#btn-recuperar-catalogos-biblioteca') as HTMLButtonElement;
    expect(syncBtn).not.toBeNull();
    syncBtn.click();
    expect(emitted).toHaveBeenCalledOnce();
    expect(emitted).toHaveBeenCalledWith({ hashEsperado: '', tieneCambiosLocales: false });

    component.soloLectura = true;
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('#btn-recuperar-catalogos-biblioteca')).toBeNull();
  });

  it('N5-SYNC-SEGURIDAD: bloquea la sincronización de catálogos si existen cambios locales sin guardar y desambigua homónimos sin códigos técnicos', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_V1_EDITABLE',
      nombreFormulario: 'Formulario V1',
      secciones: [{ clave: 'sec_1', titulo: 'Identificación', orden: 1, columnasPorFila: 2, campos: [] }],
      catalogos: [
        {
          codigo: 'MR_EFECTIVIDAD_CONTROLES',
          nombre: 'Escala de Efectividad de Controles',
          elementos: [{ codigo: '0', valor: 'Inexistente', orden: 1 }],
          metadatosOriginales: { rolSemantico: 'CAPTURA' }
        },
        {
          codigo: 'CAT_EFECTIVIDAD_ESCALA',
          nombre: 'Escala de Efectividad de Controles',
          elementos: [{ codigo: 'Inexistente', valor: 'Inexistente', orden: 1 }],
          metadatosOriginales: { rolSemantico: 'CALCULO' }
        }
      ]
    }));
    component.hashVersionPersistido = 'hash_persistido_v1';
    component.puedeRecuperarCatalogos = true;
    component.cambiarVista('catalogos');
    fixture.detectChanges();

    const itemCaptura = fixture.nativeElement.querySelector('#item-catalogo-MR_EFECTIVIDAD_CONTROLES') as HTMLElement;
    const itemCalculo = fixture.nativeElement.querySelector('#item-catalogo-CAT_EFECTIVIDAD_ESCALA') as HTMLElement;
    expect(itemCaptura.textContent).toContain('Opciones del formulario');
    expect(itemCaptura.textContent).not.toContain('MR_EFECTIVIDAD_CONTROLES');
    expect(itemCalculo.textContent).toContain('Referencia de cálculo');
    expect(itemCalculo.textContent).not.toContain('CAT_EFECTIVIDAD_ESCALA');

    // Modificación local en el constructor -> bloquea sincronización sin autoguardar ni descartar
    component.agregarSeccion();
    expect(component.tieneCambiosLocalesSinGuardar()).toBe(true);
    const emittedSync = vi.fn();
    const emittedSave = vi.fn();
    component.recuperarCatalogos.subscribe(emittedSync);
    component.guardarJson.subscribe(emittedSave);

    const syncBtn = fixture.nativeElement.querySelector('#btn-recuperar-catalogos-biblioteca') as HTMLButtonElement;
    syncBtn.click();
    fixture.detectChanges();

    expect(emittedSync).not.toHaveBeenCalled();
    expect(emittedSave).not.toHaveBeenCalled();
    expect(component.model().secciones).toHaveLength(2);
    expect(component.feedbackCatalogo()?.tipo).toBe('error');
    expect(component.feedbackCatalogo()?.mensaje).toContain('cambios locales sin guardar');
  });

  it('N5-CAT-REUTILIZACION: expone catálogos centrales disponibles sin mutar el borrador, incorpora únicamente el elegido, bloquea DRAFT y valida formularios genéricos sin recursos', async () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_GENERICO_VOLUNTARIO',
      nombreFormulario: 'Formulario genérico voluntario',
      secciones: [
        {
          id: 'sec_1',
          clave: 'sec_1',
          titulo: 'Datos generales',
          orden: 1,
          columnasPorFila: 2,
          campos: [
            { id: 'c1', clave: 'descripcion_general', etiqueta: 'Descripción general', tipo: 'texto', obligatorio: true, orden: 1 },
            { id: 'c2', clave: 'monto_estimado', etiqueta: 'Monto estimado', tipo: 'numero', obligatorio: false, orden: 2 },
            { id: 'c3', clave: 'fecha_evento', etiqueta: 'Fecha del evento', tipo: 'fecha', obligatorio: false, orden: 3 }
          ]
        }
      ],
      catalogos: []
    }));

    // 1. Formulario genérico sin catálogos ni fórmulas es 100% válido (uso voluntario)
    expect(component.validarYObtenerErrores(false)).toBe(true);
    expect(component.model().catalogos).toHaveLength(0);

    // 2. Exponer catálogos centrales sin mutar el borrador (pendiente DRAFT v2 NO oculta v1 APPROVED)
    const centralAprobado: CatalogoMatrices = {
      id: 501, codigo: 'MR_CANAL_CENTRAL', nombre: 'Canales de atención', activo: true, version: 1, estado: 'APPROVED',
      hash: 'a'.repeat(64), rolSemantico: 'CAPTURA',
      elementos: [{ id: 1, codigo: 'WEB', valor: 'Portal web', orden: 1, activo: true }]
    };
    const centralDraftMismoCodigo: CatalogoMatrices = {
      id: 504, codigo: 'MR_CANAL_CENTRAL', nombre: 'Canales borrador v2', activo: false, version: 2, estado: 'DRAFT',
      rolSemantico: 'CAPTURA',
      elementos: [{ id: 4, codigo: 'NEW', valor: 'Nuevo', orden: 1, activo: true }]
    };
    const centralDraft: CatalogoMatrices = {
      id: 502, codigo: 'MR_PENDIENTE_DRAFT', nombre: 'Catálogo en borrador', activo: false, version: 1, estado: 'DRAFT',
      rolSemantico: 'CAPTURA',
      elementos: [{ id: 2, codigo: 'X', valor: 'Borrador', orden: 1, activo: true }]
    };
    const centralCalculo: CatalogoMatrices = {
      id: 505, codigo: 'CAT_NIVEL_RIESGO', nombre: 'Nivel de riesgo cálculo', activo: true, version: 1, estado: 'APPROVED',
      hash: 'c'.repeat(64), rolSemantico: 'CALCULO',
      elementos: [{ id: 5, codigo: '1', valor: 'Bajo', orden: 1, activo: true }]
    };
    component.catalogosCentrales = [centralDraftMismoCodigo, centralAprobado, centralDraft, centralCalculo];
    fixture.detectChanges();

    expect(component.model().catalogos).toHaveLength(0);
    const opciones = component.catalogosDisponiblesParaCampos();
    expect(opciones.find(o => o.codigo === 'MR_CANAL_CENTRAL')?.origen).toBe('biblioteca');
    expect(opciones.find(o => o.codigo === 'MR_CANAL_CENTRAL')?.pendienteAprobacion).toBe(false);
    expect(opciones.find(o => o.codigo === 'MR_PENDIENTE_DRAFT')?.pendienteAprobacion).toBe(true);

    // 3. Intentar incorporar catálogo DRAFT queda bloqueado
    component.incorporarCatalogoCentralAlBorrador(centralDraft);
    expect(component.model().catalogos).toHaveLength(0);
    expect(component.feedbackCatalogo()?.tipo).toBe('error');

    // 4. Agregar selector genérico NO auto-asocia el primer catálogo disponible; cambiar etiqueta tampoco incorpora nada
    const selector = component.tiposControles.find(tipo => tipo.tipo === 'selector-catalogo')!;
    component.agregarCampoASeccion(component.model().secciones[0].id, selector);
    const campoActivoInicial = campoActivoVigente();
    expect(campoActivoInicial).not.toBe(component.model().secciones[0].campos.at(-1));
    expect(campoActivoInicial.codigoCatalogo).toBeUndefined();
    campoActivoInicial.etiqueta = 'Canal elegido';
    component.alCambiarPropiedadCampo();
    expect(component.model().catalogos).toHaveLength(0);

    // Rechaza asociar un catálogo de rol CALCULO como selector de captura
    const campoActivoAntesCalculo = campoActivoVigente();
    campoActivoAntesCalculo.codigoCatalogo = 'CAT_NIVEL_RIESGO';
    component.alCambiarPropiedadCampo();
    expect(campoActivoVigente().codigoCatalogo).toBeUndefined();
    expect(component.model().secciones[0].campos.at(-1)?.codigoCatalogo).toBeUndefined();
    expect(component.model().catalogos).toHaveLength(0);

    // Al seleccionar explícitamente un catálogo de captura elegible, incorpora únicamente ese catálogo
    const campoActivoAntesCaptura = campoActivoVigente();
    campoActivoAntesCaptura.codigoCatalogo = 'MR_CANAL_CENTRAL';
    component.alCambiarPropiedadCampo();
    expect(catalogosDelModelo().map(c => c.codigo)).toEqual(['MR_CANAL_CENTRAL']);
    expect(catalogosDelModelo()[0].elementos.map(e => e.codigo)).toEqual(['WEB']);
    expect(component.validarYObtenerErrores(false)).toBe(true);

    // 5. Actualización individual bloquea si hay cambios locales sin guardar
    const centralV2: CatalogoMatrices = {
      id: 503, codigo: 'MR_CANAL_CENTRAL', nombre: 'Canales de atención v2', activo: true, version: 2, estado: 'APPROVED',
      hash: 'b'.repeat(64), rolSemantico: 'CAPTURA',
      elementos: [
        { id: 1, codigo: 'WEB', valor: 'Portal web', orden: 1, activo: true },
        { id: 3, codigo: 'APP', valor: 'App móvil', orden: 2, activo: true }
      ]
    };
    component.catalogosCentrales = [centralV2];
    fixture.detectChanges();
    await component.actualizarRevisionCatalogoDesdeBiblioteca(centralV2);
    expect(confirmation.confirm).not.toHaveBeenCalled();
    expect(catalogosDelModelo()[0].elementos).toHaveLength(1);

    // 6. En borrador limpio persistido: cancelación y cambio de hash durante confirmación preservan v1; confirmación válida actualiza a v2
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_LIMPIO_V1',
      nombreFormulario: 'Formulario limpio v1',
      secciones: [{ id: 'sec_1', clave: 'sec_1', titulo: 'Datos', orden: 1, columnasPorFila: 1, campos: [] }],
      catalogos: [{
        codigo: 'MR_CANAL_CENTRAL',
        nombre: 'Canales de atención',
        elementos: [{ codigo: 'WEB', valor: 'Portal web', orden: 1 }],
        metadatosOriginales: { catalogoId: 501, codigo: 'MR_CANAL_CENTRAL', revision: 1, hash: 'a'.repeat(64), rolSemantico: 'CAPTURA' }
      }]
    }));
    component.hashVersionPersistido = 'hash_form_v1';
    component.catalogosCentrales = [centralV2];
    fixture.detectChanges();
    expect(component.catalogosCentralesDisponiblesEnTab().find(item => item.catalogo.codigo === 'MR_CANAL_CENTRAL')?.estado).toBe('actualizable');

    confirmation.confirm.mockResolvedValueOnce(false);
    await component.actualizarRevisionCatalogoDesdeBiblioteca(centralV2);
    expect(catalogosDelModelo()[0].elementos).toHaveLength(1);

    confirmation.confirm.mockImplementationOnce(async () => {
      component.hashVersionPersistido = 'hash_form_cambiado';
      return true;
    });
    await component.actualizarRevisionCatalogoDesdeBiblioteca(centralV2);
    expect(catalogosDelModelo()[0].elementos).toHaveLength(1);

    component.hashVersionPersistido = 'hash_form_v1';
    confirmation.confirm.mockResolvedValueOnce(true);
    await component.actualizarRevisionCatalogoDesdeBiblioteca(centralV2);
    expect(catalogosDelModelo()[0].elementos).toHaveLength(2);
    expect(catalogosDelModelo()[0].nombre).toBe('Canales de atención v2');

    // 7. Error de lectura de biblioteca central conserva snapshots y bloquea nueva incorporación
    component.catalogosCentralesError = 'No se pudo consultar la biblioteca central.';
    fixture.detectChanges();
    expect(component.model().catalogos).toHaveLength(1);
    expect(catalogosDelModelo()[0].codigo).toBe('MR_CANAL_CENTRAL');
  });

  it('N5-BIBLIOTECA: consulta toda la biblioteca central sin importar ni mutar el borrador', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_BIBLIOTECA_CENTRAL',
      nombreFormulario: 'Formulario sin recursos',
      secciones: [{ id: 'sec_1', clave: 'sec_1', titulo: 'Datos', orden: 1, columnasPorFila: 1, campos: [] }],
      catalogos: []
    }));
    component.soloLectura = true;
    const centrales: CatalogoMatrices[] = [
      {
        id: 801, codigo: 'CAT_CAPTURA_CENTRAL', nombre: 'Catálogo de captura central', activo: true, version: 3, estado: 'APPROVED',
        hash: 'd'.repeat(64), rolSemantico: 'CAPTURA',
        elementos: [{ id: 8011, codigo: 'A', valor: 'Activo', orden: 1, activo: true }]
      },
      {
        id: 802, codigo: 'CAT_NIVEL_RIESGO', nombre: 'Nivel de riesgo central', activo: true, version: 2, estado: 'APPROVED',
        hash: 'e'.repeat(64), rolSemantico: 'CALCULO',
        elementos: [{ id: 8021, codigo: '1', valor: 'Bajo', orden: 1, activo: true }]
      }
    ];
    component.catalogosCentrales = centrales;
    fixture.detectChanges();

    const jsonAntes = serializarBuilderModelAJson(component.model());
    expect(component.catalogosCentralesDisponiblesEnTab().map(item => item.catalogo.codigo)).toEqual([
      'CAT_CAPTURA_CENTRAL', 'CAT_NIVEL_RIESGO'
    ]);
    component.busquedaCatalogos.set('nivel de riesgo');
    expect(component.catalogosCentralesDisponiblesEnTab().map(item => item.catalogo.codigo)).toEqual(['CAT_NIVEL_RIESGO']);
    component.seleccionarCatalogoCentral(centrales[1]);
    expect(component.catalogoCentralActivo()?.elementos[0].valor).toBe('Bajo');
    expect(component.catalogoActivo()).toBeNull();
    expect(serializarBuilderModelAJson(component.model())).toBe(jsonAntes);
    expect(component.tieneCambiosLocalesSinGuardar()).toBe(false);
  });

  it('N5-BIBLIOTECA-DINAMICA: mantiene total estable, lista unificada y crecimiento sin autoimportar snapshots', () => {
    const crearCentral = (indice: number): CatalogoMatrices => ({
      id: 900 + indice,
      codigo: indice <= 4 ? `CAT_MAT_${indice}` : `CAT_BIB_${indice}`,
      nombre: indice <= 4 ? `Catálogo matemático ${indice}` : `Catálogo biblioteca ${indice}`,
      activo: true,
      version: 1,
      estado: 'APPROVED',
      hash: String(indice).repeat(64).slice(0, 64),
      rolSemantico: indice <= 4 ? 'CALCULO' : 'CAPTURA',
      elementos: [{ id: 9000 + indice, codigo: 'A', valor: `Valor ${indice}`, orden: 1, activo: true }]
    });
    const centrales = Array.from({ length: 15 }, (_, indice) => crearCentral(indice + 1));
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_BIBLIOTECA_DINAMICA',
      nombreFormulario: 'Formulario con snapshots locales',
      secciones: [{ id: 'sec_1', clave: 'sec_1', titulo: 'Datos', orden: 1, columnasPorFila: 1, campos: [] }],
      catalogos: centrales.slice(0, 11).map(central => ({
        codigo: central.codigo,
        nombre: `${central.nombre} local`,
        elementos: [{ codigo: 'LOCAL', valor: 'Snapshot local', orden: 1 }]
      }))
    }));
    component.catalogosCentrales = centrales;
    fixture.detectChanges();

    expect(component.catalogosBibliotecaCount()).toBe(15);
    expect(component.catalogosList()).toHaveLength(11);
    expect(component.catalogosFiltrados()).toHaveLength(15);
    component.busquedaCatalogos.set('CAT_MAT_');
    expect(component.catalogosFiltrados()).toHaveLength(4);
    expect(component.catalogosBibliotecaCount()).toBe(15);

    const centrales16 = [...centrales, crearCentral(16)];
    component.catalogosCentrales = centrales16;
    expect(component.catalogosBibliotecaCount()).toBe(16);
    expect(component.catalogosList()).toHaveLength(11);

    const centrales17 = [...centrales16, crearCentral(17)];
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_BIBLIOTECA_NUEVO',
      nombreFormulario: 'Formulario nuevo sin snapshots',
      secciones: [{ id: 'sec_1', clave: 'sec_1', titulo: 'Datos', orden: 1, columnasPorFila: 1, campos: [] }],
      catalogos: []
    }));
    component.catalogosCentrales = centrales17;
    fixture.detectChanges();
    expect(component.catalogosBibliotecaCount()).toBe(17);
    expect(component.catalogosList()).toHaveLength(0);
    expect(component.catalogosFiltrados()).toHaveLength(17);
  });

  it('N5-P04R: reutiliza snapshots locales compatibles sin depender de la revisión central', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_SNAPSHOT_LOCAL',
      nombreFormulario: 'Formulario con snapshot local',
      secciones: [{
        id: 'sec_1', clave: 'sec_1', titulo: 'Datos', orden: 1, columnasPorFila: 1,
        campos: [{ id: 'c1', clave: 'tipo', etiqueta: 'Tipo', tipo: 'selector-catalogo', codigoCatalogo: 'CAT_ANTERIOR', obligatorio: true, orden: 1 }]
      }],
      catalogos: [
        {
          codigo: 'CAT_LOCAL', nombre: 'Catálogo local',
          elementos: [{ codigo: 'A', valor: 'A', orden: 1 }],
          metadatosOriginales: { catalogoId: 700, revision: 4, hash: 'a'.repeat(64), rolSemantico: 'CAPTURA' }
        },
        {
          codigo: 'CAT_LEGACY', nombre: 'Catálogo legado',
          elementos: [{ codigo: 'L', valor: 'Legado', orden: 1 }]
        },
        {
          codigo: 'CAT_CALCULO_LOCAL', nombre: 'Cálculo local',
          elementos: [{ codigo: '1', valor: 'Bajo', orden: 1 }],
          metadatosOriginales: { rolSemantico: 'CALCULO' }
        }
      ]
    }));

    const snapshotAntes = catalogosDelModelo().find(c => c.codigo === 'CAT_LOCAL');
    component.catalogosCentrales = [{
      id: 700, codigo: 'CAT_LOCAL', nombre: 'Catálogo central DRAFT', activo: false, version: 5, estado: 'DRAFT',
      hash: 'b'.repeat(64), rolSemantico: 'CAPTURA', elementos: [{ id: 2, codigo: 'B', valor: 'B', orden: 1, activo: true }]
    }];
    component.seleccionarCampo(component.model().secciones[0].campos[0]);
    const campoLocal = campoActivoVigente();
    campoLocal.codigoCatalogo = 'CAT_LOCAL';
    component.alCambiarPropiedadCampo();

    expect(campoActivoVigente().codigoCatalogo).toBe('CAT_LOCAL');
    expect(component.model().secciones[0].campos[0].codigoCatalogo).toBe('CAT_LOCAL');
    expect(catalogosDelModelo()).toHaveLength(3);
    expect(catalogosDelModelo().find(c => c.codigo === 'CAT_LOCAL')).toEqual(snapshotAntes);

    component.catalogosCentralesError = 'Biblioteca central no disponible';
    component.model.update(model => ({
      ...model,
      secciones: model.secciones.map(sec => ({ ...sec, campos: sec.campos.map(c => ({ ...c, codigoCatalogo: 'CAT_ANTERIOR' })) }))
    }));
    component.seleccionarCampo(component.model().secciones[0].campos[0]);
    const campoLegado = campoActivoVigente();
    campoLegado.codigoCatalogo = 'CAT_LEGACY';
    component.alCambiarPropiedadCampo();
    expect(component.model().secciones[0].campos[0].codigoCatalogo).toBe('CAT_LEGACY');

    component.seleccionarCampo(component.model().secciones[0].campos[0]);
    const campoCentralNoVerificado = campoActivoVigente();
    campoCentralNoVerificado.codigoCatalogo = 'CAT_NUEVO_NO_VERIFICADO';
    component.alCambiarPropiedadCampo();
    expect(campoActivoVigente().codigoCatalogo).toBe('CAT_LEGACY');
    expect(component.model().catalogos).toHaveLength(3);
  });

  it('N5-P04R: rechaza revisiones centrales DRAFT e IN_REVIEW al asociar sin snapshot local', () => {
    crearComponente(JSON.stringify({
      codigoFormulario: 'FORM_CENTRAL_PENDIENTE',
      nombreFormulario: 'Formulario sin snapshot local',
      secciones: [{
        id: 'sec_1', clave: 'sec_1', titulo: 'Datos', orden: 1, columnasPorFila: 1,
        campos: [{ id: 'c1', clave: 'tipo', etiqueta: 'Tipo', tipo: 'selector-catalogo', codigoCatalogo: 'CAT_ANTERIOR', obligatorio: true, orden: 1 }]
      }],
      catalogos: []
    }));

    const probarEstadoPendiente = (estado: 'DRAFT' | 'IN_REVIEW') => {
      component.catalogosCentrales = [{
        id: 701, codigo: 'CAT_PENDIENTE', nombre: `Catálogo ${estado}`, activo: false, version: 2, estado,
        hash: '', rolSemantico: 'CAPTURA', elementos: [{ id: 1, codigo: 'A', valor: 'A', orden: 1, activo: true }]
      }];
      component.catalogosCentralesError = null;
      component.seleccionarCampo(component.model().secciones[0].campos[0]);
      const jsonAntes = serializarBuilderModelAJson(component.model());
      const editable = campoActivoVigente();
      editable.codigoCatalogo = 'CAT_PENDIENTE';
      component.alCambiarPropiedadCampo();

      expect(campoActivoVigente().codigoCatalogo).toBe('CAT_ANTERIOR');
      expect(component.model().secciones[0].campos[0].codigoCatalogo).toBe('CAT_ANTERIOR');
      expect(serializarBuilderModelAJson(component.model())).toBe(jsonAntes);
      expect(component.model().catalogos).toHaveLength(0);
    };

    probarEstadoPendiente('DRAFT');
    probarEstadoPendiente('IN_REVIEW');
  });
});
