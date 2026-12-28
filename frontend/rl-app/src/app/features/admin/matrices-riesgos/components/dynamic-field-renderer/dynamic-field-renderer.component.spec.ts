import { ComponentFixture, TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { Subject, of, throwError } from 'rxjs';
import { CampoFormulario } from '../../models/matrices-riesgos.models';
import { ControlRiesgoDto } from '../../models/matrices-riesgos-fase11.models';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { DynamicFieldRendererComponent } from './dynamic-field-renderer.component';

describe('DynamicFieldRendererComponent — controles dinámicos', () => {
  let fixture: ComponentFixture<DynamicFieldRendererComponent>;
  let component: DynamicFieldRendererComponent;
  let controlesApi: { listarControles: ReturnType<typeof vi.fn> };

  const campo = (tipo: string, extra: Partial<CampoFormulario> = {}): CampoFormulario => ({
    clave: `campo_${tipo.replace(/[^a-z0-9]+/gi, '_')}`,
    etiqueta: `Campo ${tipo}`,
    tipo,
    obligatorio: false,
    soloLectura: false,
    ...extra
  });

  beforeEach(async () => {
    controlesApi = { listarControles: vi.fn() };
    await TestBed.configureTestingModule({
      imports: [DynamicFieldRendererComponent],
      providers: [{ provide: MatricesRiesgosService, useValue: controlesApi }]
    }).compileComponents();

    fixture = TestBed.createComponent(DynamicFieldRendererComponent);
    component = fixture.componentInstance;
  });

  it('distingue cero actividades de una colección no recuperada', () => {
    expect(component.cantidadVisible({ cantidadActividades: 0 })).toBe(0);
    expect(component.cantidadVisible({ actividades: [] })).toBe(0);
    expect(component.cantidadVisible({})).toBe('Dato no disponible');
  });

  function render(campoActual: CampoFormulario, valor: any = null): HTMLElement {
    fixture.componentRef.setInput('campo', campoActual);
    fixture.componentRef.setInput('valor', valor);
    fixture.componentRef.setInput('opcionesCatalogo', component.opcionesCatalogo);
    fixture.componentRef.setInput('modoLectura', component.modoLectura);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('renderiza texto, número, fecha y texto largo con controles nativos correctos', () => {
    let host = render(campo('texto'));
    expect(host.querySelector('input[type="text"]')).not.toBeNull();

    host = render(campo('numero'));
    expect(host.querySelector('input[type="number"]')).not.toBeNull();

    host = render(campo('fecha'));
    expect(host.querySelector('input[type="date"]')).not.toBeNull();

    host = render(campo('texto-largo'));
    expect(host.querySelector('textarea')).not.toBeNull();
  });

  it('representa el campo No. como dato automático protegido sin inventar 0.00', () => {
    let host = render(campo('numero', {
      clave: 'ordinal',
      etiqueta: 'No.',
      campoCanonicoId: 1,
      soloLectura: true
    }));

    expect(host.querySelector('[data-system-field="ordinal"]')).not.toBeNull();
    expect(host.querySelector('input[type="number"]')).toBeNull();
    expect(host.textContent).toContain('Número automático');
    expect(host.textContent).not.toContain('0.00');

    host = render(campo('numero', {
      clave: 'ordinal',
      etiqueta: 'No.',
      campoCanonicoId: 1,
      soloLectura: true
    }), 7);
    expect(host.querySelector('[data-system-field="ordinal"]')?.textContent).toContain('7');
  });

  it('renderiza desplegable administrable y permite cambiar a captura manual', () => {
    const emitSpy = vi.spyOn(component.valorChange, 'emit');
    component.opcionesCatalogo = [
      { codigo: 'GTIC', valor: 'Gerencia de Tecnología de Información y Comunicaciones' },
      { codigo: 'RRHH', valor: 'Recursos Humanos' }
    ];

    let host = render(campo('selector-catalogo', { codigoCatalogo: 'MR_AREA_RESPONSABLE', permiteValorManual: true }), 'GTIC');
    const select = host.querySelector('select') as HTMLSelectElement;

    expect(select).not.toBeNull();
    expect(Array.from(select.options).map(opcion => opcion.textContent?.trim())).toEqual([
      'Seleccione una opción',
      'Gerencia de Tecnología de Información y Comunicaciones',
      'Recursos Humanos',
      'Otro / Escribir manualmente…'
    ]);
    expect(select.value).toBe('GTIC');
    expect(host.querySelector('input[type="text"]')).toBeNull();

    select.value = '__MANUAL__';
    select.dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();
    expect(emitSpy).toHaveBeenCalledWith(null);

    host = fixture.nativeElement as HTMLElement;
    const input = host.querySelector('input[type="text"]') as HTMLInputElement;
    expect(input).not.toBeNull();
    input.value = 'Área no catalogada';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    expect(emitSpy).toHaveBeenCalledWith('Área no catalogada');
  });

  it('muestra automáticamente la captura manual cuando el valor guardado no está catalogado', () => {
    component.opcionesCatalogo = [{ codigo: 'MITIGAR', valor: 'Mitigar' }];
    const host = render(campo('selector-catalogo', { codigoCatalogo: 'MR_RESPUESTA_RIESGO', permiteValorManual: true }), 'Respuesta especial');
    const select = host.querySelector('select') as HTMLSelectElement;
    const input = host.querySelector('input[type="text"]') as HTMLInputElement;

    expect(select.value).toBe('__MANUAL__');
    expect(input.value).toBe('Respuesta especial');
  });

  it('activa captura manual automáticamente cuando el catálogo flexible está vacío', () => {
    component.opcionesCatalogo = [];
    const host = render(campo('selector-catalogo', {
      codigoCatalogo: 'MR_AREA_RESPONSABLE',
      permiteValorManual: true,
      obligatorio: true
    }));

    const select = host.querySelector('select') as HTMLSelectElement;
    const input = host.querySelector('input[type="text"]') as HTMLInputElement;

    expect(select.value).toBe('__MANUAL__');
    expect(input).not.toBeNull();
    expect(input.required).toBe(true);
  });

  it('renderiza selector de catálogo y mantiene opción nula controlada', () => {
    component.opcionesCatalogo = [
      { codigo: 'A', valor: 'Alto' },
      { codigo: 'B', valor: 'Bajo' }
    ];
    const host = render(campo('selector-catalogo', { codigoCatalogo: 'NIVEL' }), 'B');
    const select = host.querySelector('select') as HTMLSelectElement;

    expect(select).not.toBeNull();
    expect(Array.from(select.options).map(o => o.textContent?.trim())).toEqual([
      'Seleccione una opción',
      'Alto',
      'Bajo'
    ]);
    expect(select.value).toBe('B');
  });

  it('emite frecuencia e impacto como enteros 1..5 y conserva la selección numérica', () => {
    const emitSpy = vi.spyOn(component.valorChange, 'emit');
    component.campo = campo('selector-catalogo', {
      clave: 'frecuencia_inherente',
      campoCanonicoId: 10,
      codigoCatalogo: 'MR_FRECUENCIA_1_5'
    });

    component.emitirSeleccion('4');
    expect(emitSpy).toHaveBeenLastCalledWith(4);

    component.emitirSeleccion('6');
    expect(emitSpy).toHaveBeenLastCalledWith(null);

    component.opcionesCatalogo = [{ codigo: '3', valor: '3 - Posible' }];
    const host = render(component.campo, 3);
    const select = host.querySelector('select') as HTMLSelectElement;
    expect(select.value).toBe('3');
    expect((select.options[1] as HTMLOptionElement).selected).toBe(true);
  });

  it('renderiza radio con opciones inline y emite una selección exclusiva', () => {
    const emitSpy = vi.spyOn(component.valorChange, 'emit');
    const host = render(campo('radio', { opciones: ['Sí', 'No'] }));
    const radios = host.querySelectorAll('input[type="radio"]');

    expect(radios.length).toBe(2);
    (radios[1] as HTMLInputElement).dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();

    expect(emitSpy).toHaveBeenCalledWith('No');
  });

  it('renderiza catálogo múltiple y emite string[] al marcar y desmarcar', () => {
    const emitSpy = vi.spyOn(component.valorChange, 'emit');
    component.opcionesCatalogo = [
      { codigo: 'A', valor: 'A' },
      { codigo: 'B', valor: 'B' }
    ];
    const host = render(campo('catalogo-multiple', { codigoCatalogo: 'MULTI' }), ['A']);
    const checks = host.querySelectorAll('input[type="checkbox"]');

    expect(checks.length).toBe(2);
    expect((checks[0] as HTMLInputElement).checked).toBe(true);
    const segundo = checks[1] as HTMLInputElement;
    segundo.checked = true;
    segundo.dispatchEvent(new Event('change', { bubbles: true }));

    expect(emitSpy).toHaveBeenCalledWith(['A', 'B']);
  });

  it('renderiza checkbox simple preservando false como valor válido', () => {
    const host = render(campo('checkbox'), false);
    const checkbox = host.querySelector('input[type="checkbox"]') as HTMLInputElement;
    expect(checkbox).not.toBeNull();
    expect(checkbox.checked).toBe(false);
    expect(component.tieneValorActual).toBe(true);
  });

  it('renderiza fórmula exclusivamente en modo no editable', () => {
    const host = render(campo('formula', { formula: 'probabilidad * impacto', soloLectura: false }), 12);
    expect(host.querySelector('input, textarea, select')).toBeNull();
    expect(host.textContent).toContain('12');
    expect(host.textContent).toContain('probabilidad * impacto');
  });

  it('renderiza campo 32 sin inventar valor cuando no existe evaluación', () => {
    const host = render(campo('controles-vinculados', {
      clave: 'nivel_automatizacion_controles',
      etiqueta: 'Nivel de Automatización de los Controles',
      campoCanonicoId: 32,
      cardinalidad: '1:N',
      persistirRespuesta: false,
      soloLectura: true
    }), null);

    expect(host.textContent).toContain('Se obtiene automáticamente de los controles registrados para cada evaluación');
    expect(host.querySelector('input, textarea, select')).toBeNull();
    expect(host.querySelector('[data-matrix-field="32"][data-matrix-field-mode="repeater"]')).not.toBeNull();
  });

  it('muestra etiquetas visibles de tipo y automatización sin exponer claves no catalogadas', () => {
    component.campo = campo('controles-vinculados', { campoCanonicoId: 32, soloLectura: true });
    expect(component.etiquetaTipoControl('PREVENTIVO')).toBe('Preventivo');
    expect(component.etiquetaTipoControl('DESCONOCIDO')).toBe('Etiqueta no disponible');
    expect(component.etiquetaAutomatizacion('DESCONOCIDO')).toBe('Etiqueta no disponible');
    expect(component.etiquetaAutomatizacion('MANUAL')).toBe('Manual');
  });

  it('no expone la clave de catálogo si el catálogo configurado no entregó su etiqueta', () => {
    const host = render(campo('selector-catalogo', { codigoCatalogo: 'CATALOGO_CONFIGURADO' }), 'CLAVE_TECNICA');
    fixture.componentRef.setInput('modoLectura', true);
    fixture.detectChanges();

    expect(host.textContent).toContain('Etiqueta no disponible');
    expect(host.textContent).not.toContain('CLAVE_TECNICA');
  });

  it('proyecta todos los controles vinculados en orden ascendente y usa el catálogo institucional', () => {
    const controles: ControlRiesgoDto[] = [
      { conId: 9, conEvaluacionId: 41, conTipo: 'CORRECTIVO', conDescripcion: 'C9', conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' },
      { conId: 3, conEvaluacionId: 41, conTipo: 'PREVENTIVO', conDescripcion: 'C3', conAutomatizacion: 'AUTOMATICO', conEstado: 'ACTIVO' }
    ];
    controlesApi.listarControles.mockReturnValue(of(controles));

    fixture.componentRef.setInput('campo', campo('controles-vinculados', {
      clave: 'nivel_automatizacion_controles', campoCanonicoId: 32, cardinalidad: '1:N', soloLectura: true, persistirRespuesta: false
    }));
    fixture.componentRef.setInput('evaluacionId', 41);
    fixture.detectChanges();

    const items = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('li'))
      .map(item => item.textContent?.replace(/\s+/g, '').trim());
    expect(items).toEqual(['IDdecontrol:3·Preventivo·Automatizado', 'IDdecontrol:9·Correctivo·Manual']);
    expect(controlesApi.listarControles).toHaveBeenCalledWith(41);
  });

  it('muestra error institucional y permite reintentar la carga de controles', () => {
    controlesApi.listarControles
      .mockReturnValueOnce(throwError(() => new Error('fallo')))
      .mockReturnValueOnce(of([{ conId: 2, conEvaluacionId: 41, conTipo: 'DETECTIVO', conDescripcion: 'C2', conAutomatizacion: 'SEMIAUTOMATICO', conEstado: 'ACTIVO' }]));

    fixture.componentRef.setInput('campo', campo('controles-vinculados', { campoCanonicoId: 32, soloLectura: true }));
    fixture.componentRef.setInput('evaluacionId', 41);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No se pudieron cargar los controles vinculados.');

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[aria-label="Reintentar carga de controles vinculados"]')?.click();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Semiautomatizado');
  });

  it('descarta la respuesta de una evaluación anterior cuando la navegación cambia', () => {
    const primeraRespuesta = new Subject<ControlRiesgoDto[]>();
    const segundaRespuesta = new Subject<ControlRiesgoDto[]>();
    controlesApi.listarControles
      .mockReturnValueOnce(primeraRespuesta)
      .mockReturnValueOnce(segundaRespuesta);

    fixture.componentRef.setInput('campo', campo('controles-vinculados', { campoCanonicoId: 32, soloLectura: true }));
    fixture.componentRef.setInput('evaluacionId', 41);
    fixture.detectChanges();
    fixture.componentRef.setInput('evaluacionId', 42);
    fixture.detectChanges();

    primeraRespuesta.next([{ conId: 1, conEvaluacionId: 41, conTipo: 'PREVENTIVO', conDescripcion: 'viejo', conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' }]);
    segundaRespuesta.next([{ conId: 2, conEvaluacionId: 42, conTipo: 'CORRECTIVO', conDescripcion: 'vigente', conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' }]);
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.textContent).toContain('ID de control: 2');
    expect(host.textContent).not.toContain('ID de control: 1');
  });

  it('envuelve fórmulas extensas sin mutar el valor técnico', () => {
    for (const longitud of [50, 100, 250, 500]) {
      const formula = 'FÓRMULA_' + 'A'.repeat(longitud);
      const host = render(campo('formula', { formula }), 12);
      const formulaBox = host.querySelector('[aria-readonly="true"]') as HTMLElement;
      const formulaText = host.querySelectorAll('.form-builder-long-content').item(2) as HTMLElement;

      expect(formulaBox).not.toBeNull();
      expect(formulaText.textContent?.trim()).toBe(formula);
      expect(formulaText.textContent?.trim().length).toBeGreaterThanOrEqual(longitud);
      expect(formulaText.classList.contains('form-builder-long-content')).toBe(true);
      expect(formulaText.classList.contains('min-w-0')).toBe(true);
    }
  });

  it('bloquea tipos desconocidos y expone el tipo original sin crear input editable', () => {
    const host = render(campo('desconocido', { tipoOriginal: 'widget-v2', soloLectura: true }), 'histórico');
    expect(host.querySelector('input, textarea, select')).toBeNull();
    expect(host.textContent).toContain('widget-v2');
    expect(host.textContent).toContain('histórico');
  });

  it('muestra un estado controlado cuando selector, radio o catálogo múltiple no tienen opciones', () => {
    let host = render(campo('selector-catalogo'));
    expect(host.textContent).toContain('No hay opciones disponibles');

    host = render(campo('radio'));
    expect(host.textContent).toContain('No hay opciones configuradas');
    expect(host.querySelector('input[type="text"]')).not.toBeNull();

    host = render(campo('catalogo-multiple'));
    expect(host.textContent).toContain('No hay opciones configuradas');
  });

  it('respeta required y aria-required en controles editables', () => {
    const host = render(campo('texto', { obligatorio: true }));
    const input = host.querySelector('input') as HTMLInputElement;
    expect(input.required).toBe(true);
    expect(input.getAttribute('aria-required')).toBe('true');
    expect(host.textContent).toContain('*');
  });

  it('respeta soloLectura sin convertir el control en otro tipo', () => {
    const host = render(campo('texto', { soloLectura: true }), 'dato');
    const input = host.querySelector('input[type="text"]') as HTMLInputElement;
    expect(input.readOnly).toBe(true);
    expect(input.value).toBe('dato');
  });

  it('muestra 0 y false correctamente en modo lectura', () => {
    component.modoLectura = true;
    let host = render(campo('numero'), 0);
    expect(host.textContent).toContain('0');
    expect(host.textContent).not.toContain('> - <');

    host = render(campo('checkbox'), false);
    expect(host.textContent).toContain('No');
  });

  it('presenta el porcentaje canónico desde su escala decimal sin cambiar la respuesta', () => {
    component.modoLectura = true;
    const host = render(campo('numero', { campoCanonicoId: 23, soloLectura: true }), 0.9);

    expect(host.textContent).toContain('90 %');
    expect(component.valor).toBe(0.9);
  });

  it('muestra etiquetas de catálogo en modo lectura sin exponer claves desconocidas', () => {
    component.modoLectura = true;
    component.opcionesCatalogo = [{ codigo: 'A', valor: 'Alto' }];
    let host = render(campo('selector-catalogo'), 'A');
    expect(host.textContent).toContain('Alto');

    host = render(campo('selector-catalogo'), 'Z');
    expect(host.textContent).toContain('Etiqueta no disponible');
    expect(host.textContent).not.toContain('Z');
  });

  it('muestra selección múltiple como etiquetas de catálogo en modo lectura', () => {
    component.modoLectura = true;
    component.opcionesCatalogo = [
      { codigo: 'A', valor: 'Alta' },
      { codigo: 'B', valor: 'Baja' }
    ];
    const host = render(campo('catalogo-multiple'), ['A', 'B']);
    expect(host.textContent).toContain('Alta, Baja');
  });

  it('genera ids estables y saneados para label/control', () => {
    const host = render(campo('texto', { clave: 'campo con / caracteres' }));
    const input = host.querySelector('input') as HTMLInputElement;
    const label = host.querySelector('label') as HTMLLabelElement;

    expect(input.id).toBe('campo-campo-con-caracteres');
    expect(label.htmlFor).toBe(input.id);
  });

  it('muestra el valor proyectado en selector-catalogo operativo de solo lectura (Bloque 6) aunque no coincida con un código de catálogo', () => {
    component.modoLectura = false;
    component.opcionesCatalogo = [
      { codigo: 'ACTIVO', valor: 'Activo' },
      { codigo: 'INACTIVO', valor: 'Inactivo' }
    ];
    const host = render(campo('selector-catalogo', {
      clave: 'estado_control_detectivo',
      campoCanonicoId: 75,
      soloLectura: true,
      persistirRespuesta: false
    }), 'Pendiente de monitoreo');

    const select = host.querySelector('select') as HTMLSelectElement;
    expect(select).toBeTruthy();
    expect(select.disabled).toBe(true);
    expect(Array.from(select.options).some(opt => opt.value === 'Pendiente de monitoreo' && opt.selected)).toBe(true);
  });
});
