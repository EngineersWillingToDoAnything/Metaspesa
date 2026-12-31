/* eslint-disable @typescript-eslint/no-magic-numbers */
import { expect, test } from '@playwright/test';

import { registerAndLogin } from './e2e-helpers';

const viewports = [
  { height: 844, width: 390 },
  { height: 900, width: 1440 },
];

for (const viewport of viewports) {
  test(`browses and searches the seeded Catalogue at ${viewport.width}px`, async ({
    page,
  }) => {
    await page.setViewportSize(viewport);
    await registerAndLogin(page);
    await page.goto('/markets?query=Integration');
    await expect(page.getByRole('article').getByRole('heading')).toHaveText([
      'Integration Bread',
      'Integration Milk 1L',
      'Integration Pasta',
    ]);

    await page.goto(
      '/markets?query=Integration+Milk&brand=Old&marketId=1&sort=priceAsc',
    );

    await expect(page).toHaveURL(/\/markets\?query=Integration\+Milk$/);
    await expect(
      page.getByRole('heading', { name: 'Catalogue' }),
    ).toBeVisible();
    const search = page.getByRole('searchbox', {
      name: 'Search products or brands',
    });
    await expect(search).toHaveValue('Integration Milk');
    const milk = page
      .getByRole('article')
      .filter({ hasText: 'Integration Milk 1L' });
    await expect(milk.getByText('Integration Market A')).toBeVisible();
    await expect(milk.getByText('1000 ml')).toBeVisible();
    await expect(milk.getByText('€1.25', { exact: true })).toBeVisible();
    await expect(milk.getByText('€1.25/L', { exact: true })).toBeVisible();

    await search.fill('Integration Bread');
    await expect(page).toHaveURL(/\/markets\?query=Integration\+Bread$/);
    await expect(
      page.getByRole('heading', { name: /Integration Bread/ }),
    ).toBeVisible();
    await expect(search).toBeFocused();

    await page.goBack();
    await expect(search).toHaveValue('Integration Milk');
    await expect(milk).toBeVisible();

    await search.fill('no-matching-product-337');
    await expect(page.getByText('No products found')).toBeVisible();

    await search.clear();
    await expect(page).toHaveURL(/\/markets$/);
    await expect(milk).toBeVisible();
  });
}

test('intersects Brand search with the selected Market and compares pack and unit prices', async ({
  page,
}) => {
  await registerAndLogin(page);
  const search = page.getByRole('searchbox');
  await search.fill('  hArVeSt %_  ');
  const results = page.getByRole('article');
  await expect(results.getByRole('heading')).toHaveText([
    'Harvest %_ Oats',
    'Harvest %_ Oats',
    'Rolled Oats',
  ]);
  const volume = results.filter({ hasText: 'Integration Market B' });
  await expect(volume.getByText('500 ml')).toBeVisible();
  await expect(volume.getByText('€1.20', { exact: true })).toBeVisible();
  await expect(volume.getByText('€2.40/L')).toBeVisible();

  const market = page.getByRole('combobox', { exact: true, name: 'Market' });
  await market.selectOption({ label: 'Integration Market A' });
  await expect(results.getByRole('heading')).toHaveText([
    'Harvest %_ Oats',
    'Rolled Oats',
  ]);
  const mass = results.filter({ hasText: 'Rolled Oats' });
  await expect(mass.getByText('500 g')).toBeVisible();
  await expect(mass.getByText('€2.40', { exact: true })).toBeVisible();
  await expect(mass.getByText('€4.80/kg')).toBeVisible();
  await page.reload();
  await expect(market.locator('option:checked')).toHaveText(
    'Integration Market A',
  );
  await expect(mass).toBeVisible();

  const missingMarket = new URL(page.url());
  missingMarket.searchParams.set('market', crypto.randomUUID());
  await page.goto(missingMarket.href);
  await expect(market.locator('option:checked')).toHaveText('All markets');
  await expect(results).toHaveCount(3);
});

test('appends real Catalogue pages and resets after changing either filter', async ({
  page,
}) => {
  await registerAndLogin(page);
  await page.goto('/markets?query=Catalogue+Paging');
  const search = page.getByRole('searchbox');
  const results = page.getByRole('article');
  const next = page.getByRole('button', { name: 'Load more' });
  await expect(results).toHaveCount(24);
  await next.scrollIntoViewIfNeeded();
  await expect(results).toHaveCount(25);
  await expect(results.last().getByRole('heading')).toHaveText('Paging 25');

  const market = page.getByRole('combobox', { exact: true, name: 'Market' });
  await market.selectOption({ label: 'Integration Market A' });
  await expect(results).toHaveCount(24);
  await expect(results.last().getByRole('heading')).toHaveText('Paging 24');

  await market.selectOption({ label: 'All markets' });
  await results
    .getByRole('heading', { name: 'Paging 24' })
    .scrollIntoViewIfNeeded();
  await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight));
  await expect(results).toHaveCount(25);
  await search.fill('Paging 25');
  await expect(results.getByRole('heading')).toHaveText(['Paging 25']);
});
