import { randomUUID } from 'node:crypto';
import { readFile, rename, writeFile } from 'node:fs/promises';

import {
  expect,
  test,
  type APIResponse,
  type Browser,
  type BrowserContext,
  type Page,
} from '@playwright/test';

import type {
  AddShoppingItemsRequest,
  ProductPageResponse,
  ShoppingListCollectionResponse,
  ShoppingListResponse,
} from '@/infrastructure/openapi_generated/types.gen';

const continuityName = 'Release browser continuity';
const savedAmount = 2;
const checkoutAccepted = 202;
const shoppingLists = '/api/v1/shopping-lists';
const sessionName = 'metaspesa_session';
const catalogueSearchPlaceholder = /^Search products(?:\.\.\.| or brands)$/;
type Frontend = 'legacy' | 'field-notes';

type Capture = {
  attempt: string;
  origin: string;
  frontend: Frontend;
  listId: string;
  itemId: string;
  product: { name: string; market: string; pack: string; formatId: string };
  storage: Awaited<ReturnType<BrowserContext['storageState']>>;
  pendingCheckout?: string;
};

function setting(name: string) {
  const value = process.env[`METASPESA_BROWSER_${name}`];
  if (!value) throw new Error(`Missing release browser setting ${name}.`);
  return value;
}

function shoppingLink(listId: string) {
  return `/shopping?${new URLSearchParams({ listId })}`;
}

function catalogueLink() {
  return `/markets?${new URLSearchParams({ query: setting('QUERY') })}`;
}

async function open(page: Page, path: string) {
  const response = await page.goto(path);
  expect(response?.ok(), `Browser reached ${path}`).toBe(true);
  expect(new URL(page.url()).origin).toBe(setting('ORIGIN'));
}

async function withPage(
  browser: Browser,
  run: (page: Page) => Promise<void>,
  storageState?: Capture['storage'],
) {
  const context = await browser.newContext({
    baseURL: setting('ORIGIN'),
    storageState,
  });
  try {
    await run(await context.newPage());
  } finally {
    await context.close();
  }
}

async function signIn(page: Page, frontend: Frontend, destination: string) {
  await expect(page).toHaveURL(url => url.pathname === '/auth/login');
  await expect(
    page.getByRole('heading', {
      exact: true,
      name: frontend === 'legacy' ? 'Sign In' : 'Welcome back',
    }),
  ).toBeVisible();
  await page.getByLabel('Username', { exact: true }).fill(setting('USERNAME'));
  try {
    await page
      .getByLabel('Password', { exact: true })
      .fill(setting('PASSWORD'));
  } catch {
    throw new Error('Could not fill the sign-in password field.');
  }
  await page
    .getByRole('button', {
      name: frontend === 'legacy' ? /^Login/ : 'Sign in',
    })
    .click();
  await expect(page).toHaveURL(new URL(destination, setting('ORIGIN')).href);
}

async function apiBody<T>(response: APIResponse): Promise<T> {
  expect(
    response.ok(),
    `${response.url()} returned HTTP ${response.status()}`,
  ).toBe(true);
  return (await response.json()) as T;
}

async function listDetail(page: Page, id: string) {
  return apiBody<ShoppingListResponse>(
    await page.request.get(`${shoppingLists}/${encodeURIComponent(id)}`),
  );
}

async function findProduct(page: Page) {
  const formatId = setting('FORMAT_ID').toLowerCase();
  const search = setting('QUERY');
  // Capture can run against the installed release before its API upgrade.
  for (const data of [{ search }, { query: search }]) {
    const { items } = await apiBody<ProductPageResponse>(
      await page.request.fetch('/api/v1/products', { data, method: 'QUERY' }),
    );
    for (const product of items) {
      const format = product.formats.find(value => value.id === formatId);
      if (format) {
        return {
          formatId,
          market: product.market.name,
          name: product.name,
          pack: `${format.quantity.amount} ${format.quantity.unit}`,
        };
      }
    }
  }
  throw new Error(
    'The configured Product Format was absent from the first search page.',
  );
}

async function prepareContinuityList(page: Page, product: Capture['product']) {
  const { items } = await apiBody<ShoppingListCollectionResponse>(
    await page.request.get(shoppingLists),
  );
  const existing = items.find(list => list.name === continuityName);
  const headers = { Origin: setting('ORIGIN') };
  const { id } =
    existing ??
    (await apiBody<{ id: string }>(
      await page.request.post(shoppingLists, {
        data: { name: continuityName },
        headers,
      }),
    ));
  const detail = await listDetail(page, id);
  if (detail.items.length > 0) return detail;

  const response = await page.request.post(
    `${shoppingLists}/${encodeURIComponent(id)}/items`,
    {
      data: {
        items: [
          {
            amount: savedAmount,
            checked: false,
            productFormatId: product.formatId,
          },
        ],
      },
      headers,
    },
  );
  expect(
    response.ok(),
    `Seeding the continuity list returned HTTP ${response.status()}`,
  ).toBe(true);
  return listDetail(page, id);
}

function markChecked(page: Page, product: Capture['product']) {
  return page.getByRole('button', {
    exact: true,
    name: `Mark ${product.name} as checked`,
  });
}

function packages(page: Page, product: Capture['product']) {
  return page.getByRole('article', { name: product.name }).getByRole('group', {
    name: `Package count for ${product.name}`,
  });
}

async function verifyContinuity(
  page: Page,
  capture: Capture,
  frontend: Frontend,
) {
  await expect(page).toHaveURL(
    new URL(shoppingLink(capture.listId), capture.origin).href,
  );
  await expect(
    page.getByRole('heading', { exact: true, name: continuityName }),
  ).toBeVisible();
  const { product } = capture;
  const check = markChecked(page, product);
  await expect(check).toBeVisible();
  if (frontend === 'legacy') {
    await expect(
      check.locator('..').getByText(`Qty: ${savedAmount} × ${product.pack}`),
    ).toBeVisible();
  } else {
    await expect(packages(page, product)).toHaveText(String(savedAmount));
  }
  const detail = await listDetail(page, capture.listId);
  expect(detail.id).toBe(capture.listId);
  expect(detail.items).toMatchObject([
    {
      amount: savedAmount,
      checked: false,
      id: capture.itemId,
      market: { name: product.market },
      productName: product.name,
    },
  ]);
}

async function save(capture: Capture) {
  const path = setting('STATE');
  const next = `${path}.${randomUUID()}`;
  await writeFile(next, JSON.stringify(capture), { flag: 'wx', mode: 0o600 });
  await rename(next, path);
}

async function loadCapture(): Promise<Capture | undefined> {
  const json = await readFile(setting('STATE'), 'utf8').catch(
    (error: NodeJS.ErrnoException) => {
      if (error.code === 'ENOENT') return undefined;
      throw error;
    },
  );
  return json === undefined ? undefined : (JSON.parse(json) as Capture);
}

async function captureServingSession(page: Page) {
  await open(page, '/auth/login');
  const legacy = page.getByRole('heading', { exact: true, name: 'Sign In' });
  const fieldNotes = page.getByRole('heading', {
    exact: true,
    name: 'Welcome back',
  });
  await expect(legacy.or(fieldNotes)).toBeVisible();
  const frontend = (await legacy.isVisible()) ? 'legacy' : 'field-notes';
  await signIn(page, frontend, '/markets');
  const previous = await loadCapture();
  if (previous?.pendingCheckout) {
    // A previous attempt can exit before the post-submit refresh completes.
    // Refresh its list on the serving release before replacing the capture.
    expect(previous.origin).toBe(setting('ORIGIN'));
    await open(page, shoppingLink(previous.pendingCheckout));
    const refreshed = await listDetail(page, previous.pendingCheckout);
    expect(refreshed.id).toBe(previous.pendingCheckout);
  }
  const allStorage = await page.context().storageState();
  const cookies = allStorage.cookies.filter(
    cookie => cookie.name === sessionName,
  );
  expect(cookies.map(({ httpOnly, path }) => ({ httpOnly, path }))).toEqual([
    { httpOnly: true, path: '/' },
  ]);
  const product = await findProduct(page);
  const { id: listId, items } = await prepareContinuityList(page, product);
  expect(items).toHaveLength(1);
  const capture: Capture = {
    attempt: setting('ATTEMPT'),
    frontend,
    itemId: items[0]!.id,
    listId,
    origin: setting('ORIGIN'),
    product,
    storage: { cookies, origins: [] },
  };
  await open(page, shoppingLink(listId));
  await verifyContinuity(page, capture, frontend);
  await save(capture);
}

async function signedOutCandidate(browser: Browser, capture: Capture) {
  await withPage(browser, async page => {
    for (const path of ['/', '/markets', '/shopping']) {
      await open(page, path);
      await expect(page).toHaveURL(url => url.pathname === '/auth/login');
    }
    await open(page, '/auth/register');
    await expect(
      page.getByRole('heading', { name: 'Create account' }),
    ).toBeVisible();
    const catalogue = catalogueLink();
    await open(page, catalogue);
    await expect(page).toHaveURL(
      url =>
        url.pathname === '/auth/login' &&
        url.searchParams.get('next') === catalogue,
    );
    await signIn(page, 'field-notes', catalogue);
    await expect(page.getByPlaceholder(catalogueSearchPlaceholder)).toHaveValue(
      setting('QUERY'),
    );
    await expect(
      page
        .getByRole('heading', { exact: true, name: capture.product.name })
        .first(),
    ).toBeVisible();
  });
  await withPage(browser, async page => {
    const shopping = shoppingLink(capture.listId);
    await open(page, shopping);
    await expect(page).toHaveURL(
      url =>
        url.pathname === '/auth/login' &&
        url.searchParams.get('next') === shopping,
    );
    await signIn(page, 'field-notes', shopping);
    await verifyContinuity(page, capture, 'field-notes');
  });
}

async function checkout(page: Page, capture: Capture) {
  const { product } = capture;
  if (capture.pendingCheckout) {
    await open(page, shoppingLink(capture.pendingCheckout));
    const previous = await listDetail(page, capture.pendingCheckout);
    expect(
      previous.items,
      'A previous checkout must be reconciled before submitting again.',
    ).toMatchObject([
      { amount: savedAmount, checked: false, productName: product.name },
    ]);
  }

  const name = `Release checkout ${randomUUID()}`;
  await page
    .getByRole('navigation', { name: 'My lists' })
    .getByRole('button', { name: 'Create shopping list' })
    .click();
  const editor = page.getByRole('dialog', { name: 'New list' });
  await editor.getByRole('textbox', { name: 'List name' }).fill(name);
  await editor.getByRole('button', { name: 'Create list' }).click();
  await expect(page.getByRole('heading', { exact: true, name })).toBeVisible();
  const listId = new URL(page.url()).searchParams.get('listId');
  if (!listId) throw new Error('The checkout list has no stable ID.');

  await page
    .getByRole('navigation', { name: 'Main navigation' })
    .getByRole('link', { name: 'Catalogue' })
    .click();
  await expect(page).toHaveURL(new URL('/markets', capture.origin).href);
  await page
    .getByPlaceholder(catalogueSearchPlaceholder)
    .fill(setting('QUERY'));
  await expect(page).toHaveURL(new URL(catalogueLink(), capture.origin).href);
  const picker = page.getByRole('complementary', {
    name: 'Add to shopping list',
  });
  await picker.getByRole('button', { name: /^Switch shopping list:/ }).click();
  await picker
    .getByRole('group', { name: 'List choices' })
    .getByRole('button', { exact: true, name })
    .click();
  const [addRequest] = await Promise.all([
    page.waitForRequest(
      request =>
        request.url() === `${capture.origin}${shoppingLists}/${listId}/items` &&
        request.method() === 'POST',
    ),
    page
      .getByRole('button', {
        exact: true,
        name: `Add ${product.name}, ${product.pack}, from ${product.market} to a list`,
      })
      .click(),
  ]);
  expect(addRequest.postDataJSON() as AddShoppingItemsRequest).toEqual({
    items: [{ amount: 1, checked: false, productFormatId: product.formatId }],
  });
  await expect(
    page.getByRole('button', {
      exact: true,
      name: `Increase ${product.name}, ${product.pack}, from ${product.market}`,
    }),
  ).toBeEnabled();
  const manage = picker.getByRole('link', { name: 'Manage list' });
  await expect(manage).toHaveAttribute('href', shoppingLink(listId));
  await manage.click();
  await expect(page).toHaveURL(
    new URL(shoppingLink(listId), capture.origin).href,
  );
  await expect(packages(page, product)).toHaveText('1');
  await page
    .getByRole('button', { exact: true, name: `Increase ${product.name}` })
    .click();
  await expect(packages(page, product)).toHaveText(String(savedAmount));
  await markChecked(page, product).click();
  await page.getByRole('button', { exact: true, name: 'Checkout' }).click();
  await expect(
    page
      .getByRole('region', { name: 'Checked items' })
      .getByText(product.name, { exact: true }),
  ).toBeVisible();
  const before = await listDetail(page, listId);
  expect(before.items).toMatchObject([
    { amount: savedAmount, checked: true, productName: product.name },
  ]);
  const itemId = before.items[0]!.id;
  capture.pendingCheckout = listId;
  await save(capture);
  try {
    const [submission] = await Promise.all([
      page.waitForResponse(
        response =>
          response.url() ===
            `${capture.origin}${shoppingLists}/${listId}/checkouts` &&
          response.request().method() === 'POST',
      ),
      page.getByRole('button', { exact: true, name: 'Confirm' }).click(),
    ]);
    expect(submission.status()).toBe(checkoutAccepted);
    await expect(
      page.getByText('Checkout submitted', { exact: true }),
    ).toBeVisible();
  } finally {
    // A lost browser response can still mean the API accepted the checkout.
    // Revisit the list through the proxy even when submission feedback fails.
    await open(page, shoppingLink(listId));
  }
  await expect(page).toHaveURL(
    new URL(shoppingLink(listId), capture.origin).href,
  );
  await expect(page.getByRole('heading', { exact: true, name })).toBeVisible();
  await expect(packages(page, product)).toHaveText(String(savedAmount));
  await expect(markChecked(page, product)).toBeVisible();
  await expect(
    page.getByRole('button', { exact: true, name: 'Checkout' }),
  ).toBeDisabled();
  const persisted = await listDetail(page, listId);
  expect(persisted.id).toBe(listId);
  expect(persisted.items).toMatchObject([
    {
      amount: savedAmount,
      checked: false,
      id: itemId,
      productName: product.name,
    },
  ]);
}

test('verify the IdeaPad release through the browser', async ({ browser }) => {
  const phase = setting('PHASE');
  if (phase === 'capture') {
    await test.step('Capture serving session and named Shopping List', () =>
      withPage(browser, captureServingSession));
    return;
  }

  const capture = await loadCapture();
  if (!capture) throw new Error('The saved browser capture is missing.');
  expect(capture.attempt).toBe(setting('ATTEMPT'));
  expect(capture.origin).toBe(setting('ORIGIN'));
  if (phase === 'candidate') {
    await test.step('Verify the pre-cutover session and saved Shopping List', () =>
      withPage(
        browser,
        async page => {
          await open(page, shoppingLink(capture.listId));
          await verifyContinuity(page, capture, 'field-notes');
        },
        capture.storage,
      ));
    await test.step('Verify signed-out routes and both sign-in destinations', () =>
      signedOutCandidate(browser, capture));
    await test.step('Search, add, edit and submit checkout', () =>
      withPage(
        browser,
        async page => {
          await open(page, shoppingLink(capture.listId));
          await checkout(page, capture);
        },
        capture.storage,
      ));
  } else if (phase === 'recovery') {
    await test.step('Verify restored sign-in, Catalogue and saved Shopping List', () =>
      withPage(browser, async page => {
        await open(page, '/shopping');
        await signIn(
          page,
          capture.frontend,
          capture.frontend === 'legacy' ? '/markets' : '/shopping',
        );
        await open(page, catalogueLink());
        await expect(
          page.getByPlaceholder(catalogueSearchPlaceholder),
        ).toHaveValue(setting('QUERY'));
        const heading =
          capture.frontend === 'legacy' ? 'All markets' : 'Catalogue';
        await expect(
          page.getByRole('heading', { exact: true, name: heading }),
        ).toBeVisible();
        await expect(
          page
            .getByRole('heading', { exact: true, name: capture.product.name })
            .first(),
        ).toBeVisible();
        await open(page, shoppingLink(capture.listId));
        await verifyContinuity(page, capture, capture.frontend);
      }));
  } else {
    throw new Error('Unknown release browser phase.');
  }
});
