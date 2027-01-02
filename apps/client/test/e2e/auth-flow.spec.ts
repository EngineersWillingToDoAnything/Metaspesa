import { expect, test, type Page } from '@playwright/test';

import {
  password,
  registerShopper,
  signInShopper,
  submitLogin,
  uniqueUsername,
} from './e2e-helpers';

async function prepareListCreation(page: Page, mobile = false) {
  await expect(
    page.getByRole('heading', { name: 'No shopping lists yet' }),
  ).toBeVisible();
  if (mobile) {
    await page.getByRole('button', { name: /^Switch shopping list:/ }).click();
  }
  await page.getByRole('button', { name: 'Create shopping list' }).click();
  const dialog = page.getByRole('dialog', { name: 'New list' });
  await dialog.getByRole('textbox', { name: 'List name' }).fill('Groceries');
  return dialog.getByRole('button', { name: 'Create list' });
}

test.describe('auth e2e', () => {
  test('signed-out Catalogue links discard obsolete filters', async ({
    page,
  }) => {
    await page.goto(
      '/markets?query=milk%20%26%20honey&brand=Old&marketId=1&sort=priceAsc',
    );

    await expect(page).toHaveURL(
      url =>
        url.pathname === '/auth/login' &&
        url.searchParams.get('next') === '/markets?query=milk+%26+honey',
    );
    await expect(
      page.getByRole('heading', { name: 'Welcome back' }),
    ).toBeVisible();
  });

  test('registration requires a matching password and resumes Catalogue after sign-in', async ({
    page,
    context,
  }) => {
    const username = uniqueUsername('register_user');
    await page.goto('/markets?query=Integration+Milk');
    await page.getByRole('link', { name: 'Create account' }).click();
    await expect(
      page.getByRole('heading', { name: 'Create account' }),
    ).toBeVisible();
    const name = page.getByRole('textbox', { exact: true, name: 'Name' });
    await expect(name).toHaveAttribute('required', '');
    await page.getByLabel('Username', { exact: true }).fill(username);
    await page.getByLabel('Password', { exact: true }).fill(password);
    await page
      .getByLabel('Confirm Password', { exact: true })
      .fill('DifferentPass1!');
    await page.getByRole('button', { name: 'Create account' }).click();
    await expect(
      page.getByRole('heading', { name: 'Create account' }),
    ).toBeVisible();
    await name.fill('Alex Lee');
    await page.getByRole('button', { name: 'Create account' }).click();
    await expect(page.getByRole('main').getByRole('alert')).toHaveText(
      'Passwords do not match.',
    );

    await page.getByLabel('Confirm Password', { exact: true }).fill(password);
    await page.getByRole('button', { name: 'Create account' }).click();
    await expect(page).toHaveURL(/\/auth\/login\?next=/);
    await submitLogin(page, username);
    await expect(page).toHaveURL(/\/markets\?query=Integration\+Milk$/);
    await expect(page.getByText('Alex Lee', { exact: true })).toBeVisible();
    await expect(
      page.getByRole('searchbox', { name: 'Search products or brands' }),
    ).toHaveValue('Integration Milk');
    expect(await context.cookies()).toContainEqual(
      expect.objectContaining({
        httpOnly: true,
        name: 'metaspesa_session',
        path: '/',
      }),
    );
  });

  test('a Shopper edits their display name from the mobile header and it survives reload', async ({
    page,
  }) => {
    const username = uniqueUsername('profile');
    await registerShopper(page, username);
    await submitLogin(page, username);
    await page.setViewportSize({ height: 844, width: 390 });
    const edit = page.getByRole('button', { name: 'Edit display name' });
    await edit.click();
    const editor = page.getByRole('dialog', { name: 'Edit name' });
    await expect(
      editor.getByText(`@${username}`, { exact: true }),
    ).toBeVisible();
    const displayName = editor.getByRole('textbox', { name: 'Display name' });
    await expect(displayName).toHaveValue('Alex Lee');
    await displayName.fill('   ');
    await expect(editor.getByRole('button', { name: 'Done' })).toBeHidden();
    await displayName.fill('Market Shopper');
    await editor.getByRole('button', { name: 'Done' }).click();
    await expect(editor).toBeHidden();
    await page.reload();
    await edit.click();
    await expect(displayName).toHaveValue('Market Shopper');
  });

  test(
    'sign-out clears the shared browser session and leaves a separate browser signed in',
    { tag: '@identity-smoke' },
    async ({ page, context, browser, baseURL }) => {
      const unauthorized = 401;
      const username = uniqueUsername('signout');
      await registerShopper(page, username);
      await submitLogin(page, username);
      await expect(page).toHaveURL(/\/markets$/);

      const otherTab = await context.newPage();
      await otherTab.goto('/markets');
      await expect(
        otherTab.getByRole('button', { name: 'Sign out' }),
      ).toBeVisible();

      const separate = await browser.newContext({ baseURL });
      try {
        const separatePage = await separate.newPage();
        await signInShopper(separatePage, username);
        await expect(separatePage).toHaveURL(/\/markets$/);

        const signOutResponse = page.waitForResponse(
          response =>
            response.request().method() === 'DELETE' &&
            response.url().endsWith('/auth/sessions/current'),
        );
        await page.getByRole('button', { name: 'Sign out' }).click();
        const sessionResponse = await signOutResponse;
        const profileUrl = new URL('../profile', sessionResponse.url());
        const expectedApiOrigin = process.env.PLAYWRIGHT_API_ORIGIN;
        if (expectedApiOrigin) {
          expect(profileUrl.origin).toBe(expectedApiOrigin);
        }
        await expect(
          page.getByRole('heading', { name: 'Welcome back' }),
        ).toBeVisible();
        expect(
          (await context.cookies()).find(
            cookie => cookie.name === 'metaspesa_session',
          ),
        ).toBeUndefined();
        expect((await otherTab.request.get(profileUrl.href)).status()).toBe(
          unauthorized,
        );
        await otherTab.reload();
        await expect(
          otherTab.getByRole('heading', { name: 'Welcome back' }),
        ).toBeVisible();

        await separatePage.reload();
        await expect(separatePage).toHaveURL(/\/markets$/);
        await expect(
          separatePage.getByRole('button', { name: 'Sign out' }),
        ).toBeVisible();
      } finally {
        await separate.close();
      }
    },
  );

  test('a returning Shopper resumes a Catalogue query', async ({ page }) => {
    const username = uniqueUsername('catalogue_user');
    await registerShopper(page, username);
    await page.goto('/markets?query=Integration+Bread&sort=priceAsc');
    await submitLogin(page, username);

    await expect(page).toHaveURL(/\/markets\?query=Integration\+Bread$/);
    await expect(
      page.getByRole('searchbox', { name: 'Search products or brands' }),
    ).toHaveValue('Integration Bread');
  });

  test('sign-in resumes a saved Shopping List by ID', async ({ page }) => {
    const username = uniqueUsername('shopping_user');
    await registerShopper(page, username);
    const sessionRequest = page.waitForRequest(request =>
      request.url().endsWith('/auth/sessions'),
    );
    await submitLogin(page, username);
    const apiUrl = new URL('../shopping-lists', (await sessionRequest).url());
    await expect(page).toHaveURL(/\/markets$/);
    if (process.env.NEXT_PUBLIC_REST_API_URL?.startsWith('/')) {
      expect(apiUrl.origin).toBe(new URL(page.url()).origin);
    }

    const listName = 'Weekend groceries';
    const list = await page.request.post(apiUrl.href, {
      data: { color: 'green', icon: 'cart', name: listName },
      headers: { Origin: new URL(page.url()).origin },
    });
    expect(list.ok()).toBe(true);
    const { id } = (await list.json()) as { id: string };
    const destination = `/shopping?listId=${id}`;

    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page).toHaveURL(/\/auth\/login$/);
    await page.goto(destination);
    await submitLogin(page, username);

    await expect(page).toHaveURL(
      url => url.pathname + url.search === destination,
    );
    await expect(page.getByRole('heading', { name: listName })).toBeVisible();
    await page.reload();
    await expect(page.getByRole('heading', { name: listName })).toBeVisible();
  });

  test('a Shopping link survives switching between registration and sign-in', async ({
    page,
  }) => {
    const destination = `/shopping?listId=${crypto.randomUUID()}`;
    const username = uniqueUsername('shopping_register');
    await page.goto(destination);
    await page.getByRole('link', { name: 'Create account' }).click();
    await expect(page).toHaveURL(url => url.pathname === '/auth/register');
    await page.getByRole('link', { name: 'Sign in' }).click();
    await expect(page).toHaveURL(
      url =>
        url.pathname === '/auth/login' &&
        url.searchParams.get('next') === destination,
    );
    await page.getByRole('link', { name: 'Create account' }).click();
    await expect(page).toHaveURL(
      url =>
        url.pathname === '/auth/register' &&
        url.searchParams.get('next') === destination,
    );
    await registerShopper(page, username, false);
    await submitLogin(page, username);

    await expect(page).toHaveURL(
      url => url.pathname + url.search === destination,
    );
    await expect(
      page.getByRole('heading', { name: 'No shopping lists yet' }),
    ).toBeVisible();
  });

  test('sign-in falls back to Catalogue for an untrusted destination', async ({
    page,
  }) => {
    const username = uniqueUsername('allowlist_user');
    await registerShopper(page, username);
    await page.goto('/auth/login?next=%2F%2Fexample.com%2Fshopping');
    await submitLogin(page, username);

    await expect(page).toHaveURL(
      url =>
        url.hostname !== 'example.com' &&
        url.pathname === '/markets' &&
        !url.search,
    );
  });

  test('server-side 401 sends a stale session to a usable sign-in page', async ({
    page,
    context,
    baseURL,
  }) => {
    const username = uniqueUsername('stale_user');
    await registerShopper(page, username);
    await context.addCookies([
      {
        httpOnly: true,
        name: 'metaspesa_session',
        url: baseURL!,
        value: 'expired-session',
      },
    ]);

    await page.goto('/markets?query=milk');
    await expect(page).toHaveURL(
      url =>
        url.pathname === '/auth/login' &&
        url.searchParams.get('next') === '/markets?query=milk',
    );
    await submitLogin(page, username);
    await expect(page).toHaveURL(/\/markets\?query=milk$/);
  });

  test('browser-side 401 returns to sign-in and resumes Shopping on mobile', async ({
    page,
    context,
    baseURL,
  }) => {
    const username = uniqueUsername('mobile_user');
    await page.setViewportSize({ height: 844, width: 390 });
    await registerShopper(page, username);
    await signInShopper(page, username);
    const navigation = page.getByRole('navigation', {
      name: 'Main navigation',
    });
    await navigation.getByRole('link', { name: 'Shopping' }).click();
    const createList = await prepareListCreation(page, true);
    await expect(createList).toBeVisible();

    await context.addCookies([
      {
        httpOnly: true,
        name: 'metaspesa_session',
        url: baseURL!,
        value: 'expired-session',
      },
    ]);
    await createList.click();
    await expect(page).toHaveURL(
      url =>
        url.pathname === '/auth/login' &&
        url.searchParams.get('next') === '/shopping',
    );
    await submitLogin(page, username);
    await expect(
      navigation.getByRole('link', { name: 'Shopping' }),
    ).toHaveAttribute('aria-current', 'page');
    await expect(
      page.getByRole('button', { name: /^Switch shopping list:/ }),
    ).toBeVisible();
  });

  for (const navigate of [false, true]) {
    const activePage = navigate ? 'Catalogue' : 'Shopping';
    test(`an earlier Shopping 401 leaves ${activePage} active after sign-in in another tab`, async ({
      context,
      page,
      baseURL,
    }) => {
      const username = uniqueUsername('renewed_shopper');
      await registerShopper(page, username);
      await signInShopper(page, username);
      const navigation = page.getByRole('navigation', {
        name: 'Main navigation',
      });
      await navigation.getByRole('link', { name: 'Shopping' }).click();
      const createList = await prepareListCreation(page);
      await expect(createList).toBeVisible();

      const unauthorized = 401;
      const rejected = Promise.withResolvers<number>();
      const release = Promise.withResolvers<void>();
      const rejectionTitle = 'The earlier Shopping request was rejected.';
      await page.route('**/api/v1/shopping-lists', async route => {
        if (route.request().method() !== 'POST') {
          await route.fallback();
          return;
        }
        try {
          const response = await route.fetch();
          rejected.resolve(response.status());
          await release.promise;
          await route.fulfill({ json: { title: rejectionTitle }, response });
        } catch (error) {
          rejected.reject(error);
          throw error;
        }
      });

      try {
        await context.addCookies([
          {
            httpOnly: true,
            name: 'metaspesa_session',
            url: baseURL!,
            value: 'expired-session',
          },
        ]);
        await createList.click();
        await expect(rejected.promise).resolves.toBe(unauthorized);

        const otherTab = await context.newPage();
        await signInShopper(otherTab, username);
        await expect(otherTab).toHaveURL(/\/markets$/);
        await otherTab.close();
        if (navigate) {
          await navigation
            .getByRole('link', { name: activePage })
            .evaluate(link => (link as HTMLElement).click());
          await expect(
            page.getByRole('heading', { name: activePage }),
          ).toBeVisible();
        }
      } finally {
        release.resolve();
      }

      await expect(page.getByText(rejectionTitle)).toBeVisible();
      await expect(
        navigation.getByRole('link', { name: activePage }),
      ).toHaveAttribute('aria-current', 'page');
    });
  }

  for (const renewSession of [false, true]) {
    const outcome = renewSession
      ? 'another tab signs in'
      : 'the confirmation stalls';
    test(`Shopping stays usable when ${outcome} during session recovery`, async ({
      context,
      page,
      baseURL,
    }) => {
      const username = uniqueUsername('confirm_session');
      await registerShopper(page, username);
      await signInShopper(page, username);
      const otherTab = renewSession ? await context.newPage() : undefined;
      if (otherTab) await otherTab.goto('/auth/login');
      const navigation = page.getByRole('navigation', {
        name: 'Main navigation',
      });
      await navigation.getByRole('link', { name: 'Shopping' }).click();
      const createList = await prepareListCreation(page);
      await expect(createList).toBeVisible();
      await context.addCookies([
        {
          httpOnly: true,
          name: 'metaspesa_session',
          url: baseURL!,
          value: 'expired-session',
        },
      ]);

      const unauthorized = 401;
      const confirming = Promise.withResolvers<number>();
      const release = Promise.withResolvers<void>();
      await page.route('**/api/v1/shopping-lists', async route => {
        if (route.request().method() !== 'GET') {
          await route.fallback();
          return;
        }

        try {
          const response = await route.fetch();
          confirming.resolve(response.status());
          await release.promise;
          await route.fulfill({ response }).catch(() => undefined);
        } catch (error) {
          confirming.reject(error);
          throw error;
        }
      });

      try {
        await createList.click();
        await expect(confirming.promise).resolves.toBe(unauthorized);
        if (otherTab) {
          await submitLogin(otherTab, username);
          await expect(otherTab).toHaveURL(/\/markets$/);
          const confirmationResponse = page.waitForResponse(
            response =>
              response.url().endsWith('/api/v1/shopping-lists') &&
              response.request().method() === 'GET' &&
              response.status() === unauthorized,
          );
          release.resolve();
          await confirmationResponse;
          await otherTab.close();
        }
        await expect(
          page.getByText('Shopping request failed (401).'),
        ).toBeVisible();
        await expect(createList).toBeEnabled();
        await expect(page).toHaveURL(/\/shopping$/);
      } finally {
        release.resolve();
      }
    });
  }
});
