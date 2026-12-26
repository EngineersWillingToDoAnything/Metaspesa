import { expect, test } from '@playwright/test';

import { registerAndLogin } from './e2e-helpers';

test.describe('product add e2e', () => {
  test('authenticated add opens list dialog when products exist', async ({
    page,
  }) => {
    await registerAndLogin(page);
    const addButton = page.getByRole('button', { name: /add/i }).first();
    const emptyState = page.getByText('No products found');
    await expect(addButton.or(emptyState)).toBeVisible();

    if (await addButton.isVisible()) {
      await addButton.click();
      const dialog = page.getByRole('dialog', { name: 'Add to List' });
      await expect(dialog).toBeVisible();
      await page.keyboard.press('Escape');
      await expect(dialog).toBeHidden();
      await expect(addButton).toBeFocused();
    }
  });
});
