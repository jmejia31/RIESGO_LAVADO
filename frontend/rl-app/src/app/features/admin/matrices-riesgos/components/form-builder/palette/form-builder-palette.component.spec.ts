import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormBuilderPaletteComponent } from './form-builder-palette.component';
import { TIPOS_CONTROLES_BIBLIOTECA, TIPOS_CONTROLES_DISPONIBLES, SeccionBuilderModel } from '../../../models/form-builder.models';

describe('FormBuilderPaletteComponent — UI-FORM.2 Biblioteca de Campos', () => {
  let component: FormBuilderPaletteComponent;
  let fixture: ComponentFixture<FormBuilderPaletteComponent>;

  const mockSecciones: SeccionBuilderModel[] = [
    {
      id: 'sec_1',
      clave: 'datos_generales',
      titulo: 'Datos Generales',
      orden: 1,
      columnasPorFila: 2,
      campos: [
        { id: 'cmp_1', clave: 'nombre', etiqueta: 'Nombre Completo', tipo: 'texto', obligatorio: true, soloLectura: false, anchoColumnas: 1 }
      ]
    },
    {
      id: 'sec_2',
      clave: 'evaluacion',
      titulo: 'Evaluación Técnica',
      orden: 2,
      columnasPorFila: 1,
      campos: []
    }
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [FormBuilderPaletteComponent]
    }).compileComponents();

    fixture = TestBed.createComponent(FormBuilderPaletteComponent);
    component = fixture.componentInstance;
    component.tiposControles = [...TIPOS_CONTROLES_DISPONIBLES];
    component.secciones = [...mockSecciones];
    component.soloLectura = false;
    component.seccionActivaId = 'sec_1';
    fixture.detectChanges();
  });

  it('1. renderiza las tres categorías oficiales: Básicos, Selección y Avanzados', () => {
    const el = fixture.nativeElement as HTMLElement;
    const titulos = Array.from(el.querySelectorAll('.palette-group__heading strong')).map(h => h.textContent?.trim());
    expect(titulos).toContain('Básicos');
    expect(titulos).toContain('Selección');
    expect(titulos).toContain('Avanzados');
  });

  it('2. agrupa la cantidad exacta de controles por categoría (4 Básicos, 4 Selección, 12 Avanzados = 20 total)', () => {
    expect(component.controlesBasicos().length).toBe(4);
    expect(component.controlesSeleccion().length).toBe(4);
    expect(component.controlesAvanzados().length).toBe(12);
    expect(component.totalFiltrados()).toBe(20);
  });

  it('3. busca en tiempo real por etiqueta (nombre)', () => {
    component.cambiarBusqueda('Texto largo');
    fixture.detectChanges();

    expect(component.totalFiltrados()).toBe(1);
    expect(component.controlesFiltrados()[0].tipo).toBe('texto-largo');
  });

  it('4. busca en tiempo real por descripción', () => {
    component.cambiarBusqueda('múltiples líneas');
    fixture.detectChanges();

    expect(component.totalFiltrados()).toBe(1);
    expect(component.controlesFiltrados()[0].tipo).toBe('texto-largo');
  });

  it('5. busca en tiempo real por tipo técnico', () => {
    component.cambiarBusqueda('selector-catalogo');
    fixture.detectChanges();

    expect(component.totalFiltrados()).toBe(1);
    expect(component.controlesFiltrados()[0].etiqueta).toBe('Lista desplegable');
  });

  it('6. busca por categoría normalizada para devolver el grupo completo', () => {
    component.cambiarBusqueda('seleccion');
    fixture.detectChanges();

    expect(component.controlesSeleccion().length).toBe(4);
    expect(component.controlesBasicos().length).toBe(0);
    expect(component.controlesAvanzados().length).toBe(0);
  });

  it('7. búsqueda es case-insensitive', () => {
    component.cambiarBusqueda('NUMERO');
    fixture.detectChanges();

    expect(component.totalFiltrados()).toBe(1);
    expect(component.controlesFiltrados()[0].tipo).toBe('numero');
  });

  it('8. búsqueda es tolerante a acentos ortográficos (NFD normalization)', () => {
    component.cambiarBusqueda('numero');
    fixture.detectChanges();
    expect(component.totalFiltrados()).toBe(1);
    expect(component.controlesFiltrados()[0].tipo).toBe('numero');

    component.cambiarBusqueda('formula');
    fixture.detectChanges();
    expect(component.totalFiltrados()).toBe(1);
    expect(component.controlesFiltrados()[0].tipo).toBe('formula');
  });

  it('9. muestra empty state profesional si no hay coincidencias', () => {
    component.cambiarBusqueda('control-inexistente-xyz');
    fixture.detectChanges();

    expect(component.totalFiltrados()).toBe(0);
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('No se encontraron campos compatibles');
  });

  it('10. limpiar búsqueda restaura todos los controles', () => {
    component.cambiarBusqueda('fecha');
    fixture.detectChanges();
    expect(component.totalFiltrados()).toBe(3);

    component.limpiarBusqueda();
    fixture.detectChanges();
    expect(component.totalFiltrados()).toBe(20);
    expect(component.terminoBusqueda()).toBe('');
  });

  it('11. click en tarjeta emite agregarCampo cuando hay seccionActivaId', () => {
    let emitido: unknown = null;
    component.agregarCampo.subscribe(ctrl => emitido = ctrl);

    const el = fixture.nativeElement as HTMLElement;
    const card = el.querySelector('.palette-card') as HTMLElement;
    card.click();

    expect(emitido).toBeTruthy();
  });

  it('12. click en tarjeta no emite agregarCampo si seccionActivaId es null', () => {
    component.seccionActivaId = null;
    fixture.detectChanges();

    let emitido = false;
    component.agregarCampo.subscribe(() => emitido = true);

    const el = fixture.nativeElement as HTMLElement;
    const card = el.querySelector('.palette-card') as HTMLElement;
    card.click();

    expect(emitido).toBe(false);
  });

  it('13. teclado Enter y Space emiten agregarCampo de forma accesible', () => {
    let emitidos = 0;
    component.agregarCampo.subscribe(() => emitidos++);

    const el = fixture.nativeElement as HTMLElement;
    const card = el.querySelector('.palette-card') as HTMLElement;

    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    expect(emitidos).toBe(1);

    card.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));
    expect(emitidos).toBe(2);
  });

  it('14. dragstart transporta exclusivamente el identificador de tipo seguro', () => {
    const dataTransferMap = new Map<string, string>();
    const mockDataTransfer = {
      setData: (format: string, data: string) => dataTransferMap.set(format, data),
      getData: (format: string) => dataTransferMap.get(format) || '',
      effectAllowed: ''
    } as unknown as DataTransfer;

    const dragEvent = {
      type: 'dragstart',
      dataTransfer: mockDataTransfer,
      preventDefault: vi.fn()
    } as unknown as DragEvent;

    const ctrl = TIPOS_CONTROLES_DISPONIBLES[0]; // texto
    component.onDragStart(dragEvent, ctrl);

    expect(dataTransferMap.get('text/plain')).toBe('texto');
    expect(dataTransferMap.get('application/x-form-builder-control')).toBe('texto');
    expect(mockDataTransfer.effectAllowed).toBe('copy');
  });

  it('15. dragstart es cancelado si soloLectura es true o seccionActivaId es null', () => {
    component.soloLectura = true;
    const preventDefaultSpy = vi.fn();
    const dragEvent = {
      type: 'dragstart',
      preventDefault: preventDefaultSpy
    } as unknown as DragEvent;

    component.onDragStart(dragEvent, TIPOS_CONTROLES_DISPONIBLES[0]);
    expect(preventDefaultSpy).toHaveBeenCalled();
  });

  it('16. modo soloLectura conserva la biblioteca visual y bloquea la interacción', () => {
    component.soloLectura = true;
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Agregar campos');
    expect(el.querySelector('#buscador-palette')).not.toBeNull();
    expect(el.querySelectorAll('.palette-card').length).toBe(4);
    expect(el.querySelectorAll('.palette-card[draggable="true"]').length).toBe(0);
    expect(el.querySelectorAll('.palette-card[aria-disabled="true"]').length).toBe(4);
  });

  it('17. modo soloLectura no emite agregarCampo por click ni teclado', () => {
    component.soloLectura = true;
    fixture.detectChanges();

    let emitidos = 0;
    component.agregarCampo.subscribe(() => emitidos++);

    const el = fixture.nativeElement as HTMLElement;
    const card = el.querySelector('.palette-card') as HTMLElement;
    card.click();
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));

    expect(emitidos).toBe(0);
  });

  it('18. mantiene un único grupo abierto y permite cerrar el grupo activo', () => {
    const grupos = component.gruposInstitucionales();
    expect(grupos.length).toBe(3);
    expect(grupos.filter(grupo => component.estaGrupoAbierto(grupo.clave)).length).toBe(1);

    component.toggleGrupo(grupos[1].clave);
    expect(component.estaGrupoAbierto(grupos[1].clave)).toBe(true);
    expect(component.estaGrupoAbierto(grupos[0].clave)).toBe(false);
    expect(grupos.filter(grupo => component.estaGrupoAbierto(grupo.clave)).length).toBe(1);

    component.toggleGrupo(grupos[1].clave);
    expect(grupos.filter(grupo => component.estaGrupoAbierto(grupo.clave)).length).toBe(0);
  });

  it('19. la búsqueda muestra solo el primer grupo con coincidencias sin desplegar los demás', () => {
    component.cambiarBusqueda('selector-catalogo');
    fixture.detectChanges();

    const grupos = component.gruposInstitucionales();
    expect(grupos.length).toBe(1);
    expect(grupos[0].controles[0].tipo).toBe('selector-catalogo');
    expect(component.estaGrupoAbierto(grupos[0].clave)).toBe(true);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('.palette-card').length).toBe(1);
  });

  it('20. la búsqueda sin coincidencias no reabre grupos ni altera el inventario técnico', () => {
    component.cambiarBusqueda('no-existe-59');
    fixture.detectChanges();

    expect(component.totalFiltrados()).toBe(0);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('.palette-card').length).toBe(0);
    expect(component.grupoAbierto()).toBeNull();
  });

  it('21. restaura grupos de apoyo del catálogo canónico sin imponer secciones al formulario', () => {
    component.tiposControles = [...TIPOS_CONTROLES_BIBLIOTECA];
    fixture.detectChanges();

    const grupos = component.gruposInstitucionales();
    const controlesAgrupados = grupos.flatMap(grupo => grupo.controles);
    const idsAgrupados = controlesAgrupados
      .filter(control => control.campoCanonicoId !== undefined)
      .map(control => control.campoCanonicoId);
    const idsBiblioteca = component.tiposControles
      .filter(control => control.campoCanonicoId !== undefined)
      .map(control => control.campoCanonicoId);
    const gruposEsperados = [...new Set(component.tiposControles.map(control =>
      control.grupoInstitucional ?? `categoria:${control.categoria}`
    ))];

    expect(grupos.map(grupo => grupo.clave)).toEqual(gruposEsperados);
    expect(grupos.every(grupo => grupo.controles.every(control =>
      grupo.clave === (control.grupoInstitucional ?? `categoria:${control.categoria}`)
    ))).toBe(true);
    expect(grupos.some(grupo => grupo.clave.startsWith('B') && grupo.institucional)).toBe(true);
    expect(controlesAgrupados.length).toBe(component.tiposControles.length);
    expect(idsAgrupados.slice().sort((a, b) => (a ?? 0) - (b ?? 0)))
      .toEqual(idsBiblioteca.slice().sort((a, b) => (a ?? 0) - (b ?? 0)));
    expect(new Set(idsAgrupados).size).toBe(idsBiblioteca.length);
    expect(controlesAgrupados.filter(control => control.campoCanonicoId === undefined).length)
      .toBe(component.tiposControles.filter(control => control.campoCanonicoId === undefined).length);
    expect(TIPOS_CONTROLES_BIBLIOTECA.filter(control => control.campoCanonicoId === 32)).toHaveLength(1);
    expect(TIPOS_CONTROLES_BIBLIOTECA.filter(control => (control.campoCanonicoId ?? 0) >= 40 && (control.campoCanonicoId ?? 0) <= 49)).toHaveLength(10);
  });

  it('22. cerrar y reabrir el mismo grupo conserva un único estado activo', () => {
    const grupo = component.gruposInstitucionales()[0];
    expect(component.estaGrupoAbierto(grupo.clave)).toBe(true);
    component.toggleGrupo(grupo.clave);
    expect(component.estaGrupoAbierto(grupo.clave)).toBe(false);
    component.toggleGrupo(grupo.clave);
    expect(component.estaGrupoAbierto(grupo.clave)).toBe(true);
    expect(component.gruposInstitucionales().filter(item => component.estaGrupoAbierto(item.clave))).toHaveLength(1);
  });
});
