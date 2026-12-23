import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { FormBuilderInspectorComponent, InspectorCatalogoOption } from './form-builder-inspector.component';
import { CampoBuilderModel, TIPOS_CONTROLES_DISPONIBLES } from '../../../models/form-builder.models';

describe('FormBuilderInspectorComponent — UI-FORM.4 Inspector Profesional', () => {
  let component: FormBuilderInspectorComponent;
  let fixture: ComponentFixture<FormBuilderInspectorComponent>;

  const mockCatalogos: InspectorCatalogoOption[] = [
    { codigo: 'CAT_AREAS', nombre: 'Áreas Institucionales', cantidadElementos: 3 },
    { codigo: 'CAT_RIESGO', nombre: 'Niveles de Riesgo', cantidadElementos: 2 }
  ];

  const crearCampoMock = (tipo: any = 'texto'): CampoBuilderModel => ({
    id: 'cmp_test_1',
    clave: 'campo_uno',
    etiqueta: 'Campo Uno',
    descripcion: 'Descripción del campo',
    tipo,
    obligatorio: false,
    soloLectura: false,
    placeholder: 'Ingrese valor...',
    textoAyuda: 'Ayuda para el usuario',
    anchoColumnas: 2,
    codigoCatalogo: 'CAT_AREAS',
    opciones: ['Opción A', 'Opción B'],
    formula: 'val1 * val2'
  });

  const abrirSeccion = (seccion: 'general' | 'reglas' | 'datos' | 'presentacion' | 'condiciones' | 'ayuda'): void => {
    component.toggleSeccion(seccion);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [FormBuilderInspectorComponent, FormsModule]
    }).compileComponents();

    fixture = TestBed.createComponent(FormBuilderInspectorComponent);
    component = fixture.componentInstance;
    component.tiposControles = [...TIPOS_CONTROLES_DISPONIBLES];
    component.catalogosDisponibles = [...mockCatalogos];
    component.soloLectura = false;
  });

  describe('1. Empty State', () => {
    it('muestra empty-state cuando campoActivo es null y no renderiza el formulario de edición', () => {
      component.campoActivo = null;
      fixture.detectChanges();

      const el = fixture.nativeElement as HTMLElement;
      expect(el.textContent).toContain('Seleccione un campo en el lienzo para editar sus propiedades');
      expect(el.querySelector('input')).toBeNull();
      expect(el.querySelector('select')).toBeNull();
    });
  });

  describe('2. Grupo: GENERAL', () => {
    beforeEach(() => {
      component.campoActivo = crearCampoMock('texto');
      fixture.detectChanges();
    });

    it('renderiza etiqueta, clave, tipo y descripción', () => {
      const el = fixture.nativeElement as HTMLElement;
      const inputEtiqueta = el.querySelector('#prop-etiqueta-cmp_test_1') as HTMLInputElement;
      const inputClave = el.querySelector('#prop-clave-cmp_test_1') as HTMLInputElement;
      const selectTipo = el.querySelector('#prop-tipo-cmp_test_1') as HTMLSelectElement;
      const textareaDesc = el.querySelector('#prop-desc-cmp_test_1') as HTMLTextAreaElement;

      expect(inputEtiqueta.value).toBe('Campo Uno');
      expect(inputClave.value).toBe('campo_uno');
      expect(selectTipo.value).toBe('texto');
      expect(textareaDesc.value).toBe('Descripción del campo');
    });

    it('el selector de tipos contiene las opciones oficiales y los vínculos de mitigación', () => {
      const el = fixture.nativeElement as HTMLElement;
      const selectTipo = el.querySelector('#prop-tipo-cmp_test_1') as HTMLSelectElement;
      const opciones = Array.from(selectTipo.options).map(o => o.value).sort();
      const esperados = [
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

      expect(opciones).toEqual(esperados);
      expect(opciones.length).toBe(20);
    });

    it('permite campo 03 textual inicial y solo ofrece la asociación exacta MR_AREA_PRINCIPAL al cambiarlo a selector', () => {
      component.catalogosDisponibles = [
        { codigo: 'MR_AREA_PRINCIPAL', nombre: 'Áreas principales', cantidadElementos: 22 },
        { codigo: 'AREA', nombre: 'Alias heredado', cantidadElementos: 22 },
        { codigo: 'MR_AREA_RESPONSABLE', nombre: 'Áreas responsables', cantidadElementos: 35 }
      ];
      component.campoActivo = {
        ...crearCampoMock('texto'), campoCanonicoId: 3, clave: 'area_principal',
        codigoCatalogo: undefined, catalogoFuente: undefined
      };
      fixture.detectChanges();
      const typeSelect = fixture.nativeElement.querySelector('#prop-tipo-cmp_test_1') as HTMLSelectElement;
      expect(typeSelect.disabled).toBe(false);
      expect(Array.from(typeSelect.options).map(option => option.value).sort()).toEqual(['selector-catalogo', 'texto']);
      expect(component.catalogosCompatibles.map(catalogo => catalogo.codigo)).toEqual(['MR_AREA_PRINCIPAL']);

      component.alCambiarTipo('selector-catalogo');
      expect(component.campoActivo?.tipo).toBe('selector-catalogo');
      expect(component.campoActivo?.codigoCatalogo).toBeUndefined();
    });

    it('permite campo 14 textual inicial, alternar a selector MR_AREA_RESPONSABLE con escritura manual y limpiar al volver a texto', () => {
      component.catalogosDisponibles = [
        { codigo: 'MR_AREA_PRINCIPAL', nombre: 'Áreas principales', cantidadElementos: 22 },
        { codigo: 'MR_AREA_RESPONSABLE', nombre: 'Áreas responsables', cantidadElementos: 35 },
        { codigo: 'AREA', nombre: 'Alias heredado', cantidadElementos: 22 }
      ];
      component.campoActivo = {
        ...crearCampoMock('texto'),
        campoCanonicoId: 14,
        clave: 'dueno_riesgo',
        tipoDatoInstitucional: 'TEXT',
        obligatorio: true,
        codigoCatalogo: undefined,
        catalogoFuente: undefined
      };
      fixture.detectChanges();

      const typeSelect = fixture.nativeElement.querySelector('#prop-tipo-cmp_test_1') as HTMLSelectElement;
      expect(typeSelect.disabled).toBe(false);
      expect(Array.from(typeSelect.options).map(option => option.value).sort()).toEqual(['selector-catalogo', 'texto']);
      expect(component.catalogosCompatibles.map(catalogo => catalogo.codigo)).toEqual(['MR_AREA_RESPONSABLE']);

      component.alCambiarTipo('selector-catalogo');
      fixture.detectChanges();
      abrirSeccion('datos');
      expect(component.campoActivo?.tipo).toBe('selector-catalogo');
      expect(component.campoActivo?.codigoCatalogo).toBeUndefined();

      const manual = fixture.nativeElement.querySelector('#prop-manual-cmp_test_1') as HTMLInputElement;
      expect(manual).not.toBeNull();
      expect(manual.disabled).toBe(false);
      component.campoActivo.codigoCatalogo = 'MR_AREA_RESPONSABLE';
      component.campoActivo.permiteValorManual = true;
      component.alCambiarPropiedad();
      expect(component.campoActivo.codigoCatalogo).toBe('MR_AREA_RESPONSABLE');
      expect(component.campoActivo.permiteValorManual).toBe(true);

      component.alCambiarTipo('texto');
      expect(component.campoActivo.tipo).toBe('texto');
      expect(component.campoActivo.codigoCatalogo).toBeUndefined();
      expect(component.campoActivo.catalogoFuente).toBeUndefined();
      expect(component.campoActivo.permiteValorManual).toBeUndefined();
    });

    it('cambiar tipo a "formula" asegura soloLectura = true de forma inmutable', () => {
      component.campoActivo!.soloLectura = false;
      let emitido = false;
      component.propiedadCambiada.subscribe(() => emitido = true);

      component.alCambiarTipo('formula');

      expect(component.campoActivo!.tipo).toBe('formula');
      expect(component.campoActivo!.soloLectura).toBe(true);
      expect(emitido).toBe(true);
    });

    it('cambiar tipo desde "formula" hacia otro no fuerza soloLectura a false', () => {
      component.campoActivo = crearCampoMock('formula');
      component.campoActivo.soloLectura = true;

      component.alCambiarTipo('texto');

      expect(component.campoActivo.tipo).toBe('texto');
      expect(component.campoActivo.soloLectura).toBe(true);
    });

    it('regla Hidden != Delete: cambiar de tipo no elimina propiedades contractuales previas', () => {
      component.campoActivo = crearCampoMock('selector-catalogo');
      component.campoActivo.codigoCatalogo = 'CAT_AREAS';
      component.campoActivo.opciones = ['Opc 1'];
      component.campoActivo.formula = 'x + y';

      component.alCambiarTipo('texto');

      expect(component.campoActivo.codigoCatalogo).toBe('CAT_AREAS');
      expect(component.campoActivo.opciones).toEqual(['Opc 1']);
      expect(component.campoActivo.formula).toBe('x + y');
    });

    it('presenta metadatos institucionales semánticos y humaniza la fuente del campo No.', () => {
      component.campoActivo = {
        ...crearCampoMock('numero'),
        id: 'cmp_ordinal',
        clave: 'ordinal',
        etiqueta: 'No.',
        campoCanonicoId: 1,
        soloLectura: true,
        persistirRespuesta: false
      };
      fixture.detectChanges();

      const metadata = fixture.nativeElement.querySelector('dl.inspector-institutional-meta') as HTMLElement;
      expect(metadata).not.toBeNull();
      expect(metadata.querySelectorAll('dt')).not.toHaveLength(0);
      expect(metadata.querySelectorAll('dd')).not.toHaveLength(0);
      const details = fixture.nativeElement.querySelector('.inspector-institutional-details') as HTMLElement;
      const toggle = details.querySelector('button.inspector-institutional-summary') as HTMLButtonElement;
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(toggle.textContent).toContain('Ver información institucional');
      expect(metadata.hidden).toBe(true);
      expect(details.textContent).toContain('Dato generado por el sistema');

      toggle.click();
      fixture.detectChanges();
      expect(toggle.getAttribute('aria-expanded')).toBe('true');
      expect(metadata.hidden).toBe(false);

      const inputClave = fixture.nativeElement.querySelector('#prop-clave-cmp_ordinal') as HTMLInputElement;
      expect(inputClave.disabled).toBe(true);

      abrirSeccion('datos');
      expect(fixture.nativeElement.textContent).toContain('Consulte «Ver información institucional» en General');
      abrirSeccion('condiciones');
      expect(fixture.nativeElement.textContent).toContain('Aplica siempre');
    });

    it('permite editar la etiqueta visible de los vínculos 32 y 40–49 sin tocar la etiqueta canónica', () => {
      const camposVinculados: CampoBuilderModel[] = [
        {
          ...crearCampoMock('controles-vinculados'),
          id: 'cmp_32',
          clave: 'nivel_automatizacion_controles',
          etiqueta: 'Nombre visible 32',
          etiquetaCanonica: 'Nivel de Automatización de los Controles',
          campoCanonicoId: 32,
          soloLectura: true,
          persistirRespuesta: false
        },
        {
          ...crearCampoMock('mitigacion-vinculada'),
          id: 'cmp_40',
          clave: 'plan_mitigacion_descripcion',
          etiqueta: 'Nombre visible 40',
          etiquetaCanonica: 'Plan de Mitigación/Acciones Correctivas',
          campoCanonicoId: 40,
          soloLectura: true,
          persistirRespuesta: false
        }
      ];

      for (const campo of camposVinculados) {
        component.campoActivo = campo;
        fixture.detectChanges();
        const input = fixture.nativeElement.querySelector(`#prop-etiqueta-${campo.id}`) as HTMLInputElement;
        expect(input.disabled).toBe(false);

        campo.etiqueta = `Editada ${campo.campoCanonicoId}`;
        component.alCambiarPropiedad();
        expect(campo.etiqueta).toBe(`Editada ${campo.campoCanonicoId}`);
        expect(campo.etiquetaCanonica).toBeDefined();
        expect(campo.clave).toBe(campo.campoCanonicoId === 32 ? 'nivel_automatizacion_controles' : 'plan_mitigacion_descripcion');
        expect(campo.persistirRespuesta).toBe(false);
        expect(campo.soloLectura).toBe(true);
      }
    });
  });

  describe('3. Grupo: REGLAS', () => {
    it('permite alternar obligatorio y emite propiedadCambiada', () => {
      component.campoActivo = crearCampoMock('texto');
      let emitido = false;
      component.propiedadCambiada.subscribe(() => emitido = true);

      component.campoActivo.obligatorio = true;
      component.alCambiarPropiedad();

      expect(emitido).toBe(true);
    });

    it('en tipo "formula", soloLectura permanece bloqueado en true', () => {
      const mock = crearCampoMock('formula');
      mock.soloLectura = true;
      fixture.componentRef.setInput('campoActivo', mock);
      fixture.detectChanges();
      abrirSeccion('reglas');

      const el = fixture.nativeElement as HTMLElement;
      const chkSoloLectura = el.querySelector('#prop-sololectura-cmp_test_1') as HTMLInputElement;

      expect(chkSoloLectura.disabled || chkSoloLectura.getAttribute('disabled') !== null).toBe(true);
      expect(chkSoloLectura.checked).toBe(true);
    });

    it('muestra el campo formula únicamente cuando el tipo es formula', () => {
      component.campoActivo = crearCampoMock('formula');
      fixture.detectChanges();
      abrirSeccion('reglas');
      let el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('#prop-formula-cmp_test_1')).toBeTruthy();

      component.campoActivo = crearCampoMock('texto');
      fixture.detectChanges();
      el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('#prop-formula-cmp_test_1')).toBeNull();
    });
  });

  describe('4. Grupo: DATOS', () => {
    it('muestra selector de catálogo cuando requiereCatalogo es true (selector-catalogo y catalogo-multiple)', () => {
      component.campoActivo = crearCampoMock('selector-catalogo');
      fixture.detectChanges();
      abrirSeccion('datos');
      let el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('#prop-catalogo-cmp_test_1')).toBeTruthy();

      component.campoActivo = crearCampoMock('catalogo-multiple');
      fixture.detectChanges();
      el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('#prop-catalogo-cmp_test_1')).toBeTruthy();
    });

    it('muestra nombre y cantidad con pluralización, oculta el código y conserva el value técnico', () => {
      component.catalogosDisponibles = [
        { codigo: 'CAT_AREAS', nombre: 'Áreas principales', cantidadElementos: 22 },
        { codigo: 'CAT_ONE', nombre: 'Catálogo con 1 elemento', cantidadElementos: 1 },
        { codigo: 'CAT_EMPTY', nombre: 'Catálogo vacío', cantidadElementos: 0 },
        { codigo: 'MR_RESPUESTA_RIESGO', nombre: 'Respuesta al Riesgo', cantidadElementos: 4 }
      ];
      component.campoActivo = crearCampoMock('selector-catalogo');
      component.campoActivo.codigoCatalogo = 'MR_RESPUESTA_RIESGO';
      fixture.detectChanges();
      abrirSeccion('datos');

      const select = fixture.nativeElement.querySelector('#prop-catalogo-cmp_test_1') as HTMLSelectElement;
      const textos = Array.from(select.options).map(option => option.textContent?.trim());

      expect(textos).toEqual([
        'Áreas principales · 22 opciones',
        'Catálogo con 1 elemento · 1 opción',
        'Catálogo vacío · 0 opciones',
        'Respuesta al Riesgo · 4 opciones'
      ]);
      expect(textos.join(' ')).not.toContain('CAT_AREAS');
      expect(textos.join(' ')).not.toContain('MR_RESPUESTA_RIESGO');
      expect(Array.from(select.options).map(option => option.value)).toEqual([
        'CAT_AREAS',
        'CAT_ONE',
        'CAT_EMPTY',
        'MR_RESPUESTA_RIESGO'
      ]);
      expect(component.campoActivo.codigoCatalogo).toBe('MR_RESPUESTA_RIESGO');

      select.value = 'CAT_ONE';
      select.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      expect(component.campoActivo.codigoCatalogo).toBe('CAT_ONE');
    });

    it('bloquea “Otro” para campos canónicos porque no existe autorización en su contrato', () => {
      component.campoActivo = {
        ...crearCampoMock('selector-catalogo'),
        campoCanonicoId: 25,
        codigoCatalogo: 'CAT_AREAS'
      };
      fixture.detectChanges();
      abrirSeccion('datos');

      const manual = fixture.nativeElement.querySelector('#prop-manual-cmp_test_1') as HTMLInputElement;
      expect(manual.disabled).toBe(true);
      expect(fixture.nativeElement.textContent).toContain('La habilitación de valores manuales no pertenece a este contrato institucional');
    });

    it('filtra catálogos por identidad canónica y conserva visible una vinculación incompatible heredada', () => {
      component.catalogosDisponibles = [
        { codigo: 'AREA', nombre: 'Áreas organizacionales', cantidadElementos: 22 },
        { codigo: 'MR_EFECTIVIDAD_CONTROL', nombre: 'Efectividad de controles', cantidadElementos: 6 },
        { codigo: 'MR_RESPUESTA_RIESGO', nombre: 'Respuesta al riesgo', cantidadElementos: 4 }
      ];
      component.campoActivo = { ...crearCampoMock('selector-catalogo'), campoCanonicoId: 25, codigoCatalogo: 'AREA' };
      fixture.detectChanges();
      abrirSeccion('datos');

      const select = fixture.nativeElement.querySelector('#prop-catalogo-cmp_test_1') as HTMLSelectElement;
      expect(Array.from(select.options).map(option => option.value)).toEqual(['AREA', 'MR_EFECTIVIDAD_CONTROL']);
      expect(select.options[0].disabled).toBe(true);
      expect(select.options[0].textContent).toContain('no compatible con este campo');
      expect(component.campoActivo?.codigoCatalogo).toBe('AREA');
      expect(fixture.nativeElement.textContent).not.toContain('Pendiente de asociar un catálogo institucional de efectividad');
    });

    it.each([21, 25, 29])('no ofrece AREA para el campo canónico de efectividad %s y muestra la dependencia institucional', fieldId => {
      component.catalogosDisponibles = [
        { codigo: 'AREA', nombre: 'Áreas organizacionales', cantidadElementos: 22 }
      ];
      component.campoActivo = { ...crearCampoMock('selector-catalogo'), campoCanonicoId: fieldId, codigoCatalogo: undefined };
      fixture.detectChanges();
      abrirSeccion('datos');

      const select = fixture.nativeElement.querySelector('#prop-catalogo-cmp_test_1') as HTMLSelectElement;
      expect(Array.from(select.options).map(option => option.value)).toEqual([]);
      expect(fixture.nativeElement.textContent).toContain('Pendiente de asociar un catálogo institucional de efectividad');
    });

    it('click en "Administrar Catálogos" emite navegarCatalogos', () => {
      component.campoActivo = crearCampoMock('selector-catalogo');
      fixture.detectChanges();
      abrirSeccion('datos');

      let emitido = false;
      component.navegarCatalogos.subscribe(() => emitido = true);

      const el = fixture.nativeElement as HTMLElement;
      const btnAdmin = el.querySelector('button[aria-label="Administrar catálogos"]') as HTMLButtonElement | null;
      btnAdmin?.click();

      expect(emitido).toBe(true);
    });

    it('muestra editor de opciones cuando requiereOpciones es true (radio)', () => {
      component.campoActivo = crearCampoMock('radio');
      component.campoActivo.opciones = ['Opción 1', 'Opción 2'];
      fixture.detectChanges();
      abrirSeccion('datos');

      const el = fixture.nativeElement as HTMLElement;
      expect(el.textContent).toContain('Opciones Configuradas');
      expect(el.textContent).toContain('Opción 1');
      expect(el.textContent).toContain('Opción 2');
    });

    it('permite agregar y eliminar opciones como string[]', () => {
      component.campoActivo = crearCampoMock('radio');
      component.campoActivo.opciones = ['Opción A'];
      let emitidoCount = 0;
      component.propiedadCambiada.subscribe(() => emitidoCount++);

      // Agregar opción
      component.nuevaOpcionTexto = 'Opción B';
      component.agregarOpcion();

      expect(component.campoActivo.opciones).toEqual(['Opción A', 'Opción B']);
      expect(component.nuevaOpcionTexto).toBe('');
      expect(emitidoCount).toBe(1);

      // Eliminar primera opción
      component.eliminarOpcion(0);
      expect(component.campoActivo.opciones).toEqual(['Opción B']);
      expect(emitidoCount).toBe(2);
    });

    it('ignora adición de opciones vacías o con solo espacios', () => {
      component.campoActivo = crearCampoMock('radio');
      component.campoActivo.opciones = ['Opción Existente'];

      component.nuevaOpcionTexto = '   ';
      component.agregarOpcion();

      expect(component.campoActivo.opciones).toEqual(['Opción Existente']);
    });

    it('muestra nota informativa cuando el tipo no requiere datos adicionales (texto, numero, fecha, etc.)', () => {
      component.campoActivo = crearCampoMock('texto');
      fixture.detectChanges();
      abrirSeccion('datos');

      const el = fixture.nativeElement as HTMLElement;
      expect(el.textContent).toContain('Este tipo de campo no requiere una fuente de datos adicional');
    });
  });

  describe('5. Grupo: PRESENTACIÓN', () => {
    it('muestra placeholder únicamente en tipos soportados (texto, numero, texto-largo)', () => {
      component.campoActivo = crearCampoMock('texto');
      fixture.detectChanges();
      abrirSeccion('presentacion');
      let el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('#prop-placeholder-cmp_test_1')).toBeTruthy();

      component.campoActivo = crearCampoMock('checkbox');
      fixture.detectChanges();
      el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('#prop-placeholder-cmp_test_1')).toBeNull();
    });

    it('renderiza texto de ayuda y selector de ancho en columnas (1 a 6)', () => {
      component.campoActivo = crearCampoMock('texto');
      fixture.detectChanges();
      abrirSeccion('presentacion');

      let el = fixture.nativeElement as HTMLElement;
      const selectAncho = el.querySelector('#prop-ancho-cmp_test_1') as HTMLSelectElement;

      expect(selectAncho).toBeTruthy();
      expect(selectAncho.options.length).toBe(6);

      abrirSeccion('ayuda');
      el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('#prop-textoayuda-cmp_test_1')).toBeTruthy();
    });
  });

  describe('6. Modo Solo Lectura', () => {
    beforeEach(() => {
      component.campoActivo = crearCampoMock('selector-catalogo');
      fixture.componentRef.setInput('soloLectura', true);
      fixture.detectChanges();
    });

    it('deshabilita inputs, selects y checkboxes en modo soloLectura', () => {
      let el = fixture.nativeElement as HTMLElement;
      const inputEtiqueta = el.querySelector('#prop-etiqueta-cmp_test_1') as HTMLInputElement;
      const inputClave = el.querySelector('#prop-clave-cmp_test_1') as HTMLInputElement;
      const selectTipo = el.querySelector('#prop-tipo-cmp_test_1') as HTMLSelectElement;

      expect(inputEtiqueta.disabled).toBe(true);
      expect(inputClave.disabled).toBe(true);
      expect(selectTipo.disabled).toBe(true);

      abrirSeccion('datos');
      fixture.componentRef.setInput('soloLectura', false);
      fixture.detectChanges();
      fixture.componentRef.setInput('soloLectura', true);
      fixture.detectChanges();
      el = fixture.nativeElement as HTMLElement;
      const selectCatalogo = el.querySelector('#prop-catalogo-cmp_test_1') as HTMLSelectElement;
      expect(component.soloLectura).toBe(true);
      expect(selectCatalogo).toBeTruthy();
    });

    it('no emite cambios en modo soloLectura', () => {
      let emitido = false;
      component.propiedadCambiada.subscribe(() => emitido = true);

      component.alCambiarTipo('numero');
      component.alCambiarPropiedad();
      component.agregarOpcion();
      component.eliminarOpcion(0);

      expect(emitido).toBe(false);
    });
  });

  describe('7. Matriz de Propiedades por Tipo (9 Tipos Oficiales)', () => {
    const tipos = [
      { tipo: 'texto', requiereCat: false, requiereOpc: false, requiereForm: false, placeholder: true },
      { tipo: 'numero', requiereCat: false, requiereOpc: false, requiereForm: false, placeholder: true },
      { tipo: 'fecha', requiereCat: false, requiereOpc: false, requiereForm: false, placeholder: false },
      { tipo: 'texto-largo', requiereCat: false, requiereOpc: false, requiereForm: false, placeholder: true },
      { tipo: 'selector-catalogo', requiereCat: true, requiereOpc: false, requiereForm: false, placeholder: false },
      { tipo: 'radio', requiereCat: false, requiereOpc: true, requiereForm: false, placeholder: false },
      { tipo: 'catalogo-multiple', requiereCat: true, requiereOpc: false, requiereForm: false, placeholder: false },
      { tipo: 'checkbox', requiereCat: false, requiereOpc: false, requiereForm: false, placeholder: false },
      { tipo: 'formula', requiereCat: false, requiereOpc: false, requiereForm: true, placeholder: false }
    ];

    tipos.forEach(t => {
      it(`verifica visibilidad exacta para tipo "${t.tipo}"`, () => {
        component.campoActivo = crearCampoMock(t.tipo);
        fixture.detectChanges();

        expect(component.requiereCatalogo).toBe(t.requiereCat);
        expect(component.requiereOpciones).toBe(t.requiereOpc);
        expect(component.requiereFormula).toBe(t.requiereForm);
        expect(component.soportaPlaceholder).toBe(t.placeholder);
      });
    });

    it('deriva capacidades exclusivamente de TipoControlDefinicion y retorna false si no hay definicion', () => {
      component.campoActivo = crearCampoMock('selector-catalogo');
      component.tiposControles = []; // Sin definiciones
      fixture.detectChanges();

      expect(component.requiereCatalogo).toBe(false);
      expect(component.requiereOpciones).toBe(false);
      expect(component.requiereFormula).toBe(false);
    });
  });

  describe('8. Acordeones (Estado UI no persistido)', () => {
    it('mantiene una sola sección abierta y permite cerrar la activa sin tocar el modelo', () => {
      const campo = crearCampoMock('texto');
      component.campoActivo = campo;
      fixture.detectChanges();

      expect(component.seccionesAbiertas.general).toBe(true);
      expect(component.seccionesAbiertas.reglas).toBe(false);
      expect(component.seccionesAbiertas.datos).toBe(false);
      expect(component.seccionesAbiertas.presentacion).toBe(false);
      expect(component.seccionesAbiertas.condiciones).toBe(false);
      expect(component.seccionesAbiertas.ayuda).toBe(false);

      component.toggleSeccion('general');
      expect(component.seccionesAbiertas.general).toBe(false);

      component.toggleSeccion('reglas');
      expect(component.seccionesAbiertas.reglas).toBe(true);
      expect(component.seccionesAbiertas.general).toBe(false);

      component.toggleSeccion('datos');
      expect(component.seccionesAbiertas.datos).toBe(true);
      expect(component.seccionesAbiertas.reglas).toBe(false);

      component.toggleSeccion('datos');
      expect(component.seccionesAbiertas.datos).toBe(false);

      // El modelo permanece intacto sin propiedades UI inyectadas
      const keys = Object.keys(component.campoActivo);
      expect(keys.includes('generalAbierto')).toBe(false);
      expect(keys.includes('reglasAbiertas')).toBe(false);
      expect(keys.includes('seccionesAbiertas')).toBe(false);
      expect(keys.includes('uiState')).toBe(false);
    });
  });

  describe('9. Condiciones institucionales', () => {
    it('humaniza todos los códigos de aplicabilidad registrados y conserva el código en el detalle técnico', () => {
      const casos: Array<[number, string]> = [
        [1, 'Aplica siempre'],
        [4, 'Aplica cuando se declara en la versión'],
        [17, 'Aplica únicamente para GTIC'],
        [21, 'Aplica cuando existe al menos un control preventivo'],
        [25, 'Aplica cuando existe al menos un control detectivo'],
        [29, 'Aplica cuando existe al menos un control correctivo'],
        [32, 'Aplica cuando existen controles'],
        [40, 'Aplica cuando la mitigación es requerida'],
        [71, 'Aplica únicamente durante el ciclo de monitoreo'],
        [82, 'Aplica cuando UGR lo autoriza']
      ];

      for (const [campoCanonicoId, textoEsperado] of casos) {
        component.campoActivo = { ...crearCampoMock('texto'), campoCanonicoId };
        expect(component.condicionalidadInstitucionalTexto).toBe(textoEsperado);
      }
    });
  });

  describe('10. Cero Propiedades Inventadas (HARD GATE)', () => {
    it('no contiene propiedades prohibidas como min, max, pattern, cssClass, etc.', () => {
      const campo = crearCampoMock('texto');
      component.campoActivo = campo;
      fixture.detectChanges();

      const propiedadesProhibidas = [
        'min', 'max', 'step', 'pattern', 'regex', 'maxlength', 'minlength',
        'mask', 'icon', 'iconoVisual', 'color', 'background', 'alignment',
        'cssClass', 'className', 'visible', 'hidden', 'conditional', 'condition',
        'dependsOn', 'apiSource', 'endpoint', 'query', 'defaultValue', 'valorDefault',
        'precision', 'currency', 'format', 'layout', 'orientation', 'selected',
        'expanded', 'activeTab', 'accordionState', 'uiState', 'visualState'
      ];

      const keysEnCampo = Object.keys(campo);
      for (const prop of propiedadesProhibidas) {
        expect(keysEnCampo.includes(prop)).toBe(false);
      }
    });
  });

  describe('11. N5-BIB-CAP: Exclusión de catálogos CALCULO en captura', () => {
    it('excluye catálogos con rolSemantico CALCULO de opciones compatibles en campos no canónicos y marca referencia previa como incompatible', () => {
      const campo = crearCampoMock('selector-catalogo');
      campo.campoCanonicoId = undefined;
      campo.codigoCatalogo = 'CAT_NIVEL_RIESGO';
      component.catalogosDisponibles = [
        { codigo: 'MR_AREA_PRINCIPAL', nombre: 'Área principal', cantidadElementos: 22, rolSemantico: null },
        { codigo: 'MR_TIPO_RIESGO', nombre: 'Tipo de riesgo', cantidadElementos: 12, rolSemantico: 'CAPTURA' },
        { codigo: 'CAT_NIVEL_RIESGO', nombre: 'Nivel de Riesgo Canonico (1-9)', cantidadElementos: 9, rolSemantico: 'CALCULO' },
        { codigo: 'CAT_EFECTIVIDAD_NIVEL', nombre: 'Nivel Numerico de Efectividad', cantidadElementos: 6, rolSemantico: 'CALCULO' }
      ];
      component.campoActivo = campo;
      fixture.detectChanges();

      expect(component.catalogosCompatibles.map(c => c.codigo)).toEqual(['MR_AREA_PRINCIPAL', 'MR_TIPO_RIESGO']);
      expect(component.catalogoActualIncompatible?.codigo).toBe('CAT_NIVEL_RIESGO');
    });
  });

  describe('12. P14-R2: Campos GTIC 17, 18 y 19 opcionales configurables', () => {
    it('habilita el checkbox Campo obligatorio para 17, 18 y 19 mientras mantiene protegidos los campos canónicos obligatorios', () => {
      for (const campoCanonicoId of [17, 18, 19]) {
        component.campoActivo = { ...crearCampoMock('texto-largo'), campoCanonicoId, obligatorio: false };
        fixture.detectChanges();
        if (!component.seccionesAbiertas.reglas) abrirSeccion('reglas');

        expect(component.esCampoCanonico).toBe(true);
        expect(component.campoCanonicoProtegido).toBe(false);
        expect(component.obligatoriedadProtegida).toBe(false);

        const el = fixture.nativeElement as HTMLElement;
        const checkbox = el.querySelector('#prop-obligatorio-cmp_test_1') as HTMLInputElement;
        expect(checkbox).toBeTruthy();
        expect(checkbox.disabled).toBe(false);
        expect(checkbox.checked).toBe(false);
      }

      component.campoActivo = { ...crearCampoMock('texto'), campoCanonicoId: 3, obligatorio: true };
      fixture.detectChanges();
      expect(component.obligatoriedadProtegida).toBe(true);
    });
  });
});
