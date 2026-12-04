import { test, expect } from '@playwright/test';

const shell = process.env.VIRTUALTEXT_CMS === '12' ? '/EPiServer' : '/Optimizely';
const moduleRoot = shell + '/DavidHome.Optimizely.VirtualText';
const editorPath = moduleRoot + '/Default/Index';
const importPath = moduleRoot + '/Default/Import';
const robotsPath = moduleRoot + '.Extensions.RobotsTxt/RobotsAdmin/Index';
const siteId = process.env.VIRTUALTEXT_CMS === '12' ? 'd430e857800143f3b4ac02cc40316c2e' : 'AlloyBrowser';

async function openModule(page, link, username = 'editor') {
  await page.goto(editorPath);
  const login = page.locator('form').filter({ has: page.locator('input[type=password]') });
  await login.locator('input[name=UserName i]').fill(username);
  await login.locator('input[type=password]').fill(process.env.BrowserTests__Password);
  await login.locator('button[type=submit],input[type=submit]').click();
  await page.getByRole('navigation').getByRole('link', { name: link, exact: true }).click();
  const path = { Home: editorPath, Import: importPath, 'Robots.txt': robotsPath }[link];
  await expect(page).toHaveURL(new URL(path, process.env.VIRTUALTEXT_BASE_URL).href);
  const stylesheet = page.locator('link[rel=stylesheet][href*="DavidHome.Optimizely.VirtualText"]');
  await expect.poll(() => stylesheet.evaluate(link => link.sheet?.cssRules.length ?? 0)).toBeGreaterThan(0);
}

async function readPublic(page, path, expected) {
  const response = await page.goto('/' + path);
  expect(response.status()).toBe(200);
  expect(response.headers()['content-type']).toMatch(/^text\/plain/);
  expect(await response.text()).toBe(expected);
}

async function writeInMonaco(page, text) {
  const editor = page.locator('.monaco-editor .view-lines');
  await editor.click();
  await page.keyboard.press('ControlOrMeta+a');
  await page.keyboard.insertText(text);
  const saved = page.waitForResponse(response => response.url().endsWith('/SaveFile') && response.request().method() === 'POST');
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  expect((await saved).status()).toBe(200);
  await page.getByRole('button', { name: 'Close', exact: true }).click();
}

test('public Alloy home renders its navigation, logo and published child page', async ({ page }) => {
  expect((await page.goto('/')).status()).toBe(200);
  await expect(page).toHaveTitle('Alloy Browser Site');
  await expect(page.locator('meta[name=viewport]')).toHaveAttribute('content', /width=device-width/);
  await expect(page.locator('header img')).toHaveJSProperty('complete', true);
  expect(await page.locator('header img').evaluate(image => image.naturalWidth)).toBeGreaterThan(0);
  await page.getByRole('link', { name: 'About Alloy' }).click();
  await expect(page.getByRole('heading', { name: 'About Alloy' })).toBeVisible();
  await expect(page.getByText('Published by the Alloy browser fixture.')).toBeVisible();
});

test('anonymous visitors are challenged on both protected modules', async ({ page }) => {
  for (const path of [editorPath, robotsPath]) {
    const response = await page.request.get(path, { maxRedirects: 0 });
    expect(response.status()).toBe(302);
    await page.goto(path);
    await expect(page.locator('input[type=password]')).toBeVisible();
    await expect(page.locator('vt-app, .rt-directive-combobox')).toHaveCount(0);
  }
});

test('a view-only CMS user can read stored text and cannot save it', async ({ page }) => {
  await openModule(page, 'Home', 'reader');
  const row = page.getByRole('row').filter({ hasText: 'robots.txt' });
  await row.getByRole('button', { name: 'View' }).click();
  await expect(page.locator('.monaco-editor .view-lines')).toContainText('Allow: /', { useInnerText: true });
  await expect(page.locator('#vt-save')).toBeDisabled();
  await expect(page.locator('#vt-create-file')).toHaveCount(0);
  await expect(row.getByRole('button', { name: 'Edit' })).toHaveCount(0);
  const { endpoints, antiForgeryToken } = JSON.parse(await page.locator('#vt-bootstrap').textContent());
  const denied = await page.request.post(endpoints.saveFileUrl, {
    headers: { RequestVerificationToken: antiForgeryToken },
    data: { virtualPath: 'robots.txt', content: 'reader change' }, maxRedirects: 0
  });
  // The CMS identity cookie handler redirects forbidden MVC requests to its login page.
  expect(denied.status()).toBe(302);
  const redirect = new URL(denied.headers().location, page.url());
  expect(redirect.pathname.toLowerCase()).toBe('/util/login');
  expect(redirect.searchParams.get('ReturnUrl')).toBe(endpoints.saveFileUrl);
  await page.getByRole('button', { name: 'Close', exact: true }).click();
  await page.getByRole('link', { name: 'Robots.txt', exact: true }).click();
  await expect(page.getByText('You do not have permission to edit settings.')).toBeVisible();
});

test('an editor creates, edits and deletes a site-and-host-specific public text route', async ({ page, browser }) => {
  await openModule(page, 'Home');
  await expect(page.getByRole('heading', { name: 'Text Editor', level: 1, exact: true })).toBeVisible();
  const path = 'alloy-journey.txt';
  await page.locator('#vt-new-path').fill(path);
  await page.locator('#vt-new-site').selectOption({ label: 'Alloy Browser Site' });
  await expect(page.locator('#vt-new-site')).toHaveValue(siteId);
  await page.locator('#vt-new-host').selectOption(new URL(process.env.VIRTUALTEXT_BASE_URL).host);
  await page.getByRole('button', { name: 'Create', exact: true }).click();
  const publicPage = await browser.newPage({ baseURL: process.env.VIRTUALTEXT_BASE_URL });
  try {
    await writeInMonaco(page, 'Alloy first revision');
    await readPublic(publicPage, path, 'Alloy first revision');
    await page.reload();
    const row = page.getByRole('row').filter({ hasText: path });
    await row.getByRole('button', { name: 'Edit' }).click();
    await expect(page.locator('.monaco-editor .view-lines')).toContainText('Alloy first revision', { useInnerText: true });
    await writeInMonaco(page, 'Alloy second revision');
    await readPublic(publicPage, path, 'Alloy second revision');
    await row.getByRole('button', { name: 'Delete' }).click();
    await page.locator('#vt-confirm-accept').click();
    await expect(row).toHaveCount(0);
    expect((await publicPage.goto('/' + path)).status()).toBe(404);
  } finally {
    await publicPage.close();
  }
});

test('the import module publishes an existing blob on its selected CMS site', async ({ page }) => {
  expect((await page.goto('/import-me.txt')).status()).toBe(404);
  await openModule(page, 'Import');
  const row = page.getByRole('row').filter({ hasText: 'import-me.txt' });
  await row.locator('select').first().selectOption({ label: 'Alloy Browser Site' });
  await row.getByRole('button', { name: 'Import', exact: true }).click();
  await expect(row).toHaveCount(0);
  await readPublic(page, 'import-me.txt', 'Alloy import fixture');
});

test('robots settings persist, affect public headers and markup, and reset to the environment default', async ({ page }) => {
  await readPublic(page, 'robots.txt', 'User-agent: *\nDisallow: /\n');
  await openModule(page, 'Robots.txt');
  const row = page.getByRole('row').filter({ hasText: 'BrowserTests' });
  await expect(row).toContainText('Default policy');
  await row.getByRole('button', { name: 'Show directive presets' }).click();
  await row.getByRole('button', { name: 'Allow indexing (empty)' }).click();
  await row.getByRole('button', { name: 'Save' }).click();
  await expect(row).toContainText('Indexing allowed');
  const allowed = await page.goto('/');
  expect(allowed.headers()['x-robots-tag']).toBeUndefined();
  await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', 'index, follow');
  await page.goBack();
  await page.reload();
  await expect(row).toContainText('Azure Table');
  await row.getByRole('button', { name: 'Reset to default' }).click();
  await expect(row).toContainText('Default policy');
  const restricted = await page.goto('/');
  expect(restricted.headers()['x-robots-tag']).toBe('noindex, nofollow');
  await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', 'noindex, nofollow');
});
