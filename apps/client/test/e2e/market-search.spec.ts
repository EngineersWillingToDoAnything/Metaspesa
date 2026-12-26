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
    const search = page.getByRole('searchbox', { name: 'Search products' });
    await expect(search).toHaveValue('Integration Milk');
    const milk = page
      .getByRole('article')
      .filter({ hasText: 'Integration Milk 1L' });
    await expect(milk.getByText('Integration Market A')).toBeVisible();
    await expect(milk.getByText('1000 ml')).toBeVisible();
    await expect(milk.getByText('€1.25', { exact: true })).toBeVisible();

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
