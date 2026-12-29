import { expect, test } from '@playwright/test';
import { Buffer } from 'node:buffer';

type Fixture = { familyId: number; familyCode: string; versionId: number; triggerName: string };
type CausalFault = {
  traceId: string;
  method: string;
  path: string;
  versionId: number;
  oracleCode: string;
  triggerName: string;
  triggerMatched: boolean;
  faultMessageMatched: boolean;
};
type Snapshot = {
  versionId: number;
  familyId: number;
  code: string;
  state: string;
  vigency: number;
  json: string;
  hash: string;
  auditCount: number;
  triggerEnabled: boolean;
  causalFaultCount: number;
  causalFaults: CausalFault[];
};

test.describe.configure({ retries: 0 });
test.skip(process.env.RL_P03_TX12_AUDIT_FAILURE_REQUIRED !== 'true', 'TX12 negative E2E requires the disposable Oracle XE host and dedicated runner.');

function unsignedTestToken(): string {
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode({
    nameid: '987654', uid: 'tx12-audit-rollback-e2e', role: 'ADMINISTRADOR', modulos: '10', exp: Math.floor(Date.now() / 1000) + 3600
  })}.`;
}

test('TX12 certifica fallo real de auditoría y rollback desde Angular', async ({ page, request }) => {
  const token = unsignedTestToken();
  const fixtureResponse = await request.get('http://127.0.0.1:5043/__e2e/tx12-audit-fixture');
  expect(fixtureResponse.status()).toBe(200);
  const fixture = await fixtureResponse.json() as Fixture;
  const snapshot = async (): Promise<Snapshot> => {
    const response = await request.get('http://127.0.0.1:5043/__e2e/tx12-audit-snapshot');
    expect(response.status()).toBe(200);
    return await response.json() as Snapshot;
  };

  await page.addInitScript(accessToken => {
    localStorage.setItem('access_token', accessToken);
    localStorage.setItem('rl_session_last_activity_at', String(Date.now()));
    localStorage.setItem('refresh_token', 'tx12-audit-rollback-e2e');
    localStorage.setItem('token_expira', new Date(Date.now() + 3_600_000).toISOString());
  }, token);
  await page.goto('/matrices-riesgos');

  const initial = await snapshot();
  expect(initial).toMatchObject({
    versionId: fixture.versionId,
    familyId: fixture.familyId,
    code: 'TX12_AUDIT_V1',
    state: 'DRAFT',
    vigency: 0,
    auditCount: 0,
    triggerEnabled: true
  });
  const initialDefinition = JSON.parse(initial.json) as { codigoFormulario?: string };
  expect(initialDefinition.codigoFormulario, 'TX12 fixture identity mismatch: VER_CODIGO and codigoFormulario differ').toBe(initial.code);
  const original = { json: initial.json, hash: initial.hash, state: initial.state, vigency: initial.vigency, auditCount: initial.auditCount };

  await page.getByRole('tab', { name: 'Plantillas' }).click();
  await page.locator('#gestor-buscar-familia').fill(fixture.familyCode);
  const familyRow = page.locator('table[data-ui-fam-table="principal"] tbody tr').filter({ hasText: fixture.familyCode });
  await expect(familyRow).toHaveCount(1);
  await familyRow.getByRole('button', { name: 'Ver versiones' }).click();
  const detail = page.locator('dialog[open]').filter({ hasText: 'Detalle de Matriz de Riesgo' });
  await detail.locator('table tbody tr').filter({ hasText: 'TX12_AUDIT_V1' }).getByRole('button', { name: 'Editar definición de la versión' }).click();
  const builder = page.locator('dialog[open]').filter({ hasText: 'Constructor de Formularios Dinámicos' });
  await expect(builder).toBeVisible();

  const titleInput = builder.locator('input[id^="seccion-titulo-"]').first();
  await expect(titleInput).toBeVisible();
  await titleInput.fill('TX12 cambio que debe revertirse');
  const putResponse = page.waitForResponse(response => response.request().method() === 'PUT'
    && new URL(response.url()).pathname === `/api/matrices-riesgos/formularios/${fixture.versionId}/definicion-v2`);
  await builder.locator('#btn-guardar-builder').click();
  const confirmationButton = page.getByRole('button', { name: 'Sí, guardar definición' });
  await expect(confirmationButton).toBeVisible();
  await confirmationButton.click();
  const put = await putResponse;
  const requestBody = put.request().postDataJSON() as { jsonConfig: string; hashEsperado: string; catalogosRetirar: unknown[] };
  expect(requestBody).toMatchObject({
    jsonConfig: expect.any(String),
    hashEsperado: original.hash,
    catalogosRetirar: []
  });
  const submittedDefinition = JSON.parse(requestBody.jsonConfig) as { codigoFormulario?: string };
  expect(submittedDefinition.codigoFormulario, 'TX12 payload must preserve the version identity').toBe(initial.code);
  const putBody = await put.text();
  if (put.status() !== 500) {
    const unexpectedSnapshot = await snapshot();
    let sanitizedMessage: string | null = null;
    try {
      const parsed = JSON.parse(putBody) as { mensaje?: unknown; title?: unknown };
      sanitizedMessage = typeof parsed.mensaje === 'string'
        ? parsed.mensaje
        : typeof parsed.title === 'string'
          ? parsed.title
          : null;
    } catch {
      sanitizedMessage = null;
    }
    const diagnostic = JSON.stringify({
      expectedStatus: 500,
      actualStatus: put.status(),
      versionId: fixture.versionId,
      familyId: fixture.familyId,
      code: unexpectedSnapshot.code,
      state: unexpectedSnapshot.state,
      vigency: unexpectedSnapshot.vigency,
      auditCount: unexpectedSnapshot.auditCount,
      triggerEnabled: unexpectedSnapshot.triggerEnabled,
      causalFaultCount: unexpectedSnapshot.causalFaultCount,
      message: sanitizedMessage
    });
    expect(put.status(), `TX12 unexpected PUT status: ${diagnostic}`).toBe(500);
  }
  expect(putBody).not.toContain('ORA-20991');
  expect(putBody).not.toContain(fixture.triggerName);
  const putError = JSON.parse(putBody) as { success?: boolean; mensaje?: string; traceId?: string };
  expect(putError.success).toBe(false);
  expect(typeof putError.traceId === 'string' && putError.traceId.length > 0, 'HTTP 500 response must include traceId for server-side ORA-20991 correlation').toBe(true);
  await expect(builder.locator('[data-uat="feedback-form-builder-error"]')).toContainText('No se pudo actualizar la definición');
  await expect(builder.locator('[data-uat="feedback-form-builder-success"]')).toHaveCount(0);

  const readback = await request.get(`http://127.0.0.1:5043/api/matrices-riesgos/formularios/${fixture.versionId}`, {
    headers: { Authorization: `Bearer ${token}` }
  });
  expect(readback.status()).toBe(200);
  const readbackEnvelope = await readback.json() as { datos?: { verJson?: string; verHash?: string; verEstado?: string; verVigente?: boolean } };
  const readbackBody = readbackEnvelope.datos;
  expect(readbackBody?.verJson).toBe(original.json);
  expect(readbackBody?.verHash).toBe(original.hash);
  expect(readbackBody?.verEstado).toBe(original.state);
  expect(readbackBody?.verVigente).toBe(false);

  const after = await snapshot();
  expect(after).toMatchObject({
    versionId: fixture.versionId,
    json: original.json,
    hash: original.hash,
    state: original.state,
    vigency: original.vigency,
    auditCount: original.auditCount,
    triggerEnabled: true,
    causalFaultCount: initial.causalFaultCount + 1
  });
  const matchedCausalFault = after.causalFaults.find(entry => entry.traceId === putError.traceId);
  expect(matchedCausalFault, `HTTP 500 traceId=${putError.traceId} was not correlated with TX12 Oracle trigger ${fixture.triggerName}`).toMatchObject({
    traceId: putError.traceId,
    method: 'PUT',
    path: `/api/matrices-riesgos/formularios/${fixture.versionId}/definicion-v2`,
    versionId: fixture.versionId,
    oracleCode: 'ORA-20991',
    triggerName: fixture.triggerName,
    triggerMatched: true,
    faultMessageMatched: true
  });

  console.log('TX12_REAL_ANGULAR_INTERACTION=PASS');
  console.log('TX12_REAL_HTTP_ERROR=PASS');
  console.log('TX12_REAL_ORACLE_AUDIT_FAILURE=PASS');
  console.log('TX12_CAUSAL_AUDIT_FAULT_CORRELATED=PASS');
  console.log('TX12_JSON_ROLLBACK=PASS');
  console.log('TX12_HASH_ROLLBACK=PASS');
  console.log('TX12_STATE_ROLLBACK=PASS');
  console.log('TX12_VIGENCY_ROLLBACK=PASS');
  console.log('TX12_AUDIT_DELTA=0');
  console.log('TX12_PARTIAL_COMMIT=0');
  console.log('TX12_ANGULAR_ERROR_VISIBLE=PASS');
  console.log('TX12_FALSE_SUCCESS_MESSAGE=NO');
  console.log('TX12_FRONTEND_NEGATIVE_E2E=PASS');
});
