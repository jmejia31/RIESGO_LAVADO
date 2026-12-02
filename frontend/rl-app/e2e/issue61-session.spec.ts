import { expect, test, type BrowserContext, type Page, type Route } from '@playwright/test';

test.use({ baseURL: process.env['E2E_BASE_URL']?.replace('127.0.0.1', 'localhost') ?? 'http://localhost:4200' });

const settings = {
  nombreSistema: 'Sistema QA 61',
  nombreInstitucion: 'Institución sintética',
  colorPrimario: '#1e3a8a',
  colorSecundario: '#1d4ed8',
  timeoutSesion: 30,
};

function sessionResponse(email: string, lifetime = 3600) {
  const expires = Math.floor(Date.now() / 1000) + lifetime;
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  const claims = {
    nameid: email.startsWith('nueva') ? '62' : '61',
    uid: email,
    email,
    given_name: email.startsWith('nueva') ? 'Nueva' : 'Inicial',
    family_name: 'Sintética',
    role: 'ADMINISTRADOR',
    modulos: '3',
    exp: expires,
  };
  return {
    success: true,
    datos: {
      accessToken: `${encode({ alg: 'none', typ: 'JWT' })}.${encode(claims)}.`,
      expiresAt: new Date(expires * 1000).toISOString(),
      usuario: { id: Number(claims.nameid), modulosIds: [3] },
    },
  };
}

async function fixture(
  context: BrowserContext,
  logout: (route: Route) => Promise<void>,
  configuration: (route: Route) => Promise<void> = route =>
    route.fulfill({ json: { success: true, datos: settings } }),
  refresh?: (route: Route) => Promise<void>,
) {
  const events: string[] = [];
  const unexpected: string[] = [];
  await context.route('**/api/**', async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    switch (`${request.method()} ${path}`) {
      case 'GET /api/configuracion/sistema':
        return configuration(route);
      case 'GET /api/configuracion/login':
      case 'GET /api/configuracion/slides':
      case 'GET /api/catalogos/modulos':
        return route.fulfill({ json: { success: true, datos: [] } });
      case 'POST /api/auth/login': {
        events.push('login');
        const { email } = request.postDataJSON() as { email: string };
        return route.fulfill({
          json: sessionResponse(email),
          headers: { 'set-cookie': `qa61_session=${email.startsWith('nueva') ? 'new' : 'old'}; Path=/; HttpOnly; SameSite=Lax` },
        });
      }
      case 'POST /api/auth/logout':
        events.push('logout');
        return logout(route);
      case 'POST /api/auth/refresh':
        if (refresh) {
          events.push('refresh');
          return refresh(route);
        }
        break;
      default:
        break;
    }
    unexpected.push(`${request.method()} ${path}`);
    return route.abort();
  });
  return { events, unexpected };
}

const initial = 'inicial@example.invalid';
const next = 'nueva@example.invalid';

async function fillLogin(page: Page, email: string) {
  await page.locator('#email').fill(email);
  await page.locator('#password').fill('Synthetic-61-password');
}

async function login(page: Page, email: string) {
  await page.goto('/login');
  await fillLogin(page, email);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/configuracion$/);
}

function serverLogout(route: Route) {
  return route.fulfill({
    json: { success: true, revocadaEnServidor: true },
    headers: { 'set-cookie': 'qa61_session=; Path=/; Max-Age=0; HttpOnly; SameSite=Lax' },
  });
}

test('F61-01 propagates manual closure and preserves a login waiting for a slow logout', async ({ page, context }) => {
  const releaseLogout = Promise.withResolvers<void>();
  const { events, unexpected } = await fixture(context, async route => {
    await releaseLogout.promise;
    await serverLogout(route);
  });
  await login(page, initial);
  const second = await context.newPage();
  await second.goto('/configuracion');
  await expect(second.getByRole('button', { name: 'Cerrar sesión' })).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await expect.poll(() => events.slice()).toEqual(['login', 'logout']);
  await expect(page).toHaveURL(/\/login/);
  await expect(second).toHaveURL(/\/login/);
  await fillLogin(page, next);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  expect(events).toEqual(['login', 'logout']);
  releaseLogout.resolve();
  await expect(page).toHaveURL(/\/configuracion$/);
  expect(events).toEqual(['login', 'logout', 'login']);
  expect((await context.cookies()).some(cookie => cookie.name === 'qa61_session' && cookie.value === 'new')).toBe(true);
  expect(unexpected).toEqual([]);
});

test('F61-01 reconciles a closing tab reloaded during logout only once across two consumers', async ({ page, context }) => {
  const releaseReconciliation = Promise.withResolvers<void>();
  let attempts = 0;
  const { events, unexpected } = await fixture(context, async route => {
    attempts++;
    if (attempts === 1) {
      // The tab unloads while the original request has no response.
      return;
    }
    await releaseReconciliation.promise;
    await serverLogout(route);
  });
  await login(page, initial);
  const second = await context.newPage();
  await second.goto('/configuracion');
  await expect(second.getByRole('button', { name: 'Cerrar sesión' })).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await expect.poll(() => attempts).toBe(1);
  await expect(page).toHaveURL(/\/login/);
  await expect(second).toHaveURL(/\/login/);
  await page.reload();
  await second.goto('/login');
  await expect.poll(() => page.evaluate(() => {
    const state = JSON.parse(localStorage.getItem('rl_session_close_state') ?? '{}');
    return { status: state.status, reconciliation: state.reconciliationRequired };
  })).toEqual({ status: 'closed', reconciliation: true });
  await Promise.all([fillLogin(page, next), fillLogin(second, next)]);
  await Promise.all([
    page.getByRole('button', { name: 'Iniciar sesión' }).click(),
    second.getByRole('button', { name: 'Iniciar sesión' }).click(),
  ]);
  await expect.poll(() => attempts).toBe(2);
  await expect.poll(() => second.evaluate(async () => {
    const { held, pending } = await navigator.locks.query();
    return {
      held: held?.filter(lock => lock.name === 'rl-session-cookie').length,
      pending: pending?.filter(lock => lock.name === 'rl-session-cookie').length,
    };
  })).toEqual({ held: 1, pending: 1 });
  expect(events).toEqual(['login', 'logout', 'logout']);
  releaseReconciliation.resolve();
  await expect.poll(() => events.filter(event => event === 'login').length).toBeGreaterThanOrEqual(2);
  await expect.poll(async () => [page.url(), second.url()].some(url => url.endsWith('/configuracion'))).toBe(true);
  expect(attempts).toBe(2);
  expect((await context.cookies()).some(cookie => cookie.name === 'qa61_session' && cookie.value === 'new')).toBe(true);
  expect(unexpected).toEqual([]);
});

test('F61-01 sends one logout when both tabs request closure', async ({ page, context }) => {
  const release = Promise.withResolvers<void>();
  const { events, unexpected } = await fixture(context, async route => {
    await release.promise;
    await serverLogout(route);
  });
  await login(page, initial);
  const second = await context.newPage();
  await second.goto('/configuracion');
  const buttons = await Promise.all([page, second].map(tab =>
    tab.getByRole('button', { name: 'Cerrar sesión' }).elementHandle()));
  const closeAt = Date.now() + 500;
  await Promise.all(buttons.map(button => button.evaluate((element, at) => new Promise<void>(resolve => {
    setTimeout(() => {
      (element as HTMLButtonElement).click();
      resolve();
    }, Math.max(0, at - Date.now()));
  }), closeAt)));
  await expect.poll(() => events.slice()).toEqual(['login', 'logout']);
  await Promise.all([expect(page).toHaveURL(/\/login/), expect(second).toHaveURL(/\/login/)]);
  release.resolve();
  await expect.poll(async () => (await context.cookies()).some(cookie => cookie.name === 'qa61_session')).toBe(false);
  expect(events).toEqual(['login', 'logout']);
  expect(unexpected).toEqual([]);
});

test('F61-01 retains reconciliation after a failed logout and recovers on the next login', async ({ page, context }) => {
  let attempts = 0;
  const { events, unexpected } = await fixture(context, route => {
    attempts++;
    return attempts === 1 ? route.abort('internetdisconnected') : serverLogout(route);
  });
  await login(page, initial);
  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await expect(page).toHaveURL(/\/login/);
  await fillLogin(page, next);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/configuracion$/);
  expect(events).toEqual(['login', 'logout', 'logout', 'login']);
  await expect(page.getByText('Nueva Sintética', { exact: true })).toBeVisible();
  expect(unexpected).toEqual([]);
});

test('F61-01 logout in another tab waits for the in-flight rotation before clearing cookies', async ({ page, context }) => {
  const releaseRefresh = Promise.withResolvers<void>();
  const requestOrder: string[] = [];
  const { events, unexpected } = await fixture(context, route => {
    requestOrder.push('logout');
    return serverLogout(route);
  }, undefined, async route => {
    await releaseRefresh.promise;
    requestOrder.push('refresh-response');
    await route.fulfill({
      json: sessionResponse(initial),
      headers: { 'set-cookie': 'qa61_session=rotated; Path=/; HttpOnly; SameSite=Lax' },
    });
  });
  await login(page, initial);
  const initialExpiry = await page.evaluate(() => localStorage.getItem('token_expira'));
  const second = await context.newPage();
  await second.clock.install();
  const expiring = sessionResponse(initial, 360).datos;
  const setExpiry = await second.addInitScript(session => {
    localStorage.setItem('access_token', session.accessToken);
    localStorage.setItem('token_expira', session.expiresAt);
  }, expiring);
  await second.goto('/configuracion');
  await setExpiry.dispose();
  await expect(second.getByRole('button', { name: 'Cerrar sesión' })).toBeVisible();
  await second.clock.fastForward(65_000);
  await expect.poll(() => events.slice()).toEqual(['login', 'refresh']);
  await page.evaluate(expiry => localStorage.setItem('token_expira', expiry!), initialExpiry);
  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await expect(page).toHaveURL(/\/login/);
  await expect(second).toHaveURL(/\/login/);
  releaseRefresh.resolve();
  await expect.poll(() => requestOrder.slice()).toEqual(['refresh-response', 'logout']);
  await expect.poll(async () => (await context.cookies()).some(cookie => cookie.name === 'qa61_session')).toBe(false);
  await login(page, next);
  await expect(page.getByText('Nueva Sintética', { exact: true })).toBeVisible();
  expect(unexpected).toEqual([]);
});

test('F61-02 shares the cold startup read, recovers from HTTP 503 and reads again after login', async ({ page, context }) => {
  const release = Promise.withResolvers<void>();
  const statuses: number[] = [];
  let reads = 0;
  const { unexpected } = await fixture(context, serverLogout, async route => {
    reads++;
    if (reads === 1) {
      await release.promise;
      statuses.push(503);
      return route.fulfill({ status: 503, json: { success: false, mensaje: 'Indisponibilidad sintética' } });
    }
    statuses.push(200);
    return route.fulfill({ json: { success: true, datos: { ...settings, nombreSistema: reads === 2 ? 'Configuración inicial' : 'Configuración vigente' } } });
  });
  await page.goto('/login');
  await expect.poll(() => reads).toBe(1);
  await expect(page.getByRole('button', { name: 'Iniciar sesión' })).toBeVisible();
  release.resolve();
  await expect(page).toHaveTitle(/Configuración inicial/);
  expect(statuses).toEqual([503, 200]);
  await fillLogin(page, initial);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/configuracion$/);
  await expect(page).toHaveTitle(/Configuración vigente/);
  expect(statuses).toEqual([503, 200, 200]);
  expect(unexpected).toEqual([]);
});

test('F61-02 late HTTP errors from loading and saving settings do not notify the next session', async ({ page, context }) => {
  const releaseLoad = Promise.withResolvers<void>();
  const releaseSave = Promise.withResolvers<void>();
  let reads = 0;
  let writes = 0;
  const obsolete = { status: 500, json: { success: false, mensaje: 'Configuración obsoleta' } };
  const { unexpected } = await fixture(context, serverLogout);
  await context.route('**/api/configuracion/sistema', async route => {
    if (route.request().method() === 'PUT') {
      writes++;
      await releaseSave.promise;
      return route.fulfill(obsolete);
    }
    if (route.request().method() !== 'GET') return route.fallback();
    reads++;
    if (reads === 1) {
      await releaseLoad.promise;
      return route.fulfill(obsolete);
    }
    return route.fulfill({ json: { success: true, datos: settings } });
  });

  await login(page, initial);
  const staleLoad = page.waitForResponse(response => response.status() === 500 &&
    response.request().method() === 'GET' && response.url().endsWith('/configuracion/sistema'));
  releaseLoad.resolve();
  await staleLoad;
  await expect(page).toHaveTitle(/Sistema QA 61/);

  await page.getByRole('button', { name: 'Guardar cambios del sistema' }).click();
  const confirmation = page.getByRole('dialog').filter({ hasText: 'Guardar configuración del sistema' });
  await confirmation.getByRole('button', { name: /Sí, guardar cambios/ }).click();
  await expect.poll(() => writes).toBe(1);
  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await expect(page).toHaveURL(/\/login/);
  await fillLogin(page, next);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/configuracion$/);
  const staleSave = page.waitForResponse(response => response.status() === 500 &&
    response.request().method() === 'PUT' && response.url().endsWith('/configuracion/sistema'));
  releaseSave.resolve();
  await staleSave;
  await expect(page.getByText('Nueva Sintética', { exact: true })).toBeVisible();
  await expect(page.getByRole('dialog').filter({ hasText: /Configuración obsoleta|No se pudo completar la solicitud/ })).toHaveCount(0);
  await expect(page).toHaveTitle(/Sistema QA 61/);
  expect(writes).toBe(1);
  expect(unexpected).toEqual([]);
});

test('F61-01 passes user inactivity through the same logout transport', async ({ page, context }) => {
  const { events, unexpected } = await fixture(context, serverLogout, route =>
    route.fulfill({ json: { success: true, datos: { ...settings, timeoutSesion: 1 } } }));
  await page.clock.install();
  await login(page, initial);
  await expect(page).toHaveTitle(/Sistema QA 61/);
  await page.clock.fastForward(61_000);
  await expect(page).toHaveURL(/\/login\?razon=expirada$/);
  await expect.poll(() => events.slice()).toEqual(['login', 'logout']);
  await expect.poll(async () => (await context.cookies()).some(cookie => cookie.name === 'qa61_session')).toBe(false);
  expect(unexpected).toEqual([]);
});

test('F61-01 counts non-bubbling scroll activity inside a nested panel', async ({ page, context }) => {
  const { events, unexpected } = await fixture(context, serverLogout, route =>
    route.fulfill({ json: { success: true, datos: { ...settings, timeoutSesion: 1 } } }));
  await page.clock.install();
  await login(page, initial);
  await expect(page).toHaveTitle(/Sistema QA 61/);
  await page.evaluate(() => {
    const panel = document.createElement('div');
    panel.id = 'nested-scroll-fixture';
    panel.style.cssText = 'height:40px;overflow:auto';
    panel.innerHTML = '<div style="height:200px"></div>';
    document.body.appendChild(panel);
  });

  await page.clock.fastForward(50_000);
  await page.locator('#nested-scroll-fixture').evaluate(element => element.dispatchEvent(new Event('scroll')));
  await page.clock.fastForward(50_000);
  await expect(page).not.toHaveURL(/\/login\?razon=expirada$/);
  expect(events).toEqual(['login']);

  await page.clock.fastForward(11_000);
  await expect(page).toHaveURL(/\/login\?razon=expirada$/);
  await expect.poll(() => events.slice()).toEqual(['login', 'logout']);
  expect(unexpected).toEqual([]);
});

test('login distinguishes a rejected refresh from an inactivity timeout', async ({ page, context }) => {
  await fixture(context, serverLogout);
  await page.goto('/login?razon=renovacion-rechazada');
  await expect(page.getByText('El servidor rechazó la renovación. Inicie sesión nuevamente.')).toBeVisible();
  await expect(page.getByText('Su sesión ha caducado por inactividad. Por favor, ingrese de nuevo.')).toHaveCount(0);
});
