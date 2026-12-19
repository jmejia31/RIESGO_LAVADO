import { describe, expect, it } from 'vitest';
// @ts-ignore: Vitest ejecuta este archivo en Node.js.
import { readdirSync, readFileSync, statSync } from 'node:fs';
// @ts-ignore: Vitest ejecuta este archivo en Node.js.
import { join, relative } from 'node:path';
// @ts-ignore: Vitest ejecuta este archivo en Node.js.
import { cwd } from 'node:process';

type ButtonBlock = { attrs: string; body: string; offset: number };

function collectFiles(root: string, extension: string): string[] {
  const files: string[] = [];
  for (const entry of readdirSync(root)) {
    const path = join(root, entry);
    if (statSync(path).isDirectory()) files.push(...collectFiles(path, extension));
    else if (path.endsWith(extension)) files.push(path);
  }
  return files;
}

function extractButtons(source: string): ButtonBlock[] {
  const result: ButtonBlock[] = [];
  let cursor = 0;
  while (true) {
    const start = source.indexOf('<button', cursor);
    if (start < 0) break;
    let endTag = start + '<button'.length;
    let quote: string | undefined;
    while (endTag < source.length) {
      const char = source[endTag];
      if (quote) {
        if (char === quote) quote = undefined;
      } else if (char === '"' || char === "'") {
        quote = char;
      } else if (char === '>') {
        break;
      }
      endTag++;
    }
    const end = source.indexOf('</button>', endTag);
    if (end < 0) break;
    result.push({
      attrs: source.slice(start, endTag + 1),
      body: source.slice(endTag + 1, end),
      offset: start
    });
    cursor = end + '</button>'.length;
  }
  return result;
}

function visibleButtonText(body: string): string {
  return body
    .replace(/<!--[\s\S]*?-->/g, ' ')
    .replace(/<app-action-icon\b[\s\S]*?<\/app-action-icon>/gi, ' ')
    .replace(/<svg\b[\s\S]*?<\/svg>/gi, ' ')
    .replace(/<[^>]+>/g, ' ')
    .replace(/\{\{[\s\S]*?\}\}/g, ' ')
    .replace(/@(?:if|else|for|empty)\b[^{}]*/g, ' ')
    .replace(/[{}]/g, ' ')
    .replace(/&nbsp;/gi, ' ')
    .replace(/\s+/g, ' ')
    .trim();
}

function isNonActionControl(attrs: string, source: string, offset: number): boolean {
  const nearbyMarkup = source.slice(Math.max(0, offset - 500), offset);
  return /role\s*=\s*["'](?:tab|combobox|option)["']|data-ui-bounded-select|data-ui-action-menu-trigger|data-ui-control\s*=\s*["'](?:navigation|selection)["']|\[?routerLink|inspector-group-toggle|palette-group__heading|id\s*=\s*["']tab-|catalog-record|seleccionar(?:Tab|Vista|Formula|Funcion|Parametro|Catalogo|Familia)\s*\(|cambiarTipo\s*\(|paginaActual\.set\s*\(/i.test(attrs) || /<nav\b/i.test(nearbyMarkup);
}

function isAction(attrs: string): boolean {
  return /\(click\)|\(ngSubmit\)|type\s*=\s*["']submit["']/i.test(attrs);
}

type SemanticAction = 'edit' | 'view' | 'delete' | 'create' | 'versions' | 'save' | 'close' | 'exit' | 'cancel' | 'refresh' | 'retry' | 'clear-filters' | 'filter' | 'export-excel' | 'export-pdf' | 'upload' | 'download' | 'print' | 'sync' | 'logout' | 'duplicate' | 'copy' | 'move-up' | 'move-down' | 'next' | 'previous' | 'activate' | 'deactivate' | 'approve' | 'reject' | 'publish' | 'configure' | 'reset-password' | 'unlock' | 'login' | 'search' | 'sort' | 'follow-up' | 'history' | 'preview' | 'validate' | 'mark-positive' | 'mark-false-positive' | 'menu' | 'expand' | 'collapse' | 'back';

const SEMANTIC_ACTION_RULES: Array<{ action: SemanticAction; pattern: RegExp }> = [
  { action: 'logout', pattern: /^(?:cerrar sesión|salir del sistema|log ?out)\b/i },
  { action: 'reset-password', pattern: /^(?:restablecer|reiniciar) contraseña\b/i },
  { action: 'unlock', pattern: /^(?:recuperar contraseña|desbloquear)\b/i },
  { action: 'login', pattern: /^(?:iniciar sesión|acceder al sistema|log ?in)\b/i },
  { action: 'menu', pattern: /^(?:expandir|contraer) navegación principal\b/i },
  { action: 'collapse', pattern: /^(?:contraer|colapsar)\b/i },
  { action: 'expand', pattern: /^(?:expandir|abrir)\b/i },
  { action: 'back', pattern: /^(?:regresar|volver|ir al bloque anterior|back)\b/i },
  { action: 'close', pattern: /^(?:cerrar|close)\b/i },
  { action: 'cancel', pattern: /^(?:cancelar|cancel|descartar cambios)\b/i },
  { action: 'retry', pattern: /^(?:reintentar|retry)\b/i },
  { action: 'follow-up', pattern: /^(?:registrar seguimiento|seguimiento de evaluación|actualizar seguimiento|follow-up)\b/i },
  { action: 'refresh', pattern: /^(?:recargar|refrescar|actualizar matriz consolidada|refresh)\b/i },
  { action: 'sync', pattern: /^(?:sincronizar|sync)\b/i },
  { action: 'clear-filters', pattern: /^(?:limpiar(?: filtros)?|restablecer filtros|mostrar todos|show all|clear filters?)\b/i },
  { action: 'filter', pattern: /^(?:filtrar|filter|mostrar documentos eliminados)\b/i },
  { action: 'move-up', pattern: /^(?:subir orden|mover (?:el |la )?.+ arriba|move up)\b/i },
  { action: 'move-down', pattern: /^(?:bajar orden|mover (?:el |la )?.+ abajo|move down)\b/i },
  { action: 'next', pattern: /^(?:cargar más|ver más|continuar al siguiente bloque|siguiente(?: página)?|.+ siguiente|next)\b/i },
  { action: 'previous', pattern: /^(?:página anterior|ir a la coincidencia anterior|anterior|.+ anterior|previous)\b/i },
  { action: 'duplicate', pattern: /^(?:duplicar|clonar|duplicate|clone)\b/i },
  { action: 'copy', pattern: /^(?:copiar|copy)\b/i },
  { action: 'activate', pattern: /^(?:activar|habilitar|restaurar|confirmar restauración|restore)\b/i },
  { action: 'deactivate', pattern: /^(?:desactivar|inactivar|deshabilitar|retirar|archivar|confirmar archivado|archive)\b/i },
  { action: 'approve', pattern: /^(?:aprobar|approve)\b/i },
  { action: 'publish', pattern: /^(?:revisar y publicar|publicar|validar y publicar|publish)\b/i },
  { action: 'reject', pattern: /^(?:rechazar|devolver|descartar|reject)\b/i },
  { action: 'configure', pattern: /^(?:configurar|administrar|gestionar|establecer como familia predeterminada|confirmar familia predeterminada|usar fórmula institucional|manage|configurar catálogo)\b/i },
  { action: 'history', pattern: /^(?:historial|ver historial|history)\b/i },
  { action: 'mark-false-positive', pattern: /^(?:marcar como falso positivo|mark false positive)\b/i },
  { action: 'mark-positive', pattern: /^(?:marcar como positivo|mark positive)\b/i },
  { action: 'export-excel', pattern: /^(?:exportar|descargar)\b.*\b(?:excel|xlsx)\b|^descargar coincidencias\b/i },
  { action: 'export-pdf', pattern: /^(?:generar|exportar|descargar) (?:el |un )?(?:reporte )?pdf\b/i },
  { action: 'upload', pattern: /^(?:subir|cargar|importar) (?:el |la |los |las )?(?:archivo|archivos|lista|listas|documento|documentos|evidencia|evidencias)\b|^upload\b/i },
  { action: 'download', pattern: /^(?:descargar|download)\b/i },
  { action: 'print', pattern: /^(?:imprimir|print)\b/i },
  { action: 'search', pattern: /^(?:buscar|search)\b/i },
  { action: 'sort', pattern: /^(?:ordenar|sort)\b/i },
  { action: 'preview', pattern: /^(?:previsualizar|vista previa|preview)\b/i },
  { action: 'validate', pattern: /^(?:enviar catálogo a revisión|validar|verificar|validate)\b/i },
  { action: 'edit', pattern: /^(?:modo expresión manual|editar|modificar|edit)\b/i },
  { action: 'versions', pattern: /^(?:ver versiones|nueva versión|crear nueva versión|new version)\b/i },
  { action: 'view', pattern: /^(?:ver|consultar|visualizar|mostrar|view)\b/i },
  { action: 'delete', pattern: /^(?:eliminar|borrar|remover|desvincular|quitar|delete)\b/i },
  { action: 'create', pattern: /^(?:crear|nuevo|nueva|agregar|añadir|incorporar|registrar(?! seguimiento)|add|new)\b/i },
  { action: 'save', pattern: /^(?:guardar|aplicar cambios|aplicar transición de estado|actualizar(?! matriz consolidada\b)|save)\b/i }
];

const DECLARED_ICON_ALIASES: readonly (readonly SemanticAction[])[] = [
  ['approve', 'confirm', 'validate'],
  ['back', 'previous'],
  ['download', 'export-excel'],
  ['exit', 'logout'],
  ['follow-up', 'history'],
  ['play', 'resume'],
  ['preview', 'show-password', 'view'],
  ['refresh', 'retry']
];

function iconAliasMatches(expected: SemanticAction, actual: SemanticAction): boolean {
  if (expected === actual) return true;
  return DECLARED_ICON_ALIASES.some(group => group.includes(expected) && group.includes(actual));
}

function accessibleActionText(attrs: string): string[] {
  const values = [...attrs.matchAll(/(?:\[attr\.)?(?:title|aria-label)\]?\s*=\s*(["'])([\s\S]*?)\1/gi)].flatMap(match => {
    const value = match[2].trim();
    const literals = [...value.matchAll(/['"]([^'"]+)['"]/g)].map(literal => literal[1].trim());
    return [value, ...literals];
  });
  return [...new Set(values.filter(Boolean))];
}

function expectedSemanticActions(attrs: string, footerAction = false, actionBody = ''): SemanticAction[] {
  const expected = new Set<SemanticAction>();
  for (const text of accessibleActionText(attrs)) {
    const normalized = text.replace(/\s+/g, ' ').trim();
    if (/^mostrar u ocultar contrase/i.test(normalized)) continue;
    const rule = SEMANTIC_ACTION_RULES.find(candidate => candidate.pattern.test(normalized));
    if (rule) expected.add(footerAction && rule.action === 'close' ? 'exit' : rule.action);
  }
  if (expected.size === 0) {
    const bodyText = visibleButtonText(actionBody).replace(/\s+/g, ' ').trim();
    const bodyRule = SEMANTIC_ACTION_RULES.find(candidate => candidate.pattern.test(bodyText));
    if (bodyRule) expected.add(footerAction && bodyRule.action === 'close' ? 'exit' : bodyRule.action);
  }
  if (/\baria-expanded\b/i.test(attrs) && /['"]collapse['"][\s\S]*['"]expand['"]/.test(actionBody)) {
    expected.delete('close');
    expected.delete('view');
    expected.add('collapse');
    expected.add('expand');
  }
  const dynamicLabels = `${attrs} ${actionBody}`;
  if (/obtenerTextoAccionSeguimiento|seguimiento de evaluación/i.test(dynamicLabels)) expected.add('follow-up');
  if (/etiquetaRegresar/i.test(dynamicLabels)) expected.add('back');
  if (/etiquetaGuardarRiesgo|labelGuardar/i.test(dynamicLabels)) expected.add('save');
  if (/labelPublicar/i.test(dynamicLabels)) expected.add('publish');
  if (/\bariaLabel\b|ordenarConsolidado/i.test(dynamicLabels)) expected.add('sort');
  if (/etiquetaAccionEstado|iconoAccionEstado/i.test(dynamicLabels)) {
    expected.add('approve');
    expected.add('back');
    expected.add('validate');
    expected.add('confirm');
  }
  if (/mostrarPw\(\)|mostrar u ocultar contraseña/i.test(dynamicLabels)) {
    expected.add('show-password');
    expected.add('hide-password');
  }
  if (/data-ui-action\s*=\s*["']save-[^"']+["']|guardarEfectividad\(\)/i.test(attrs)) {
    expected.delete('create');
    expected.add('save');
  }
  return [...expected];
}

function isModalFooterButton(source: string, offset: number): boolean {
  const before = source.slice(0, offset);
  const dialogStart = Math.max(before.lastIndexOf('<dialog'), before.lastIndexOf('role="dialog"'), before.lastIndexOf("role='dialog'"));
  const currentShell = before.slice(dialogStart >= 0 ? dialogStart : 0);
  return /\bclass\s*=\s*["'][^"']*\bmodal-footer-institutional\b|\bdata-modal-shell-region\s*=\s*["']footer["']/i.test(currentShell);
}

function lineAt(source: string, offset: number): number {
  return source.slice(0, offset).split('\n').length;
}

function productionSources(appRoot: string): Array<{ path: string; source: string }> {
  const sources = collectFiles(appRoot, '.html').map(path => ({ path, source: readFileSync(path, 'utf8') }));
  for (const path of collectFiles(appRoot, '.ts').filter(path => !path.endsWith('.spec.ts'))) {
    const source = readFileSync(path, 'utf8');
    const inlineTemplate = /\btemplate\s*:\s*`([\s\S]*?)`/g;
    let match: RegExpExecArray | null;
    while ((match = inlineTemplate.exec(source))) {
      sources.push({ path: `${path}#inline-template`, source: match[1] });
    }
  }
  return sources;
}

function canonicalActionNames(appRoot: string): Set<string> {
  const registryPath = join(appRoot, 'shared', 'components', 'action-icon', 'action-icon.component.ts');
  const registry = readFileSync(registryPath, 'utf8');
  const start = registry.indexOf('export const ACTION_ICON_PATHS');
  const end = registry.indexOf('\n};', start);
  const body = registry.slice(start, end < 0 ? registry.length : end);
  return new Set([...body.matchAll(/^\s*(?:'([^']+)'|([a-z-]+)):\s*\[/gm)].map(match => match[1] ?? match[2]));
}

function declaredActionIcons(body: string): string[] {
  const tags = [...body.matchAll(/<app-action-icon\b[^>]*>/gi)].map(match => match[0]);
  const icons = tags.flatMap(tag => {
    const binding = tag.match(/\[action\]\s*=\s*(["'])([\s\S]*?)\1/i);
    if (binding) return [...binding[2].matchAll(/['"]([a-z-]+)['"]/g)].map(match => match[1]);
    const input = tag.match(/\baction\s*=\s*["']([^"']+)["']/i);
    return input ? [input[1]] : [];
  });
  if (/iconoAccionEstado\s*\(/.test(body)) return ['approve', 'back', 'validate', 'confirm'];
  return icons;
}

describe('regla global de acciones con icono', () => {
  it('mantiene iconos canónicos y nombres accesibles para acciones icon-only del footer', () => {
    const workingDirectory = cwd();
    const appRoot = join(workingDirectory, 'src', 'app');
    const canonicalActions = canonicalActionNames(appRoot);
    const violations: string[] = [];

    for (const { path, source } of productionSources(appRoot)) {
      for (const button of extractButtons(source)) {
        if (path.includes('institutional-file-upload.component.html') && button.body.includes('Arrastra archivos aquí o haz clic')) continue;
        if (!isAction(button.attrs) || isNonActionControl(button.attrs, source, button.offset)) continue;
        const text = visibleButtonText(button.body);
        const hasAriaLabel = /aria-label|attr\.aria-label/i.test(button.attrs);
        const hasTooltip = /\btitle\s*=|\[title\]|attr\.title/i.test(button.attrs);
        const actionIconCount = (button.body.match(/<app-action-icon\b/gi) ?? []).length;
        const actionIcons = declaredActionIcons(button.body);
        const hasIcon = /<app-action-icon\b/i.test(button.body);
        const location = `${relative(workingDirectory, path)}:${lineAt(source, button.offset)}`;
        if (!hasAriaLabel) violations.push(`${location}: missing aria-label`);
        if (!hasTooltip) violations.push(`${location}: missing title/tooltip`);
        if (!hasIcon) violations.push(`${location}: missing semantic icon`);
        if (actionIconCount !== 1) violations.push(`${location}: expected exactly one canonical action icon`);
        const label = button.attrs.match(/(?:aria-label|attr\.aria-label)\s*=\s*(["'])([\s\S]*?)\1/i)?.[2] ?? '';
        const isModalFooterAction = isModalFooterButton(source, button.offset);
        const usesModalActionPrimitive = /\bmodal-action-icon\b/i.test(button.attrs);
        if (isModalFooterAction && usesModalActionPrimitive && text) {
          violations.push(`${location}: modal footer icon action contains visible text`);
        }
        for (const action of actionIcons) {
          if (!canonicalActions.has(action)) violations.push(`${location}: action "${action}" is not registered in the canonical icon catalog`);
        }
        if (/<svg\b/i.test(button.body)) violations.push(`${location}: local SVG action icon bypasses the canonical catalog`);
      }
    }

    expect(violations).toEqual([]);
  }, 15_000);

  it('alinea el icono canónico con la operación descrita por cada acción', () => {
    const workingDirectory = cwd();
    const appRoot = join(workingDirectory, 'src', 'app');
    const violations: string[] = [];

    for (const { path, source } of productionSources(appRoot)) {
      for (const button of extractButtons(source)) {
        if (!isAction(button.attrs) || isNonActionControl(button.attrs, source, button.offset)) continue;
        const isModalFooterAction = isModalFooterButton(source, button.offset);
        const expected = expectedSemanticActions(button.attrs, isModalFooterAction, button.body);
        if (expected.length === 0) {
          violations.push(`${relative(workingDirectory, path)}:${lineAt(source, button.offset)}: action is not mapped to an institutional semantic standard`);
          continue;
        }
        const actions = declaredActionIcons(button.body);
        const location = `${relative(workingDirectory, path)}:${lineAt(source, button.offset)}`;
        const expectedSet = new Set(expected);
        const actionSet = new Set(actions as SemanticAction[]);
        const missingExpected = [...expectedSet].some(action => ![...actionSet].some(actual => iconAliasMatches(action, actual)));
        const unexpectedActual = [...actionSet].some(actual => ![...expectedSet].some(action => iconAliasMatches(action, actual)));
        if (actions.length !== expected.length || missingExpected || unexpectedActual) {
          violations.push(`${location}: expected actions="${expected.join(',')}" for ${accessibleActionText(button.attrs).join(' / ')}, found actions="${actions.join(',')}"`);
        }
      }
    }

    expect(violations).toEqual([]);
  });

  it('distingue alta y nueva versión sin aceptar el icono de alta para versiones', () => {
    expect(expectedSemanticActions('aria-label="Nueva fórmula" title="Nueva fórmula"')).toEqual(['create']);
    expect(expectedSemanticActions('aria-label="Nueva versión de fórmula" title="Nueva versión"')).toEqual(['versions']);
    expect(expectedSemanticActions('aria-label="Actualizar control" title="Actualizar control"')).toEqual(['save']);
    expect(expectedSemanticActions('aria-label="Actualizar plan" title="Actualizar plan"')).toEqual(['save']);
    expect(expectedSemanticActions('aria-label="Actualizar actividad" title="Actualizar actividad"')).toEqual(['save']);
    expect(expectedSemanticActions('aria-label="Actualizar matriz consolidada" title="Actualizar matriz consolidada"')).toEqual(['refresh']);
    expect(expectedSemanticActions('[attr.aria-expanded]="abierto" [attr.aria-label]="abierto ? \'Cerrar inspector\' : \'Abrir inspector\'"', false, '<app-action-icon [action]="abierto ? \'collapse\' : \'expand\'"></app-action-icon>')).toEqual(['collapse', 'expand']);
    expect(expectedSemanticActions('aria-label="Actualizar seguimiento" title="Actualizar seguimiento"')).toEqual(['follow-up']);
    expect(expectedSemanticActions('aria-label="Registrar efectividad" title="Registrar efectividad" (click)="guardarEfectividad()"')).toEqual(['save']);
    expect(expectedSemanticActions('aria-label="Crear nueva versión de catálogo" title="Nueva versión"')).toEqual(['versions']);
    expect(expectedSemanticActions('aria-label="Agregar elemento al catálogo" title="Agregar elemento"')).toEqual(['create']);
    expect(expectedSemanticActions('aria-label="Nueva versión de parámetro" title="Nueva versión"')).not.toContain('create');
    expect(accessibleActionText('[attr.aria-label]="estado ? \'Activar función\' : \'Desactivar función\'"')).toEqual([
      'estado ? \'Activar función\' : \'Desactivar función\'',
      'Activar función',
      'Desactivar función'
    ]);
    expect(declaredActionIcons('<app-action-icon [action]="estado ? \'activate\' : \'deactivate\'"></app-action-icon>')).toEqual(['activate', 'deactivate']);
    expect(expectedSemanticActions('aria-label="etiquetaAccionEstado(estado)"', false, '<app-action-icon [action]="iconoAccionEstado(estado)"></app-action-icon>')).toEqual(['approve', 'back', 'validate', 'confirm']);
    expect(expectedSemanticActions('aria-label="Mostrar u ocultar contraseña"', false, '<app-action-icon [action]="mostrarPw() ? \'hide-password\' : \'show-password\'"></app-action-icon>')).toEqual(['show-password', 'hide-password']);
  });

  it('mantiene iconos institucionales en navegación, salida y desplegables del constructor', () => {
    const appRoot = join(cwd(), 'src', 'app');
    const toolbar = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'components', 'form-builder', 'toolbar', 'form-builder-toolbar.component.html'), 'utf8');
    const inspector = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'components', 'form-builder', 'inspector', 'form-builder-inspector.component.html'), 'utf8');
    const palette = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'components', 'form-builder', 'palette', 'form-builder-palette.component.html'), 'utf8');
    const configuration = readFileSync(join(appRoot, 'features', 'admin', 'configuracion', 'pages', 'configuracion', 'configuracion.component.html'), 'utf8');
    const shell = readFileSync(join(appRoot, 'shared', 'layout', 'main-layout', 'main-layout.component.html'), 'utf8');
    const builder = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'components', 'form-builder', 'form-builder.component.html'), 'utf8');
    const employerMatch = readFileSync(join(appRoot, 'features', 'admin', 'listas', 'pages', 'coincidencias-patrono', 'coincidencias-patrono.component.ts'), 'utf8');
    const employeeMatch = readFileSync(join(appRoot, 'features', 'admin', 'listas', 'pages', 'coincidencias-empleado', 'coincidencias-empleado.component.ts'), 'utf8');

    expect(toolbar).not.toMatch(/[▦▱✎▣]/);
    expect(toolbar).toContain('<app-action-icon action="versions"></app-action-icon><span>Catálogos</span>');
    expect(inspector).not.toMatch(/class="inspector-chevron"[^>]*>›</);
    expect(palette).not.toMatch(/class="palette-group__chevron"[^>]*>›</);
    expect(configuration).toContain('<app-action-icon action="configure" aria-hidden="true"></app-action-icon>');
    expect(configuration).toContain('<app-action-icon action="preview" aria-hidden="true"></app-action-icon>');
    expect(shell).toMatch(/aria-label="Cerrar sesión"[\s\S]{0,600}<app-action-icon action="logout"><\/app-action-icon>/);
    expect(builder).not.toMatch(/[⚠✅ℹ]/);
    expect(builder).not.toContain('🔗');
    expect(builder).toContain('<app-action-icon action="reject" aria-hidden="true"></app-action-icon>');
    expect(builder).toContain("fb.tipo === 'error' ? 'reject' : fb.tipo === 'exito' ? 'confirm' : 'view'");
    expect(employerMatch).not.toMatch(/[📋🔍]/);
    expect(employeeMatch).not.toMatch(/[📋🔍]/);
    expect(employerMatch).toContain("renderActionIconSvg('search')");
    expect(employeeMatch).toContain("renderActionIconSvg('search')");
    expect((inspector.match(/class="inspector-group-toggle"/g) ?? []).length).toBeGreaterThan(0);
    expect(inspector).toMatch(/class="inspector-group-toggle"[\s\S]*?aria-expanded[\s\S]*?\[action\]="seccionesAbiertas\.[a-z]+ \? 'collapse' : 'expand'"/);
    expect(palette).toMatch(/class="palette-group__heading"[\s\S]*?aria-expanded[\s\S]*?\[action\]="estaGrupoAbierto\(grupo\.clave\) \? 'collapse' : 'expand'"/);
    expect(toolbar).toMatch(/class="form-builder-toolbar__inspector-toggle"[\s\S]*?aria-expanded[\s\S]*?\[action\]="inspectorResponsiveAbierto \? 'collapse' : 'expand'"/);
  });

  it('conserva el estándar dinámico para activar/desactivar y los estados de ciclo de publicación', () => {
    const appRoot = join(cwd(), 'src', 'app');
    const family = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'components', 'familia-detalle-modal', 'familia-detalle-modal.component.html'), 'utf8');
    const monitoring = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'components', 'matrices-riesgos-monitoreo-operativo', 'matrices-riesgos-monitoreo-operativo.component.html'), 'utf8');
    const calculation = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'pages', 'configuracion-calculo', 'configuracion-calculo.component.ts'), 'utf8');
    const mitigation = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'components', 'matrices-riesgos-mitigacion', 'matrices-riesgos-mitigacion.component.html'), 'utf8');

    expect(family).toContain("[action]=\"fam.famActivo ? 'deactivate' : 'activate'\"");
    expect(family).toContain("[action]=\"version.verVigente ? 'deactivate' : 'activate'\"");
    expect(monitoring).toContain("[action]=\"alerta.aleEstado === 'ACTIVO' ? 'deactivate' : 'activate'\"");
    expect(calculation).toContain("estado === 'APPROVED' ? 'approve' : estado === 'DRAFT' ? 'back' : estado === 'IN_REVIEW' ? 'validate' : 'confirm'");
    expect(mitigation).not.toMatch(/planEditandoId\s*\?\s*'refresh'\s*:\s*'save'/);
    expect(mitigation).not.toMatch(/actividadEditandoId\s*\?\s*'refresh'\s*:\s*'save'/);
  });

  it('usa la iconografía institucional en los formularios SweetAlert especializados de autenticación', () => {
    const login = readFileSync(join(cwd(), 'src', 'app', 'features', 'auth', 'pages', 'login', 'login.component.ts'), 'utf8');

    expect(login).toContain("renderActionIconSvg('lock')");
    expect(login).toContain("confirmButtonText: renderActionIconSvg('save')");
    expect(login).toContain("renderActionIconSvg('reset-password')");
    expect(login).toContain("cancelButtonText: renderActionIconSvg('cancel')");
    expect(login).toContain("renderActionIconSvg('show-password')");
    expect(login).toContain("renderActionIconSvg('hide-password')");
    expect(login).toContain("confirmButtonAriaLabel: 'Actualizar contraseña'");
    expect(login).toContain("confirmButtonAriaLabel: 'Enviar clave provisional'");
    expect(login).toContain("cancelButtonAriaLabel: 'Cancelar recuperación de contraseña'");
    expect(login).toContain("popup: 'modal-container-card modal-size-md institutional-confirmation'");
    expect(login).not.toContain("confirmButtonText: 'Actualizar Contraseña'");
    expect(login).not.toContain("confirmButtonText: 'Enviar Clave'");
    expect(login).not.toContain("cancelButtonText: 'Cancelar'");
  });

  it('no deja glifos emoji como sustitutos de los iconos institucionales en plantillas de producción', () => {
    const appRoot = join(cwd(), 'src', 'app');
    const violations: string[] = [];
    const iconGlyph = /[\u{1F300}-\u{1FAFF}\u{2600}-\u{27BF}]/gu;

    for (const { path, source } of productionSources(appRoot)) {
      for (const match of source.matchAll(iconGlyph)) {
        violations.push(`${relative(cwd(), path)}:${lineAt(source, match.index ?? 0)}: noncanonical icon glyph`);
      }
    }

    expect(violations).toEqual([]);
  });

  it('cubre los controles de paginación, selectores acotados y divulgación que el escaneo general clasifica como controles especializados', () => {
    const appRoot = join(cwd(), 'src', 'app');
    const pagination = readFileSync(join(appRoot, 'shared', 'components', 'data-pagination', 'data-pagination.component.ts'), 'utf8');
    const boundedSelect = readFileSync(join(appRoot, 'shared', 'components', 'bounded-select', 'bounded-select.component.ts'), 'utf8');
    const matrices = readFileSync(join(appRoot, 'features', 'admin', 'matrices-riesgos', 'pages', 'matrices-riesgos', 'matrices-riesgos.component.html'), 'utf8');

    expect(pagination).toContain('[attr.title]="\'Página anterior de \' + itemLabel"');
    expect(pagination).toContain('<app-action-icon action="previous" />');
    expect(pagination).toContain('[attr.title]="\'Página siguiente de \' + itemLabel"');
    expect(pagination).toContain('<app-action-icon action="next" />');
    expect(boundedSelect).toContain("[action]=\"abierto() ? 'collapse' : 'expand'\"");
    expect(boundedSelect).toContain('role="combobox"');
    expect(boundedSelect).toContain('role="option"');
    expect(matrices).toContain('<app-action-icon [action]="bloque5DetalleExpandido() ? \'collapse\' : \'expand\'"></app-action-icon>');
    expect(matrices).toContain('<app-action-icon [action]="detalleCalculosExpandido() ? \'collapse\' : \'expand\'"></app-action-icon>');
  });

  it('mantiene un contrato único entre el tipo de acciones y el catálogo, con geometrías distinguibles', () => {
    const registryPath = join(cwd(), 'src', 'app', 'shared', 'components', 'action-icon', 'action-icon.component.ts');
    const source = readFileSync(registryPath, 'utf8');
    const union = source.match(/export type ActionIconName\s*=([\s\S]*?);/)?.[1] ?? '';
    const typedActions = [...union.matchAll(/'([^']+)'/g)].map(match => match[1]).sort();
    const registryActions = [...canonicalActionNames(join(cwd(), 'src', 'app'))].sort();

    expect(typedActions).toEqual(registryActions);
    expect(source).toContain("'clear-filters': ['M3 4h18l-7 8v6l-4 2v-8L3 4z'");
    expect(source).toContain("'move-down': ['M12 5v14m0 0-5-5m5 5 5-5']");
    expect(source).toContain("'move-up': ['M12 19V5m0 0-5 5m5-5 5 5']");
  });

  it('no conserva una segunda iconografía CSS de acciones desconectada del catálogo institucional', () => {
    const styles = readFileSync(join(cwd(), 'src', 'styles.css'), 'utf8');

    expect(styles).not.toContain('#panel-plantillas > .grid.gap-3 > article');
    expect(styles).not.toContain('data:image/svg+xml,%3Csvg');
  });
});
