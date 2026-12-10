import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormBuilderComponent } from './form-builder.component';

describe('FormBuilderComponent — fuente de verdad de catálogos', () => {
  let fixture: ComponentFixture<FormBuilderComponent>;
  let component: FormBuilderComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [FormBuilderComponent]
    }).compileComponents();
  });

  function crearComponente(jsonDefinicion: string): void {
    fixture = TestBed.createComponent(FormBuilderComponent);
    component = fixture.componentInstance;
    component.jsonDefinicion = jsonDefinicion;
    component.esAdministrador = true;
    fixture.detectChanges();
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
});
