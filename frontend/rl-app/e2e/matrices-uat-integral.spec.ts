import { expect, Page, test, expectHttpResponse, expectHttpStatuses, expectRequestFailure } from './support/telemetry-test';
import type { Locator } from '@playwright/test';
import { Buffer } from 'node:buffer';
import * as ExcelJS from 'exceljs';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { createSystemTheme } from '../src/app/core/configuration/system-theme.util';

function tokenAdministrador(): string {
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode({
    nameid: '1', uid: 'admin.uat', email: 'admin.uat@ihss.hn', given_name: 'Admin', family_name: 'UAT',
    role: 'ADMINISTRADOR', rol_id: '1', modulos: '10', debe_cambiar_pass: '0', exp: Math.floor(Date.now() / 1000) + 3600
  })}.`;
}

function campoProyeccion(clave: string, etiqueta: string, valor: unknown, orden: number, calculado = false) {
  const esLista = Array.isArray(valor);
  const valorVisible = esLista || valor === null || valor === undefined ? null : String(valor);
  return {
    campoId: `uat-${clave}`,
    clave,
    etiqueta,
    campoCanonicoId: null,
    tipo: typeof valor === 'number' ? 'numero' : esLista ? 'lista' : 'texto',
    orden,
    requerido: false,
    esCalculado: calculado,
    soloLectura: true,
    visible: true,
    cardinalidad: esLista ? 'COLLECTION' : 'SCALAR',
    origen: calculado ? 'CALCULATED' : 'CAPTURED',
    valor,
    valorVisible,
    estado: valor === null || valor === undefined ? 'NULL' : 'VALUE',
    catalogoCodigo: null,
    catalogoRevisionId: null,
    catalogoNombre: null,
  };
}

function proyeccionDinamica(
  secciones: Array<{ seccionId: string; orden: number; titulo: string; descripcion: string | null; campos: ReturnType<typeof campoProyeccion>[] }>,
  resumenCalculosPersistidos: Record<string, unknown> = {},
  datosComplementarios = { controlesCount: 4, planesCount: 0, tieneProyeccionInstitucional: false }
) {
  const totalCampos = secciones.reduce((total, section) => total + section.campos.length, 0);
  return {
    evaluationId: 20,
    riskId: 7,
    riskCode: 'R-007',
    riskName: 'Riesgo UAT',
    riskDescription: 'Base UAT',
    familyId: 1,
    familyCode: 'MATRIZ_RIESGOS_LAFT_V1',
    familyName: 'Matriz LAFT',
    familyActive: true,
    familyArchived: false,
    versionId: 10,
    versionCode: 'MATRIZ_RIESGOS_LAFT_V1',
    versionNumber: 1,
    versionState: 'PUBLISHED',
    versionHash: 'uat-dynamic-hash',
    versionCurrent: true,
    registradorId: 1,
    registradorNombre: 'Responsable UAT',
    registradorEmail: 'uat@ihss.local',
    estado: 'BORRADOR',
    fechaRegistro: '2026-08-07T12:00:00Z',
    versionRow: 1,
    totalSecciones: secciones.length,
    totalCampos,
    totalCamposVisibles: totalCampos,
    secciones,
    resumenCalculosPersistidos,
    datosComplementarios,
  };
}

const seccionesFormularioBase = [{
  clave: 'identificacion', titulo: 'Identificación del riesgo', orden: 1,
  campos: [{ clave: 'area_principal', etiqueta: 'Área principal', tipo: 'texto', obligatorio: false, soloLectura: false }],
}];

const version = {
  verId: 10, verFamiliaId: 1, verCodigo: 'MATRIZ_RIESGOS_LAFT_V1', verVersion: 1,
  verJson: JSON.stringify({ codigoFormulario: 'MATRIZ_RIESGOS_LAFT_V1', nombreFormulario: 'Matriz', secciones: seccionesFormularioBase }),
  verHash: 'uat-hash', verEstado: 'PUBLISHED', verVigente: true, verFechaCreacion: '2026-08-07T12:00:00Z', verUsrCreacion: 1
};
const calculosAuxiliares = {
  riesgo_residual_descripcion: 'Riesgo UAT', frecuencia_residual: 1, impacto_residual: 1,
  valor_riesgo_residual: 1, nivel_riesgo_residual: 'Riesgo no significativo',
  frecuencia_residual_aux: 0.3, impacto_residual_aux: 0.5, suma_residual_redondeada_aux: 2,
  f_base: 1, i_base: 1, tope_f: 3, tope_i: 5, capacidad_f_aux: 2, capacidad_i_aux: 4,
  resto_aux: 0, prefiere_i_aux: 1, incremento_i_aux: 0, incremento_f_aux: 0,
  valor_riesgo_residual_aux: 1, verificacion: 0, vrr_2: 1, verificar_vrr_2: 0,
  verificar_frecuencia: 2, verificar_impacto: 4, diferencia_vri_vrr: 6
};
const evaluacion = {
  evaId: 20, evaRiesgoId: 7, evaVersionId: 10, evaEstado: 'BORRADOR',
  evaDataJson: JSON.stringify({ area_principal: 'Área de Cumplimiento', frecuencia_inherente: '5', impacto_inherente: '5', dueno_riesgo: 'Responsable UAT', controles_preventivo: 90, controles_detectivo: 50, controles_correctivo: 30, frecuencia_residual_aux: 999, verificacion: 999 }),
  evaDataCalcJson: JSON.stringify({ nivel_riesgo_inherente: 'Riesgo Moderado', ...calculosAuxiliares }),
  evaVri: 7, evaVrr: 4, evaFechaEval: '2026-08-07T12:00:00Z', evaUsrEval: 1, evaVersionRow: 1, evaActivo: true
};
const riesgo = { rieId: 7, rieCodigo: 'R-007', rieNombre: 'Riesgo UAT', rieDescripcion: 'Base UAT', rieActivo: true, rieUsrCreacion: 1, rieFechaCreacion: '2026-08-07T12:00:00Z' };
const controles = [
  { conId: 31, conEvaluacionId: 20, conTipo: 'PREVENTIVO', conDescripcion: 'Control preventivo UAT', conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' },
  { conId: 32, conEvaluacionId: 20, conTipo: 'PREVENTIVO', conDescripcion: 'Segundo control preventivo UAT', conAutomatizacion: 'AUTOMATICO', conEstado: 'ACTIVO' },
  { conId: 33, conEvaluacionId: 20, conTipo: 'DETECTIVO', conDescripcion: 'Control detectivo UAT', conAutomatizacion: 'SEMIAUTOMATICO', conEstado: 'ACTIVO' },
  { conId: 34, conEvaluacionId: 20, conTipo: 'CORRECTIVO', conDescripcion: 'Control correctivo UAT', conAutomatizacion: 'AUTOMATICO', conEstado: 'ACTIVO' }
];
const pdfFixture = '%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF';
const proyeccionBase = proyeccionDinamica([{
  seccionId: 'identificacion', orden: 1, titulo: 'Identificación del riesgo', descripcion: null,
  campos: [campoProyeccion('area_principal', 'Área principal', 'Área de Cumplimiento', 1)],
}]);

async function preparar(page: Page, fixture: { version?: unknown; metodologia?: unknown; projection?: unknown | (() => unknown) } = {}): Promise<void> {
  await page.addInitScript(token => {
    try {
      const storage = window.localStorage;
      if (!storage) return;
      storage.setItem('access_token', token);
      storage.setItem('rl_session_last_activity_at', String(Date.now()));
      storage.setItem('refresh_token', 'uat-refresh');
      storage.setItem('token_expira', new Date(Date.now() + 3_600_000).toISOString());
    } catch {
      // Opaque documents such as PDF/blob previews do not need the app auth fixture.
    }
  }, tokenAdministrador());

  await page.route('**/api/configuracion/sistema', route => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: { nombreSistema: 'SGRLA-IHSS', nombreInstitucion: 'IHSS', colorPrimario: '#1e3a8a', colorSecundario: '#1d4ed8', timeoutSesion: 30 } }) }));
  await page.route('**/api/configuracion/login', route => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: [] }) }));
  await page.route('**/api/catalogos/modulos', route => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: [] }) }));

  await page.route('**/api/matrices-riesgos/**', async route => {
    const req = route.request();
    const path = new URL(req.url()).pathname;
    const method = req.method();
    let datos: unknown = [];
    if (path.endsWith('/evaluaciones/estados')) {
      datos = [
        { codigo: 'APROBADA', etiqueta: 'Aprobada' },
        { codigo: 'BORRADOR', etiqueta: 'Borrador' },
        { codigo: 'CERRADA', etiqueta: 'Cerrada' },
        { codigo: 'EN_REVISION', etiqueta: 'En revisión' },
        { codigo: 'OBSERVADA', etiqueta: 'Observada' },
        { codigo: 'RECHAZADA', etiqueta: 'Rechazada' }
      ];
    }
    else if (path.endsWith('/reportes/consolidado.pdf') || path.endsWith('/reportes/evaluaciones-consolidadas.pdf')) {
      return route.fulfill({ status: 200, contentType: 'application/pdf', body: Buffer.from(pdfFixture) });
    }
    if (path.endsWith('/reportes/consolidado.xlsx') || path.endsWith('/reportes/evaluaciones-consolidadas.xlsx')) {
      const canonicalFields = JSON.parse(await readFile(resolve(process.cwd(), '../../backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_campos_canonicos_manifest.json'), 'utf8')) as Array<{ number: number; label: string }>;
      const reportWorkbook = new ExcelJS.Workbook();
      const reportSheet = reportWorkbook.addWorksheet('Matriz Consolidada');
      reportSheet.addRow(canonicalFields.map(field => field.label));
      reportSheet.addRow(canonicalFields.map(field => field.number === 1 ? 1 : field.number === 2 ? 'R-001' : field.number === 8 ? 'Riesgo UAT 1' : `Valor ${field.number}`));
      reportSheet.addRow(canonicalFields.map(field => field.number === 1 ? 2 : field.number === 2 ? 'R-002' : field.number === 8 ? 'Riesgo UAT 2' : `Valor ${field.number}`));
      const reportBuffer = await reportWorkbook.xlsx.writeBuffer();
      const reportBody = Buffer.isBuffer(reportBuffer) ? reportBuffer : Buffer.from(reportBuffer as ArrayBuffer);
      return route.fulfill({ status: 200, contentType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet', body: reportBody });
    }

    const formulario = fixture.version ?? version;
    const metodologia = fixture.metodologia ?? { versionFormularioId: 10, codigo: version.verCodigo, version: 1, secciones: seccionesFormularioBase, catalogos: [], reglas: [] };
    if (path.endsWith('/formulario/version-vigente')) datos = formulario;
    else if (path.endsWith('/formularios/10')) datos = formulario;
    else if (path.endsWith('/metodologia/vigente') || path.includes('/metodologia/version/')) datos = metodologia;
    else if (path.endsWith('/formularios/historial')) datos = [formulario];
    else if (path.endsWith('/evaluaciones/20/proyeccion') && method === 'GET') datos = typeof fixture.projection === 'function' ? fixture.projection() : fixture.projection ?? proyeccionBase;
    else if (path.endsWith('/evaluaciones/20') && method === 'GET') datos = evaluacion;
    else if (path.endsWith('/evaluaciones') && method === 'GET') datos = {
      items: [{
        evaId: 20,
        evaRiesgoId: 7,
        riesgoCodigo: 'R-007',
        riesgoNombre: 'Riesgo UAT',
        evaVersionId: 10,
        versionCodigo: 'MATRIZ_RIESGOS_LAFT_V1',
        versionNumero: 1,
        estado: 'BORRADOR',
        vri: 7,
        vrr: 4,
        nivelResidual: 'MEDIO',
        fechaEval: '2026-08-07T12:00:00Z'
      }],
      pagina: 1,
      registrosPorPagina: 10,
      totalRegistros: 1,
      totalPaginas: 1
    };
    else if (path.endsWith('/familias/paginado')) datos = { items: [], pagina: 1, tamanoPagina: 10, totalRegistros: 0, totalPaginas: 0, totales: { totalFamilias: 0, activas: 0, inactivas: 0, totalVersiones: 0 } };
    else if (path.endsWith('/riesgos/paginado')) datos = { items: [riesgo], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1 };
    else if (path.endsWith('/riesgos/7') && method === 'GET') datos = riesgo;
    else if (path.endsWith('/riesgos/paginado') && method === 'GET') datos = { items: [riesgo], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1 };
    else if (path.endsWith('/riesgos') && method === 'GET') datos = [riesgo];
    else if (path.endsWith('/evaluaciones/consolidadas')) datos = { items: [{ evaId: 20, evaRiesgoId: 7, riesgoCodigo: 'R-007', riesgoNombre: 'Riesgo UAT', familiaId: 1, familiaCodigo: 'MATRIZ_RIESGOS_LAFT', familiaNombre: 'Matriz LAFT', familiaActiva: true, familiaArchivada: false, evaVersionId: 10, versionCodigo: 'MP01', versionNumero: 1, versionEtiqueta: 'v1', versionEstado: 'PUBLISHED', versionVigente: true, registradorId: 27, registradorNombre: 'Responsable UAT', registradorEmail: 'uat@ihss.local', estado: 'APROBADA', fechaRegistro: '2026-08-07T12:00:00Z', tieneProyeccion: true }], pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 1, totalRiesgos: 1, totalRegistros: 1, totalPaginas: 1, modoAplicado: 'PREDETERMINADA', familiaResueltaId: 1, familiaResueltaCodigo: 'MATRIZ_RIESGOS_LAFT', familiaResueltaNombre: 'Matriz LAFT', sinFamiliaPredeterminada: false, versionResueltaId: null, opciones: { familias: [], versiones: [], registradores: [] } };
    else if (path.endsWith('/consolidado/paginado')) datos = { items: [{ riesgoId: 7, evaluacionId: 20, codigoRiesgo: 'R-007', areaPrincipal: 'Área de Cumplimiento', duenoRiesgo: 'Responsable UAT', vri: 7, nivelInherente: 'Riesgo moderado', vrr: 4, nivelResidual: 'Riesgo bajo', respuestaRiesgo: 'Mitigar', estadoEvaluacion: 'APROBADA', versionFormularioId: 10, fechaEvaluacion: '2026-08-07T12:00:00Z' }], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1, totales: { totalRiesgos: 1, totalConEvaluacionOficial: 1, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } };
    else if (path.endsWith('/consolidado')) datos = [];
    else if (path.endsWith('/mitigacion/evaluaciones/20/controles')) datos = controles;
    else if (path.endsWith('/mitigacion/evaluaciones/20/planes')) datos = [];
    else if (path.endsWith('/mitigacion/evaluaciones/20/bloque4')) datos = { cantidadAcciones: 0, planes: [] };
    else if (path.endsWith('/mitigacion/controles/31/evaluaciones')) datos = [];
    else if (path.endsWith('/mitigacion/planes/41/actividades')) datos = [];
    else if (path.endsWith('/monitoreo/evaluaciones/20/alertas')) datos = [];
    else if (path.endsWith('/monitoreo/evaluaciones/20/automonitoreo')) datos = [];
    else if (path.endsWith('/monitoreo/evaluaciones/20/bloque6')) datos = { senalesAlerta: [{ aleId: 501, aleCodigo: 'AL-01', aleIndicador: 'Alerta UAT 1', aleEstado: 'ACTIVO' }, { aleId: 502, aleCodigo: 'AL-02', aleIndicador: 'Alerta UAT 2', aleEstado: 'ACTIVO' }], estadoRiesgo: 'ALTO', controles: [{ controlId: 31, tipo: 'PREVENTIVO', descripcion: 'Control preventivo UAT', estadoMonitoreo: 'En seguimiento', efectividadMonitoreo: 80, evidencias: [{ id: 601, nombreArchivo: 'P1.pdf' }, { id: 602, nombreArchivo: 'P2.pdf' }] }, { controlId: 33, tipo: 'DETECTIVO', descripcion: 'Control detectivo UAT', estadoMonitoreo: 'Revisado', efectividadMonitoreo: 70, evidencias: [{ id: 603, nombreArchivo: 'D1.pdf' }, { id: 604, nombreArchivo: 'D2.pdf' }] }, { controlId: 34, tipo: 'CORRECTIVO', descripcion: 'Control correctivo UAT', estadoMonitoreo: 'En seguimiento', efectividadMonitoreo: 60, evidencias: [{ id: 605, nombreArchivo: 'C1.pdf' }, { id: 606, nombreArchivo: 'C2.pdf' }] }], observacionesArea: 'Área fixture', observacionesUgr: 'UGR fixture', puedeEditarObservacionesArea: false, puedeEditarObservacionesUgr: false };
    else if (path.endsWith('/monitoreo/resumen')) datos = { fechaGeneracion: '2026-08-07T12:00:00Z', riesgosActivos: 1, evaluacionesActivas: 1, evaluacionesAprobadas: 0, riesgosAltoCritico: 0, alertasActivas: 0, planesAbiertos: 0, actividadesVencidas: 0, automonitoreosUltimos30Dias: 0 };

    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
  });
  await page.route('**/api/matrices-riesgos*', route => {
    const path = new URL(route.request().url()).pathname;
    if (!path.endsWith('/evaluaciones')) return route.fallback();
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({
      success: true,
      datos: {
        items: [{
          evaId: 20,
          evaRiesgoId: 7,
          riesgoCodigo: 'R-007',
          riesgoNombre: 'Riesgo UAT',
          evaVersionId: 10,
          versionCodigo: 'MATRIZ_RIESGOS_LAFT_V1',
          versionNumero: 1,
          estado: 'BORRADOR',
          vri: 7,
          vrr: 4,
          nivelResidual: 'MEDIO',
          fechaEval: '2026-08-07T12:00:00Z'
        }],
        pagina: 1,
        registrosPorPagina: 10,
        totalRegistros: 1,
        totalPaginas: 1
      }
    }) });
  });
}

test.beforeEach(async ({ page }) => preparar(page));

/** Use the existing institutional dialogs, never bypass or recreate them. */
async function confirmarAccionInstitucional(page: Page, label: string): Promise<void> {
  const modal = page.locator('.swal2-popup.institutional-confirmation');
  await expect(modal).toBeVisible();
  const actionButton = modal.getByRole('button', { name: label, exact: true });
  await actionButton.click();
  // A fast API success may replace the confirmation with a notification in the same tick.
  // Assert the confirmation action disappeared, not that every institutional popup vanished.
  await expect(actionButton).toHaveCount(0);
}

async function aceptarNotificacionInstitucional(page: Page, title?: string): Promise<void> {
  const modal = page.locator('.swal2-popup.institutional-confirmation');
  await expect(modal).toBeVisible();
  if (title) await expect(modal).toContainText(title);
  await modal.getByRole('button', { name: 'Aceptar', exact: true }).click();
  await expect(modal).toHaveCount(0);
}

test('B01 mantiene contraste AA real en pestañas secundarias y detecta la regresión original', async ({ page }) => {
  test.setTimeout(120_000);
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/matrices-riesgos');

  const tabNames = ['Evaluaciones', 'Evaluaciones consolidadas', 'Plantillas'];
  const themes = [
    { name: 'default', properties: createSystemTheme('#1e3a8a', '#1d4ed8').properties },
    { name: 'dark', properties: createSystemTheme('#0f172a', '#0f172a').properties },
    { name: 'green', properties: createSystemTheme('#166534', '#22c55e').properties },
    { name: 'light', properties: createSystemTheme('#60a5fa', '#93c5fd').properties },
    { name: 'alternative', properties: createSystemTheme('#7c3aed', '#c026d3').properties },
    { name: 'white', properties: createSystemTheme('#ffffff', '#ffffff').properties },
    { name: 'fallback', properties: null }
  ];
  const themePropertyNames = [...new Set(themes.flatMap(theme => theme.properties ? Object.keys(theme.properties) : []))];
  const primaryNavigation = page.locator('nav[aria-label="Ciclo funcional de Matrices de Riesgos"] button');
  await expect(primaryNavigation).toHaveCount(5);

  const measure = async (locator: Locator, forcedColor?: string) => locator.evaluate((element, forcedColor) => {
    const parse = (value: string): [number, number, number, number] => {
      const rgb = value.match(/rgba?\(([^)]+)\)/);
      if (rgb) {
        const parts = rgb[1].split(/[,/ ]+/).filter(Boolean).map(Number);
        return [parts[0], parts[1], parts[2], parts[3] ?? 1];
      }
      const oklab = value.match(/oklab\(([^)]+)\)/);
      const oklch = value.match(/oklch\(([^)]+)\)/);
      if (oklab || oklch) {
        const parts = (oklab ?? oklch)![1].split(/[,/ ]+/).filter(Boolean).map(Number);
        const [lValue, firstValue, secondValue, alpha = 1] = parts;
        const hue = oklch ? secondValue * Math.PI / 180 : 0;
        const aValue = oklch ? firstValue * Math.cos(hue) : firstValue;
        const bValue = oklch ? firstValue * Math.sin(hue) : secondValue;
        const l = (lValue + .3963377774 * aValue + .2158037573 * bValue) ** 3;
        const m = (lValue - .1055613458 * aValue - .0638541728 * bValue) ** 3;
        const s = (lValue - .0894841775 * aValue - 1.291485548 * bValue) ** 3;
        const red = 4.0767416621 * l - 3.3077115913 * m + .2309699292 * s;
        const green = -1.2684380046 * l + 2.6097574011 * m - .3413193965 * s;
        const blue = -.0041960863 * l - .7034186147 * m + 1.707614701 * s;
        const gamma = (channel: number) => Math.round(255 * (channel <= .0031308 ? 12.92 * channel : 1.055 * Math.max(0, channel) ** (1 / 2.4) - .055));
        return [gamma(red), gamma(green), gamma(blue), alpha];
      }
      return [255, 255, 255, 1];
    };
    const composite = (foreground: [number, number, number, number], background: [number, number, number, number]) => [
      foreground[0] * foreground[3] + background[0] * (1 - foreground[3]),
      foreground[1] * foreground[3] + background[1] * (1 - foreground[3]),
      foreground[2] * foreground[3] + background[2] * (1 - foreground[3])
    ];
    const luminance = (color: number[]) => color.slice(0, 3).map(channel => channel / 255).map(channel => channel <= .04045 ? channel / 12.92 : ((channel + .055) / 1.055) ** 2.4).reduce((sum, channel, index) => sum + channel * [.2126, .7152, .0722][index], 0);
    const target = element.closest('button,[role="tab"],a') ?? element;
    const style = getComputedStyle(target);
    const layers: [number, number, number, number][] = [];
    const rawLayers: string[] = [];
    let current: Element | null = target;
    while (current) {
      const parsed = parse(getComputedStyle(current).backgroundColor);
      rawLayers.push(getComputedStyle(current).backgroundColor);
      if (parsed[3] > 0) layers.push(parsed);
      current = current.parentElement;
    }
    let surface: [number, number, number] = [255, 255, 255];
    for (let index = layers.length - 1; index >= 0; index -= 1) surface = composite(layers[index], [...surface, 1]);
    const foreground = parse(forcedColor ?? style.color);
    const foregroundLuminance = luminance(foreground);
    const surfaceLuminance = luminance(surface);
    const contrast = ((Math.max(foregroundLuminance, surfaceLuminance) + .05) / (Math.min(foregroundLuminance, surfaceLuminance) + .05));
    if (!Number.isFinite(contrast)) throw new Error(`B01 contrast parser received non-finite CSS colors: ${style.color}`);
    return {
      contrast,
      color: style.color,
      surface: surface.map(channel => Math.round(channel)).join(','),
      rawLayers,
      classes: target.className,
      focusRing: style.boxShadow !== 'none' || (style.outlineStyle !== 'none' && style.outlineWidth !== '0px')
    };
  }, forcedColor);

  for (const theme of themes) {
    await page.evaluate(({ name, properties, propertyNames }) => {
      const root = document.documentElement;
      for (const property of propertyNames) root.style.removeProperty(property);
      for (const [property, value] of Object.entries(properties ?? {})) root.style.setProperty(property, value);
      root.dataset.b01Theme = name;
    }, { name: theme.name, properties: theme.properties, propertyNames: themePropertyNames });

    await primaryNavigation.nth(0).click();
    await page.getByRole('tab', { name: 'Evaluaciones', exact: true }).click();
    for (const selectedName of tabNames) {
      const selected = page.getByRole('tab', { name: selectedName, exact: true });
      await selected.click();
      await page.waitForTimeout(250);
      await page.mouse.move(1, 1);
      await expect(selected).toHaveAttribute('aria-selected', 'true');
      const active = await measure(selected);
      if (active.contrast < 4.5) throw new Error(`B01 active contrast failed: theme=${theme.name} tab=${selectedName} value=${active.contrast} color=${active.color} surface=${active.surface} classes=${active.classes} layers=${active.rawLayers.join(' || ')}`);
      expect(active.contrast).toBeGreaterThanOrEqual(4.5);
      await selected.hover();
      await page.waitForTimeout(250);
      const activeHover = await measure(selected);
      if (activeHover.contrast < 4.5) throw new Error(`B01 active hover contrast failed: theme=${theme.name} tab=${selectedName} value=${activeHover.contrast} color=${activeHover.color} surface=${activeHover.surface} layers=${activeHover.rawLayers.join(' || ')}`);
      expect(activeHover.contrast).toBeGreaterThanOrEqual(4.5);
      await selected.focus();
      const focus = await measure(selected);
      expect(focus.focusRing).toBe(true);
      expect(focus.contrast).toBeGreaterThanOrEqual(4.5);

      for (const inactiveName of tabNames.filter(name => name !== selectedName)) {
        const inactive = page.getByRole('tab', { name: inactiveName, exact: true });
        await page.mouse.move(1, 1);
        await page.waitForTimeout(250);
        expect((await measure(inactive)).contrast).toBeGreaterThanOrEqual(4.5);
        await inactive.hover();
        await page.waitForTimeout(250);
        expect((await measure(inactive)).contrast).toBeGreaterThanOrEqual(4.5);
      }
    }

    const negativeTarget = page.getByRole('tab', { name: 'Plantillas', exact: true });
    const brokenOriginal = await measure(negativeTarget, 'rgb(71 85 105)');
    expect(brokenOriginal.contrast).toBeLessThan(4.5);

    for (const index of [0, 1, 2, 3, 4]) {
      const selected = primaryNavigation.nth(index);
      await selected.click();
      await expect(selected).toHaveAttribute('aria-pressed', 'true');
      const active = await measure(selected);
      expect(active.color).toBe('rgb(255, 255, 255)');
      expect(active.contrast).toBeGreaterThanOrEqual(4.5);

      await selected.hover();
      const activeHover = await measure(selected);
      expect(activeHover.color).toBe('rgb(255, 255, 255)');
      expect(activeHover.surface).toBe(active.surface);
      expect(activeHover.contrast).toBeGreaterThanOrEqual(4.5);

      await selected.focus();
      const activeFocus = await measure(selected);
      expect(activeFocus.color).toBe('rgb(255, 255, 255)');
      expect(activeFocus.surface).toBe(active.surface);
      expect(activeFocus.contrast).toBeGreaterThanOrEqual(4.5);
    }
    await page.screenshot({ path: `test-results/b01-main-nav-${theme.name}.png`, fullPage: false });
  }
});

test('Nueva Evaluación presenta acciones de footer icon-only, accesibles y visibles', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  let browserDialogs = 0;
  page.on('dialog', async dialog => { browserDialogs++; await dialog.dismiss(); });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Crear nueva evaluación' }).click();

  const modal = page.locator('dialog[open][aria-modal="true"]');
  await expect(modal.getByRole('heading', { name: 'Nueva Evaluación de Riesgo' })).toBeVisible();
  const footer = modal.locator('.modal-footer-institutional');
  const cancel = footer.getByRole('button', { name: 'Cancelar nueva evaluación' });
  const previous = footer.getByRole('button', { name: 'Ir a la sección anterior' });
  const save = footer.getByRole('button', { name: 'Guardar borrador' });
  const next = footer.getByRole('button', { name: 'Continuar a la siguiente sección' });
  await expect(footer.locator('button')).toHaveCount(4);

  for (const [button, title] of [[cancel, 'Cancelar nueva evaluación'], [previous, 'Ir a la sección anterior'],
    [save, 'Guardar borrador'], [next, 'Continuar a la siguiente sección']] as const) {
    await expect(button).toBeVisible();
    await expect(button).toHaveAttribute('title', title);
    await expect(button).toHaveClass(/modal-action-icon/);
    await expect(button.locator('app-action-icon')).toHaveCount(1);
    await expect(button).toHaveText('');
    const box = await button.boundingBox();
    expect(box?.width).toBeGreaterThanOrEqual(44);
    expect(box?.height).toBeGreaterThanOrEqual(44);
    const iconBox = await button.locator('app-action-icon').boundingBox();
    expect(iconBox?.width).toBe(20);
    expect(iconBox?.height).toBe(20);
  }

  await expect(cancel).toBeEnabled();
  await expect(previous).toBeDisabled();
  await expect(save).toBeEnabled();
  await expect(next).toBeEnabled();
  await expect(cancel.locator('app-action-icon')).toHaveAttribute('action', 'cancel');
  await expect(previous.locator('app-action-icon')).toHaveAttribute('action', 'back');
  await expect(save.locator('app-action-icon')).toHaveAttribute('action', 'save');
  await expect(next.locator('app-action-icon')).toHaveAttribute('action', 'next');
  const artifactDirectory = process.env.RL_MODAL_ARTIFACT_DIR;
  if (artifactDirectory) {
    await mkdir(artifactDirectory, { recursive: true });
    await modal.screenshot({ path: join(artifactDirectory, 'new-evaluation-footer-blue.png') });
  }
  await modal.evaluate(element => {
    const angular = (window as unknown as { ng?: { getComponent?: (node: Element) => { cambiosSinGuardar?: { set: (value: boolean) => void } } | null } }).ng;
    angular?.getComponent?.(element.closest('app-matrices-riesgos')!)?.cambiosSinGuardar?.set(true);
  });
  await cancel.click();
  const confirmation = page.locator('[role="dialog"], [role="alertdialog"]').last();
  await expect(confirmation).toBeVisible();
  await expect(confirmation).toHaveClass(/modal-size-md/);
  if (artifactDirectory) await confirmation.screenshot({ path: join(artifactDirectory, 'new-evaluation-unsaved-confirmation.png') });
  const continueEditing = confirmation.getByRole('button', { name: 'Continuar editando' });
  const discardChanges = confirmation.getByRole('button', { name: 'Descartar cambios' });
  await expect(continueEditing).toHaveAttribute('title', 'Continuar editando');
  await expect(discardChanges).toHaveAttribute('title', 'Descartar cambios');
  await expect(continueEditing).toHaveText('');
  await expect(discardChanges).toHaveText('');
  await continueEditing.focus();
  await page.keyboard.press('Enter');
  await expect(modal).toBeVisible();
  await modal.locator('button[aria-label^="Cerrar creación"]').click();
  const confirmDiscard = page.locator('[role="dialog"], [role="alertdialog"]').last();
  await confirmDiscard.getByRole('button', { name: 'Descartar cambios' }).focus();
  await page.keyboard.press('Enter');
  await expect(modal).toHaveCount(0);
  expect(browserDialogs).toBe(0);
});

test('Vista de evaluación presenta su acción de cierre de footer icon-only', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Ver evaluación' }).first().click();

  const modal = page.locator('dialog[open][aria-modal="true"]');
  const footer = modal.locator('.modal-footer-institutional');
  const close = footer.getByRole('button', { name: 'Cerrar vista de evaluación' });
  await expect(footer.locator('button')).toHaveCount(1);
  await expect(close).toBeVisible();
  await expect(close).toHaveAttribute('title', 'Cerrar vista de evaluación');
  await expect(close).toHaveClass(/modal-action-icon/);
  await expect(close).toHaveText('');
  await expect(close.locator('app-action-icon')).toHaveCount(1);
  const buttonBox = await close.boundingBox();
  const iconBox = await close.locator('app-action-icon').boundingBox();
  expect(buttonBox?.width).toBeGreaterThanOrEqual(44);
  expect(buttonBox?.height).toBeGreaterThanOrEqual(44);
  expect(iconBox?.width).toBe(20);
  expect(iconBox?.height).toBe(20);

  const artifactDirectory = process.env.RL_MODAL_ARTIFACT_DIR;
  if (artifactDirectory) {
    await mkdir(artifactDirectory, { recursive: true });
    await modal.screenshot({ path: join(artifactDirectory, 'view-evaluation-footer.png') });
  }

  await close.click();
  await expect(modal).toHaveCount(0);
});

test('Seguimiento de evaluación presenta cierre de footer icon-only', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Seguimiento de evaluación' }).first().click();

  const modal = page.locator('dialog[open][aria-modal="true"]');
  await expect(modal.getByRole('heading', { name: /Seguimiento de Evaluación #20/ })).toBeVisible();
  const footer = modal.locator('.modal-footer-institutional');
  const close = footer.getByRole('button', { name: 'Cerrar seguimiento' });
  await expect(footer.locator('button')).toHaveCount(1);
  await expect(close).toBeVisible();
  await expect(close).toHaveAttribute('title', 'Cerrar seguimiento');
  await expect(close).toHaveClass(/modal-action-icon/);
  await expect(close).toHaveText('');
  await expect(close.locator('app-action-icon')).toHaveCount(1);
  const buttonBox = await close.boundingBox();
  const iconBox = await close.locator('app-action-icon').boundingBox();
  expect(buttonBox?.width).toBeGreaterThanOrEqual(44);
  expect(buttonBox?.height).toBeGreaterThanOrEqual(44);
  expect(iconBox?.width).toBe(20);
  expect(iconBox?.height).toBe(20);

  await close.click();
  await expect(modal).toHaveCount(0);
});

test('Editar Evaluación presenta acciones de footer icon-only, accesibles y visibles', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto('/matrices-riesgos');
  await expect(page.getByRole('tab', { name: 'Evaluaciones', exact: true })).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Editar evaluación' }).first().click();

  const modal = page.locator('dialog[open][aria-modal="true"]');
  const footer = modal.locator('.modal-footer-institutional');
  const cancel = footer.getByRole('button', { name: 'Cancelar edición de evaluación' });
  const save = footer.getByRole('button', { name: 'Guardar borrador' });
  const previous = footer.getByRole('button', { name: 'Ir a la sección anterior' });
  const next = footer.getByRole('button', { name: 'Continuar a la siguiente sección' });
  await expect(footer.locator('button')).toHaveCount(4);
  await expect(modal.locator('[data-evaluation-dynamic-tabs="edit"] button')).toHaveCount(1);

  for (const [button, title] of [[cancel, 'Cancelar edición de evaluación'], [save, 'Guardar borrador'],
    [previous, 'Ir a la sección anterior'], [next, 'Continuar a la siguiente sección']] as const) {
    await expect(button).toBeVisible();
    await expect(button).toHaveAttribute('title', title);
    await expect(button).toHaveClass(/modal-action-icon/);
    await expect(button.locator('app-action-icon')).toHaveCount(1);
    await expect(button).toHaveText('');
    const box = await button.boundingBox();
    expect(box?.width).toBeGreaterThanOrEqual(44);
    expect(box?.height).toBeGreaterThanOrEqual(44);
    const iconBox = await button.locator('app-action-icon').boundingBox();
    expect(iconBox?.width).toBe(20);
    expect(iconBox?.height).toBe(20);
  }

  await expect(cancel).toBeEnabled();
  await expect(save).toBeEnabled();
  await expect(previous).toBeDisabled();
  await expect(previous).toBeVisible();
  // The default UAT fixture declares exactly one section, so no next section exists.
  await expect(next).toBeDisabled();
  await expect(cancel.locator('app-action-icon')).toHaveAttribute('action', 'cancel');
  await expect(save.locator('app-action-icon')).toHaveAttribute('action', 'save');
  await expect(previous.locator('app-action-icon')).toHaveAttribute('action', 'back');
  await expect(next.locator('app-action-icon')).toHaveAttribute('action', 'next');
  const disabledState = await previous.evaluate(button => {
    const style = getComputedStyle(button);
    const iconStyle = getComputedStyle(button.querySelector('app-action-icon')!);
    const rect = button.getBoundingClientRect();
    return { display: style.display, visibility: style.visibility, opacity: Number(style.opacity),
      background: style.backgroundColor, border: style.borderColor, iconColor: iconStyle.color,
      width: rect.width, height: rect.height };
  });
  expect(disabledState.display).not.toBe('none');
  expect(disabledState.visibility).toBe('visible');
  expect(disabledState.opacity).toBeGreaterThan(0.7);
  expect(disabledState.background).not.toBe('rgba(0, 0, 0, 0)');
  expect(disabledState.width).toBeGreaterThanOrEqual(44);
  expect(disabledState.height).toBeGreaterThanOrEqual(44);

  await cancel.focus();
  await page.keyboard.press('Tab');
  await expect(save).toBeFocused();
  const focus = await save.evaluate(button => ({ style: getComputedStyle(button).outlineStyle, width: getComputedStyle(button).outlineWidth }));
  expect(focus.style).toBe('solid');
  expect(focus.width).toBe('3px');
  const runtimeStyles = await footer.locator('button').evaluateAll(buttons => buttons.map(button => {
    const element = button as HTMLButtonElement;
    const style = getComputedStyle(element);
    const icon = element.querySelector('app-action-icon');
    const iconStyle = icon ? getComputedStyle(icon) : null;
    const rect = element.getBoundingClientRect();
    const iconRect = icon?.getBoundingClientRect();
    return { ariaLabel: element.getAttribute('aria-label'), title: element.title, visibleText: element.innerText,
      disabled: element.disabled, display: style.display, visibility: style.visibility, opacity: style.opacity,
      backgroundColor: style.backgroundColor, backgroundImage: style.backgroundImage, color: style.color, borderColor: style.borderColor,
      width: rect.width, height: rect.height, iconColor: iconStyle?.color ?? null,
      iconWidth: iconRect?.width ?? 0, iconHeight: iconRect?.height ?? 0 };
  }));
  await writeFile(join('test-results', 'edit-evaluation-footer-icon-only-blue.json'), JSON.stringify(runtimeStyles, null, 2), 'utf8');
  await footer.screenshot({ path: join('test-results', 'edit-evaluation-footer-icon-only-blue.png') });
  const artifactDirectory = process.env.RL_MODAL_ARTIFACT_DIR;
  if (artifactDirectory) {
    await mkdir(artifactDirectory, { recursive: true });
    await writeFile(join(artifactDirectory, 'edit-evaluation-footer-computed.json'), JSON.stringify(runtimeStyles, null, 2), 'utf8');
    await footer.screenshot({ path: join(artifactDirectory, 'edit-evaluation-footer-blue.png') });
    await modal.screenshot({ path: join(artifactDirectory, 'edit-evaluation-modal-blue.png') });
  }

  await cancel.click();
  await expect(page.locator('#titulo-modal-editar')).toHaveCount(0);
});

test('UAT expone desde Consolidado la proyección dinámica exacta y conserva sus resultados persistidos', async ({ page }) => {
  test.setTimeout(60000);
  const calculationKeys = [
    'frecuencia_residual_aux', 'impacto_residual_aux', 'suma_residual_redondeada_aux', 'f_base', 'i_base',
    'tope_f', 'tope_i', 'capacidad_f_aux', 'capacidad_i_aux', 'resto_aux', 'prefiere_i_aux',
    'incremento_i_aux', 'incremento_f_aux', 'valor_riesgo_residual_aux', 'verificacion', 'vrr_2',
    'verificar_vrr_2', 'verificar_frecuencia', 'verificar_impacto', 'diferencia_vri_vrr',
  ];
  const expectedAuxiliaryValues = ['0.3', '0.5', '2', '1', '1', '3', '5', '2', '4', '0', '1', '0', '0', '1', '0', '1', '0', '2', '4', '6'];
  const persistedCalculationValues = calculosAuxiliares as Record<string, number>;
  const calculationSummary = Object.fromEntries(calculationKeys.map(key => [key, persistedCalculationValues[key]]));
  for (let index = 0; index < calculationKeys.length; index++) {
    expect(String(calculationSummary[calculationKeys[index]])).toBe(expectedAuxiliaryValues[index]);
  }
  const dynamicSections = [
    {
      seccionId: 'uat-identificacion', orden: 1, titulo: 'Identificación personalizada', descripcion: null,
      campos: [
        campoProyeccion('codigo_riesgo', 'Código de Riesgo', 'R-007', 1),
        campoProyeccion('area_principal', 'Área', 'Área de Cumplimiento', 2),
        campoProyeccion('riesgo_inherente', 'Riesgo Inherente', 'Base UAT', 3),
      ],
    },
    {
      seccionId: 'uat-controles', orden: 2, titulo: 'Controles y respuesta configurados', descripcion: null,
      campos: [
        campoProyeccion('controles_preventivo', 'Controles preventivos', ['Control preventivo UAT', 'Segundo control preventivo UAT'], 1),
        campoProyeccion('controles_detectivo', 'Controles detectivos', ['Control detectivo UAT'], 2),
        campoProyeccion('controles_correctivo', 'Controles correctivos', ['Control correctivo UAT'], 3),
        campoProyeccion('respuesta_riesgo', 'Respuesta al riesgo', 'Mitigar', 4),
      ],
    },
    {
      seccionId: 'uat-monitoreo', orden: 3, titulo: 'Monitoreo declarado', descripcion: null,
      campos: [
        campoProyeccion('senales_alerta', 'Señales de alerta', ['Alerta UAT 1', 'Alerta UAT 2'], 1),
        campoProyeccion('estado_riesgo', 'Estado del riesgo', 'ALTO', 2),
        campoProyeccion('observaciones_area', 'Observaciones del área', 'Área fixture', 3),
        campoProyeccion('observaciones_ugr', 'Observaciones UGR', 'UGR fixture', 4),
      ],
    },
    {
      seccionId: 'uat-calculos', orden: 4, titulo: 'Cálculos configurados por la versión', descripcion: null,
      campos: calculationKeys.map((key, index) => campoProyeccion(key, key, calculationSummary[key], index + 1, true)),
    },
  ];
  const dynamicProjection = proyeccionDinamica(dynamicSections, calculationSummary);
  const persistedSections = dynamicSections.map(section => ({
    clave: section.seccionId,
    titulo: section.titulo,
    orden: section.orden,
    columnasPorFila: 2,
    campos: section.campos.map(field => ({
      clave: field.clave,
      etiqueta: field.etiqueta,
      tipo: field.tipo,
      orden: field.orden,
      obligatorio: false,
      soloLectura: field.esCalculado,
      esCalculado: field.esCalculado,
    })),
  }));
  const dynamicDefinition = {
    codigoFormulario: version.verCodigo,
    nombreFormulario: 'Formulario UAT variable',
    secciones: persistedSections,
    reglas: [],
  };
  const dynamicVersion = { ...version, verJson: JSON.stringify(dynamicDefinition) };
  const dynamicMethodology = {
    versionFormularioId: version.verId,
    codigo: version.verCodigo,
    version: version.verVersion,
    secciones: persistedSections,
    catalogos: [],
    reglas: [],
  };
  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  const requestFailures: string[] = [];
  const familiaUnoRequests: string[] = [];
  const unexpectedHttpErrors: string[] = [];
  page.on('console', message => { if (message.type() === 'error') consoleErrors.push(message.text()); });
  page.on('pageerror', error => pageErrors.push(error.message));
  page.on('requestfailed', request => requestFailures.push(request.url()));
  page.on('request', request => { if (/\/familias\/1(?:\?|$)/.test(new URL(request.url()).pathname + new URL(request.url()).search)) familiaUnoRequests.push(request.url()); });
  page.on('response', response => { if (response.status() >= 400) unexpectedHttpErrors.push(`${response.status()} ${response.url()}`); });
  await page.route('**/api/matrices-riesgos/formulario/version-vigente', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: dynamicVersion }),
  }));
  await page.route('**/api/matrices-riesgos/formularios/10', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: dynamicVersion }),
  }));
  await page.route('**/api/matrices-riesgos/metodologia/vigente', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: dynamicMethodology }),
  }));
  await page.route('**/api/matrices-riesgos/metodologia/version/10', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: dynamicMethodology }),
  }));
  await page.route('**/api/matrices-riesgos/evaluaciones/20/proyeccion', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: dynamicProjection }),
  }));
  await page.goto('/matrices-riesgos');
  await expect(page.getByRole('tab', { name: 'Evaluaciones', exact: true })).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i })).toBeVisible();
  await expect(page.getByRole('tab', { name: 'Matriz completa', exact: true })).toHaveCount(0);
  await expect(page.getByRole('tab', { name: 'Plantillas', exact: true })).toBeVisible();
  const evaluationHeader = page.locator('#panel-evaluaciones').getByRole('columnheader')
    .filter({ has: page.getByRole('button', { name: 'Ordenar evaluaciones por identificador', exact: true }) });
  await expect(evaluationHeader).toBeVisible();
  await expect(evaluationHeader).toContainText('Evaluación');
  await expect(page.locator('#panel-evaluaciones [aria-label="Ver Matriz completa"]')).toHaveCount(0);

  const consolidadoTab = page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i });
  await page.getByRole('tab', { name: 'Evaluaciones', exact: true }).focus();
  await page.keyboard.press('ArrowRight');
  await expect(consolidadoTab).toHaveAttribute('aria-selected', 'true');
  await expect(consolidadoTab).toBeFocused();
  await expect(page.getByRole('heading', { name: /Evaluaciones Consolidadas|Evaluaciones de Riesgo Consolidadas|Matriz Consolidada/i })).toBeVisible();
  const openMatrixButton = page.getByRole('button', { name: 'Ver Matriz completa' }).first();
  await openMatrixButton.focus();
  await page.keyboard.press('Enter');
  const modalMatriz = page.locator('[data-matrix-modal="complete"]');
  await expect(modalMatriz).toBeVisible();
  await expect(modalMatriz.locator('.modal-size-workspace')).toBeVisible();
  const matrixFooterClose = modalMatriz.locator('.modal-footer-institutional').getByRole('button', { name: 'Cerrar Matriz completa' });
  await expect(matrixFooterClose).toHaveClass(/modal-action-icon/);
  await expect(matrixFooterClose).toHaveAttribute('title', 'Cerrar Matriz completa');
  await expect(matrixFooterClose).toHaveText('');
  await expect(matrixFooterClose.locator('app-action-icon')).toHaveCount(1);
  await expect(matrixFooterClose.locator('app-action-icon')).toHaveAttribute('action', 'exit');
  await expect(modalMatriz.locator('.modal-header-institutional button[aria-label*="Cerrar"] app-action-icon'))
    .toHaveAttribute('action', 'close');
  const matrixFooterCloseBox = await matrixFooterClose.boundingBox();
  expect(matrixFooterCloseBox?.width).toBeGreaterThanOrEqual(44);
  expect(matrixFooterCloseBox?.height).toBeGreaterThanOrEqual(44);
  const view = modalMatriz.locator('[data-matrix-view="complete"]');
  const detail = view.locator('[data-dynamic-evaluation-detail]');
  await expect(detail).toBeVisible();
  await expect(detail.locator('[data-dynamic-section]')).toHaveCount(dynamicProjection.totalSecciones);
  const fields = detail.locator('[data-dynamic-field]');
  await expect(fields).toHaveCount(dynamicProjection.totalCampos);
  await expect(fields.evaluateAll(items => items.map(item => item.getAttribute('data-dynamic-field')))).resolves.toEqual(
    dynamicSections.flatMap(section => section.campos.map(field => field.clave))
  );
  for (const section of dynamicSections) {
    await expect(detail.locator(`[data-dynamic-section="${section.seccionId}"]`))
      .toContainText(`${section.orden}. ${section.titulo}`);
  }
  await expect(detail.locator('[data-dynamic-field="controles_preventivo"]')).toContainText('Control preventivo UAT');
  await expect(detail.locator('[data-dynamic-field="controles_preventivo"]')).toContainText('Segundo control preventivo UAT');
  await expect(detail.locator('[data-dynamic-field="respuesta_riesgo"]')).toContainText('Mitigar');
  await expect(detail.locator('[data-dynamic-field="senales_alerta"]')).toContainText('Alerta UAT 2');
  await expect(detail.locator('[data-dynamic-field="estado_riesgo"]')).toContainText('ALTO');
  await expect(detail.locator('[data-dynamic-field="observaciones_area"]')).toContainText('Área fixture');
  await expect(detail.locator('[data-dynamic-field="observaciones_ugr"]')).toContainText('UGR fixture');
  for (const field of await fields.all()) await expect(field.locator('[aria-readonly="true"]')).toBeVisible();
  const persistedCalculations = detail.locator('[data-dynamic-calculations]');
  await expect(persistedCalculations).toBeVisible();
  const persistedCalculationEntries = persistedCalculations.locator('dl > div');
  await expect(persistedCalculationEntries).toHaveCount(calculationKeys.length);
  for (let index = 0; index < calculationKeys.length; index++) {
    const key = calculationKeys[index];
    const entry = persistedCalculationEntries.nth(index);
    await expect(entry.locator('dt')).toBeVisible();
    await expect(entry.locator('dt')).not.toHaveText(key);
    await expect(entry).not.toContainText(key);
    await expect(entry.locator('dd')).toHaveText(expectedAuxiliaryValues[index]);
    await expect(detail.locator(`[data-dynamic-field="${key}"]`)).toContainText(expectedAuxiliaryValues[index]);
  }
  await expect(detail.locator('[data-matrix-field], [data-matrix-block], [data-matrix-field-definition]')).toHaveCount(0);

  const matrixView = page.locator('[data-matrix-view="complete"]');
  await page.setViewportSize({ width: 1280, height: 900 });
  await fields.first().scrollIntoViewIfNeeded();
  await page.screenshot({ path: 'test-results/dynamic-form-first-section-desktop-1280x900.png' });
  await fields.last().scrollIntoViewIfNeeded();
  await page.screenshot({ path: 'test-results/dynamic-form-last-section-desktop-1280x900.png' });
  await page.setViewportSize({ width: 390, height: 844 });
  const backdrop = page.locator('button[aria-label="Cerrar menú lateral"]');
  if (await backdrop.count() > 0) {
    await backdrop.dispatchEvent('click');
    await page.waitForTimeout(300);
  }
  expect(await matrixView.evaluate(element => element.scrollWidth <= element.clientWidth)).toBeTruthy();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBeTruthy();
  await fields.first().scrollIntoViewIfNeeded();
  await page.screenshot({ path: 'test-results/dynamic-form-first-section-mobile-390x844.png' });
  await fields.last().scrollIntoViewIfNeeded();
  await page.screenshot({ path: 'test-results/dynamic-form-last-section-mobile-390x844.png' });
  await page.setViewportSize({ width: 1280, height: 900 });

  await modalMatriz.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();
  await expect(modalMatriz).toBeHidden();
  await page.getByRole('button', { name: 'Ver Matriz completa' }).first().click();
  await expect(modalMatriz.locator('[data-dynamic-evaluation-detail] [data-dynamic-section]')).toHaveCount(dynamicProjection.totalSecciones);
  await expect(modalMatriz.locator('[data-matrix-field], [data-matrix-block]')).toHaveCount(0);
  await modalMatriz.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();
  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
  expect(requestFailures).toHaveLength(0);
  expect(unexpectedHttpErrors).toHaveLength(0);
  expect(familiaUnoRequests).toHaveLength(0);
  await expect(page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i })).toHaveAttribute('aria-selected', 'true');

  await page.getByRole('tab', { name: 'Evaluaciones', exact: true }).click();
  await expect(evaluationHeader).toBeVisible();
  await expect(evaluationHeader).toContainText('Evaluación');
  await expect(page.locator('#panel-evaluaciones [aria-label="Ver Matriz completa"]')).toHaveCount(0);
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  await expect(page.getByRole('button', { name: 'Ver Matriz completa' })).toHaveCount(1);
  await expect(page.getByRole('heading', { name: /Evaluaciones Consolidadas|Evaluaciones de Riesgo Consolidadas|Matriz Consolidada/i })).toBeVisible();
});

test('Configuración de cálculo muestra referencias institucionales F01, F15 y F34 desde el API en modo lectura', async ({ page }) => {
  const formulas = [
    { id: 1, codigo: 'F01_VALOR_RIESGO_INHERENTE', nombre: 'F01_VALOR_RIESGO_INHERENTE', estado: 'ACTIVE', versionRow: 1, referenciaInstitucional: { numero: 1, targetField: 'valor_riesgo_inherente', sourceCell: 'Matriz Consolidada!L2', excelColumn: 'L' } },
    { id: 15, codigo: 'F15_FRECUENCIA_RESIDUAL_AUX', nombre: 'F15_FRECUENCIA_RESIDUAL_AUX', estado: 'ACTIVE', versionRow: 1, referenciaInstitucional: { numero: 15, targetField: 'frecuencia_residual_aux', sourceCell: 'Matriz Consolidada!AX2', excelColumn: 'AX' } },
    { id: 34, codigo: 'F34_DIFERENCIA_VRI_VRR', nombre: 'F34_DIFERENCIA_VRI_VRR', estado: 'ACTIVE', versionRow: 1, referenciaInstitucional: { numero: 34, targetField: 'diferencia_vri_vrr', sourceCell: 'Matriz Consolidada!BQ2', excelColumn: 'BQ' } }
  ];
  const mutations: string[] = [];
  await page.route('**/api/matrices-riesgos/configuracion-calculo/**', async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (request.method() !== 'GET') mutations.push(`${request.method()} ${path}`);
    let datos: unknown = [];
    if (path.endsWith('/formulas')) datos = formulas;
    else if (path.endsWith('/funciones') || path.endsWith('/parametros')) datos = [];
    else if (/\/formulas\/\d+\/(versiones|usos)$/.test(path)) datos = [];
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
  });
  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  page.on('console', message => { if (message.type() === 'error') consoleErrors.push(message.text()); });
  page.on('pageerror', error => pageErrors.push(error.message));

  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Configuración de cálculo' }).click();
  await expect(page.getByRole('heading', { name: 'Configuración de cálculo' })).toBeVisible();
  for (const expected of [
    { buttonName: 'Valor del riesgo inherente', code: formulas[0].codigo, label: 'Valor del Riesgo Inherente', column: 'L' },
    { buttonName: 'Frecuencia residual auxiliar', code: formulas[1].codigo, label: 'Frecuencia Residual (AUX)', column: 'AX' },
    { buttonName: 'Diferencia entre el VRI-VRR', code: formulas[2].codigo, label: 'VRI-VRR', column: 'BQ' }
  ]) {
    await page.getByRole('button', { name: new RegExp(expected.buttonName) }).click();
    const reference = page.locator('[data-institutional-formula-reference]');
    await expect(reference).toBeVisible();
    await expect(reference).toContainText('Campo de la matriz');
    await expect(reference).toContainText(expected.label);
    await expect(reference).not.toContainText(`Columna ${expected.column}`);
    await expect(reference).not.toContainText(`Matriz Consolidada!${expected.column}2`);
    await expect(reference).not.toContainText(expected.code);
    await expect(reference.locator('input, textarea, select')).toHaveCount(0);
  }
  expect(mutations).toHaveLength(0);
  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
});

test('P06-R7 oculta códigos técnicos y mantiene los filtros consolidados dentro del viewport', async ({ page }) => {
  const familyName = 'Matriz Institucional de Evaluación Integral de Riesgos';
  const technicalFamilyCode = 'FAM_RIESGO_INSTITUCIONAL_INTERNA';
  const technicalVersionCode = 'MATRIZ_RIESGOS_INSTITUCIONAL_VERSION_03';
  await page.route('**/api/matrices-riesgos/evaluaciones/consolidadas*', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: {
      items: [{
        evaId: 9601, evaRiesgoId: 7, riesgoCodigo: 'R-007', riesgoNombre: 'Riesgo de prueba visual',
        familiaId: 41, familiaCodigo: technicalFamilyCode, familiaNombre: familyName,
        familiaActiva: true, familiaArchivada: false,
        evaVersionId: 301, versionCodigo: technicalVersionCode, versionNumero: 3,
        versionEtiqueta: 'v3', versionEstado: 'PUBLISHED', versionVigente: true,
        registradorId: 27, registradorNombre: 'Registrador de prueba', registradorEmail: 'uat@ihss.local',
        estado: 'APROBADA', fechaRegistro: '2026-12-17T12:00:00Z', tieneProyeccion: true
      }],
      pagina: 1, registrosPorPagina: 10, totalEvaluaciones: 1, totalRiesgos: 1,
      totalRegistros: 1, totalPaginas: 1, modoAplicado: 'PREDETERMINADA',
      familiaResueltaId: 41, familiaResueltaCodigo: technicalFamilyCode,
      familiaResueltaNombre: familyName, sinFamiliaPredeterminada: false,
      versionResueltaId: null,
      opciones: {
        familias: [
          { familiaId: 41, codigo: technicalFamilyCode, nombre: familyName, activa: true, archivada: false, predeterminada: true, totalEvaluaciones: 1 },
          { familiaId: 42, codigo: 'FAM_RIESGO_SECUNDARIA_INTERNA', nombre: 'Matriz Complementaria', activa: true, archivada: false, predeterminada: false, totalEvaluaciones: 0 }
        ],
        versiones: [
          { verId: 301, familiaId: 41, codigo: technicalVersionCode, versionNumero: 3, versionEtiqueta: 'v3', estado: 'PUBLISHED', vigente: true, totalEvaluaciones: 1 },
          { verId: 300, familiaId: 41, codigo: 'MATRIZ_RIESGOS_INSTITUCIONAL_VERSION_02', versionNumero: 2, versionEtiqueta: 'v2', estado: 'RETIRED', vigente: false, totalEvaluaciones: 0 }
        ],
        registradores: [{ registradorId: 27, nombre: 'Registrador de prueba', email: 'uat@ihss.local', totalEvaluaciones: 1 }]
      }
    } })
  }));

  await page.goto('/matrices-riesgos');
  await page.getByRole('tab', { name: /Evaluaciones consolidadas/i }).click();
  await expect(page.locator('#panel-consolidado tbody tr[data-evaluacion-id="9601"]')).toBeVisible();

  const panel = page.locator('#panel-consolidado');
  const familySelect = panel.locator('#consolidado-familia');
  const versionSelect = panel.locator('#consolidado-version');
  await expect(page.locator('[data-kpi-card="selected-matrix"]')).toContainText('Matriz seleccionada');
  await expect(page.locator('[data-kpi="contexto-consolidado"]')).toHaveText(familyName);
  await expect(familySelect).toHaveValue('41');
  await expect(versionSelect.locator('option[value="301"]')).toHaveText('v3');
  await expect(versionSelect.locator('option[value="300"]')).toHaveText('v2 · Histórica');
  await expect(panel).not.toContainText(technicalFamilyCode);
  await expect(panel).not.toContainText(technicalVersionCode);

  await panel.locator('#consolidado-modo').selectOption('FAMILIA');
  await expect(familySelect).toBeEnabled();
  await expect(familySelect.locator('option[value="41"]')).toHaveText(familyName);
  await expect(familySelect.locator('option[value="42"]')).toHaveText('Matriz Complementaria');
  await expect(panel.locator('[data-consolidado-filter-actions] button[aria-label="Consultar evaluaciones consolidadas"]')).toBeVisible();
  await expect(panel.locator('[data-consolidado-filter-actions] button[aria-label="Restablecer filtros del consolidado"]')).toBeVisible();
  await expect(panel.locator('[data-consolidado-filter-actions] button[aria-label="Restablecer filtros del consolidado"]')).toHaveAttribute('title', 'Restablecer filtros del consolidado');

  // CSS viewport equivalences exercise 125%/150% desktop zoom without changing the owner's browser session.
  const viewports = [
    { width: 1366, height: 900 }, { width: 1280, height: 900 },
    { width: 1024, height: 768 }, { width: 390, height: 844 },
    { width: 1093, height: 720 }, { width: 911, height: 720 },
    { width: 853, height: 720 }, { width: 819, height: 680 },
    { width: 1536, height: 900 }, { width: 1600, height: 900 }
  ];
  for (const viewport of viewports) {
    await page.setViewportSize(viewport);
    const geometry = await panel.evaluate(element => {
      const filter = element.querySelector('[data-ui-filter-block="consolidado"]');
      const grid = element.querySelector('[data-consolidado-filter-grid]');
      const actions = element.querySelector('[data-consolidado-filter-actions]');
      if (!filter || !grid || !actions) throw new Error('No se encontraron los contenedores de filtros R7');
      const rect = (target: Element) => {
        const bounds = target.getBoundingClientRect();
        return { left: bounds.left, right: bounds.right, width: bounds.width, clientWidth: target.clientWidth, scrollWidth: target.scrollWidth };
      };
      return { filter: rect(filter), grid: rect(grid), actions: rect(actions), buttons: Array.from(actions.querySelectorAll('button')).map(rect) };
    });
    expect(geometry.filter.scrollWidth, `desborde interno del filtro en ${viewport.width}px`).toBeLessThanOrEqual(geometry.filter.clientWidth + 1);
    expect(geometry.grid.right, `la cuadrícula excede el filtro en ${viewport.width}px`).toBeLessThanOrEqual(geometry.filter.right + 1);
    expect(geometry.actions.scrollWidth, `desborde de acciones en ${viewport.width}px`).toBeLessThanOrEqual(geometry.actions.clientWidth + 1);
    for (const button of geometry.buttons) {
      expect(button.left, `botón fuera del bloque en ${viewport.width}px`).toBeGreaterThanOrEqual(geometry.actions.left - 1);
      expect(button.right, `botón fuera del bloque en ${viewport.width}px`).toBeLessThanOrEqual(geometry.actions.right + 1);
    }
    const consultButton = panel.locator('[data-consolidado-filter-actions] button[aria-label="Consultar evaluaciones consolidadas"]');
    const resetButton = panel.locator('[data-consolidado-filter-actions] button[aria-label="Restablecer filtros del consolidado"]');
    await expect(consultButton).toHaveText('', { timeout: 1000 });
    await expect(resetButton).toHaveText('', { timeout: 1000 });
    await expect(consultButton).toHaveAttribute('aria-label', 'Consultar evaluaciones consolidadas');
    await expect(resetButton).toHaveAttribute('aria-label', 'Restablecer filtros del consolidado');
  }
});

test('Configuracion de calculo conserva un 422 en el feedback local sin contaminar el shell', async ({ page }) => {
  expectHttpStatuses(422);
  for (const path of [
    '/api/matrices-riesgos/configuracion-calculo/funciones',
    '/api/matrices-riesgos/configuracion-calculo/parametros',
    '/api/matrices-riesgos/metodologia/vigente',
  ]) {
    await page.route(url => url.pathname === path, route => route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, datos: [] }),
    }));
  }
  const supportingReads = [
    page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === '/api/matrices-riesgos/configuracion-calculo/funciones'),
    page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === '/api/matrices-riesgos/configuracion-calculo/parametros'),
    page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === '/api/matrices-riesgos/metodologia/vigente'),
  ];
  const supportingReadsPromise = Promise.all(supportingReads);
  await page.route(url => url.pathname === '/api/matrices-riesgos/configuracion-calculo/formulas', async route => {
    await supportingReadsPromise;
    return route.fulfill({
      status: 422,
      contentType: 'application/json',
      body: JSON.stringify({ success: false, mensaje: 'Error local P0-A 422.' })
    });
  });

  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: /Configuraci.n de c.lculo/ }).click();
  await expect(page.getByRole('heading', { name: /Configuraci.n de c.lculo/ })).toBeVisible();
  await expect(page.getByRole('alert')).toContainText('Error local P0-A 422.');
  await expect(page.locator('[data-global-http-error]')).toHaveCount(0);
  await expect(page).toHaveURL(/\/matrices-riesgos/);
  expect((await supportingReadsPromise).map(response => response.status())).toEqual([200, 200, 200]);
});

test('Matriz completa adopta el tema azul y rojo en el mismo modal sin cambios de template', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto('/matrices-riesgos');
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  await page.getByRole('button', { name: 'Ver Matriz completa' }).first().click();
  const modal = page.locator('[data-matrix-modal="complete"]');
  const header = modal.locator('.modal-header-institutional');
  const footer = modal.locator('.modal-footer-institutional');
  await expect(modal).toBeVisible();

  const aplicar = async (primary: string, accent: string) => {
    const theme = createSystemTheme(primary, accent);
    await page.evaluate(properties => {
      for (const [name, value] of Object.entries(properties)) document.documentElement.style.setProperty(name, value);
    }, theme.properties);
  };
  await aplicar('#1e3a8a', '#1d4ed8');
  const azul = await header.evaluate(element => getComputedStyle(element).backgroundImage);
  expect(azul).toContain('rgb(30, 58, 138)');

  const artifactDir = process.env.RL_MODAL_ARTIFACT_DIR ?? process.env.RL_BLOCK9_ARTIFACT_DIR;
  if (artifactDir) {
    await mkdir(artifactDir, { recursive: true });
    await modal.screenshot({ path: join(artifactDir, 'matriz-completa-theme-blue.png') });
  }
  await aplicar('#991b1b', '#dc2626');
  const rojo = await header.evaluate(element => getComputedStyle(element).backgroundImage);
  expect(rojo).not.toBe(azul);
  expect(rojo).toContain('rgb(153, 27, 27)');
  expect(await footer.evaluate(element => getComputedStyle(element).backgroundImage)).toContain('rgb(153, 27, 27)');
  if (artifactDir) await modal.screenshot({ path: join(artifactDir, 'matriz-completa-theme-red.png') });

  await page.setViewportSize({ width: 390, height: 844 });
  const dimensions = await page.evaluate(() => ({
    viewport: document.documentElement.clientWidth,
    document: document.documentElement.scrollWidth,
    card: document.querySelector('[data-matrix-modal="complete"] .modal-container-card')?.getBoundingClientRect().width ?? 0
  }));
  expect(dimensions.document).toBeLessThanOrEqual(dimensions.viewport);
  expect(dimensions.card).toBeLessThanOrEqual(390);
  if (artifactDir) await modal.screenshot({ path: join(artifactDir, 'matriz-completa-theme-red-mobile.png') });

  for (const viewport of [
    { width: 1366, height: 768 },
    { width: 1440, height: 900 },
    { width: 1536, height: 864 },
    { width: 1920, height: 1080 },
    { width: 2560, height: 1440 }
  ]) {
    await page.setViewportSize(viewport);
    await expect.poll(async () => await modal.locator('.modal-container-card').evaluate(element => element.getBoundingClientRect().height))
      .toBeLessThanOrEqual(viewport.height);
    const layout = await page.evaluate(() => {
      const dialog = document.querySelector('[data-matrix-modal="complete"] .modal-container-card');
      const headerRegion = document.querySelector('[data-matrix-modal="complete"] .modal-header-institutional');
      const footerRegion = document.querySelector('[data-matrix-modal="complete"] .modal-footer-institutional');
      const rect = (element: Element | null) => element?.getBoundingClientRect();
      return {
        viewportHeight: window.innerHeight,
        viewportWidth: document.documentElement.clientWidth,
        pageWidth: document.documentElement.scrollWidth,
        cssViewportHeight: getComputedStyle(document.documentElement).height,
        dialog: rect(dialog),
        dialogHeight: dialog ? getComputedStyle(dialog).height : null,
        dialogMaxHeight: dialog ? getComputedStyle(dialog).maxHeight : null,
        header: rect(headerRegion),
        footer: rect(footerRegion)
      };
    });
    expect(layout.pageWidth).toBeLessThanOrEqual(layout.viewportWidth);
    expect(layout.dialog).toBeTruthy();
    expect(layout.header).toBeTruthy();
    expect(layout.footer).toBeTruthy();
    expect(layout.dialog!.height, JSON.stringify(layout)).toBeLessThanOrEqual(layout.viewportHeight);
    expect(layout.header!.top).toBeGreaterThanOrEqual(0);
    await expect.poll(async () => {
      const footerBottom = await modal.locator('.modal-footer-institutional').evaluate(element => element.getBoundingClientRect().bottom);
      return footerBottom <= viewport.height;
    }).toBe(true);
  }
});

test('Consolidado muestra todos los estados y abre una matriz BORRADOR por su evaluación', async ({ page }) => {
  await preparar(page);
  const rows = [
    { riesgoId: 7, evaluacionId: 20, codigoRiesgo: 'R-007', areaPrincipal: null, duenoRiesgo: null, vri: null, nivelInherente: null, vrr: null, nivelResidual: null, respuestaRiesgo: null, estadoEvaluacion: 'BORRADOR', versionFormularioId: 10, fechaEvaluacion: null },
    { riesgoId: 7, evaluacionId: 21, codigoRiesgo: 'R-007', areaPrincipal: 'Área', duenoRiesgo: 'Responsable', vri: 7, nivelInherente: 'MEDIO', vrr: 4, nivelResidual: 'BAJO', respuestaRiesgo: 'Mitigar', estadoEvaluacion: 'EN_REVISION', versionFormularioId: 10, fechaEvaluacion: '2026-08-07T12:00:00Z' },
    { riesgoId: 7, evaluacionId: 22, codigoRiesgo: 'R-007', areaPrincipal: 'Área', duenoRiesgo: 'Responsable', vri: 7, nivelInherente: 'MEDIO', vrr: 4, nivelResidual: 'BAJO', respuestaRiesgo: 'Mitigar', estadoEvaluacion: 'APROBADA', versionFormularioId: 10, fechaEvaluacion: '2026-08-07T12:00:00Z' },
    { riesgoId: 7, evaluacionId: 23, codigoRiesgo: 'R-007', areaPrincipal: 'Área', duenoRiesgo: 'Responsable', vri: 7, nivelInherente: 'MEDIO', vrr: 4, nivelResidual: 'BAJO', respuestaRiesgo: 'Mitigar', estadoEvaluacion: 'RECHAZADA', versionFormularioId: 10, fechaEvaluacion: '2026-08-07T12:00:00Z' },
    { riesgoId: 7, evaluacionId: 24, codigoRiesgo: 'R-007', areaPrincipal: 'Área', duenoRiesgo: 'Responsable', vri: 7, nivelInherente: 'MEDIO', vrr: 4, nivelResidual: 'BAJO', respuestaRiesgo: 'Mitigar', estadoEvaluacion: 'CERRADA', versionFormularioId: 10, fechaEvaluacion: '2026-08-07T12:00:00Z' }
  ];
  await page.route('**/api/matrices-riesgos/evaluaciones/consolidadas*', async route => {
    const state = new URL(route.request().url()).searchParams.get('estado');
    const filtered = state ? rows.filter(row => row.estadoEvaluacion === state) : rows;
    const items = filtered.map(row => ({
      evaId: row.evaluacionId,
      evaRiesgoId: row.riesgoId,
      riesgoCodigo: row.codigoRiesgo,
      riesgoNombre: 'Riesgo UAT',
      familiaId: 1,
      familiaCodigo: 'MATRIZ_RIESGOS_LAFT',
      familiaNombre: 'Matriz LAFT',
      familiaActiva: true,
      familiaArchivada: false,
      evaVersionId: row.versionFormularioId,
      versionCodigo: 'MP01',
      versionNumero: 1,
      versionEtiqueta: 'v1',
      versionEstado: 'PUBLISHED',
      versionVigente: true,
      registradorId: 27,
      registradorNombre: row.duenoRiesgo,
      registradorEmail: 'uat@ihss.local',
      estado: row.estadoEvaluacion,
      fechaRegistro: row.fechaEvaluacion,
      tieneProyeccion: true
    }));
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        datos: {
          items,
          pagina: 1,
          registrosPorPagina: 10,
          totalEvaluaciones: items.length,
          totalRiesgos: items.length ? 1 : 0,
          totalRegistros: items.length,
          totalPaginas: items.length ? 1 : 0,
          modoAplicado: 'PREDETERMINADA',
          familiaResueltaId: 1,
          familiaResueltaCodigo: 'MATRIZ_RIESGOS_LAFT',
          familiaResueltaNombre: 'Matriz LAFT',
          sinFamiliaPredeterminada: false,
          versionResueltaId: null,
          opciones: { familias: [], versiones: [], registradores: [] }
        }
      })
    });
  });
  await page.route('**/api/matrices-riesgos/consolidado/paginado*', async route => {
    const state = new URL(route.request().url()).searchParams.get('estadoEvaluacion');
    const items = state ? rows.filter(row => row.estadoEvaluacion === state) : rows;
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: { items, pagina: 1, tamanoPagina: 10, totalRegistros: items.length, totalPaginas: items.length ? 1 : 0, totales: { totalRiesgos: 1, totalConEvaluacionOficial: 1, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 } } }) });
  });

  await page.goto('/matrices-riesgos');
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  const tableRows = page.locator('#panel-consolidado tbody tr');
  await expect(tableRows).toHaveCount(5);
  for (const status of ['Borrador', 'En revisión', 'Aprobada', 'Rechazada', 'Cerrada']) await expect(page.locator('#panel-consolidado tbody')).toContainText(status);
  await expect(page.locator('[data-kpi="matrices-registradas"]')).toHaveText('5');

  await page.getByLabel('Estado', { exact: true }).selectOption('BORRADOR');
  await expect(tableRows).toHaveCount(1);
  await expect(tableRows.first()).toContainText('Borrador');
  await page.getByRole('button', { name: 'Ver Matriz completa' }).click();
  await expect(page.locator('[data-matrix-modal="complete"]')).toBeVisible();
});

test('Bloque 6 guarda observaciones por capability y las rehidrata desde el GET posterior', async ({ page }) => {
  test.setTimeout(60000);
  const serverBlock = {
    senalesAlerta: [], estadoRiesgo: 'ALTO', controles: [],
    observacionesArea: 'Área inicial', observacionesUgr: 'UGR inicial',
    puedeEditarObservacionesArea: true, puedeEditarObservacionesUgr: true
  };
  const writes: { path: string; texto: string }[] = [];
  let reads = 0;
  await page.route('**/api/matrices-riesgos/monitoreo/evaluaciones/20/bloque6', async route => {
    if (route.request().method() === 'GET') {
      reads++;
      await route.fulfill({ json: { success: true, datos: { ...serverBlock } } });
      return;
    }
    await route.fallback();
  });
  await page.route('**/api/matrices-riesgos/evaluaciones?*', route => route.fulfill({ json: { success: true, datos: {
    items: [{ evaId: 20, evaRiesgoId: 7, riesgoCodigo: 'R-007', riesgoNombre: 'Riesgo UAT', estado: 'APROBADA', fechaEval: '2026-08-07T12:00:00Z' }],
    pagina: 1, registrosPorPagina: 200, totalRegistros: 1, totalPaginas: 1,
  } } }));
  await page.route('**/api/matrices-riesgos/monitoreo/resumen', route => route.fulfill({ json: { success: true, datos: {
    fechaGeneracion: '2026-08-07T12:00:00Z', riesgosActivos: 1, evaluacionesActivas: 1, evaluacionesAprobadas: 1,
    riesgosAltoCritico: 0, alertasActivas: 0, planesAbiertos: 0, actividadesVencidas: 0, automonitoreosUltimos30Dias: 0,
  } } }));
  await page.route('**/api/matrices-riesgos/monitoreo/evaluaciones/20/alertas', route => route.fulfill({ json: { success: true, datos: [] } }));
  await page.route('**/api/matrices-riesgos/monitoreo/evaluaciones/20/automonitoreo', route => route.fulfill({ json: { success: true, datos: [] } }));
  await page.route('**/api/matrices-riesgos/monitoreo/evaluaciones/20/observaciones/**', async route => {
    const path = new URL(route.request().url()).pathname;
    const payload = route.request().postDataJSON() as { texto: string };
    writes.push({ path, texto: payload.texto });
    if (path.endsWith('/area')) serverBlock.observacionesArea = payload.texto;
    if (path.endsWith('/ugr')) serverBlock.observacionesUgr = payload.texto;
    await route.fulfill({ json: { success: true, mensaje: 'Observación actualizada.' } });
  });

  await page.route('**/api/matrices-riesgos/consolidado/paginado*', route => route.fulfill({ json: { success: true, datos: {
    items: [{ riesgoId: 7, evaluacionId: 20, codigoRiesgo: 'R-007', areaPrincipal: 'Cumplimiento', duenoRiesgo: 'Responsable UAT', vri: 7, nivelInherente: 'Riesgo moderado', vrr: 4, nivelResidual: 'Riesgo bajo', respuestaRiesgo: 'Mitigar', estadoEvaluacion: 'APROBADA', versionFormularioId: 10, fechaEvaluacion: '2026-08-07T12:00:00Z' }],
    pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1,
    totales: { totalRiesgos: 1, totalConEvaluacionOficial: 1, totalSinEvaluacionOficial: 0, totalAltoCritico: 0 }
  } } }));
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Monitoreo', exact: true }).click();
  const evaluationSelector = page.getByRole('combobox', { name: 'Evaluación' });
  await evaluationSelector.click();
  await page.getByRole('option', { name: 'Evaluación ID: 20 · Riesgo ID: 7 · Aprobada', exact: true }).click();
  const area = page.getByRole('textbox', { name: 'Observaciones del Área' });
  await expect(area).toHaveValue('Área inicial');
  await area.fill('Área persistida por capability');
  const guardarArea = page.getByRole('button', { name: 'Guardar Observaciones del Área' });
  const areaReload = page.waitForResponse(response => response.url().includes('/bloque6') && response.request().method() === 'GET');
  await guardarArea.click();
  await confirmarAccionInstitucional(page, 'Guardar observaciones');
  await areaReload;
  await aceptarNotificacionInstitucional(page, 'Operación completada');
  await expect(guardarArea).toBeEnabled();
  await expect(area).toHaveValue('Área persistida por capability');
  await expect(page.getByRole('textbox', { name: 'Observaciones UGR' })).toHaveValue('UGR inicial');

  const ugr = page.getByRole('textbox', { name: 'Observaciones UGR' });
  await ugr.fill('UGR persistida por capability');
  const guardarUgr = page.getByRole('button', { name: 'Guardar Observaciones UGR' });
  await expect(guardarUgr).toBeEnabled();
  const ugrReload = page.waitForResponse(response => response.url().includes('/bloque6') && response.request().method() === 'GET');
  await guardarUgr.click();
  await confirmarAccionInstitucional(page, 'Guardar observaciones');
  await ugrReload;
  await aceptarNotificacionInstitucional(page, 'Operación completada');
  await expect(guardarUgr).toBeEnabled();
  await expect(ugr).toHaveValue('UGR persistida por capability');
  await expect(page.getByRole('textbox', { name: 'Observaciones del Área' })).toHaveValue('Área persistida por capability');
  expect(writes.map(write => write.path.split('/').at(-1))).toEqual(['area', 'ugr']);
  expect(reads).toBeGreaterThanOrEqual(3);

  await page.reload();
  await page.getByRole('button', { name: 'Monitoreo', exact: true }).click();
  await page.getByRole('combobox', { name: 'Evaluación' }).click();
  await page.getByRole('option', { name: 'Evaluación ID: 20 · Riesgo ID: 7 · Aprobada', exact: true }).click();
  await expect(page.getByRole('textbox', { name: 'Observaciones del Área' })).toHaveValue('Área persistida por capability');
  await expect(page.getByRole('textbox', { name: 'Observaciones UGR' })).toHaveValue('UGR persistida por capability');
});

test('selectores operativos quedan dentro del viewport con scroll interno y posición adaptable', async ({ page }) => {
  const items = Array.from({ length: 80 }, (_, index) => ({
    evaId: index + 1,
    evaRiesgoId: 100 + index,
    riesgoCodigo: 'R-' + String(index + 1).padStart(3, '0'),
    riesgoNombre: 'Riesgo operativo ' + (index + 1),
    evaVersionId: 10,
    versionCodigo: 'MATRIZ_RIESGOS_LAFT_V1',
    versionNumero: 1,
    estado: 'BORRADOR',
    vri: 7,
    vrr: 4,
    nivelResidual: 'MEDIO',
    fechaEval: '2026-08-07T12:00:00Z'
  }));

  await page.route('**/api/matrices-riesgos/evaluaciones**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.includes('/estados')) {
      return route.fallback();
    }
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        datos: { items, pagina: 1, registrosPorPagina: 200, totalRegistros: items.length, totalPaginas: 1 }
      })
    });
  });

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto('/matrices-riesgos');

  for (const vista of ['Mitigación', 'Monitoreo']) {
    await page.getByRole('button', { name: vista, exact: true }).click();
    const combo = page.getByRole('combobox', { name: 'Evaluación', exact: true });
    await combo.click();

    const panel = page.locator('[data-ui-bounded-select-panel]');
    const scroll = panel.locator('[data-ui-bounded-select-scroll]');
    await expect(panel).toBeVisible();

    const comboBox = await combo.boundingBox();
    const panelBox = await panel.boundingBox();
    expect(comboBox).not.toBeNull();
    expect(panelBox).not.toBeNull();
    if (!comboBox || !panelBox) throw new Error('No se pudo medir el selector operativo.');

    const viewport = page.viewportSize();
    expect(viewport).not.toBeNull();
    if (!viewport) throw new Error('El viewport del browser no está disponible.');
    expect(panelBox.x).toBeGreaterThanOrEqual(0);
    expect(panelBox.x + panelBox.width).toBeLessThanOrEqual(viewport.width);
    expect(panelBox.y).toBeGreaterThanOrEqual(0);
    expect(panelBox.y + panelBox.height).toBeLessThanOrEqual(viewport.height);
    expect(await panel.evaluate(element => getComputedStyle(element).position)).toBe('fixed');
    const direction = await combo.locator('xpath=..').getAttribute('data-ui-dropdown-direction');
    expect(['up', 'down']).toContain(direction);
    if (direction === 'down') expect(panelBox.y).toBeGreaterThanOrEqual(comboBox.y + comboBox.height - 1);
    else expect(panelBox.y + panelBox.height).toBeLessThanOrEqual(comboBox.y + 1);
    expect(panelBox.height).toBeLessThanOrEqual(320);
    expect(await scroll.evaluate(element => element.scrollHeight > element.clientHeight)).toBe(true);

    await page.keyboard.press('Escape');
    await expect(panel).toBeHidden();
  }
});

test('selector de riesgo contiene opciones largas, usa scroll interno y conserva el ID numérico', async ({ page }) => {
  const risks = Array.from({ length: 40 }, (_, index) => ({
    rieId: 201 + index,
    rieCodigo: `R-${String(index + 1).padStart(3, '0')}`,
    rieNombre: `Riesgo institucional de prueba ${index + 1}: ${'descripción extendida para validar el ajuste del texto y el límite del desplegable '.repeat(3)}`,
    rieDescripcion: 'Fixture de viewport para el selector institucional',
    rieActivo: true,
    rieUsrCreacion: 1,
    rieFechaCreacion: '2026-08-07T12:00:00Z'
  }));
  await page.route('**/api/matrices-riesgos/riesgos/paginado*', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: { items: risks, pagina: 1, tamanoPagina: 200, totalRegistros: risks.length, totalPaginas: 1 } })
  }));
  await page.route('**/api/matrices-riesgos/familias/paginado*', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: { items: [{ famId: 1, famCodigo: 'MATRIZ_RIESGOS_LAFT', famNombre: 'Matriz de riesgos LAFT', famActivo: true, tieneVersionVigente: true }], pagina: 1, tamanoPagina: 200, totalRegistros: 1, totalPaginas: 1 } })
  }));
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Crear nueva evaluación' }).click();
  const modal = page.locator('[data-modal="nueva-evaluacion"]');
  await page.locator('#modal-selector-familia').selectOption('MATRIZ_RIESGOS_LAFT');
  await expect(modal.getByRole('combobox', { name: 'Familia de formulario' })).toBeVisible();
  const combo = modal.getByRole('combobox', { name: 'Riesgo Institucional a Evaluar' });
  await combo.click();

  const panel = modal.locator('[data-ui-bounded-select-panel]');
  const options = panel.locator('[data-ui-bounded-select-scroll]');
  await expect(panel).toBeVisible();
  await expect(options.getByRole('option')).toHaveCount(41);
  const artifactDirectory = process.env.RL_MODAL_ARTIFACT_DIR;
  if (artifactDirectory) {
    await mkdir(artifactDirectory, { recursive: true });
    await modal.screenshot({ path: join(artifactDirectory, 'new-evaluation-long-risk-popup-mobile.png') });
  }
  const geometry = await panel.evaluate(element => {
    const rect = element.getBoundingClientRect();
    const body = element.closest('.modal-body-scrollable')?.getBoundingClientRect();
    return { left: rect.left, right: rect.right, top: rect.top, bottom: rect.bottom, width: rect.width, height: rect.height,
      viewportWidth: window.innerWidth, viewportHeight: window.innerHeight,
      bodyTop: body?.top ?? 0, bodyBottom: body?.bottom ?? window.innerHeight,
      position: getComputedStyle(element).position };
  });
  expect(geometry.left).toBeGreaterThanOrEqual(0);
  expect(geometry.right).toBeLessThanOrEqual(geometry.viewportWidth);
  expect(geometry.top).toBeGreaterThanOrEqual(geometry.bodyTop);
  expect(geometry.bottom).toBeLessThanOrEqual(geometry.bodyBottom);
  expect(geometry.position).toBe('fixed');
  expect(geometry.height).toBeLessThanOrEqual(320);
  expect(await options.evaluate(element => element.scrollHeight > element.clientHeight)).toBe(true);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);

  const anchorBeforeScroll = await combo.boundingBox();
  await modal.locator('.modal-body-scrollable').evaluate(element => { element.scrollTop += 40; });
  await expect.poll(async () => (await combo.boundingBox())?.y ?? Number.POSITIVE_INFINITY)
    .toBeLessThan((anchorBeforeScroll?.y ?? 0) - 5);
  await expect.poll(async () => panel.evaluate(element => {
    const rect = element.getBoundingClientRect();
    const body = element.closest('.modal-body-scrollable')?.getBoundingClientRect();
    return rect.top >= (body?.top ?? 0) && rect.bottom <= (body?.bottom ?? window.innerHeight);
  })).toBe(true);

  await page.setViewportSize({ width: 360, height: 760 });
  await expect.poll(async () => panel.evaluate(element => {
    const rect = element.getBoundingClientRect();
    return rect.right <= window.innerWidth && rect.bottom <= window.innerHeight;
  })).toBe(true);

  await options.evaluate(element => { element.scrollTop = element.scrollHeight; });
  const selectedOption = options.getByRole('option', { name: /^R-040/ });
  await expect(selectedOption).toBeVisible();
  await selectedOption.click();
  await expect(combo).toContainText('R-040');
  await expect(page.locator('#modal-selector-riesgo option:checked')).toContainText('R-040');

  if (artifactDirectory) {
    await modal.screenshot({ path: join(artifactDirectory, 'new-evaluation-long-risk-mobile.png') });
  }

  expect(await combo.evaluate(element => {
    const angular = (window as unknown as { ng?: { getComponent?: (node: Element) => { value?: unknown } | null } }).ng;
    return angular?.getComponent?.(element.closest('app-bounded-select')!)?.value;
  })).toBe(240);

  const compatibleOption = page.locator('#modal-selector-riesgo option').filter({ hasText: /^R-039/ });
  await page.locator('#modal-selector-riesgo').selectOption({ label: (await compatibleOption.textContent())!.trim() });
  await expect(combo).toContainText('R-039');
  expect(await combo.evaluate(element => {
    const angular = (window as unknown as { ng?: { getComponent?: (node: Element) => { value?: unknown } | null } }).ng;
    return angular?.getComponent?.(element.closest('app-bounded-select')!)?.value;
  })).toBe(239);
});

test('Riesgos usa filtro estándar completo y pagina exactamente 10 registros al inicio', async ({ page }) => {
  const consultas: Array<{ tamano: string | null; buscar: string | null; activo: string | null }> = [];

  await page.route('**/api/matrices-riesgos/riesgos/paginado**', route => {
    const url = new URL(route.request().url());
    const tamano = Number(url.searchParams.get('tamanoPagina') || '10');
    const pagina = Number(url.searchParams.get('pagina') || '1');
    consultas.push({
      tamano: url.searchParams.get('tamanoPagina'),
      buscar: url.searchParams.get('buscar'),
      activo: url.searchParams.get('activo')
    });
    const items = Array.from({ length: Math.min(tamano, 37) }, (_, index) => ({
      rieId: index + 1,
      rieCodigo: 'RIESGO-' + String(index + 1).padStart(2, '0'),
      rieNombre: 'Riesgo ' + (index + 1),
      rieDescripcion: 'Registro paginado UAT',
      rieActivo: url.searchParams.get('activo') !== 'false',
      rieUsrCreacion: 1,
      rieFechaCreacion: '2026-08-07T12:00:00Z'
    }));
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        datos: { items, pagina, tamanoPagina: tamano, totalRegistros: 37, totalPaginas: Math.ceil(37 / tamano) }
      })
    });
  });

  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Riesgos', exact: true }).click();

  await expect.poll(() => consultas.filter(c => c.tamano === '10').length).toBeGreaterThan(0);
  const consultaGestion = consultas.find(c => c.tamano === '10')!;
  expect(consultaGestion.tamano).toBe('10');
  await expect(page.getByLabel('Riesgos por página')).toHaveValue('10');
  await expect(page.locator('app-matrices-riesgos-gestion table tbody tr')).toHaveCount(10);

  const filtros = page.locator('[data-ui-filter-block="riesgos"]');
  await expect(filtros).toHaveAttribute('data-ui-filter-standard', 'full');
  await filtros.getByLabel('Buscar', { exact: true }).fill('proveedor');
  await filtros.getByLabel('Estado', { exact: true }).selectOption('INACTIVOS');

  await expect.poll(() => consultas.at(-1)?.activo).toBe('false');
  expect(consultas.at(-1)?.buscar).toBe('proveedor');
});

test('UAT administra un riesgo desde la interfaz integral', async ({ page }) => {
  expectHttpStatuses(400, 422, 409);
  let createPayload: any;
  let updatePayload: any;
  let nextCreateFailure: number | null = null;
  let nextUpdateFailure: number | null = null;
  const registros = [{ ...riesgo }];
  let browserDialogs = 0;
  page.on('dialog', async dialog => {
    browserDialogs++;
    await dialog.dismiss();
  });
  await page.route('**/api/matrices-riesgos/riesgos', async route => {
    const method = route.request().method();
    if (method === 'POST') {
      createPayload = route.request().postDataJSON();
      if (nextCreateFailure !== null) {
        const status = nextCreateFailure;
        nextCreateFailure = null;
        return route.fulfill({ status, contentType: 'application/json', body: JSON.stringify({ mensaje: `Error local HTTP ${status}` }) });
      }
      registros.push({ ...createPayload, rieId: 8, rieUsrCreacion: 1, rieFechaCreacion: '2026-08-08T12:00:00Z' });
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: 8 }) });
    }
    if (method === 'PUT') {
      updatePayload = route.request().postDataJSON();
      const id = Number(new URL(route.request().url()).pathname.split('/').at(-1));
      const index = registros.findIndex(registro => registro.rieId === id);
      if (index >= 0) registros[index] = { ...registros[index], ...updatePayload };
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: true }) });
    }
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: registros }) });
  });

  await page.route('**/api/matrices-riesgos/riesgos/*', async route => {
    if (route.request().method() !== 'PUT') return route.fallback();
    updatePayload = route.request().postDataJSON();
    if (nextUpdateFailure !== null) {
      const status = nextUpdateFailure;
      nextUpdateFailure = null;
      return route.fulfill({ status, contentType: 'application/json', body: JSON.stringify({ mensaje: `Error local HTTP ${status}` }) });
    }
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: true }) });
  });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Riesgos', exact: true }).click();
  await expect(page.locator('#titulo-gestion-riesgos')).toBeVisible();
  await page.getByRole('button', { name: 'Nuevo riesgo' }).click();
  const createModal = page.locator('[data-risk-crud-modal]');
  await expect(createModal).toBeVisible();
  await expect(createModal.locator('.modal-container-card.modal-size-lg')).toBeVisible();
  await expect(createModal.locator('.modal-header-institutional')).toBeVisible();
  await expect(createModal.locator('.modal-footer-institutional button')).toHaveCount(2);
  expect(await page.locator('app-matrices-riesgos-gestion table').evaluate(element => Boolean(element.closest('[inert]')))).toBe(true);
  const artifactDirectory = process.env.RL_MODAL_ARTIFACT_DIR;
  if (artifactDirectory) {
    await mkdir(artifactDirectory, { recursive: true });
    await createModal.screenshot({ path: join(artifactDirectory, 'risk-create-modal.png') });
    await page.screenshot({ path: join(artifactDirectory, 'risk-create-modal-with-table-context.png') });
  }
  const originalViewport = page.viewportSize();
  expect(originalViewport).not.toBeNull();
  const measureRiskModal = async (modal: ReturnType<Page['locator']>, label: string) => {
    const measurements: Array<Record<string, number>> = [];
    for (const viewport of [
      { width: 1366, height: 768 },
      { width: 1440, height: 900 },
      { width: 1536, height: 864 },
      { width: 1920, height: 1080 },
      { width: 390, height: 844 },
    ]) {
      await page.setViewportSize(viewport);
      const measurement = await modal.evaluate(element => {
        const card = element.querySelector('.modal-container-card');
        if (!card) throw new Error('Risk modal card is missing.');
        const probe = document.createElement('div');
        probe.className = 'modal-container-card modal-size-md';
        probe.style.cssText = 'position:fixed;left:-10000px;top:0;visibility:hidden';
        document.body.append(probe);
        const modalRect = card.getBoundingClientRect();
        const mediumRect = probe.getBoundingClientRect();
        const textareaRect = card.querySelector('textarea')?.getBoundingClientRect();
        const headerRect = card.querySelector('header')?.getBoundingClientRect();
        const footerRect = card.querySelector('footer')?.getBoundingClientRect();
        probe.remove();
        return {
          modalWidth: modalRect.width,
          mediumWidth: mediumRect.width,
          textareaWidth: textareaRect?.width ?? 0,
          headerTop: headerRect?.top ?? -1,
          footerBottom: footerRect?.bottom ?? Number.POSITIVE_INFINITY,
          viewportWidth: window.innerWidth,
          viewportHeight: window.innerHeight,
          pageWidth: document.documentElement.scrollWidth,
        };
      });
      expect(measurement.modalWidth).toBeGreaterThan(0);
      expect(measurement.modalWidth).toBeLessThanOrEqual(viewport.width - 20);
      expect(measurement.textareaWidth).toBeGreaterThan(measurement.modalWidth * 0.7);
      expect(measurement.headerTop).toBeGreaterThanOrEqual(0);
      expect(measurement.footerBottom).toBeLessThanOrEqual(viewport.height);
      expect(measurement.pageWidth).toBeLessThanOrEqual(viewport.width);
      if (viewport.width >= 1366) expect(measurement.modalWidth).toBeGreaterThan(measurement.mediumWidth);
      measurements.push(measurement);
    }
    await page.setViewportSize(originalViewport!);
    if (artifactDirectory) {
      await writeFile(join(artifactDirectory, `${label}-geometry.json`), JSON.stringify(measurements, null, 2));
    }
    await test.info().attach(`${label}-geometry.json`, {
      body: Buffer.from(JSON.stringify(measurements, null, 2)),
      contentType: 'application/json',
    });
  };
  await measureRiskModal(createModal, 'create-risk-modal');
  await expect(createModal.locator('button[aria-label="Cancelar formulario de riesgo"]')).toHaveText('');
  await expect(createModal.locator('[data-ui-action="save-risk"]')).toHaveText('');
  await page.locator('#codigo-riesgo').fill('R-008');
  await page.locator('#nombre-riesgo').fill('Riesgo integral UAT');
  await page.locator('#descripcion-riesgo').fill('Creado por prueba UAT');
  await page.getByRole('button', { name: 'Guardar nuevo riesgo', exact: true }).click();
  await confirmarAccionInstitucional(page, 'Crear riesgo');
  await expect.poll(() => createPayload?.rieCodigo).toBe('R-008');
  expect(createPayload).toEqual({ rieCodigo: 'R-008', rieNombre: 'Riesgo integral UAT', rieDescripcion: 'Creado por prueba UAT', rieActivo: true });
  await expect(createModal).toBeHidden();
  await aceptarNotificacionInstitucional(page, 'El riesgo R-008 fue creado correctamente.');
  // Keyboard focus returns to the original trigger after the notification is acknowledged.
  await expect(page.getByRole('button', { name: 'Nuevo riesgo' })).toBeFocused();
  await expect(page.locator('app-matrices-riesgos-gestion table')).toBeVisible();
  await expect(page.locator('app-matrices-riesgos-gestion section > form')).toHaveCount(0);

  const editButton = page.getByRole('button', { name: 'Editar riesgo' }).first();
  await editButton.click();
  const editModal = page.locator('[data-risk-crud-modal]');
  await expect(editModal).toBeVisible();
  if (artifactDirectory) await editModal.screenshot({ path: join(artifactDirectory, 'risk-edit-modal.png') });
  await measureRiskModal(editModal, 'edit-risk-modal');
  await expect(page.locator('#codigo-riesgo')).toHaveValue('R-007');
  await page.locator('#nombre-riesgo').fill('Nombre temporal');
  await page.getByRole('button', { name: 'Cancelar formulario de riesgo' }).click();
  const discardDialog = page.locator('[role="dialog"], [role="alertdialog"]').last();
  await expect(discardDialog).toBeVisible();
  await expect(discardDialog).toHaveClass(/modal-size-md/);
  await expect(discardDialog).toHaveClass(/modal-container-card/);
  const confirmationStyle = await discardDialog.evaluate(element => ({
    headerGradient: getComputedStyle(element.querySelector('.institutional-confirmation__header')!).backgroundImage,
    discardBackground: getComputedStyle(element.querySelector('.swal2-confirm')!).backgroundColor,
    discardColor: getComputedStyle(element.querySelector('.swal2-confirm')!).color
  }));
  expect(confirmationStyle.headerGradient).not.toBe('none');
  expect(confirmationStyle.discardBackground).toBe('rgb(185, 28, 28)');
  expect(confirmationStyle.discardColor).toBe('rgb(255, 255, 255)');
  if (artifactDirectory) await discardDialog.screenshot({ path: join(artifactDirectory, 'risk-unsaved-confirmation.png') });
  await expect(discardDialog.getByRole('button', { name: 'Descartar cambios' })).toBeVisible();
  await expect(discardDialog.getByRole('button', { name: 'Continuar editando' })).toBeVisible();
  await discardDialog.getByRole('button', { name: 'Continuar editando' }).click();
  await expect(editModal).toBeVisible();
  await expect(page.locator('#nombre-riesgo')).toHaveValue('Nombre temporal');

  await page.getByRole('button', { name: 'Cerrar formulario de riesgo' }).click();
  const confirmDiscard = page.locator('[role="dialog"], [role="alertdialog"]').last();
  await expect(confirmDiscard.getByRole('button', { name: 'Descartar cambios' })).toBeVisible();
  await confirmDiscard.getByRole('button', { name: 'Descartar cambios' }).click();
  await expect(editModal).toBeHidden();
  expect(browserDialogs).toBe(0);

  await page.getByRole('button', { name: 'Editar riesgo' }).first().click();
  await page.locator('#nombre-riesgo').fill('Riesgo editado UAT');
  await page.getByRole('button', { name: 'Guardar cambios del riesgo' }).click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await expect.poll(() => updatePayload?.rieNombre).toBe('Riesgo editado UAT');
  await aceptarNotificacionInstitucional(page, 'El riesgo R-007 fue actualizado correctamente.');
  expect(updatePayload).toEqual({ rieCodigo: 'R-007', rieNombre: 'Riesgo editado UAT', rieDescripcion: 'Base UAT', rieActivo: true });
  await expect(editModal).toBeHidden();
  expect(browserDialogs).toBe(0);

  for (const status of [400, 422]) {
    await page.getByRole('button', { name: 'Nuevo riesgo' }).click();
    nextCreateFailure = status;
    await page.locator('#codigo-riesgo').fill(`R-LOCAL-${status}`);
    await page.locator('#nombre-riesgo').fill(`Prueba local ${status}`);
    await page.getByRole('button', { name: 'Guardar nuevo riesgo' }).click();
    await confirmarAccionInstitucional(page, 'Crear riesgo');
    // Save failures are announced once in the form. A second blocking notification
    // would duplicate the alert and expose transport diagnostics to the user.
    await expect(createModal.getByRole('alert')).toHaveText('No se pudo guardar el riesgo.');
    await expect(page.locator('.swal2-popup.institutional-confirmation')).toHaveCount(0);
    await expect(page.locator('[data-global-http-error]')).toHaveCount(0);
    await page.getByRole('button', { name: 'Cancelar formulario de riesgo' }).click();
    const localDiscard = page.locator('[role="dialog"], [role="alertdialog"]').last();
    await localDiscard.getByRole('button', { name: 'Descartar cambios' }).click();
    await expect(createModal).toBeHidden();
  }

  await page.getByRole('button', { name: 'Editar riesgo' }).first().click();
  await page.locator('#nombre-riesgo').fill('Conflicto local de actualización');
  nextUpdateFailure = 409;
  await page.getByRole('button', { name: 'Guardar cambios del riesgo' }).click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await expect(editModal.getByRole('alert')).toHaveText('No se pudo guardar el riesgo.');
  await expect(page.locator('.swal2-popup.institutional-confirmation')).toHaveCount(0);
  await expect(page.locator('[data-global-http-error]')).toHaveCount(0);
  await page.getByRole('button', { name: 'Cancelar formulario de riesgo' }).click();
  const conflictDiscard = page.locator('[role="dialog"], [role="alertdialog"]').last();
  await conflictDiscard.getByRole('button', { name: 'Descartar cambios' }).click();
  await expect(editModal).toBeHidden();
  expect(browserDialogs).toBe(0);
});
test('CRUD de Riesgos mantiene header, contenido y footer en los viewports institucionales', async ({ page }) => {
  const artifactDirectory = process.env.RL_MODAL_ARTIFACT_DIR;
  if (artifactDirectory) await mkdir(artifactDirectory, { recursive: true });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Riesgos', exact: true }).click();
  for (const viewport of [
    { width: 1366, height: 768 },
    { width: 1440, height: 900 },
    { width: 1536, height: 864 },
    { width: 1920, height: 1080 },
    { width: 390, height: 844 }
  ]) {
    await page.setViewportSize(viewport);
    if (viewport.width < 768) {
      const cerrarMenu = page.locator('button[data-ui-control="navigation"][aria-label]');
      if (await cerrarMenu.count()) {
        await cerrarMenu.first().dispatchEvent('click');
        await expect(page.locator('#navegacion-principal')).toHaveClass(/-translate-x-full/);
      }
    }
    await page.getByRole('button', { name: 'Nuevo riesgo' }).click();
    const modal = page.locator('[data-risk-crud-modal]');
    const card = modal.locator('.modal-container-card');
    const header = card.locator('.modal-header-institutional');
    const body = card.locator('.modal-body-scrollable');
    const footer = card.locator('.modal-footer-institutional');
    await expect(header).toBeVisible();
    await expect(footer).toBeVisible();
    await expect(page.locator('#codigo-riesgo')).toBeFocused();
    if (artifactDirectory && viewport.width === 390) {
      await page.screenshot({ path: join(artifactDirectory, 'risk-crud-modal-mobile.png') });
    }
    const bounds = await card.boundingBox();
    expect(bounds).not.toBeNull();
    if (!bounds) throw new Error('Risk CRUD modal bounds are unavailable.');
    expect(bounds.width).toBeLessThanOrEqual(viewport.width);
    expect(bounds.height).toBeLessThanOrEqual(viewport.height);
    expect(await body.evaluate(element => element.scrollWidth <= element.clientWidth)).toBe(true);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
    await footer.getByRole('button', { name: 'Cancelar formulario de riesgo' }).click();
    await expect(modal).toBeHidden();
  }
});
test('preview de exportaciones consolidado conserva el modal dentro del viewport', async ({ page }) => {
  test.setTimeout(120_000);
  // Closing a PDF preview revokes its object URL; the browser may report the in-flight blob viewer as aborted.
  expectRequestFailure({
    method: 'GET',
    protocol: 'blob:',
    errorText: 'net::ERR_ABORTED',
    minCount: 0,
    maxCount: 8,
    reason: 'The test closes up to eight PDF previews after checking their responsive layout.',
  });
  expectRequestFailure({
    method: 'GET',
    path: '/index.html',
    protocol: 'chrome-extension:',
    errorText: 'net::ERR_ABORTED',
    minCount: 0,
    maxCount: 8,
    reason: 'Closing the embedded PDF viewer may cancel its internal document load.',
  });
  const pageErrors: string[] = [];
  page.on('pageerror', error => pageErrors.push(error.stack || error.message));
  for (const viewport of [
    { width: 320, height: 568 },
    { width: 390, height: 844 },
    { width: 375, height: 812 },
    { width: 768, height: 1024 },
    { width: 1024, height: 768 },
    { width: 1280, height: 720 },
    { width: 1366, height: 768 },
    { width: 1536, height: 1024 },
    { width: 1920, height: 1080 }
  ]) {
    await page.setViewportSize(viewport);
    await page.goto('/matrices-riesgos');
    await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
    await page.getByRole('button', { name: 'Generar reporte PDF de la matriz consolidada' }).click();
    const preview = page.locator('[data-report-preview]');
    await expect(preview).toBeVisible();
    const pdfFooter = preview.locator('.modal-footer-institutional');
    const pdfClose = pdfFooter.getByRole('button', { name: 'Cerrar vista previa' });
    const pdfDownload = pdfFooter.getByRole('button', { name: 'Descargar reporte revisado' });
    await expect(pdfFooter.locator('button')).toHaveCount(2);
    for (const [button, title] of [[pdfClose, 'Cerrar vista previa'], [pdfDownload, 'Descargar reporte revisado']] as const) {
      await expect(button).toBeVisible();
      await expect(button).toHaveAttribute('title', title);
      await expect(button).toHaveClass(/modal-action-icon/);
      await expect(button).toHaveText('');
      await expect(button.locator('app-action-icon')).toHaveCount(1);
      const bounds = await button.boundingBox();
      expect(bounds?.width).toBeGreaterThanOrEqual(44);
      expect(bounds?.height).toBeGreaterThanOrEqual(44);
    }
    const box = await preview.locator('.modal-container-card').boundingBox();
    expect(box).not.toBeNull();
    if (!box) throw new Error('No se pudo medir el preview PDF.');
    expect(box.width).toBeLessThanOrEqual(viewport.width);
    expect(box.height).toBeLessThanOrEqual(viewport.height);
    if (viewport.width >= 1024) {
      expect(box.width).toBeGreaterThanOrEqual(Math.min(viewport.width * 0.9, 1510 * 0.9));
    }
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
    await expect.poll(() => preview.locator('iframe[title="Documento PDF en vista previa"]')
      .evaluate(element => (element as HTMLIFrameElement).contentDocument?.readyState ?? 'unavailable'))
      .toBe('complete');
    await pdfClose.click();
    await expect(preview).toBeHidden();

    await page.getByRole('button', { name: 'Exportar matriz consolidada a Excel' }).click();
    await expect(preview).toBeVisible();
    const excelFooter = preview.locator('.modal-footer-institutional');
    const excelClose = excelFooter.getByRole('button', { name: 'Cerrar vista previa' });
    const excelDownload = excelFooter.getByRole('button', { name: 'Descargar reporte revisado' });
    await expect(excelFooter.locator('button')).toHaveCount(2);
    await expect(excelClose).toHaveText('');
    await expect(excelDownload).toHaveText('');
    await expect(excelClose).toHaveClass(/modal-action-icon/);
    await expect(excelDownload).toHaveClass(/modal-action-icon/);
    await expect(excelClose.locator('app-action-icon')).toHaveCount(1);
    await expect(excelDownload.locator('app-action-icon')).toHaveCount(1);
    await expect(preview.locator('[data-excel-preview-table]')).toBeVisible();
    await expect(preview.getByText('Matriz Consolidada', { exact: true })).toBeVisible();
    const canonicalFields = JSON.parse(await readFile(resolve(process.cwd(), '../../backend/RL.API/Features/MatricesRiesgos/Contracts/matriz_riesgos_campos_canonicos_manifest.json'), 'utf8')) as Array<{ number: number; label: string }>;
    await expect(preview.locator('[data-excel-preview-table] thead th')).toHaveCount(canonicalFields.length);
    const excelTableMetrics = await preview.locator('[data-excel-preview-table]').evaluate(element => {
      const table = element.querySelector('table');
      return {
        scrollWidth: element.scrollWidth,
        clientWidth: element.clientWidth,
        tableWidth: table?.getBoundingClientRect().width ?? 0
      };
    });
    expect(excelTableMetrics.scrollWidth).toBeGreaterThan(excelTableMetrics.clientWidth);
    expect(excelTableMetrics.tableWidth).toBeGreaterThan(excelTableMetrics.clientWidth);
    const horizontalScroll = preview.locator('[data-excel-preview-horizontal-scroll]');
    await expect(horizontalScroll).toBeVisible();
    await expect.poll(() => horizontalScroll.evaluate(element => element.scrollWidth > element.clientWidth)).toBe(true);
    await horizontalScroll.evaluate(element => { element.scrollLeft = element.scrollWidth; element.dispatchEvent(new Event('scroll')); });
    await expect.poll(() => preview.locator('[data-excel-preview-table]').evaluate(element => element.scrollLeft)).toBeGreaterThan(0);
    await expect(preview.getByRole('columnheader', { name: canonicalFields[1].label })).toBeVisible();
    await expect(preview.getByText('R-001', { exact: true })).toBeVisible();
    await expect(preview.getByText('Riesgo UAT 1', { exact: true })).toBeVisible();
    const downloadPromise = page.waitForEvent('download');
    await preview.getByRole('button', { name: 'Descargar reporte revisado' }).click();
    expect((await downloadPromise).suggestedFilename()).toBe('Matriz_Riesgos.xlsx');
    // The shared institutional notification blocks further modal actions until acknowledged.
    await aceptarNotificacionInstitucional(page, 'Descarga iniciada');
    await excelClose.click();
  }
  expect(pageErrors).toEqual([]);
});

test('UAT registra control, efectividad, plan y actividad', async ({ page }) => {
  const recibidos: Record<string, any> = {};
  let controlCreado = false;
  let planCreado = false;

  await page.route('**/api/matrices-riesgos/mitigacion/**', route => {
    const req = route.request();
    const path = new URL(req.url()).pathname;

    if (req.method() === 'POST' && path.endsWith('/mitigacion/controles')) {
      recibidos['control'] = req.postDataJSON();
      controlCreado = true;
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: 31 }) });
    }
    if (req.method() === 'GET' && path.endsWith('/mitigacion/evaluaciones/20/controles')) {
      const datos = controlCreado
        ? [{ conId: 31, conEvaluacionId: 20, conTipo: 'PREVENTIVO', conDescripcion: 'Control preventivo UAT', conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' }]
        : [];
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
    }
    if (req.method() === 'POST' && path.endsWith('/mitigacion/controles/31/evaluaciones')) {
      recibidos['efectividad'] = req.postDataJSON();
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: 32 }) });
    }
    if (req.method() === 'GET' && path.endsWith('/mitigacion/controles/31/evaluaciones')) {
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: [] }) });
    }
    if (req.method() === 'POST' && path.endsWith('/mitigacion/planes')) {
      recibidos['plan'] = req.postDataJSON();
      planCreado = true;
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: 41 }) });
    }
    if (req.method() === 'GET' && path.endsWith('/mitigacion/evaluaciones/20/planes')) {
      const datos = planCreado
        ? [{ plaId: 41, plaEvaluacionId: 20, plaDescripcion: 'Plan UAT', plaAvance: 0, plaPresupuesto: 0, plaFechaInicio: '2026-08-07T00:00:00Z', plaFechaFin: '2026-08-08T00:00:00Z', plaEstado: 'PENDIENTE' }]
        : [];
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
    }
    if (req.method() === 'POST' && path.endsWith('/mitigacion/actividades')) {
      recibidos['actividad'] = req.postDataJSON();
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: 51 }) });
    }
    if (req.method() === 'GET' && path.endsWith('/mitigacion/planes/41/actividades')) {
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: [] }) });
    }
    return route.fallback();
  });

  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Mitigación', exact: true }).click();
  const selectorEvaluacionMitigacion = page.getByRole('combobox', { name: 'Evaluación', exact: true });
  await selectorEvaluacionMitigacion.click();
  await page.getByRole('option', { name: 'Evaluación ID: 20 · Riesgo ID: 7 · Borrador', exact: true }).click();

  // Control is edited in its existing institutional modal, not in the underlying grid.
  await page.getByRole('button', { name: 'Nuevo control' }).click();
  const controlModal = page.locator('dialog[aria-labelledby="titulo-modal-control"]');
  await expect(controlModal).toBeVisible();
  await expect(controlModal.locator('#control-estado')).toHaveValue('ACTIVO');
  await expect(controlModal.locator('#control-estado option')).toHaveCount(2);
  await controlModal.locator('#control-descripcion').fill('Control preventivo UAT');
  await controlModal.getByRole('button', { name: 'Guardar nuevo control' }).click();
  await confirmarAccionInstitucional(page, 'Confirmar guardado');
  await expect.poll(() => recibidos['control']?.conEvaluacionId).toBe(20);
  await aceptarNotificacionInstitucional(page, 'Control creado correctamente.');

  await page.getByRole('button', { name: 'Editar y evaluar control' }).click();
  await expect(controlModal).toBeVisible();
  await controlModal.getByRole('button', { name: 'Registrar efectividad' }).click();
  const efectividadModal = page.locator('dialog[aria-labelledby="titulo-modal-efectividad"]');
  await expect(efectividadModal).toBeVisible();
  await efectividadModal.locator('#control-efectividad').fill('85');
  await efectividadModal.locator('#control-comentario').fill('Efectividad evaluada por UAT');
  await efectividadModal.getByRole('button', { name: 'Registrar efectividad' }).click();
  await confirmarAccionInstitucional(page, 'Registrar efectividad');
  await expect.poll(() => recibidos['efectividad']?.ecoEfectividad).toBe(85);
  await aceptarNotificacionInstitucional(page, 'Efectividad del control registrada correctamente.');
  await controlModal.getByRole('button', { name: 'Cerrar control' }).click();
  await expect(controlModal).toHaveCount(0);

  // Plans also require their own modal and mandatory fields.
  await page.getByRole('button', { name: 'Nuevo plan de mitigación' }).click();
  const planModal = page.locator('dialog[aria-labelledby="titulo-modal-plan"]');
  await expect(planModal).toBeVisible();
  await expect(planModal.locator('#plan-estado')).toHaveValue('PENDIENTE');
  await expect(planModal.locator('#plan-estado option')).toHaveCount(5);
  await expect(planModal.locator('#plan-estado option')).toHaveText(['Pendiente', 'En proceso', 'Cerrado', 'Vencido', 'Inactivo']);
  await planModal.locator('#plan-descripcion').fill('Plan UAT');
  await planModal.locator('#plan-avance').fill('0');
  await planModal.locator('#plan-presupuesto').fill('0');
  await planModal.locator('#plan-fecha-inicio').fill('2026-08-07');
  await planModal.locator('#plan-fecha-fin').fill('2026-08-08');
  await planModal.locator('#plan-monitoreo-seguimiento').fill('Seguimiento institucional UAT');
  await planModal.locator('#plan-responsables').fill('Equipo UAT');
  await planModal.locator('#plan-recursos').fill('Recursos asignados UAT');
  await planModal.getByRole('button', { name: 'Guardar nuevo plan' }).click();
  await confirmarAccionInstitucional(page, 'Confirmar guardado');
  await expect.poll(() => recibidos['plan']?.plaEvaluacionId).toBe(20);
  await expect.poll(() => recibidos['plan']?.plaEstado).toBe('PENDIENTE');
  await aceptarNotificacionInstitucional(page, 'Plan creado correctamente.');

  await page.getByRole('button', { name: 'Editar plan y actividades' }).click();
  await expect(planModal).toBeVisible();
  await planModal.getByRole('button', { name: 'Cerrar plan' }).click();
  await expect(planModal).toHaveCount(0);
  // The underlying activity region must only be checked after closing aria-modal plan dialog.
  await expect(page.getByRole('heading', { name: 'Actividades del plan seleccionado' })).toBeVisible();
  await page.getByRole('button', { name: 'Nueva actividad' }).click();
  const actividadModal = page.locator('dialog[aria-labelledby="titulo-modal-actividad"]');
  await expect(actividadModal).toBeVisible();
  await actividadModal.locator('#actividad-descripcion').fill('Actividad UAT');
  await actividadModal.locator('#actividad-responsable').fill('Responsable UAT');
  await actividadModal.getByRole('button', { name: 'Guardar nueva actividad' }).click();
  await confirmarAccionInstitucional(page, 'Confirmar guardado');
  await expect.poll(() => recibidos['actividad']?.actPlanId).toBe(41);
  await aceptarNotificacionInstitucional(page, 'Actividad creada correctamente.');
});

test('UAT registra alerta y automonitoreo operativo', async ({ page }) => {
  const recibidos: Record<string, any> = {};
  await page.route('**/api/matrices-riesgos/monitoreo/**', route => {
    const req = route.request();
    const path = new URL(req.url()).pathname;
    if (req.method() === 'POST' && path.endsWith('/monitoreo/alertas')) { recibidos['alerta'] = req.postDataJSON(); return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: 61 }) }); }
    if (req.method() === 'POST' && path.endsWith('/monitoreo/automonitoreo')) { recibidos['monitoreo'] = req.postDataJSON(); return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: 71 }) }); }
    return route.fallback();
  });

  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Monitoreo', exact: true }).click();
  const selectorEvaluacionMonitoreo = page.getByRole('combobox', { name: 'Evaluación', exact: true });
  await selectorEvaluacionMonitoreo.click();
  await page.getByRole('option', { name: 'Evaluación ID: 20 · Riesgo ID: 7 · Borrador', exact: true }).click();
  await page.getByRole('button', { name: 'Nueva señal de alerta' }).click();
  const alertaModal = page.locator('dialog[aria-labelledby="titulo-modal-alerta"]');
  await expect(alertaModal).toBeVisible();
  await alertaModal.locator('#alerta-codigo').fill('ALE-UAT');
  await alertaModal.locator('#alerta-indicador').fill('Umbral operativo UAT');
  await alertaModal.getByRole('button', { name: 'Registrar alerta' }).click();
  await confirmarAccionInstitucional(page, 'Registrar alerta');
  await expect.poll(() => recibidos['alerta']?.aleCodigo).toBe('ALE-UAT');
  await aceptarNotificacionInstitucional(page, 'Señal de alerta registrada correctamente.');

  await page.getByRole('button', { name: 'Nuevo automonitoreo' }).click();
  const automonitoreoModal = page.locator('dialog[aria-labelledby="titulo-modal-automonitoreo"]');
  await expect(automonitoreoModal).toBeVisible();
  await automonitoreoModal.locator('#mon-estado-riesgo').selectOption('VIGENTE');
  await automonitoreoModal.locator('#mon-estado-controles').selectOption('SE_MANTIENE');
  await automonitoreoModal.locator('#mon-resultado').fill('Seguimiento conforme');
  await automonitoreoModal.getByRole('button', { name: 'Registrar automonitoreo' }).click();
  await confirmarAccionInstitucional(page, 'Registrar automonitoreo');
  await expect.poll(() => recibidos['monitoreo']?.monResultado).toBe('Seguimiento conforme');
  await aceptarNotificacionInstitucional(page, 'Automonitoreo registrado correctamente.');
});

test('H5-B: Ver evaluación abre sin consultar familias/1 hardcodeado, sin 404 y con consola limpia', async ({ page }) => {
  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  const requestedUrls: string[] = [];
  const failedResponses: string[] = [];

  page.on('console', msg => {
    if (msg.type() === 'error') consoleErrors.push(msg.text());
  });
  page.on('pageerror', err => pageErrors.push(err.message));
  page.on('request', req => requestedUrls.push(req.url()));
  page.on('response', resp => {
    if (resp.status() >= 400) failedResponses.push(`${resp.status()} ${resp.url()}`);
  });

  await page.goto('/matrices-riesgos');
  await expect(page.getByRole('tab', { name: 'Evaluaciones', exact: true })).toBeVisible();

  // Abrir Ver evaluación para evaluación existente (evaId 20)
  const botonVer = page.getByTitle('Ver evaluación').first();
  await expect(botonVer).toBeVisible();
  await botonVer.click();

  // Modal Ver debe abrirse correctamente
  const modalVer = page.locator('dialog.modal-backdrop-overlay');
  await expect(modalVer).toBeVisible();
  await expect(page.locator('#titulo-modal-ver')).toContainText('Evaluación #20');

  // Cerrar modal
  await page.getByRole('button', { name: 'Cerrar vista', exact: true }).click();
  await expect(modalVer).not.toBeVisible();

  // Comprobar que NUNCA se solicitó /api/matrices-riesgos/familias/1 ni existieron 404
  const familias1Requests = requestedUrls.filter(u => u.includes('/familias/1'));
  expect(familias1Requests).toHaveLength(0);
  expect(failedResponses).toHaveLength(0);
  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
});

test('UAT proyecta planes y actividades persistidos con la estructura dinámica declarada', async ({ page }) => {
  test.setTimeout(90_000);
  const serverPlans: Record<string, any>[] = [];
  const serverActivities: Record<string, any>[] = [];
  const requests: string[] = [];
  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  const failedRequests: string[] = [];
  const httpErrors: string[] = [];
  let nextPlanId = 201;
  let nextActivityId = 301;
  const projectionActual = () => proyeccionDinamica([
    {
      seccionId: 'mitigacion-planes-uat', orden: 1, titulo: 'Planes de mitigación publicados', descripcion: null,
      campos: [
        campoProyeccion('planes_mitigacion', 'Planes de mitigación', serverPlans.map(plan => String(plan['plaDescripcion'] ?? '')), 1),
        campoProyeccion('cantidad_planes', 'Cantidad de planes', serverPlans.length, 2),
        campoProyeccion('recursos_plan_principal', 'Recursos del plan principal', serverPlans[0]?.['plaRecursos'] ?? null, 3),
        campoProyeccion('responsables_plan_principal', 'Responsables del plan principal', serverPlans[0]?.['plaResponsables'] ?? null, 4),
      ],
    },
    {
      seccionId: 'mitigacion-actividades-uat', orden: 2, titulo: 'Actividades relacionadas', descripcion: null,
      campos: [
        campoProyeccion('actividades_mitigacion', 'Actividades', serverActivities.map(activity => String(activity['actDescripcion'] ?? '')), 1),
        campoProyeccion('cantidad_actividades', 'Cantidad de actividades', serverActivities.length, 2),
      ],
    },
  ], {}, { controlesCount: 4, planesCount: serverPlans.length, tieneProyeccionInstitucional: false });
  await page.route('**/api/matrices-riesgos/evaluaciones/20/proyeccion', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: projectionActual() }),
  }));
  page.on('request', request => requests.push(request.url()));
  page.on('console', message => { if (message.type() === 'error') consoleErrors.push(message.text()); });
  page.on('pageerror', error => pageErrors.push(error.message));
  page.on('requestfailed', request => failedRequests.push(request.url()));
  page.on('response', response => { if (response.status() >= 400) httpErrors.push(`${response.status()} ${response.url()}`); });

  await page.route('**/api/matrices-riesgos/mitigacion/**', async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    if (method === 'POST' && path.endsWith('/mitigacion/planes')) {
      const plan = { ...request.postDataJSON(), plaId: nextPlanId++ };
      serverPlans.push(plan);
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: plan.plaId }) });
    }
    if (method === 'PUT' && /\/mitigacion\/planes\/\d+$/.test(path)) {
      const planId = Number(path.split('/').at(-1));
      const index = serverPlans.findIndex(plan => plan['plaId'] === planId);
      if (index >= 0) serverPlans[index] = { ...request.postDataJSON(), plaId: planId };
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, mensaje: 'Plan actualizado' }) });
    }
    if (method === 'GET' && path.endsWith('/mitigacion/evaluaciones/20/planes')) {
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: serverPlans }) });
    }
    if (method === 'POST' && path.endsWith('/mitigacion/actividades')) {
      const activity = { ...request.postDataJSON(), actId: nextActivityId++ };
      serverActivities.push(activity);
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: activity.actId }) });
    }
    if (method === 'GET' && /\/mitigacion\/planes\/\d+\/actividades$/.test(path)) {
      const planId = Number(path.split('/').at(-2));
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: serverActivities.filter(activity => activity['actPlanId'] === planId) }) });
    }
    if (method === 'GET' && path.endsWith('/mitigacion/evaluaciones/20/bloque4')) {
      const planes = serverPlans.map(plan => {
        const actividades = serverActivities.filter(activity => activity['actPlanId'] === plan['plaId']);
        return { ...plan, cantidadActividades: actividades.length, actividades };
      });
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: { cantidadAcciones: planes.length, planes } }) });
    }
    return route.fallback();
  });

  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Mitigación', exact: true }).click();
  const evaluationPicker = page.getByRole('combobox', { name: 'Evaluación', exact: true });
  await evaluationPicker.click();
  await page.getByRole('option', { name: 'Evaluación ID: 20 · Riesgo ID: 7 · Borrador', exact: true }).click();

  const planModal = page.locator('dialog[aria-labelledby="titulo-modal-plan"]');
  const activityModal = page.locator('dialog[aria-labelledby="titulo-modal-actividad"]');
  const savePlan = async (description: string, monitoring: string, managers: string, resources: string, budget: string, start: string, end: string): Promise<void> => {
    await page.getByRole('button', { name: 'Nuevo plan de mitigación' }).click();
    await expect(planModal).toBeVisible();
    await planModal.locator('#plan-descripcion').fill(description);
    await planModal.locator('#plan-avance').fill('35');
    await planModal.locator('#plan-estado').selectOption('EN_PROCESO');
    await planModal.locator('#plan-fecha-inicio').fill(start);
    await planModal.locator('#plan-fecha-fin').fill(end);
    await planModal.locator('#plan-presupuesto').fill(budget);
    await planModal.locator('#plan-monitoreo-seguimiento').fill(monitoring);
    await planModal.locator('#plan-responsables').fill(managers);
    await planModal.locator('#plan-recursos').fill(resources);
    await planModal.getByRole('button', { name: 'Guardar nuevo plan', exact: true }).click();
    await confirmarAccionInstitucional(page, 'Confirmar guardado');
    await aceptarNotificacionInstitucional(page, 'Plan creado correctamente.');
    await expect(planModal).toHaveCount(0);
  };
  await savePlan('Plan correctivo de revisión reforzada', 'Seguimiento mensual por la unidad responsable', 'Unidad de Cumplimiento y Jefatura Operativa', 'Personal especializado y herramienta de monitoreo', '12500.50', '2026-08-07', '2026-09-07');
  await expect.poll(() => serverPlans.length).toBe(1);
  await page.getByRole('button', { name: 'Editar plan y actividades' }).first().click();
  await expect(planModal).toBeVisible();
  // Editing the plan selects its activities. Close the unchanged form to use the activity toolbar.
  await planModal.getByRole('button', { name: 'Cerrar plan' }).click();
  await expect(planModal).toHaveCount(0);

  const addActivity = async (description: string, responsible: string): Promise<void> => {
    await page.getByRole('button', { name: 'Nueva actividad' }).click();
    await expect(activityModal).toBeVisible();
    await activityModal.locator('#actividad-descripcion').fill(description);
    await activityModal.locator('#actividad-responsable').fill(responsible);
    await activityModal.locator('#actividad-fecha-inicio').fill('2026-08-08');
    await activityModal.locator('#actividad-fecha-fin').fill('2026-08-28');
    await activityModal.locator('#actividad-estado').selectOption('EN_PROCESO');
    await activityModal.getByRole('button', { name: 'Guardar nueva actividad', exact: true }).click();
    await confirmarAccionInstitucional(page, 'Confirmar guardado');
    await aceptarNotificacionInstitucional(page, 'Actividad creada correctamente.');
    await expect(activityModal).toHaveCount(0);
  };
  await addActivity('Revisar controles documentales', 'Analista de Cumplimiento');
  await expect.poll(() => serverActivities.length).toBe(1);
  await addActivity('Actualizar expediente de seguimiento', 'Jefatura Operativa');
  await expect.poll(() => serverActivities.length).toBe(2);

  await savePlan('Plan complementario de supervisión', 'Seguimiento quincenal', 'Gerencia Operativa', 'Equipo interno de supervisión', '5000.00', '2026-08-10', '2026-09-10');
  await expect.poll(() => serverPlans.length).toBe(2);
  await page.getByRole('button', { name: 'Editar plan y actividades' }).nth(1).click();
  await expect(planModal).toBeVisible();
  await planModal.getByRole('button', { name: 'Cerrar plan' }).click();
  await expect(planModal).toHaveCount(0);
  await addActivity('Verificar cierre de hallazgos', 'Supervisor Operativo');
  await expect.poll(() => serverActivities.length).toBe(3);
  expect(serverActivities.map(activity => activity['actPlanId'])).toEqual([201, 201, 202]);

  await page.getByRole('button', { name: 'Matriz y evaluaciones', exact: true }).click();
  await page.getByRole('button', { name: 'Mitigación', exact: true }).click();
  await evaluationPicker.click();
  await page.getByRole('option', { name: 'Evaluación ID: 20 · Riesgo ID: 7 · Borrador', exact: true }).click();
  await page.getByRole('button', { name: 'Editar plan y actividades' }).first().click();
  await expect(page.locator('#plan-recursos')).toHaveValue('Personal especializado y herramienta de monitoreo');
  await expect(page.locator('#plan-responsables')).toHaveValue('Unidad de Cumplimiento y Jefatura Operativa');
  await expect(page.locator('#plan-monitoreo-seguimiento')).toHaveValue('Seguimiento mensual por la unidad responsable');
  await expect(planModal).toBeVisible();
  await planModal.locator('#plan-recursos').fill('Personal especializado, monitoreo y análisis');
  await planModal.getByRole('button', { name: 'Actualizar plan', exact: true }).click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await expect.poll(() => serverPlans[0]['plaRecursos']).toBe('Personal especializado, monitoreo y análisis');
  await aceptarNotificacionInstitucional(page, 'Plan actualizado correctamente.');

  await page.getByRole('button', { name: 'Matriz y evaluaciones', exact: true }).click();
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  await page.getByRole('button', { name: 'Ver Matriz completa' }).first().click();
  const matrix = page.locator('[data-matrix-view="complete"]');
  const detail = matrix.locator('[data-dynamic-evaluation-detail]');
  const projection = projectionActual();
  const dynamicFields = detail.locator('[data-dynamic-field]');
  await expect(detail.locator('[data-dynamic-section]')).toHaveCount(projection.totalSecciones);
  await expect(dynamicFields).toHaveCount(projection.totalCampos);
  await expect(dynamicFields.evaluateAll(items => items.map(item => item.getAttribute('data-dynamic-field')))).resolves.toEqual(
    projection.secciones.flatMap(section => section.campos.map(field => field.clave))
  );
  await expect(detail.locator('[data-dynamic-section="mitigacion-planes-uat"]')).toContainText('Planes de mitigación publicados');
  await expect(detail.locator('[data-dynamic-field="cantidad_planes"]')).toContainText('2');
  await expect(detail.locator('[data-dynamic-field="planes_mitigacion"]')).toContainText('Plan correctivo de revisión reforzada');
  await expect(detail.locator('[data-dynamic-field="planes_mitigacion"]')).toContainText('Plan complementario de supervisión');
  await expect(detail.locator('[data-dynamic-field="cantidad_actividades"]')).toContainText('3');
  await expect(detail.locator('[data-dynamic-field="actividades_mitigacion"]')).toContainText('Verificar cierre de hallazgos');
  await expect(detail.locator('[data-dynamic-field="recursos_plan_principal"]')).toContainText('Personal especializado, monitoreo y análisis');
  await expect(detail.locator('[data-dynamic-field="responsables_plan_principal"]')).toContainText('Unidad de Cumplimiento y Jefatura Operativa');
  await expect(detail.locator('[data-matrix-field], [data-matrix-block], [data-matrix-field-definition]')).toHaveCount(0);
  const closeButtons = page.locator('[data-matrix-modal="complete"] button[aria-label="Cerrar Matriz completa"]');
  await expect(closeButtons).toHaveCount(2);
  await expect(closeButtons.first()).toBeVisible();
  await expect(closeButtons.nth(1)).toBeVisible();

  await page.setViewportSize({ width: 1280, height: 900 });
  await dynamicFields.first().scrollIntoViewIfNeeded();
  expect(await matrix.evaluate(element => element.scrollWidth <= element.clientWidth)).toBeTruthy();
  await page.screenshot({ path: 'test-results/dynamic-mitigation-desktop-1280x900.png' });
  await page.setViewportSize({ width: 390, height: 844 });
  await dynamicFields.last().scrollIntoViewIfNeeded();
  expect(await matrix.evaluate(element => element.scrollWidth <= element.clientWidth)).toBeTruthy();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBeTruthy();
  await page.screenshot({ path: 'test-results/dynamic-mitigation-mobile-390x844.png' });
  expect(requests.filter(url => url.includes('/familias/1'))).toHaveLength(0);
  expect(requests.filter(url => url.includes('/monitoreo/evaluaciones/20/automonitoreo'))).toHaveLength(0);
  // The detail is projected from the exact persisted form version; it does
  // not load the former fixed block4 endpoint for this dynamic rendering.
  expect(requests.filter(url => url.includes('/mitigacion/evaluaciones/20/bloque4'))).toHaveLength(0);
  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
  expect(failedRequests).toHaveLength(0);
  expect(httpErrors).toHaveLength(0);
});

test('Respuesta al riesgo configurada persiste y no solicita cálculos que su versión no declara', async ({ page }) => {
  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  const requestedUrls: string[] = [];
  const unexpectedHttpErrors: string[] = [];

  page.on('console', msg => {
    if (msg.type() === 'error') consoleErrors.push(msg.text());
  });
  page.on('pageerror', err => pageErrors.push(err.message));
  page.on('request', req => requestedUrls.push(req.url()));
  page.on('response', resp => {
    if (resp.status() >= 400) unexpectedHttpErrors.push(`${resp.status()} ${resp.url()}`);
  });

  // Stateful server representation
  let updatePayloadReceived: any = null;
  let updateRequestCount = 0;
  let calculationPreviewRequestCount = 0;
  let serverEvaVersionRow = 1;
  let serverEvaDataJson = JSON.stringify({
    area_principal: 'Área de Cumplimiento',
    frecuencia_inherente: '3',
    impacto_inherente: '3',
    dueno_riesgo: 'Responsable UAT',
    controles_preventivo: 90,
    controles_detectivo: 50,
    controles_correctivo: 30
  });

  const metodologiaConRespuesta = {
    versionFormularioId: 10,
    codigo: 'MATRIZ_RIESGOS_LAFT_V1',
    version: 1,
    secciones: [
      {
        clave: 'riesgo_residual_seccion',
        titulo: '3. Riesgo Residual y Respuesta',
        columnasPorFila: 2,
        orden: 1,
        campos: [
          {
            clave: 'respuesta_riesgo',
            etiqueta: 'Respuesta al riesgo',
            tipo: 'selector-catalogo',
            codigoCatalogo: 'MR_RESPUESTA_RIESGO',
            obligatorio: false,
            soloLectura: false,
            orden: 1
          }
        ]
      }
    ],
    catalogos: [
      {
        codigo: 'MR_RESPUESTA_RIESGO',
        nombre: 'Respuesta al riesgo',
        elementos: [
          { codigo: 'EVITAR', valor: 'Evitar', orden: 1 },
          { codigo: 'TRANSFERIR', valor: 'Transferir/Compartir', orden: 2 },
          { codigo: 'ACEPTAR', valor: 'Aceptar', orden: 3 },
          { codigo: 'MITIGAR', valor: 'Mitigar', orden: 4 }
        ]
      }
    ],
    reglas: []
  };

  await page.route('**/api/matrices-riesgos/**', async route => {
    const req = route.request();
    const path = new URL(req.url()).pathname;
    const method = req.method();

    if (path.endsWith('/metodologia/vigente') || path.includes('/metodologia/version/')) {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, datos: metodologiaConRespuesta })
      });
    }

    if (path.endsWith('/evaluaciones/20') && method === 'GET') {
      const data = {
        evaId: 20,
        evaRiesgoId: 7,
        evaVersionId: 10,
        evaEstado: 'BORRADOR',
        evaDataJson: serverEvaDataJson,
        evaDataCalcJson: JSON.stringify({
          nivel_riesgo_inherente: 'Riesgo Moderado',
          riesgo_residual_descripcion: 'Riesgo residual derivado de controles',
          frecuencia_residual: 2,
          impacto_residual: 1,
          valor_riesgo_residual: 2,
          nivel_riesgo_residual: 'BAJO'
        }),
        evaVri: 7,
        evaVrr: 2,
        evaFechaEval: '2026-08-07T12:00:00Z',
        evaUsrEval: 1,
        evaVersionRow: serverEvaVersionRow,
        evaActivo: true
      };
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, datos: data })
      });
    }

    if (path.endsWith('/evaluaciones/20/borrador') && method === 'PUT') {
      updateRequestCount++;
      updatePayloadReceived = req.postDataJSON();
      serverEvaVersionRow++;
      serverEvaDataJson = updatePayloadReceived.evaDataJson;
      const data = {
        evaId: 20,
        evaRiesgoId: 7,
        evaVersionId: 10,
        evaEstado: 'BORRADOR',
        evaDataJson: serverEvaDataJson,
        evaDataCalcJson: updatePayloadReceived.evaDataCalcJson,
        evaVri: 7,
        evaVrr: 2,
        evaFechaEval: '2026-08-07T12:00:00Z',
        evaUsrEval: 1,
        evaVersionRow: serverEvaVersionRow,
        evaActivo: true
      };
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, datos: data })
      });
    }

    if (path.endsWith('/evaluaciones/calculo-preview') && method === 'POST') {
      calculationPreviewRequestCount++;
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, datos: {
          listo: true,
          evaDataCalcJson: JSON.stringify({ respuesta_riesgo: 'MITIGAR' }),
          evaVri: 7,
          evaEtp: 63,
          evaVrr: 2,
          obligatoriosPendientes: []
        } })
      });
    }

    if (path.endsWith('/evaluaciones/20/proyeccion') && method === 'GET') {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, datos: proyeccionDinamica([{
          seccionId: 'respuesta-riesgo', orden: 1, titulo: '3. Riesgo Residual y Respuesta', descripcion: null,
          campos: [campoProyeccion('respuesta_riesgo', 'Respuesta al riesgo', 'Mitigar', 1)],
        }]) })
      });
    }

    return route.fallback();
  });

  // A. Cargar /matrices-riesgos
  await page.goto('/matrices-riesgos');
  await expect(page.getByRole('tab', { name: 'Evaluaciones', exact: true })).toBeVisible({ timeout: 15000 });

  // B. Entrar al flujo real de edición de una evaluación BORRADOR
  const botonEditar = page.getByRole('button', { name: 'Editar evaluación' }).first();
  await expect(botonEditar).toBeVisible();
  await botonEditar.click();

  const modalEditar = page.locator('dialog.modal-backdrop-overlay');
  await expect(modalEditar).toBeVisible();
  await expect(page.locator('#titulo-modal-editar')).toContainText('Editar Evaluación #20');

  // La edición presenta la única sección declarada por esta metodología.
  await page.waitForTimeout(500);
  const navigationRequests: string[] = [];
  page.on('request', request => {
    const path = new URL(request.url()).pathname;
    if (path.startsWith('/api/')) navigationRequests.push(`${request.method()} ${path}`);
  });
  await page.getByRole('button', { name: /3\. Riesgo Residual y Respuesta/ }).click();
  const respuestaLocal = page.locator('#campo-edit-respuesta_riesgo');
  await respuestaLocal.selectOption('MITIGAR');
  await page.waitForTimeout(450);
  expect(calculationPreviewRequestCount).toBe(0);
  expect(navigationRequests).toEqual([]);
  await expect(modalEditar.locator('[data-evaluation-dynamic-tabs="edit"] button')).toHaveCount(1);

  // C. Localizar el campo/selector “Respuesta al riesgo”
  const selectorRespuesta = page.locator('#campo-edit-respuesta_riesgo');
  await expect(selectorRespuesta).toBeVisible();

  // D. Verificar que el catálogo disponible corresponde a las cuatro respuestas canónicas
  const options = selectorRespuesta.locator('option');
  const optionValues = await options.evaluateAll(opts =>
    opts.map(o => (o as HTMLOptionElement).value).filter(v => v !== '')
  );
  expect(optionValues).toEqual(['EVITAR', 'TRANSFERIR', 'ACEPTAR', 'MITIGAR']);

  const optionTexts = await options.evaluateAll(opts =>
    opts.map(o => o.textContent?.trim()).filter(t => t && !t.includes('Seleccione'))
  );
  expect(optionTexts).toEqual(['Evitar', 'Transferir/Compartir', 'Aceptar', 'Mitigar']);

  // E. Seleccionar al menos una opción: MITIGAR
  await selectorRespuesta.selectOption('MITIGAR');
  await expect(selectorRespuesta).toHaveValue('MITIGAR');

  // F. Guardar la evaluación mediante la UI real
  const botonGuardar = page.getByRole('button', { name: 'Guardar borrador' });
  await expect(botonGuardar).toBeEnabled();
  await botonGuardar.click();
  await confirmarAccionInstitucional(page, 'Sí, guardar borrador');

  const notification = page.getByRole('dialog', { name: /Notificación institucional/ });
  await expect(notification).toBeVisible();
  await expect(notification).toContainText('El borrador se guardó correctamente.');
  await expect(page.locator('.institutional-confirmation')).toHaveCount(1);
  await notification.getByRole('button', { name: 'Aceptar', exact: true }).click();
  await expect(notification).toHaveCount(0);
  await expect(page.locator('[data-uat="feedback-edicion-exito"]')).toHaveCount(0);
  await expect(modalEditar.locator('[data-evaluation-dynamic-tabs="edit"] [aria-current="step"]'))
    .toContainText('3. Riesgo Residual y Respuesta');

  // G. Capturar/verificar la petición de actualización real
  expect(updatePayloadReceived).not.toBeNull();
  expect(updatePayloadReceived.evaVersionId).toBe(10);
  const parsedEvaData = JSON.parse(updatePayloadReceived.evaDataJson);
  expect(parsedEvaData.respuesta_riesgo).toBe('MITIGAR');

  // J. Después de guardar: cerrar el editor/modal según la UX real
  await page.getByLabel('Cerrar edición').click();
  await expect(page.locator('#titulo-modal-editar')).toHaveCount(0);

  // K. Volver a abrir LA MISMA evaluación desde la UI (rehidratación desde el API stateful)
  await botonEditar.click();
  await expect(page.locator('#titulo-modal-editar')).toContainText('Editar Evaluación #20');
  await expect(modalEditar.locator('[data-evaluation-dynamic-tabs="edit"] button')).toHaveCount(1);

  // L. Verificar que el selector muestra la respuesta persistida: MITIGAR
  await modalEditar.getByRole('button', { name: '3. Riesgo Residual y Respuesta', exact: true }).click();
  const selectorReabierto = page.locator('#campo-edit-respuesta_riesgo');
  await expect(selectorReabierto).toBeVisible();
  await expect(selectorReabierto).toHaveValue('MITIGAR');

  await selectorReabierto.selectOption('EVITAR');
  await expect(selectorReabierto).toHaveValue('EVITAR');
  expect(calculationPreviewRequestCount).toBe(0);
  await page.getByLabel('Cerrar edición').click();
  const dirtyClose = page.locator('[role="dialog"], [role="alertdialog"]').last();
  await expect(dirtyClose.getByRole('button', { name: 'Continuar editando' })).toBeVisible();
  await expect(dirtyClose.getByRole('button', { name: 'Descartar cambios' })).toBeVisible();
  await dirtyClose.getByRole('button', { name: 'Continuar editando' }).click();
  await expect(selectorReabierto).toHaveValue('EVITAR');
  expect(updateRequestCount).toBe(1);
  await page.getByLabel('Cerrar edición').click();
  const discardDirtyEdit = page.locator('[role="dialog"], [role="alertdialog"]').last();
  await discardDirtyEdit.getByRole('button', { name: 'Descartar cambios' }).click();
  await expect(page.locator('#titulo-modal-editar')).toHaveCount(0);

  // M. El cierre con cambios pendientes nunca persiste por sí solo.
  expect(updateRequestCount).toBe(1);

  // Una evaluación en BORRADOR permanece en Evaluaciones; la Matriz completa es exclusiva del Consolidado oficial.
  await expect(page.locator('#panel-evaluaciones [aria-label="Ver Matriz completa"]')).toHaveCount(0);

  // Consola / Network limpias
  const familias1Requests = requestedUrls.filter(u => u.includes('/familias/1'));
  expect(familias1Requests).toHaveLength(0);
  expect(unexpectedHttpErrors).toHaveLength(0);
  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
});

test('N5-UI-PG: Publication Gate mantiene visibles motivo y acciones a 100% zoom con scroll interno de dependencias', async ({ page }) => {
  const formulaHash = 'b398793fe2ce6b8f3d214173affd626af5567750bb2a1c042c080c822ee6d6e2';
  const formulas = [
    { id: 41, codigo: 'UAT_PG_LAYOUT_01', nombre: 'Fórmula sintética Publication Gate', estado: 'ACTIVE', versionRow: 1 }
  ];
  let versionEstado = 'APPROVED';
  let versionRow = 3;
  const publishPayloads: Array<{ path: string; body: Record<string, unknown> }> = [];
  const dependencias = Array.from({ length: 30 }, (_, index) => ({
    tipo: index < 20 ? 'FUNCTION' : 'PARAMETER',
    codigo: index < 20 ? `FN_SYNTH_${String(index + 1).padStart(2, '0')}` : `PESO_SYNTH_${index - 19}`,
    versionId: 500 + index,
    version: 1,
    hash: String(index + 1).repeat(64).slice(0, 64)
  }));

  await page.route('**/api/matrices-riesgos/configuracion-calculo/**', async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (request.method() === 'POST' && path.endsWith('/recursos/FORMULA/41/publicar')) {
      publishPayloads.push({ path, body: request.postDataJSON() as Record<string, unknown> });
      versionEstado = 'PUBLISHED';
      versionRow = 4;
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos: { id: 9001 } }) });
    }
    let datos: unknown = [];
    if (path.endsWith('/formulas')) datos = formulas;
    else if (path.endsWith('/formulas/41/versiones')) {
      datos = [{ id: 41, formulaId: 41, version: 1, expresion: '2+3', tipoResultado: 'DECIMAL', estado: versionEstado, hash: formulaHash, versionRow }];
    } else if (path.endsWith('/formulas/41/usos')) datos = [];
    else if (path.endsWith('/recursos/dependencias-publicables')) datos = dependencias;
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
  });

  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()); });
  page.on('pageerror', err => pageErrors.push(err.message));

  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Configuración de cálculo' }).click();
  await expect(page.getByRole('heading', { name: 'Configuración de cálculo' })).toBeVisible();
  await page.getByRole('button', { name: /Fórmula sintética Publication Gate/ }).click();
  await page.getByRole('button', { name: 'Revisar y publicar versión' }).click();
  await expect(page.getByRole('heading', { name: /Revisión de FORMULA · UAT_PG_LAYOUT_01 v1/ })).toBeVisible();

  const assertDesktopGeometry = async (viewport: { width: number; height: number }) => {
    await page.setViewportSize(viewport);
    const geometry = await page.evaluate(() => {
      const workspace = document.querySelector('.calculation-workspace') as HTMLElement | null;
      const panel = document.querySelector('.publication-gate-panel') as HTMLElement | null;
      const deps = document.querySelector('[data-publication-gate-deps]') as HTMLElement | null;
      const motivo = document.querySelector('.publication-gate-panel textarea') as HTMLElement | null;
      const cancelBtn = document.querySelector('.publication-gate-panel__footer button[aria-label="Cancelar revisión de publicación"]') as HTMLElement | null;
      const publishBtn = document.querySelector('.publication-gate-panel__footer button[aria-label="Validar y publicar versión aprobada"]') as HTMLElement | null;
      const rect = (el: HTMLElement | null) => {
        if (!el) return null;
        const r = el.getBoundingClientRect();
        return { top: r.top, bottom: r.bottom, left: r.left, right: r.right, width: r.width, height: r.height };
      };
      return {
        innerWidth: window.innerWidth,
        innerHeight: window.innerHeight,
        scrollWidth: document.documentElement.scrollWidth,
        clientWidth: document.documentElement.clientWidth,
        depsScrollHeight: deps?.scrollHeight ?? 0,
        depsClientHeight: deps?.clientHeight ?? 0,
        workspace: rect(workspace),
        panel: rect(panel),
        motivo: rect(motivo),
        cancelBtn: rect(cancelBtn),
        publishBtn: rect(publishBtn)
      };
    });

    expect(geometry.scrollWidth, `overflow horizontal en ${viewport.width}x${viewport.height}`).toBeLessThanOrEqual(geometry.clientWidth);
    expect(geometry.depsScrollHeight, `lista de dependencias debe tener scroll interno en ${viewport.width}x${viewport.height}`).toBeGreaterThan(geometry.depsClientHeight);
    for (const [label, box] of [['motivo', geometry.motivo], ['cancelBtn', geometry.cancelBtn], ['publishBtn', geometry.publishBtn]] as const) {
      expect(box, `${label} ausente en ${viewport.width}x${viewport.height}`).not.toBeNull();
      expect(box!.height, `${label} colapsado en ${viewport.width}x${viewport.height}`).toBeGreaterThan(20);
      expect(box!.top, `${label} arriba del viewport en ${viewport.width}x${viewport.height}`).toBeGreaterThanOrEqual(0);
      expect(box!.bottom, `${label} recortado fuera del viewport en ${viewport.width}x${viewport.height}`).toBeLessThanOrEqual(geometry.innerHeight);
      expect(box!.bottom, `${label} recortado por workspace en ${viewport.width}x${viewport.height}`).toBeLessThanOrEqual((geometry.workspace?.bottom ?? 0) + 1);
      expect(box!.bottom, `${label} recortado por panel en ${viewport.width}x${viewport.height}`).toBeLessThanOrEqual((geometry.panel?.bottom ?? 0) + 1);
    }
  };

  for (const vp of [
    { width: 1280, height: 720 },
    { width: 1366, height: 768 },
    { width: 1536, height: 864 },
    { width: 1920, height: 1080 }
  ]) {
    await assertDesktopGeometry(vp);
  }

  // Verificar scroll interno de la lista de dependencias sin desplazar ni ocultar motivo/botones
  await page.setViewportSize({ width: 1280, height: 720 });
  const scrolledTop = await page.evaluate(() => {
    const deps = document.querySelector('[data-publication-gate-deps]') as HTMLElement;
    deps.scrollTop = 180;
    return deps.scrollTop;
  });
  expect(scrolledTop).toBeGreaterThan(0);
  await assertDesktopGeometry({ width: 1280, height: 720 });

  // Verificar ancho menor a 1280px sin overflow horizontal y con acceso completo
  await page.setViewportSize({ width: 1024, height: 768 });
  const narrowOverflow = await page.evaluate(() => ({
    scrollWidth: document.documentElement.scrollWidth,
    clientWidth: document.documentElement.clientWidth
  }));
  expect(narrowOverflow.scrollWidth).toBeLessThanOrEqual(narrowOverflow.clientWidth);
  await expect(page.locator('.publication-gate-panel textarea')).toBeVisible();
  await expect(page.locator('.publication-gate-panel__footer button[aria-label="Validar y publicar versión aprobada"]')).toBeVisible();

  // Volver a 1280x720: foco teclado, llenar motivo, cancelar sin POST y restaurar vista normal
  await page.setViewportSize({ width: 1280, height: 720 });
  const textarea = page.locator('.publication-gate-panel textarea');
  await textarea.focus();
  await textarea.fill('Motivo de prueba para cancelación sin persistir');
  await page.locator('.publication-gate-panel__footer button[aria-label="Cancelar revisión de publicación"]').click();
  await expect(page.locator('.publication-gate-panel')).toHaveCount(0);
  expect(publishPayloads).toHaveLength(0);

  // Reabrir, seleccionar un pin, completar motivo, confirmar y verificar único POST con payload intacto
  await page.getByRole('button', { name: 'Revisar y publicar versión' }).click();
  await page.locator('[data-publication-gate-deps] input[type="checkbox"]').first().check();
  await page.locator('.publication-gate-panel textarea').fill('Publicación sintética N5-UI-PG verificada con pin exacto');
  await page.locator('.publication-gate-panel__footer button[aria-label="Validar y publicar versión aprobada"]').click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await expect(page.locator('.publication-gate-panel')).toHaveCount(0);
  expect(publishPayloads).toHaveLength(1);
  expect(publishPayloads[0].body).toMatchObject({
    hashEsperado: formulaHash,
    versionRow: 3,
    motivo: 'Publicación sintética N5-UI-PG verificada con pin exacto'
  });
  expect(Array.isArray(publishPayloads[0].body['dependencias'])).toBe(true);
  expect((publishPayloads[0].body['dependencias'] as Array<{ versionId: number }>)[0]?.versionId).toBe(500);
  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
});

test('N5-UX-CAT-UNICO: biblioteca única de 15 catálogos institucionales mantiene altura, jerarquía por nombre, desambiguación humana y sin apartado Información técnica', async ({ page }) => {
  const specs = [
    { id: 26, codigo: 'MR_AREA_PRINCIPAL', nombre: 'Área principal', count: 22, rev: 1, rol: 'CAPTURA' },
    { id: 27, codigo: 'MR_AREA_RESPONSABLE', nombre: 'Área responsable', count: 35, rev: 1, rol: 'CAPTURA' },
    { id: 28, codigo: 'MR_AREA_CONSOLIDADA', nombre: 'Área consolidada', count: 1, rev: 1, rol: 'CAPTURA' },
    { id: 29, codigo: 'MR_TIPO_RIESGO', nombre: 'Tipos de Riesgo', count: 12, rev: 1, rol: 'CAPTURA' },
    { id: 30, codigo: 'MR_FRECUENCIA_1_5', nombre: 'Escala de Frecuencia', count: 5, rev: 1, rol: 'CAPTURA' },
    { id: 31, codigo: 'MR_IMPACTO_1_5', nombre: 'Escala de Impacto', count: 5, rev: 1, rol: 'CAPTURA' },
    { id: 32, codigo: 'MR_REGIMEN_AFECTADO', nombre: 'Régimen afectado', count: 7, rev: 4, rol: 'CAPTURA' },
    { id: 33, codigo: 'MR_EFECTIVIDAD_CONTROLES', nombre: 'Escala de Efectividad de Controles', count: 6, rev: 1, rol: 'CAPTURA' },
    { id: 34, codigo: 'MR_RESPUESTA_RIESGO', nombre: 'Respuesta al riesgo', count: 4, rev: 1, rol: 'CAPTURA' },
    { id: 35, codigo: 'MON_ESTADO_RIESGO', nombre: 'Estado del riesgo', count: 3, rev: 1, rol: 'MONITOREO' },
    { id: 36, codigo: 'MON_ESTADO_CONTROL', nombre: 'Estado del control', count: 3, rev: 1, rol: 'MONITOREO' },
    { id: 40, codigo: 'CAT_NIVEL_RIESGO', nombre: 'Nivel de Riesgo Canonico (1-9)', count: 9, rev: 1, rol: 'CALCULO' },
    { id: 41, codigo: 'CAT_EFECTIVIDAD_ESCALA', nombre: 'Escala de Efectividad de Controles', count: 6, rev: 1, rol: 'CALCULO' },
    { id: 42, codigo: 'CAT_EFECTIVIDAD_NIVEL', nombre: 'Nivel Numerico de Efectividad', count: 6, rev: 1, rol: 'CALCULO' },
    { id: 43, codigo: 'CAT_EFECTIVIDAD_PORCENTAJE', nombre: 'Porcentaje de Efectividad', count: 6, rev: 1, rol: 'CALCULO' }
  ];
  const activos = specs.map((spec, idx) => ({
    id: spec.id,
    codigo: spec.codigo,
    nombre: spec.nombre,
    activo: true,
    version: spec.rev,
    estado: 'PERSISTED',
    hash: String(idx + 1).repeat(64).slice(0, 64),
    rolSemantico: spec.rol,
    elementos: Array.from({ length: spec.count }, (_, i) => ({
      id: spec.id * 100 + i + 1,
      codigo: String(i + 1),
      valor: `${spec.nombre} — Elemento ${i + 1}`,
      orden: i + 1,
      activo: true
    }))
  }));
  const inactivos = [37, 38, 39].map(id => ({
    id,
    codigo: id === 37 ? 'prue' : id === 38 ? 'PRUE' : 'prueba',
    nombre: `Catálogo de prueba ${id}`,
    activo: false,
    version: 1,
    estado: 'LEGACY_REVIEW',
    rolSemantico: null,
    elementos: [{ id: id * 100 + 1, codigo: 'X', valor: 'Inactivo', orden: 1, activo: false }]
  }));
  const deps = activos.filter(c => c.rolSemantico === 'CALCULO').map((c, idx) => ({
    tipo: 'CATALOG',
    codigo: c.codigo,
    versionId: c.id,
    version: 1,
    hash: c.hash,
    revisionCatalogoId: 18 + idx,
    runtimeHash: 'f'.repeat(64)
  }));

  await page.route('**/api/catalogos/matrices**', async route => {
    const pathname = new URL(route.request().url()).pathname;
    if (pathname.endsWith('/matrices/biblioteca/administracion')) {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ flujoGobernadoDisponible: false, catalogos: [...activos, ...inactivos] })
      });
    }
    if (pathname.endsWith('/matrices/biblioteca')) {
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(activos) });
    }
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify([...activos, ...inactivos]) });
  });
  await page.route('**/api/matrices-riesgos/configuracion-calculo/**', async route => {
    const pathname = new URL(route.request().url()).pathname;
    const datos = pathname.endsWith('/recursos/dependencias-publicables') ? deps : [];
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
  });

  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()); });
  page.on('pageerror', err => pageErrors.push(err.message));

  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Configuración de cálculo' }).click();
  await page.getByRole('tab', { name: 'Catálogos' }).click();

  await expect(page.getByRole('heading', { name: 'Catálogos institucionales' })).toBeVisible();
  await expect(page.locator('.catalog-master #buscar-catalogos')).toBeVisible();
  await expect(page.locator('.catalog-detail')).toContainText('Seleccione un catálogo para consultar su información.');
  await expect(page.locator('[data-catalog-count]')).toHaveText('15 catálogos');
  await expect(page.locator('.catalog-record')).toHaveCount(15);
  await expect(page.getByText('Captura y otros')).toHaveCount(0);
  await expect(page.getByText('Biblioteca institucional persistida')).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Información técnica' })).toHaveCount(0);
  await expect(page.locator('#catalogo-info-tecnica')).toHaveCount(0);

  // Homónimos de efectividad de controles se distinguen con aclaración humana sin exponer códigos técnicos
  await expect(page.getByRole('button', { name: 'Consultar catálogo Escala de Efectividad de Controles — Opciones del formulario' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Consultar catálogo Escala de Efectividad de Controles — Referencia de cálculo' })).toBeVisible();
  await expect(page.locator('.catalog-master')).not.toContainText('MR_EFECTIVIDAD_CONTROLES');
  await expect(page.locator('.catalog-master')).not.toContainText('CAT_EFECTIVIDAD_ESCALA');

  // Seleccionar Área responsable (35 elementos) usando su nombre institucional visible
  await page.getByRole('button', { name: 'Consultar catálogo Área responsable' }).click();
  await expect(page.locator('#catalogo-seleccionado-titulo')).toHaveText('Área responsable');
  await expect(page.locator('.catalog-detail')).not.toContainText('MR_AREA_RESPONSABLE');
  await expect(page.locator('.catalog-detail')).not.toContainText('Información técnica');
  await expect(page.locator('#catalogo-info-tecnica')).toHaveCount(0);

  const assertDesktopCatalogGeometry = async (viewport: { width: number; height: number }) => {
    await page.setViewportSize(viewport);
    const g = await page.evaluate(() => {
      const cycleNav = document.querySelector('.matrices-cycle-nav') as HTMLElement | null;
      const calcHeader = document.querySelector('.calculation-workspace__header') as HTMLElement | null;
      const layout = document.querySelector('.catalog-layout') as HTMLElement | null;
      const master = document.querySelector('.catalog-master > .divide-y') as HTMLElement | null;
      const detailBody = document.querySelector('.catalog-detail__body') as HTMLElement | null;
      const cards = Array.from(document.querySelectorAll('.catalog-record')) as HTMLElement[];
      const rows = Array.from(document.querySelectorAll('.catalog-detail__body tbody tr')) as HTMLElement[];
      const masterRect = master?.getBoundingClientRect();
      const detailRect = detailBody?.getBoundingClientRect();
      const visibleCards = masterRect ? cards.filter(c => {
        const r = c.getBoundingClientRect();
        return r.height >= 40 && r.top >= masterRect.top - 1 && r.bottom <= masterRect.bottom + 1;
      }).length : 0;
      const cardOverlap = cards.some((c, i) => i > 0 && c.getBoundingClientRect().top < cards[i - 1].getBoundingClientRect().bottom - 1);
      const visibleRows = detailRect ? rows.filter(row => {
        const r = row.getBoundingClientRect();
        return r.height >= 20 && r.top >= detailRect.top - 1 && r.bottom <= detailRect.bottom + 1;
      }).length : 0;
      return {
        scrollWidth: document.documentElement.scrollWidth,
        clientWidth: document.documentElement.clientWidth,
        cycleNavBottom: cycleNav?.getBoundingClientRect().bottom ?? 0,
        calcHeaderTop: calcHeader?.getBoundingClientRect().top ?? 0,
        layoutHeight: layout?.getBoundingClientRect().height ?? 0,
        visibleCards,
        cardOverlap,
        visibleRows,
        totalCards: cards.length,
        totalRows: rows.length
      };
    });

    expect(g.scrollWidth, `overflow horizontal en ${viewport.width}x${viewport.height}`).toBeLessThanOrEqual(g.clientWidth);
    expect(g.cycleNavBottom, `ciclo-nav solapa cabecera en ${viewport.width}x${viewport.height}`).toBeLessThanOrEqual(g.calcHeaderTop + 1);
    expect(g.layoutHeight, `panel de datos < 300px en ${viewport.width}x${viewport.height}`).toBeGreaterThanOrEqual(300);
    expect(g.visibleCards, `< 4 tarjetas completas sin scroll en ${viewport.width}x${viewport.height}`).toBeGreaterThanOrEqual(4);
    expect(g.cardOverlap, `superposición de tarjetas en ${viewport.width}x${viewport.height}`).toBe(false);
    expect(g.visibleRows, `< 3 filas completas de detalle sin scroll en ${viewport.width}x${viewport.height}`).toBeGreaterThanOrEqual(3);
    expect(g.totalCards).toBe(15);
    expect(g.totalRows).toBe(35);
  };

  for (const vp of [
    { width: 1280, height: 720 },
    { width: 1366, height: 768 },
    { width: 1420, height: 732 },
    { width: 1440, height: 900 },
    { width: 1920, height: 1080 }
  ]) {
    await assertDesktopCatalogGeometry(vp);
  }

  // Verificar scroll al último de 15 catálogos y al elemento 35 en 1280x720
  await page.setViewportSize({ width: 1280, height: 720 });
  const lastCard = page.locator('.catalog-record').last();
  await lastCard.scrollIntoViewIfNeeded();
  await expect(lastCard).toBeVisible();
  const lastRow = page.locator('.catalog-detail__body tbody tr').last();
  await lastRow.scrollIntoViewIfNeeded();
  await expect(lastRow).toContainText('Elemento 35');

  // Incluir inactivos bajo demanda
  await page.getByLabel('Incluir inactivos').check();
  await expect(page.locator('.catalog-record')).toHaveCount(18);
  await page.getByLabel('Incluir inactivos').uncheck();
  await expect(page.locator('.catalog-record')).toHaveCount(15);

  // Verificar 1024x768 y móvil sin overflow ni solapamiento de cabecera
  for (const narrow of [{ width: 1024, height: 768 }, { width: 390, height: 844 }]) {
    await page.setViewportSize(narrow);
    const n = await page.evaluate(() => ({
      scrollWidth: document.documentElement.scrollWidth,
      clientWidth: document.documentElement.clientWidth,
      cycleNavBottom: document.querySelector('.matrices-cycle-nav')?.getBoundingClientRect().bottom ?? 0,
      calcHeaderTop: document.querySelector('.calculation-workspace__header')?.getBoundingClientRect().top ?? 0
    }));
    expect(n.scrollWidth, `overflow en ${narrow.width}x${narrow.height}`).toBeLessThanOrEqual(n.clientWidth);
    expect(n.cycleNavBottom, `solapamiento en ${narrow.width}x${narrow.height}`).toBeLessThanOrEqual(n.calcHeaderTop + 1);
  }

  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
});

test('N5-UX-NAV: la barra superior del ciclo mantiene geometría idéntica en las 5 vistas y Reglas de cálculo presenta ficha funcional clara', async ({ page }) => {
  await page.route('**/api/catalogos/matrices**', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify([])
  }));
  await page.route('**/api/matrices-riesgos/metodologia/vigente', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({
      success: true,
      datos: {
        versionFormularioId: 10,
        codigo: 'MATRIZ_RIESGOS_LAFT_V1',
        version: 1,
        secciones: [],
        catalogos: [],
        reglas: [{ codigo: 'CALCULO_VRI_VRR', version: '1.0', algoritmoId: 'MATRICES_VRI_ADITIVO_1_9' }]
      }
    })
  }));
  await page.route('**/api/matrices-riesgos/configuracion-calculo/**', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: [] })
  }));

  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()); });
  page.on('pageerror', err => pageErrors.push(err.message));

  await page.setViewportSize({ width: 1366, height: 768 });
  await page.goto('/matrices-riesgos');
  await expect(page.locator('.matrices-cycle-nav')).toBeVisible();

  const measureCycleBar = async () => page.evaluate(() => {
    const scroller = document.getElementById('contenido-principal');
    if (scroller) scroller.scrollTop = 0;
    const nav = document.querySelector('.matrices-cycle-nav') as HTMLElement | null;
    const heading = document.querySelector('#titulo-ciclo-integral-matrices') as HTMLElement | null;
    const subtitle = document.querySelector('.matrices-cycle-nav p') as HTMLElement | null;
    const buttons = Array.from(document.querySelectorAll('.matrices-cycle-nav__tabs button')) as HTMLElement[];
    const rect = (el: HTMLElement | null) => {
      if (!el) return null;
      const r = el.getBoundingClientRect();
      return { x: r.x, y: r.y, right: r.right, width: r.width, height: r.height };
    };
    return {
      position: nav ? getComputedStyle(nav).position : '',
      className: nav?.className ?? '',
      scrollerClientWidth: scroller?.clientWidth ?? window.innerWidth,
      headingVisible: !!heading && heading.getBoundingClientRect().height > 0,
      subtitleVisible: !!subtitle && subtitle.getBoundingClientRect().height > 0,
      nav: rect(nav),
      buttons: buttons.map(b => ({ label: b.textContent?.trim() ?? '', rect: rect(b) }))
    };
  });

  const baseline = await measureCycleBar();
  expect(baseline.position).toBe('static');
  expect(baseline.headingVisible).toBe(true);
  expect(baseline.subtitleVisible).toBe(true);
  expect(baseline.buttons).toHaveLength(5);

  const views = ['Riesgos', 'Mitigación', 'Monitoreo', 'Configuración de cálculo', 'Matriz y evaluaciones'];
  for (const label of views) {
    await page.locator('.matrices-cycle-nav__tabs').getByRole('button', { name: label, exact: true }).click();
    const current = await measureCycleBar();
    const scrollbarDelta = current.scrollerClientWidth - baseline.scrollerClientWidth;
    expect(current.position, `position static en ${label}`).toBe('static');
    expect(current.className, `clases de barra idénticas en ${label}`).toBe(baseline.className);
    expect(current.headingVisible, `título visible en ${label}`).toBe(true);
    expect(current.subtitleVisible, `subtítulo visible en ${label}`).toBe(true);
    expect(current.nav, `barra en ${label}`).not.toBeNull();
    expect(Math.abs(current.nav!.x - baseline.nav!.x), `nav.x en ${label}`).toBeLessThanOrEqual(1);
    expect(Math.abs(current.nav!.y - baseline.nav!.y), `nav.y en ${label}`).toBeLessThanOrEqual(1);
    expect(Math.abs(current.nav!.width - (baseline.nav!.width + scrollbarDelta)), `nav.width en ${label}`).toBeLessThanOrEqual(1);
    expect(Math.abs(current.nav!.height - baseline.nav!.height), `nav.height en ${label}`).toBeLessThanOrEqual(1);
    expect(current.buttons).toHaveLength(5);
    for (let i = 0; i < 5; i++) {
      const b0 = baseline.buttons[i].rect!;
      const b1 = current.buttons[i].rect!;
      expect(Math.abs((b1.x - current.nav!.right) - (b0.x - baseline.nav!.right)), `botón ${i} alineación horizontal en ${label}`).toBeLessThanOrEqual(1);
      expect(Math.abs(b1.y - b0.y), `botón ${i} y en ${label}`).toBeLessThanOrEqual(1);
      expect(Math.abs(b1.width - b0.width), `botón ${i} width en ${label}`).toBeLessThanOrEqual(1);
      expect(Math.abs(b1.height - b0.height), `botón ${i} height en ${label}`).toBeLessThanOrEqual(1);
    }
  }

  // Verificar ficha funcional de Reglas de cálculo sin jerga técnica
  await page.locator('.matrices-cycle-nav__tabs').getByRole('button', { name: 'Configuración de cálculo', exact: true }).click();
  await page.getByRole('tab', { name: 'Reglas de cálculo' }).click();
  await expect(page.getByText('Cálculo del riesgo inherente y residual')).toBeVisible();
  await expect(page.getByText('Matriz de Riesgos LA/FT')).toBeVisible();
  await expect(page.getByText('Escala aditiva de riesgo (1 a 9)')).toBeVisible();
  await expect(page.locator('.calculation-workspace')).not.toContainText('CALCULO_VRI_VRR');
  await expect(page.locator('.calculation-workspace')).not.toContainText('MATRICES_VRI_ADITIVO_1_9');
  await expect(page.locator('.calculation-workspace')).not.toContainText('MATRIZ_RIESGOS_LAFT_V1');
  await expect(page.locator('.calculation-workspace')).not.toContainText('IDENTIDAD DE REGLA');

  expect(consoleErrors).toHaveLength(0);
  expect(pageErrors).toHaveLength(0);
});

test('N5-DOBLE-PANEL y N5-CAT-GESTOR: mantiene geometría fija de dos tarjetas en 4 pestañas y opera gestión gobernada de catálogos centrales', async ({ page }) => {
  const formulas = [
    { id: 1, codigo: 'F01_VRI', nombre: 'Valor del riesgo inherente', estado: 'ACTIVE', versionRow: 1 },
    { id: 2, codigo: 'F02_NIVEL', nombre: 'Nivel de riesgo inherente', estado: 'ACTIVE', versionRow: 1 }
  ];
  const funciones = [
    { id: 10, codigo: 'IF', nombre: 'Condicional (IF)', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 },
    { id: 11, codigo: 'MAX', nombre: 'Máximo (MAX)', categoria: 'CALCULO', estado: 'ACTIVE', versionRow: 1 }
  ];
  const parametros = [
    { id: 20, codigo: 'PESO_PREV', nombre: 'Peso control preventivo', tipo: 'DECIMAL', estado: 'ACTIVE', versionRow: 1 }
  ];
  const catalogosState: Array<{
    id: number;
    codigo: string;
    nombre: string;
    activo: boolean;
    version: number;
    estado: string;
    hash?: string;
    rolSemantico: string;
    elementos: Array<{ id: number; codigo: string; valor: string; orden: number; activo: boolean }>;
  }> = [
    {
      id: 101, codigo: 'MR_AREA_PRINCIPAL', nombre: 'Área principal', activo: true, version: 1, estado: 'APPROVED',
      hash: 'a'.repeat(64), rolSemantico: 'CAPTURA',
      elementos: [
        { id: 1001, codigo: '1', valor: 'Gerencia General', orden: 1, activo: true },
        { id: 1003, codigo: '2', valor: 'Gerencia Financiera', orden: 2, activo: true }
      ]
    },
    {
      id: 102, codigo: 'MR_TIPO_RIESGO', nombre: 'Tipo de riesgo', activo: true, version: 1, estado: 'APPROVED',
      hash: 'b'.repeat(64), rolSemantico: 'CAPTURA',
      elementos: [
        { id: 1002, codigo: '1', valor: 'Operativo', orden: 1, activo: true },
        { id: 1004, codigo: '2', valor: 'Legal', orden: 2, activo: true }
      ]
    }
  ];
  let nextCatId = 200;
  let nextElemId = 2000;
  let createdCatalogPosts = 0;
  let createdElementPosts = 0;
  const catalogEditRequests: string[] = [];
  const catalogElementActions: Array<{ method: string; path: string; body: unknown }> = [];
  let failFirstCatalogPut = true;

  await page.route('**/api/matrices-riesgos/configuracion-calculo/**', async route => {
    const pathname = new URL(route.request().url()).pathname;
    let datos: unknown = [];
    if (pathname.endsWith('/formulas')) datos = formulas;
    else if (pathname.endsWith('/funciones')) datos = funciones;
    else if (pathname.endsWith('/parametros')) datos = parametros;
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
  });

  await page.route('**/api/catalogos/matrices**', async route => {
    const req = route.request();
    const pathname = new URL(req.url()).pathname;
    if (req.method() === 'GET' && pathname.endsWith('/matrices/biblioteca/administracion')) {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ flujoGobernadoDisponible: true, catalogos: catalogosState })
      });
    }
    if (req.method() === 'GET' && pathname.endsWith('/matrices/biblioteca')) {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(catalogosState.filter(c => c.activo))
      });
    }
    if (req.method() === 'POST' && pathname.endsWith('/matrices')) {
      createdCatalogPosts++;
      const body = req.postDataJSON() as { codigo: string; nombre: string; rolSemantico?: string };
      const id = nextCatId++;
      catalogosState.push({
        id,
        codigo: body.codigo,
        nombre: body.nombre,
        activo: false,
        version: 1,
        estado: 'DRAFT',
        rolSemantico: body.rolSemantico ?? 'CAPTURA',
        elementos: []
      });
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(id) });
    }
    if (req.method() === 'POST' && /\/matrices\/\d+\/versiones$/.test(pathname)) {
      catalogEditRequests.push('POST');
      const idMatch = pathname.match(/\/matrices\/(\d+)\/versiones$/);
      const sourceId = idMatch ? Number(idMatch[1]) : 0;
      const published = catalogosState.find(c => c.id === sourceId && c.estado === 'APPROVED');
      if (!published) throw new Error('Falta el catálogo publicado del escenario');
      const id = nextCatId++;
      catalogosState.push({
        ...published, id, version: 2, activo: false, estado: 'DRAFT', hash: undefined,
        elementos: published.elementos.map(elemento => ({ ...elemento, id: nextElemId++ }))
      });
      return route.fulfill({ status: 200, json: id });
    }
    if (req.method() === 'PUT' && /^\/api\/catalogos\/matrices\/\d+\/guardar-cambios$/.test(pathname)) {
      catalogEditRequests.push('PUT_BATCH');
      const idMatch = pathname.match(/\/matrices\/(\d+)\/guardar-cambios$/);
      const targetId = idMatch ? Number(idMatch[1]) : 0;
      const target = catalogosState.find(c => c.id === targetId);
      if (!target) return route.fulfill({ status: 404, json: { mensaje: 'No encontrado' } });
      if (targetId === 101 && failFirstCatalogPut) {
        failFirstCatalogPut = false;
        return route.fulfill({ status: 500, json: { mensaje: 'Fallo sintético de guardado conjunto' } });
      }
      const body = req.postDataJSON() as {
        nombre: string;
        rolSemantico: string | null;
        elementos: Array<{ id: number | null; codigo: string; valor: string; orden: number; activo: boolean; eliminar?: boolean }>;
      };
      target.nombre = body.nombre;
      target.rolSemantico = body.rolSemantico ?? 'CAPTURA';
      target.elementos = body.elementos
        .filter(e => !e.eliminar)
        .map(e => ({ id: e.id && e.id > 0 ? e.id : nextElemId++, codigo: e.codigo, valor: e.valor, orden: e.orden, activo: e.activo }));
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(target) });
    }
    if (req.method() === 'PUT' && /^\/api\/catalogos\/matrices\/\d+$/.test(pathname)) {
      catalogEditRequests.push('PUT');
      const draft = catalogosState.find(c => pathname.endsWith(`/matrices/${c.id}`) && c.estado === 'DRAFT');
      if (!draft) return route.fulfill({ status: 409, json: false });
      if (failFirstCatalogPut) {
        failFirstCatalogPut = false;
        return route.fulfill({ status: 500, json: { message: 'Fallo sintético de actualización del catálogo' } });
      }
      const body = req.postDataJSON() as { nombre: string; rolSemantico: string };
      draft.nombre = body.nombre;
      draft.rolSemantico = body.rolSemantico;
      return route.fulfill({ status: 200, json: true });
    }
    if (req.method() === 'PUT' && /\/matrices\/elementos\/\d+$/.test(pathname)) {
      const body = req.postDataJSON() as { valor: string; orden: number; activo: boolean };
      catalogElementActions.push({ method: req.method(), path: pathname, body });
      const elementId = Number(pathname.split('/').at(-1));
      const element = catalogosState.flatMap(c => c.elementos).find(item => item.id === elementId);
      if (!element) return route.fulfill({ status: 404, json: false });
      Object.assign(element, body);
      return route.fulfill({ status: 200, json: true });
    }
    if (req.method() === 'POST' && /\/matrices\/\d+\/elementos\/reordenar$/.test(pathname)) {
      const body = req.postDataJSON() as { elementoId: number; vecinoId: number; elementoOrdenEsperado: number; vecinoOrdenEsperado: number };
      catalogElementActions.push({ method: req.method(), path: pathname, body });
      const idMatch = pathname.match(/\/matrices\/(\d+)\/elementos\/reordenar$/);
      const catalogId = idMatch ? Number(idMatch[1]) : 0;
      const catalog = catalogosState.find(c => c.id === catalogId);
      const element = catalog?.elementos.find(item => item.id === body.elementoId);
      const neighbor = catalog?.elementos.find(item => item.id === body.vecinoId);
      if (!element || !neighbor) return route.fulfill({ status: 409, json: false });
      [element.orden, neighbor.orden] = [neighbor.orden, element.orden];
      return route.fulfill({ status: 200, json: true });
    }
    if (req.method() === 'POST' && pathname.endsWith('/elementos')) {
      createdElementPosts++;
      const body = req.postDataJSON() as { codigo: string; valor: string; orden: number };
      const idMatch = pathname.match(/\/matrices\/(\d+)\/elementos$/);
      const catId = idMatch ? Number(idMatch[1]) : 0;
      const cat = catalogosState.find(c => c.id === catId);
      const elemId = nextElemId++;
      cat?.elementos.push({ id: elemId, codigo: body.codigo, valor: body.valor, orden: body.orden, activo: true });
      return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(elemId) });
    }
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(catalogosState) });
  });

  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()); });
  page.on('pageerror', err => pageErrors.push(err.message));

  const measurePanels = async () => page.evaluate(() => {
    const master = document.querySelector('.config-master-panel') as HTMLElement | null;
    const detail = document.querySelector('.config-detail-panel') as HTMLElement | null;
    const toBox = (el: HTMLElement | null) => {
      if (!el) return null;
      const r = el.getBoundingClientRect();
      return { x: r.x, y: r.y, width: r.width, height: r.height };
    };
    return {
      master: toBox(master),
      detail: toBox(detail),
      scrollWidth: document.documentElement.scrollWidth,
      clientWidth: document.documentElement.clientWidth
    };
  });

  const assertSameBox = (
    a: { x: number; y: number; width: number; height: number } | null,
    b: { x: number; y: number; width: number; height: number } | null,
    label: string
  ) => {
    expect(a, `${label} baseline`).not.toBeNull();
    expect(b, `${label} actual`).not.toBeNull();
    expect(Math.abs(a!.x - b!.x), `${label} x`).toBeLessThanOrEqual(1);
    expect(Math.abs(a!.y - b!.y), `${label} y`).toBeLessThanOrEqual(1);
    expect(Math.abs(a!.width - b!.width), `${label} width`).toBeLessThanOrEqual(1);
    expect(Math.abs(a!.height - b!.height), `${label} height`).toBeLessThanOrEqual(1);
  };

  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto('/matrices-riesgos');
  await page.getByRole('button', { name: 'Configuración de cálculo' }).click();

  // Estado inicial sin selección en las 4 pestañas: ambas tarjetas siempre visibles con mensaje breve
  await expect(page.locator('.config-detail-panel')).toContainText('Seleccione una fórmula para consultar su información.');
  await page.getByRole('tab', { name: 'Funciones' }).click();
  await expect(page.locator('.config-detail-panel')).toContainText('Seleccione una función para consultar su información.');
  await page.getByRole('tab', { name: 'Parámetros' }).click();
  await expect(page.locator('.config-detail-panel')).toContainText('Seleccione un parámetro para consultar su información.');
  await page.getByRole('tab', { name: 'Catálogos' }).click();
  await expect(page.locator('.config-master-panel #buscar-catalogos')).toBeVisible();
  await expect(page.locator('.config-detail-panel')).toContainText('Seleccione un catálogo para consultar su información.');

  for (const vp of [
    { width: 1280, height: 720 },
    { width: 1366, height: 768 },
    { width: 1420, height: 732 },
    { width: 1440, height: 900 },
    { width: 1920, height: 1080 }
  ]) {
    await page.setViewportSize(vp);
    await page.getByRole('tab', { name: 'Fórmulas' }).click();
    const formulaBase = await measurePanels();
    expect(formulaBase.scrollWidth).toBeLessThanOrEqual(formulaBase.clientWidth);

    // Seleccionar fórmula y cambiar selección: ambas tarjetas conservan dimensiones exactas
    await page.locator('.config-master-panel .divide-y button').first().click();
    const formulaSelected = await measurePanels();
    assertSameBox(formulaBase.master, formulaSelected.master, `Fórmulas master ${vp.width}x${vp.height}`);
    assertSameBox(formulaBase.detail, formulaSelected.detail, `Fórmulas detail ${vp.width}x${vp.height}`);

    await page.locator('.config-master-panel .divide-y button').nth(1).click();
    const formulaSecond = await measurePanels();
    assertSameBox(formulaBase.master, formulaSecond.master, `Fórmulas segunda selección master ${vp.width}x${vp.height}`);
    assertSameBox(formulaBase.detail, formulaSecond.detail, `Fórmulas segunda selección detail ${vp.width}x${vp.height}`);

    // Funciones -> misma geometría
    await page.getByRole('tab', { name: 'Funciones' }).click();
    const funcBox = await measurePanels();
    assertSameBox(formulaBase.master, funcBox.master, `Funciones master ${vp.width}x${vp.height}`);
    assertSameBox(formulaBase.detail, funcBox.detail, `Funciones detail ${vp.width}x${vp.height}`);

    // Parámetros con 1 registro conserva la misma altura completa que Fórmulas
    await page.getByRole('tab', { name: 'Parámetros' }).click();
    const paramBox = await measurePanels();
    assertSameBox(formulaBase.master, paramBox.master, `Parámetros master ${vp.width}x${vp.height}`);
    assertSameBox(formulaBase.detail, paramBox.detail, `Parámetros detail ${vp.width}x${vp.height}`);

    // Catálogos comparte exactamente el mismo estándar de dos tarjetas
    await page.getByRole('tab', { name: 'Catálogos' }).click();
    const catBox = await measurePanels();
    assertSameBox(formulaBase.master, catBox.master, `Catálogos master ${vp.width}x${vp.height}`);
    assertSameBox(formulaBase.detail, catBox.detail, `Catálogos detail ${vp.width}x${vp.height}`);
  }

  // Verificar crear/cancelar sin escrituras y crear borrador + elemento gobernado en 1280x720
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.getByRole('tab', { name: 'Catálogos' }).click();
  await page.getByRole('button', { name: 'Nuevo catálogo' }).click();
  await page.locator('#input-cat-codigo').fill('MR_CANCELADO');
  await page.locator('#input-cat-nombre').fill('Cancelado');
  await page.getByRole('button', { name: 'Cancelar edición de catálogo' }).click();
  const descarteCreacion = page.locator('.swal2-popup.institutional-confirmation');
  await expect(descarteCreacion).toContainText('Cambios pendientes sin guardar');
  await expect(descarteCreacion.getByRole('button', { name: 'Guardar cambios' })).toBeVisible();
  await expect(descarteCreacion.getByRole('button', { name: 'Descartar cambios' })).toBeVisible();
  await expect(descarteCreacion.getByRole('button', { name: 'Continuar editando' })).toBeVisible();
  await confirmarAccionInstitucional(page, 'Descartar cambios');
  await expect(page.locator('#input-cat-codigo')).toHaveCount(0);
  expect(createdCatalogPosts).toBe(0);

  await page.getByRole('button', { name: 'Nuevo catálogo' }).click();
  await page.locator('#input-cat-codigo').fill('MR_CANAL_UAT');
  await page.locator('#input-cat-nombre').fill('Canales de atención UAT');
  const createCatalogResponse = page.waitForResponse(
    res => res.request().method() === 'POST' && new URL(res.url()).pathname.endsWith('/api/catalogos/matrices') && res.status() === 200
  );
  await page.locator('#btn-guardar-catalogo-central').click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await createCatalogResponse;
  const createCatalogNotification = page.locator('.swal2-popup.institutional-confirmation');
  await expect(createCatalogNotification).toContainText('Borrador de catálogo creado correctamente.');
  await aceptarNotificacionInstitucional(page, 'Operación completada');
  await expect(page.locator('#catalogo-seleccionado-titulo')).toHaveText('Canales de atención UAT');
  await expect(page.locator('.catalog-master')).toContainText('Canales de atención UAT');
  expect(createdCatalogPosts).toBe(1);

  // A05-R5: agregar elemento se acumula localmente y se persiste en bloque con Guardar cambios
  await page.getByRole('button', { name: 'Agregar elemento al catálogo' }).click();
  await page.locator('#input-elem-cat-codigo').fill('WEB');
  await page.locator('#input-elem-cat-valor').fill('Portal web');
  await page.locator('#btn-guardar-elem-catalogo').click();
  await expect(page.locator('.catalog-detail__body')).toContainText('Portal web');
  expect(createdElementPosts).toBe(0);
  const saveDraftBatchResponse = page.waitForResponse(
    res => res.request().method() === 'PUT' && /\/api\/catalogos\/matrices\/\d+\/guardar-cambios$/.test(new URL(res.url()).pathname) && res.status() === 200
  );
  await page.locator('#btn-guardar-cambios-catalogo').click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await saveDraftBatchResponse;
  const saveDraftNotification = page.locator('.swal2-popup.institutional-confirmation');
  await expect(saveDraftNotification).toContainText('Cambios del catálogo guardados correctamente.');
  await aceptarNotificacionInstitucional(page, 'Operación completada');
  await expect(page.locator('.catalog-detail__body')).toContainText('Portal web');

  // A05-R5: edición directa de catálogo vigente (id=101, v1) sin POST /versiones; error 500 conserva cambios pendientes y reintento guarda
  await page.locator('.catalog-master').getByText('Área principal', { exact: true }).click();
  const requestsBeforeDirect = catalogEditRequests.length;
  await page.getByRole('button', { name: 'Editar catálogo', exact: true }).click();
  await page.locator('#input-cat-nombre').fill('Área principal editada');
  await page.locator('#select-cat-finalidad').selectOption('MONITOREO');
  await page.locator('#btn-guardar-catalogo-central').click();
  expect(catalogEditRequests.length).toBe(requestsBeforeDirect);
  await expect(page.locator('[data-catalog-pending-banner]')).toBeVisible();

  expectHttpResponse({
    status: 500,
    method: 'PUT',
    path: '/api/catalogos/matrices/101/guardar-cambios',
    count: 1,
    reason: 'Fallo sintético controlado para verificar que los cambios pendientes se conservan y el reintento persiste.'
  });
  await page.locator('#btn-guardar-cambios-catalogo').click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await aceptarNotificacionInstitucional(page, 'No se pudo completar la operación');
  await expect(page.locator('[data-catalog-pending-banner]')).toBeVisible();
  await expect(page.locator('#catalogo-seleccionado-titulo')).toHaveText('Área principal editada');

  const retryDirectResponse = page.waitForResponse(
    res => res.request().method() === 'PUT' && new URL(res.url()).pathname === '/api/catalogos/matrices/101/guardar-cambios' && res.status() === 200
  );
  await page.locator('#btn-guardar-cambios-catalogo').click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await retryDirectResponse;
  const retryNotification = page.locator('.swal2-popup.institutional-confirmation');
  await expect(retryNotification).toContainText('Cambios del catálogo guardados correctamente.');
  await aceptarNotificacionInstitucional(page, 'Operación completada');
  expect(catalogEditRequests.filter(m => m === 'POST')).toHaveLength(0);
  expect(catalogosState.find(c => c.id === 101)?.nombre).toBe('Área principal editada');
  expect(catalogosState.find(c => c.id === 101)?.version).toBe(1);
  expect(catalogosState.find(c => c.id === 101)?.rolSemantico).toBe('MONITOREO');

  // A05-R5: reordenar y desactivar elementos sin confirmaciones ni HTTP inmediato; guardado conjunto en un solo PUT
  await page.locator('.catalog-master').getByText('Tipo de riesgo', { exact: true }).click();
  const requestsBeforeReorder = catalogEditRequests.length + catalogElementActions.length;
  await page.getByRole('button', { name: 'Mover elemento hacia abajo' }).first().click();
  await expect(page.locator('.swal2-popup.institutional-confirmation')).toHaveCount(0);
  await page.getByRole('button', { name: 'Desactivar elemento' }).first().click();
  await expect(page.locator('.swal2-popup.institutional-confirmation')).toHaveCount(0);
  expect(catalogEditRequests.length + catalogElementActions.length).toBe(requestsBeforeReorder);
  const saveReorderBatch = page.waitForResponse(
    res => res.request().method() === 'PUT' && /\/api\/catalogos\/matrices\/\d+\/guardar-cambios$/.test(new URL(res.url()).pathname) && res.status() === 200
  );
  await page.locator('#btn-guardar-cambios-catalogo').click();
  await confirmarAccionInstitucional(page, 'Guardar cambios');
  await saveReorderBatch;
  const reorderNotification = page.locator('.swal2-popup.institutional-confirmation');
  await expect(reorderNotification).toContainText('Cambios del catálogo guardados correctamente.');
  await aceptarNotificacionInstitucional(page, 'Operación completada');
  expect(catalogosState.filter(c => c.codigo === 'MR_TIPO_RIESGO' && c.estado === 'DRAFT')).toHaveLength(0);

  // A05-R5: diálogo de 3 acciones al salir con cambios pendientes (Continuar editando / Descartar cambios)
  await page.getByRole('button', { name: 'Editar catálogo', exact: true }).click();
  const catalogNameInput = page.locator('#input-cat-nombre');
  await catalogNameInput.fill('Cambio local sin guardar');
  const mutationsBeforeDiscard = catalogEditRequests.length + catalogElementActions.length;
  await page.getByRole('button', { name: 'Cancelar edición de catálogo' }).click();
  let discardPending = page.locator('.swal2-popup.institutional-confirmation');
  await expect(discardPending).toContainText('Cambios pendientes sin guardar');
  await expect(discardPending.getByRole('button', { name: 'Guardar cambios' })).toBeVisible();
  await expect(discardPending.getByRole('button', { name: 'Descartar cambios' })).toBeVisible();
  await expect(discardPending.getByRole('button', { name: 'Continuar editando' })).toBeVisible();
  await discardPending.getByRole('button', { name: 'Continuar editando' }).click();
  await expect(catalogNameInput).toHaveValue('Cambio local sin guardar');
  expect(catalogEditRequests.length + catalogElementActions.length).toBe(mutationsBeforeDiscard);
  await page.getByRole('button', { name: 'Cancelar edición de catálogo' }).click();
  discardPending = page.locator('.swal2-popup.institutional-confirmation');
  await discardPending.getByRole('button', { name: 'Descartar cambios' }).click();
  await expect(catalogNameInput).toHaveCount(0);
  expect(catalogEditRequests.length + catalogElementActions.length).toBe(mutationsBeforeDiscard);

  // Responsive 1024x768 y 390x844 sin overflow horizontal
  for (const narrow of [{ width: 1024, height: 768 }, { width: 390, height: 844 }]) {
    await page.setViewportSize(narrow);
    const n = await measurePanels();
    expect(n.scrollWidth, `overflow en ${narrow.width}x${narrow.height}`).toBeLessThanOrEqual(n.clientWidth);
  }

  const controlledResourceError = 'Failed to load resource: the server responded with a status of 500 (Internal Server Error)';
  const controlledResourceErrors = consoleErrors.filter(message => message === controlledResourceError);
  expect(controlledResourceErrors).toHaveLength(1);
  expect(consoleErrors.filter(message => message !== controlledResourceError)).toEqual([]);
  expect(pageErrors).toHaveLength(0);
});
