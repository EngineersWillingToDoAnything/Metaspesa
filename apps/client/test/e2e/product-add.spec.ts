import { expect, test, type Page } from '@playwright/test';

import {
  createShoppingList,
  registerShopper,
  submitLogin,
  uniqueUsername,
} from './e2e-helpers';

const productName = 'Integration Milk 1L';
const catalogueUrl = '/markets?query=Integration+Milk';
const noContent = 204;
const unauthorized = 401;

async function selectList(page: Page, name: string) {
  await page.getByRole('button', { name: /^Switch shopping list:/ }).click();
  await page
    .getByRole('group', { name: 'List choices' })
    .getByRole('button', { exact: true, name })
    .click();
}

async function prepareCatalogue(page: Page) {
  const username = uniqueUsername('catalogue_add');
  await registerShopper(page, username);
  await submitLogin(page, username);
  await expect(page).toHaveURL(/\/markets$/);
  const groceries = await createShoppingList(page, 'Groceries');
  const pantry = await createShoppingList(page, 'Pantry');
  await page.goto(catalogueUrl);
  await selectList(page, 'Pantry');
  const add = page.getByRole('button', { name: /^Add Integration Milk 1L/ });
  return { add, groceries, pantry, username };
}

async function expectMilkInPantry(page: Page, pantry: string) {
  await expect(page).toHaveURL(
    url => url.searchParams.get('listId') === pantry,
  );
  await expect(page.getByRole('heading', { name: 'Pantry' })).toBeVisible();
  await expect(page.getByText(productName, { exact: true })).toHaveCount(1);
  await expect(page.getByText(/^Qty: 1 × /)).toBeVisible();
  await expect(
    page.getByRole('button', { name: `Mark ${productName} as checked` }),
  ).toBeVisible();
}

test('a late add refreshes its original list and persists after reload, and a duplicate opens that list', async ({
  page,
}) => {
  const { add, groceries, pantry } = await prepareCatalogue(page);
  const manage = page.getByRole('link', { name: 'Manage lists' });
  const posted = Promise.withResolvers<void>();
  const release = Promise.withResolvers<void>();
  await page.route(
    `**/api/v1/shopping-lists/${pantry}/items`,
    async route => {
      const response = await route.fetch();
      posted.resolve();
      await release.promise;
      await route.fulfill({ response });
    },
    { times: 1 },
  );
  const refreshed = page.waitForResponse(
    response =>
      response.url().endsWith(`/shopping-lists/${pantry}`) &&
      response.request().method() === 'GET',
  );
  await add.click();
  try {
    await posted.promise;
    await selectList(page, 'Groceries');
  } finally {
    release.resolve();
  }
  expect((await refreshed).ok()).toBe(true);
  await expect(page.getByRole('status')).toContainText('Added to Pantry');
  await expect(manage).toHaveAttribute('href', `/shopping?listId=${groceries}`);
  await page.getByRole('link', { name: 'Open Pantry' }).click();
  await expectMilkInPantry(page, pantry);
  await page.reload();
  await expectMilkInPantry(page, pantry);

  await page.goto(catalogueUrl);
  await selectList(page, 'Pantry');
  await add.click();
  await expect(page.getByRole('status')).toContainText('Already in Pantry');
  await manage.click();
  await expectMilkInPantry(page, pantry);
});

test('an accepted add resumes its original list after sign-in when refresh returns 401', async ({
  baseURL,
  context,
  page,
}) => {
  await page.setViewportSize({ height: 844, width: 390 });
  const { add, pantry, username } = await prepareCatalogue(page);
  await expect(page.getByRole('link', { name: 'Manage lists' })).toBeHidden();
  let submissions = 0;
  await page.route(`**/api/v1/shopping-lists/${pantry}/items`, async route => {
    submissions += 1;
    const response = await route.fetch();
    expect(response.status()).toBe(noContent);
    await context.addCookies([
      {
        httpOnly: true,
        name: 'metaspesa_session',
        url: baseURL!,
        value: 'expired-session',
      },
    ]);
    await route.fulfill({ response });
  });
  const refreshed = page.waitForResponse(
    response =>
      response.url().endsWith(`/shopping-lists/${pantry}`) &&
      response.request().method() === 'GET',
  );
  await add.click();
  expect((await refreshed).status()).toBe(unauthorized);
  await expect(page).toHaveURL(
    url =>
      url.pathname === '/auth/login' &&
      url.searchParams.get('next') === `/shopping?listId=${pantry}`,
  );
  await submitLogin(page, username);
  await expectMilkInPantry(page, pantry);
  expect(submissions).toBe(1);
});
