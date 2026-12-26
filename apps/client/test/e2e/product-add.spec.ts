import { expect, test } from '@playwright/test';

import { registerAndLogin } from './e2e-helpers';

test.describe('product add e2e', () => {
  test('a Shopper can open and dismiss the list picker for a seeded Product Format', async ({
    page,
  }) => {
    await registerAndLogin(page);
    await page.goto('/markets?query=Integration+Milk');
    const addButton = page.getByRole('button', {
      name: /^Add Integration Milk 1L/,
    });

    await addButton.click();
    const dialog = page.getByRole('dialog', { name: 'Add to List' });
    await expect(dialog).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    await expect(addButton).toBeFocused();
  });
});
