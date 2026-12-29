import { expect, test } from '@playwright/test';

import { registerAndLogin, signInShopper } from './e2e-helpers';

const forbidden = 403;
const unauthorized = 401;

test('a Catalog Admin registers Markets and Brands and can retry a registry read', async ({
  page,
}) => {
  const suffix = crypto.randomUUID();
  const market = `Field Notes Market ${suffix}`;
  const brand = `Field Notes Brand ${suffix}`;
  const logoUrl = 'https://example.com/original.png';

  await signInShopper(page, 'integration_catalog_admin');
  await page.getByRole('link', { name: 'Administration' }).click();
  await expect(page).toHaveURL(/\/administration$/);
  const registry = page.getByRole('region', { name: 'Registered markets' });
  await expect(registry.getByText('Integration Market A')).toBeVisible();

  let marketWrites = 0;
  let failNextRead = true;
  await page.route('**/api/v1/shopping-lists', route =>
    route.fulfill({ status: unauthorized }),
  );
  await page.route('**/api/v1/markets', async route => {
    if (route.request().method() === 'POST') marketWrites++;
    if (route.request().method() === 'GET' && failNextRead) {
      failNextRead = false;
      await route.fulfill({ status: unauthorized });
      return;
    }
    await route.continue();
  });

  await page.getByRole('button', { name: 'Register market' }).click();
  await expect(page.getByText('Market name is required.')).toBeVisible();
  await page.getByLabel('Market name').fill(market);
  await page.getByLabel('Logo URL').fill('invalid-url');
  await page.getByRole('button', { name: 'Register market' }).click();
  await expect(page.getByText('Enter an absolute logo URL.')).toBeVisible();
  await page.getByLabel('Logo URL').fill(logoUrl);
  await page.getByRole('button', { name: 'Register market' }).click();
  await expect(
    page.getByRole('status').filter({ hasText: 'Market registered' }),
  ).toBeVisible();
  await registry.getByRole('button', { name: 'Retry registry' }).click();
  await expect(registry.getByText(market, { exact: true })).toBeVisible();
  await expect(
    page.getByText('Market registered', { exact: true }),
  ).toBeVisible();
  expect(marketWrites).toBe(1);

  await page.getByLabel('Market name').fill(market.toUpperCase());
  await page.getByLabel('Logo URL').fill('https://example.com/replacement.png');
  await page.getByRole('button', { name: 'Register market' }).click();
  await expect(
    page.getByText('Already registered', { exact: true }),
  ).toBeVisible();
  const markets = await page.request.get('/api/v1/markets');
  expect(markets.ok()).toBe(true);
  expect(
    (await markets.json()).items.filter(
      (item: { name: string }) =>
        item.name.toLowerCase() === market.toLowerCase(),
    ),
  ).toEqual([expect.objectContaining({ logoUrl, name: market })]);

  await page.getByRole('button', { exact: true, name: 'Brands' }).click();
  const brandResults = page.getByRole('region', {
    name: 'Brand registration results',
  });
  await page.getByRole('button', { name: 'Register brand' }).click();
  await expect(page.getByText('Brand name is required.')).toBeVisible();
  await page.getByLabel('Brand name').fill(brand);
  await page.getByRole('button', { name: 'Register brand' }).click();
  await expect(
    brandResults.getByText('Brand registered', { exact: true }),
  ).toBeVisible();
  await page.getByLabel('Brand name').fill(brand.toUpperCase());
  await page.getByRole('button', { name: 'Register brand' }).click();
  await expect(
    brandResults.getByText('Already registered', { exact: true }),
  ).toBeVisible();

  await page.goto('/administration');
  await expect(
    page.getByRole('heading', { name: 'Register markets' }),
  ).toBeVisible();
});

test('a signed-in Shopper is denied Administration and cannot register either entity', async ({
  page,
}) => {
  await registerAndLogin(page);
  await page.goto('/administration');
  await expect(
    page.getByText('Catalog Admin access is required.'),
  ).toBeVisible();
  await expect(page.getByRole('link', { name: 'Administration' })).toHaveCount(
    0,
  );
  await expect(
    page.getByRole('button', { name: 'Register market' }),
  ).toHaveCount(0);

  for (const entity of ['markets', 'brands']) {
    const response = await page.request.post(`/api/v1/${entity}`, {
      data: { name: `Forbidden ${entity} ${crypto.randomUUID()}` },
      headers: { Origin: new URL(page.url()).origin },
    });
    expect(response.status()).toBe(forbidden);
  }
});

test('a malformed session cannot open Administration', async ({
  page,
}) => {
  await signInShopper(page, 'integration_catalog_admin');
  await expect(
    page.getByRole('link', { name: 'Administration' }),
  ).toBeVisible();
  await page.context().addCookies([
    {
      name: 'metaspesa_session',
      url: new URL(page.url()).origin,
      value: 'invalid-session',
    },
  ]);

  await page.goto('/administration');
  await expect(page).toHaveURL(/\/auth\/login\?next=%2Fadministration$/);
  await expect(page.getByRole('link', { name: 'Administration' })).toHaveCount(
    0,
  );
  await expect(
    page.getByRole('button', { name: 'Register market' }),
  ).toHaveCount(0);
});
