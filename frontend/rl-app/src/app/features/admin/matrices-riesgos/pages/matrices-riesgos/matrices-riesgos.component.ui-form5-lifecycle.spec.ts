import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { EstadoFormulario, VersionFormularioDto } from '../../models/matrices-riesgos.models';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';
import { describe, it, expect, beforeEach, vi } from 'vitest';

describe('MatricesRiesgosComponent — UI-FORM.5 Estados y Ciclo de Edición', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let authServiceMock: { tieneRol: ReturnType<typeof vi.fn> };
  let confirmationMock: { confirm: ReturnType<typeof vi.fn> };
  let calculoConfigMock: { listarFormulas: ReturnType<typeof vi.fn>; reemplazarFormulaUsos: ReturnType<typeof vi.fn> };
  let service: {
    obtenerVersionFormulario: ReturnType<typeof vi.fn>;
    obtenerVersionVigenteFormulario: ReturnType<typeof vi.fn>;
    listarHistorialVersionesFormulario: ReturnType<typeof vi.fn>;
    listarFamiliasFormulario: ReturnType<typeof vi.fn>;
    listarFamiliasFormularioPaginadas: ReturnType<typeof vi.fn>;
    actualizarBorradorFormulario: ReturnType<typeof vi.fn>;
    publicarVersionFormulario: ReturnType<typeof vi.fn>;
    cambiarVigenciaFormulario: ReturnType<typeof vi.fn>;
    clonarVersionFormulario: ReturnType<typeof vi.fn>;
    eliminarVersionFormulario: ReturnType<typeof vi.fn>;
    crearBorradorFormulario: ReturnType<typeof vi.fn>;
    metodologiaVigente: ReturnType<typeof vi.fn>;
    metodologiaPorVersion: ReturnType<typeof vi.fn>;
    obtenerEvaluacion: ReturnType<typeof vi.fn>;
    listarRiesgos: ReturnType<typeof vi.fn>;
    listarRiesgosPaginados: ReturnType<typeof vi.fn>;
    listarEvaluaciones: ReturnType<typeof vi.fn>;
    obtenerConsolidado: ReturnType<typeof vi.fn>;
    obtenerConsolidadoPaginado: ReturnType<typeof vi.fn>;
  };

  const baseVersion: VersionFormularioDto = {
    verId: 200,
    verFamiliaId: 1,
    verCodigo: 'FORM_TEST_CICLO',
    verVersion: 1,
    verJson: JSON.stringify({
      codigoFormulario: 'FORM_TEST_CICLO',
      nombreFormulario: 'Formulario Ciclo Test',
      secciones: [
        {
          clave: 'sec_1',
          titulo: 'Sección 1',
          orden: 1,
          campos: [{ clave: 'c1', etiqueta: 'Campo 1', tipo: 'texto', obligatorio: false, soloLectura: false }]
        }
      ],
      catalogos: []
    }),
    verHash: 'hash_test_200',
    verEstado: 'DRAFT',
    verVigente: false,
    verFechaCreacion: '2026-08-25T10:00:00Z',
    verUsrCreacion: 1
  };

  beforeEach(async () => {
    confirmationMock = { confirm: vi.fn().mockResolvedValue(true) };
    authServiceMock = {
      tieneRol: vi.fn().mockReturnValue(true)
    };
    calculoConfigMock = {
      listarFormulas: vi.fn().mockReturnValue(of([])),
      reemplazarFormulaUsos: vi.fn().mockReturnValue(of({ success: true }))
    };

    service = {
      obtenerVersionFormulario: vi.fn().mockReturnValue(of(baseVersion)),
      obtenerVersionVigenteFormulario: vi.fn().mockReturnValue(of(baseVersion)),
      listarHistorialVersionesFormulario: vi.fn().mockReturnValue(of([baseVersion])),
      listarFamiliasFormulario: vi.fn().mockReturnValue(of([{ famId: 1, famCodigo: 'MATRIZ_LAFT', famNombre: 'Matriz LAFT', famActivo: true, totalVersiones: 1, tieneVersionVigente: false }])),
     listarFamiliasFormularioPaginadas: vi.fn().mockReturnValue(of({ items: [{ famId: 1, famCodigo: 'MATRIZ_LAFT', famNombre: 'Matriz LAFT', famActivo: true, totalVersiones: 1, tieneVersionVigente: false }], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1, totales: { totalFamilias: 1, activas: 1, inactivas: 0, archivadas: 0, totalVersiones: 1 } })),
      actualizarBorradorFormulario: vi.fn().mockReturnValue(of({ success: true })),
      publicarVersionFormulario: vi.fn().mockReturnValue(of({ success: true })),
      cambiarVigenciaFormulario: vi.fn().mockReturnValue(of({ success: true })),
      clonarVersionFormulario: vi.fn().mockReturnValue(of({ verId: 201 })),
      eliminarVersionFormulario: vi.fn().mockReturnValue(of({ success: true })),
      crearBorradorFormulario: vi.fn().mockReturnValue(of(202)),
      metodologiaVigente: vi.fn().mockReturnValue(of(null)),
      metodologiaPorVersion: vi.fn().mockReturnValue(of(null)),
      obtenerEvaluacion: vi.fn().mockReturnValue(of(null)),
      listarRiesgos: vi.fn().mockReturnValue(of([])),
      listarRiesgosPaginados: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 200, totalRegistros: 0, totalPaginas: 0 })),
      listarEvaluaciones: vi.fn().mockReturnValue(of([])),
      obtenerConsolidado: vi.fn().mockReturnValue(of(null)),
      obtenerConsolidadoPaginado: vi.fn().mockReturnValue(of({ items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalRiesgos: 0, totalConEvaluacionOficial: 0, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } }))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: AuthService, useValue: authServiceMock },
        { provide: InstitutionalConfirmationService, useValue: confirmationMock },
        { provide: MatricesRiesgosService, useValue: service },
        { provide: CalculoConfiguracionService, useValue: calculoConfigMock }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  describe('1. Matriz de Estados y Solo Lectura Autoritativo (Admin)', () => {
    const matrizCasos: Array<{ estado: EstadoFormulario; vigente: boolean; soloLecturaEsperado: boolean; descripcion: string }> = [
      { estado: 'DRAFT', vigente: false, soloLecturaEsperado: false, descripcion: 'DRAFT no vigente -> editable' },
      { estado: 'DRAFT', vigente: true, soloLecturaEsperado: true, descripcion: 'DRAFT vigente -> solo lectura' },
      { estado: 'IN_REVIEW', vigente: false, soloLecturaEsperado: true, descripcion: 'IN_REVIEW -> solo lectura' },
      { estado: 'APPROVED', vigente: false, soloLecturaEsperado: true, descripcion: 'APPROVED -> solo lectura' },
      { estado: 'PUBLISHED', vigente: false, soloLecturaEsperado: true, descripcion: 'PUBLISHED no vigente -> solo lectura' },
      { estado: 'PUBLISHED', vigente: true, soloLecturaEsperado: true, descripcion: 'PUBLISHED vigente -> solo lectura' },
      { estado: 'RETIRED', vigente: false, soloLecturaEsperado: true, descripcion: 'RETIRED -> solo lectura' },
      { estado: 'ARCHIVED', vigente: false, soloLecturaEsperado: true, descripcion: 'ARCHIVED -> solo lectura' }
    ];

    matrizCasos.forEach(({ estado, vigente, soloLecturaEsperado, descripcion }) => {
      it(descripcion, () => {
        const versionTest: VersionFormularioDto = {
          ...baseVersion,
          verEstado: estado,
          verVigente: vigente
        };
        service.obtenerVersionFormulario.mockReturnValue(of(versionTest));

        component.abrirDefinicion(versionTest);

        expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(200);
        expect(component.versionEditando()?.verEstado).toBe(estado);
        expect(component.versionEditando()?.verVigente).toBe(vigente);
        expect(component.soloLecturaDefinicion()).toBe(soloLecturaEsperado);
      });
    });
  });

  describe('2. Permisos por módulo y gobernanza de publicación', () => {
    it('usuario no-administrador autorizado puede editar un DRAFT', () => {
      authServiceMock.tieneRol.mockReturnValue(false);
      service.obtenerVersionFormulario.mockReturnValue(of(baseVersion));

      component.abrirDefinicion(baseVersion, false);

      expect(component.esAdministrador()).toBe(false);
      expect(component.soloLecturaDefinicion()).toBe(false);
    });

    it('usuario no-administrador autorizado puede guardar, clonar y retirar vigencia, pero no publicar ni reactivar', async () => {
      authServiceMock.tieneRol.mockReturnValue(false);
      component.versionEditando.set(baseVersion);
      component.soloLecturaDefinicion.set(false);
      component.definicionTecnica = baseVersion.verJson;

      await component.guardarDefinicion();
      expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(
        baseVersion.verId,
        baseVersion.verJson,
        baseVersion.verHash,
        []
      );

      component.publicarVersion(baseVersion);
      expect(service.publicarVersionFormulario).not.toHaveBeenCalled();

      component.clonarVersion(baseVersion);
      expect(service.clonarVersionFormulario).toHaveBeenCalledWith(baseVersion.verId);

      component.cambiarVigenciaVersion(baseVersion, true);
      expect(service.cambiarVigenciaFormulario).not.toHaveBeenCalled();

      component.cambiarVigenciaVersion({ ...baseVersion, verEstado: 'PUBLISHED', verVigente: true }, false);
      await new Promise(resolve => setTimeout(resolve, 0));
      expect(service.cambiarVigenciaFormulario).toHaveBeenCalledWith(baseVersion.verId, false);
    });

    it('retira el panel legacy y conserva el panel principal de familias', () => {
      component.tab.set('plantillas');
      fixture.detectChanges();
      expect(fixture.nativeElement.querySelector('[data-ui-fam="gestor-principal"]')).toBeTruthy();
      expect(fixture.nativeElement.querySelector('[data-ui-fam="versiones-transicion"]')).toBeNull();
      expect(fixture.nativeElement.textContent).not.toContain('Nuevo Formulario de Matriz');
    });
  });

  describe('3. Guardar Borrador (Persistencia y Verificación Semántica)', () => {
    it('guarda definición llamando a actualizarBorradorFormulario, verifica semánticamente y limpia operacionBuilderEnCurso', async () => {
      service.obtenerVersionFormulario.mockReturnValue(of(baseVersion));
      component.abrirDefinicion(baseVersion);

      const jsonModificado = JSON.stringify({
        codigoFormulario: 'FORM_TEST_CICLO',
        nombreFormulario: 'Formulario Ciclo Test Modificado',
        secciones: [],
        catalogos: []
      });
      component.definicionTecnica = jsonModificado;

      service.actualizarBorradorFormulario.mockReturnValue(of({ success: true }));
      service.obtenerVersionFormulario.mockReturnValue(of({
        ...baseVersion,
        verJson: jsonModificado
      }));

      await component.guardarDefinicion();

      expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(200, jsonModificado, 'hash_test_200', []);
      expect(service.publicarVersionFormulario).not.toHaveBeenCalled();
      expect(component.mensajeFormBuilder()).toContain('Definición guardada correctamente');
      expect(component.versionEditando()?.verId).toBe(200);
      expect(component.versionEditando()?.verEstado).toBe('DRAFT');
      expect(component.soloLecturaDefinicion()).toBe(false);
      expect(component.guardando()).toBe(false);
      expect(component.operacionBuilderEnCurso()).toBeNull();
    });

    it('bloquea cierre del builder si falla la verificación semántica post-save y resetea operacionBuilderEnCurso', async () => {
      service.obtenerVersionFormulario.mockReturnValue(of(baseVersion));
      component.abrirDefinicion(baseVersion);

      const jsonModificado = JSON.stringify({
        codigoFormulario: 'FORM_TEST_CICLO',
        secciones: [{ clave: 's1', titulo: 'Sección 1', orden: 1, campos: [] }]
      });
      component.definicionTecnica = jsonModificado;

      service.actualizarBorradorFormulario.mockReturnValue(of({ success: true }));
      service.obtenerVersionFormulario.mockReturnValue(of({
        ...baseVersion,
        verJson: JSON.stringify({ codigoFormulario: 'OTRO', secciones: [] })
      }));

      await component.guardarDefinicion();

      expect(component.versionEditando()).not.toBeNull();
      expect(component.errorFormBuilder()).toContain('no coincide semánticamente');
      expect(component.guardando()).toBe(false);
      expect(component.operacionBuilderEnCurso()).toBeNull();
    });
  });

    it('conserva el borrador abierto y no publica si falla la sincronizacion de formulas', async () => {
      component.abrirDefinicion(baseVersion);
      const jsonModificado = JSON.stringify({ ...JSON.parse(baseVersion.verJson), nombreFormulario: 'Sync failure' });
      component.definicionTecnica = jsonModificado;
      calculoConfigMock.reemplazarFormulaUsos.mockReturnValue(throwError(() => ({ status: 500, error: { detail: 'sync failed' } })));
      service.obtenerVersionFormulario.mockReturnValue(of({ ...baseVersion, verJson: jsonModificado }));

      await component.guardarDefinicion();

      expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(200, jsonModificado, 'hash_test_200', []);
      expect(component.versionEditando()?.verId).toBe(200);
      expect(component.guardando()).toBe(false);
      expect(component.operacionBuilderEnCurso()).toBeNull();
      expect(service.publicarVersionFormulario).not.toHaveBeenCalled();
      expect(component.errorFormBuilder()).toContain('usos de fórmula');
      expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(baseVersion.verId);
      expect(component.versionEditando()?.verJson).toBe(jsonModificado);
    });

  describe('4. Publicación y Reconciliación Autoritativa', () => {
    it('publica versión y refresca el builder a modo solo lectura si la versión estaba abierta', async () => {
      service.obtenerVersionFormulario.mockReturnValue(of(baseVersion));
      component.abrirDefinicion(baseVersion);
      expect(component.soloLecturaDefinicion()).toBe(false);

      const versionPublicada: VersionFormularioDto = {
        ...baseVersion,
        verEstado: 'PUBLISHED',
        verVigente: true
      };

      service.publicarVersionFormulario.mockReturnValue(of({ success: true }));
      service.obtenerVersionFormulario.mockReturnValue(of(versionPublicada));

      component.publicarVersion(baseVersion);

      await new Promise(resolve => setTimeout(resolve, 50));

      expect(service.publicarVersionFormulario).toHaveBeenCalledWith(200);
      expect(service.obtenerVersionFormulario).toHaveBeenCalledWith(200);
      expect(component.versionEditando()?.verEstado).toBe('PUBLISHED');
      expect(component.versionEditando()?.verVigente).toBe(true);
      expect(component.soloLecturaDefinicion()).toBe(true);
      expect(component.guardando()).toBe(false);
      expect(component.operacionBuilderEnCurso()).toBeNull();
    });

    it('si el usuario cancela el diálogo de publicación, operacionBuilderEnCurso sigue en null y no hay requests', async () => {
      confirmationMock.confirm.mockResolvedValueOnce(false);

      component.publicarVersion(baseVersion);
      await new Promise(resolve => setTimeout(resolve, 50));

      expect(service.publicarVersionFormulario).not.toHaveBeenCalled();
      expect(component.guardando()).toBe(false);
      expect(component.operacionBuilderEnCurso()).toBeNull();
    });

    it('maneja error de publicación mostrando el mensaje del backend y limpiando operacion', async () => {
      service.publicarVersionFormulario.mockReturnValue(throwError(() => ({
        status: 400,
        error: { mensaje: 'La versión no cumple con los requisitos para publicación.' }
      })));

      component.publicarVersion(baseVersion);
      await new Promise(resolve => setTimeout(resolve, 50));

      expect(component.error()).toContain('La versión no cumple con los requisitos');
      expect(component.guardando()).toBe(false);
      expect(component.operacionBuilderEnCurso()).toBeNull();
    });

    it('aplica fail-safe y cierra versión abierta si el re-fetch post-publicación falla', async () => {
      service.obtenerVersionFormulario.mockReturnValue(of(baseVersion));
      component.abrirDefinicion(baseVersion);

      service.publicarVersionFormulario.mockReturnValue(of({ success: true }));
      service.obtenerVersionFormulario.mockReturnValue(throwError(() => ({
        status: 500,
        error: { mensaje: 'Error al recuperar versión fresca' }
      })));

      component.publicarVersion(baseVersion);
      await new Promise(resolve => setTimeout(resolve, 50));

      expect(component.versionEditando()).toBeNull();
      expect(component.errorFormBuilder()).toContain('Error al recuperar versión fresca');
      expect(component.guardando()).toBe(false);
      expect(component.operacionBuilderEnCurso()).toBeNull();
    });
  });

  describe('builder publication contract', () => {
    it('saves and verifies the visible definition before publishing', async () => {
      const jsonActual = JSON.stringify({ ...JSON.parse(baseVersion.verJson), nombreFormulario: 'Updated form' });
      const persistida = { ...baseVersion, verJson: jsonActual };
      const publicada = { ...persistida, verEstado: 'PUBLISHED' as const, verVigente: true };
      service.obtenerVersionFormulario.mockReturnValueOnce(of(persistida)).mockReturnValueOnce(of(publicada));

      component.versionEditando.set(baseVersion);
      component.soloLecturaDefinicion.set(false);
      component.publicarVersionDesdeBuilder(baseVersion, jsonActual);
      await new Promise(resolve => setTimeout(resolve, 50));

      expect(service.actualizarBorradorFormulario).toHaveBeenCalledWith(200, jsonActual, 'hash_test_200');
      expect(service.publicarVersionFormulario).toHaveBeenCalledWith(200);
      expect(component.versionEditando()?.verEstado).toBe('PUBLISHED');
      expect(component.versionEditando()?.verVigente).toBe(true);
      expect(component.mensajeFormBuilder()).toContain('Versión publicada correctamente');
    });

    it('shows a publication rejection inside the builder and preserves its context', async () => {
      service.publicarVersionFormulario.mockReturnValue(throwError(() => ({
        status: 409,
        error: { mensaje: 'Version is no longer available for publication.' }
      })));
      component.versionEditando.set(baseVersion);
      component.soloLecturaDefinicion.set(false);

      component.publicarVersionDesdeBuilder(baseVersion, baseVersion.verJson);
      await new Promise(resolve => setTimeout(resolve, 50));

      expect(component.errorFormBuilder()).toContain('Version is no longer available');
      expect(component.versionEditando()).not.toBeNull();
      expect(component.guardando()).toBe(false);
    });
  });
});
