import { expect, type Page } from '@playwright/test';

import type { ProductPageResponse } from '@/infrastructure/openapi_generated/types.gen';
import { defaultShoppingListAppearance } from '@/lib/shopping-list-contracts';

export const password = 'SecurePass1!';
export const milkName = 'Integration Milk 1L';
export const breadName = 'Integration Bread';
const milkVolumeMl = 1000;

export function uniqueUsername(prefix: string) {
  return `${prefix}_${crypto.randomUUID().replaceAll('-', '_')}`;
}

export async function registerShopper(
  page: Page,
  username: string,
  openForm = true,
) {
  if (openForm) await page.goto('/auth/register');
  await page
    .getByRole('textbox', { exact: true, name: 'Name' })
    .fill('Alex Lee');
  await page.getByLabel('Username', { exact: true }).fill(username);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByLabel('Confirm Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page).toHaveURL(/\/auth\/login(?:\?|$)/);
}

export async function submitLogin(page: Page, username: string) {
  await page.getByLabel('Username', { exact: true }).fill(username);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
}

export async function signInShopper(page: Page, username: string) {
  await page.goto('/auth/login');
  await submitLogin(page, username);
}

export async function registerAndLogin(page: Page) {
  const username = uniqueUsername('e2e_user');
  await registerShopper(page, username);
  await submitLogin(page, username);
  await expect(page).toHaveURL(/\/markets$/);
}

export async function createShoppingList(page: Page, name: string) {
  const response = await page.request.post('/api/v1/shopping-lists', {
    data: { name, ...defaultShoppingListAppearance },
    headers: { Origin: new URL(page.url()).origin },
  });
  expect(response.ok()).toBe(true);
  return ((await response.json()) as { id: string }).id;
}

export async function seedShoppingList(
  page: Page,
  { milkChecked = false, name = 'Groceries' } = {},
) {
  const listId = await createShoppingList(page, name);
  const response = await page.request.fetch('/api/v1/products', {
    data: { search: 'Integration' },
    method: 'QUERY',
  });
  expect(response.ok()).toBe(true);
  const { items } = (await response.json()) as ProductPageResponse;
  const milk = items
    .find(product => product.name === milkName)
    ?.formats.find(
      format =>
        format.quantity.amount === milkVolumeMl &&
        format.quantity.unit === 'ml',
    );
  const bread = items.find(product => product.name === breadName)?.formats[0];
  if (!milk || !bread) {
    throw new Error('Missing milk or bread in the integration seed.');
  }

  const add = await page.request.post(
    `/api/v1/shopping-lists/${listId}/items`,
    {
      data: {
        items: [
          { amount: 2, checked: milkChecked, productFormatId: milk.id },
          { amount: 1, checked: false, productFormatId: bread.id },
        ],
      },
      headers: { Origin: new URL(page.url()).origin },
    },
  );
  expect(add.ok()).toBe(true);
  return listId;
}
