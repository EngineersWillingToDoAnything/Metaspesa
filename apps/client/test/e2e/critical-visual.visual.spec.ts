/* eslint-disable @typescript-eslint/no-magic-numbers */
import { expect, test, type Page } from '@playwright/test';

import { registerAndLogin } from './e2e-helpers';

async function expectRenderedScreenshot(page: Page) {
  const screenshot = await page.screenshot({ fullPage: true });

  expect(screenshot.length).toBeGreaterThan(10_000);
}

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
      await page.goto('/markets?query=Integration');
      await expect(page.getByRole('article')).toHaveCount(3);
      await page.mouse.move(0, 0);

      await expect(page).toHaveScreenshot(`catalogue-${viewport.width}.png`, {
        animations: 'disabled',
      });
    });
  }

  test('shopping page', async ({ page }) => {
    await page.goto('/shopping');

    await expectRenderedScreenshot(page);
  });

  test('evolution page', async ({ page }) => {
    await page.goto('/evolution');

    await expectRenderedScreenshot(page);
  });
});
