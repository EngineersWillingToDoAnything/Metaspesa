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
const unavailable = 503;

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
  await expect(add).toBeEnabled();
  return { add, groceries, pantry, username };
}

async function expectMilkInPantry(page: Page, pantry: string) {
  await expect(page).toHaveURL(
    url => url.searchParams.get('listId') === pantry,
  );
  await expect(page.getByRole('heading', { name: 'Pantry' })).toBeVisible();
  await expect(page.getByText(productName, { exact: true })).toHaveCount(1);
  await expect(
    page
      .getByRole('group', { name: `Package count for ${productName}` })
      .getByText('1', { exact: true }),
  ).toBeVisible();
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
  await page.getByRole('link', { name: 'Open Pantry' }).click();
  await expectMilkInPantry(page, pantry);
});

async function expireSessionAfterAdd(page: Page, listId: string) {
  let submissions = 0;
  await page.route(`**/api/v1/shopping-lists/${listId}/items`, async route => {
    submissions += 1;
    const response = await route.fetch();
    expect(response.status()).toBe(noContent);
    await page.context().addCookies([
      {
        httpOnly: true,
        name: 'metaspesa_session',
        url: new URL(page.url()).origin,
        value: 'expired-session',
      },
    ]);
    await route.fulfill({ response });
  });
  return () => submissions;
}

async function signInToPantry(page: Page, username: string, pantry: string) {
  await expect(page).toHaveURL(
    url =>
      url.pathname === '/auth/login' &&
      url.searchParams.get('next') === `/shopping?listId=${pantry}`,
  );
  await submitLogin(page, username);
  await expectMilkInPantry(page, pantry);
}

test('an accepted add resumes its original list after sign-in when refresh returns 401', async ({
  page,
}) => {
  await page.setViewportSize({ height: 844, width: 390 });
  const { add, pantry, username } = await prepareCatalogue(page);
  await expect(page.getByRole('link', { name: 'Manage lists' })).toBeHidden();
  const submissions = await expireSessionAfterAdd(page, pantry);
  const refreshed = page.waitForResponse(
    response =>
      response.url().endsWith(`/shopping-lists/${pantry}`) &&
      response.request().method() === 'GET',
  );
  await add.click();
  expect((await refreshed).status()).toBe(unauthorized);
  await signInToPantry(page, username, pantry);
  expect(submissions()).toBe(1);
});

test('a concurrent Catalogue search still resumes the original list when it detects expiry first', async ({
  page,
}) => {
  const { add, pantry, username } = await prepareCatalogue(page);
  const submissions = await expireSessionAfterAdd(page, pantry);
  const refreshResponse = Promise.withResolvers<number>();
  const release = Promise.withResolvers<void>();
  await page.route(
    `**/api/v1/shopping-lists/${pantry}`,
    async route => {
      const response = await route.fetch();
      refreshResponse.resolve(response.status());
      await release.promise;
      await route.fulfill({ response }).catch(() => undefined);
    },
    { times: 1 },
  );
  await page.route(
    '**/api/v1/products',
    route => route.fulfill({ status: unauthorized }),
    { times: 1 },
  );

  await add.click();
  try {
    expect(await refreshResponse.promise).toBe(unauthorized);
    await page.getByRole('searchbox').fill('Integration Bread');
    await signInToPantry(page, username, pantry);
    expect(submissions()).toBe(1);
  } finally {
    release.resolve();
  }
});

test('retrying after a failed list refresh reads the list without repeating the accepted add', async ({
  page,
}) => {
  const { add, pantry } = await prepareCatalogue(page);
  let submissions = 0;
  await page.route(`**/api/v1/shopping-lists/${pantry}/items`, route => {
    submissions += 1;
    return route.continue();
  });
  await page.route(
    `**/api/v1/shopping-lists/${pantry}`,
    route => route.fulfill({ status: unavailable }),
    { times: 1 },
  );
  await add.click();
  await expect(page.getByRole('status')).toContainText('Item saved to Pantry');
  await page.getByRole('button', { name: 'Retry refresh' }).click();
  await expect(page.getByRole('status')).toContainText('Refreshed Pantry');
  expect(submissions).toBe(1);
  await page.getByRole('link', { name: 'Open Pantry' }).click();
  await expectMilkInPantry(page, pantry);
});

test('a late Catalogue write leaves sign-in pointed at the Shopping List the Shopper opened', async ({
  page,
}) => {
  const { add, groceries, pantry, username } = await prepareCatalogue(page);
  const accepted = Promise.withResolvers<void>();
  const release = Promise.withResolvers<void>();
  await page.route(
    `**/api/v1/shopping-lists/${pantry}/items`,
    async route => {
      const response = await route.fetch();
      expect(response.status()).toBe(noContent);
      accepted.resolve();
      await release.promise;
      await route.fulfill({ response });
    },
    { times: 1 },
  );
  const added = page.waitForResponse(response =>
    response.url().endsWith(`/shopping-lists/${pantry}/items`),
  );

  await add.click();
  try {
    await accepted.promise;
    await selectList(page, 'Groceries');
    await page.getByRole('link', { name: 'Manage lists' }).click();
    await expect(
      page.getByRole('heading', { name: 'Groceries' }),
    ).toBeVisible();
    await page.context().addCookies([
      {
        httpOnly: true,
        name: 'metaspesa_session',
        url: new URL(page.url()).origin,
        value: 'expired-session',
      },
    ]);
  } finally {
    release.resolve();
  }
  await added;

  await page.getByRole('button', { name: 'List details' }).click();
  const editor = page.getByRole('dialog', { name: 'List details' });
  await editor.getByRole('textbox').fill('Weekend groceries');
  await editor.getByRole('button', { name: 'Save' }).click();
  await expect(page).toHaveURL(
    url =>
      url.pathname === '/auth/login' &&
      url.searchParams.get('next') === `/shopping?listId=${groceries}`,
  );
  await submitLogin(page, username);
  await expect(page.getByRole('heading', { name: 'Groceries' })).toBeVisible();
  await page
    .getByRole('navigation', { name: 'My lists' })
    .getByRole('link', { name: 'Pantry' })
    .click();
  await expectMilkInPantry(page, pantry);
});

test('a new Add still writes after the item was removed and its previous refresh failed', async ({
  page,
}) => {
  const { add, pantry } = await prepareCatalogue(page);
  const detailPath = `/api/v1/shopping-lists/${pantry}`;
  await page.route(
    `**${detailPath}`,
    route => route.fulfill({ status: unavailable }),
    { times: 1 },
  );
  await add.click();
  await expect(page.getByRole('status')).toContainText('Item saved to Pantry');

  const otherTab = await page.context().newPage();
  try {
    const detail = await otherTab.request.get(detailPath);
    expect(detail.ok()).toBe(true);
    const { items } = (await detail.json()) as { items: { id: string }[] };
    const removed = await otherTab.request.delete(
      `${detailPath}/items/${items[0].id}`,
      {
        headers: { Origin: new URL(page.url()).origin },
      },
    );
    expect(removed.ok()).toBe(true);
  } finally {
    await otherTab.close();
  }

  await add.click();
  await expect(page.getByRole('status')).toContainText('Added to Pantry');
  await page.getByRole('link', { name: 'Manage lists' }).click();
  await expectMilkInPantry(page, pantry);
});

test('the mobile picker leaves the last Add button reachable when feedback wraps', async ({
  page,
}) => {
  await page.setViewportSize({ height: 844, width: 390 });
  await prepareCatalogue(page);
  const listName =
    'Groceries for the weekend camping trip and the following week at home';
  const listId = await createShoppingList(page, listName);
  await page.goto('/markets?query=Integration');
  await selectList(page, listName);
  await page.route(
    `**/api/v1/shopping-lists/${listId}`,
    route => route.fulfill({ status: unavailable }),
    { times: 1 },
  );
  await page.getByRole('button', { name: /^Add Integration Milk/ }).click();
  await expect(
    page.getByRole('button', { name: 'Retry refresh' }),
  ).toBeVisible();
  await page.evaluate(() => {
    window.scrollTo(0, document.documentElement.scrollHeight);
  });

  const lastAdd = page.getByRole('button', { name: /^Add Integration/ }).last();
  const picker = page.getByRole('complementary', {
    name: 'Add to shopping list',
  });
  await expect
    .poll(async () => {
      const [buttonBox, pickerBox] = await Promise.all([
        lastAdd.boundingBox(),
        picker.boundingBox(),
      ]);
      return Boolean(
        buttonBox &&
        pickerBox &&
        buttonBox.y >= 0 &&
        buttonBox.y + buttonBox.height <= pickerBox.y,
      );
    })
    .toBe(true);
});
