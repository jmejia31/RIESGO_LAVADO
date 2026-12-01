import { normalizarJsonABuilderModel, serializarBuilderModelAJson, FormBuilderModel, TIPOS_CONTROLES_DISPONIBLES } from '../../models/form-builder.models';

describe('Form Builder — HARD GATE de Integridad JSON (UI-FORM.3)', () => {
  const jsonOriginalValido = JSON.stringify({
    codigoFormulario: 'MATRIZ_LAFT_GATE',
    nombreFormulario: 'Matriz de Riesgo Integridad',
    descripcion: 'Descripción del formulario institucional',
    secciones: [
      {
        clave: 'identificacion',
        titulo: 'Identificación del Riesgo',
        orden: 1,
        columnasPorFila: 2,
        campos: [
          { clave: 'area', etiqueta: 'Área Principal', tipo: 'texto', obligatorio: true, soloLectura: false, anchoColumnas: 1 },
          { clave: 'dueno', etiqueta: 'Dueño del Riesgo', tipo: 'selector-catalogo', codigoCatalogo: 'CAT_DUENO', obligatorio: true, soloLectura: false, anchoColumnas: 1 }
        ]
      }
    ],
    catalogos: [
      { codigo: 'CAT_DUENO', nombre: 'Dueños de Riesgo', elementos: [{ codigo: '01', valor: 'Dirección General', orden: 1 }] }
    ]
  });

  const PROPIEDADES_PROHIBIDAS_UI = [
    'selected',
    'isSelected',
    'active',
    'isActive',
    'expanded',
    'dragging',
    'dropZone',
    'isDragging',
    'uiState',
    'visualState',
    'columnCss',
    'fieldWidth',
    'sectionColor',
    'highlight',
    'isHovered'
  ];

  it('1. el catálogo de tipos contiene los tipos oficiales y el allowlist de mitigación', () => {
    const tipos = TIPOS_CONTROLES_DISPONIBLES.map(t => t.tipo).sort();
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

    expect(tipos).toEqual(esperados);
    expect(tipos.length).toBe(20);
  });

  it('2. la serialización JSON nunca incluye propiedades UI temporales o visuales', () => {
    const model: FormBuilderModel = normalizarJsonABuilderModel(jsonOriginalValido);
    const jsonResultante = serializarBuilderModelAJson(model);
    const parsed = JSON.parse(jsonResultante);

    // Verificar en nivel raíz
    for (const prop of PROPIEDADES_PROHIBIDAS_UI) {
      expect(parsed[prop]).toBeUndefined();
    }

    // Verificar en cada sección
    for (const sec of parsed.secciones) {
      for (const prop of PROPIEDADES_PROHIBIDAS_UI) {
        expect(sec[prop]).toBeUndefined();
      }

      // Verificar en cada campo
      for (const cmp of sec.campos) {
        for (const prop of PROPIEDADES_PROHIBIDAS_UI) {
          expect(cmp[prop]).toBeUndefined();
        }
      }
    }
  });

  it('3. cambiar columnasPorFila modifica únicamente la propiedad contractual columnasPorFila', () => {
    const model = normalizarJsonABuilderModel(jsonOriginalValido);
    model.secciones[0].columnasPorFila = 4;

    const serializado = JSON.parse(serializarBuilderModelAJson(model));
    expect(serializado.secciones[0].columnasPorFila).toBe(4);
    expect(serializado.secciones[0].titulo).toBe('Identificación del Riesgo');
    expect(serializado.secciones[0].campos.length).toBe(2);
  });

  it('4. cambiar titulo modifica únicamente la propiedad contractual titulo', () => {
    const model = normalizarJsonABuilderModel(jsonOriginalValido);
    model.secciones[0].titulo = 'Nuevo Título de Sección';

    const serializado = JSON.parse(serializarBuilderModelAJson(model));
    expect(serializado.secciones[0].titulo).toBe('Nuevo Título de Sección');
    expect(serializado.secciones[0].columnasPorFila).toBe(2);
  });

  it('5. el round-trip de normalización y serialización es 100% lossless', () => {
    const model1 = normalizarJsonABuilderModel(jsonOriginalValido);
    const json1 = serializarBuilderModelAJson(model1);
    const model2 = normalizarJsonABuilderModel(json1);
    const json2 = serializarBuilderModelAJson(model2);

    expect(JSON.parse(json1)).toEqual(JSON.parse(json2));
  });

  it('6. la serialización nunca incluye propiedades de workflow o ciclo de vida (UI-FORM.5)', () => {
    const PROPIEDADES_WORKFLOW_PROHIBIDAS = [
      'estadoVersion',
      'estado',
      'workflow',
      'puedePublicar',
      'soloLecturaUI',
      'isDraft',
      'isPublished',
      'procesando',
      'guardando',
      'publicando',
      'permission',
      'permissions'
    ];

    const model = normalizarJsonABuilderModel(jsonOriginalValido);
    const jsonResultante = serializarBuilderModelAJson(model);
    const parsed = JSON.parse(jsonResultante);

    for (const prop of PROPIEDADES_WORKFLOW_PROHIBIDAS) {
      expect(parsed[prop]).toBeUndefined();
    }
  });

  it('7. conserva presentación personalizada de vínculos 32 y B4 sin mutar su contrato operativo', () => {
    const linkedFields = [
      { id: 32, clave: 'nivel_automatizacion_controles', tipo: 'controles-vinculados' },
      { id: 40, clave: 'plan_mitigacion_descripcion', tipo: 'mitigacion-vinculada' },
      { id: 41, clave: 'cantidad_acciones_mitigacion', tipo: 'mitigacion-vinculada' },
      { id: 42, clave: 'actividades_descripcion', tipo: 'mitigacion-vinculada' },
      { id: 46, clave: 'plan_fecha_inicio', tipo: 'mitigacion-vinculada' },
      { id: 49, clave: 'plan_presupuesto', tipo: 'mitigacion-vinculada' }
    ];
    const model = normalizarJsonABuilderModel(JSON.stringify({
      secciones: [{
        clave: 'vinculos',
        titulo: 'Vínculos operativos',
        campos: linkedFields.map((field, index) => ({
          clave: field.clave,
          etiqueta: `Etiqueta institucional ${field.id}`,
          tipo: field.tipo,
          campoCanonicoId: field.id,
          descripcion: `Descripción ${field.id}`,
          textoAyuda: `Ayuda ${field.id}`,
          orden: index + 1,
          anchoColumnas: 1,
          soloLectura: true,
          obligatorio: false,
          persistirRespuesta: false
        }))
      }]
    }));

    model.secciones[0].campos.forEach((campo, index) => {
      campo.etiqueta = `Presentación personalizada ${campo.campoCanonicoId}`;
      campo.descripcion = `Descripción editada ${campo.campoCanonicoId}`;
      campo.textoAyuda = `Ayuda editada ${campo.campoCanonicoId}`;
      campo.orden = 20 - index;
      campo.anchoColumnas = 2;
    });

    const serialized = JSON.parse(serializarBuilderModelAJson(model)) as FormBuilderModel;
    const fields = serialized.secciones[0].campos;

    expect(fields.map(field => field.etiqueta)).toEqual(linkedFields.map(field => `Presentación personalizada ${field.id}`));
    expect(fields.map(field => field.descripcion)).toEqual(linkedFields.map(field => `Descripción editada ${field.id}`));
    expect(fields.map(field => field.textoAyuda)).toEqual(linkedFields.map(field => `Ayuda editada ${field.id}`));
    expect(fields.map(field => field.orden)).toEqual([20, 19, 18, 17, 16, 15]);
    expect(fields.every(field => field.anchoColumnas === 2 && field.soloLectura && field.persistirRespuesta === false)).toBe(true);
    expect(fields.map(field => field.clave)).toEqual(linkedFields.map(field => field.clave));
    expect(fields.map(field => field.campoCanonicoId)).toEqual(linkedFields.map(field => field.id));
    expect(fields.every(field => !('formula' in field) && !('opciones' in field) && !('codigoCatalogo' in field))).toBe(true);

    const recovered = normalizarJsonABuilderModel(JSON.stringify(serialized));
    expect(recovered.secciones[0].campos.map(field => field.etiqueta)).toEqual(fields.map(field => field.etiqueta));
    expect(recovered.secciones[0].campos.map(field => field.textoAyuda)).toEqual(fields.map(field => field.textoAyuda));
  });
});
