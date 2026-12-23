import { test as setup } from '@playwright/test';
import { Api } from './support/api';
import { uiLoginAndWait } from './support/login';
import { storageStatePath, type SeededUser } from './support/users';

const roles: SeededUser[] = ['admin', 'user', 'kiosk'];

for (const role of roles) {
  setup(`authenticate as ${role}`, async ({ page, request }) => {
    // "Ontdek SSSKL" opens by itself once for a new member and would cover the page the specs open.
    if (role !== 'kiosk') await new Api(request).post(role, '/api/v1/applicationuser/me/feature-tour/seen');
    await uiLoginAndWait(page, role);
    await page.context().storageState({ path: storageStatePath(role) });
  });
}
