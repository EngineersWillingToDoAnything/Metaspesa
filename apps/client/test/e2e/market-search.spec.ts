import { expect, test } from '@playwright/test';

import { registerAndLogin } from './e2e-helpers';

test.describe('market search e2e', () => {
  test.beforeEach(async ({ page }) => {
    await registerAndLogin(page);
    await expect(
      page
        .getByRole('heading', { level: 3 })
        .first()
        .or(page.getByText('No products found')),
    ).toBeVisible();
  });

  test('product search writes name query to URL', async ({ page }) => {
    await page.getByPlaceholder('Search products...').fill('milk');

    await expect(page).toHaveURL(/query=milk/);
  });

  test('brand filter stays available during product search', async ({
    page,
  }) => {
    await page.getByPlaceholder('Search products...').fill('milk');
    await expect(page.getByPlaceholder('Brand...')).toBeVisible();
  });
});
