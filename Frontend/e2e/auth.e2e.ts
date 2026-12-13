import { expect, test } from '@playwright/test';
import { uiLogin, uiLoginAndWait } from './support/login';
import { PASSWORD, USERS, storageStatePath } from './support/users';

/** The website's session is the API's HttpOnly Identity cookie; scripts can't read it and no tokens are stored. */
const AUTH_COOKIE = '.AspNetCore.Identity.Application';

test.describe('login', () => {
  test('valid credentials open the POS', async ({ page }) => {
    await uiLoginAndWait(page, 'user');

    await expect(page.getByRole('heading', { name: 'Wat' })).toBeVisible();
    const cookie = (await page.context().cookies()).find(c => c.name === AUTH_COOKIE);
    expect(cookie?.httpOnly).toBe(true);
    expect(cookie?.sameSite).toBe('Lax');
    expect(await page.evaluate(() => document.cookie)).not.toContain(AUTH_COOKIE);
    expect(await page.evaluate(() => localStorage.getItem('access_token') ?? sessionStorage.getItem('access_token'))).toBeNull();
    expect(await page.evaluate(() => localStorage.getItem('refresh_token') ?? sessionStorage.getItem('refresh_token'))).toBeNull();
  });

  test('tokens left by the old token login are swapped for the cookie once', async ({ page }) => {
    // What a browser signed in before the switch to cookies still has in localStorage.
    const login = await page.request.post('/api/v1/identity/login', {
      data: { userName: USERS.user.userName, password: PASSWORD },
    });
    expect(login.ok()).toBeTruthy();
    const tokens = await login.json();
    await page.goto('/');
    await page.evaluate(({ accessToken, refreshToken }) => {
      localStorage.setItem('access_token', accessToken);
      localStorage.setItem('refresh_token', refreshToken);
    }, tokens);
    await page.context().clearCookies({ name: AUTH_COOKIE });

    await page.goto('/orders/personal');

    await expect(page.getByRole('heading', { name: 'Mijn Bestellingen' })).toBeVisible();
    expect((await page.context().cookies()).some(c => c.name === AUTH_COOKIE)).toBe(true);
    expect(await page.evaluate(() => localStorage.getItem('refresh_token'))).toBeNull();
    expect(await page.evaluate(() => localStorage.getItem('access_token'))).toBeNull();
  });

  test('wrong password shows an error and stays on the login page', async ({ page }) => {
    await uiLogin(page, 'user', 'Wrong-Passw0rd!');

    await expect(page.locator('p-message')).toBeVisible();
    await expect(page).toHaveURL(/\/login/);
  });

  test('a protected route redirects to login and back after signing in', async ({ page }) => {
    await page.goto('/orders/personal');
    await expect(page).toHaveURL(/\/login\?returnUrl=%2Forders%2Fpersonal/);

    await uiLogin(page, 'user', undefined, { navigate: false });

    await expect(page).toHaveURL(/\/orders\/personal$/);
    await expect(page.getByRole('heading', { name: 'Mijn Bestellingen' })).toBeVisible();
  });
});

test.describe('signed in', () => {
  test.use({ storageState: storageStatePath('user') });

  test('visiting the login page redirects to the POS', async ({ page }) => {
    await page.goto('/login');

    await expect(page).toHaveURL(/\/pos$/);
  });

  test('logging out clears the session', async ({ page }) => {
    await page.goto('/pos');
    await page.getByRole('complementary').getByText('Uitloggen').click();

    await expect(page).not.toHaveURL(/\/pos$/);
    await expect.poll(async () => (await page.context().cookies()).some(c => c.name === AUTH_COOKIE)).toBe(false);
    await page.goto('/orders/personal');
    await expect(page).toHaveURL(/\/login/);
  });
});
