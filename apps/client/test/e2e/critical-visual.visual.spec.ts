/* eslint-disable @typescript-eslint/no-magic-numbers */
import { expect, test } from '@playwright/test';

import {
  breadName,
  milkName,
  password,
  seedShoppingList,
  uniqueUsername,
} from './e2e-helpers';

test('sign-in on mobile', async ({ page }) => {
  await page.setViewportSize({ height: 844, width: 390 });
  await page.goto('/auth/login');
  await expect(
    page.getByRole('heading', { name: 'Welcome back' }),
  ).toBeVisible();
  await expect(page).toHaveScreenshot('sign-in-mobile.png', {
    animations: 'disabled',
  });
});

test('registration on desktop', async ({ page }) => {
  await page.setViewportSize({ height: 900, width: 1440 });
  await page.goto('/auth/register');
  await expect(
    page.getByRole('heading', { name: 'Create account' }),
  ).toBeVisible();
  await expect(page).toHaveScreenshot('registration-desktop.png', {
    animations: 'disabled',
  });
});

test.describe('critical visual coverage', () => {
  test.beforeEach(async ({ page, baseURL }) => {
    const { origin } = new URL(baseURL!);
    const apiOrigin = process.env.PLAYWRIGHT_API_ORIGIN ?? origin;
    const credentials = { password, username: uniqueUsername('e2e_user') };
    const headers = { Origin: origin };
    const registration = await page.request.post(
      `${apiOrigin}/api/v1/auth/registrations`,
      { data: { displayName: 'Alex Lee', ...credentials }, headers },
    );
    await expect(registration).toBeOK();
    const session = await page.request.post(
      `${apiOrigin}/api/v1/auth/sessions`,
      { data: credentials, headers },
    );
    await expect(session).toBeOK();
    await page.goto('/markets');
    await expect(page).toHaveURL(/\/markets$/);
  });

  for (const viewport of [
    { height: 844, width: 390 },
    { height: 900, width: 1440 },
  ]) {
    test(`seeded Catalogue at ${viewport.width}px`, async ({ page }) => {
      await page.setViewportSize(viewport);
      await seedShoppingList(page, {
        milkChecked: true,
        name: 'Weekly groceries',
      });
      await page.goto('/markets?query=Integration');
      await expect(page.getByRole('article')).toHaveCount(3);
      await expect(
        page.getByRole('link', { name: /^Manage checked Integration Milk/ }),
      ).toBeVisible();
      const preview = page.getByRole('list', { name: 'List products' });
      if (viewport.width === 390) {
        await expect(preview).toBeHidden();
        await page.getByRole('button', { name: 'Preview list items' }).click();
        await expect(preview).toBeVisible();
        await expect(page.getByText('List estimate')).toBeVisible();
        await page.getByRole('button', { name: 'Hide list items' }).click();
      } else {
        await expect(preview).toBeVisible();
        await expect(page.getByText('List estimate')).toBeHidden();
        await expect(page.getByText('Checked estimate')).toBeVisible();
      }
      await expect(
        page
          .getByRole('combobox', { exact: true, name: 'Market' })
          .locator('option'),
      ).toHaveText([
        'All markets',
        'Integration Market A',
        'Integration Market B',
      ]);
      await page.mouse.move(0, 0);

      await expect(page).toHaveScreenshot(`catalogue-${viewport.width}.png`, {
        animations: 'disabled',
      });
    });
    test(`seeded Shopping detail at ${viewport.width}px`, async ({ page }) => {
      await page.setViewportSize(viewport);
      const listId = await seedShoppingList(page, {
        milkChecked: true,
        name: 'Weekly groceries',
      });
      await page.goto(`/shopping?listId=${listId}`);
      await expect(
        page.getByRole('button', { name: `Mark ${milkName} as unchecked` }),
      ).toBeVisible();
      await expect(
        page.getByRole('button', { name: `Mark ${breadName} as checked` }),
      ).toBeVisible();
      await page.mouse.move(0, 0);

      await expect(page).toHaveScreenshot(
        `shopping-detail-${viewport.width}.png`,
        {
          animations: 'disabled',
        },
      );
    });
  }
});
