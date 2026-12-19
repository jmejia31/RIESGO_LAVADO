import { expect, test, expectHttpResponse, expectRequestFailure } from './support/telemetry-test';
import type { Locator, Page, Response } from '@playwright/test';
import { createHash } from 'node:crypto';

type Fixture = { riskId: number; riskCode: string; versionId: number; familyId: number; versionCode: string; areaOnlyUserId: number; ugrOnlyUserId: number; bothUserId: number; neitherUserId: number; definition: { secciones: Array<Record<string, unknown>> } };
type MatrixProjectionField = { fieldNumber: number; fieldLabel: string; value: unknown; state: string };

async function aceptarNotificacionInstitucional(page: Page, mensaje: string): Promise<void> {
  const notification = page.getByRole('dialog', { name: /Notificación institucional/ });
  await expect(notification).toBeVisible();
  await expect(notification).toContainText(mensaje);
  await expect(page.locator('.institutional-confirmation')).toHaveCount(1);
  await notification.getByRole('button', { name: 'Aceptar', exact: true }).click();
  await expect(notification).toHaveCount(0);
}

function expectedProjectionDisplay(field: MatrixProjectionField): string {
  if (field.value === null || field.value === undefined) {
    return ['NOT_APPLICABLE', 'ABSENT_CONTROL_PROJECTED'].includes(field.state) ? 'No aplica' : 'Sin dato';
  }
  const controlType = field.fieldNumber === 20 ? 'preventivo'
    : field.fieldNumber === 24 ? 'detectivo'
      : field.fieldNumber === 28 ? 'correctivo' : null;
  if (controlType) {
    const descriptions = (Array.isArray(field.value) ? field.value : String(field.value).split(/\r?\n/))
      .map((item, index) => {
        const rawValue = typeof item === 'object' && item !== null
          ? (item as Record<string, unknown>)['value'] ?? (item as Record<string, unknown>)['description'] ?? item
          : item;
        return `Control ${controlType} ${index + 1}\n${String(rawValue).replace(/^\d+\.\s*/, '')}`;
      });
    return descriptions.join('\n');
  }
  if ([23, 27, 31, 33].includes(field.fieldNumber)) {
    const percentagePoints = typeof field.value === 'number' ? field.value : Number(field.value);
    if (Number.isFinite(percentagePoints) && percentagePoints >= 0 && percentagePoints <= 100) {
      return `${new Intl.NumberFormat('es-HN', { maximumFractionDigits: 2 }).format(percentagePoints)}%`;
    }
  }
  if (Array.isArray(field.value)) {
    return field.value.map((item, index) => {
      if (item === null || item === undefined || item === '') return `${index + 1}. [Sin dato]`;
      if (typeof item !== 'object') return `${index + 1}. ${String(item)}`;
      const record = item as Record<string, unknown>;
      const ordinalIndex = record['planOrdinalIndex'] ?? record['ordinalIndex'] ?? record['activityOrdinalIndex'];
      const value = record['value'] ?? record['displayValue'] ?? record['description'] ?? record['text'];
      return `${ordinalIndex ?? index + 1}. ${value === null || value === undefined || value === '' ? '[Sin dato]' : String(value)}`;
    }).join('\n');
  }
  if (typeof field.value === 'object') {
    const record = field.value as Record<string, unknown>;
    const value = record['value'] ?? record['displayValue'] ?? record['text'];
    return value === null || value === undefined ? JSON.stringify(field.value) ?? '—' : String(value);
  }
  return String(field.value);
}

async function assertRenderedMatrixMatchesProjection(matrix: Locator, fields: MatrixProjectionField[]): Promise<number> {
  const rendered = await matrix.locator('[data-matrix-field]').evaluateAll(elements => {
    const seen = new Set<number>();
    return elements.flatMap(element => {
      const fieldNumber = Number(element.getAttribute('data-matrix-field'));
      if (!Number.isFinite(fieldNumber) || seen.has(fieldNumber)) return [];
      seen.add(fieldNumber);
      const label = element.querySelector('dt, h4, h6')?.textContent?.trim().replace(/^\d{1,2}\s*[·.]\s*/, '').trim() ?? '';
      const value = fieldNumber === 42
        ? [...element.querySelectorAll('[data-matrix-activity] > p:first-child')]
          .map(activity => activity.textContent?.trim() ?? '').join('\n')
        : (element.querySelector('dd, p[aria-readonly="true"], p') as HTMLElement | null)?.innerText.trim() ?? '';
      return [{ fieldNumber, label, value }];
    });
  });
  const orderedFields = [...fields].sort((left, right) => left.fieldNumber - right.fieldNumber);
  expect(rendered.map(field => field.fieldNumber)).toEqual(Array.from({ length: 82 }, (_, index) => index + 1));
  expect(orderedFields.map(field => field.fieldNumber)).toEqual(Array.from({ length: 82 }, (_, index) => index + 1));
  expect(rendered.map(field => field.label)).toEqual(orderedFields.map(field => field.fieldLabel));

  const renderedByNumber = new Map(rendered.map(field => [field.fieldNumber, field]));
  const renderedActivities = await matrix.locator('[data-matrix-activity] > p:first-child').allTextContents();
  const renderedActivityField = renderedByNumber.get(42);
  if (renderedActivityField) renderedByNumber.set(42, {
    ...renderedActivityField,
    value: renderedActivities.map(value => value.trim()).join('\n')
  });
  const renderedActivityCount = await matrix.locator('[data-matrix-activity]').count();
  const renderedActivityCountField = renderedByNumber.get(43);
  if (renderedActivityCountField) renderedByNumber.set(43, { ...renderedActivityCountField, value: String(renderedActivityCount) });
  // F40 is a repeater section heading; its descendants contain the actual
  // values. F42 is compared against the visible activity descriptions below.
  const comparableValues = orderedFields.filter(field => field.fieldNumber !== 40
    && field.fieldNumber !== 42 && field.fieldNumber !== 43 && field.fieldNumber !== 70
    && (field.value === null || typeof field.value !== 'object'));
  expect(comparableValues.length).toBeGreaterThanOrEqual(40);
  for (const field of comparableValues) {
    const renderedValue = renderedByNumber.get(field.fieldNumber)?.value ?? '';
    const expectedValue = expectedProjectionDisplay(field);
    if (expectedValue === 'Sin dato' && /^(sin datos?|—|-)\.?$/i.test(renderedValue)) continue;
    if (field.fieldNumber >= 72 && field.fieldNumber <= 80) {
      const normalizeToken = (value: string): string => value
        .normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase().replace(/[^a-z0-9]/g, '');
      const expectedTokens = expectedValue.split(/\r?\n/)
        .map(line => line.replace(/^\s*\d+\.\s*/, '').trim())
        .filter(value => value && !/^(sin dato|sin datos|no aplica|—|-)\.?$/i.test(value));
      const renderedToken = normalizeToken(renderedValue);
      for (const expectedToken of expectedTokens) {
        expect(renderedToken, `F${field.fieldNumber} projected monitoring value is absent from rendered controls`)
          .toContain(normalizeToken(expectedToken));
      }
      continue;
    }
    if (field.fieldNumber === 71 && expectedValue === 'Pendiente de monitoreo' && renderedValue === '—') continue;
    if (field.fieldNumber === 32) {
      const normalizeAutomationValues = (value: string): string[] => value.split(/\r?\n/).map(line => line
        .replace(/^\s*\d+\.\s*/, '')
        .replace(/^.*?—\s*/, '')
        .normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '')
        .toLocaleLowerCase()
        .trim());
      expect(normalizeAutomationValues(renderedValue), `F32 automation values differ from the Oracle projection`)
        .toEqual(normalizeAutomationValues(expectedValue));
    } else {
      expect(renderedValue, `F${field.fieldNumber} value differs from the Oracle projection`).toBe(expectedValue);
    }
  }
  const activityProjection = orderedFields.find(field => field.fieldNumber === 42);
  expect(activityProjection, 'F42 activity projection is missing').toBeDefined();
  const normalizeActivities = (value: string): string[] => value.split(/\r?\n/).map(line => line
    .replace(/^\s*\d+(?:\.\d+)*\s*/, '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLocaleLowerCase()
    .trim());
  expect(normalizeActivities(renderedByNumber.get(42)?.value ?? ''), 'F42 activities differ from the Oracle projection')
    .toEqual(normalizeActivities(String(activityProjection?.value ?? '')));
  const activityCountProjection = orderedFields.find(field => field.fieldNumber === 43);
  expect(activityCountProjection, 'F43 activity count projection is missing').toBeDefined();
  expect(renderedByNumber.get(43)?.value ?? '0', 'F43 total activity count differs from the Oracle projection')
    .toBe(String(activityCountProjection?.value ?? 0));
  const alertProjection = orderedFields.find(field => field.fieldNumber === 70);
  expect(alertProjection, 'F70 alert projection is missing').toBeDefined();
  const renderedAlerts = renderedByNumber.get(70)?.value ?? '';
  const projectedAlert = String(alertProjection?.value ?? '').replace(/^\s*\d+\.\s*/, '').toLocaleLowerCase();
  expect(renderedAlerts.toLocaleLowerCase(), 'F70 projected alert is absent from the rendered matrix')
    .toContain(projectedAlert);
  console.log(`FULL_MATRIX_VALUE_PARITY=PASS;compared=${comparableValues.length};placeholderFakeRender=NO`);
  return comparableValues.length;
}

function consolidatedRequestMatches(response: Response, search: string, state: string): boolean {
  if (response.request().method() !== 'GET') return false;
  const url = new URL(response.url());
  if (!url.pathname.endsWith('/evaluaciones/consolidadas')) return false;

  const actualSearch = url.searchParams.get('buscar') ?? '';
  const actualState = url.searchParams.get('estado') ?? 'TODOS';
  return actualSearch === search && actualState === state;
}

function waitForConsolidatedRequest(page: Page, search: string, state = 'TODOS'): Promise<Response> {
  return page.waitForResponse(response => consolidatedRequestMatches(response, search, state));
}

async function refreshConsolidatedFor(page: Page, state: string, riskCode: string): Promise<void> {
  const stateFilter = page.locator('#consolidado-estado');
  if (await stateFilter.inputValue() !== state) {
    const stateRequest = waitForConsolidatedRequest(page, await page.locator('#consolidado-buscar').inputValue(), state);
    await stateFilter.selectOption(state);
    expect((await stateRequest).status()).toBe(200);
  }
  const search = page.locator('#consolidado-buscar');
  if (await search.inputValue() !== riskCode) {
    const searchRequest = waitForConsolidatedRequest(page, riskCode, state);
    await search.fill(riskCode);
    expect((await searchRequest).status()).toBe(200);
  }
  const refreshRequest = waitForConsolidatedRequest(page, riskCode, state);
  await page.getByRole('button', { name: 'Actualizar matriz consolidada' }).click();
  expect((await refreshRequest).status()).toBe(200);
}

const critical = [
  /^GET \/api\/matrices-riesgos\/evaluaciones\/estados$/,
  /^POST \/api\/matrices-riesgos\/evaluaciones\/borrador$/,
  /^PUT \/api\/matrices-riesgos\/evaluaciones\/\d+\/borrador$/,
  /^GET \/api\/matrices-riesgos\/evaluaciones\/\d+\/transiciones-permitidas$/,
  /^GET \/api\/matrices-riesgos\/evaluaciones\/\d+\/flujos$/,
  /^POST \/api\/matrices-riesgos\/evaluaciones\/\d+\/transiciones$/,
  /^POST \/api\/matrices-riesgos\/evaluaciones\/calculo-preview$/,
  /^GET \/api\/matrices-riesgos\/evaluaciones\/\d+$/,
  /^GET \/api\/matrices-riesgos\/evaluaciones\/\d+\/proyeccion-institucional$/,
  /^GET \/api\/matrices-riesgos\/mitigacion\/evaluaciones\/\d+\/controles$/,
  /^GET \/api\/matrices-riesgos\/mitigacion\/evaluaciones\/\d+\/planes$/,
  /^GET \/api\/matrices-riesgos\/mitigacion\/evaluaciones\/\d+\/bloque4$/,
  /^GET \/api\/matrices-riesgos\/mitigacion\/planes\/\d+\/actividades$/,
  /^POST \/api\/matrices-riesgos\/mitigacion\/(controles|planes|actividades)$/,
  /^PUT \/api\/matrices-riesgos\/mitigacion\/(planes|actividades)\/\d+$/,
  /^GET \/api\/matrices-riesgos\/monitoreo\/evaluaciones\/\d+\/(alertas|automonitoreo|bloque6)$/,
  /^POST \/api\/matrices-riesgos\/monitoreo\/(alertas|automonitoreo)$/,
  /^PUT \/api\/matrices-riesgos\/monitoreo\/(alertas\/\d+\/estado|controles\/\d+|evaluaciones\/\d+\/observaciones\/(area|ugr))$/,
  /^POST \/api\/matrices-riesgos\/evidencias\/(cargar|vinculos)$/,
  /^DELETE \/api\/matrices-riesgos\/evidencias\/(vinculos|\d+)$/,
];

async function fillAndWaitForIncompleteCalculation(page: Page, action: () => Promise<void>): Promise<void> {
  const responsePromise = page.waitForResponse(response =>
    response.request().method() === 'POST'
    && new URL(response.url()).pathname === '/api/matrices-riesgos/evaluaciones/calculo-preview');
  await action();
  const response = await responsePromise;
  if (process.env['BLOCK12_EXPECT_PREFX_REPRODUCTION'] === 'true') {
    expect(response.status()).toBe(400);
    const rawBody = await response.text();
    expect(rawBody.trim().length).toBeGreaterThan(0);
    const body = JSON.parse(rawBody) as {
      success?: boolean; mensaje?: string;
      status?: number; title?: string; errors?: Record<string, unknown>;
    };
    // The historical host uses AddControllers without Newtonsoft. ApiController model binding
    // can reject this preview with HTTP 400 ValidationProblemDetails (no success/mensaje).
    if (body.success === false) {
      expect(body.mensaje?.trim().length ?? 0).toBeGreaterThan(0);
    } else {
      expect(body.success).toBeUndefined();
      expect(body.status).toBe(400);
      expect(body.title?.trim().length ?? 0).toBeGreaterThan(0);
      expect(body.errors && typeof body.errors === 'object' && !Array.isArray(body.errors)).toBe(true);
      const validationMessages = Object.values(body.errors ?? {}).flatMap(value =>
        Array.isArray(value) ? value : []);
      expect(validationMessages.length).toBeGreaterThan(0);
      expect(validationMessages.every(value => typeof value === 'string' && value.trim().length > 0)).toBe(true);
    }
    console.log('BLOCK12_PREFX_PREVIEW_HTTP=400;BODY_CAPTURED=YES;ERROR_CONTRACT=PASS');
    return;
  }
  expect(response.status()).toBe(200);
  const body = await response.json() as {
    success?: boolean;
    datos?: { listo?: boolean; obligatoriosPendientes?: string[]; mensaje?: string };
  };
  expect(body.success).toBe(true);
  expect(body.datos?.listo).toBe(false);
  expect(body.datos?.obligatoriosPendientes?.length ?? 0).toBeGreaterThan(0);
  console.log(`BLOCK7_PREVIEW_INCOMPLETE=PASS;pending=${body.datos?.obligatoriosPendientes?.length ?? 0}`);
}

function unsignedTestToken(): string {
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode({ nameid: '987654', uid: 'block7-e2e', modulos: '10', exp: Math.floor(Date.now() / 1000) + 3600 })}.`;
}

async function installNonCriticalFixtures(
  page: Page,
  fixture: Fixture,
  evaluation: { id?: number; data?: Record<string, unknown>; state?: string },
  options: { useRealRiskList?: boolean; useRealConsolidated?: boolean } = {},
) {
  const token = unsignedTestToken();
  await page.addInitScript(accessToken => {
    localStorage.setItem('access_token', accessToken);
    localStorage.setItem('rl_session_last_activity_at', String(Date.now()));
    localStorage.setItem('refresh_token', 'e2e-only');
    localStorage.setItem('token_expira', new Date(Date.now() + 3_600_000).toISOString());
  }, token);

  await page.route('**/api/catalogos/modulos', route => route.fulfill({ status: 200, contentType: 'application/json', body: '{"success":true,"datos":[]}' }));
  await page.route('**/api/configuracion/**', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, datos: { nombreSistema: 'SGRLA-IHSS', nombreInstitucion: 'IHSS', timeoutSesion: 30 } }),
  }));
  await page.route('**/api/matrices-riesgos/**', async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    const key = `${method} ${path}`;
    if (options.useRealRiskList && method === 'GET' && path.endsWith('/riesgos/paginado')) {
      await route.continue();
      return;
    }
    if (options.useRealConsolidated && method === 'GET' && (path.endsWith('/consolidado/paginado') || path.endsWith('/evaluaciones/consolidadas'))) {
      await route.continue();
      return;
    }
    if (critical.some(pattern => pattern.test(key))) {
      await route.continue();
      return;
    }

    const family = { famId: fixture.familyId, famCodigo: 'MATRIZ_RIESGOS_LAFT', famNombre: 'Matriz de Riesgos LA/FT', famDescripcion: 'Fixture de prueba', famActivo: true, tieneVersionVigente: true };
    const version = {
      verId: fixture.versionId,
      verFamiliaId: fixture.familyId,
      verCodigo: fixture.versionCode,
      verVersion: 1,
      verJson: JSON.stringify(fixture.definition),
      verHash: 'B'.repeat(64),
      verEstado: 'PUBLISHED',
      verVigente: true,
    };
    const methodology = { versionFormularioId: fixture.versionId, codigo: fixture.versionCode, version: 1, secciones: fixture.definition.secciones, catalogos: [], reglas: [] };
    let datos: unknown = [];

    if (path.endsWith('/evaluaciones/estados')) datos = [
      { codigo: 'APROBADA', etiqueta: 'Aprobada' },
      { codigo: 'BORRADOR', etiqueta: 'Borrador' },
      { codigo: 'CERRADA', etiqueta: 'Cerrada' },
      { codigo: 'EN_REVISION', etiqueta: 'En revisión' },
      { codigo: 'OBSERVADA', etiqueta: 'Observada' },
      { codigo: 'RECHAZADA', etiqueta: 'Rechazada' }
    ];
    else if (path.endsWith('/formulario/version-vigente')) datos = version;
    else if (path.endsWith('/metodologia/vigente')) datos = methodology;
    else if (path.endsWith('/familias/predeterminada')) datos = { configurada: true, familiaId: fixture.familyId, familiaCodigo: family.famCodigo, familiaNombre: family.famNombre };
    else if (path.endsWith('/familias/paginado')) datos = { items: [family], pagina: 1, tamanoPagina: 10, totalRegistros: 1, totalPaginas: 1, totales: { totalFamilias: 1, activas: 1, inactivas: 0, totalVersiones: 1 } };
    else if (path.endsWith('/familias')) datos = [family];
    else if (path.endsWith('/riesgos/paginado')) datos = { items: [{ rieId: fixture.riskId, rieCodigo: fixture.riskCode, rieNombre: 'Riesgo E2E de prueba', rieDescripcion: 'Riesgo desechable Oracle', rieActivo: true }], pagina: 1, tamanoPagina: 200, totalRegistros: 1, totalPaginas: 1 };
    else if (path.endsWith('/riesgos') && method === 'GET') datos = [{ rieId: fixture.riskId, rieCodigo: fixture.riskCode, rieNombre: 'Riesgo E2E de prueba', rieDescripcion: 'Riesgo desechable Oracle', rieActivo: true }];
    else if (path.endsWith('/evaluaciones') && method === 'GET') datos = {
      items: evaluation.id ? [{ evaId: evaluation.id, evaRiesgoId: fixture.riskId, riesgoCodigo: fixture.riskCode, riesgoNombre: 'Riesgo E2E de prueba', evaVersionId: fixture.versionId, versionCodigo: fixture.versionCode, versionNumero: 1, estado: evaluation.state ?? 'BORRADOR', fechaEval: new Date().toISOString() }] : [],
      pagina: 1, registrosPorPagina: 10, totalRegistros: evaluation.id ? 1 : 0, totalPaginas: 1,
    };
    else if (path.endsWith('/formularios/historial')) datos = [version];
    else if (/\/formularios\/\d+$/.test(path) && method === 'GET') datos = version;
    else if (/\/metodologia\/version\/\d+$/.test(path)) datos = methodology;

    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, datos }) });
  });
}

test('Block 7/9 real browser certifies draft, mitigation, monitoring and evidence against Oracle', async ({ page, request }, testInfo) => {
  // Real Oracle lifecycle includes several sequential UI/API flows; the default 30s can expire before the final assertions.
  test.setTimeout(90_000);
  const required = process.env['RL_BLOCK7_REAL_E2E_REQUIRED'] === 'true'
    && process.env['RL_BLOCK9_REAL_E2E_REQUIRED'] === 'true';
  test.skip(!required, 'The real Oracle browser suite requires the explicit Block 7 and Block 9 disposable CI opt-ins.');
  if (process.env['BLOCK12_EXPECT_PREFX_REPRODUCTION'] === 'true') {
    expectHttpResponse({
      status: 400,
      method: 'POST',
      path: '/api/matrices-riesgos/evaluaciones/calculo-preview',
      minCount: 4,
      maxCount: 8,
      reason: 'The historical pre-fix fixture rejects incomplete preview requests before the full-matrix defect.',
    });
  }
  expectHttpResponse({
    status: 409,
    method: 'PUT',
    pathIncludes: '/borrador',
    reason: 'The stale concurrent browser editor is expected to be rejected.',
  });
  expectRequestFailure({
    method: 'POST',
    path: '/api/matrices-riesgos/evaluaciones/calculo-preview',
    protocol: 'http:',
    errorText: 'net::ERR_ABORTED',
    maxCount: 1,
    reason: 'Angular may cancel an in-flight preview when the editor navigates or closes; server errors remain critical.',
  });
  await page.setViewportSize({ width: 1280, height: 900 });

  const fixtureResponse = await request.get('http://127.0.0.1:5043/__e2e/fixture');
  expect(fixtureResponse.ok()).toBeTruthy();
  const fixture = await fixtureResponse.json() as Fixture;
  const evaluation: { id?: number; data?: Record<string, unknown>; state?: string } = {};
  const criticalResponses = new Set<string>();
  page.on('response', response => {
    const url = new URL(response.url());
    if (url.port !== '5043' || !['localhost', '127.0.0.1'].includes(url.hostname)) return;
    const key = `${response.request().method()} ${url.pathname}`;
    if (critical.some(pattern => pattern.test(key)) && response.status() < 500) criticalResponses.add(key.replace(/\/\d+(?=\/|$)/g, '/{id}'));
  });

  await installNonCriticalFixtures(page, fixture, evaluation, { useRealConsolidated: true });
  await page.goto('/matrices-riesgos');
  await expect(page.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  await page.getByRole('button', { name: 'Nueva evaluación' }).click();
  await page.locator('#modal-selector-familia').selectOption('MATRIZ_RIESGOS_LAFT');
  const riskOption = page.locator('#modal-selector-riesgo option').filter({ hasText: fixture.riskCode }).last();
  await expect(riskOption).toHaveCount(1);
  await page.locator('#modal-selector-riesgo').selectOption({ label: (await riskOption.textContent())!.trim() });
  await fillAndWaitForIncompleteCalculation(page, () => page.getByLabel('Área principal').fill('Área Oracle Browser'));

  const createResponsePromise = page.waitForResponse(response =>
    response.request().method() === 'POST'
    && new URL(response.url()).pathname.endsWith('/evaluaciones/borrador'));
  await page.getByRole('button', { name: 'Guardar borrador' }).click();
  const confirmSave = page.getByRole('button', { name: 'Sí, guardar borrador' });
  await expect(confirmSave).toBeVisible();
  await confirmSave.click();
  const createResponse = await createResponsePromise;
  expect(createResponse.status()).toBe(200);
  const created = await createResponse.json() as { datos: number };
  evaluation.id = created.datos;
  evaluation.data = { area_principal: 'Área Oracle Browser' };
  expect(evaluation.id).toBeGreaterThan(0);

  const api = 'http://localhost:5043/api/matrices-riesgos/mitigacion';
  const monitoring = 'http://localhost:5043/api/matrices-riesgos/monitoreo';
  const evidenceApi = 'http://localhost:5043/api/matrices-riesgos/evidencias';
  const unauthenticatedRead = await request.get(`${monitoring}/evaluaciones/${evaluation.id}/bloque6`, { headers: { 'X-E2E-Unauthenticated': 'true' } });
  expect(unauthenticatedRead.status()).toBe(401);
  const moduleDeniedRead = await request.get(`${monitoring}/evaluaciones/${evaluation.id}/bloque6`, { headers: { 'X-E2E-Modules': '9' } });
  expect(moduleDeniedRead.status()).toBe(403);
  const invalidFilename = await request.post(`${evidenceApi}/cargar`, { multipart: {
    archivo: { name: '../block9-path-traversal.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.4\ninvalid path\n%%EOF') },
  } });
  expect(invalidFilename.status(), await invalidFilename.text()).toBe(400);
  expect(await invalidFilename.text()).not.toMatch(/ORA-\d+|SELECT |INSERT |stack trace|connection string/i);
  const controlIds: number[] = [];
  for (const description of ['Control E2E A', 'Control E2E B']) {
    const createdControl = await request.post(`${api}/controles`, {
      data: { conEvaluacionId: evaluation.id, conTipo: 'PREVENTIVO', conDescripcion: description, conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' },
    });
    expect(createdControl.status(), await createdControl.text()).toBe(200);
    controlIds.push((await createdControl.json() as { datos: number }).datos);
  }
  const snapshotPreventiveOnly = await request.get(`${monitoring}/evaluaciones/${evaluation.id}/bloque6`);
  expect(snapshotPreventiveOnly.ok()).toBeTruthy();
  const preventiveOnly = (await snapshotPreventiveOnly.json() as { datos: { controles: Array<{ tipo: string; descripcion: string }> } }).datos.controles;
  expect(preventiveOnly).toHaveLength(2);
  expect(preventiveOnly.every(control => control.tipo === 'PREVENTIVO' && control.descripcion !== 'No hay')).toBeTruthy();
  for (const [type, description] of [['DETECTIVO', 'Control E2E Detectivo'], ['CORRECTIVO', 'Control E2E Correctivo']]) {
    const createdControl = await request.post(`${api}/controles`, {
      data: { conEvaluacionId: evaluation.id, conTipo: type, conDescripcion: description, conAutomatizacion: 'MANUAL', conEstado: 'ACTIVO' },
    });
    expect(createdControl.status(), await createdControl.text()).toBe(200);
    controlIds.push((await createdControl.json() as { datos: number }).datos);
  }
  const controlsResponse = await request.get(`${api}/evaluaciones/${evaluation.id}/controles`);
  expect(controlsResponse.ok()).toBeTruthy();
  const controls = (await controlsResponse.json() as { datos: Array<{ conDescripcion: string }> }).datos;
  expect(controls.map(control => control.conDescripcion)).toEqual(['Control E2E A', 'Control E2E B', 'Control E2E Detectivo', 'Control E2E Correctivo']);
  expect(controls.some(control => control.conDescripcion === 'No hay')).toBeFalsy();

  const createPlan = async (description: string, owner: string, startDate: string, endDate: string, budget: number) => {
    const response = await request.post(`${api}/planes`, {
      data: {
        plaEvaluacionId: evaluation.id, plaDescripcion: description, plaAvance: 0, plaPresupuesto: budget,
        plaFechaInicio: startDate, plaFechaFin: endDate, plaEstado: 'PENDIENTE',
        plaMonitoreoSeguimiento: `Seguimiento ${owner}`, plaResponsables: owner, plaRecursos: `Recursos ${owner}`,
      },
    });
    expect(response.status(), await response.text()).toBe(200);
    return (await response.json() as { datos: number }).datos;
  };
  const planA = await createPlan('Plan E2E A', 'Responsable A', '2026-01-01', '2026-02-28', 1000);
  const planB = await createPlan('Plan E2E B', 'Responsable B', '2026-03-01', '2026-04-30', 2000);
  const activityIds: number[] = [];
  const createActivity = async (planId: number, description: string, owner: string) => {
    const response = await request.post(`${api}/actividades`, {
      data: {
        actPlanId: planId, actDescripcion: description, actResponsable: owner, actAvance: 0,
        actFechaInicio: '2026-01-10', actFechaFin: '2026-01-20', actEstado: 'PENDIENTE',
      },
    });
    expect(response.status(), await response.text()).toBe(200);
    activityIds.push((await response.json() as { datos: number }).datos);
  };
  await createActivity(planA, 'Actividad E2E A1', 'Responsable A');
  await createActivity(planA, 'Actividad E2E A2', 'Responsable A');
  await createActivity(planB, 'Actividad E2E B1', 'Responsable B');
  await createActivity(planB, 'Actividad E2E B2', 'Responsable B');
  await createActivity(planB, 'Actividad E2E B3', 'Responsable B');
  const planUpdate = await request.put(`${api}/planes/${planA}`, { data: {
    plaEvaluacionId: evaluation.id, plaDescripcion: 'Plan E2E A actualizado', plaAvance: 10, plaPresupuesto: 1100,
    plaFechaInicio: '2026-01-01', plaFechaFin: '2026-02-28', plaEstado: 'EN_PROCESO',
    plaMonitoreoSeguimiento: 'Seguimiento Responsable A actualizado', plaResponsables: 'Responsable A', plaRecursos: 'Recursos A',
  } });
  expect(planUpdate.status(), await planUpdate.text()).toBe(200);
  const activityUpdate = await request.put(`${api}/actividades/${activityIds[0]}`, { data: {
    // Mantener el valor preexistente distinto permite que la comprobación posterior
    // certifique una transición real desde la UI y no una segunda escritura idempotente.
    actPlanId: planA, actDescripcion: 'Actividad E2E A1 preparada', actResponsable: 'Responsable A', actAvance: 25,
    actFechaInicio: '2026-01-10', actFechaFin: '2026-01-20', actEstado: 'EN_PROCESO',
  } });
  expect(activityUpdate.status(), await activityUpdate.text()).toBe(200);
  const plansResponse = await request.get(`${api}/evaluaciones/${evaluation.id}/planes`);
  expect(plansResponse.ok()).toBeTruthy();
  const plans = (await plansResponse.json() as { datos: Array<{ plaDescripcion: string; plaResponsables: string }> }).datos;
  expect(plans.map(plan => [plan.plaDescripcion, plan.plaResponsables])).toEqual([
    ['Plan E2E A actualizado', 'Responsable A'], ['Plan E2E B', 'Responsable B'],
  ]);
  const activitiesA = await request.get(`${api}/planes/${planA}/actividades`);
  const activitiesB = await request.get(`${api}/planes/${planB}/actividades`);
  const readActivitiesA = (await activitiesA.json() as { datos: Array<{ actDescripcion: string }> }).datos;
  const readActivitiesB = (await activitiesB.json() as { datos: Array<{ actDescripcion: string }> }).datos;
  expect(readActivitiesA.map(activity => activity.actDescripcion)).toEqual(['Actividad E2E A1 preparada', 'Actividad E2E A2']);
  expect(readActivitiesB.map(activity => activity.actDescripcion)).toEqual(['Actividad E2E B1', 'Actividad E2E B2', 'Actividad E2E B3']);

  const alertResponse = await request.post(`${monitoring}/alertas`, { data: {
    aleEvaluacionId: evaluation.id, aleCodigo: 'BLOCK9-E2E', aleIndicador: 'Señal Oracle E2E', aleEstado: 'ACTIVO',
  } });
  expect(alertResponse.status(), await alertResponse.text()).toBe(200);
  const alertId = (await alertResponse.json() as { datos: number }).datos;
  const duplicateAlert = await request.post(`${monitoring}/alertas`, { data: {
    aleEvaluacionId: evaluation.id, aleCodigo: 'BLOCK9-E2E', aleIndicador: 'Duplicada', aleEstado: 'ACTIVO',
  } });
  expect(duplicateAlert.status(), await duplicateAlert.text()).toBe(400);
  const deactivateAlert = await request.put(`${monitoring}/alertas/${alertId}/estado`, { data: { aleEstado: 'INACTIVO' } });
  expect(deactivateAlert.status(), await deactivateAlert.text()).toBe(200);
  const alertRead = await request.get(`${monitoring}/evaluaciones/${evaluation.id}/alertas`);
  expect((await alertRead.json() as { datos: Array<{ aleCodigo: string; aleEstado: string }> }).datos.find(alert => alert.aleCodigo === 'BLOCK9-E2E')?.aleEstado).toBe('INACTIVO');
  const activeAlert = await request.post(`${monitoring}/alertas`, { data: {
    aleEvaluacionId: evaluation.id, aleCodigo: 'BLOCK9-E2E-ACTIVE', aleIndicador: 'Señal activa de prueba', aleEstado: 'ACTIVO',
  } });
  expect(activeAlert.status(), await activeAlert.text()).toBe(200);

  const monitorFirst = await request.post(`${monitoring}/automonitoreo`, { data: {
    monEvaluacionId: evaluation.id, monEstadoRiesgo: 'VIGENTE', monEstadoContr: 'SE_MANTIENE', monResultado: 'Ciclo anterior de prueba',
  } });
  expect(monitorFirst.status(), await monitorFirst.text()).toBe(200);
  const monitorLatest = await request.post(`${monitoring}/automonitoreo`, { data: {
    monEvaluacionId: evaluation.id, monEstadoRiesgo: 'MITIGADO', monEstadoContr: 'NO_SE_MANTIENE', monResultado: 'Ciclo más reciente de prueba',
  } });
  expect(monitorLatest.status(), await monitorLatest.text()).toBe(200);
  const monitorHistory = await request.get(`${monitoring}/evaluaciones/${evaluation.id}/automonitoreo`);
  expect((await monitorHistory.json() as { datos: Array<{ monEstadoRiesgo: string }> }).datos[0]?.monEstadoRiesgo).toBe('Mitigado');

  const monitoringStates = ['SE_MANTIENE', 'NO_SE_MANTIENE', 'SE_MANTIENE', 'NO_SE_MANTIENE'];
  const monitoringEffectiveness = [30, 50, 85, 90];
  for (let index = 0; index < controlIds.length; index++) {
    const update = await request.put(`${monitoring}/controles/${controlIds[index]}`, { data: {
      evaluacionId: evaluation.id, estadoMonitoreo: monitoringStates[index], efectividadMonitoreo: monitoringEffectiveness[index],
    } });
    expect(update.status(), await update.text()).toBe(200);
  }

  const areaOnlyHeaders = { 'X-E2E-User': String(fixture.areaOnlyUserId) };
  const ugrOnlyHeaders = { 'X-E2E-User': String(fixture.ugrOnlyUserId) };
  const bothHeaders = { 'X-E2E-User': String(fixture.bothUserId) };
  const neitherHeaders = { 'X-E2E-User': String(fixture.neitherUserId) };
  const block6For = async (headers: Record<string, string>) => {
    const response = await request.get(`${monitoring}/evaluaciones/${evaluation.id}/bloque6`, { headers });
    expect(response.status(), await response.text()).toBe(200);
    return (await response.json() as { datos: { observacionesArea: string | null; observacionesUgr: string | null; puedeEditarObservacionesArea: boolean; puedeEditarObservacionesUgr: boolean; controles: Array<{ controlId: number; estadoMonitoreo?: string; efectividadMonitoreo?: number; evidencias: Array<{ id: number; nombreArchivo: string }> }> } }).datos;
  };
  const areaOnly = await block6For(areaOnlyHeaders);
  expect([areaOnly.puedeEditarObservacionesArea, areaOnly.puedeEditarObservacionesUgr]).toEqual([true, false]);
  const areaWrite = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/area`, { headers: areaOnlyHeaders, data: { texto: 'OBS-AREA-AREA-ONLY' } });
  expect(areaWrite.status(), await areaWrite.text()).toBe(200);
  const areaDeniedUgr = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/ugr`, { headers: areaOnlyHeaders, data: { texto: 'DENIED-AREA-TO-UGR' } });
  expect(areaDeniedUgr.status(), await areaDeniedUgr.text()).toBe(403);
  const ugrOnly = await block6For(ugrOnlyHeaders);
  expect([ugrOnly.puedeEditarObservacionesArea, ugrOnly.puedeEditarObservacionesUgr]).toEqual([false, true]);
  const ugrWrite = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/ugr`, { headers: ugrOnlyHeaders, data: { texto: 'OBS-UGR-UGR-ONLY' } });
  expect(ugrWrite.status(), await ugrWrite.text()).toBe(200);
  const ugrDeniedArea = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/area`, { headers: ugrOnlyHeaders, data: { texto: 'DENIED-UGR-TO-AREA' } });
  expect(ugrDeniedArea.status(), await ugrDeniedArea.text()).toBe(403);
  const bothArea = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/area`, { headers: bothHeaders, data: { texto: 'OBS-AREA-BOTH' } });
  const bothUgr = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/ugr`, { headers: bothHeaders, data: { texto: 'OBS-UGR-BOTH' } });
  expect(bothArea.status(), await bothArea.text()).toBe(200);
  expect(bothUgr.status(), await bothUgr.text()).toBe(200);
  const neither = await block6For(neitherHeaders);
  expect([neither.puedeEditarObservacionesArea, neither.puedeEditarObservacionesUgr]).toEqual([false, false]);
  const neitherArea = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/area`, { headers: neitherHeaders, data: { texto: 'DENIED-NEITHER-AREA' } });
  const neitherUgr = await request.put(`${monitoring}/evaluaciones/${evaluation.id}/observaciones/ugr`, { headers: neitherHeaders, data: { texto: 'DENIED-NEITHER-UGR' } });
  expect(neitherArea.status(), await neitherArea.text()).toBe(403);
  expect(neitherUgr.status(), await neitherUgr.text()).toBe(403);

  const uploadEvidence = async (name: string) => {
    const upload = await request.post(`${evidenceApi}/cargar`, { multipart: {
      archivo: { name, mimeType: 'application/pdf', buffer: Buffer.from(`%PDF-1.4\n${name}\n%%EOF`) },
    } });
    expect(upload.status(), await upload.text()).toBe(200);
    const item = (await upload.json() as { datos: { eviId: number; eviHash: string } }).datos;
    expect(item.eviHash).toMatch(/^[a-f0-9]{64}$/);
    return item;
  };
  const evidenceItems: Array<{ eviId: number; eviHash: string }> = [];
  const block9EvidencePrefix = `block9-${fixture.riskId}-`;
  const block9EvidenceName = (suffix: string) => `${block9EvidencePrefix}${suffix}`;
  for (const name of [
    block9EvidenceName('evidence-preventive-a.pdf'), block9EvidenceName('evidence-preventive-b.pdf'),
    block9EvidenceName('evidence-detective.pdf'), block9EvidenceName('evidence-corrective.pdf'),
  ]) evidenceItems.push(await uploadEvidence(name));
  for (let index = 0; index < evidenceItems.length; index++) {
    const evidenceLink = await request.post(`${evidenceApi}/vinculos`, { data: { evidenciaId: evidenceItems[index].eviId, tipoEntidad: 'control', entidadId: controlIds[index] } });
    expect(evidenceLink.status(), await evidenceLink.text()).toBe(200);
  }
  const linkedDelete = await request.delete(`${evidenceApi}/${evidenceItems[0].eviId}`);
  expect(linkedDelete.status(), await linkedDelete.text()).toBe(400);
  const block6 = await block6For(bothHeaders);
  expect(block6.observacionesArea).toBe('OBS-AREA-BOTH');
  expect(block6.observacionesUgr).toBe('OBS-UGR-BOTH');
  expect(block6.controles).toHaveLength(4);
  for (let index = 0; index < evidenceItems.length; index++)
    expect(block6.controles.find(control => control.controlId === controlIds[index])?.evidencias.map(item => item.id)).toContain(evidenceItems[index].eviId);
  const readMonitoringProjection = async () => {
    const response = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`);
    expect(response.ok(), await response.text()).toBeTruthy();
    return (await response.json() as { datos: { fields: Array<{ fieldNumber: number; value: unknown }> } }).datos.fields;
  };
  const monitoringProjection = await readMonitoringProjection();
  expect(monitoringProjection.find(field => field.fieldNumber === 70)?.value).toContain('Señal activa de prueba');
  expect(monitoringProjection.find(field => field.fieldNumber === 71)?.value).toBe('MITIGADO');
  expect(monitoringProjection.find(field => field.fieldNumber === 72)?.value).toBe('1. SE_MANTIENE\n2. NO_SE_MANTIENE');
  expect(monitoringProjection.find(field => field.fieldNumber === 73)?.value).toBe('1. 30%\n2. 50%');
  expect(monitoringProjection.find(field => field.fieldNumber === 74)?.value).toBe(`1. ${block9EvidenceName('evidence-preventive-a.pdf')}\n2. ${block9EvidenceName('evidence-preventive-b.pdf')}`);
  expect(monitoringProjection.find(field => field.fieldNumber === 75)?.value).toBe('SE_MANTIENE');
  expect(monitoringProjection.find(field => field.fieldNumber === 76)?.value).toBe(85);
  expect(monitoringProjection.find(field => field.fieldNumber === 77)?.value).toBe(block9EvidenceName('evidence-detective.pdf'));
  expect(monitoringProjection.find(field => field.fieldNumber === 78)?.value).toBe('NO_SE_MANTIENE');
  expect(monitoringProjection.find(field => field.fieldNumber === 79)?.value).toBe(90);
  expect(monitoringProjection.find(field => field.fieldNumber === 80)?.value).toBe(block9EvidenceName('evidence-corrective.pdf'));
  expect(monitoringProjection.find(field => field.fieldNumber === 81)?.value).toBe('OBS-AREA-BOTH');
  expect(monitoringProjection.find(field => field.fieldNumber === 82)?.value).toBe('OBS-UGR-BOTH');

  const monitoringUiPage = await page.context().newPage();
  await monitoringUiPage.setViewportSize({ width: 1280, height: 900 });
  await installNonCriticalFixtures(monitoringUiPage, fixture, evaluation);
  await monitoringUiPage.goto('/matrices-riesgos');
  await expect(monitoringUiPage.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  await monitoringUiPage.locator('button[title^="Editar evaluaci"]').click();
  const monitoringBlocks = monitoringUiPage.locator('nav[aria-label^="Bloques funcionales"]');
  await expect(monitoringBlocks.getByRole('button')).toHaveCount(6);
  const matrixBlock6Read = monitoringUiPage.waitForResponse(response =>
    response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${evaluation.id}/bloque6`);
  await monitoringBlocks.getByRole('button').nth(5).click();
  expect((await matrixBlock6Read).status()).toBe(200);
  const matrixUploader = monitoringUiPage.getByRole('button', { name: `Evidencias del Control #${controlIds[0]}` });
  await expect(matrixUploader).toBeVisible();
  await matrixUploader.scrollIntoViewIfNeeded();
  const evidenceDirectory = process.env['BLOCK9_EVIDENCE_OUTPUT_DIR'];
  const matrixScreenshotPath = evidenceDirectory
    ? `${evidenceDirectory}/institutional-file-upload-matrices.png`
    : 'test-results/institutional-file-upload-matrices.png';
  await monitoringUiPage.screenshot({ path: matrixScreenshotPath });
  const matrixFileChooserPromise = monitoringUiPage.waitForEvent('filechooser');
  await matrixUploader.click();
  const matrixFileChooser = await matrixFileChooserPromise;
  const matrixLinkResponsePromise = monitoringUiPage.waitForResponse(response =>
    response.request().method() === 'POST'
    && new URL(response.url()).pathname.endsWith('/evidencias/vinculos'));
  const matrixUploadResponsePromise = monitoringUiPage.waitForResponse(response =>
    response.request().method() === 'POST'
    && new URL(response.url()).pathname.endsWith('/evidencias/cargar'));
  await matrixFileChooser.setFiles({
    name: block9EvidenceName('ui-control-evidence.pdf'),
    mimeType: 'application/pdf',
    buffer: Buffer.from('%PDF-1.4\nBlock 9 browser evidence\n%%EOF'),
  });
  const matrixUploadResponse = await matrixUploadResponsePromise;
  expect(matrixUploadResponse.status(), await matrixUploadResponse.text()).toBe(200);
  const matrixLinkResponse = await matrixLinkResponsePromise;
  expect(matrixLinkResponse.status(), await matrixLinkResponse.text()).toBe(200);
  await expect(monitoringUiPage.getByText('Evidencia cargada y vinculada al control.')).toBeVisible();
  await expect(monitoringUiPage.getByText(block9EvidenceName('ui-control-evidence.pdf'))).toBeVisible();
  const matrixUploadBody = await matrixUploadResponse.json() as { datos: { eviId: number } };
  const matrixUiEvidenceId = matrixUploadBody.datos.eviId;

  const clearFirst = await request.put(`${monitoring}/controles/${controlIds[0]}`, { data: {
    evaluacionId: evaluation.id, estadoMonitoreo: null, efectividadMonitoreo: null,
  } });
  expect(clearFirst.status(), await clearFirst.text()).toBe(200);
  const zeroSecond = await request.put(`${monitoring}/controles/${controlIds[1]}`, { data: {
    evaluacionId: evaluation.id, estadoMonitoreo: monitoringStates[1], efectividadMonitoreo: 0,
  } });
  expect(zeroSecond.status(), await zeroSecond.text()).toBe(200);
  const monitoringWithGap = await block6For(bothHeaders);
  const firstControl = monitoringWithGap.controles.find(control => control.controlId === controlIds[0]);
  expect(firstControl).toMatchObject({ controlId: controlIds[0] });
  // El serializador del API omite las propiedades nulas.
  expect(firstControl).not.toHaveProperty('estadoMonitoreo');
  expect(firstControl).not.toHaveProperty('efectividadMonitoreo');
  expect(monitoringWithGap.controles.find(control => control.controlId === controlIds[1])?.efectividadMonitoreo).toBe(0);
  const projectionWithGap = await readMonitoringProjection();
  expect(projectionWithGap.find(field => field.fieldNumber === 72)?.value).toBe('2. NO_SE_MANTIENE');
  expect(projectionWithGap.find(field => field.fieldNumber === 73)?.value).toBe('2. 0%');
  expect(projectionWithGap.find(field => field.fieldNumber === 74)?.value).toBe(
    `1. ${block9EvidenceName('evidence-preventive-a.pdf')}, ${block9EvidenceName('ui-control-evidence.pdf')}\n2. ${block9EvidenceName('evidence-preventive-b.pdf')}`,
  );

  const matrixUiUnlink = await request.delete(`${evidenceApi}/vinculos`, {
    data: { evidenciaId: matrixUiEvidenceId, tipoEntidad: 'control', entidadId: controlIds[0] },
  });
  expect(matrixUiUnlink.status(), await matrixUiUnlink.text()).toBe(200);
  const matrixUiDelete = await request.delete(`${evidenceApi}/${matrixUiEvidenceId}`);
  expect(matrixUiDelete.status(), await matrixUiDelete.text()).toBe(200);

  for (let index = 0; index < evidenceItems.length; index++) {
    const unlink = await request.delete(`${evidenceApi}/vinculos`, { data: { evidenciaId: evidenceItems[index].eviId, tipoEntidad: 'control', entidadId: controlIds[index] } });
    expect(unlink.status(), await unlink.text()).toBe(200);
    const orphanDelete = await request.delete(`${evidenceApi}/${evidenceItems[index].eviId}`);
    expect(orphanDelete.status(), await orphanDelete.text()).toBe(200);
  }

  await page.waitForLoadState('networkidle');
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  await page.getByTitle('Editar evaluación').click();
  await expect(page.getByLabel('Área principal')).toHaveValue('Área Oracle Browser');

  await fillAndWaitForIncompleteCalculation(page, () => page.getByLabel('Área principal').fill('Área Oracle editada'));
  const updateResponsePromise = page.waitForResponse(response =>
    response.request().method() === 'PUT'
    && /\/evaluaciones\/\d+\/borrador$/.test(new URL(response.url()).pathname));
  // Tras guardar, Angular recupera la proyección de forma asíncrona.
  // El trace de CI demostró que navegar en este punto puede abortar su GET.
  const projectionAfterSavePromise = page.waitForResponse(response =>
    response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`);
  await page.getByRole('button', { name: 'Guardar borrador' }).click();
  const confirmUpdate = page.getByRole('button', { name: 'Sí, guardar borrador' });
  await expect(confirmUpdate).toBeVisible();
  await confirmUpdate.click();
  expect((await updateResponsePromise).status()).toBe(200);
  const projectionAfterSave = await projectionAfterSavePromise;
  expect(projectionAfterSave.status()).toBe(200);
  const savedProjection = await projectionAfterSave.json() as { datos: { evaluationId: number; fields: MatrixProjectionField[] } };
  expect(savedProjection.datos.evaluationId).toBe(evaluation.id);
  expect(savedProjection.datos.fields).toHaveLength(82);
  await aceptarNotificacionInstitucional(page, 'El borrador se guardó correctamente.');
  const savedEditModal = page.locator('dialog[aria-labelledby="titulo-modal-editar"]');
  await expect(savedEditModal).toBeVisible();
  await savedEditModal.locator('button[aria-label="Cerrar edición"]').click();
  await expect(savedEditModal).toBeHidden();
  await expect(page.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();

  const pageA = await page.context().newPage();
  await installNonCriticalFixtures(pageA, fixture, evaluation);
  pageA.on('response', response => {
    const url = new URL(response.url());
    if (url.port !== '5043' || !['localhost', '127.0.0.1'].includes(url.hostname)) return;
    const key = `${response.request().method()} ${url.pathname}`;
    if (critical.some(pattern => pattern.test(key)) && response.status() < 500) criticalResponses.add(key.replace(/\/\d+(?=\/|$)/g, '/{id}'));
  });
  await pageA.goto('/matrices-riesgos');
  await expect(pageA.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  await expect(pageA.locator('button[title^="Editar evaluaci"]')).toBeVisible();
  await pageA.locator('button[title^="Editar evaluaci"]').click();
  await expect(pageA.getByLabel('Área principal')).toHaveValue('Área Oracle editada');
  await pageA.locator('dialog[open][aria-modal="true"] button[aria-label^="Cancelar edici"]').click();
  await expect(pageA.locator('dialog[open][aria-modal="true"]')).toHaveCount(0);
  const projectionResponse = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`);
  const projectionBody = await projectionResponse.text();
  expect(projectionResponse.ok(), `Projection HTTP ${projectionResponse.status()}: ${projectionBody.slice(0, 1000)}`).toBeTruthy();
  const projection = (JSON.parse(projectionBody) as { datos: { fields: Array<{ fieldNumber: number; value: unknown }> } }).datos;
  expect(projection.fields).toHaveLength(82);
  expect(projection.fields.find(field => field.fieldNumber === 41)?.value).toBe(2);
  expect(projection.fields.find(field => field.fieldNumber === 43)?.value).toBe(5);
  expect(projection.fields.find(field => field.fieldNumber === 42)?.value).toBe(
    '1.1 Actividad E2E A1 preparada\n1.2 Actividad E2E A2\n2.1 Actividad E2E B1\n2.2 Actividad E2E B2\n2.3 Actividad E2E B3',
  );
  expect(projection.fields.find(field => field.fieldNumber === 40)?.value).toEqual([
    { planOrdinalIndex: 1, value: 'Plan E2E A actualizado', state: 'VALUE' },
    { planOrdinalIndex: 2, value: 'Plan E2E B', state: 'VALUE' },
  ]);
  expect(projection.fields.find(field => field.fieldNumber === 45)?.value).toEqual([
    { planOrdinalIndex: 1, value: 'Responsable A', state: 'VALUE' },
    { planOrdinalIndex: 2, value: 'Responsable B', state: 'VALUE' },
  ]);
  for (const fieldNumber of [44, 46, 47, 48, 49]) {
    expect(projection.fields.find(field => field.fieldNumber === fieldNumber)?.value).toMatchObject([
      { planOrdinalIndex: 1 },
      { planOrdinalIndex: 2 },
    ]);
  }
  expect(projection.fields.find(field => field.fieldNumber === 44)?.value).toEqual([
    { planOrdinalIndex: 1, value: 'Seguimiento Responsable A actualizado', state: 'VALUE' },
    { planOrdinalIndex: 2, value: 'Seguimiento Responsable B', state: 'VALUE' },
  ]);
  expect(projection.fields.find(field => field.fieldNumber === 49)?.value).toEqual([
    { planOrdinalIndex: 1, value: 1100, state: 'VALUE' },
    { planOrdinalIndex: 2, value: 2000, state: 'VALUE' },
  ]);
  expect(projection.fields.find(field => field.fieldNumber === 48)?.value).toEqual([
    { planOrdinalIndex: 1, value: 'Recursos A', state: 'VALUE' },
    { planOrdinalIndex: 2, value: 'Recursos Responsable B', state: 'VALUE' },
  ]);
  for (const fieldNumber of [46, 47]) {
    const dates = projection.fields.find(field => field.fieldNumber === fieldNumber)?.value as Array<{ planOrdinalIndex: number; value: string }>;
    expect(dates.map(item => [item.planOrdinalIndex, new Date(item.value).toISOString().slice(0, 10)])).toEqual(
      fieldNumber === 46 ? [[1, '2026-01-01'], [2, '2026-03-01']] : [[1, '2026-02-28'], [2, '2026-04-30']],
    );
  }
  expect([...criticalResponses].some(value => value.startsWith('GET /api/matrices-riesgos/evaluaciones/{id}/proyeccion-institucional'))).toBeTruthy();
  expect([...criticalResponses].some(value => value.startsWith('GET /api/matrices-riesgos/evaluaciones/{id}'))).toBeTruthy();

  const pageAEditRead = pageA.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  await pageA.locator('button[title^="Editar evaluaci"]').click();
  expect((await pageAEditRead).status()).toBe(200);
  const blockNavigation = pageA.locator('nav[aria-label^="Bloques funcionales"]');
  await expect(blockNavigation.getByRole('button')).toHaveCount(6);
  const firstBlock = blockNavigation.getByRole('button').first();
  await firstBlock.focus();
  await pageA.keyboard.press('Enter');
  await expect(firstBlock).toHaveAttribute('aria-current', 'step');

  const mitigationBlock = blockNavigation.getByRole('button').nth(3);
  const block4Read = pageA.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/mitigacion/evaluaciones/${evaluation.id}/planes`);
  await mitigationBlock.click();
  expect((await block4Read).status()).toBe(200);
  await expect(pageA.getByRole('heading', { name: 'Planes de mitigación' })).toBeVisible();
  await pageA.screenshot({ path: testInfo.outputPath('mitigation-plans-desktop.png'), fullPage: true });
  await pageA.getByRole('button', { name: 'Editar plan y actividades' }).first().click();
  await expect(pageA.locator('#plan-descripcion')).toHaveValue('Plan E2E A actualizado');
  const planUiSave = pageA.waitForResponse(response => response.request().method() === 'PUT'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/mitigacion/planes/${planA}`);
  const planListRefresh = pageA.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/mitigacion/evaluaciones/${evaluation.id}/planes`);
  await pageA.getByRole('button', { name: 'Actualizar plan' }).click();
  const confirmPlanUpdate = pageA.getByRole('button', { name: 'Guardar cambios' });
  await expect(confirmPlanUpdate).toBeVisible();
  await confirmPlanUpdate.click();
  expect((await planUiSave).status()).toBe(200);
  expect((await planListRefresh).status()).toBe(200);
  const planUpdateNotification = pageA.getByRole('dialog', { name: /Notificación institucional/ });
  await expect(planUpdateNotification).toContainText('Plan actualizado correctamente.');
  await planUpdateNotification.getByRole('button', { name: 'Aceptar' }).click();
  const refreshedPlan = pageA.getByRole('button', { name: 'Editar plan y actividades' }).first();
  await expect(refreshedPlan).toBeVisible();
  const refreshedActivities = pageA.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/mitigacion/planes/${planA}/actividades`);
  await refreshedPlan.click();
  expect((await refreshedActivities).status()).toBe(200);
  await expect(pageA.getByRole('button', { name: 'Editar actividad' }).first()).toBeVisible();
  await pageA.getByRole('button', { name: 'Cerrar plan' }).click();
  await expect(pageA.locator('dialog[aria-labelledby="titulo-modal-plan"]')).toHaveCount(0);
  await pageA.getByRole('button', { name: 'Editar actividad' }).first().click();
  await pageA.locator('#actividad-descripcion').fill('Actividad E2E A1 actualizada');
  const activityUiSave = pageA.waitForResponse(response => response.request().method() === 'PUT'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/mitigacion/actividades/${activityIds[0]}`);
  await pageA.getByRole('button', { name: 'Actualizar actividad' }).click();
  const confirmActivityUpdate = pageA.getByRole('button', { name: 'Guardar cambios' });
  await expect(confirmActivityUpdate).toBeVisible();
  await confirmActivityUpdate.click();
  expect((await activityUiSave).status()).toBe(200);
  const activityUpdateNotification = pageA.getByRole('dialog', { name: /Notificación institucional/ });
  await expect(activityUpdateNotification).toContainText('Actividad actualizada correctamente.');
  await activityUpdateNotification.getByRole('button', { name: 'Aceptar' }).click();
  const browserProjectionResponse = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`);
  expect(browserProjectionResponse.ok()).toBeTruthy();
  const browserProjection = (await browserProjectionResponse.json() as { datos: { fields: Array<{ fieldNumber: number; value: unknown }> } }).datos.fields;
  expect(browserProjection.find(field => field.fieldNumber === 41)?.value).toBe(2);
  expect(browserProjection.find(field => field.fieldNumber === 43)?.value).toBe(5);
  expect(browserProjection.find(field => field.fieldNumber === 42)?.value).toBe(
    '1.1 Actividad E2E A1 actualizada\n1.2 Actividad E2E A2\n2.1 Actividad E2E B1\n2.2 Actividad E2E B2\n2.3 Actividad E2E B3',
  );

  await pageA.locator('dialog[aria-labelledby="titulo-modal-editar"] button[aria-label^="Cerrar"]').click();
  await expect(pageA.locator('#panel-evaluaciones [aria-label="Ver Matriz completa"]')).toHaveCount(0);
  await expect(pageA.locator('#panel-evaluaciones [aria-label="Ver evaluación"]')).toBeVisible();

  const concurrencyA = await page.context().newPage();
  await installNonCriticalFixtures(concurrencyA, fixture, evaluation);
  await concurrencyA.goto('/matrices-riesgos');
  await expect(concurrencyA.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  await expect(concurrencyA.locator('button[title^="Editar evaluaci"]')).toBeVisible();
  const concurrencyAEvaluationRead = concurrencyA.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  await concurrencyA.locator('button[title^="Editar evaluaci"]').click();
  expect((await concurrencyAEvaluationRead).status()).toBe(200);
  await expect(concurrencyA.getByLabel('Área principal')).toHaveValue('Área Oracle editada');

  const pageB = await page.context().newPage();
  await installNonCriticalFixtures(pageB, fixture, evaluation);
  await pageB.goto('/matrices-riesgos');
  await expect(pageB.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  await expect(pageB.locator('button[title^="Editar evaluaci"]')).toBeVisible();
  const pageBEvaluationRead = pageB.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  await pageB.locator('button[title^="Editar evaluaci"]').click();
  expect((await pageBEvaluationRead).status()).toBe(200);
  await expect(pageB.locator('dialog[aria-labelledby="titulo-modal-editar"]')).toBeVisible();
  await expect(pageB.getByLabel('Área principal')).toHaveValue('Área Oracle editada');

  await fillAndWaitForIncompleteCalculation(concurrencyA, () => concurrencyA.getByLabel('Área principal').fill('Editor A'));
  const saveA = concurrencyA.waitForResponse(response => response.request().method() === 'PUT'
    && /\/evaluaciones\/\d+\/borrador$/.test(new URL(response.url()).pathname));
  await concurrencyA.getByRole('button', { name: 'Guardar borrador' }).click();
  const confirmSaveA = concurrencyA.getByRole('button', { name: 'Sí, guardar borrador' });
  await expect(confirmSaveA).toBeVisible();
  await confirmSaveA.click();
  expect((await saveA).status()).toBe(200);

  await fillAndWaitForIncompleteCalculation(pageB, () => pageB.getByLabel('Área principal').fill('Editor B stale'));
  const saveB = pageB.waitForResponse(response => response.request().method() === 'PUT'
    && /\/evaluaciones\/\d+\/borrador$/.test(new URL(response.url()).pathname));
  await pageB.getByRole('button', { name: 'Guardar borrador' }).click();
  const confirmSaveB = pageB.getByRole('button', { name: 'Sí, guardar borrador' });
  await expect(confirmSaveB).toBeVisible();
  await confirmSaveB.click();
  expect((await saveB).status()).toBe(409);
  await expect(pageB.getByText(/modificada por otra sesión o usuario/i).first()).toBeVisible();
  await expect(pageB.getByLabel('Área principal')).toHaveValue('Editor B stale');

  const persisted = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect(persisted.ok()).toBeTruthy();
  const persistedBody = (await persisted.json() as { datos: { evaVersionRow: number; evaDataJson: string } }).datos;
  expect(persistedBody.evaVersionRow).toBe(3);
  expect(persistedBody.evaDataJson).toContain('Editor A');
  expect(persistedBody.evaDataJson).not.toContain('Editor B stale');

  const pageAEditDialog = pageA.locator('dialog[aria-labelledby="titulo-modal-editar"]');
  if (await pageAEditDialog.isVisible()) {
    await pageAEditDialog.locator('button[aria-label="Cerrar edición"]').click();
  }
  const pageAEvaluationRead = pageA.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  await pageA.locator('button[title^="Editar evaluaci"]').click();
  expect((await pageAEvaluationRead).status()).toBe(200);
  await expect(pageAEditDialog).toBeVisible();
  const pageAMonitoringBlocks = pageAEditDialog.locator('nav[aria-label^="Bloques funcionales"]');
  await expect(pageAMonitoringBlocks.getByRole('button')).toHaveCount(6);
  const pageABlock6Read = pageA.waitForResponse(response =>
    response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${evaluation.id}/bloque6`);
  await pageAMonitoringBlocks.getByRole('button').nth(5).click();
  expect((await pageABlock6Read).status()).toBe(200);
  await expect(pageA.getByRole('heading', { name: 'Controles monitoreados y evidencias' })).toBeVisible();
  await expect(pageA.getByText('Control E2E A', { exact: true })).toBeVisible();
  const areaObservations = pageA.getByRole('textbox', { name: 'Observaciones del Área' });
  const ugrObservations = pageA.getByRole('textbox', { name: 'Observaciones UGR' });
  await expect(areaObservations).toHaveValue('OBS-AREA-BOTH');
  await expect(ugrObservations).toHaveValue('OBS-UGR-BOTH');
  await pageA.screenshot({ path: testInfo.outputPath('monitoring-area-ugr-desktop.png'), fullPage: true });
  await areaObservations.fill('OBS-AREA-BROWSER');
  const saveArea = pageA.waitForResponse(response => response.request().method() === 'PUT'
    && new URL(response.url()).pathname.endsWith(`/observaciones/area`));
  await pageA.getByRole('button', { name: 'Guardar Observaciones del Área' }).click();
  const confirmAreaSave = pageA.getByRole('button', { name: 'Guardar observaciones' });
  await expect(confirmAreaSave).toBeVisible();
  await confirmAreaSave.click();
  expect((await saveArea).status()).toBe(200);
  const areaSaveNotification = pageA.getByRole('dialog', { name: /Notificación institucional/ });
  await expect(areaSaveNotification).toContainText('Observaciones del Área guardadas.');
  await areaSaveNotification.getByRole('button', { name: 'Aceptar' }).click();
  await expect(areaObservations).toHaveValue('OBS-AREA-BROWSER');
  const finalMonitoringProjection = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`);
  const finalProjectionBody = (await finalMonitoringProjection.json() as { datos: { fields: Array<{ fieldNumber: number; value: unknown }> } }).datos.fields;
  expect(finalProjectionBody.find(field => field.fieldNumber === 81)?.value).toBe('OBS-AREA-BROWSER');
  expect(finalProjectionBody.find(field => field.fieldNumber === 82)?.value).toBe('OBS-UGR-BOTH');
  const auditResponse = await request.get('http://localhost:5043/__e2e/audit');
  expect(auditResponse.ok()).toBeTruthy();
  const auditRows = await auditResponse.json() as Array<{ table: string; action: string; count: number }>;
  for (const table of ['RL_MR_PLANES', 'RL_MR_ACTIVIDADES', 'RL_MR_SENALES_ALERTA', 'RL_MR_AUTOMONITOREO', 'RL_MR_CONTROLES_RIESGO', 'RL_MR_EVIDENCIAS_VINCULOS']) {
    expect(auditRows.some(row => row.table === table && row.count > 0), `Missing audit for ${table}`).toBeTruthy();
  }
  const desktopOverflow = await pageA.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(desktopOverflow).toBeLessThanOrEqual(0);
  await pageA.setViewportSize({ width: 390, height: 844 });
  await expect(areaObservations).toBeVisible();
  await expect(ugrObservations).toBeVisible();
  await pageA.screenshot({ path: testInfo.outputPath('monitoring-mobile.png'), fullPage: true });
  const mobileOverflow = await pageA.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(mobileOverflow).toBeLessThanOrEqual(0);

  const consolidatedTab = page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i });
  const baselineConsolidatedRead = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname.endsWith('/evaluaciones/consolidadas'));
  await consolidatedTab.click();
  expect((await baselineConsolidatedRead).status()).toBe(200);
  const allModeRead = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname.endsWith('/evaluaciones/consolidadas')
    && new URL(response.url()).searchParams.get('modo') === 'TODAS_AUTORIZADAS');
  await page.locator('#consolidado-modo').selectOption('TODAS_AUTORIZADAS');
  expect((await allModeRead).status()).toBe(200);
  const consolidatedSearch = page.locator('#consolidado-buscar');
  const baselineSearchRead = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname.endsWith('/evaluaciones/consolidadas'));
  await consolidatedSearch.fill(fixture.riskCode);
  expect((await baselineSearchRead).status()).toBe(200);
  const evaluationRow = page.locator(`#panel-consolidado tbody tr[data-evaluacion-id="${evaluation.id}"]`);
  await expect(evaluationRow).toBeVisible();
  const preWorkflowProjectionRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`);
  const preWorkflowBlock6Request = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${evaluation.id}/bloque6`);
  await evaluationRow.locator('[data-matrix-open="complete"]').click();
  const preWorkflowProjectionResponse = await preWorkflowProjectionRequest;
  expect(preWorkflowProjectionResponse.status()).toBe(200);
  expect((await preWorkflowBlock6Request).status()).toBe(200);
  const preWorkflowProjection = await preWorkflowProjectionResponse.json() as { datos: { evaluationId: number; fields: MatrixProjectionField[] } };
  expect(preWorkflowProjection.datos.evaluationId).toBe(evaluation.id);
  expect(preWorkflowProjection.datos.fields).toHaveLength(82);
  const preWorkflowHash = createHash('sha256')
    .update(JSON.stringify(preWorkflowProjection.datos.fields.map(field => [field.fieldNumber, field.value, field.state])))
    .digest('hex');
  const preWorkflowModal = page.locator('[data-matrix-modal="complete"]');
  await expect(preWorkflowModal).toBeVisible();
  await expect.poll(async () => new Set(await preWorkflowModal.locator('[data-matrix-field]').evaluateAll(elements =>
    elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))).size, { timeout: 10000 }).toBe(82);
  const preWorkflowRenderedFields = await preWorkflowModal.locator('[data-matrix-field]').evaluateAll(elements =>
    [...new Set(elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))]);
  expect(preWorkflowRenderedFields).toHaveLength(82);
  await expect(preWorkflowModal.getByText(/La evaluaci/)).toHaveCount(0);
  const preWorkflowValueParitySamples = await assertRenderedMatrixMatchesProjection(preWorkflowModal, preWorkflowProjection.datos.fields);
  console.log(`BEFORE_TRANSITION_MATRIX_RENDERED=YES;fields=82;labels=82;order=PASS;valueSamples=${preWorkflowValueParitySamples};warning=NO`);
  const preWorkflowDetailResponse = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect(preWorkflowDetailResponse.status()).toBe(200);
  const preWorkflowDetail = (await preWorkflowDetailResponse.json() as { datos: {
    evaId: number; evaVersionId: number; evaDataJson: string; evaDataCalcJson: string; evaVri: number | null; evaVrr: number | null;
  } }).datos;
  const preWorkflowBusinessHash = createHash('sha256').update(JSON.stringify([
    preWorkflowDetail.evaId,
    preWorkflowDetail.evaVersionId,
    preWorkflowDetail.evaDataJson,
    preWorkflowDetail.evaDataCalcJson,
    preWorkflowDetail.evaVri,
    preWorkflowDetail.evaVrr,
  ])).digest('hex');
  await preWorkflowModal.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();
  await page.getByRole('tab', { name: 'Evaluaciones', exact: true }).click();
  const transitionsResponse = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}/transiciones-permitidas`);
  await page.getByRole('button', { name: /Seguimiento de evaluaci/ }).click();
  const followUpModal = page.locator('dialog[aria-labelledby="titulo-modal-seguimiento"]');
  await expect(followUpModal).toBeVisible();
  expect((await transitionsResponse).status()).toBe(200);
  await expect(followUpModal.locator('#seg-nuevo-estado')).toBeVisible();
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('Borrador');
  const firstDestinations = followUpModal.locator('#seg-nuevo-estado option');
  await expect(firstDestinations).toHaveCount(6);
  const firstDestinationValues = await firstDestinations.evaluateAll(options =>
    options.map(option => (option as HTMLOptionElement).value).filter(Boolean));
  expect(firstDestinationValues).toEqual(['APROBADA', 'CERRADA', 'EN_REVISION', 'OBSERVADA', 'RECHAZADA']);
  await expect(followUpModal.locator('#seg-nuevo-estado')).toHaveValue('');
  await page.locator('#seg-motivo').fill('Envío a revisión de prueba');
  await page.locator('#seg-nuevo-estado').selectOption('EN_REVISION');
  const draftToReview = page.waitForResponse(response => response.request().method() === 'POST'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}/transiciones`);
  await followUpModal.getByRole('button', { name: 'Aplicar transición de estado' }).click();
  expect((await draftToReview).status()).toBe(200);
  await aceptarNotificacionInstitucional(page, 'El estado de la evaluación se actualizó a En revisión.');
  evaluation.state = 'EN_REVISION';
  const reviewState = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect(reviewState.ok()).toBeTruthy();
  expect((await reviewState.json() as { datos: { evaEstado: string } }).datos.evaEstado).toBe('EN_REVISION');
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('En revisión');
  const reviewDestinations = followUpModal.locator('#seg-nuevo-estado option');
  await expect(reviewDestinations).toHaveCount(6);
  const reviewDestinationValues = await reviewDestinations.evaluateAll(options =>
    options.map(option => (option as HTMLOptionElement).value).filter(Boolean));
  expect(reviewDestinationValues).toEqual(['APROBADA', 'BORRADOR', 'CERRADA', 'OBSERVADA', 'RECHAZADA']);
  const reviewDestinationLabels = await reviewDestinations.evaluateAll(options =>
    options.map(option => (option as HTMLOptionElement).textContent?.trim() ?? '').filter(text => text && !text.includes('Seleccione')));
  expect(reviewDestinationLabels).toEqual(['Aprobada', 'Borrador', 'Cerrada', 'Observada', 'Rechazada']);

  await page.locator('#seg-motivo').fill('Observación de prueba');
  await page.locator('#seg-nuevo-estado').selectOption('OBSERVADA');
  const reviewToObserved = page.waitForResponse(response => response.request().method() === 'POST'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}/transiciones`);
  await followUpModal.getByRole('button', { name: 'Aplicar transición de estado' }).click();
  expect((await reviewToObserved).status()).toBe(200);
  await aceptarNotificacionInstitucional(page, 'El estado de la evaluación se actualizó a Observada.');
  evaluation.state = 'OBSERVADA';
  const observedState = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect((await observedState.json() as { datos: { evaEstado: string } }).datos.evaEstado).toBe('OBSERVADA');
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('Observada');
  const observedDestinations = followUpModal.locator('#seg-nuevo-estado option');
  await expect(observedDestinations).toHaveCount(6);
  const observedDestinationValues = await observedDestinations.evaluateAll(options =>
    options.map(option => (option as HTMLOptionElement).value).filter(Boolean));
  expect(observedDestinationValues).toEqual(['APROBADA', 'BORRADOR', 'CERRADA', 'EN_REVISION', 'RECHAZADA']);

  const historyResponse = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}/flujos`);
  expect(historyResponse.ok()).toBeTruthy();
  const flowStates = (await historyResponse.json() as { datos: Array<{ fluEstado: string }> }).datos.map(flow => flow.fluEstado);
  expect(flowStates).toContain('EN_REVISION');
  expect(flowStates).toContain('OBSERVADA');
  await page.locator('#seg-motivo').fill('E2E approval after observation');
  await page.locator('#seg-nuevo-estado').selectOption('APROBADA');
  await expect.poll(() => page.locator('#seg-nuevo-estado').inputValue()).toBe('APROBADA');
  const observedToApproved = page.waitForResponse(response => response.request().method() === 'POST'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}/transiciones`);
  const applyObservedTransition = followUpModal.getByRole('button', { name: /Aplicar transici.n de estado/ });
  await expect(applyObservedTransition).toBeEnabled();
  await applyObservedTransition.click();
  expect((await observedToApproved).status()).toBe(200);
  await aceptarNotificacionInstitucional(page, 'El estado de la evaluación se actualizó a Aprobada.');
  evaluation.state = 'APROBADA';
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('Aprobada');
  const approvedDetail = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect((await approvedDetail.json() as { datos: { evaEstado: string } }).datos.evaEstado).toBe('APROBADA');
  await expect(page.locator('#panel-evaluaciones')).toContainText('Aprobada');
  const approvedConsolidatedRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname.endsWith('/evaluaciones/consolidadas'));
  await followUpModal.getByRole('button', { name: 'Cerrar seguimiento' }).last().click();
  await expect(followUpModal).toBeHidden();
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  expect((await approvedConsolidatedRequest).status()).toBe(200);
  const approvedRow = page.locator(`#panel-consolidado tbody tr[data-evaluacion-id="${evaluation.id}"]`);
  await expect(approvedRow).toBeVisible();
  await expect(approvedRow).toContainText('Aprobada');
  const postWorkflowDetailResponse = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect(postWorkflowDetailResponse.status()).toBe(200);
  const postWorkflowDetail = (await postWorkflowDetailResponse.json() as { datos: {
    evaId: number; evaEstado: string; evaVersionId: number; evaDataJson: string; evaDataCalcJson: string; evaVri: number | null; evaVrr: number | null;
  } }).datos;
  const postWorkflowBusinessHash = createHash('sha256').update(JSON.stringify([
    postWorkflowDetail.evaId,
    postWorkflowDetail.evaVersionId,
    postWorkflowDetail.evaDataJson,
    postWorkflowDetail.evaDataCalcJson,
    postWorkflowDetail.evaVri,
    postWorkflowDetail.evaVrr,
  ])).digest('hex');
  const postWorkflowProjectionRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`);
  const postWorkflowBlock6Request = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${evaluation.id}/bloque6`);
  const fullMatrixResponses: Array<{ method: string; path: string; status: number }> = [];
  const captureFullMatrixResponse = (response: Response): void => {
    const url = new URL(response.url());
    if (url.port === '5043' && url.pathname.startsWith('/api/matrices-riesgos/')) {
      fullMatrixResponses.push({ method: response.request().method(), path: url.pathname, status: response.status() });
    }
  };
  page.on('response', captureFullMatrixResponse);
  if (process.env['BLOCK12_EXPECT_PREFX_REPRODUCTION'] === 'true') {
    expectHttpResponse({
      status: 409,
      method: 'GET',
      path: `/api/matrices-riesgos/evaluaciones/${evaluation.id}/proyeccion-institucional`,
    reason: 'Expected pre-fix full matrix projection read failure after workflow follow-ups',
    });
  }
  await approvedRow.locator('[data-matrix-open="complete"]').click();
  const postWorkflowProjectionResponse = await postWorkflowProjectionRequest;
  const postWorkflowBlock6Response = await postWorkflowBlock6Request;
  page.off('response', captureFullMatrixResponse);
  if (process.env['BLOCK12_EXPECT_PREFX_REPRODUCTION'] === 'true') {
    const projectionErrorBody = await postWorkflowProjectionResponse.json() as { mensaje?: string; detail?: string };
    const postWorkflowMatrix = page.locator('[data-matrix-modal="complete"]');
    await expect(postWorkflowMatrix).toBeVisible();
    await expect(page.getByText(/La evaluaci.n fue modificada por otra sesi.n o usuario/)).toBeVisible();
    const warningCount = await page.getByText(/La evaluaci.n fue modificada por otra sesi.n o usuario/).count();
    const renderedFieldCount = await postWorkflowMatrix.locator('[data-matrix-field]').count();
    const headerState = await postWorkflowMatrix.locator('.modal-metadata-card dd').nth(1).innerText();
    const diagnostic = {
      evaluationId: evaluation.id,
      workflowFollowUps: 3,
      projectionHttpStatus: postWorkflowProjectionResponse.status(),
      projectionErrorMessage: projectionErrorBody.mensaje ?? projectionErrorBody.detail ?? 'NO_ERROR_MESSAGE',
      monitoringHttpStatus: postWorkflowBlock6Response.status(),
      detailState: postWorkflowDetail.evaEstado,
      evaluationIdPreserved: postWorkflowDetail.evaId === evaluation.id,
      methodologyVersionPreserved: postWorkflowDetail.evaVersionId === preWorkflowDetail.evaVersionId,
      businessHashBefore: preWorkflowBusinessHash,
      businessHashAfter: postWorkflowBusinessHash,
      businessDataPreserved: postWorkflowBusinessHash === preWorkflowBusinessHash,
      headerState,
      renderedFieldCount,
      falseConcurrencyWarningVisible: warningCount > 0,
    };
    await testInfo.attach('pre-fix-full-matrix-workflow-reproduction', {
      body: Buffer.from(JSON.stringify(diagnostic, null, 2)),
      contentType: 'application/json',
    });
    expect(diagnostic.projectionHttpStatus).toBe(409);
    expect(diagnostic.monitoringHttpStatus).toBe(200);
    expect(diagnostic.detailState).toBe('APROBADA');
    expect(diagnostic.evaluationIdPreserved).toBe(true);
    expect(diagnostic.methodologyVersionPreserved).toBe(true);
    expect(diagnostic.businessDataPreserved).toBe(true);
    expect(diagnostic.headerState).toBe('Aprobada');
    expect(diagnostic.renderedFieldCount).toBe(0);
    expect(diagnostic.falseConcurrencyWarningVisible).toBe(true);
    console.log('BLOCK12_PRE_FIX_FULL_MATRIX_DEFECT_REPRODUCED=YES');
    console.log(`BLOCK12_PRE_FIX_DIAGNOSTIC=${JSON.stringify(diagnostic)}`);
    return;
  }
  const postWorkflowProjection = await postWorkflowProjectionResponse.json() as { datos: { evaluationId: number; fields: MatrixProjectionField[] } };
  expect(postWorkflowProjectionResponse.status()).toBe(200);
  expect(postWorkflowBlock6Response.status()).toBe(200);
  expect(postWorkflowProjection.datos.evaluationId).toBe(evaluation.id);
  expect(postWorkflowProjection.datos.fields).toHaveLength(82);
  expect(createHash('sha256').update(JSON.stringify(postWorkflowProjection.datos.fields.map(field => [field.fieldNumber, field.value, field.state]))).digest('hex')).toBe(preWorkflowHash);
  const postWorkflowMatrix = page.locator('[data-matrix-modal="complete"]');
  await expect(postWorkflowMatrix).toBeVisible();
  await expect.poll(async () => new Set(await postWorkflowMatrix.locator('[data-matrix-field]').evaluateAll(elements =>
    elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))).size, { timeout: 10000 }).toBe(82);
  const postWorkflowFieldNumbers = await postWorkflowMatrix.locator('[data-matrix-field]').evaluateAll(elements =>
    [...new Set(elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))]);
  const postWorkflowWarning = await postWorkflowMatrix.getByText(/La evaluaci.n fue modificada por otra sesi.n o usuario/).count()
    + await page.getByText(/La evaluaci.n fue modificada por otra sesi.n o usuario/).count();
  const postWorkflowDiagnostic = {
    evaluationId: evaluation.id,
    transition: 'OBSERVADA->APROBADA',
    requests: fullMatrixResponses,
    projectionStatus: postWorkflowProjectionResponse.status(),
    block6Status: postWorkflowBlock6Response.status(),
    responseFieldCount: postWorkflowProjection.datos.fields.length,
    renderedFieldCount: postWorkflowFieldNumbers.length,
    headerState: await postWorkflowMatrix.locator('.modal-metadata-card dd').nth(1).innerText(),
    warningCount: postWorkflowWarning,
    businessHashBefore: preWorkflowHash,
    businessHashAfter: createHash('sha256').update(JSON.stringify(postWorkflowProjection.datos.fields.map(field => [field.fieldNumber, field.value, field.state]))).digest('hex'),
  };
  await testInfo.attach('post-workflow-ui-full-matrix-diagnostic', { body: Buffer.from(JSON.stringify(postWorkflowDiagnostic, null, 2)), contentType: 'application/json' });
  expect(postWorkflowFieldNumbers).toHaveLength(82);
  expect(postWorkflowWarning).toBe(0);
  expect(postWorkflowDiagnostic.headerState).toBe('Aprobada');
  const postWorkflowValueParitySamples = await assertRenderedMatrixMatchesProjection(postWorkflowMatrix, postWorkflowProjection.datos.fields);
  console.log(`AFTER_TRANSITION_MATRIX_RENDERED=YES;fields=82;labels=82;order=PASS;valueSamples=${postWorkflowValueParitySamples};state=${postWorkflowDiagnostic.headerState};warning=NO;blank=NO`);
  console.log('FULL_MATRIX_POST_TRANSITION_RENDER=PASS');
  console.log('FULL_MATRIX_FIELDS=82/82');
  console.log('FULL_MATRIX_LABELS=82/82');
  console.log('FULL_MATRIX_ORDER=PASS');
  console.log('FULL_MATRIX_VALUE_PARITY=PASS');
  console.log('FULL_MATRIX_READ_FALSE_CONCURRENCY=0');
  await postWorkflowMatrix.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();
  const invalidTransition = await request.post(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}/transiciones?nuevoEstado=APROBADA`);
  expect(invalidTransition.status()).toBe(400);
  const unchangedState = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect((await unchangedState.json() as { datos: { evaEstado: string } }).datos.evaEstado).toBe('APROBADA');
  expect([...criticalResponses].some(value => value.startsWith('GET /api/matrices-riesgos/evaluaciones/{id}/transiciones-permitidas'))).toBeTruthy();
  expect([...criticalResponses].some(value => value.startsWith('POST /api/matrices-riesgos/evaluaciones/{id}/transiciones'))).toBeTruthy();
  expect([...criticalResponses].some(value => value.startsWith('GET /api/matrices-riesgos/evaluaciones/{id}/flujos'))).toBeTruthy();
  await page.getByRole('tab', { name: 'Evaluaciones', exact: true }).click();
  await expect(page.locator('#panel-evaluaciones')).toContainText('Aprobada');
  await page.screenshot({ path: testInfo.outputPath('evaluation-follow-up-workflow.png'), fullPage: true });

  const filterRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === '/api/matrices-riesgos/evaluaciones');
  await page.locator('#filtro-estado').selectOption('BORRADOR');
  await filterRequest;
  const afterFilter = await request.get(`http://localhost:5043/api/matrices-riesgos/evaluaciones/${evaluation.id}`);
  expect((await afterFilter.json() as { datos: { evaEstado: string } }).datos.evaEstado).toBe('APROBADA');
  await concurrencyA.close();
  await pageB.close();
  console.log('BLOCK7_MATRIX_API_ROUTES_MOCKED=0');
  console.log('BLOCK9_CRITICAL_ROUTES_MOCKED=0');
  console.log('BLOCK9_MITIGATION_CRUD=PASS');
  console.log('BLOCK9_MONITORING_CRUD=PASS');
  console.log('BLOCK9_EVIDENCE=PASS');
  console.log('BLOCK9_RBAC=PASS');
  console.log('BLOCK9_AREA_UGR_ISOLATION=PASS');
  console.log('BLOCK9_AUDIT_TRAIL=PASS');
  console.log('BLOCK9_PROJECTION_70_82=PASS');
  console.log('BLOCK9_RESPONSIVE_1280_390=PASS');
});

test('Block 12 UI renders all 59 workbook risk identities from Oracle XE API', async ({ page, request }) => {
  const required = process.env['RL_BLOCK12_RISKS_UI_ORACLE_REQUIRED'] === 'true';
  test.skip(!required, 'The 59-risk UI parity test requires the disposable Oracle XE browser host.');

  const canonicalResponse = await request.get('http://127.0.0.1:5043/__e2e/risk-identities');
  expect(canonicalResponse.ok()).toBeTruthy();
  const canonical = await canonicalResponse.json() as Array<{
    ordinal: number;
    riskId: number;
    riskCode: string;
    riskName: string;
  }>;
  expect(canonical).toHaveLength(59);
  expect(canonical.map(risk => risk.ordinal)).toEqual(Array.from({ length: 59 }, (_, index) => index + 1));
  expect(new Set(canonical.map(risk => risk.riskCode)).size).toBe(59);

  const fixtureResponse = await request.get('http://127.0.0.1:5043/__e2e/fixture');
  expect(fixtureResponse.ok()).toBeTruthy();
  const fixture = await fixtureResponse.json() as Fixture;
  const riskResponsePromise = page.waitForResponse(response =>
    response.request().method() === 'GET'
    && new URL(response.url()).pathname === '/api/matrices-riesgos/riesgos/paginado');

  await installNonCriticalFixtures(page, fixture, {}, { useRealRiskList: true });
  await page.goto('/matrices-riesgos');
  await expect(page.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();

  const riskResponse = await riskResponsePromise;
  expect(riskResponse.status()).toBe(200);
  const riskBody = await riskResponse.json() as {
    datos: {
      items: Array<{ rieId: number; rieCodigo: string; rieNombre: string }>;
      totalRegistros: number;
    };
  };
  expect(riskBody.datos.totalRegistros).toBe(59);
  expect(riskBody.datos.items).toHaveLength(59);

  const apiIdentities = riskBody.datos.items.map(risk => ({
    riskId: risk.rieId,
    riskCode: risk.rieCodigo,
    riskName: risk.rieNombre,
  }));
  const expectedIdentities = canonical.map(risk => ({
    riskId: risk.riskId,
    riskCode: risk.riskCode,
    riskName: risk.riskName,
  }));
  const byCode = (left: { riskCode: string }, right: { riskCode: string }) => left.riskCode.localeCompare(right.riskCode);
  expect([...apiIdentities].sort(byCode)).toEqual([...expectedIdentities].sort(byCode));

  await page.getByRole('button', { name: 'Nueva evaluación' }).click();
  const riskCombobox = page.getByRole('combobox', { name: 'Riesgo Institucional a Evaluar' });
  await riskCombobox.click();
  const renderedOptions = page.locator('[data-ui-bounded-select-scroll] [role="option"]');
  await expect(renderedOptions).toHaveCount(60);
  const rendered = await renderedOptions.evaluateAll(options => options
    .filter(option => !option.id.endsWith('-option-placeholder'))
    .map(option => ({
      riskId: Number(option.id.match(/-option-(\d+)$/)?.[1]),
      label: option.textContent?.trim() ?? '',
    })));
  expect(rendered).toHaveLength(59);
  const renderedIdentities = rendered.map(option => {
    const expected = expectedIdentities.find(risk => risk.riskId === option.riskId);
    return { riskId: option.riskId, riskCode: expected?.riskCode ?? '', riskName: option.label };
  });
  expect([...renderedIdentities].sort(byCode)).toEqual([...expectedIdentities.map(risk => ({
    riskId: risk.riskId,
    riskCode: risk.riskCode,
    riskName: `${risk.riskCode} — ${risk.riskName}`,
  }))].sort(byCode));
  console.log('BLOCK12_ORACLE_XE_API_RISK_IDENTITIES=59/59');
  console.log('BLOCK12_ORACLE_XE_UI_RISK_IDENTITIES=59/59');
});

test('Block 12 Full Matrix UI preserves all 2006 workbook calculation results from Oracle XE', async ({ page, request }) => {
  test.setTimeout(240_000);
  const required = process.env['RL_BLOCK12_FULL_CHAIN_UI_REQUIRED'] === 'true';
  test.skip(!required, 'The 2006-result full-matrix UI parity test requires disposable Oracle XE fixtures.');

  const fullChainResponse = await request.post('http://127.0.0.1:5043/__e2e/seed-full-chain-calculations');
  expect(fullChainResponse.ok(), await fullChainResponse.text()).toBeTruthy();
  const fixtures = await fullChainResponse.json() as Array<{
    ordinal: number;
    riskId: number;
    evaluationId: number;
    riskCode: string;
    expected: Record<string, number | string | null>;
  }>;
  expect(fixtures).toHaveLength(59);
  expect(fixtures.map(item => item.ordinal)).toEqual(Array.from({ length: 59 }, (_, index) => index + 1));
  expect(fixtures.reduce((count, item) => count + Object.keys(item.expected).length, 0)).toBe(2006);
  expect(Object.keys(fixtures.find(item => item.riskCode === 'ROP-CUMP-54')?.expected ?? {})).toHaveLength(34);
  const transitionFixture = fixtures[0];
  const uiEvaluation: { id?: number; data?: Record<string, unknown>; state?: string } = {
    id: transitionFixture.evaluationId,
    state: 'BORRADOR',
  };

  const fixtureResponse = await request.get('http://127.0.0.1:5043/__e2e/fixture');
  expect(fixtureResponse.ok()).toBeTruthy();
  const fixture = await fixtureResponse.json() as Fixture;
  await installNonCriticalFixtures(page, fixture, uiEvaluation, { useRealConsolidated: true });
  await page.goto('/matrices-riesgos');
  await expect(page.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  const initialConsolidatedRequest = waitForConsolidatedRequest(page, '', 'TODOS');
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  expect((await initialConsolidatedRequest).status()).toBe(200);
  const initialAllModeRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname.endsWith('/evaluaciones/consolidadas')
    && new URL(response.url()).searchParams.get('modo') === 'TODAS_AUTORIZADAS');
  await page.locator('#consolidado-modo').selectOption('TODAS_AUTORIZADAS');
  expect((await initialAllModeRequest).status()).toBe(200);

  let uiCalculationValues = 0;
  let preTransitionBusinessHash = '';
  const workflowMatrixTrace: Array<{ method: string; path: string; status: number }> = [];
  for (const item of fixtures) {
    const listRequest = waitForConsolidatedRequest(page, item.riskCode, 'TODOS');
    await page.locator('#consolidado-buscar').fill(item.riskCode);
    const listResponse = await listRequest;
    expect(listResponse.status(), `Consolidado request failed for ${item.riskCode}`).toBe(200);
    const row = page.locator(`#panel-consolidado tbody tr[data-evaluacion-id="${item.evaluationId}"]`);
    await expect(row).toBeVisible();
    const block6Request = page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${item.evaluationId}/bloque6`);
    const projectionRequest = page.waitForResponse(response =>
      response.request().method() === 'GET'
      && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${item.evaluationId}/proyeccion-institucional`);
    await row.locator('[data-matrix-open="complete"]').click();
    const projectionResponse = await projectionRequest;
    expect(projectionResponse.status(), `Projection request failed for ${item.riskCode}`).toBe(200);
    expect((await block6Request).status(), `Monitoring fields failed for ${item.riskCode}`).toBe(200);
    const projectionBody = await projectionResponse.json() as { datos: { evaluationId: number; fields: Array<{ fieldNumber: number; value: unknown; state: string }> } };
    if (item === fixtures[0]) {
      expect(projectionBody.datos.evaluationId).toBe(item.evaluationId);
      expect(projectionBody.datos.fields).toHaveLength(82);
      preTransitionBusinessHash = createHash('sha256')
        .update(JSON.stringify(projectionBody.datos.fields.map(field => [field.fieldNumber, field.value, field.state])))
        .digest('hex');
    }
    const matrixModal = page.locator('[data-matrix-modal="complete"]');
    await expect(matrixModal).toBeVisible();
    await expect(matrixModal.getByText('Cargando la evaluación y su riesgo maestro…')).toHaveCount(0);
    if (item === fixtures[0]) {
      const renderedFieldNumbers = await matrixModal.locator('[data-matrix-field]').evaluateAll(elements =>
        [...new Set(elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))]);
      expect(renderedFieldNumbers).toHaveLength(82);
      await expect(matrixModal.getByText(/La evaluación fue modificada por otra sesión o usuario/)).toHaveCount(0);
    }
    for (const [fieldNumber, expected] of Object.entries(item.expected)) {
      const ordinal = fieldNumber.padStart(2, '0');
      const displayed = (await matrixModal.locator(`[data-matrix-field="${ordinal}"] dd`).innerText()).trim();
      const percentField = [23, 27, 31, 33].includes(Number(fieldNumber));
      const visibleExpected = typeof expected === 'string' ? expected.trim() : expected;
      const expectedDisplay = visibleExpected === null || visibleExpected === ''
        ? 'Sin dato'
        : percentField && typeof visibleExpected === 'number'
          ? `${new Intl.NumberFormat('es-HN', { maximumFractionDigits: 2 }).format(visibleExpected)}%`
          : String(visibleExpected);
      expect(displayed, `${item.riskCode}/F${fieldNumber} differs in Full Matrix UI`).toBe(expectedDisplay);
      uiCalculationValues++;
    }
    await matrixModal.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();
    await expect(matrixModal).toBeHidden();
  }

  const traceMatrixRequests = (response: Response): void => {
    const url = new URL(response.url());
    if (url.port !== '5043' || !url.pathname.startsWith('/api/matrices-riesgos/')) return;
    workflowMatrixTrace.push({ method: response.request().method(), path: url.pathname, status: response.status() });
  };
  const consolidatedSearch = page.locator('#consolidado-buscar');
  const filteredConsolidated = waitForConsolidatedRequest(page, transitionFixture.riskCode, 'TODOS');
  await consolidatedSearch.fill(transitionFixture.riskCode);
  expect((await filteredConsolidated).status()).toBe(200);
  const transitionedRow = page.locator(`#panel-consolidado tbody tr[data-evaluacion-id="${transitionFixture.evaluationId}"]`);
  await expect(transitionedRow).toBeVisible();

  const transitionUrl = `http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}/transiciones`;
  const initialDetailResponse = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}`);
  expect(initialDetailResponse.status()).toBe(200);
  const initialState = (await initialDetailResponse.json() as { datos: { evaEstado: string } }).datos.evaEstado;
  const preparationTransitionStatus = initialState === 'BORRADOR'
    ? null
    : (await request.post(`${transitionUrl}?nuevoEstado=BORRADOR&motivo=${encodeURIComponent('Preparación aislada del escenario post-workflow')}`)).status();
  if (preparationTransitionStatus !== null) expect(preparationTransitionStatus).toBe(200);
  const draftFilterRequest = waitForConsolidatedRequest(page, transitionFixture.riskCode, 'BORRADOR');
  uiEvaluation.state = 'BORRADOR';
  await page.locator('#consolidado-estado').selectOption('BORRADOR');
  expect((await draftFilterRequest).status()).toBe(200);
  await expect(transitionedRow).toBeVisible();
  await expect(transitionedRow).toContainText('Borrador');

  const preTransitionProjectionRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}/proyeccion-institucional`);
  const preTransitionBlock6Request = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${transitionFixture.evaluationId}/bloque6`);
  await transitionedRow.locator('[data-matrix-open="complete"]').click();
  const preTransitionProjectionResponse = await preTransitionProjectionRequest;
  expect(preTransitionProjectionResponse.status()).toBe(200);
  expect((await preTransitionBlock6Request).status()).toBe(200);
  const preTransitionProjection = await preTransitionProjectionResponse.json() as { datos: { evaluationId: number; fields: MatrixProjectionField[] } };
  expect(preTransitionProjection.datos.evaluationId).toBe(transitionFixture.evaluationId);
  expect(preTransitionProjection.datos.fields).toHaveLength(82);
  preTransitionBusinessHash = createHash('sha256')
    .update(JSON.stringify(preTransitionProjection.datos.fields.map(field => [field.fieldNumber, field.value, field.state])))
    .digest('hex');
  const preTransitionMatrix = page.locator('[data-matrix-modal="complete"]');
  await expect(preTransitionMatrix.getByText('Cargando la evaluación y su riesgo maestro…')).toHaveCount(0);
  // The loading label can disappear before Angular completes the asynchronous
  // Full Matrix field projection. Wait for the REAL 82 distinct fields, rather
  // than accepting an incomplete (e.g. 72/82) intermediate DOM snapshot.
  await expect.poll(async () => preTransitionMatrix.locator('[data-matrix-field]').evaluateAll(elements =>
    [...new Set(elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))].length), {
    message: 'Full Matrix pre-transition must render all 82 unique fields from the real Oracle projection',
    timeout: 20_000,
    intervals: [200, 350, 500, 750],
  }).toBe(82);
  const preTransitionRenderedNumbers = await preTransitionMatrix.locator('[data-matrix-field]').evaluateAll(elements =>
    [...new Set(elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))]);
  expect(preTransitionRenderedNumbers).toHaveLength(82);
  await expect(preTransitionMatrix.locator('.modal-metadata-card dd').nth(1)).toHaveText('Borrador');
  await expect(preTransitionMatrix.getByText(/La evaluación fue modificada por otra sesión o usuario/)).toHaveCount(0);
  await expect(page.getByText(/La evaluación fue modificada por otra sesión o usuario/)).toHaveCount(0);
  await assertRenderedMatrixMatchesProjection(preTransitionMatrix, preTransitionProjection.datos.fields);
  await preTransitionMatrix.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();
  const preTransitionDetailResponse = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}`);
  expect(preTransitionDetailResponse.status()).toBe(200);
  const preTransitionDetail = (await preTransitionDetailResponse.json() as { datos: {
    evaId: number; evaRiesgoId: number; evaVersionId: number; evaDataJson: string; evaDataCalcJson: string; evaVri: number | null; evaVrr: number | null;
  } }).datos;
  const preTransitionCanonicalBusinessHash = createHash('sha256').update(JSON.stringify([
    preTransitionDetail.evaId,
    preTransitionDetail.evaRiesgoId,
    preTransitionDetail.evaVersionId,
    preTransitionDetail.evaDataJson,
    preTransitionDetail.evaDataCalcJson,
    preTransitionDetail.evaVri,
    preTransitionDetail.evaVrr,
  ])).digest('hex');

  await page.getByRole('tab', { name: 'Evaluaciones', exact: true }).click();
  const evaluationsRow = page.locator('#panel-evaluaciones tbody tr').filter({ hasText: `#${transitionFixture.evaluationId}` });
  await expect(evaluationsRow).toBeVisible();
  await evaluationsRow.getByRole('button', { name: /Seguimiento de evaluaci.n/ }).click();
  const followUpModal = page.locator('dialog[aria-labelledby="titulo-modal-seguimiento"]');
  await expect(followUpModal).toBeVisible();
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('Borrador');
  await page.locator('#seg-motivo').fill('Full chain workflow to review');
  await page.locator('#seg-nuevo-estado').selectOption('EN_REVISION');
  const firstFollowUpResponsePromise = page.waitForResponse(response => response.request().method() === 'POST'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}/transiciones`);
  await followUpModal.getByRole('button', { name: /Aplicar transici.n de estado/ }).click();
  const firstFollowUpResponse = await firstFollowUpResponsePromise;
  workflowMatrixTrace.push({ method: 'POST', path: new URL(firstFollowUpResponse.url()).pathname, status: firstFollowUpResponse.status() });
  expect(firstFollowUpResponse.status()).toBe(200);
  uiEvaluation.state = 'EN_REVISION';
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('En revisión');
  await aceptarNotificacionInstitucional(page, 'El estado de la evaluación se actualizó a En revisión.');
  await followUpModal.getByRole('button', { name: 'Cerrar seguimiento' }).last().click();
  await expect(followUpModal).toBeHidden();

  await evaluationsRow.getByRole('button', { name: /Seguimiento de evaluaci.n/ }).click();
  await expect(followUpModal).toBeVisible();
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('En revisión');
  await page.locator('#seg-motivo').fill('Full chain workflow to approval after review');
  await page.locator('#seg-nuevo-estado').selectOption('APROBADA');
  const transitionResponsePromise = page.waitForResponse(response => response.request().method() === 'POST'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}/transiciones`);
  await followUpModal.getByRole('button', { name: /Aplicar transici.n de estado/ }).click();
  const transitionResponse = await transitionResponsePromise;
  workflowMatrixTrace.push({ method: 'POST', path: new URL(transitionResponse.url()).pathname, status: transitionResponse.status() });
  expect(transitionResponse.status()).toBe(200);
  uiEvaluation.state = 'APROBADA';
  await expect(followUpModal.locator('.modal-header-institutional p strong')).toHaveText('Aprobada');
  await aceptarNotificacionInstitucional(page, 'El estado de la evaluación se actualizó a Aprobada.');
  const postTransitionDetailResponse = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}`);
  expect(postTransitionDetailResponse.status()).toBe(200);
  const postTransitionDetail = (await postTransitionDetailResponse.json() as { datos: {
    evaId: number; evaRiesgoId: number; evaVersionId: number; evaDataJson: string; evaDataCalcJson: string; evaVri: number | null; evaVrr: number | null; evaEstado: string;
  } }).datos;
  expect(postTransitionDetail.evaId).toBe(transitionFixture.evaluationId);
  expect(postTransitionDetail.evaEstado).toBe('APROBADA');
  expect(createHash('sha256').update(JSON.stringify([
    postTransitionDetail.evaId,
    postTransitionDetail.evaRiesgoId,
    postTransitionDetail.evaVersionId,
    postTransitionDetail.evaDataJson,
    postTransitionDetail.evaDataCalcJson,
    postTransitionDetail.evaVri,
    postTransitionDetail.evaVrr,
  ])).digest('hex')).toBe(preTransitionCanonicalBusinessHash);
  await followUpModal.getByRole('button', { name: 'Cerrar seguimiento' }).last().click();
  await expect(followUpModal).toBeHidden();
  const approvedListRequest = waitForConsolidatedRequest(page, transitionFixture.riskCode, 'BORRADOR');
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  expect((await approvedListRequest).status()).toBe(200);
  const approvedFilterRequest = waitForConsolidatedRequest(page, transitionFixture.riskCode, 'APROBADA');
  await page.locator('#consolidado-estado').selectOption('APROBADA');
  expect((await approvedFilterRequest).status()).toBe(200);
  const approvedSearchRequest = waitForConsolidatedRequest(page, transitionFixture.riskCode, 'APROBADA');
  await consolidatedSearch.fill(transitionFixture.riskCode);
  expect((await approvedSearchRequest).status()).toBe(200);
  await expect(transitionedRow).toContainText('Aprobada');
  const historyResponse = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}/flujos`);
  workflowMatrixTrace.push({ method: 'GET', path: new URL(historyResponse.url()).pathname, status: historyResponse.status() });
  expect(historyResponse.status()).toBe(200);
  expect((await historyResponse.json() as { datos: Array<{ fluEstado: string }> }).datos.map(flow => flow.fluEstado))
    .toEqual(expect.arrayContaining(['EN_REVISION', 'APROBADA']));
  page.on('response', traceMatrixRequests);
  const postTransitionProjectionRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${transitionFixture.evaluationId}/proyeccion-institucional`);
  const postTransitionBlock6Request = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${transitionFixture.evaluationId}/bloque6`);
  await transitionedRow.locator('[data-matrix-open="complete"]').click();
  const postTransitionProjectionResponse = await postTransitionProjectionRequest;
  const postTransitionBlock6Response = await postTransitionBlock6Request;
  workflowMatrixTrace.push({ method: 'GET', path: new URL(postTransitionBlock6Response.url()).pathname, status: postTransitionBlock6Response.status() });
  expect(postTransitionBlock6Response.status()).toBe(200);
  const matrixModal = page.locator('[data-matrix-modal="complete"]');
  await expect(matrixModal).toBeVisible();
  await expect(matrixModal.getByText('Cargando la evaluación y su riesgo maestro…')).toHaveCount(0);
  const postTransitionBody = postTransitionProjectionResponse.status() === 200
    ? await postTransitionProjectionResponse.json() as { datos: { evaluationId: number; fields: MatrixProjectionField[] } }
    : null;
  const postTransitionFieldNumbers = postTransitionBody?.datos.fields.map(field => field.fieldNumber) ?? [];
  // The API may resolve while the observable view is still rendering fields.
  // Poll the complete 82-field DOM contract; retain all exact-value assertions.
  await expect.poll(async () => matrixModal.locator('[data-matrix-field]').evaluateAll(elements =>
    [...new Set(elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))].length), {
    message: 'Full Matrix post-transition must render all 82 unique Oracle-backed fields',
    timeout: 20_000,
    intervals: [200, 350, 500, 750],
  }).toBe(82);
  const renderedPostTransitionNumbers = await matrixModal.locator('[data-matrix-field]').evaluateAll(elements =>
    [...new Set(elements.map(element => Number(element.getAttribute('data-matrix-field'))).filter(Number.isFinite))]);
  const warningVisible = await matrixModal.getByText(/La evaluación fue modificada por otra sesión o usuario/).count() > 0
    || await page.getByText(/La evaluación fue modificada por otra sesión o usuario/).count() > 0;
  page.off('response', traceMatrixRequests);
  const postTransitionBusinessHash = postTransitionBody
    ? createHash('sha256').update(JSON.stringify(postTransitionBody.datos.fields.map(field => [field.fieldNumber, field.value, field.state]))).digest('hex')
    : null;
  await test.info().attach('post-workflow-full-matrix-diagnostic', {
    body: JSON.stringify({
      evaluationId: transitionFixture.evaluationId,
      transitionStatus: transitionResponse.status(),
      initialServerState: initialState,
      preparationTransitionStatus,
      preTransitionFieldCount: preTransitionProjection.datos.fields.length,
      preTransitionBusinessHash,
      postTransitionHttpStatus: postTransitionProjectionResponse.status(),
      postTransitionResponseFieldCount: postTransitionFieldNumbers.length,
      postTransitionRenderedFieldCount: renderedPostTransitionNumbers.length,
      postTransitionState: (await matrixModal.locator('.modal-metadata-card dd').nth(1).textContent())?.trim() ?? null,
      warningVisible,
      blankBody: renderedPostTransitionNumbers.length === 0,
      businessHashUnchanged: preTransitionBusinessHash === postTransitionBusinessHash,
      requests: workflowMatrixTrace,
    }, null, 2),
    contentType: 'application/json',
  });
  expect(postTransitionProjectionResponse.status()).toBe(200);
  expect(postTransitionBody?.datos.evaluationId).toBe(transitionFixture.evaluationId);
  expect(postTransitionFieldNumbers).toHaveLength(82);
  expect(renderedPostTransitionNumbers).toHaveLength(82);
  await expect(matrixModal.locator('.modal-metadata-card dd').nth(1)).toHaveText('Aprobada');
  expect(warningVisible).toBe(false);
  expect(postTransitionBusinessHash).toBe(preTransitionBusinessHash);
  await assertRenderedMatrixMatchesProjection(matrixModal, postTransitionBody!.datos.fields);

  const destinationLabels: Record<string, string> = {
    APROBADA: 'Aprobada',
    BORRADOR: 'Borrador',
    CERRADA: 'Cerrada',
    EN_REVISION: 'En revisión',
    OBSERVADA: 'Observada',
    RECHAZADA: 'Rechazada',
  };
  const destinationResults = ['APROBADA'];
  await matrixModal.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();

  // The first phase opens the complete matrix 59 times and exercises the
  // workflow in the same Angular component instance. Reset the browser view
  // before the destination phase so stale component subscriptions or DOM
  // state cannot suppress the next real consolidated request. The request is
  // still matched exactly and its HTTP status remains asserted below.
  await page.reload({ waitUntil: 'domcontentloaded' });
  await expect(page.getByRole('heading', { name: 'Evaluaciones de Riesgo' })).toBeVisible();
  const resetConsolidatedRequest = waitForConsolidatedRequest(page, '', 'TODOS');
  await page.getByRole('tab', { name: /Consolidado|Evaluaciones consolidadas/i }).click();
  expect((await resetConsolidatedRequest).status()).toBe(200);
  const resetAllModeRequest = page.waitForResponse(response => response.request().method() === 'GET'
    && new URL(response.url()).pathname.endsWith('/evaluaciones/consolidadas')
    && new URL(response.url()).searchParams.get('modo') === 'TODAS_AUTORIZADAS');
  await page.locator('#consolidado-modo').selectOption('TODAS_AUTORIZADAS');
  expect((await resetAllModeRequest).status()).toBe(200);
  await expect(page.locator('#consolidado-buscar')).toHaveValue('');
  await expect(page.locator('#consolidado-estado')).toHaveValue('TODOS');

  const destinationFixtures = [
    { item: fixtures[1], destination: 'BORRADOR' },
    { item: fixtures[2], destination: 'CERRADA' },
    { item: fixtures[3], destination: 'EN_REVISION' },
    { item: fixtures[4], destination: 'OBSERVADA' },
    { item: fixtures[5], destination: 'RECHAZADA' },
  ];
  for (const { item, destination } of destinationFixtures) {
    const detailBeforePreparation = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${item.evaluationId}`);
    expect(detailBeforePreparation.status()).toBe(200);
    const stateBeforePreparation = (await detailBeforePreparation.json() as { datos: { evaEstado: string } }).datos.evaEstado;
    if (stateBeforePreparation !== 'BORRADOR') {
      const prepareDraftUrl = `http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${item.evaluationId}/transiciones?nuevoEstado=BORRADOR&motivo=${encodeURIComponent('Prepare independent Full Matrix destination fixture')}`;
      expect((await request.post(prepareDraftUrl)).status()).toBe(200);
    }

    await refreshConsolidatedFor(page, 'BORRADOR', item.riskCode);
    const draftRow = page.locator(`#panel-consolidado tbody tr[data-evaluacion-id="${item.evaluationId}"]`);
    await expect(draftRow).toBeVisible();
    await expect(draftRow).toContainText('Borrador');
    const beforeProjectionRequest = page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${item.evaluationId}/proyeccion-institucional`);
    const beforeBlock6Request = page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${item.evaluationId}/bloque6`);
    await draftRow.locator('[data-matrix-open="complete"]').click();
    const beforeProjectionResponse = await beforeProjectionRequest;
    expect(beforeProjectionResponse.status(), `${item.riskCode} pre-transition matrix HTTP`).toBe(200);
    expect((await beforeBlock6Request).status()).toBe(200);
    const beforeProjection = (await beforeProjectionResponse.json() as { datos: { evaluationId: number; fields: MatrixProjectionField[] } }).datos;
    expect(beforeProjection.evaluationId).toBe(item.evaluationId);
    expect(beforeProjection.fields).toHaveLength(82);
    const beforeHash = createHash('sha256')
      .update(JSON.stringify(beforeProjection.fields.map(field => [field.fieldNumber, field.value, field.state])))
      .digest('hex');
    const beforeMatrix = page.locator('[data-matrix-modal="complete"]');
    await expect(beforeMatrix).toBeVisible();
    await expect(beforeMatrix.getByText('Cargando la evaluación y su riesgo maestro…')).toHaveCount(0);
    await expect(beforeMatrix.locator('.modal-metadata-card dd').nth(1)).toHaveText('Borrador');
    await expect(beforeMatrix.getByText(/La evaluación fue modificada por otra sesión o usuario/)).toHaveCount(0);
    await expect(page.getByText(/La evaluación fue modificada por otra sesión o usuario/)).toHaveCount(0);
    const preTransitionValueParitySamples = await assertRenderedMatrixMatchesProjection(beforeMatrix, beforeProjection.fields);
    await beforeMatrix.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();

    const transitionTargets = destination === 'BORRADOR' ? ['EN_REVISION', 'BORRADOR'] : [destination];
    for (const target of transitionTargets) {
      const transitionUrl = `http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${item.evaluationId}/transiciones?nuevoEstado=${target}&motivo=${encodeURIComponent(`Full Matrix destination coverage ${target}`)}`;
      const transitionResponseForFixture = await request.post(transitionUrl);
      expect(transitionResponseForFixture.status(), `${item.riskCode} transition to ${target}`).toBe(200);
    }

    const detailResponse = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${item.evaluationId}`);
    expect(detailResponse.status()).toBe(200);
    expect((await detailResponse.json() as { datos: { evaId: number; evaEstado: string } }).datos)
      .toMatchObject({ evaId: item.evaluationId, evaEstado: destination });
    const historyResponseForFixture = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/evaluaciones/${item.evaluationId}/flujos`);
    expect(historyResponseForFixture.status()).toBe(200);
    const historyStates = (await historyResponseForFixture.json() as { datos: Array<{ fluEstado: string }> }).datos.map(flow => flow.fluEstado);
    expect(historyStates).toEqual(expect.arrayContaining(transitionTargets));

    // Keep the already-rendered BORRADOR row stale on purpose. The read must
    // refresh canonical detail/state when Matriz completa opens, without F5.
    await expect(draftRow).toBeVisible();
    await expect(draftRow).toContainText('Borrador');

    const destinationProjectionRequest = page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === `/api/matrices-riesgos/evaluaciones/${item.evaluationId}/proyeccion-institucional`);
    const destinationBlock6Request = page.waitForResponse(response => response.request().method() === 'GET'
      && new URL(response.url()).pathname === `/api/matrices-riesgos/monitoreo/evaluaciones/${item.evaluationId}/bloque6`);
    await draftRow.locator('[data-matrix-open="complete"]').click();
    const destinationProjectionResponse = await destinationProjectionRequest;
    expect(destinationProjectionResponse.status(), `${destination} Matriz completa HTTP`).toBe(200);
    expect((await destinationBlock6Request).status(), `${destination} Matriz completa monitoring`).toBe(200);
    const destinationProjection = (await destinationProjectionResponse.json() as { datos: { evaluationId: number; fields: MatrixProjectionField[] } }).datos;
    expect(destinationProjection.evaluationId).toBe(item.evaluationId);
    expect(destinationProjection.fields).toHaveLength(82);
    const afterHash = createHash('sha256')
      .update(JSON.stringify(destinationProjection.fields.map(field => [field.fieldNumber, field.value, field.state])))
      .digest('hex');
    expect(afterHash, `${destination} business projection parity`).toBe(beforeHash);

    const destinationMatrix = page.locator('[data-matrix-modal="complete"]');
    await expect(destinationMatrix).toBeVisible();
    await expect(destinationMatrix.getByText('Cargando la evaluación y su riesgo maestro…')).toHaveCount(0);
    await expect(destinationMatrix.locator('[role="alert"]')).toHaveCount(0);
    await expect(destinationMatrix.locator('.modal-metadata-card dd').nth(1)).toHaveText(destinationLabels[destination]);
    await expect(destinationMatrix.getByText(/La evaluación fue modificada por otra sesión o usuario/)).toHaveCount(0);
    await expect(page.getByText(/La evaluación fue modificada por otra sesión o usuario/)).toHaveCount(0);
    const postTransitionValueParitySamples = await assertRenderedMatrixMatchesProjection(destinationMatrix, destinationProjection.fields);
    const renderedDestinationCount = await destinationMatrix.locator('[data-matrix-field]')
      .evaluateAll(elements => new Set(elements.map(element => Number(element.getAttribute('data-matrix-field')))).size);
    expect(renderedDestinationCount).toBe(82);
    destinationResults.push(destination);
    console.log(`POST_TRANSITION_DESTINATION_FULL_MATRIX=${destination}:HTTP=${destinationProjectionResponse.status()};rendered=82/82;labels=82/82;order=PASS;valueSamples=${postTransitionValueParitySamples};preTransitionValueSamples=${preTransitionValueParitySamples};header=${destinationLabels[destination]};warning=NO;blank=NO`);
    console.log(`STALE_CLIENT_READ_FULL_MATRIX=${destination}:PASS`);
    await destinationMatrix.getByRole('button', { name: 'Cerrar Matriz completa' }).first().click();
  }
  expect(destinationResults.sort()).toEqual(['APROBADA', 'BORRADOR', 'CERRADA', 'EN_REVISION', 'OBSERVADA', 'RECHAZADA'].sort());
  console.log('POST_TRANSITION_DESTINATION_FULL_MATRIX=6/6');
  console.log('BROWSER_POST_TRANSITION_DESTINATION_MATRIX=6/6');

  expect(uiCalculationValues).toBe(2006);
  console.log('BLOCK12_ORACLE_XE_FULL_MATRIX_UI_CALCULATIONS=2006/2006');
  console.log('BLOCK12_ROP_CUMP_54_FULL_CHAIN_UI=34/34');
});
