import { expect, test } from '@playwright/test';

import { registerAndLogin } from './e2e-helpers';

test.describe('page smoke e2e', () => {
  for (const route of ['/markets', '/shopping', '/evolution']) {
    test(`${route} requires sign-in`, async ({ page }) => {
      await page.goto(route);

      await expect(page).toHaveURL(
        url =>
          url.pathname === '/auth/login' &&
          url.searchParams.get('next') === route,
      );
      await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
    });
  }

  test('root redirects to Catalogue and protected routes are excluded from crawling', async ({
    request,
  }) => {
    const root = await request.get('/', { maxRedirects: 0 });
    expect(root.headers().location).toBe('/markets');

    const robots = await (await request.get('/robots.txt')).text();
    const sitemap = await (await request.get('/sitemap.xml')).text();
    for (const route of ['/markets', '/shopping', '/evolution', '/auth']) {
      expect(robots).toContain(`Disallow: ${route}`);
      expect(sitemap).not.toContain(route);
    }
  });

  test('desktop shell links to authenticated pages', async ({ page }) => {
    await registerAndLogin(page);
    const navigation = page.getByRole('navigation', {
      name: 'Main navigation',
    });
    await expect(navigation.getByRole('link')).toHaveText([
      'Shopping',
      'Catalogue',
      'Price evolution',
    ]);
    await expect(
      navigation.getByRole('link', { name: 'Catalogue' }),
    ).toHaveAttribute('aria-current', 'page');
    await expect(
      page.getByRole('heading', { name: 'Catalogue' }),
    ).toBeVisible();

    await navigation.getByRole('link', { name: 'Price evolution' }).click();
    await expect(
      page.getByRole('heading', { name: /price & volume trend/i }),
    ).toBeVisible();
    await expect(
      navigation.getByRole('link', { name: 'Price evolution' }),
    ).toHaveAttribute('aria-current', 'page');
  });
});
