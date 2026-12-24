import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpClientTestingModule } from '@angular/common/http/testing';
import { FormsModule } from '@angular/forms';
import { of } from 'rxjs';
import { describe, beforeEach, it, expect, vi } from 'vitest';


import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import {
  EvaluacionRiesgoDto,
  EvaluacionRiesgoResumenDto,
  FamiliaFormularioDto,
  MetodologiaFormulario,
  VersionFormularioDto
} from '../../models/matrices-riesgos.models';
import { MATRIX_FIELDS } from '../../models/matriz-institucional.contract';

const PRUEBA_V1_JSON = JSON.stringify({
  codigoFormulario: 'PRUEBA',
  nombreFormulario: 'Prueba',
  secciones: [
    {
      clave: 'identificacion',
      titulo: 'Identificación del riesgo',
      orden: 1,
      columnasPorFila: 2,
      campos: [
        { clave: 'area_principal', etiqueta: 'Área', tipo: 'texto', obligatorio: true, soloLectura: false },
        { clave: 'dueno_riesgo', etiqueta: 'Responsable o dueño del riesgo', tipo: 'texto', obligatorio: true, soloLectura: false }
      ]
    },
    {
      clave: 'datos_prueba',
      titulo: 'Datos adicionales',
      orden: 2,
      columnasPorFila: 2,
      campos: [
        { clave: 'nombre', etiqueta: 'Nombre', tipo: 'texto', obligatorio: true, soloLectura: false },
        { clave: 'apellido', etiqueta: 'Apellido', tipo: 'numero', obligatorio: true, soloLectura: false },
        { clave: 'fecha', etiqueta: 'Fecha', tipo: 'fecha', obligatorio: true, soloLectura: false },
        { clave: 'ubicacion', etiqueta: 'Ubicación', tipo: 'texto', obligatorio: false, soloLectura: false },
        { clave: 'informacion', etiqueta: 'Información', tipo: 'texto-largo', obligatorio: false, soloLectura: false },
        { clave: 'celular', etiqueta: 'Celular', tipo: 'texto', obligatorio: false, soloLectura: false }
      ]
    }
  ],
  catalogos: []
});

function crearVersion(verId: number, verCodigo: string, verVersion: number, verJson: string, verVigente = true): VersionFormularioDto {
  return {
    verId,
    verFamiliaId: verId,
    verCodigo,
    verVersion,
    verJson,
    verHash: 'hash',
    verEstado: 'PUBLISHED',
    verVigente,
    verFechaInicio: null,
    verFechaFin: null,
    verFechaCreacion: '2026-12-17T10:00:00Z',
    verUsrCreacion: 1
  };
}

function crearSeccionesGenericas(cantidad: number): string {
  return JSON.stringify({
    codigoFormulario: `DIN_${cantidad}`,
    secciones: Array.from({ length: cantidad }, (_, i) => ({
      clave: `sec_${i + 1}`,
      titulo: `Sección dinámica ${i + 1}`,
      orden: i + 1,
      columnasPorFila: 2,
      campos: [
        { clave: `campo_${i + 1}`, etiqueta: `Campo ${i + 1}`, tipo: 'texto', obligatorio: false, soloLectura: false }
      ]
    })),
    catalogos: []
  });
}

describe('MatricesRiesgosComponent — P13 modales dinámicos Crear/Editar y formularios sin cálculos', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let serviceMock: Record<string, ReturnType<typeof vi.fn>>;

  beforeEach(async () => {
    const familiaPrueba: FamiliaFormularioDto = {
      famId: 20,
      famCodigo: 'PRUEBA',
      famNombre: 'Prueba',
      famDescripcion: 'Familia de prueba',
      famActivo: true,
      famArchivada: false,
      famFechaCreacion: '2026-12-17T00:00:00Z',
      totalVersiones: 1,
      tieneVersionVigente: true
    };

    const familiaTres: FamiliaFormularioDto = {
      famId: 30,
      famCodigo: 'DIN_3',
      famNombre: 'Dinámica 3',
      famDescripcion: 'Tres secciones',
      famActivo: true,
      famArchivada: false,
      famFechaCreacion: '2026-12-17T00:00:00Z',
      totalVersiones: 1,
      tieneVersionVigente: true
    };

    serviceMock = {
      listarFamiliasFormulario: vi.fn().mockReturnValue(of([familiaPrueba, familiaTres])),
      listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({
        items: [familiaPrueba, familiaTres], pagina: 1, tamanoPagina: 10, totalRegistros: 2, totalPaginas: 1,
        totales: { totalFamilias: 2, activas: 2, inactivas: 0, archivadas: 0, totalVersiones: 2 }
      })),
      listarRiesgos: vi.fn().mockReturnValue(of([{ rieId: 10, rieCodigo: 'R-010', rieNombre: 'Riesgo Prueba', rieActivo: true }])),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({
        items: [{ rieId: 10, rieCodigo: 'R-010', rieNombre: 'Riesgo Prueba', rieActivo: true }],
        pagina: 1, tamanoPagina: 200, totalRegistros: 1, totalPaginas: 1
      })),
      listarEvaluaciones: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 10, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluacionesConsolidadas: vi.fn().mockReturnValue(of({
        items: [], pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 0, totalRiesgos: 0, totalPaginas: 0,
        opciones: { familias: [], versiones: [], registradores: [], estados: [] }
      })),
      listarVersionesFormulario: vi.fn().mockReturnValue(of([])),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([])),
      obtenerVersionVigenteFormulario: vi.fn().mockImplementation((codigo: string) => {
        if (codigo === 'PRUEBA') return of(crearVersion(201, 'PRUEBA', 1, PRUEBA_V1_JSON));
        if (codigo === 'DIN_3') return of(crearVersion(301, 'DIN_3', 1, crearSeccionesGenericas(3)));
        return of(null);
      }),
      obtenerVersionFormulario: vi.fn().mockImplementation((verId: number) => {
        if (verId === 201) return of(crearVersion(201, 'PRUEBA', 1, PRUEBA_V1_JSON, false));
        return of(null);
      }),
      metodologiaVigente: vi.fn().mockReturnValue(of(null)),
      metodologiaPorVersion: vi.fn().mockImplementation((verId: number) => {
        if (verId === 201) {
          const parsed = JSON.parse(PRUEBA_V1_JSON);
          const met: MetodologiaFormulario = {
            versionFormularioId: 201,
            codigo: 'PRUEBA',
            version: 1,
            secciones: parsed.secciones,
            catalogos: [],
            reglas: []
          };
          return of(met);
        }
        if (verId === 301) {
          const parsed = JSON.parse(crearSeccionesGenericas(3));
          return of({
            versionFormularioId: 301,
            codigo: 'DIN_3',
            version: 1,
            secciones: parsed.secciones,
            catalogos: [],
            reglas: []
          });
        }
        return of(null);
      }),
      guardarBorradorEvaluacion: vi.fn().mockReturnValue(of(777)),
      actualizarBorradorEvaluacion: vi.fn().mockReturnValue(of(void 0)),
      obtenerEvaluacion: vi.fn().mockReturnValue(of({
        evaId: 777,
        evaRiesgoId: 10,
        evaVersionId: 201,
        evaEstado: 'BORRADOR',
        evaDataJson: JSON.stringify({
          area_principal: 'Cumplimiento',
          dueno_riesgo: 'Gerencia',
          nombre: 'Carlos',
          apellido: 123,
          fecha: '2026-12-17',
          ubicacion: 'Tegucigalpa',
          informacion: 'Texto libre',
          celular: '99887766'
        }),
        evaDataCalcJson: '{}',
        evaVri: null,
        evaVrr: null,
        evaFechaEval: '2026-12-17T10:00:00Z',
        evaUsrEval: 1,
        evaVersionRow: 1,
        evaActivo: true
      } as EvaluacionRiesgoDto)),
      obtenerProyeccionDinamicaEvaluacion: vi.fn().mockReturnValue(of(null)),
      previsualizarCalculoEvaluacion: vi.fn().mockReturnValue(of({ listo: true, evaDataCalcJson: '{}', evaVri: null, evaEtp: null, evaVrr: null, obligatoriosPendientes: [] })),
      obtenerFamiliaPredeterminada: vi.fn().mockReturnValue(of({ configurada: false })),
      listarControles: vi.fn().mockReturnValue(of([])),
      obtenerMitigacionBloque4: vi.fn().mockReturnValue(of(null))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent, HttpClientTestingModule, FormsModule],
      providers: [
        { provide: MatricesRiesgosService, useValue: serviceMock },
        { provide: AuthService, useValue: { usuarioActual: () => ({ id: 1, rol: 'ADMINISTRADOR', modulos: [10] }), tieneModulo: () => true, tieneRol: () => true } },
        { provide: InstitutionalConfirmationService, useValue: { confirm: vi.fn().mockResolvedValue(true) } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('ordena el modal Crear como Encabezado -> Pestañas Dinámicas -> Cuerpo -> Acciones y muestra exactamente 2 pestañas para Prueba v1', () => {
    component.modalNuevaEvaluacionAbierto.set(true);
    component.seleccionarFamilia('PRUEBA');
    fixture.detectChanges();

    const modal: HTMLElement = fixture.nativeElement.querySelector('[data-modal="nueva-evaluacion"]');
    expect(modal).not.toBeNull();

    const header = modal.querySelector('.modal-header-institutional')!;
    const nav = modal.querySelector('[data-evaluation-dynamic-tabs="create"]')!;
    const body = modal.querySelector('.modal-body-scrollable')!;
    const footer = modal.querySelector('.modal-footer-institutional')!;
    expect(header).not.toBeNull();
    expect(nav).not.toBeNull();
    expect(body).not.toBeNull();
    expect(footer).not.toBeNull();

    expect(header.compareDocumentPosition(nav) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(nav.compareDocumentPosition(body) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(body.compareDocumentPosition(footer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    const tabs = nav.querySelectorAll('button');
    expect(tabs.length).toBe(2);
    expect(tabs[0].textContent?.trim()).toBe('1. Identificación del riesgo');
    expect(tabs[1].textContent?.trim()).toBe('2. Datos adicionales');

    // Pestaña 1: exactamente 2 campos
    expect(modal.querySelectorAll('app-dynamic-field-renderer').length).toBe(2);
    expect(modal.querySelector('[data-evaluation-field="area_principal"]')).not.toBeNull();
    expect(modal.querySelector('[data-evaluation-field="dueno_riesgo"]')).not.toBeNull();

    // Avanzar a pestaña 2 mediante botón Siguiente
    component.continuarSeccionEvaluacion();
    fixture.detectChanges();
    expect(component.indiceSeccionEvaluacionActual()).toBe(1);
    expect(modal.querySelectorAll('app-dynamic-field-renderer').length).toBe(6);
    expect(modal.querySelector('[data-evaluation-field="apellido"]')).not.toBeNull();
    expect(modal.querySelector('[data-evaluation-field="celular"]')).not.toBeNull();
    expect(component.puedeContinuarPasoEvaluacion()).toBe(false);
    expect(component.puedeVolverPasoEvaluacion()).toBe(true);
  });

  it('genera exactamente 1, 3 y 6 pestañas dinámicas según el número real de secciones', () => {
    component.modalNuevaEvaluacionAbierto.set(true);
    for (const n of [1, 3, 6]) {
      component.versionVigente.set(crearVersion(500 + n, `DIN_${n}`, 1, crearSeccionesGenericas(n)));
      component.metodologia.set(null);
      component.indiceSeccionEvaluacionActual.set(0);
      fixture.detectChanges();

      const tabs = fixture.nativeElement.querySelectorAll('[data-evaluation-dynamic-tabs="create"] button');
      expect(tabs.length).toBe(n);
    }
  });

  it('MR_RH01 v2 presenta únicamente la sección y los 19 campos declarados por su versión', () => {
    const fields = MATRIX_FIELDS.filter(field => field.block === 1).map(field => ({
      clave: field.key ?? `campo_${field.ordinal}`,
      etiqueta: field.label,
      tipo: field.mode === 'COMPUTED' ? 'formula' : 'texto',
      campoCanonicoId: field.ordinal,
      obligatorio: false,
      soloLectura: field.mode === 'COMPUTED'
    }));
    const versionJson = JSON.stringify({
      codigoFormulario: 'MR_RH01',
      secciones: [{ clave: 'recursos_humanos', titulo: 'Recursos humanos', orden: 1, campos: fields }],
      catalogos: []
    });

    component.modalNuevaEvaluacionAbierto.set(true);
    component.familiaSeleccionada.set('MR_RH01');
    component.versionVigente.set(crearVersion(701, 'MR_RH01', 2, versionJson));
    component.indiceSeccionEvaluacionActual.set(0);
    fixture.detectChanges();

    expect(component.seccionesModal()).toHaveLength(1);
    expect(component.seccionesModal()[0].campos).toHaveLength(19);
    expect(component.seccionesModal()[0].clave).toBe('recursos_humanos');
    expect(fixture.nativeElement.querySelectorAll('[data-evaluation-dynamic-tabs="create"] button')).toHaveLength(1);
  });

  it('presenta diez secciones personalizadas sin agregar secciones ajenas al formulario', () => {
    component.modalNuevaEvaluacionAbierto.set(true);
    component.familiaSeleccionada.set('MATRIZ_RIESGOS_LAFT');
    component.versionVigente.set(crearVersion(710, 'MATRIZ_RIESGOS_LAFT', 4, crearSeccionesGenericas(10)));
    component.indiceSeccionEvaluacionActual.set(0);
    fixture.detectChanges();

    expect(component.seccionesModal()).toHaveLength(10);
    expect(fixture.nativeElement.querySelectorAll('[data-evaluation-dynamic-tabs="create"] button')).toHaveLength(10);
  });

  it('presenta seis secciones cuando la versión seleccionada declara esas seis secciones', () => {
    component.modalNuevaEvaluacionAbierto.set(true);
    component.familiaSeleccionada.set('FORM_MATRIZ_LAFT');
    component.versionVigente.set(crearVersion(782, 'FORM_MATRIZ_LAFT', 1, crearSeccionesGenericas(6)));
    fixture.detectChanges();

    expect(component.seccionesModal()).toHaveLength(6);
    expect(component.seccionesModal().reduce((total, section) => total + section.campos.length, 0)).toBe(6);
    expect(fixture.nativeElement.querySelectorAll('[data-evaluation-dynamic-tabs="create"] button')).toHaveLength(6);
  });

  it('al cambiar de familia reinicia pestaña activa y limpia respuestas sin fugas', () => {
    component.modalNuevaEvaluacionAbierto.set(true);
    component.seleccionarFamilia('PRUEBA');
    fixture.detectChanges();
    component.irASeccionEvaluacion(1);
    component.respuestas.set({ nombre: 'Valor de Prueba' });

    component.seleccionarFamilia('DIN_3');
    fixture.detectChanges();

    expect(component.indiceSeccionEvaluacionActual()).toBe(0);
    expect(component.respuestas()['nombre']).toBeUndefined();
    const tabs = fixture.nativeElement.querySelectorAll('[data-evaluation-dynamic-tabs="create"] button');
    expect(tabs.length).toBe(3);
  });

  it('guarda borrador de Prueba v1 sin llamar a la proyección dinámica y reabre Editar con exactamente 2 pestañas históricas', async () => {
    component.modalNuevaEvaluacionAbierto.set(true);
    component.seleccionarFamilia('PRUEBA');
    component.riesgoId.set(10);
    component.respuestas.set({
      area_principal: 'Cumplimiento',
      dueno_riesgo: 'Gerencia',
      nombre: 'Carlos',
      apellido: 123,
      fecha: '2026-12-17',
      ubicacion: 'Tegucigalpa',
      informacion: 'Texto libre',
      celular: '99887766'
    });
    fixture.detectChanges();

    await component.guardarBorradorEvaluacion();
    fixture.detectChanges();

    expect(serviceMock['guardarBorradorEvaluacion']).toHaveBeenCalledTimes(1);
    expect(serviceMock['obtenerProyeccionDinamicaEvaluacion']).not.toHaveBeenCalled();
    expect(component.modalNuevaEvaluacionAbierto()).toBe(false);
    expect(component.modalEditarAbierto()).toBe(true);

    const editTabs = fixture.nativeElement.querySelectorAll('[data-evaluation-dynamic-tabs="edit"] button');
    expect(editTabs.length).toBe(2);
    expect(component.errorEdicionEvaluacion()).toBeNull();

    // Cerrar y reabrir desde Editar con versión histórica V1 (aunque haya otra vigente)
    component.cerrarModalEditar();
    component.versionVigente.set(crearVersion(301, 'DIN_3', 2, crearSeccionesGenericas(3)));
    const resumen: EvaluacionRiesgoResumenDto = {
      evaId: 777,
      evaRiesgoId: 10,
      riesgoCodigo: 'R-010',
      riesgoNombre: 'Riesgo Prueba',
      evaVersionId: 201,
      versionCodigo: 'PRUEBA',
      versionNumero: 1,
      estado: 'BORRADOR',
      evaEstado: 'BORRADOR',
      fechaEval: '2026-12-17T10:00:00Z',
      evaFechaEval: '2026-12-17T10:00:00Z'
    };
    component.editarEvaluacion(resumen);
    fixture.detectChanges();

    const reopenedTabs = fixture.nativeElement.querySelectorAll('[data-evaluation-dynamic-tabs="edit"] button');
    expect(reopenedTabs.length).toBe(2);
    expect(serviceMock['obtenerProyeccionDinamicaEvaluacion']).not.toHaveBeenCalled();
  });
});
