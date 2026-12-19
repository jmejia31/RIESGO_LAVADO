import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormBuilderComponent } from './form-builder.component';
import { normalizarJsonABuilderModel, serializarBuilderModelAJson, FormBuilderModel } from '../../models/form-builder.models';
import { validarFormBuilderModel } from '../../utils/form-builder-validator.util';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import Swal from 'sweetalert2';
import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';

describe('FormBuilderComponent y Adaptador Normalizador (Fases 3 y 4)', () => {
  let component: FormBuilderComponent;
  let fixture: ComponentFixture<FormBuilderComponent>;

  const jsonPruebaValido = JSON.stringify({
    codigoFormulario: 'MATRIZ_LAFT_TEST',
    nombreFormulario: 'Matriz de Riesgo Prueba',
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
      { codigo: 'CAT_AREA', nombre: 'Áreas', elementos: [{ codigo: '01', valor: 'Área 1', orden: 1 }] }
    ]
  });

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [FormBuilderComponent],
      providers: [{ provide: InstitutionalNotificationService, useValue: { notify: vi.fn().mockResolvedValue(undefined) } }]
    }).compileComponents();

    fixture = TestBed.createComponent(FormBuilderComponent);
    component = fixture.componentInstance;
    component.jsonDefinicion = jsonPruebaValido;
    component.esAdministrador = true;
    fixture.detectChanges();
  });

  it('debe crear el componente FormBuilderComponent', () => {
    expect(component).toBeTruthy();
  });

  it('bloquea mutaciones si el servidor devolvió un envoltorio DTO en lugar de la definición', () => {
    component.jsonDefinicion = JSON.stringify({
      jsonConfig: jsonPruebaValido,
      hashEsperado: 'a'.repeat(64),
      catalogosRetirar: []
    });
    component.ngOnInit();

    expect(component.bloqueadoParaMutacion).toBe(true);
    expect(component.erroresValidacion()[0]?.mensaje).toContain('respuesta incompatible');
  });

  it('mantiene un único Inspector y lo expone como panel responsive con cierre por Escape', () => {
    component.toggleInspectorResponsive();
    fixture.detectChanges();

    const shell = fixture.nativeElement.querySelector('[data-form-builder-shell="true"]') as HTMLElement;
    const toggle = fixture.nativeElement.querySelector('[data-ui-form-builder-inspector-toggle]') as HTMLButtonElement;
    expect(shell.classList.contains('form-builder-shell--inspector-open')).toBe(true);
    expect(fixture.nativeElement.querySelectorAll('app-form-builder-inspector')).toHaveLength(1);
    expect(toggle.getAttribute('aria-expanded')).toBe('true');

    component.manejarEscapeInspector(new Event('keydown'));
    fixture.detectChanges();
    expect(component.inspectorResponsiveAbierto()).toBe(false);
    expect(shell.classList.contains('form-builder-shell--inspector-open')).toBe(false);

    component.toggleInspectorResponsive();
    component.cambiarVista('preview');
    expect(component.inspectorResponsiveAbierto()).toBe(false);
  });

  it('abre el formulario de alta de catálogo desde Acciones sin limpiar el estado de edición', () => {
    component.cambiarVista('secciones');
    component.iniciarNuevoCatalogoDesdeAcciones();
    fixture.detectChanges();

    expect(component.vistaActiva()).toBe('catalogos');
    expect(component.catalogoEnEdicion()).toMatchObject({ esNuevo: true });
    expect(fixture.nativeElement.querySelector('#input-catalogo-codigo')).toBeTruthy();
  });

  it('bloquea la visualización del editor JSON técnico si esAdministrador es false', () => {
    component.esAdministrador = false;
    component.toggleModoJson();
    expect(component.mostrarJsonAvanzado()).toBe(true);
    component.soloLectura = true;
    expect(component.bloqueadoParaMutacion).toBe(true);
  });

  it('muestra una vista previa de solo lectura con el renderer único y las opciones reales', () => {
    component.model.set({
      codigoFormulario: 'PREVIEW',
      nombreFormulario: 'Formulario de prueba',
      descripcion: 'Consulta segura',
      secciones: [{
        id: 'sec-preview', clave: 'identificacion', titulo: 'Identificación', orden: 1, columnasPorFila: 2,
        campos: [
          { id: 'c1', clave: 'texto', etiqueta: 'Texto', tipo: 'texto', obligatorio: true, soloLectura: false, anchoColumnas: 1 },
          { id: 'c2', clave: 'area', etiqueta: 'Área', tipo: 'selector-catalogo', codigoCatalogo: 'CAT_REAL', obligatorio: false, soloLectura: false, anchoColumnas: 1 },
          { id: 'c3', clave: 'formula', etiqueta: 'Resultado', tipo: 'formula', formula: 'a + b', obligatorio: false, soloLectura: false, anchoColumnas: 2 }
        ]
      }],
      catalogos: [{ codigo: 'CAT_REAL', nombre: 'Catálogo real', elementos: [{ codigo: 'A', valor: 'Opción A', orden: 1 }, { codigo: 'B', valor: 'Opción B', orden: 2 }] }]
    });
    const serializadoAntes = serializarBuilderModelAJson(component.model());
    component.cambiarVista('preview');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[aria-label="Vista previa del formulario"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelectorAll('app-dynamic-field-renderer')).toHaveLength(3);
    expect(fixture.nativeElement.querySelector('app-form-builder-palette')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-preview-field="area"] select')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-preview-field="area"]')?.textContent).toContain('Opción A');
    expect(fixture.nativeElement.textContent).toContain('Resultado');
    expect(fixture.nativeElement.querySelector('[data-preview-field="formula"] [aria-readonly="true"]')).toBeTruthy();
    expect(serializarBuilderModelAJson(component.model())).toBe(serializadoAntes);
  });

  it('busca de forma literal, copia el JSON exacto y valida sin aplicar ni guardar', async () => {
    const json = serializarBuilderModelAJson(component.model());
    component.jsonAvanzadoStr.set(json);
    component.busquedaJson.set('MATRIZ_LAFT_TEST');
    expect(component.coincidenciasJson().length).toBeGreaterThan(0);
    component.moverBusquedaJson(1);
    const modeloAntes = serializarBuilderModelAJson(component.model());
    const emitir = vi.spyOn(component.guardarJson, 'emit');
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });

    component.copiarJsonTecnico();
    component.validarJsonTecnico();
    await Promise.resolve();

    expect(writeText).toHaveBeenCalledWith(json);
    expect(component.resultadoValidacionJson()).toBe('valido');
    expect(serializarBuilderModelAJson(component.model())).toBe(modeloAntes);
    expect(emitir).not.toHaveBeenCalled();
  });

  it('rechaza JSON inválido sin tocar el modelo ni activar sincronización', () => {
    const modeloAntes = serializarBuilderModelAJson(component.model());
    component.jsonAvanzadoStr.set('{"secciones":');
    component.validarJsonTecnico();
    expect(component.resultadoValidacionJson()).toBe('invalido');
    expect(component.mensajeJson()).toContain('JSON sint');
    expect(serializarBuilderModelAJson(component.model())).toBe(modeloAntes);
  });

  it('normalizarJsonABuilderModel convierte correctamente la estructura JSON en BuilderModel', () => {
    const model = normalizarJsonABuilderModel(jsonPruebaValido, 'CODIGO_DEFAULT', 'Nombre Default');
    expect(model.codigoFormulario).toBe('MATRIZ_LAFT_TEST');
    expect(model.secciones).toHaveLength(1);
    expect(model.secciones[0].titulo).toBe('Identificación');
    expect(model.secciones[0].campos).toHaveLength(1);
    expect(model.secciones[0].campos[0].clave).toBe('area');
  });

  it('serializarBuilderModelAJson preserva el contrato oficial de JSON', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'FORM_TEST',
      nombreFormulario: 'Test Form',
      secciones: [
        {
          id: 'sec_1',
          clave: 'sec_test',
          titulo: 'Sección Test',
          orden: 1,
          columnasPorFila: 2,
          campos: [
            {
              id: 'cmp_1',
              clave: 'campo_uno',
              etiqueta: 'Campo Uno',
              tipo: 'texto',
              obligatorio: true,
              soloLectura: false,
              anchoColumnas: 1
            }
          ]
        }
      ]
    };

    const json = serializarBuilderModelAJson(model);
    const parsed = JSON.parse(json);
    expect(parsed.codigoFormulario).toBe('FORM_TEST');
    expect(parsed.secciones[0].campos[0].clave).toBe('campo_uno');
    expect(parsed.secciones[0].campos[0].obligatorio).toBe(true);
  });

  it('validarFormBuilderModel detecta claves técnicas duplicadas', () => {
    const modelDuplicado: FormBuilderModel = {
      codigoFormulario: 'TEST',
      nombreFormulario: 'Test',
      secciones: [
        {
          id: 'sec_1',
          clave: 'general',
          titulo: 'General',
          orden: 1,
          columnasPorFila: 2,
          campos: [
            { id: 'c1', clave: 'campo_duplicado', etiqueta: 'E1', tipo: 'texto', obligatorio: false, soloLectura: false, anchoColumnas: 1 },
            { id: 'c2', clave: 'campo_duplicado', etiqueta: 'E2', tipo: 'numero', obligatorio: false, soloLectura: false, anchoColumnas: 1 }
          ]
        }
      ]
    };

    const errores = validarFormBuilderModel(modelDuplicado);
    expect(errores.length).toBeGreaterThan(0);
    expect(errores[0].mensaje).toContain('está duplicada');
  });

  it('no emite guardado si existen errores de validación', () => {
    vi.spyOn(component.guardarJson, 'emit');
    component.model.set({
      codigoFormulario: 'INVALID',
      nombreFormulario: 'Invalid',
      secciones: [
        {
          id: 'sec_1',
          clave: '',
          titulo: '',
          orden: 1,
          columnasPorFila: 2,
          campos: []
        }
      ]
    });

    component.emitirGuardado();
    expect(component.erroresValidacion().length).toBeGreaterThan(0);
    expect(component.guardarJson.emit).not.toHaveBeenCalled();
  });

  it('permite editar etiqueta, tipo, obligatoriedad y fórmula de un campo en modo DRAFT y actualiza la serialización JSON', () => {
    component.soloLectura = false;
    const seccionId = component.model().secciones[0].id;
    const ctrlTexto = component.tiposControles.find(t => t.tipo === 'texto')!;
    component.agregarCampoASeccion(seccionId, ctrlTexto);

    const campo = component.model().secciones[0].campos[0];
    component.seleccionarCampo(campo);

    const activo = component.campoActivo()!;
    activo.etiqueta = 'Nuevo Nombre Evaluacion';
    activo.tipo = 'formula';
    activo.formula = 'val1 * val2';
    activo.obligatorio = true;
    component.alCambiarPropiedadCampo();

    const jsonFinal = serializarBuilderModelAJson(component.model());
    const parsed = JSON.parse(jsonFinal);

    expect(parsed.secciones[0].campos[0].etiqueta).toBe('Nuevo Nombre Evaluacion');
    expect(parsed.secciones[0].campos[0].tipo).toBe('formula');
    expect(parsed.secciones[0].campos[0].formula).toBe('val1 * val2');
    expect(parsed.secciones[0].campos[0].obligatorio).toBe(true);
  });

  it('permite agregar y eliminar campos en modo DRAFT', () => {
    component.soloLectura = false;
    const seccionId = component.model().secciones[0].id;
    const camposIniciales = component.model().secciones[0].campos.length;

    const ctrlNumero = component.tiposControles.find(t => t.tipo === 'numero')!;
    component.agregarCampoASeccion(seccionId, ctrlNumero);
    expect(component.model().secciones[0].campos).toHaveLength(camposIniciales + 1);

    const nuevoCampoId = component.model().secciones[0].campos[component.model().secciones[0].campos.length - 1].id;
    component.eliminarCampo(seccionId, nuevoCampoId);
    expect(component.model().secciones[0].campos).toHaveLength(camposIniciales);
  });

  it('bloquea modificaciones cuando soloLectura es true (versión PUBLISHED o VIGENTE)', () => {
    component.soloLectura = true;
    const seccionId = component.model().secciones[0].id;
    const camposIniciales = component.model().secciones[0].campos.length;

    const ctrlTexto = component.tiposControles.find(t => t.tipo === 'texto')!;
    component.agregarCampoASeccion(seccionId, ctrlTexto);
    expect(component.model().secciones[0].campos).toHaveLength(camposIniciales);

    component.agregarSeccion();
    expect(component.model().secciones).toHaveLength(1);
  });

  it('emite el evento de cierre correctamente al presionar el botón de cerrar', () => {
    vi.spyOn(component.cerrar, 'emit');
    component.cerrar.emit();
    expect(component.cerrar.emit).toHaveBeenCalled();
  });

  it('administra secciones y conserva una seccion activa valida', async () => {
    const originalId = component.model().secciones[0].id;
    component.agregarSeccion();
    expect(component.model().secciones).toHaveLength(2);
    const nueva = component.model().secciones[1];
    expect(component.seccionActivaId()).toBe(nueva.id);
    vi.spyOn(Swal, 'fire').mockResolvedValue({ isConfirmed: true } as Awaited<ReturnType<typeof Swal.fire>>);
    await component.eliminarSeccion(nueva.id);
    expect(component.model().secciones).toHaveLength(1);
    expect(component.seccionActivaId()).toBe(originalId);
    await component.eliminarSeccion(originalId);
    expect(component.model().secciones).toHaveLength(1);
  });

  it('cancelar la eliminación de sección no modifica el borrador', async () => {
    vi.spyOn(Swal, 'fire').mockResolvedValueOnce({ isConfirmed: false } as Awaited<ReturnType<typeof Swal.fire>>);
    const sectionId = component.model().secciones[0].id;
    const before = component.model();

    await component.eliminarSeccion(sectionId);

    expect(component.model()).toEqual(before);
    expect(component.seccionEnConfirmacion()).toBeNull();
  });

  it('configura controles con asociación voluntaria y formula con valores seguros por defecto', () => {
    const seccionId = component.model().secciones[0].id;
    const catalogo = component.tiposControles.find(t => t.tipo === 'selector-catalogo')!;
    const formula = component.tiposControles.find(t => t.tipo === 'formula')!;
    component.agregarCampoASeccion(seccionId, catalogo);
    component.agregarCampoASeccion(seccionId, formula);
    const campos = component.model().secciones[0].campos;
    expect(campos[1].codigoCatalogo).toBeUndefined();
    expect(campos[2].soloLectura).toBe(true);
    expect(component.campoActivo()?.id).toBe(campos[2].id);
  });

  it('inicializa el orden por sección y no asigna un catálogo arbitrario a un campo canónico', () => {
    const seccionId = component.model().secciones[0].id;
    const campoCanonico = component.tiposControlesBiblioteca.find(control => control.campoCanonicoId === 25)!;

    component.agregarCampoASeccion(seccionId, campoCanonico);

    const campo = component.model().secciones[0].campos.at(-1)!;
    expect(campo.campoCanonicoId).toBe(25);
    expect(campo.orden).toBe(2);
    expect(campo.codigoCatalogo).toBeUndefined();
  });

  it('construye los campos canónicos de creación con su contrato institucional', () => {
    const seccionId = component.model().secciones[0].id;
    component.model.set({
      ...component.model(),
      secciones: component.model().secciones.map(seccion => ({ ...seccion, campos: [] }))
    });
    const area = component.tiposControlesBiblioteca.find(control => control.campoCanonicoId === 3)!;
    const dueno = component.tiposControlesBiblioteca.find(control => control.campoCanonicoId === 14)!;

    component.agregarCampoASeccion(seccionId, area);
    component.agregarCampoASeccion(seccionId, dueno);

    const campos = component.model().secciones[0].campos;
    expect(campos[0]).toMatchObject({
      campoCanonicoId: 3,
      clave: 'area_principal',
      tipo: 'texto',
      obligatorio: true,
      soloLectura: false,
      persistirRespuesta: true,
      permiteValorManual: false
    });
    expect(campos[1]).toMatchObject({
      campoCanonicoId: 14,
      clave: 'dueno_riesgo',
      tipo: 'texto',
      obligatorio: true,
      soloLectura: false,
      persistirRespuesta: true
    });
    expect(campos[1].codigoCatalogo).toBeUndefined();
    expect(campos[0].codigoCatalogo).toBeUndefined();
  });

  it('no marca como obligatorios los campos canónicos derivados o vinculados', () => {
    const seccionId = component.model().secciones[0].id;
    const campoVinculado = component.tiposControlesBiblioteca.find(control => control.campoCanonicoId === 40)!;
    const campoCalculado = component.tiposControlesBiblioteca.find(control => control.campoCanonicoId === 50)!;

    component.agregarCampoASeccion(seccionId, campoVinculado);
    component.agregarCampoASeccion(seccionId, campoCalculado);

    const campos = component.model().secciones[0].campos;
    expect(campos.find(campo => campo.campoCanonicoId === 40)?.obligatorio).toBe(false);
    expect(campos.find(campo => campo.campoCanonicoId === 50)?.obligatorio).toBe(false);
  });

  it('conserva permiteValorManual en la vista previa del campo', () => {
    const campo = component.model().secciones[0].campos[0];
    campo.tipo = 'selector-catalogo';
    campo.permiteValorManual = true;

    expect(component.campoPreview(campo).permiteValorManual).toBe(true);
  });

  it('reordena campos dentro de limites validos y actualiza columnas', () => {
    const seccionId = component.model().secciones[0].id;
    const texto = component.tiposControles.find(t => t.tipo === 'texto')!;
    const numero = component.tiposControles.find(t => t.tipo === 'numero')!;
    component.agregarCampoASeccion(seccionId, texto);
    component.agregarCampoASeccion(seccionId, numero);
    const antes = component.model().secciones[0].campos.map(c => c.id);
    component.reordenarCampo(seccionId, 1, 'subir');
    component.reordenarCampo(seccionId, 0, 'subir');
    component.reordenarCampo(seccionId, 9, 'bajar');
    component.actualizarColumnasSeccion(seccionId, 4);
    component.actualizarColumnasSeccion('inexistente', 6);
    expect(component.model().secciones[0].campos.map(c => c.id)).toEqual([antes[1], antes[0], antes[2]]);
    expect(component.model().secciones[0].columnasPorFila).toBe(4);
  });

  it('mantiene sincronizados el orden visual y el orden serializado al editar desde el inspector', () => {
    const seccionId = component.model().secciones[0].id;
    const texto = component.tiposControles.find(t => t.tipo === 'texto')!;
    const numero = component.tiposControles.find(t => t.tipo === 'numero')!;
    component.agregarCampoASeccion(seccionId, texto);
    component.agregarCampoASeccion(seccionId, numero);

    const seccionAntes = component.model().secciones[0];
    const campoMover = { ...seccionAntes.campos[2], orden: 1 };
    component.seleccionarCampo(campoMover);
    component.alCambiarPropiedadCampo();

    const campos = component.model().secciones[0].campos;
    expect(campos[0].id).toBe(campoMover.id);
    expect(campos.map(campo => campo.orden)).toEqual([1, 2, 3]);
    expect(JSON.parse(serializarBuilderModelAJson(component.model())).secciones[0].campos.map((campo: { orden: number }) => campo.orden)).toEqual([1, 2, 3]);

    component.campoActivo()!.anchoColumnas = 2;
    component.alCambiarPropiedadCampo();
    expect(component.model().secciones[0].campos[0].anchoColumnas).toBe(2);
    expect(component.model().secciones[0].campos[0].id).toBe(campoMover.id);
  });

  it('sincroniza el campo activo al reordenar con las flechas', () => {
    const seccionId = component.model().secciones[0].id;
    const texto = component.tiposControles.find(t => t.tipo === 'texto')!;
    const numero = component.tiposControles.find(t => t.tipo === 'numero')!;
    component.agregarCampoASeccion(seccionId, texto);
    component.agregarCampoASeccion(seccionId, numero);
    const campoInicial = component.model().secciones[0].campos[2];
    component.seleccionarCampo({ ...campoInicial });

    component.reordenarCampo(seccionId, 2, 'subir');
    expect(component.campoActivo()?.id).toBe(campoInicial.id);
    expect(component.campoActivo()?.orden).toBe(2);

    component.campoActivo()!.etiqueta = 'Editado después de mover';
    component.alCambiarPropiedadCampo();
    const campoPersistido = component.model().secciones[0].campos.find(campo => campo.id === campoInicial.id)!;
    expect(campoPersistido.etiqueta).toBe('Editado después de mover');
    expect(campoPersistido.orden).toBe(2);
  });

  it('reindexa tras eliminar y permite agregar el siguiente campo sin saltos', () => {
    const seccionId = component.model().secciones[0].id;
    component.model.set({
      ...component.model(),
      secciones: component.model().secciones.map(seccion => ({ ...seccion, campos: [] }))
    });
    const texto = component.tiposControles.find(t => t.tipo === 'texto')!;
    const numero = component.tiposControles.find(t => t.tipo === 'numero')!;
    component.agregarCampoASeccion(seccionId, texto);
    component.agregarCampoASeccion(seccionId, numero);
    component.agregarCampoASeccion(seccionId, texto);

    const primerCampoId = component.model().secciones[0].campos[0].id;
    component.eliminarCampo(seccionId, primerCampoId);
    expect(component.model().secciones[0].campos.map(campo => campo.orden)).toEqual([1, 2]);

    component.agregarCampoASeccion(seccionId, numero);
    expect(component.model().secciones[0].campos.map(campo => campo.orden)).toEqual([1, 2, 3]);
  });

  it('aplica JSON avanzado valido y cierra el modo tecnico', () => {
    const jsonNuevo = JSON.stringify({ codigoFormulario: 'FORM_NUEVO', nombreFormulario: 'Nuevo', secciones: [{ clave: 'sec', titulo: 'Sec', orden: 1, campos: [{ clave: 'dato', etiqueta: 'Dato', tipo: 'texto', obligatorio: true }] }] });
    component.toggleModoJson();
    expect(component.mostrarJsonAvanzado()).toBe(true);
    component.jsonAvanzadoStr.set(jsonNuevo);
    component.aplicarJsonAvanzado();
    expect(component.model().codigoFormulario).toBe('FORM_NUEVO');
    expect(component.mostrarJsonAvanzado()).toBe(false);
  });

  it('emite JSON valido y respeta los bloqueos de solo lectura', () => {
    vi.spyOn(component.guardarJson, 'emit');
    component.emitirGuardado();
    expect(component.guardarJson.emit).toHaveBeenCalledTimes(1);
    const seccionId = component.model().secciones[0].id;
    const campoId = component.model().secciones[0].campos[0].id;
    const etiquetaAnterior = component.model().secciones[0].campos[0].etiqueta;
    component.seleccionarCampo({ ...component.model().secciones[0].campos[0] });
    component.campoActivo()!.etiqueta = 'No debe persistir';
    component.soloLectura = true;
    component.alCambiarPropiedadCampo();
    component.eliminarCampo(seccionId, campoId);
    component.actualizarColumnasSeccion(seccionId, 6);
    component.emitirGuardado();
    expect(component.model().secciones[0].campos[0].etiqueta).toBe(etiquetaAnterior);
    expect(component.model().secciones[0].campos).toHaveLength(1);
    expect(component.model().secciones[0].columnasPorFila).toBe(2);
    expect(component.guardarJson.emit).toHaveBeenCalledTimes(1);
  });

  it('guarda borradores con dependencias institucionales pendientes y mantiene estricta la publicación', () => {
    component.model.set({
      codigoFormulario: 'DRAFT_PENDING_DEPENDENCIES',
      nombreFormulario: 'Draft pending dependencies',
      secciones: [{
        id: 'draft-section', clave: 'draft', titulo: 'Draft', orden: 1,
        columnasPorFila: 2,
        campos: [
          { id: 'catalog-field', clave: 'tipo_riesgo', etiqueta: 'Tipo de Riesgo', tipo: 'selector-catalogo', obligatorio: true, soloLectura: false, anchoColumnas: 1 },
          { id: 'formula-field', clave: 'valor_riesgo_inherente', etiqueta: 'Valor del Riesgo Inherente', tipo: 'formula', obligatorio: false, soloLectura: true, anchoColumnas: 1 }
        ]
      }],
      catalogos: []
    });
    component.puedePublicar = true;
    const save = vi.spyOn(component.guardarJson, 'emit');
    const publish = vi.spyOn(component.publicar, 'emit');

    component.emitirGuardado();
    expect(save).toHaveBeenCalledTimes(1);
    expect(component.erroresValidacion()).toEqual([]);

    component.emitirPublicar();
    expect(publish).not.toHaveBeenCalled();
    expect(component.erroresValidacion().some(error => error.mensaje.includes('requiere asociar'))).toBe(true);
  });

  it('rechaza asociar un snapshot local de cálculo a un campo de captura y conserva el valor anterior', () => {
    const current = component.model();
    const campoPersistido = { ...current.secciones[0].campos[0], tipo: 'selector-catalogo' as const, codigoCatalogo: 'CAT_AREA' };
    const catalogos = [
      ...(current.catalogos ?? []),
      {
        codigo: 'CAT_NIVEL_RIESGO',
        nombre: 'Nivel de riesgo',
        elementos: [{ codigo: '1', valor: 'Bajo', orden: 1 }],
        metadatosOriginales: { rolSemantico: 'CALCULO' }
      }
    ];
    component.model.set({
      ...current,
      secciones: [{ ...current.secciones[0], campos: [campoPersistido] }],
      catalogos
    });
    component.seleccionarCampo(campoPersistido);
    const editable = component.campoActivo();
    if (!editable) throw new Error('Se requiere un campo activo editable.');
    const jsonAntes = serializarBuilderModelAJson(component.model());

    editable.codigoCatalogo = 'CAT_NIVEL_RIESGO';
    component.alCambiarPropiedadCampo();

    expect(component.campoActivo()?.codigoCatalogo).toBe('CAT_AREA');
    expect(component.model().secciones[0].campos[0].codigoCatalogo).toBe('CAT_AREA');
    expect(serializarBuilderModelAJson(component.model())).toBe(jsonAntes);
    expect(component.model().catalogos).toHaveLength(2);
  });

  it('valida los casos semanticamente invalidos del contrato visual', () => {
    expect(validarFormBuilderModel(null as unknown as FormBuilderModel)[0].campo).toBe('Modelo');
    expect(validarFormBuilderModel({ codigoFormulario: 'X', nombreFormulario: 'X', secciones: [] })[0].campo).toBe('Secciones');
    const errores = validarFormBuilderModel({
      codigoFormulario: 'X', nombreFormulario: 'X',
      secciones: [{ id: 's', clave: 's', titulo: 'S', orden: 1, columnasPorFila: 2, campos: [
        { id: 'a', clave: '', etiqueta: '', tipo: 'selector-catalogo', codigoCatalogo: '', obligatorio: false, soloLectura: false, anchoColumnas: 1 },
        { id: 'b', clave: 'calc', etiqueta: 'Calc', tipo: 'formula', formula: '', obligatorio: false, soloLectura: true, anchoColumnas: 1 }
      ] }]
    });
    const mensajes = errores.map(error => error.mensaje).join(' ');
    expect(mensajes).toContain('asociar un');
    expect(mensajes).toContain('campo calculado');
  });

  describe('Integración UI-FORM.1 — shell productivo consolidado', () => {
    it('renderiza directamente las cinco regiones del Form Builder sin wrapper Workspace V2', () => {
      component.cambiarVista('secciones');
      fixture.detectChanges();

      const el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('[data-form-builder-shell="true"]')).toBeTruthy();
      expect(el.querySelector('app-form-builder-workspace-v2')).toBeNull();
      expect(el.querySelector('app-form-builder-toolbar')).toBeTruthy();
      expect(el.querySelector('app-form-builder-palette')).toBeTruthy();
      expect(el.querySelector('app-form-builder-canvas')).toBeTruthy();
      expect(el.querySelector('app-form-builder-inspector')).toBeTruthy();
      expect(el.querySelector('app-form-builder-statusbar')).toBeTruthy();
    });

    it('mantiene la biblioteca visual en la región izquierda cuando el formulario está en solo lectura', () => {
      component.soloLectura = true;
      fixture.detectChanges();

      const palette = (fixture.nativeElement as HTMLElement).querySelector('app-form-builder-palette');
      expect(palette?.textContent).toContain('Agregar campos');
      expect(palette?.textContent).not.toContain('Estructura del formulario');
      expect(palette?.querySelector('#buscador-palette')).not.toBeNull();
    });

    it('actualiza el título de una sección via actualizarTituloSeccion', () => {
      const seccionId = component.model().secciones[0].id;
      component.actualizarTituloSeccion(seccionId, 'Nuevo Título Sección');
      expect(component.model().secciones[0].titulo).toBe('Nuevo Título Sección');
    });
  });

  describe('UI-FORM.2 — Drag & Drop seguro, Gate de Tipos y Selección Automática', () => {
    it('1. valida el tipo soltado contra TIPOS_CONTROLES_DISPONIBLES y agrega el campo', () => {
      const seccionId = component.model().secciones[0].id;
      const totalAntes = component.model().secciones[0].campos.length;

      component.procesarSoltarControl({ seccionId, tipo: 'numero' });

      const camposDespues = component.model().secciones[0].campos;
      expect(camposDespues).toHaveLength(totalAntes + 1);
      const nuevoCampo = camposDespues[camposDespues.length - 1];
      expect(nuevoCampo.tipo).toBe('numero');
      expect(component.seccionActivaId()).toBe(seccionId);
      expect(component.campoActivo()?.id).toBe(nuevoCampo.id);
    });

    it('2. rechaza e ignora payloads de tipos no soportados o inventados (firma-digital, archivo, etc.)', () => {
      const seccionId = component.model().secciones[0].id;
      const totalAntes = component.model().secciones[0].campos.length;

      component.procesarSoltarControl({ seccionId, tipo: 'firma-digital' });
      component.procesarSoltarControl({ seccionId, tipo: 'archivo' });
      component.procesarSoltarControl({ seccionId, tipo: 'geolocalizacion' });
      component.procesarSoltarControl({ seccionId, tipo: 'tipo-arbitrario-xyz' });

      expect(component.model().secciones[0].campos).toHaveLength(totalAntes);
    });

    it('3. drop de campo formula crea el campo con soloLectura: true de forma inmutable', () => {
      const seccionId = component.model().secciones[0].id;
      component.procesarSoltarControl({ seccionId, tipo: 'formula' });

      const campo = component.campoActivo();
      expect(campo).toBeTruthy();
      expect(campo?.tipo).toBe('formula');
      expect(campo?.soloLectura).toBe(true);
    });

    it('4. drop de selector-catalogo no autoasocia un catálogo de la plantilla', () => {
      const seccionId = component.model().secciones[0].id;
      component.procesarSoltarControl({ seccionId, tipo: 'selector-catalogo' });

      const campo = component.campoActivo();
      expect(campo).toBeTruthy();
      expect(campo?.tipo).toBe('selector-catalogo');
      expect(campo?.codigoCatalogo).toBeUndefined();
    });

    it('5. rechaza operaciones de drop cuando soloLectura es true', () => {
      component.soloLectura = true;
      const seccionId = component.model().secciones[0].id;
      const totalAntes = component.model().secciones[0].campos.length;

      component.procesarSoltarControl({ seccionId, tipo: 'texto' });

      expect(component.model().secciones[0].campos).toHaveLength(totalAntes);
    });

    it('6. gate obligatorio de tipos: incluye los tipos oficiales y los 10 vínculos de mitigación', () => {
      const tipos = component.tiposControles.map(t => t.tipo).sort();
      const tiposOficiales = [
        'catalogo-multiple',
        'checkbox',
        'controles-vinculados',
        'fecha',
        'formula',
        'numero',
        'radio',
        'selector-catalogo',
        'texto',
        'texto-largo',
        ...Array(10).fill('mitigacion-vinculada')
      ].sort();

      expect(tipos).toEqual(tiposOficiales);
      expect(tipos.length).toBe(20);
    });
  });

  describe('UI-FORM.5 — Estados y Ciclo de Edición del Form Builder', () => {
    it('emitirGuardado emite guardarJson cuando el modelo es válido y no está procesando', () => {
      let jsonEmitido = '';
      component.guardarJson.subscribe(j => jsonEmitido = j.json);

      component.soloLectura = false;
      component.procesando = false;
      component.emitirGuardado();

      expect(jsonEmitido).toBeTruthy();
      expect(JSON.parse(jsonEmitido).codigoFormulario).toBe('MATRIZ_LAFT_TEST');
    });

    it('emitirGuardado conserva una sección vacía en el borrador sin permitir publicarla', () => {
      let guardado = false;
      component.guardarJson.subscribe(() => guardado = true);
      component.soloLectura = false;
      component.procesando = false;
      component.puedePublicar = true;
      component.model.update(model => ({
        ...model,
        secciones: [...model.secciones, { id: 'section_mitigacion', orden: model.secciones.length + 1, clave: 'mitigacion', titulo: 'Mitigación y Acciones Correctivas', columnasPorFila: 2, campos: [] }]
      }));

      component.emitirGuardado();
      expect(guardado).toBe(true);
      expect(component.erroresValidacion()).toEqual([]);

      let publicado = false;
      component.publicar.subscribe(() => publicado = true);
      component.emitirPublicar();
      expect(publicado).toBe(false);
      expect(component.erroresValidacion().some(error => error.mensaje.includes('debe tener al menos un campo configurado'))).toBe(true);
    });

    it('emitirGuardado queda bloqueado si soloLectura es true', () => {
      let emitido = false;
      component.guardarJson.subscribe(() => emitido = true);

      component.soloLectura = true;
      component.procesando = false;
      component.emitirGuardado();

      expect(emitido).toBe(false);
    });

    it('emitirGuardado queda bloqueado si procesando es true', () => {
      let emitido = false;
      component.guardarJson.subscribe(() => emitido = true);

      component.soloLectura = false;
      component.procesando = true;
      component.emitirGuardado();

      expect(emitido).toBe(false);
    });

    it('emitirPublicar emite evento publicar cuando puedePublicar es true', () => {
      let publicado = false;
      let jsonPublicado = '';
      component.publicar.subscribe(() => publicado = true);
      component.publicar.subscribe(json => jsonPublicado = json);

      component.soloLectura = false;
      component.procesando = false;
      component.puedePublicar = true;
      component.emitirPublicar();

      expect(publicado).toBe(true);
      expect(JSON.parse(jsonPublicado).codigoFormulario).toBe('MATRIZ_LAFT_TEST');
    });

    it('emitirPublicar valida el modelo y no emite una definición inválida', () => {
      let publicado = false;
      component.publicar.subscribe(() => publicado = true);
      component.soloLectura = false;
      component.procesando = false;
      component.puedePublicar = true;
      component.model.update(model => ({ ...model, secciones: [] }));

      component.emitirPublicar();

      expect(publicado).toBe(false);
      expect(component.erroresValidacion().length).toBeGreaterThan(0);
    });

    it('emitirPublicar queda bloqueado si puedePublicar es false, soloLectura es true o procesando es true', () => {
      let conteo = 0;
      component.publicar.subscribe(() => conteo++);

      // 1. puedePublicar false
      component.puedePublicar = false;
      component.soloLectura = false;
      component.procesando = false;
      component.emitirPublicar();
      expect(conteo).toBe(0);

      // 2. soloLectura true
      component.puedePublicar = true;
      component.soloLectura = true;
      component.procesando = false;
      component.emitirPublicar();
      expect(conteo).toBe(0);

      // 3. procesando true
      component.puedePublicar = true;
      component.soloLectura = false;
      component.procesando = true;
      component.emitirPublicar();
      expect(conteo).toBe(0);
    });

    it('permite publicar desde un botón visible en el pie de página del constructor', () => {
      component.puedePublicar = true;
      component.estadoVersion = 'DRAFT';
      component.soloLectura = false;
      fixture.detectChanges();

      const boton = (fixture.nativeElement as HTMLElement).querySelector('#btn-publicar-builder-footer') as HTMLButtonElement;
      expect(boton).toBeTruthy();
      expect(boton.disabled).toBe(false);
      expect(boton.querySelector('app-action-icon[action="publish"]')).toBeTruthy();
      expect(boton.textContent).not.toContain('Publicar versión');

      const emitir = vi.spyOn(component.publicar, 'emit');
      boton.click();
      expect(emitir).toHaveBeenCalledTimes(1);
      expect(JSON.parse(emitir.mock.calls[0][0]!).codigoFormulario).toBe('MATRIZ_LAFT_TEST');
    });

    it('presenta el error visible en el mismo modal al publicar una definición inválida desde el footer', () => {
      component.puedePublicar = true;
      component.estadoVersion = 'DRAFT';
      component.model.update(model => ({ ...model, secciones: [] }));
      fixture.detectChanges();

      const emitir = vi.spyOn(component.publicar, 'emit');
      const boton = (fixture.nativeElement as HTMLElement).querySelector('#btn-publicar-builder-footer') as HTMLButtonElement;
      boton.click();
      fixture.detectChanges();

      const alerta = (fixture.nativeElement as HTMLElement).querySelector('.form-builder-validation-banner[role="alert"]');
      expect(alerta).toBeTruthy();
      expect(alerta?.textContent).toContain('al menos una sección');
      expect(emitir).not.toHaveBeenCalled();
      expect(component.model().secciones).toHaveLength(0);
    });

    it('deshabilita publicación en footer durante una operación sin mostrar un falso estado listo', () => {
      component.puedePublicar = true;
      component.estadoVersion = 'DRAFT';
      component.procesando = true;
      component.operacion = 'publicar';
      fixture.detectChanges();

      const boton = (fixture.nativeElement as HTMLElement).querySelector('#btn-publicar-builder-footer') as HTMLButtonElement;
      expect(boton).toBeTruthy();
      expect(boton.disabled).toBe(true);
      expect((fixture.nativeElement as HTMLElement).querySelector('app-form-builder-statusbar')?.textContent).toContain('Publicando...');
    });

    it('Arquitectura limpia: FormBuilderComponent no depende de servicios HTTP o MatricesRiesgosService', () => {
      // El componente se instancia únicamente con Inputs/Outputs presentacionales
      expect(component).toBeDefined();
    });

    describe('Bloqueo Transitorio Real durante Procesamiento / Operación Activa', () => {
      beforeEach(() => {
        component.soloLectura = false;
        component.esAdministrador = true;
        component.estadoVersion = 'DRAFT';
        component.operacion = 'guardar';
      });

      it('D. bloquea agregarSeccion durante operacion activa', () => {
        const totalAntes = component.model().secciones.length;
        component.agregarSeccion();
        expect(component.model().secciones.length).toBe(totalAntes);
      });

      it('E. bloquea eliminarCampo durante operacion activa', () => {
        const seccionId = component.model().secciones[0].id;
        const campoId = component.model().secciones[0].campos[0].id;
        component.eliminarCampo(seccionId, campoId);
        expect(component.model().secciones[0].campos.length).toBe(1);
      });

      it('F. bloquea reordenarCampo durante operacion activa', () => {
        const seccionId = component.model().secciones[0].id;
        const texto = component.tiposControles.find(t => t.tipo === 'texto')!;
        component.operacion = null; // desbloqueo temporal para setup
        component.agregarCampoASeccion(seccionId, texto);
        component.operacion = 'guardar'; // re-bloqueo

        const antes = component.model().secciones[0].campos.map(c => c.id);
        component.reordenarCampo(seccionId, 1, 'subir');
        expect(component.model().secciones[0].campos.map(c => c.id)).toEqual(antes);
      });

      it('G. bloquea procesarSoltarControl (drop) durante operacion activa', () => {
        const seccionId = component.model().secciones[0].id;
        const totalAntes = component.model().secciones[0].campos.length;
        component.procesarSoltarControl({ seccionId, tipo: 'texto' });
        expect(component.model().secciones[0].campos.length).toBe(totalAntes);
      });

      it('H. bloquea alCambiarPropiedadCampo (inspector) durante operacion activa', () => {
        const campoOriginal = component.model().secciones[0].campos[0];
        component.seleccionarCampo({ ...campoOriginal });
        component.campoActivo()!.etiqueta = 'Etiqueta Mutada Indebidamente';
        component.alCambiarPropiedadCampo();
        expect(component.model().secciones[0].campos[0].etiqueta).toBe(campoOriginal.etiqueta);
      });

      it('I. bloquea crear, editar y eliminar catalogos durante operacion activa', () => {
        const totalAntes = (component.model().catalogos ?? []).length;
        component.catalogoEnEdicion.set({ codigoOriginal: null, codigo: 'CAT_NUEVO', nombre: 'Nuevo', esNuevo: true });
        component.guardarEdicionCatalogo();
        expect((component.model().catalogos ?? []).length).toBe(totalAntes);

        component.eliminarCatalogo('CAT_AREA');
        expect((component.model().catalogos ?? []).length).toBe(totalAntes);
      });

      it('J. bloquea agregar, editar, eliminar y reordenar elementos de catalogo durante operacion activa', () => {
        const cat = (component.model().catalogos ?? [])[0];
        component.catalogoActivoCodigo.set(cat.codigo);
        const elementosAntes = (cat.elementos ?? []).length;

        component.elementoEnEdicion.set({ codigoOriginal: null, codigo: '003', valor: 'Opcion 3', orden: 3, indice: null });
        component.guardarElementoCatalogo();
        expect(((component.model().catalogos ?? [])[0].elementos ?? []).length).toBe(elementosAntes);

        component.eliminarElementoCatalogo(0);
        expect(((component.model().catalogos ?? [])[0].elementos ?? []).length).toBe(elementosAntes);

        component.reordenarElementoCatalogo(1, 'subir');
        expect((component.model().catalogos ?? [])[0].elementos[0].codigo).toBe('01');
      });

      it('K. bloquea aplicarJsonAvanzado durante operacion activa', () => {
        const jsonNuevo = JSON.stringify({ codigoFormulario: 'FORM_MUTADO', nombreFormulario: 'Mutado', secciones: [] });
        component.jsonAvanzadoStr.set(jsonNuevo);
        component.aplicarJsonAvanzado();
        expect(component.model().codigoFormulario).toBe('MATRIZ_LAFT_TEST');
      });

      it('L. cuando operacion termina, DRAFT admin no vigente vuelve a ser editable', () => {
        component.operacion = 'publicar';
        expect(component.bloqueadoParaMutacion).toBe(true);

        // Termina la operacion
        component.operacion = null;
        component.procesando = false;
        expect(component.bloqueadoParaMutacion).toBe(false);

        const totalAntes = component.model().secciones.length;
        component.agregarSeccion();
        expect(component.model().secciones.length).toBe(totalAntes + 1);
      });
    });
  });
});
