import { MetodologiaFormulario } from '../models/matrices-riesgos.models';
import {
  formatearValorRespuesta,
  construirRespuestasFormularioPersistibles,
  obtenerCampoMaestroRiesgo,
  normalizarDefinicionFormulario,
  normalizarMetodologiaFormulario,
  normalizarRespuestasFormulario,
  normalizarTipoCampoRenderer,
  tieneValorRespuesta
} from './dynamic-form-renderer.util';

describe('Renderer dinámico — normalización defensiva', () => {
  it('normaliza los nueve tipos canónicos y sus aliases operativos', () => {
    const casos: Array<[string, string]> = [
      ['texto', 'texto'],
      ['number', 'numero'],
      ['date', 'fecha'],
      ['textarea', 'texto-largo'],
      ['select', 'selector-catalogo'],
      ['opciones', 'radio'],
      ['multiselect', 'catalogo-multiple'],
      ['booleano', 'checkbox'],
      ['calculado', 'formula']
    ];

    for (const [entrada, esperado] of casos) {
      expect(normalizarTipoCampoRenderer(entrada).tipo).toBe(esperado);
    }
  });

  it('resuelve Código de Riesgo como dato maestro de solo lectura y no lo persiste como respuesta', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [{ clave: 'identificacion', titulo: 'Identificación', campos: [{
        clave: 'rieCodigo',
        etiqueta: 'Código de Riesgo',
        tipo: 'texto',
        campoCanonicoId: 2,
        obligatorio: true
      }] }]
    });
    const campo = definicion.secciones[0].campos[0];

    expect(campo).toEqual(expect.objectContaining({ campoCanonicoId: 2, tipo: 'texto', soloLectura: true }));
    expect(obtenerCampoMaestroRiesgo(campo)).toBe(2);
    expect(construirRespuestasFormularioPersistibles({ rieCodigo: 'R-005' }, definicion.secciones)).toEqual({});
  });

  it('normaliza el campo 32 como proyección vinculada 1:N y no lo persiste como respuesta', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [{ clave: 'controles', titulo: 'Controles', campos: [{
        clave: 'nivel_automatizacion_controles',
        etiqueta: 'Nivel de Automatización de los Controles',
        tipo: 'controles-vinculados',
        campoCanonicoId: 32,
        fuenteVinculada: 'RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION',
        cardinalidad: '1:N',
        obligatorio: false,
        soloLectura: true,
        persistirRespuesta: false
      }] }]
    });
    const campo = definicion.secciones[0].campos[0];

    expect(campo).toEqual(expect.objectContaining({
      tipo: 'controles-vinculados',
      campoCanonicoId: 32,
      cardinalidad: '1:N',
      persistirRespuesta: false,
      soloLectura: true
    }));
    expect(construirRespuestasFormularioPersistibles(
      { nivel_automatizacion_controles: 'Manual' },
      definicion.secciones
    )).toEqual({});
  });

  it('normaliza los campos 40–49 como proyecciones de mitigación no persistibles', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [{ clave: 'mitigacion', titulo: 'Mitigación', campos: [
        { clave: 'plan_mitigacion_descripcion', etiqueta: 'incorrecta', tipo: 'texto', campoCanonicoId: 40 },
        { clave: 'cantidad_acciones_mitigacion', etiqueta: 'incorrecta', tipo: 'numero', campoCanonicoId: 41 },
        { clave: 'actividades_descripcion', etiqueta: 'incorrecta', tipo: 'texto-largo', campoCanonicoId: 42 },
        { clave: 'cantidad_actividades', etiqueta: 'incorrecta', tipo: 'numero', campoCanonicoId: 43 },
        { clave: 'plan_monitoreo_seguimiento', etiqueta: 'incorrecta', tipo: 'texto-largo', campoCanonicoId: 44 },
        { clave: 'plan_responsables', etiqueta: 'incorrecta', tipo: 'texto-largo', campoCanonicoId: 45 },
        { clave: 'plan_fecha_inicio', etiqueta: 'incorrecta', tipo: 'fecha', campoCanonicoId: 46 },
        { clave: 'plan_fecha_fin', etiqueta: 'incorrecta', tipo: 'fecha', campoCanonicoId: 47 },
        { clave: 'plan_recursos', etiqueta: 'incorrecta', tipo: 'texto-largo', campoCanonicoId: 48 },
        { clave: 'plan_presupuesto', etiqueta: 'incorrecta', tipo: 'numero', campoCanonicoId: 49 }
      ] }]
    });

    expect(definicion.secciones[0].campos.map(campo => campo.tipo)).toEqual(Array(10).fill('mitigacion-vinculada'));
    expect(definicion.secciones[0].campos.map(campo => campo.etiqueta)).toEqual(Array(10).fill('incorrecta'));
    expect(construirRespuestasFormularioPersistibles({ plan_mitigacion_descripcion: 'no' }, definicion.secciones)).toEqual({});
  });

  it('usa la etiqueta canónica como fallback cuando el vínculo no trae una etiqueta visible', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [{ clave: 'mitigacion', titulo: 'Mitigación', campos: [{
        clave: 'plan_presupuesto',
        tipo: 'mitigacion-vinculada',
        campoCanonicoId: 49
      }] }]
    });

    expect(definicion.secciones[0].campos[0].etiqueta).toBe('Presupuesto');
  });

  it('degrada tipos desconocidos sin convertirlos silenciosamente en texto editable', () => {
    expect(normalizarTipoCampoRenderer('control-futuro')).toEqual({
      tipo: 'desconocido',
      tipoOriginal: 'control-futuro'
    });
    expect(normalizarTipoCampoRenderer(null)).toEqual({ tipo: 'desconocido', tipoOriginal: null });
  });

  it('tolera JSON vacío o malformado sin lanzar excepciones', () => {
    expect(normalizarDefinicionFormulario('', 'FORM', 'Formulario')).toEqual({
      codigoFormulario: 'FORM',
      nombreFormulario: 'Formulario',
      secciones: []
    });
    expect(normalizarDefinicionFormulario('{mal-json', 'FORM', 'Formulario').secciones).toEqual([]);
  });

  it('acepta aliases de contrato para secciones y campos', () => {
    const definicion = normalizarDefinicionFormulario({
      formCode: 'RIESGOS',
      formName: 'Riesgos dinámicos',
      sections: [{
        key: 'general',
        title: 'General',
        order: 2,
        columns: 3,
        fields: [{ key: 'monto', label: 'Monto', type: 'decimal', required: true, width: 2 }]
      }]
    });

    expect(definicion.codigoFormulario).toBe('RIESGOS');
    expect(definicion.nombreFormulario).toBe('Riesgos dinámicos');
    expect(definicion.secciones[0].columnasPorFila).toBe(3);
    expect(definicion.secciones[0].campos[0]).toEqual(expect.objectContaining({
      clave: 'monto',
      etiqueta: 'Monto',
      tipo: 'numero',
      obligatorio: true,
      anchoColumnas: 2
    }));
  });

  it('corrige mojibake en títulos, etiquetas y catálogos sin alterar códigos técnicos', () => {
    const bad = '\u00EF\u00BF\u00BD';
    const definicion = normalizarDefinicionFormulario({
      codigoFormulario: 'MATRIZ_RIESGOS_LAFT',
      nombreFormulario: 'Matriz de Riesgos LA/FT',
      secciones: [{
        clave: 'identificacion',
        titulo: `Identificaci${bad}n del riesgo`,
        campos: [
          { clave: 'area_principal', etiqueta: `${bad}rea principal`, tipo: 'texto' },
          { clave: 'dueno_riesgo', etiqueta: `Due${bad}o del riesgo`, tipo: 'texto' },
          { clave: 'objetivos_estrategicos', etiqueta: `Objetivo(s) estrat${bad}gico(s)`, tipo: 'texto' },
          { clave: 'regimen_afectado', etiqueta: `R${bad}gimen afectado`, tipo: 'texto' },
          { clave: 'transversalidad', etiqueta: `Transversalidad o interrelaci${bad}n con otros riesgos`, tipo: 'texto' }
        ]
      }],
      catalogos: [{
        codigo: 'MR_IMPACTO_1_5',
        nombre: 'Impacto',
        elementos: [{ codigo: '5', valor: `5 - Catastr${bad}fico`, orden: 5 }]
      }]
    });

    expect(definicion.codigoFormulario).toBe('MATRIZ_RIESGOS_LAFT');
    expect(definicion.secciones[0].titulo).toBe('Identificación del riesgo');
    expect(definicion.secciones[0].campos.map(campo => campo.etiqueta)).toEqual([
      'Área principal',
      'Dueño del riesgo',
      'Objetivo(s) estratégico(s)',
      'Régimen afectado',
      'Transversalidad o interrelación con otros riesgos'
    ]);
    expect(definicion.catalogos?.[0].codigo).toBe('MR_IMPACTO_1_5');
    expect(definicion.catalogos?.[0].elementos[0].valor).toBe('5 - Catastrófico');
  });

  it('ordena secciones y limita columnas/anchos inválidos a defaults seguros', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [
        { clave: 'b', titulo: 'B', orden: 20, columnasPorFila: 99, campos: [{ clave: 'b1', etiqueta: 'B1', tipo: 'texto', anchoColumnas: 99 }] },
        { clave: 'a', titulo: 'A', orden: 1, columnasPorFila: 1, campos: [{ clave: 'a1', etiqueta: 'A1', tipo: 'texto', anchoColumnas: 3 }] }
      ]
    });

    expect(definicion.secciones.map(s => s.clave)).toEqual(['a', 'b']);
    expect(definicion.secciones[0].columnasPorFila).toBe(1);
    expect(definicion.secciones[0].campos[0].anchoColumnas).toBe(3);
    expect(definicion.secciones[1].columnasPorFila).toBe(2);
    expect(definicion.secciones[1].campos[0].anchoColumnas).toBe(1);
  });

  it('descarta campos sin clave y duplicados globales conservando la primera definición', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [
        {
          clave: 'uno',
          campos: [
            { clave: 'codigo', etiqueta: 'Primero', tipo: 'texto' },
            { etiqueta: 'Sin clave', tipo: 'texto' }
          ]
        },
        {
          clave: 'dos',
          campos: [{ clave: 'CODIGO', etiqueta: 'Duplicado', tipo: 'numero' }]
        }
      ]
    });

    expect(definicion.secciones[0].campos).toHaveLength(1);
    expect(definicion.secciones[0].campos[0].etiqueta).toBe('Primero');
    expect(definicion.secciones[1].campos).toHaveLength(0);
  });

  it('fuerza fórmula y tipo desconocido a solo lectura', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [{
        clave: 'general',
        campos: [
          { clave: 'calc', etiqueta: 'Cálculo', tipo: 'formula', soloLectura: false, formula: 'a + b' },
          { clave: 'futuro', etiqueta: 'Futuro', tipo: 'widget-v2', soloLectura: false }
        ]
      }]
    });

    const [formula, desconocido] = definicion.secciones[0].campos;
    expect(formula).toEqual(expect.objectContaining({ tipo: 'formula', soloLectura: true }));
    expect(desconocido).toEqual(expect.objectContaining({
      tipo: 'desconocido',
      tipoOriginal: 'widget-v2',
      soloLectura: true
    }));
  });

  it('normaliza el permiso de valor manual en selectores de catálogo', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [{
        clave: 'general',
        campos: [{
          clave: 'responsable',
          etiqueta: 'Responsable',
          tipo: 'selector-catalogo',
          codigoCatalogo: 'MR_AREA_RESPONSABLE',
          permiteValorManual: true
        }]
      }]
    });

    expect(definicion.secciones[0].campos[0]).toEqual(expect.objectContaining({
      tipo: 'selector-catalogo',
      codigoCatalogo: 'MR_AREA_RESPONSABLE',
      permiteValorManual: true
    }));
  });

  it('preserva opciones inline sin blancos ni duplicados', () => {
    const definicion = normalizarDefinicionFormulario({
      secciones: [{
        clave: 'general',
        campos: [{ clave: 'decision', etiqueta: 'Decisión', tipo: 'radio', opciones: ['Sí', ' ', 'No', 'Sí'] }]
      }]
    });

    expect(definicion.secciones[0].campos[0].opciones).toEqual(['Sí', 'No']);
  });

  it('normaliza una metodología tipada usando el mismo contrato del renderer', () => {
    const metodologia: MetodologiaFormulario = {
      versionFormularioId: 7,
      codigo: 'MATRIZ',
      version: 2,
      secciones: [{
        clave: 's1',
        titulo: 'Sección',
        orden: 1,
        campos: [{ clave: 'acepta', etiqueta: 'Acepta', tipo: 'bool', obligatorio: false, soloLectura: false }]
      }],
      catalogos: [],
      reglas: []
    };

    const definicion = normalizarMetodologiaFormulario(metodologia);
    expect(definicion.codigoFormulario).toBe('MATRIZ');
    expect(definicion.secciones[0].campos[0].tipo).toBe('checkbox');
  });

  it('normaliza respuestas escalares y selección múltiple sin perder 0 ni false', () => {
    expect(normalizarRespuestasFormulario({
      cero: 0,
      falso: false,
      texto: 'dato',
      multi: ['A', 'A', 'B'],
      nulo: null
    })).toEqual({
      cero: 0,
      falso: false,
      texto: 'dato',
      multi: ['A', 'B'],
      nulo: null
    });
  });

  it('rechaza objetos arbitrarios y números no finitos en respuestas', () => {
    const normalizadas = normalizarRespuestasFormulario({
      objeto: { peligro: true },
      infinito: Number.POSITIVE_INFINITY
    });
    expect(normalizadas).toEqual({ objeto: null, infinito: null });
  });

  it('tolera respuestas JSON malformadas', () => {
    expect(normalizarRespuestasFormulario('{mal')).toEqual({});
    expect(normalizarRespuestasFormulario('[]')).toEqual({});
  });

  it('determina presencia de valor sin tratar 0 o false como vacíos', () => {
    expect(tieneValorRespuesta(0)).toBe(true);
    expect(tieneValorRespuesta(false)).toBe(true);
    expect(tieneValorRespuesta(['A'])).toBe(true);
    expect(tieneValorRespuesta([])).toBe(false);
    expect(tieneValorRespuesta('   ')).toBe(false);
    expect(tieneValorRespuesta(null)).toBe(false);
  });

  it('formatea lectura segura para escalares y selección múltiple', () => {
    expect(formatearValorRespuesta(0)).toBe('0');
    expect(formatearValorRespuesta(false)).toBe('No');
    expect(formatearValorRespuesta(true)).toBe('Sí');
    expect(formatearValorRespuesta(['A', 'B'])).toBe('A, B');
    expect(formatearValorRespuesta([])).toBe('-');
    expect(formatearValorRespuesta('')).toBe('-');
  });

  it('normaliza solo artefactos de coma flotante en la presentación decimal', () => {
    expect(formatearValorRespuesta(0.29999999999999993)).toBe('0.3');
    expect(formatearValorRespuesta(0.4999999999999999)).toBe('0.5');
    expect(formatearValorRespuesta(0.1234567890123456)).toBe('0.1234567890123456');
    expect(formatearValorRespuesta(1e-17)).toBe('1e-17');
  });

  it('formatea como porcentaje solo los valores declarados PERCENTAGE', () => {
    expect(formatearValorRespuesta(0.9, 'PERCENTAGE')).toBe('90 %');
    expect(formatearValorRespuesta('0.9', 'PERCENTAGE')).toBe('90 %');
    expect(formatearValorRespuesta(0.9, 'DECIMAL')).toBe('0.9');
  });
});
