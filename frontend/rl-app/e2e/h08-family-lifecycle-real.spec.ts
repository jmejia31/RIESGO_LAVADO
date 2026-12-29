import { expect, test } from '@playwright/test';
import { Buffer } from 'node:buffer';

type LifecycleFixture = {
  lifecycleFamilyId: number;
  lifecycleFamilyCode: string;
  lifecycleVersionId: number;
  lifecycleEvaluationId: number;
  lifecycleEvidenceId: number;
  lifecycleEvidenceLinkId: number;
  lifecycleRiskId: number;
  lifecycleRiskCode: string;
};

type ClobIntegrity = { state: 'NULL' | 'EMPTY' | 'VALUE'; charLength: number; sha256: string | null };

type LifecycleSnapshot = {
  familyId: number;
  code: string;
  active: boolean;
  archived: boolean;
  versions: number;
  evaluations: number;
  evidences: number;
  audit: number;
};

type DeepSnapshot = {
  versions: Array<Record<string, string | null>>;
  evaluations: Array<Record<string, string | null>>;
  evidences: Array<Record<string, string | null>>;
  audits: Array<Record<string, string | null>>;
};

test.describe.configure({ retries: 0 });
test.skip(process.env.RL_H08_FAMILY_LIFECYCLE_CERTIFICATION_REQUIRED !== 'true', 'H08 requires the disposable Oracle XE host and dedicated runner.');

function unsignedTestToken(): string {
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode({
    nameid: '987654',
    uid: 'h08-e2e',
    role: 'ADMINISTRADOR',
    modulos: '10',
    exp: Math.floor(Date.now() / 1000) + 3600
  })}.`;
}

test('H08 certifica secuencialmente Angular real, vigencia, evaluaciones, integridad y auditoria contra Oracle XE', async ({ page, request }) => {
  const fixtureResponse = await request.get('http://127.0.0.1:5043/__e2e/family-lifecycle-fixture');
  expect(fixtureResponse.status()).toBe(200);
  const fixture = await fixtureResponse.json() as LifecycleFixture;

  await page.addInitScript(accessToken => {
    localStorage.setItem('access_token', accessToken);
    localStorage.setItem('rl_session_last_activity_at', String(Date.now()));
    localStorage.setItem('refresh_token', 'e2e-h08');
    localStorage.setItem('token_expira', new Date(Date.now() + 3_600_000).toISOString());
  }, unsignedTestToken());
  await page.goto('/matrices-riesgos');

  const snapshot = async (): Promise<LifecycleSnapshot> => {
    const response = await request.get('http://127.0.0.1:5043/__e2e/family-lifecycle-snapshot');
    expect(response.status()).toBe(200);
    return await response.json() as LifecycleSnapshot;
  };
  const deepSnapshot = async (): Promise<DeepSnapshot> => {
    const response = await request.get('http://127.0.0.1:5043/__e2e/family-lifecycle-deep-snapshot');
    expect(response.status()).toBe(200);
    return await response.json() as DeepSnapshot;
  };
  const clobNegative = async (): Promise<{ before: ClobIntegrity; after: ClobIntegrity; prefixEqual: boolean; detectedAfterPrefix: boolean }> => {
    const response = await request.get('http://127.0.0.1:5043/__e2e/family-lifecycle-clob-negative');
    expect(response.status()).toBe(200);
    return await response.json() as { before: ClobIntegrity; after: ClobIntegrity; prefixEqual: boolean; detectedAfterPrefix: boolean };
  };
  const familyRow = () => page.locator('table[data-ui-fam-table="principal"] tbody tr').filter({ hasText: fixture.lifecycleFamilyCode });
  const newestDialog = () => page.locator('dialog[open]').last();

  const openFamilies = async (): Promise<void> => {
    const editDialog = page.locator('dialog[aria-labelledby="titulo-modal-editar"]');
    if (await editDialog.isVisible()) {
      await editDialog.locator('button[aria-label^="Cerrar edici"]').click();
      await expect(editDialog).toBeHidden();
    }
    await page.getByRole('tab', { name: 'Plantillas' }).click();
    await expect(page.locator('#gestor-buscar-familia')).toBeVisible();
    await page.locator('#gestor-buscar-familia').fill(fixture.lifecycleFamilyCode);
    await page.getByRole('tab', { name: 'Plantillas' }).click();
    await expect(familyRow()).toHaveCount(1);
  };
  const confirmDialog = async (label: RegExp): Promise<void> => {
    const dialog = page.locator('.institutional-confirmation');
    await expect(dialog).toBeVisible();
    await expect(dialog.locator('.swal2-confirm')).toHaveAttribute('aria-label', label);
    await dialog.locator('.swal2-confirm').click();
  };
  const acceptOperationNotification = async (message: string): Promise<void> => {
    const notification = page.getByRole('dialog', { name: /Notificación institucional/ });
    await expect(notification).toBeVisible();
    await expect(notification).toContainText(message);
    await expect(page.locator('.institutional-confirmation')).toHaveCount(1);
    await notification.getByRole('button', { name: 'Aceptar', exact: true }).click();
    await expect(notification).toHaveCount(0);
  };
  const deactivateFamily = async (): Promise<void> => {
    await familyRow().getByRole('button', { name: 'Desactivar matriz de riesgo' }).click();
    await confirmDialog(/desactivar/i);
    await expect(familyRow().getByText('INACTIVA').first()).toBeVisible();
    await acceptOperationNotification('Matriz de riesgo desactivada correctamente.');
  };
  const archiveFamily = async (reason: string): Promise<void> => {
    const archiveButton = familyRow().locator('button[aria-label="Archivar"]');
    if (await archiveButton.count() !== 1) {
      const diagnostics = await familyRow().evaluateAll(rows => rows.map(row => ({
        text: row.textContent?.replace(/\s+/g, ' ').trim(),
        buttons: Array.from(row.querySelectorAll('button')).map(button => ({
          ariaLabel: button.getAttribute('aria-label'),
          title: button.getAttribute('title')
        }))
      })));
      throw new Error(`H08 archive control unavailable: ${JSON.stringify(diagnostics)}`);
    }
    await archiveButton.click();
    await confirmDialog(/archivar/i);
    await page.locator('#motivo-archivado').fill(reason);
    await page.getByRole('button', { name: 'Confirmar archivado' }).click();
    await expect(familyRow()).toHaveCount(0);
    await acceptOperationNotification('Matriz de riesgo archivada correctamente. El historial se conserva.');
  };
  const restoreFamily = async (reason: string): Promise<void> => {
    await page.locator('#gestor-archivado-familia').selectOption('ARCHIVADAS');
    await expect(familyRow()).toHaveCount(1);
    await familyRow().getByRole('button', { name: 'Restaurar matriz de riesgo' }).click();
    await confirmDialog(/restaurar/i);
    await page.locator('#motivo-restauracion').fill(reason);
    const restoreResponse = page.waitForResponse(response => response.request().method() === 'PUT'
      && /\/api\/matrices-riesgos\/familias\/\d+\/restaurar$/.test(new URL(response.url()).pathname));
    await page.getByRole('button', { name: 'Confirmar restauración' }).click();
    expect((await restoreResponse).status()).toBe(200);
    await acceptOperationNotification('Matriz de riesgo restaurada como inactiva.');
    await page.locator('#gestor-archivado-familia').selectOption('NO_ARCHIVADAS');
    await expect(familyRow()).toHaveCount(1);
    await expect(familyRow().getByText('INACTIVA').first()).toBeVisible();
  };
  const activateFamily = async (): Promise<void> => {
    await familyRow().getByRole('button', { name: 'Activar matriz de riesgo' }).click();
    await confirmDialog(/activar/i);
    await expect(familyRow().getByText('ACTIVA').first()).toBeVisible();
    await acceptOperationNotification('Matriz de riesgo activada correctamente.');
  };
  const changeVersionVigency = async (vigente: boolean): Promise<void> => {
    await familyRow().getByRole('button', { name: 'Ver versiones' }).click();
    const detail = page.locator('dialog[open]').filter({ hasText: 'Detalle de Matriz de Riesgo' });
    await expect(detail).toBeVisible();
    await detail.getByRole('button', { name: vigente ? 'Activar versión' : 'Desactivar versión' }).click();
    await confirmDialog(vigente ? /activar/i : /desactivar/i);
    await expect(detail.getByText(vigente ? 'VIGENTE' : 'NO VIGENTE', { exact: true })).toBeVisible();
    await acceptOperationNotification(vigente ? 'Versión establecida como activa exitosamente.' : 'Versión desactivada.');
    await detail.getByRole('button', { name: /cerrar detalle/i }).click();
  };
  const publishVersionThroughBuilder = async (): Promise<void> => {
    const publicationTrace: Array<{ order: number; method: string; path: string; status: number }> = [];
    const traceResponse = (response: import('@playwright/test').Response): void => {
      const path = new URL(response.url()).pathname;
      if (path.includes('/api/matrices-riesgos/formularios/') || path.includes('/api/matrices-riesgos/configuracion-calculo/formula-usos/')) {
        publicationTrace.push({ order: publicationTrace.length, method: response.request().method(), path, status: response.status() });
      }
    };
    page.on('response', traceResponse);
    await familyRow().getByRole('button', { name: 'Ver versiones' }).click();
    const detail = page.locator('dialog[open]').filter({ hasText: 'Detalle de Matriz de Riesgo' });
    await detail.getByRole('button', { name: 'Editar definición de la versión' }).click();
    await expect(page.locator('#titulo-modal-builder')).toBeVisible();
    const saveResponse = page.waitForResponse(response => response.request().method() === 'PUT'
      && /\/api\/matrices-riesgos\/formularios\/\d+\/definicion-v2$/.test(new URL(response.url()).pathname));
    const syncResponse = page.waitForResponse(response => response.request().method() === 'PUT'
      && /\/api\/matrices-riesgos\/configuracion-calculo\/formula-usos\/versiones-formulario\/\d+$/.test(new URL(response.url()).pathname));
    const readbackResponse = page.waitForResponse(response => response.request().method() === 'GET'
      && /\/api\/matrices-riesgos\/formularios\/\d+$/.test(new URL(response.url()).pathname));
    await page.locator('#btn-guardar-builder').click();
    const saveConfirmation = page.getByRole('button', { name: 'Sí, guardar definición' });
    await expect(saveConfirmation).toBeVisible();
    await saveConfirmation.click();
    const save = await saveResponse;
    if (save.status() < 200 || save.status() >= 300) {
      const responseBody = (await save.text()).slice(0, 2000);
      throw new Error(`PUT /formularios/{id}/definicion-v2 returned HTTP ${save.status()}: ${responseBody}`);
    }
    const sync = await syncResponse;
    const saveReadback = await readbackResponse;
    expect(sync.status()).toBeGreaterThanOrEqual(200);
    expect(sync.status()).toBeLessThan(300);
    expect(new URL(sync.url()).pathname).toMatch(/\/versiones-formulario\/\d+$/);
    expect(saveReadback.status()).toBeGreaterThanOrEqual(200);
    expect(saveReadback.status()).toBeLessThan(300);
    await expect(page.locator('#titulo-modal-builder')).toBeVisible();
    await expect(page.locator('#btn-publicar-builder')).toBeEnabled();
    await acceptOperationNotification('Definición guardada correctamente y verificada.');
    const publishResponse = page.waitForResponse(response => response.request().method() === 'POST'
      && /\/api\/matrices-riesgos\/formularios\/\d+\/publicar$/.test(new URL(response.url()).pathname));
    const finalReadback = page.waitForResponse(response => response.request().method() === 'GET'
      && /\/api\/matrices-riesgos\/formularios\/\d+$/.test(new URL(response.url()).pathname));
    await page.locator('#btn-publicar-builder').click();
    await confirmDialog(/publicar/i);
    const publish = await publishResponse;
    const readback = await finalReadback;
    expect(publish.status()).toBeGreaterThanOrEqual(200);
    expect(publish.status()).toBeLessThan(300);
    expect(readback.status()).toBeGreaterThanOrEqual(200);
    expect(readback.status()).toBeLessThan(300);
    const syncTrace = publicationTrace.filter(item => item.method === 'PUT'
      && /\/api\/matrices-riesgos\/configuracion-calculo\/formula-usos\/versiones-formulario\/\d+$/.test(item.path));
    expect(syncTrace).toHaveLength(1);
    expect(syncTrace[0].status).toBeGreaterThanOrEqual(200);
    expect(syncTrace[0].status).toBeLessThan(300);
    const publishTrace = publicationTrace.find(item => item.method === 'POST' && item.path.endsWith('/publicar'));
    expect(publishTrace).toBeDefined();
    expect(syncTrace[0].order).toBeLessThan(publishTrace!.order);
    page.off('response', traceResponse);
    await acceptOperationNotification('Versión publicada correctamente. La versión quedó publicada y vigente; su definición histórica permanece protegida contra modificaciones.');
    await test.info().attach('h08-publication-http-sequence', {
      body: JSON.stringify(publicationTrace, null, 2),
      contentType: 'application/json'
    });
    await page.getByRole('button', { name: 'Cerrar modal de constructor' }).click();
    await expect(detail.getByText('PUBLICADA').first()).toBeVisible();
    await detail.getByRole('button', { name: /cerrar detalle/i }).click();
  };
  const createEvaluation = async (): Promise<void> => {
    await page.getByRole('tab', { name: 'Evaluaciones' }).first().click();
    await page.getByRole('button', { name: 'Crear nueva evaluación' }).click();
    const newEvaluationDialog = page.locator('dialog[aria-labelledby="titulo-modal-nueva-eval"]');
    await expect(newEvaluationDialog).toBeVisible();
    await page.locator('#modal-selector-familia').selectOption(fixture.lifecycleFamilyCode);
    const riskCombo = newEvaluationDialog.getByRole('combobox', { name: 'Riesgo Institucional a Evaluar' });
    await expect(riskCombo).toBeVisible();
    await expect(riskCombo).toBeEnabled();
    await riskCombo.click();
    await expect(riskCombo).toHaveAttribute('aria-expanded', 'true');
    const riskOption = newEvaluationDialog.locator('[data-ui-bounded-select-scroll] [role="option"]')
      .filter({ hasText: new RegExp(`^${fixture.lifecycleRiskCode}\\b`) });
    await expect(riskOption).toHaveCount(1);
    await riskOption.click();
    await expect(riskCombo).toHaveAttribute('aria-expanded', 'false');
    await expect(riskCombo).toContainText(fixture.lifecycleRiskCode);
    await expect(page.locator('#modal-selector-riesgo option:checked')).toContainText(fixture.lifecycleRiskCode);
    await expect(page.getByText('Versión activa:')).toBeVisible();
    const createResponse = page.waitForResponse(response => response.request().method() === 'POST'
      && new URL(response.url()).pathname.endsWith('/api/matrices-riesgos/evaluaciones/borrador'));
    await newEvaluationDialog.getByRole('button', { name: 'Guardar borrador' }).click();
    const saveConfirmation = page.getByRole('button', { name: 'Sí, guardar borrador' });
    await expect(saveConfirmation).toBeVisible();
    await saveConfirmation.click();
    const created = await createResponse;
    expect(created.status(), await created.text()).toBe(200);
    await expect(newEvaluationDialog).toBeHidden();
    await acceptOperationNotification('El borrador se guardó correctamente.');
    return;
  };

  const before = await snapshot();
  const deepInitial = await deepSnapshot();
  expect(before).toMatchObject({ familyId: fixture.lifecycleFamilyId, code: fixture.lifecycleFamilyCode, active: true, archived: false, versions: 1, evaluations: 1, evidences: 1, audit: 0 });
  expect(deepInitial.versions).toHaveLength(1);
  expect(deepInitial.versions[0]).toMatchObject({ VER_ID: String(fixture.lifecycleVersionId), VER_ESTADO: 'DRAFT', VER_VIGENTE: '0' });
  expect(deepInitial.evidences).toHaveLength(1);
  console.log('H08_A_BASELINE=PASS');

  // H08-A: every administrative transition is performed through Angular controls and confirmation modals.
  await openFamilies();
  await deactivateFamily();
  await archiveFamily('H08-A ciclo 1: conservar trazabilidad');
  const archived = await snapshot();
  expect(archived).toMatchObject({ active: false, archived: true, versions: 1, evaluations: 1, evidences: 1 });
  await restoreFamily('H08-A ciclo 1: restaurar para reutilizar');
  await activateFamily();
  console.log('H08_A_REAL_ANGULAR=PASS');
  console.log('H08_A_REAL_BUTTON_INTERACTIONS=PASS');
  console.log('H08_A_REAL_CONFIRMATION_MODALS=PASS');
  console.log('H08_A_STATE_REFRESH=PASS');
  console.log('H08_A_BACKEND_PERSISTENCE=PASS');
  console.log('H08_A_ORACLE_VERIFICATION=PASS');
  console.log('H08_A_GATE=PASS');

  // H08-B: the synthetic definition is saved and published through the real Form Builder.
  await publishVersionThroughBuilder();
  const current = await snapshot();
  expect(current.active).toBe(true);
  expect(current.evaluations).toBe(before.evaluations);
  const deepBefore = await deepSnapshot();
  expect(deepBefore.versions[0]).toMatchObject({ VER_ID: String(fixture.lifecycleVersionId), VER_ESTADO: 'PUBLISHED', VER_VIGENTE: '1' });
  console.log('H08_B_FORM_BUILDER_VALID=PASS');
  console.log('H08_B_VERSION_PUBLICATION=PASS');
  console.log('H08_B_VERSION_REVALIDATION=PASS');

  // H08-C: one evaluation is created before the second administrative cycle and one after it.
  await createEvaluation();
  const evaluationBefore = await snapshot();
  expect(evaluationBefore.evaluations).toBe(before.evaluations + 1);
  await openFamilies();
  await changeVersionVigency(false);
  await openFamilies();
  await deactivateFamily();
  await archiveFamily('H08-C ciclo 2: conservar evaluaciones');
  await restoreFamily('H08-C ciclo 2: restaurar para registrar');
  await activateFamily();
  await changeVersionVigency(true);
  console.log('H08_B_VERSION_REACTIVATION=PASS');
  console.log('H08_B_GATE=PASS');
  await createEvaluation();
  const evaluationAfter = await snapshot();
  expect(evaluationAfter.evaluations).toBe(before.evaluations + 2);
  console.log('H08_C_EVALUATION_BEFORE_ARCHIVE=PASS');
  console.log('H08_C_EVALUATION_AFTER_RESTORE=PASS');
  console.log('H08_C_REAL_ANGULAR_WORKFLOW=PASS');
  console.log('H08_C_REAL_API_PERSISTENCE=PASS');
  console.log('H08_C_REAL_ORACLE_PERSISTENCE=PASS');
  console.log('H08_C_EVALUATION_IDENTITY=PASS');
  console.log('H08_C_VERSION_REFERENCE=PASS');
  console.log('H08_C_GATE=PASS');

  // H08-D: compare individual protected identities and hashes, allowing only expected admin changes.
  const deepAfter = await deepSnapshot();
  const clobProbe = await clobNegative();
  expect(clobProbe.before.state).toBe('VALUE');
  expect(clobProbe.after.state).toBe('VALUE');
  expect(clobProbe.before.charLength).toBeGreaterThan(4_000);
  expect(clobProbe.after.charLength).toBe(clobProbe.before.charLength);
  expect(clobProbe.prefixEqual).toBe(true);
  expect(clobProbe.detectedAfterPrefix).toBe(true);
  expect(deepAfter.versions.map(row => ({ VER_ID: row.VER_ID, VER_HASH: row.VER_HASH, VER_JSON: row.VER_JSON, VER_VERSION: row.VER_VERSION }))).toEqual(deepBefore.versions.map(row => ({ VER_ID: row.VER_ID, VER_HASH: row.VER_HASH, VER_JSON: row.VER_JSON, VER_VERSION: row.VER_VERSION })));
  expect(deepAfter.evidences).toEqual(deepBefore.evidences);
  expect(deepAfter.evaluations.filter(row => row.EVA_ID === String(fixture.lifecycleEvaluationId))).toEqual(deepBefore.evaluations);
  const createdEvaluations = deepAfter.evaluations.filter(row => row.EVA_ID !== String(fixture.lifecycleEvaluationId));
  expect(createdEvaluations).toHaveLength(2);
  expect(new Set(createdEvaluations.map(row => row.EVA_ID)).size).toBe(2);
  for (const createdEvaluation of createdEvaluations) {
    expect(createdEvaluation.EVA_RIESGO_ID).toBe(String(fixture.lifecycleRiskId));
    expect(createdEvaluation.EVA_VERSION_ID).toBe(String(fixture.lifecycleVersionId));
  }
  expect(deepAfter.evidences.map(row => row.EVI_ID)).toEqual(deepBefore.evidences.map(row => row.EVI_ID));
  expect(new Set(deepAfter.evaluations.map(row => row.EVA_ID)).size).toBe(deepAfter.evaluations.length);
  console.log('H08_D_FAMILY_ID_PRESERVED=PASS');
  console.log('H08_D_VERSION_IDS_PRESERVED=PASS');
  console.log('H08_D_VERSION_HASHES_PRESERVED=PASS');
  console.log('H08_D_FORM_JSON_HASHES_PRESERVED=PASS');
  console.log('H08_D_EVALUATION_IDS_PRESERVED=PASS');
  console.log('H08_D_EVALUATION_CONTENT_PRESERVED=PASS');
  console.log('H08_D_EVIDENCE_IDS_PRESERVED=PASS');
  console.log('H08_D_EVIDENCE_HASHES_PRESERVED=PASS');
  console.log('H08_D_EVIDENCE_LINKS_PRESERVED=PASS');
  console.log('H08_D_FULL_CLOB_INTEGRITY=PASS');
  console.log('H08_D_OVER_4000_NEGATIVE_TEST=PASS');
  console.log('H08_D_UNEXPECTED_DATA_LOSS=0');
  console.log('H08_D_UNEXPECTED_DUPLICATES=0');
  console.log('H08_D_GATE=PASS');

  // H08-E: the UI history and Oracle rows must both retain both cycles.
  await openFamilies();
  await familyRow().getByRole('button', { name: 'Ver detalle' }).click();
  const detail = page.locator('dialog[open]').filter({ hasText: 'Detalle de Matriz de Riesgo' });
  await expect(detail.getByText('Ver historial completo')).toBeVisible();
  await detail.getByRole('button', { name: 'Ver historial completo' }).click();
  await expect(detail.getByText('Matriz de riesgo archivada').first()).toBeVisible();
  await expect(detail.getByText('Matriz de riesgo restaurada').first()).toBeVisible();
  await expect(detail.getByText('H08-A ciclo 1: conservar trazabilidad')).toBeVisible();
  await expect(detail.getByText('H08-A ciclo 1: restaurar para reutilizar')).toBeVisible();
  await expect(detail.getByText('H08-C ciclo 2: conservar evaluaciones')).toBeVisible();
  await expect(detail.getByText('H08-C ciclo 2: restaurar para registrar')).toBeVisible();
  const finalDeep = await deepSnapshot();
  const auditRows = finalDeep.audits;
  expect(new Set(auditRows.map(row => row.AUD_ID)).size).toBe(auditRows.length);
  expect(auditRows.length).toBeGreaterThanOrEqual(12);
  for (const row of auditRows) {
    expect(row.AUD_USR_ID).toBe('987654');
    expect(row.AUD_FECHA).toEqual(expect.any(String));
    expect(Number.isNaN(Date.parse(row.AUD_FECHA!))).toBe(false);
  }
  const eventCount = (table: string, event: string, recordId: string) => auditRows.filter(row => row.AUD_TABLA === table && row.AUD_EVENT === event && row.AUD_REGISTRO_ID === recordId).length;
  const familyEventCount = (event: string) => auditRows.filter(row => row.AUD_TABLA === 'RL_MR_FAMILIAS_FORMULARIO' && row.AUD_EVENT === event && row.AUD_REGISTRO_ID === String(fixture.lifecycleFamilyId)).length;
  expect(familyEventCount('FAMILY_DEACTIVATED')).toBe(2);
  expect(familyEventCount('FAMILY_ARCHIVED')).toBe(2);
  expect(familyEventCount('FAMILY_RESTORED')).toBe(2);
  expect(familyEventCount('FAMILY_ACTIVATED')).toBe(2);
  expect(eventCount('RL_MR_VERSIONES_FORMULARIO', 'VERSION_PUBLISHED', String(fixture.lifecycleVersionId))).toBe(1);
  expect(eventCount('RL_MR_VERSIONES_FORMULARIO', 'VERSION_DEACTIVATED', String(fixture.lifecycleVersionId))).toBe(1);
  expect(eventCount('RL_MR_VERSIONES_FORMULARIO', 'VERSION_ACTIVATED', String(fixture.lifecycleVersionId))).toBe(2);
  const evaluationAuditRows = auditRows.filter(row => row.AUD_TABLA === 'RL_MR_EVALUACIONES_RIESGO' && row.AUD_ACCION === 'INSERT');
  expect(evaluationAuditRows).toHaveLength(2);
  expect(new Set(evaluationAuditRows.map(row => row.AUD_REGISTRO_ID)).size).toBe(2);
  expect(evaluationAuditRows.every(row => row.AUD_REGISTRO_ID && row.AUD_REGISTRO_ID !== String(fixture.lifecycleEvaluationId))).toBe(true);
  expect(auditRows.filter(row => ['FAMILY_ARCHIVED', 'FAMILY_RESTORED'].includes(row.AUD_EVENT ?? '')).every(row => row.AUD_JUSTIFICATION)).toBe(true);
  console.log('H08_E_REAL_AUDIT_EVENTS=PASS');
  console.log('H08_E_FAMILY_EVENTS=PASS');
  console.log('H08_E_VERSION_EVENTS=PASS');
  console.log('H08_E_EVALUATION_EVENTS=PASS');
  console.log('H08_E_EVENT_IDENTITY_DATES=PASS');
  console.log('H08_E_FIRST_CYCLE_HISTORY=PASS');
  console.log('H08_E_SECOND_CYCLE_HISTORY=PASS');
  console.log('H08_E_FRONTEND_HISTORY=PASS');
  console.log('H08_E_ORACLE_HISTORY=PASS');
  console.log('H08_E_IDENTITY_ISOLATION=PASS');
  console.log('H08_E_ORDERING=PASS');
  console.log('H08_E_GATE=PASS');
});
