/* eslint-disable @typescript-eslint/no-magic-numbers */
import { expect, test, type Page } from '@playwright/test';

import {
  breadName,
  createShoppingList,
  milkName,
  registerAndLogin,
  seedShoppingList,
} from './e2e-helpers';

async function expectRenderedScreenshot(page: Page) {
  const screenshot = await page.screenshot({ fullPage: true });

  expect(screenshot.length).toBeGreaterThan(10_000);
}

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
  test.beforeEach(async ({ page }) => {
    await registerAndLogin(page);
  });

  for (const viewport of [
    { height: 844, width: 390 },
    { height: 900, width: 1440 },
  ]) {
    test(`seeded Catalogue at ${viewport.width}px`, async ({ page }) => {
      await page.setViewportSize(viewport);
      await createShoppingList(page, 'Weekly groceries');
      await page.goto('/markets?query=Integration');
      await expect(page.getByRole('article')).toHaveCount(3);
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

  test('evolution page', async ({ page }) => {
    await page.goto('/evolution');

    await expectRenderedScreenshot(page);
  });
});
