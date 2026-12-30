import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, NavigationEnd, Router, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, Subject, of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { Modulo } from '../../../core/configuration/catalogo.models';
import { AuthService } from '../../../core/auth/auth.service';
import { ConfiguracionService } from '../../../core/configuration/configuracion.service';
import { CatalogoService } from '../../../core/configuration/catalogo.service';
import { GlobalHttpStateService } from '../../../core/services/global-http-state.service';
import { InstitutionalNotificationService } from '../../notification/institutional-notification.service';
import { MainLayoutComponent } from '../main-layout/main-layout.component';
import {
  SidebarMenuNode,
  buildHierarchicalSidebarMenu,
  reconcileExpandedForActiveRoute,
  resolveActiveNodePath,
  toggleExpandedGroup
} from './sidebar-menu.models';
import { SidebarMenuNodeComponent } from './sidebar-menu-node.component';
import { MatricesRiesgosCicloIntegralComponent } from '../../../features/admin/matrices-riesgos/pages/matrices-riesgos-ciclo-integral/matrices-riesgos-ciclo-integral.component';
import { MatricesRiesgosService } from '../../../features/admin/matrices-riesgos/data-access/matrices-riesgos.service';

@Component({ standalone: true, template: '<p>Dummy</p>' })
class DummyRouteComponent {}

const MODULOS_BASE: Modulo[] = [
  { modId: 10, modNombre: 'Matrices de Riesgos', modRuta: '/matrices-riesgos', modIcono: 'shield', modSeccion: 'Riesgos LA/FT' },
  { modId: 4, modNombre: 'Monitoreo de Listas', modRuta: '/monitoreo-listas', modIcono: 'chart-bar', modSeccion: 'Monitoreo y Operación' },
  { modId: 6, modNombre: 'Tipos de Lista', modRuta: '/tipo-listas', modIcono: 'list', modSeccion: 'Listas de Cautela' },
  { modId: 8, modNombre: 'Coincidencias Patrono', modRuta: '/coincidencias-patrono', modIcono: 'list', modSeccion: 'Listas de Cautela' },
  { modId: 2, modNombre: 'Usuarios del Sistema', modRuta: '/usuarios', modIcono: 'users', modSeccion: 'Seguridad y Accesos' },
  { modId: 3, modNombre: 'Configuración', modRuta: '/configuracion', modIcono: 'cog', modSeccion: 'Configuración del Sistema' }
];

describe('Navegación lateral jerárquica multinivel', () => {
  it('construye padres, hijos y nietos (incluyendo Matrices de Riesgos) únicamente desde módulos autorizados', () => {
    const arbol = buildHierarchicalSidebarMenu(MODULOS_BASE);
    expect(arbol.map(n => n.label)).toEqual([
      'Riesgos LA/FT',
      'Monitoreo y Operación',
      'Listas de Cautela',
      'Seguridad y Accesos',
      'Configuración del Sistema'
    ]);

    const riesgos = arbol[0];
    expect(riesgos.children).toHaveLength(1);
    const matrices = riesgos.children![0];
    expect(matrices.label).toBe('Matrices de Riesgos');
    expect(matrices.children?.map(n => n.label)).toEqual([
      'Matriz y evaluaciones',
      'Riesgos',
      'Mitigación',
      'Monitoreo',
      'Configuración de cálculo'
    ]);

    const configCalculo = matrices.children![4];
    expect(configCalculo.children?.map(n => n.label)).toEqual([
      'Fórmulas',
      'Funciones',
      'Parámetros',
      'Reglas de cálculo',
      'Catálogos'
    ]);
  });

  it('soporta niveles adicionales arbitrarios (4+ niveles) y resuelve toda la cadena de antecesores', () => {
    const arbolProfundo: SidebarMenuNode[] = [
      {
        id: 'n0',
        label: 'Padre',
        children: [
          {
            id: 'n1',
            label: 'Hijo',
            children: [
              {
                id: 'n2',
                label: 'Nieto',
                children: [
                  { id: 'n3', label: 'Bisnieto', route: '/profundo/item' }
                ]
              }
            ]
          }
        ]
      }
    ];

    const path = resolveActiveNodePath(arbolProfundo, '/profundo/item');
    expect(path).toEqual(['n0', 'n1', 'n2', 'n3']);
    const expanded = reconcileExpandedForActiveRoute(arbolProfundo, '/profundo/item');
    expect(Array.from(expanded)).toEqual(['n0', 'n1', 'n2']);
  });

  it('abre automáticamente todos los antecesores en URL directa/recarga y cierra grupos independientes', () => {
    const arbol = buildHierarchicalSidebarMenu(MODULOS_BASE);

    const expandedConfig = reconcileExpandedForActiveRoute(arbol, '/matrices-riesgos?vista=configuracion&seccion=catalogos');
    expect(expandedConfig.has('sec-riesgos-laft')).toBe(true);
    expect(expandedConfig.has('mod-10-matrices-riesgos')).toBe(true);
    expect(expandedConfig.has('matrices-riesgos-configuracion')).toBe(true);
    expect(expandedConfig.has('sec-listas-cautela')).toBe(false);
    expect(resolveActiveNodePath(arbol, '/matrices-riesgos?vista=configuracion&seccion=catalogos')).toEqual([
      'sec-riesgos-laft',
      'mod-10-matrices-riesgos',
      'matrices-riesgos-configuracion',
      'matrices-riesgos-configuracion-catalogos'
    ]);

    // /matrices-riesgos?vista=configuracion sin seccion resuelve por defecto a Fórmulas
    expect(resolveActiveNodePath(arbol, '/matrices-riesgos?vista=configuracion').at(-1))
      .toBe('matrices-riesgos-configuracion-formulas');

    // Al ingresar a /matrices-riesgos sin query param, resuelve por defecto a Matriz y evaluaciones
    expect(resolveActiveNodePath(arbol, '/matrices-riesgos').at(-1))
      .toBe('matrices-riesgos-matriz');

    // Al cambiar a otro grupo principal, se cierra Riesgos LA/FT y se abre Seguridad y Accesos
    const expandedUsuarios = reconcileExpandedForActiveRoute(arbol, '/usuarios');
    expect(expandedUsuarios.has('sec-seguridad-accesos')).toBe(true);
    expect(expandedUsuarios.has('sec-riesgos-laft')).toBe(false);
    expect(expandedUsuarios.has('mod-10-matrices-riesgos')).toBe(false);
  });

  it('al expandir otro grupo raíz cierra grupos raíz independientes y al colapsar cierra sus subgrupos', () => {
    const arbol = buildHierarchicalSidebarMenu(MODULOS_BASE);
    let expanded: ReadonlySet<string> = new Set(['sec-riesgos-laft', 'mod-10-matrices-riesgos']);

    expanded = toggleExpandedGroup(expanded, 'sec-listas-cautela', arbol);
    expect(expanded.has('sec-listas-cautela')).toBe(true);
    expect(expanded.has('sec-riesgos-laft')).toBe(false);
    expect(expanded.has('mod-10-matrices-riesgos')).toBe(false);

    // Reabrir Riesgos LA/FT y luego su hijo Matrices de Riesgos
    expanded = toggleExpandedGroup(expanded, 'sec-riesgos-laft', arbol);
    expanded = toggleExpandedGroup(expanded, 'mod-10-matrices-riesgos', arbol);
    expect(expanded.has('sec-riesgos-laft')).toBe(true);
    expect(expanded.has('mod-10-matrices-riesgos')).toBe(true);

    // Colapsar Riesgos LA/FT colapsa también su subgrupo descendiente
    expanded = toggleExpandedGroup(expanded, 'sec-riesgos-laft', arbol);
    expect(expanded.has('sec-riesgos-laft')).toBe(false);
    expect(expanded.has('mod-10-matrices-riesgos')).toBe(false);
  });

  it('renderiza MainLayout con jerarquía desplegable, aria-expanded, separación expandir/navegar y revocación de permisos', async () => {
    const usuario = signal<{ nombre: string; apellido: string; rol: string; modulosIds: number[] } | null>({
      nombre: 'Analista',
      apellido: 'Prueba',
      rol: 'ANALISTA',
      modulosIds: [10, 2, 8]
    });
    const routerEvents$ = new Subject<NavigationEnd>();
    let currentUrl = '/matrices-riesgos?vista=mitigacion';
    const navigateSpy = vi.fn();

    await TestBed.configureTestingModule({
      imports: [MainLayoutComponent],
      providers: [
        provideRouter([
          { path: 'matrices-riesgos', component: DummyRouteComponent },
          { path: 'usuarios', component: DummyRouteComponent },
          { path: 'coincidencias-patrono', component: DummyRouteComponent }
        ]),
        { provide: AuthService, useValue: { usuario, logout: vi.fn() } },
        { provide: ConfiguracionService, useValue: { CargarConfiguracion: vi.fn(() => of(undefined)), configSistema: signal(null), resolverUrlImagen: vi.fn(() => '') } },
        { provide: CatalogoService, useValue: { modulos: vi.fn(() => of(MODULOS_BASE)) } },
        { provide: GlobalHttpStateService, useValue: { ultimoError: signal(null), indicadorVisible: signal(false) } },
        { provide: InstitutionalNotificationService, useValue: { notify: vi.fn(() => Promise.resolve()) } }
      ]
    }).compileComponents();

    const router = TestBed.inject(Router);
    vi.spyOn(router, 'url', 'get').mockImplementation(() => currentUrl);
    vi.spyOn(router, 'events', 'get').mockReturnValue(routerEvents$.asObservable());
    vi.spyOn(router, 'navigate').mockImplementation(navigateSpy);

    const fixture = TestBed.createComponent(MainLayoutComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;

    // 1. Apertura automática y selección visible en URL directa /matrices-riesgos?vista=mitigacion
    const btnRiesgos = el.querySelector<HTMLButtonElement>('[data-menu-group="sec-riesgos-laft"]');
    const btnMatrices = el.querySelector<HTMLButtonElement>('[data-menu-group="mod-10-matrices-riesgos"]');
    const linkMitigacion = el.querySelector<HTMLAnchorElement>('[data-menu-link="matrices-riesgos-mitigacion"]');
    expect(btnRiesgos?.getAttribute('aria-expanded')).toBe('true');
    expect(btnRiesgos?.classList.contains('is-ancestor-active')).toBe(true);
    expect(btnMatrices?.getAttribute('aria-expanded')).toBe('true');
    expect(btnMatrices?.classList.contains('is-ancestor-active')).toBe(true);
    expect(linkMitigacion?.getAttribute('aria-current')).toBe('page');
    expect(linkMitigacion?.classList.contains('is-selected')).toBe(true);

    // 2. Separación de acciones: expandir otro grupo NO dispara navegación
    const btnSeguridad = el.querySelector<HTMLButtonElement>('[data-menu-group="sec-seguridad-accesos"]');
    expect(btnSeguridad?.getAttribute('aria-expanded')).toBe('false');
    btnSeguridad?.click();
    fixture.detectChanges();
    expect(navigateSpy).not.toHaveBeenCalled();
    expect(btnSeguridad?.getAttribute('aria-expanded')).toBe('true');
    expect(btnRiesgos?.getAttribute('aria-expanded')).toBe('false');

    // 3. Navegación hacia otro grupo cierra los grupos independientes anteriores
    currentUrl = '/usuarios';
    routerEvents$.next(new NavigationEnd(1, '/usuarios', '/usuarios'));
    fixture.detectChanges();
    expect(component.activeNodeId()).toBe('mod-2');
    expect(component.expandedGroupIds().has('sec-seguridad-accesos')).toBe(true);
    expect(component.expandedGroupIds().has('sec-riesgos-laft')).toBe(false);

    // 4. Revocación de permisos (módulo 10 revocado, sin depender del nombre del rol)
    usuario.set({ nombre: 'Analista', apellido: 'Prueba', rol: 'ANALISTA', modulosIds: [2] });
    fixture.detectChanges();
    expect(el.querySelector('[data-menu-group="sec-riesgos-laft"]')).toBeNull();
    expect(el.querySelector('[data-menu-group="sec-listas-cautela"]')).toBeNull();
    expect(el.querySelector('[data-menu-link="mod-2"]')).not.toBeNull();

    // 5. En sidebar colapsado de escritorio, pulsar un grupo lo expande y muestra sus hijos
    component.sidebarAbierto.set(false);
    fixture.detectChanges();
    el.querySelector<HTMLButtonElement>('[data-menu-group="sec-seguridad-accesos"]')?.click();
    fixture.detectChanges();
    expect(component.sidebarAbierto()).toBe(true);
    expect(component.expandedGroupIds().has('sec-seguridad-accesos')).toBe(true);

    // 6. Roles Institucionales visible SOLO para ADMINISTRADOR con módulo 2
    expect(el.querySelector('[data-menu-link="mod-2-roles"]')).toBeNull();
    usuario.set({ nombre: 'Admin', apellido: 'IHSS', rol: 'ADMINISTRADOR', modulosIds: [2] });
    fixture.detectChanges();
    expect(el.querySelector('[data-menu-link="mod-2-roles"]')).not.toBeNull();
  });

  it('soporta navegación con teclado ArrowRight / ArrowLeft en SidebarMenuNodeComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [SidebarMenuNodeComponent],
      providers: [provideRouter([])]
    }).compileComponents();

    const fixture = TestBed.createComponent(SidebarMenuNodeComponent);
    const toggleSpy = vi.fn();
    fixture.componentRef.setInput('node', {
      id: 'sec-test',
      label: 'Grupo Teclado',
      icon: 'folder',
      children: [{ id: 'leaf-1', label: 'Opción 1', route: '/op1' }]
    } as SidebarMenuNode);
    fixture.componentRef.setInput('expandedIds', new Set<string>());
    fixture.componentRef.setInput('activeAncestorIds', new Set<string>());
    fixture.componentInstance.toggleGroup.subscribe(toggleSpy);
    fixture.detectChanges();

    const btn = (fixture.nativeElement as HTMLElement).querySelector('button')!;
    btn.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', cancelable: true }));
    expect(toggleSpy).toHaveBeenCalledWith('sec-test');

    toggleSpy.mockClear();
    fixture.componentRef.setInput('expandedIds', new Set<string>(['sec-test']));
    fixture.detectChanges();
    btn.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', cancelable: true }));
    expect(toggleSpy).toHaveBeenCalledWith('sec-test');
  });

  it('sincroniza MatricesRiesgosCicloIntegralComponent con queryParam vista en URL directa y recarga', async () => {
    const queryParamMap$ = new BehaviorSubject(convertToParamMap({ vista: 'configuracion' }));
    const routerNavigate = vi.fn().mockResolvedValue(true);
    const service = {
      listarEvaluaciones: vi.fn().mockReturnValue(of({ items: [], pagina: 1, registrosPorPagina: 200, totalRegistros: 0, totalPaginas: 0 }))
    };

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosCicloIntegralComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: service },
        { provide: InstitutionalNotificationService, useValue: { notify: vi.fn().mockResolvedValue(undefined) } },
        { provide: ActivatedRoute, useValue: { queryParamMap: queryParamMap$.asObservable(), snapshot: { queryParamMap: convertToParamMap({ vista: 'configuracion' }) } } },
        { provide: Router, useValue: { navigate: routerNavigate } }
      ]
    }).overrideComponent(MatricesRiesgosCicloIntegralComponent, {
      set: { template: '<div class="vista">{{ vista() }}</div>' }
    }).compileComponents();

    const fixture = TestBed.createComponent(MatricesRiesgosCicloIntegralComponent);
    fixture.detectChanges();

    expect(fixture.componentInstance.vista()).toBe('configuracion');

    queryParamMap$.next(convertToParamMap({ vista: 'mitigacion' }));
    fixture.detectChanges();
    expect(fixture.componentInstance.vista()).toBe('mitigacion');
    expect(service.listarEvaluaciones).toHaveBeenCalledOnce();
  });
});
