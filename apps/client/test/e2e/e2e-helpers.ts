import { expect, type Page } from '@playwright/test';

export const password = 'SecurePass1!';

export function uniqueUsername(prefix: string) {
  return `${prefix}_${crypto.randomUUID().replaceAll('-', '_')}`;
}

export async function registerShopper(
  page: Page,
  username: string,
  openForm = true,
) {
  if (openForm) await page.goto('/auth/register');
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
    data: { name },
    headers: { Origin: new URL(page.url()).origin },
  });
  expect(response.ok()).toBe(true);
  return ((await response.json()) as { id: string }).id;
}
