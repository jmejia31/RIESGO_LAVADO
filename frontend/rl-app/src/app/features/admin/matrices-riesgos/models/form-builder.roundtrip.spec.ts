import { CAMPO_CONTROLES_VINCULADOS, CAMPOS_MITIGACION_VINCULADOS, construirCampoCanonicoBuilderModel, duplicarSeccionBuilderModel, normalizarJsonABuilderModel, serializarBuilderModelAJson, FormBuilderModel } from './form-builder.models';
import { obtenerCampoCanonico } from './campo-canonico-registry';
import { validarFormBuilderModel } from '../utils/form-builder-validator.util';

describe('Contrato bidireccional del Form Builder', () => {
  it('preserva una definición explícitamente vacía para iniciar un borrador sin estructura predeterminada', () => {
    const source = JSON.stringify({
      codigoFormulario: 'DINAMICO_VACIO',
      nombreFormulario: 'Formulario dinámico vacío',
      secciones: [],
      catalogos: [],
      reglas: []
    });

    const model = normalizarJsonABuilderModel(source);
    expect(model.secciones).toEqual([]);
    expect(JSON.parse(serializarBuilderModelAJson(model)).secciones).toEqual([]);
  });

  it('conserva 03 textual al crear y permite la asociación explícita exacta al reabrir', () => {
    const source = JSON.stringify({ secciones: [{ clave: 'identificacion', titulo: 'Identificación', campos: [{
      clave: 'area_principal', etiqueta: 'Área', tipo: 'texto', campoCanonicoId: 3,
      claveCanonica: 'area', obligatorio: true, soloLectura: false, persistirRespuesta: true
    }] }], catalogos: [] });
    const model = normalizarJsonABuilderModel(source);
    expect(model.secciones[0].campos[0].tipo).toBe('texto');
    expect(model.secciones[0].campos[0].codigoCatalogo).toBeUndefined();
    const initial = JSON.parse(serializarBuilderModelAJson(model));
    expect(initial.secciones[0].campos[0].tipo).toBe('texto');
    expect(initial.secciones[0].campos[0].codigoCatalogo).toBeUndefined();

    model.catalogos = [{ codigo: 'MR_AREA_PRINCIPAL', nombre: 'Áreas principales', elementos: [] }];
    model.secciones[0].campos[0].tipo = 'selector-catalogo';
    model.secciones[0].campos[0].codigoCatalogo = 'MR_AREA_PRINCIPAL';
    const saved = serializarBuilderModelAJson(model);
    const reopened = normalizarJsonABuilderModel(saved);
    expect(reopened.secciones[0].campos[0]).toMatchObject({ tipo: 'selector-catalogo', codigoCatalogo: 'MR_AREA_PRINCIPAL' });
  });

  it('conserva 14 textual al crear, permite asociar MR_AREA_RESPONSABLE con valor manual al reabrir y limpia al regresar a texto', () => {
    const source = JSON.stringify({ secciones: [{ clave: 'identificacion', titulo: 'Identificación', campos: [{
      clave: 'dueno_riesgo', etiqueta: 'Responsable o dueño del riesgo', tipo: 'texto', campoCanonicoId: 14,
      claveCanonica: 'duenoRiesgo', obligatorio: true, soloLectura: false, persistirRespuesta: true
    }] }], catalogos: [] });
    const model = normalizarJsonABuilderModel(source);
    expect(model.secciones[0].campos[0].tipo).toBe('texto');
    expect(model.secciones[0].campos[0].codigoCatalogo).toBeUndefined();

    const initial = JSON.parse(serializarBuilderModelAJson(model));
    expect(initial.secciones[0].campos[0].tipo).toBe('texto');
    expect(initial.secciones[0].campos[0].codigoCatalogo).toBeUndefined();

    model.catalogos = [{ codigo: 'MR_AREA_RESPONSABLE', nombre: 'Áreas responsables', elementos: [] }];
    model.secciones[0].campos[0].tipo = 'selector-catalogo';
    model.secciones[0].campos[0].codigoCatalogo = 'MR_AREA_RESPONSABLE';
    model.secciones[0].campos[0].permiteValorManual = true;
    const saved = serializarBuilderModelAJson(model);
    const reopened = normalizarJsonABuilderModel(saved);
    expect(reopened.secciones[0].campos[0]).toMatchObject({
      tipo: 'selector-catalogo',
      codigoCatalogo: 'MR_AREA_RESPONSABLE',
      permiteValorManual: true,
      campoCanonicoId: 14,
      clave: 'dueno_riesgo'
    });

    reopened.secciones[0].campos[0].tipo = 'texto';
    reopened.secciones[0].campos[0].codigoCatalogo = undefined;
    reopened.secciones[0].campos[0].permiteValorManual = undefined;
    const revertedJson = serializarBuilderModelAJson(reopened);
    const revertedRaw = JSON.parse(revertedJson) as { secciones: Array<{ campos: Array<Record<string, unknown>> }> };
    expect(revertedRaw.secciones[0].campos[0]['tipo']).toBe('texto');
    expect(revertedRaw.secciones[0].campos[0]['codigoCatalogo']).toBeUndefined();
    expect(revertedRaw.secciones[0].campos[0]['permiteValorManual']).toBeUndefined();
  });
  it('persiste el campo 32 como vínculo institucional no escalar y lo recupera sin alias editable', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'MP01',
      nombreFormulario: 'Matriz prueba',
      secciones: [{
        id: 'controles',
        clave: 'controles',
        titulo: 'Controles',
        orden: 1,
        columnasPorFila: 1,
        campos: [{
          id: 'field_32',
          clave: CAMPO_CONTROLES_VINCULADOS.clave,
          etiqueta: CAMPO_CONTROLES_VINCULADOS.etiqueta,
          tipo: CAMPO_CONTROLES_VINCULADOS.tipo,
          campoCanonicoId: 32,
          fuenteVinculada: CAMPO_CONTROLES_VINCULADOS.fuenteVinculada,
          cardinalidad: '1:N',
          persistirRespuesta: false,
          obligatorio: true,
          soloLectura: false,
          formula: 'no debe persistir',
          codigoCatalogo: 'NO_DEBE_PERSISTIR',
          anchoColumnas: 1
        }]
      }]
    };

    const serializado = JSON.parse(serializarBuilderModelAJson(model)) as {
      secciones: Array<{ campos: Array<Record<string, unknown>> }>;
    };
    const campo = serializado.secciones[0].campos[0];
    expect(campo).toEqual(expect.objectContaining({
      clave: CAMPO_CONTROLES_VINCULADOS.clave,
      tipo: CAMPO_CONTROLES_VINCULADOS.tipo,
      campoCanonicoId: 32,
      cardinalidad: '1:N',
      persistirRespuesta: false,
      obligatorio: false,
      soloLectura: true
    }));
    expect(campo['formula']).toBeUndefined();
    expect(campo['codigoCatalogo']).toBeUndefined();

    const recuperado = normalizarJsonABuilderModel(JSON.stringify(serializado));
    expect(recuperado.secciones[0].campos[0]).toEqual(expect.objectContaining({
      tipo: CAMPO_CONTROLES_VINCULADOS.tipo,
      campoCanonicoId: 32,
      persistirRespuesta: false,
      soloLectura: true
    }));
    expect(validarFormBuilderModel(recuperado)).toEqual([]);
  });

  it('persiste y recupera los diez vínculos de mitigación sin respuestas escalares', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'MP01',
      nombreFormulario: 'Matriz prueba',
      secciones: [{
        id: 'mitigacion',
        clave: 'mitigacion',
        titulo: 'Mitigación',
        orden: 1,
        columnasPorFila: 2,
        campos: CAMPOS_MITIGACION_VINCULADOS.map((campo, index) => ({
          id: `field_${campo.campoCanonicoId}`,
          clave: campo.clave,
          etiqueta: campo.etiqueta,
          tipo: campo.tipo,
          campoCanonicoId: campo.campoCanonicoId,
          fuenteVinculada: campo.fuenteVinculada,
          cardinalidad: campo.cardinalidad,
          persistirRespuesta: false,
          obligatorio: false,
          soloLectura: true,
          anchoColumnas: index === 0 ? 2 : 1
        }))
      }]
    };

    const recuperado = normalizarJsonABuilderModel(serializarBuilderModelAJson(model));
    expect(recuperado.secciones[0].campos).toHaveLength(10);
    expect(recuperado.secciones[0].campos.map(campo => campo.campoCanonicoId)).toEqual([40, 41, 42, 43, 44, 45, 46, 47, 48, 49]);
    expect(recuperado.secciones[0].campos.every(campo => campo.persistirRespuesta === false && campo.soloLectura)).toBe(true);
    expect(validarFormBuilderModel(recuperado)).toEqual([]);
  });

  it('duplica una sección dos veces con copias profundas, IDs y claves únicos', () => {
    const original: FormBuilderModel = {
      codigoFormulario: 'FORM_DUP', nombreFormulario: 'Duplicación', catalogos: [{ codigo: 'CAT', nombre: 'Catálogo', elementos: [{ codigo: 'A', valor: 'Alto', orden: 1 }] }],
      secciones: [{ id: 'sec_1', clave: 'riesgo', titulo: 'Riesgo', orden: 1, columnasPorFila: 3, campos: [
        { id: 'field_1', clave: 'nivel', etiqueta: 'Nivel', tipo: 'selector-catalogo', codigoCatalogo: 'CAT', obligatorio: true, soloLectura: false, anchoColumnas: 1 },
        { id: 'field_2', clave: 'factor', etiqueta: 'Factor', tipo: 'formula', formula: 'nivel * 2', obligatorio: false, soloLectura: true, anchoColumnas: 2 }
      ] }]
    };

    const primera = duplicarSeccionBuilderModel(original, 'sec_1');
    expect(primera).not.toBeNull();
    const segunda = duplicarSeccionBuilderModel(primera!.model, primera!.seccion.id);
    expect(segunda).not.toBeNull();
    expect(segunda!.model.secciones).toHaveLength(3);
    expect(segunda!.model.secciones.map(sec => sec.orden)).toEqual([1, 2, 3]);
    expect(new Set(segunda!.model.secciones.map(sec => sec.id)).size).toBe(3);
    expect(new Set(segunda!.model.secciones.map(sec => sec.clave)).size).toBe(3);
    expect(new Set(segunda!.model.secciones.flatMap(sec => sec.campos.map(campo => campo.id))).size).toBe(6);
    expect(new Set(segunda!.model.secciones.flatMap(sec => sec.campos.map(campo => campo.clave))).size).toBe(6);
    expect(segunda!.model.secciones[0].campos[0].etiqueta).toBe('Nivel');
    expect(segunda!.model.secciones[1].campos[0].tipo).toBe('selector-catalogo');
    expect(segunda!.model.secciones[1].campos[1].formula).toBe('nivel * 2');
    expect(segunda!.model.secciones[0].campos).not.toBe(segunda!.model.secciones[1].campos);

    const roundTrip = normalizarJsonABuilderModel(serializarBuilderModelAJson(segunda!.model));
    expect(roundTrip.secciones).toHaveLength(3);
    expect(roundTrip.secciones[1].columnasPorFila).toBe(3);
    expect(validarFormBuilderModel(roundTrip)).toEqual([]);
  });

  it('duplica sección vacía conservando columnas y no muta el origen', () => {
    const model: FormBuilderModel = { codigoFormulario: 'F', nombreFormulario: 'F', secciones: [{ id: 's', clave: 's', titulo: 'S', orden: 1, columnasPorFila: 6, campos: [] }] };
    const result = duplicarSeccionBuilderModel(model, 's');
    expect(result!.seccion.campos).toEqual([]);
    expect(result!.seccion.columnasPorFila).toBe(6);
    expect(model.secciones).toHaveLength(1);
    expect(result!.model.secciones).toHaveLength(2);
  });

  it('repara texto visible corrupto al cargar y persiste la corrección sin tocar claves técnicas', () => {
    const bad = '\u00EF\u00BF\u00BD';
    const original = {
      codigoFormulario: 'MATRIZ_RIESGOS_LAFT',
      nombreFormulario: 'Matriz de Riesgos LA/FT',
      secciones: [{
        clave: 'identificacion',
        titulo: `Identificaci${bad}n del riesgo`,
        campos: [
          { clave: 'area_principal', etiqueta: `${bad}rea principal`, tipo: 'texto', obligatorio: true },
          { clave: 'dueno_riesgo', etiqueta: `Due${bad}o del riesgo`, tipo: 'texto', obligatorio: true }
        ]
      }],
      catalogos: [{
        codigo: 'MR_NIVEL_RIESGO',
        nombre: 'Nivel de riesgo',
        elementos: [{ codigo: 'CRITICO', valor: `Cr${bad}tico`, orden: 1 }]
      }]
    };

    const model = normalizarJsonABuilderModel(JSON.stringify(original));
    expect(model.codigoFormulario).toBe('MATRIZ_RIESGOS_LAFT');
    expect(model.secciones[0].titulo).toBe('Identificación del riesgo');
    expect(model.secciones[0].campos[0].etiqueta).toBe('Área principal');
    expect(model.secciones[0].campos[1].etiqueta).toBe('Dueño del riesgo');
    expect(model.catalogos?.[0].elementos[0].valor).toBe('Crítico');

    const serializado = JSON.parse(serializarBuilderModelAJson(model));
    expect(serializado.codigoFormulario).toBe('MATRIZ_RIESGOS_LAFT');
    expect(serializado.secciones[0].titulo).toBe('Identificación del riesgo');
    expect(serializado.secciones[0].campos[0].clave).toBe('area_principal');
    expect(serializado.secciones[0].campos[0].etiqueta).toBe('Área principal');
    expect(serializado.catalogos[0].elementos[0].codigo).toBe('CRITICO');
    expect(serializado.catalogos[0].elementos[0].valor).toBe('Crítico');
  });

  it('preserva metadatos conocidos y futuros al editar una propiedad soportada', () => {
    const original = {
      codigoFormulario: 'FORM_LOSSLESS',
      nombreFormulario: 'Formulario Lossless',
      descripcion: 'Descripción raíz',
      propiedadFuturaRaiz: { habilitada: true, valorCero: 0, valorNulo: null },
      secciones: [
        {
          clave: 'general',
          titulo: 'General',
          orden: 1,
          columnasPorFila: 2,
          visible: false,
          metadataSeccionFutura: 'conservar',
          campos: [
            {
              clave: 'nivel',
              etiqueta: 'Nivel original',
              descripcion: 'Descripción del campo',
              tipo: 'selector-catalogo',
              codigoCatalogo: 'CAT_NIVEL',
              obligatorio: true,
              soloLectura: false,
              placeholder: 'Seleccione',
              textoAyuda: 'Ayuda visible',
              anchoColumnas: 1,
              visibleCuando: { operador: 'IGUAL_A', izquierda: { referencia: 'activo' }, derecha: { literal: true } },
              propiedadFuturaCampo: { conservar: false }
            }
          ]
        }
      ],
      catalogos: [
        {
          codigo: 'CAT_NIVEL',
          nombre: 'Niveles',
          origen: 'EMBEBIDO',
          elementos: [
            { codigo: 'A', valor: 'Alto', orden: 1, activo: true },
            { codigo: 'B', valor: 'Bajo', orden: 2, activo: false }
          ]
        }
      ],
      reglas: [{ codigo: 'R1', version: '1', algoritmoId: 'ALG-1', parametros: { cero: 0 } }]
    };

    const model = normalizarJsonABuilderModel(JSON.stringify(original));
    expect(model.descripcion).toBe('Descripción raíz');
    expect(model.secciones[0].campos[0].placeholder).toBe('Seleccione');
    expect(model.secciones[0].campos[0].textoAyuda).toBe('Ayuda visible');
    expect(model.catalogos?.[0].elementos[0].codigo).toBe('A');

    model.secciones[0].campos[0].etiqueta = 'Nivel editado';
    const serializado = JSON.parse(serializarBuilderModelAJson(model));

    expect(serializado.secciones[0].campos[0].etiqueta).toBe('Nivel editado');
    expect(serializado.secciones[0].campos[0].placeholder).toBe('Seleccione');
    expect(serializado.secciones[0].campos[0].textoAyuda).toBe('Ayuda visible');
    expect(serializado.secciones[0].campos[0].visibleCuando.derecha.literal).toBe(true);
    expect(serializado.secciones[0].campos[0].propiedadFuturaCampo.conservar).toBe(false);
    expect(serializado.secciones[0].metadataSeccionFutura).toBe('conservar');
    expect(serializado.propiedadFuturaRaiz.habilitada).toBe(true);
    expect(serializado.propiedadFuturaRaiz.valorCero).toBe(0);
    expect(serializado.propiedadFuturaRaiz.valorNulo).toBeNull();
    expect(serializado.catalogos[0].origen).toBe('EMBEBIDO');
    expect(serializado.catalogos[0].elementos[1].activo).toBe(false);
    expect(serializado.reglas[0].parametros.cero).toBe(0);
  });

  it('preserva envelope, dialecto v3 y catálogos en forma de mapa', () => {
    const contratoV3Reducido = {
      tipoDocumento: 'CONTRATO_FORMULARIO_DINAMICO',
      versionContrato: '1.0.0',
      arquitecturaLogica: { versionPublicadaInmutable: true },
      definicionFormulario: {
        identificador: 'MATRIZ_RIESGOS_IHSS',
        nombre: 'Matriz Consolidada',
        version: 1,
        configuracion: { guardadoAutomatico: true },
        secciones: [
          {
            identificador: 'IDENTIFICACION',
            titulo: 'Identificación',
            orden: 1,
            activo: true,
            visible: true,
            campos: [
              {
                identificador: 'CAMPO_TIPORIESGO',
                rutaDatos: 'tipoRiesgo',
                etiqueta: 'Tipo de Riesgo',
                tipo: 'SELECCION',
                orden: 1,
                activo: true,
                visible: true,
                obligatorio: true,
                soloLectura: false,
                catalogo: 'TIPOS_RIESGO',
                valorAlmacenado: 'codigo',
                etiquetaPresentada: 'etiqueta',
                restricciones: { longitudMaxima: 50 }
              }
            ]
          }
        ]
      },
      catalogos: {
        TIPOS_RIESGO: {
          identificador: 'TIPOS_RIESGO',
          tipoOrigen: 'EMBEBIDO',
          version: 1,
          activo: true,
          elementos: [
            { codigo: 'TEC', valor: 'Tecnológico', etiqueta: 'Tecnológico', activo: true },
            { codigo: 'OP', valor: 'Operativo', etiqueta: 'Operativo', activo: true }
          ]
        }
      }
    };

    const model = normalizarJsonABuilderModel(JSON.stringify(contratoV3Reducido));
    expect(model.definicionAnidada).toBe(true);
    expect(model.codigoFormulario).toBe('MATRIZ_RIESGOS_IHSS');
    expect(model.secciones[0].clave).toBe('IDENTIFICACION');
    expect(model.secciones[0].campos[0].clave).toBe('tipoRiesgo');
    expect(model.secciones[0].campos[0].tipo).toBe('selector-catalogo');
    expect(model.secciones[0].campos[0].tipoOriginal).toBe('SELECCION');
    expect(model.secciones[0].campos[0].codigoCatalogo).toBe('TIPOS_RIESGO');
    expect(model.catalogosFormaOriginal).toBe('map');
    expect(model.catalogos?.[0].elementos[0].codigo).toBe('TEC');

    model.secciones[0].campos[0].etiqueta = 'Tipo de Riesgo editado';
    const serializado = JSON.parse(serializarBuilderModelAJson(model));

    expect(serializado.tipoDocumento).toBe('CONTRATO_FORMULARIO_DINAMICO');
    expect(serializado.arquitecturaLogica.versionPublicadaInmutable).toBe(true);
    expect(serializado.definicionFormulario.identificador).toBe('MATRIZ_RIESGOS_IHSS');
    expect(serializado.definicionFormulario.configuracion.guardadoAutomatico).toBe(true);
    expect(serializado.definicionFormulario.secciones[0].identificador).toBe('IDENTIFICACION');
    expect(serializado.definicionFormulario.secciones[0].campos[0].rutaDatos).toBe('tipoRiesgo');
    expect(serializado.definicionFormulario.secciones[0].campos[0].etiqueta).toBe('Tipo de Riesgo editado');
    expect(serializado.definicionFormulario.secciones[0].campos[0].tipo).toBe('SELECCION');
    expect(serializado.definicionFormulario.secciones[0].campos[0].valorAlmacenado).toBe('codigo');
    expect(serializado.definicionFormulario.secciones[0].campos[0].restricciones.longitudMaxima).toBe(50);
    expect(serializado.catalogos.TIPOS_RIESGO.tipoOrigen).toBe('EMBEBIDO');
    expect(serializado.catalogos.TIPOS_RIESGO.elementos[0].activo).toBe(true);
    expect(serializado.catalogos.TIPOS_RIESGO.elementos[0].codigo).toBe('TEC');
  });

  it('no degrada tipos aún no editables cuando no fueron modificados', () => {
    const original = {
      codigoFormulario: 'FORM_RICO',
      nombreFormulario: 'Rico',
      secciones: [{
        clave: 'sec', titulo: 'Sec', orden: 1, campos: [
          { clave: 'controles', etiqueta: 'Controles', tipo: 'REPETIDOR', obligatorio: false, soloLectura: false, camposElemento: [{ rutaRelativa: 'descripcion', tipo: 'AREA_TEXTO' }] }
        ]
      }]
    };

    const model = normalizarJsonABuilderModel(JSON.stringify(original));
    expect(model.secciones[0].campos[0].tipo).toBe('texto');
    expect(model.secciones[0].campos[0].tipoOriginal).toBe('REPETIDOR');

    const serializado = JSON.parse(serializarBuilderModelAJson(model));
    expect(serializado.secciones[0].campos[0].tipo).toBe('REPETIDOR');
    expect(serializado.secciones[0].campos[0].camposElemento[0].rutaRelativa).toBe('descripcion');
  });

  it('valida unicidad de catálogos, elementos e integridad de referencias', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'FORM_VALIDACION',
      nombreFormulario: 'Validación',
      catalogos: [
        { codigo: 'CAT_A', nombre: 'Catálogo A', elementos: [
          { codigo: 'X', valor: 'Uno', orden: 1 },
          { codigo: 'x', valor: 'Duplicado', orden: 0 }
        ] },
        { codigo: 'cat_a', nombre: 'Duplicado', elementos: [] }
      ],
      secciones: [{ id: 's', clave: 's', titulo: 'S', orden: 1, columnasPorFila: 2, campos: [
        { id: 'c', clave: 'seleccion', etiqueta: 'Selección', tipo: 'selector-catalogo', codigoCatalogo: 'NO_EXISTE', obligatorio: true, soloLectura: false, anchoColumnas: 1 }
      ] }]
    };

    const mensajes = validarFormBuilderModel(model).map(error => error.mensaje).join(' | ');
    expect(mensajes).toContain('código de catálogo');
    expect(mensajes).toContain('está duplicado dentro del catálogo');
    expect(mensajes).toContain('orden entero');
    expect(mensajes).toContain('catálogo inexistente');
  });

  it('acepta códigos alfanuméricos y referencias válidas sin convertirlos a números', () => {
    const model: FormBuilderModel = {
      codigoFormulario: 'FORM_OK',
      nombreFormulario: 'OK',
      catalogos: [{ codigo: 'AREAS', nombre: 'Áreas', elementos: [
        { codigo: 'G-IVM', valor: 'Gerencia IVM', orden: 1 },
        { codigo: 'GTIC', valor: 'Tecnología', orden: 2 }
      ] }],
      secciones: [{ id: 's', clave: 's', titulo: 'S', orden: 1, columnasPorFila: 2, campos: [
        { id: 'c1', clave: 'area', etiqueta: 'Área', tipo: 'selector-catalogo', codigoCatalogo: 'AREAS', obligatorio: true, soloLectura: false, anchoColumnas: 1 },
        { id: 'c2', clave: 'areasRelacionadas', etiqueta: 'Áreas relacionadas', tipo: 'catalogo-multiple', codigoCatalogo: 'AREAS', obligatorio: false, soloLectura: false, anchoColumnas: 1 }
      ] }]
    };

    expect(validarFormBuilderModel(model)).toEqual([]);
    const serializado = JSON.parse(serializarBuilderModelAJson(model));
    expect(serializado.catalogos[0].elementos.map((item: { codigo: string }) => item.codigo)).toEqual(['G-IVM', 'GTIC']);
  });

  it('inicializa los campos GTIC 17, 18 y 19 como opcionales y preserva explícitamente true/false en roundtrip', () => {
    const ids = [17, 18, 19];
    const campos = ids.map((id, idx) => {
      const descriptor = obtenerCampoCanonico(id);
      expect(descriptor).toBeTruthy();
      return construirCampoCanonicoBuilderModel(descriptor!, { id: `gtic_${id}`, orden: idx + 1 });
    });

    expect(campos.map(c => c.obligatorio)).toEqual([false, false, false]);

    const model: FormBuilderModel = {
      codigoFormulario: 'FORM_GTIC',
      nombreFormulario: 'Formulario GTIC',
      catalogos: [],
      secciones: [{
        id: 'sec_1',
        clave: 'identificacion',
        titulo: '1. Identificación y Riesgo Inherente',
        orden: 1,
        columnasPorFila: 2,
        campos
      }]
    };

    const jsonInicial = serializarBuilderModelAJson(model);
    const reabiertoOpcional = normalizarJsonABuilderModel(jsonInicial);
    expect(reabiertoOpcional.secciones[0].campos.map(c => c.obligatorio)).toEqual([false, false, false]);

    // Configurar 17 y 19 como obligatorios, mantener 18 opcional
    reabiertoOpcional.secciones[0].campos[0].obligatorio = true;
    reabiertoOpcional.secciones[0].campos[2].obligatorio = true;
    const jsonEditado = serializarBuilderModelAJson(reabiertoOpcional);
    const reabiertoEditado = normalizarJsonABuilderModel(jsonEditado);
    expect(reabiertoEditado.secciones[0].campos.map(c => c.obligatorio)).toEqual([true, false, true]);

    // Volver 17 a opcional
    reabiertoEditado.secciones[0].campos[0].obligatorio = false;
    const jsonFinal = serializarBuilderModelAJson(reabiertoEditado);
    const reabiertoFinal = normalizarJsonABuilderModel(jsonFinal);
    expect(reabiertoFinal.secciones[0].campos.map(c => c.obligatorio)).toEqual([false, false, true]);
  });
});
