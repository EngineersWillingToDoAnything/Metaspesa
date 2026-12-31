import { expect, test, type Page } from '@playwright/test';

import {
  breadName,
  createShoppingList,
  registerAndLogin,
  registerShopper,
  seedShoppingList,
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

test('a late add refreshes its original list while the new selection stays editable', async ({
  page,
}) => {
  const { add, groceries, pantry } = await prepareCatalogue(page);
  const manage = page.getByRole('link', { name: 'Manage list' });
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
    await expect(add).toBeEnabled();
    await expect(page.getByText('No products yet')).toBeVisible();
  } finally {
    release.resolve();
  }
  expect((await refreshed).ok()).toBe(true);
  await expect(add).toBeEnabled();
  await expect(page.getByText('No products yet')).toBeVisible();
  await expect(manage).toHaveAttribute('href', `/shopping?listId=${groceries}`);
  await selectList(page, 'Pantry');
  await expect(
    page.getByRole('button', { name: /^Increase Integration Milk/ }),
  ).toBeEnabled();
  await manage.click();
  await expectMilkInPantry(page, pantry);
  await page.reload();
  await expectMilkInPantry(page, pantry);
});

test('Catalogue edits package counts, previews prices and opens the checked item', async ({
  page,
}) => {
  const { add, pantry } = await prepareCatalogue(page);
  const detailPath = `/api/v1/shopping-lists/${pantry}`;
  const posted = page.waitForResponse(
    response =>
      response.url().endsWith(`${detailPath}/items`) &&
      response.request().method() === 'POST',
  );
  const preview = page.getByRole('list', { name: 'List products' });
  const increase = page.getByRole('button', {
    name: /^Increase Integration Milk/,
  });
  const decrease = page.getByRole('button', {
    name: /^Decrease Integration Milk/,
  });
  const refreshing = Promise.withResolvers<void>();
  const release = Promise.withResolvers<void>();
  await page.route(
    `**${detailPath}`,
    async route => {
      const response = await route.fetch();
      refreshing.resolve();
      await release.promise;
      await route.fulfill({ response });
    },
    { times: 1 },
  );

  await add.click();
  try {
    expect((await posted).status()).toBe(noContent);
    await refreshing.promise;
    await expect(add).toBeDisabled();
    await expect(increase).toHaveCount(0);
  } finally {
    release.resolve();
  }
  await expect(preview.getByText('1 × €1.25')).toBeVisible();
  await expect(page.getByText(/^Added to /)).toHaveCount(0);
  await expect(preview.getByText('€1.25', { exact: true })).toBeVisible();
  await increase.click();
  await expect(preview.getByText('2 × €1.25')).toBeVisible();
  await expect(preview.getByText('€2.50', { exact: true })).toBeVisible();
  await decrease.click();
  await expect(preview.getByText('1 × €1.25')).toBeVisible();
  await decrease.click();
  await expect(add).toBeEnabled();
  await expect(page.getByText('No products yet')).toBeVisible();

  await add.click();
  await expect(increase).toBeEnabled();
  const detail = await page.request.get(detailPath);
  const {
    items: [item],
  } = (await detail.json()) as { items: { id: string }[] };
  await selectList(page, 'Groceries');
  const checked = await page.request.patch(`${detailPath}/items/${item.id}`, {
    data: { amount: 3, checked: true },
    headers: { Origin: new URL(page.url()).origin },
  });
  expect(checked.ok()).toBe(true);
  await selectList(page, 'Pantry');
  const link = page.getByRole('link', {
    name: /^Manage checked Integration Milk/,
  });
  await expect(link).toContainText('3');
  await expect(page.getByText('Checked estimate').locator('..')).toContainText(
    '€3.75',
  );
  await expect(increase).toHaveCount(0);
  await link.click();
  await expect(page).toHaveURL(
    url =>
      url.searchParams.get('listId') === pantry &&
      url.hash === `#item-${item.id}`,
  );
  await expect(page.locator(`#item-${item.id}`)).toHaveAccessibleName(
    productName,
  );
});

async function expireSession(page: Page) {
  await page.context().addCookies([
    {
      httpOnly: true,
      name: 'metaspesa_session',
      url: new URL(page.url()).origin,
      value: 'expired-session',
    },
  ]);
}

async function expireSessionAfterAdd(page: Page, listId: string) {
  let submissions = 0;
  await page.route(`**/api/v1/shopping-lists/${listId}/items`, async route => {
    submissions += 1;
    const response = await route.fetch();
    expect(response.status()).toBe(noContent);
    await expireSession(page);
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
  await expect(page.getByRole('link', { name: 'Manage list' })).toBeHidden();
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

test('overlapping Catalogue refreshes resume the list whose request confirmed expiry', async ({
  page,
}) => {
  const { add, groceries, pantry, username } = await prepareCatalogue(page);
  const pantryRefresh = Promise.withResolvers<void>();
  const groceriesRefresh = Promise.withResolvers<void>();
  const releasePantry = Promise.withResolvers<void>();
  const releaseGroceries = Promise.withResolvers<void>();
  await page.route(
    `**/shopping-lists/${pantry}`,
    async route => {
      pantryRefresh.resolve();
      await releasePantry.promise;
      await route.fulfill({ status: unauthorized }).catch(() => undefined);
    },
    { times: 1 },
  );
  try {
    await add.click();
    await pantryRefresh.promise;
    await selectList(page, 'Groceries');
    await expect(add).toBeEnabled();
    await page.route(
      `**/shopping-lists/${groceries}`,
      async route => {
        groceriesRefresh.resolve();
        await releaseGroceries.promise;
        await route.continue().catch(() => undefined);
      },
      { times: 1 },
    );
    await add.click();
    await groceriesRefresh.promise;
    await expireSession(page);
    releasePantry.resolve();
    await signInToPantry(page, username, pantry);
  } finally {
    releasePantry.resolve();
    releaseGroceries.resolve();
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
  await expect(
    page.getByText('Could not refresh the shopping list.'),
  ).toBeVisible();
  await expect(add).toHaveCount(0);
  await page.getByRole('button', { name: 'Retry refresh' }).click();
  await expect(page.getByRole('status')).toContainText('Refreshed Pantry');
  expect(submissions).toBe(1);
  await page.getByRole('link', { name: 'Manage list' }).click();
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
    await page.getByRole('link', { name: 'Manage list' }).click();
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

test('a failed refresh blocks edits until a retry reads the current list', async ({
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
  await expect(
    page.getByText('Could not refresh the shopping list.'),
  ).toBeVisible();
  await expect(add).toHaveCount(0);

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

  await page.getByRole('button', { name: 'Retry refresh' }).click();
  await expect(add).toBeEnabled();
  await add.click();
  await expect(
    page.getByRole('button', { name: /^Increase Integration Milk/ }),
  ).toBeEnabled();
  await page.getByRole('link', { name: 'Manage list' }).click();
  await expectMilkInPantry(page, pantry);
});

test('the mobile picker leaves the last product reachable when feedback wraps', async ({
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

  const lastCard = page
    .getByRole('article')
    .filter({ has: page.getByRole('heading', { name: /^Integration/ }) })
    .last();
  const picker = page.getByRole('complementary', {
    name: 'Add to shopping list',
  });
  await expect
    .poll(async () => {
      const [buttonBox, pickerBox] = await Promise.all([
        lastCard.boundingBox(),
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

test('a delayed list read hides controls and cannot replace another list or its currency totals', async ({
  page,
}) => {
  await registerAndLogin(page);
  const groceries = await seedShoppingList(page);
  await createShoppingList(page, 'Pantry');
  const requested = Promise.withResolvers<void>();
  const release = Promise.withResolvers<void>();
  await page.route(`**/shopping-lists/${groceries}`, async route => {
    const response = await route.fetch();
    const detail = (await response.json()) as {
      items: {
        productName: string;
        unitPrice: { amount: number; currency: string };
      }[];
    };
    const bread = detail.items.find(item => item.productName === breadName);
    if (!bread) throw new Error('Missing bread in list detail.');
    bread.unitPrice = { amount: 2, currency: 'GBP' };
    requested.resolve();
    await release.promise;
    await route.fulfill({ json: detail });
  });
  const delayed = page.waitForResponse(
    response =>
      response.url().endsWith(`/shopping-lists/${groceries}`) &&
      response.request().method() === 'GET',
  );
  await page.goto(catalogueUrl);
  await selectList(page, 'Groceries');
  try {
    await requested.promise;
    await expect(
      page.getByRole('heading', { name: productName }),
    ).toBeVisible();
    await expect(
      page.getByRole('button', { name: /^Add Integration Milk/ }),
    ).toHaveCount(0);
    await selectList(page, 'Pantry');
    await expect(page.getByText('No products yet')).toBeVisible();
  } finally {
    release.resolve();
  }
  await delayed;
  await expect(page.getByText('No products yet')).toBeVisible();
  await expect(
    page.getByRole('button', { name: /^Add Integration Milk/ }),
  ).toBeEnabled();
  await selectList(page, 'Groceries');
  await page.setViewportSize({ height: 844, width: 390 });
  await page.getByRole('button', { name: 'Preview list items' }).click();
  await expect(page.getByText('List estimate').locator('..')).toContainText(
    '€2.50',
  );
  await expect(page.getByText('List estimate').locator('..')).toContainText(
    '£2.00',
  );
  await selectList(page, 'Pantry');
  await expect(
    page.getByRole('button', { name: /^Add Integration Milk/ }),
  ).toBeEnabled();
});

for (const outcome of [
  'duplicate add',
  'missing item',
  'lost response',
] as const) {
  test(`reconciles persisted quantities after a ${outcome}`, async ({
    page,
  }) => {
    const { add, pantry } = await prepareCatalogue(page);
    const detailPath = `/api/v1/shopping-lists/${pantry}`;
    const { origin } = new URL(page.url());
    const increase = page.getByRole('button', {
      name: /^Increase Integration Milk/,
    });

    if (outcome === 'missing item') {
      await add.click();
      await expect(increase).toBeEnabled();
      const {
        items: [item],
      } = (await (await page.request.get(detailPath)).json()) as {
        items: { id: string }[];
      };
      expect(
        (
          await page.request.delete(`${detailPath}/items/${item.id}`, {
            headers: { Origin: origin },
          })
        ).ok(),
      ).toBe(true);
      await increase.click();
      await expect(add).toBeEnabled();
      await expect(page.getByText('No products yet')).toBeVisible();
      return;
    }

    await page.route(
      `**${detailPath}/items`,
      async route => {
        const response = await route.fetch();
        expect(response.status()).toBe(noContent);
        if (outcome === 'duplicate add') {
          await route.fulfill({ response: await route.fetch() });
        } else {
          await route.abort();
        }
      },
      { times: 1 },
    );
    await add.click();
    await expect(increase).toBeEnabled();
    await expect(page.getByText('1 × €1.25')).toBeVisible();
    await expect(add).toHaveCount(0);
  });
}
