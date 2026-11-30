import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormBuilderInspectorComponent } from './form-builder-inspector.component';
import { normalizarJsonABuilderModel, serializarBuilderModelAJson, TIPOS_CONTROLES_DISPONIBLES } from '../../../models/form-builder.models';
import { validarFormBuilderModel } from '../../../utils/form-builder-validator.util';

describe('FormBuilderInspectorComponent — fórmula central pinneada', () => {
  let fixture: ComponentFixture<FormBuilderInspectorComponent>;
  let component: FormBuilderInspectorComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [FormBuilderInspectorComponent] }).compileComponents();
    fixture = TestBed.createComponent(FormBuilderInspectorComponent);
    component = fixture.componentInstance;
    component.tiposControles = [...TIPOS_CONTROLES_DISPONIBLES];
    component.campoActivo = { id: 'formula_1', clave: 'total', etiqueta: 'Total', tipo: 'formula', obligatorio: false, soloLectura: true, anchoColumnas: 1 };
    component.formulaVersionesDisponibles = [{ formulaId: 7, formulaVersionId: 8, codigo: 'F_TOTAL', nombre: 'Total', version: 2, estado: 'APPROVED', tipoResultado: 'DECIMAL', hash: 'a'.repeat(64), expresion: 'a + b' }];
    fixture.detectChanges();
    component.toggleSeccion('reglas');
    fixture.detectChanges();
  });

  it('guarda la versión exacta y no una referencia latest', () => {
    component.seleccionarFormulaCentral('8');
    expect(component.campoActivo?.formulaId).toBe(7);
    expect(component.campoActivo?.formulaVersionId).toBe(8);
    expect(component.campoActivo?.formulaVersion).toBe(2);
    expect(component.campoActivo?.formula).toBe('a + b');
  });

  it('expone opciones acotadas con búsqueda por código, versión, estado y expresión', () => {
    const option = component.formulaVersionSelectOptions[0];
    expect(option).toEqual(expect.objectContaining({
      value: 8,
      label: 'Total · v2 · Aprobada',
      searchText: expect.stringContaining('a + b')
    }));
  });

  it('presenta el nombre funcional, FI y el campo matriz para una fórmula institucional', () => {
    component.formulaVersionesDisponibles = [{
      formulaId: 1,
      formulaVersionId: 8,
      codigo: 'F01_VALOR_RIESGO_INHERENTE',
      nombre: 'Fórmula institucional 01',
      referenciaInstitucional: { numero: 1, targetField: 'valor_riesgo_inherente', sourceCell: 'Matriz Consolidada!L2', excelColumn: 'L' },
      version: 1,
      estado: 'DRAFT',
      tipoResultado: 'DECIMAL',
      hash: 'a'.repeat(64),
      expresion: 'frecuencia + impacto - 1'
    }];
    component.tiposControles = [{ tipo: 'formula', etiqueta: 'Fórmula', descripcion: 'Campo calculado', icono: 'function', categoria: 'avanzado', requiereCatalogo: false, requiereOpciones: false, requiereFormula: true }];
    component.campoActivo = { id: 'formula_1', clave: 'valor_riesgo_inherente', etiqueta: 'Valor del Riesgo Inherente', tipo: 'formula', obligatorio: false, soloLectura: true, anchoColumnas: 1, formulaVersionId: 8, formulaVersion: 1, formulaCodigo: 'F01_VALOR_RIESGO_INHERENTE' };
    fixture.detectChanges();

    expect(component.formulaVersionSelectOptions[0].label).toBe('Valor del Riesgo Inherente · FI · v1 · Borrador');
    expect(component.formulaVersionSelectOptions[0].searchText).toContain('valor del riesgo inherente');
    expect(fixture.nativeElement.textContent).toContain('Campo matriz: Valor del Riesgo Inherente');
  });

  it('recupera la expresión del catálogo sin duplicarla en el JSON del formulario', () => {
    const model = normalizarJsonABuilderModel(JSON.stringify({
      secciones: [{ clave: 'riesgo', campos: [{ clave: 'riesgo_residual_descripcion', tipo: 'formula', formulaVersionId: 110, formulaCodigo: 'F10_RIESGO_RESIDUAL_DESCRIPCION', formulaVersion: 1 }] }]
    }));
    component.campoActivo = model.secciones[0].campos[0];
    component.formulaVersionesDisponibles = [{
      formulaId: 10,
      formulaVersionId: 110,
      codigo: 'F10_RIESGO_RESIDUAL_DESCRIPCION',
      nombre: 'Fórmula institucional 10',
      version: 1,
      estado: 'DRAFT',
      tipoResultado: 'TEXT',
      hash: 'b'.repeat(64),
      expresion: 'riesgo_residual'
    }];
    fixture.changeDetectorRef.markForCheck();
    fixture.detectChanges();

    expect(component.formulaVersionSeleccionada?.formulaVersionId).toBe(110);
    expect(component.formulaExpresionTecnica).toBe('riesgo_residual');
    expect(fixture.nativeElement.textContent).not.toContain('Sin fórmula asignada');
    expect(fixture.nativeElement.textContent).toContain('Expresión técnica: riesgo_residual');

    const raw = JSON.parse(serializarBuilderModelAJson(model)) as { secciones: Array<{ campos: Array<Record<string, unknown>> }> };
    expect(raw.secciones[0].campos[0]['formulaVersionId']).toBe(110);
    expect(raw.secciones[0].campos[0]['formulaCodigo']).toBe('F10_RIESGO_RESIDUAL_DESCRIPCION');
    expect(raw.secciones[0].campos[0]['formula']).toBeUndefined();
  });

  it('mantiene la referencia cuando el catálogo no la puede verificar y no selecciona otra versión', () => {
    component.campoActivo = {
      id: 'formula_no_verificable',
      clave: 'frecuencia_residual',
      etiqueta: 'Frecuencia Residual',
      tipo: 'formula',
      formulaModo: 'central',
      formulaVersionId: 111,
      formulaCodigo: 'F11_FRECUENCIA_RESIDUAL',
      formulaVersion: 1,
      obligatorio: false,
      soloLectura: true,
      anchoColumnas: 1
    };
    component.formulaVersionesDisponibles = [{
      formulaId: 10,
      formulaVersionId: 999,
      codigo: 'F10_RIESGO_RESIDUAL_DESCRIPCION',
      nombre: 'Fórmula institucional 10',
      version: 1,
      estado: 'DRAFT',
      tipoResultado: 'TEXT',
      hash: 'c'.repeat(64),
      expresion: 'otra_expresion'
    }];
    fixture.changeDetectorRef.markForCheck();
    fixture.detectChanges();

    expect(component.formulaVersionSeleccionada).toBeNull();
    expect(component.formulaExpresionTecnica).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('referencia existente no verificable temporalmente');
    expect(fixture.nativeElement.textContent).toContain('ID exacto: 111');
    expect(fixture.nativeElement.textContent).not.toContain('otra_expresion');
  });

  it('rechaza identificadores no enteros sin alterar la fórmula fijada', () => {
    component.seleccionarFormulaCentral(8);
    component.seleccionarFormulaCentral('8.5');
    expect(component.campoActivo?.formulaVersionId).toBe(8);
    expect(component.campoActivo?.formula).toBe('a + b');
  });
  it('permite desvincular una fórmula central sin resolver otra versión', () => {
    component.seleccionarFormulaCentral(8);
    component.seleccionarFormulaCentral(null);
    expect(component.campoActivo?.formulaVersionId).toBeUndefined();
    expect(component.campoActivo?.formulaId).toBeUndefined();
    expect(component.campoActivo?.formula).toBeUndefined();
  });

  it('elimina del JSON los metadatos centrales al desvincular', () => {
    const model = normalizarJsonABuilderModel(JSON.stringify({
      secciones: [{ clave: 'general', campos: [{ clave: 'total', tipo: 'formula', formula: 'a + b', formulaFuente: 'formula', formulaId: 7, formulaVersionId: 8, formulaCodigo: 'F_TOTAL', formulaVersion: 2 }] }]
    }));
    const campo = model.secciones[0].campos[0];
    component.campoActivo = campo;
    component.seleccionarFormulaCentral(null);

    const serialized = JSON.parse(serializarBuilderModelAJson(model)) as { secciones: Array<{ campos: Array<Record<string, unknown>> }> };
    expect(serialized.secciones[0].campos[0]['formulaVersionId']).toBeUndefined();
    expect(serialized.secciones[0].campos[0]['formulaId']).toBeUndefined();
    expect(serialized.secciones[0].campos[0]['formula']).toBeNull();
  });

  it('persiste solo la vinculación central y permite validar el borrador sin fórmula embebida', () => {
    const model = normalizarJsonABuilderModel(JSON.stringify({
      secciones: [{ clave: 'riesgo', titulo: 'Riesgo', campos: [
        { clave: 'frecuencia_inherente', etiqueta: 'Frecuencia', tipo: 'numero' },
        { clave: 'impacto_inherente', etiqueta: 'Impacto', tipo: 'numero' },
        { clave: 'valor_riesgo_inherente', etiqueta: 'VRI', tipo: 'formula', formulaVersionId: 8, formulaCodigo: 'F01_VALOR_RIESGO_INHERENTE', formulaVersion: 1 }
      ] }]
    }));

    const serialized = JSON.parse(serializarBuilderModelAJson(model)) as { secciones: Array<{ campos: Array<Record<string, unknown>> }> };
    const vri = serialized.secciones[0].campos[2];

    expect(vri['formulaVersionId']).toBe(8);
    expect(vri['formulaCodigo']).toBe('F01_VALOR_RIESGO_INHERENTE');
    expect(vri['formula']).toBeUndefined();
    expect(validarFormBuilderModel(model)).toEqual([]);
  });

  it('conserva identidad y versión exactas para F07 a F11 después del roundtrip', () => {
    const formulas = [
      ['F07_NIVEL_CONTROL_CORRECTIVO', 107],
      ['F08_PORCENTAJE_CONTROL_CORRECTIVO', 108],
      ['F09_EFECTIVIDAD_TOTAL_PONDERADA', 109],
      ['F10_RIESGO_RESIDUAL_DESCRIPCION', 110],
      ['F11_FRECUENCIA_RESIDUAL', 111]
    ] as const;
    const original = JSON.stringify({
      secciones: [{ clave: 'formulas', campos: formulas.map(([codigo, formulaVersionId], index) => ({
        clave: `formula_${index + 7}`,
        tipo: 'formula',
        formulaVersionId,
        formulaCodigo: codigo,
        formulaVersion: 1
      })) }]
    });

    const model = normalizarJsonABuilderModel(original);
    const serialized = JSON.parse(serializarBuilderModelAJson(model)) as { secciones: Array<{ campos: Array<Record<string, unknown>> }> };
    const recovered = normalizarJsonABuilderModel(JSON.stringify(serialized));

    formulas.forEach(([codigo, formulaVersionId], index) => {
      const field = recovered.secciones[0].campos[index];
      expect(field.formulaCodigo).toBe(codigo);
      expect(field.formulaVersionId).toBe(formulaVersionId);
      expect(field.formulaVersion).toBe(1);
      expect(field.formula).toBeUndefined();
      expect(serialized.secciones[0].campos[index]['formula']).toBeUndefined();
    });
  });
});
