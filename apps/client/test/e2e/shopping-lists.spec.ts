import { expect, test, type Page } from '@playwright/test';

import {
  breadName,
  createShoppingList,
  milkName,
  registerAndLogin,
  seedShoppingList,
} from './e2e-helpers';

test('Shopping discovers a newly accessible list on in-app navigation', async ({
  page,
}) => {
  // Arrange
  await registerAndLogin(page);
  const name = 'Newly accessible list';
  await createShoppingList(page, name);

  // Act
  await page
    .getByRole('navigation', { name: 'Main navigation' })
    .getByRole('link', { exact: true, name: 'Shopping' })
    .click();

  // Assert
  await expect(page.getByRole('heading', { exact: true, name })).toBeVisible();
});

async function showListChoices(page: Page, mobile: boolean) {
  if (!mobile) return page.getByRole('navigation', { name: 'My lists' });

  await page.getByRole('button', { name: /^Switch shopping list:/ }).click();
  return page.getByRole('navigation', { name: 'List choices' });
}

async function createList(
  page: Page,
  name: string,
  mobile: boolean,
  appearance?: { icon: string; color: string },
) {
  const previousListId = new URL(page.url()).searchParams.get('listId');
  const choices = await showListChoices(page, mobile);
  await choices.getByRole('button', { name: 'Create shopping list' }).click();
  const editor = page.getByRole('dialog', { name: 'New list' });
  await editor.getByRole('textbox', { name: 'List name' }).fill(`  ${name}  `);
  if (appearance) {
    await editor.getByRole('radio', { name: appearance.icon }).check();
    await editor.getByRole('radio', { name: appearance.color }).check();
  }
  await editor.getByRole('button', { name: 'Create list' }).click();
  await expect(page).toHaveURL(url => {
    const id = url.searchParams.get('listId');
    return Boolean(id && id !== previousListId);
  });
  await expect(page.getByRole('heading', { exact: true, name })).toBeVisible();

  const listId = new URL(page.url()).searchParams.get('listId');
  if (!listId) throw new Error('The shopping list URL has no list ID.');
  return listId;
}

async function switchList(page: Page, name: string, mobile: boolean) {
  const choices = await showListChoices(page, mobile);
  await choices.getByRole('link', { exact: true, name }).click();
}

const viewports = [
  { height: 900, name: 'desktop', width: 1440 },
  { height: 844, name: 'mobile', width: 390 },
];

const checkoutAcceptedStatus = 202;
const desktopSummaryBottom = 15;
const mobileSummaryBottom = 67;

for (const { height, name, width } of viewports) {
  test(`a Shopper can submit checkout on ${name}`, async ({
    page,
  }, testInfo) => {
    await page.setViewportSize({ height, width });
    await registerAndLogin(page);
    const listId = await seedShoppingList(page);
    await page.goto(`/shopping?listId=${listId}`);
    const milk = page.getByRole('article', { name: milkName });
    const markChecked = milk.getByRole('button', {
      name: `Mark ${milkName} as checked`,
    });
    const checkoutAction = page.getByRole('button', {
      exact: true,
      name: 'Checkout',
    });
    await expect(checkoutAction).toBeDisabled();
    const summary = page.getByRole('region', { name: 'Shopping summary' });
    const summaryBox = await summary.boundingBox();
    if (!summaryBox) throw new Error('The shopping summary is not visible.');
    const bottomOffset =
      name === 'mobile' ? mobileSummaryBottom : desktopSummaryBottom;
    expect(height - summaryBox.y - summaryBox.height).toBeCloseTo(
      bottomOffset,
      0,
    );

    await markChecked.click();
    await expect(checkoutAction).toBeEnabled();
    await page.screenshot({
      path: testInfo.outputPath('shopping-summary.png'),
    });
    await page.goto('/markets');
    const catalogueCheckout = page.getByRole('link', {
      exact: true,
      name: 'Checkout',
    });
    await expect(catalogueCheckout).toBeVisible();
    await page.screenshot({
      path: testInfo.outputPath('catalogue-checkout.png'),
    });
    await catalogueCheckout.click();
    await expect(page.getByRole('heading', { name: 'Checkout' })).toBeVisible();
    const preview = page.getByRole('region', { name: 'Checked items' });
    await expect(preview.getByText(milkName)).toBeVisible();
    await expect(preview.getByText(breadName)).toHaveCount(0);
    await expect(preview.getByText('2 × €1.25')).toBeVisible();
    await page.screenshot({
      path: testInfo.outputPath('shopping-checkout.png'),
    });

    const checkout = page.waitForResponse(
      response =>
        new URL(response.url()).pathname ===
          `/api/v1/shopping-lists/${listId}/checkouts` &&
        response.request().method() === 'POST',
    );
    await page.getByRole('button', { name: 'Confirm' }).click();
    expect((await checkout).status()).toBe(checkoutAcceptedStatus);
    await expect(
      page.getByText('Checkout submitted', { exact: true }),
    ).toBeVisible();

    const checkPersistedList = async () => {
      await expect(page).toHaveURL(
        url => url.searchParams.get('listId') === listId,
      );
      await expect(
        page.getByRole('heading', { name: 'Groceries' }),
      ).toBeVisible();
      await expect(page.getByText('0 of 2 checked')).toBeVisible();
      await expect(markChecked).toBeEnabled();
      await expect(checkoutAction).toBeDisabled();
      await expect(
        milk.getByRole('group', { name: `Package count for ${milkName}` }),
      ).toHaveText('2');
      const bread = page.getByRole('article', { name: breadName });
      await expect(
        bread.getByRole('group', { name: `Package count for ${breadName}` }),
      ).toHaveText('1');
    };
    await checkPersistedList();
    await page.reload();
    await checkPersistedList();
  });

  test(`a Shopper can edit persisted Shopping Items on ${name}`, async ({
    page,
  }, testInfo) => {
    await page.setViewportSize({ height, width });
    await registerAndLogin(page);
    const listId = await seedShoppingList(page);
    await page.goto(`/shopping?listId=${listId}`);
    const milk = page.getByRole('article', { name: milkName });
    const packages = milk.getByRole('group', {
      name: `Package count for ${milkName}`,
    });
    const increase = milk.getByRole('button', { name: `Increase ${milkName}` });
    const decrease = milk.getByRole('button', { name: `Decrease ${milkName}` });
    const check = milk.getByRole('button', {
      name: `Mark ${milkName} as checked`,
    });
    const uncheck = milk.getByRole('button', {
      name: `Mark ${milkName} as unchecked`,
    });

    await expect(
      milk.getByText('1000 ml · Integration Market A'),
    ).toBeVisible();
    await expect(packages.getByText('2', { exact: true })).toBeVisible();
    await expect(page.getByText('0 of 2 checked')).toBeVisible();
    await increase.click();
    await expect(packages.getByText('3', { exact: true })).toBeVisible();
    await expect(milk.getByText('€3.75')).toBeVisible();
    await check.click();
    await expect(uncheck).toBeEnabled();

    await page.reload();
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === listId,
    );
    await expect(packages.getByText('3', { exact: true })).toBeVisible();
    await expect(page.getByText('1 of 2 checked')).toBeVisible();
    await expect(
      page.getByText('Checked estimate').locator('..'),
    ).toContainText('€3.75');
    await page.screenshot({ path: testInfo.outputPath('shopping-detail.png') });

    await decrease.click();
    await expect(packages.getByText('2', { exact: true })).toBeVisible();
    await uncheck.click();
    await expect(check).toBeEnabled();
    await page.reload();
    await expect(check).toBeVisible();
    await expect(packages.getByText('2', { exact: true })).toBeVisible();

    await milk.getByRole('button', { name: `Remove ${milkName}` }).click();
    await page
      .getByRole('group', { name: `Remove ${milkName}?` })
      .getByRole('button', { exact: true, name: 'Remove' })
      .click();
    await expect(page.getByRole('status')).toContainText(
      `${milkName} deleted.`,
    );
    await page.reload();
    await expect(milk).toHaveCount(0);
    await expect(page.getByRole('article', { name: breadName })).toBeVisible();
  });
}

test('checkout stays disabled when returning to a list that is still submitting', async ({
  page,
}) => {
  await registerAndLogin(page);
  const listId = await seedShoppingList(page);
  await page.goto(`/shopping?listId=${listId}`);
  await page
    .getByRole('button', { name: `Mark ${milkName} as checked` })
    .click();
  await page.getByRole('button', { exact: true, name: 'Checkout' }).click();

  const started = Promise.withResolvers<void>();
  const release = Promise.withResolvers<void>();
  await page.route(`**/shopping-lists/${listId}/checkouts`, async route => {
    started.resolve();
    await release.promise;
    await route.continue();
  });

  try {
    await page.getByRole('button', { name: 'Confirm' }).click();
    await started.promise;
    await page
      .getByRole('navigation', { name: 'Main navigation' })
      .getByRole('link', { name: 'Catalogue' })
      .click();
    const picker = page.getByRole('complementary', {
      name: 'Add to shopping list',
    });
    await expect(
      picker.getByRole('button', { name: 'Checkout' }),
    ).toBeDisabled();
    await page
      .getByRole('navigation', { name: 'My lists' })
      .getByRole('link', { name: 'Groceries' })
      .click();
    await expect(
      page.getByRole('button', { exact: true, name: 'Checkout' }),
    ).toBeDisabled();
  } finally {
    release.resolve();
  }
  await expect(
    page.getByText('Checkout submitted', { exact: true }),
  ).toBeVisible();
  await expect(page.getByText('0 of 2 checked')).toBeVisible();
});

for (const { height, name: viewportName, width } of viewports) {
  test(`a Shopper can create, switch and rename lists on ${viewportName}`, async ({
    page,
  }) => {
    const mobile = viewportName === 'mobile';
    await page.setViewportSize({ height, width });
    await registerAndLogin(page);
    if (mobile) await page.goto('/shopping');
    const groceriesName = 'Groceries 🛒';
    const groceriesId = await createList(page, groceriesName, mobile, {
      color: 'orange',
      icon: 'home',
    });
    const pantryName = 'Pantry_100%';
    const pantryId = await createList(page, pantryName, mobile);
    expect(pantryId).not.toBe(groceriesId);

    const duplicateId = await createList(page, pantryName, mobile);
    expect(duplicateId).not.toBe(pantryId);
    const duplicateChoices = await showListChoices(page, mobile);
    const sameNamedRows = duplicateChoices.getByRole('link', {
      name: /^Pantry_100%, reference /,
    });
    await expect(sameNamedRows).toHaveCount(2);
    const originalPantry = duplicateChoices.locator(
      `a[href="/shopping?listId=${pantryId}"]`,
    );
    const duplicatePantry = duplicateChoices.locator(
      `a[href="/shopping?listId=${duplicateId}"]`,
    );
    const originalReference = await originalPantry.getAttribute('aria-label');
    const duplicateReference = await duplicatePantry.getAttribute('aria-label');
    expect(originalReference).not.toBe(duplicateReference);
    await originalPantry.click();
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === pantryId,
    );

    await switchList(page, groceriesName, mobile);
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === groceriesId,
    );
    await expect(
      page.getByRole('heading', { exact: true, name: groceriesName }),
    ).toBeVisible();
    await page.goBack();
    await expect(
      page.getByRole('heading', { exact: true, name: pantryName }),
    ).toBeVisible();
    await switchList(page, groceriesName, mobile);

    const listDetails = page.getByRole('button', { name: 'List details' });
    await listDetails.click();
    const editor = page.getByRole('dialog', { name: 'List details' });
    const name = editor.getByRole('textbox', { name: 'List name' });
    await expect(name).toHaveValue(groceriesName);
    await expect(editor.getByRole('radio', { name: 'home' })).toBeChecked();
    await expect(editor.getByRole('radio', { name: 'orange' })).toBeChecked();
    await name.fill(`  ${pantryName}  `);
    await editor.getByRole('radio', { name: 'pin' }).check();
    await editor.getByRole('radio', { name: 'blue' }).check();
    await editor.getByRole('button', { name: 'Save' }).click();
    await expect(editor).toBeHidden();
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === groceriesId,
    );
    await listDetails.click();
    await expect(name).toHaveValue(pantryName);
    await expect(editor.getByRole('radio', { name: 'pin' })).toBeChecked();
    await expect(editor.getByRole('radio', { name: 'blue' })).toBeChecked();

    const savedName = 'Weekend shop 🛒';
    await name.fill(`  ${savedName}  `);
    await editor.getByRole('button', { name: 'Save' }).click();
    await expect(
      page.getByRole('heading', { exact: true, name: savedName }),
    ).toBeVisible();
    await expect(listDetails).toBeFocused();
    const switcher = page.getByRole('button', {
      name: `Switch shopping list: ${savedName}`,
    });
    const choices = await showListChoices(page, mobile);
    const selected = choices.getByRole('link', { name: savedName });
    await expect(selected).toHaveAttribute(
      'href',
      `/shopping?listId=${groceriesId}`,
    );
    await expect(selected).toHaveAttribute('aria-current', 'page');
    const lastList = await choices.getByRole('link').last().boundingBox();
    const newList = await choices
      .getByRole('button', { name: 'Create shopping list' })
      .boundingBox();
    expect(newList?.y).toBeGreaterThan(lastList?.y ?? Number.POSITIVE_INFINITY);
    if (mobile) await switcher.press('Escape');
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === groceriesId,
    );

    if (!mobile) {
      const navigation = page.getByRole('navigation', {
        name: 'Main navigation',
      });
      await navigation.getByRole('link', { name: 'Catalogue' }).click();
      await expect(page).toHaveURL(/\/markets$/);
      const picker = page.getByRole('complementary', {
        name: 'Add to shopping list',
      });
      for (const [reference, id] of [
        [originalReference, pantryId],
        [duplicateReference, duplicateId],
      ]) {
        await picker
          .getByRole('button', { name: /^Switch shopping list:/ })
          .click();
        const row = picker.getByRole('button', {
          exact: true,
          name: reference!,
        });
        await expect(row).toHaveAccessibleDescription('Private · 0 items');
        await row.click();
        await expect(
          picker.getByRole('link', { exact: true, name: 'Manage list' }),
        ).toHaveAttribute('href', `/shopping?listId=${id}`);
      }
      await expect(
        choices.getByRole('link', { name: savedName }),
      ).toBeVisible();
      await expect(
        choices.getByRole('button', { name: 'Create shopping list' }),
      ).toBeVisible();
      await choices.getByRole('link', { name: savedName }).click();
      await expect(page).toHaveURL(
        url => url.searchParams.get('listId') === groceriesId,
      );
      await expect(
        page.getByRole('heading', { exact: true, name: savedName }),
      ).toBeVisible();
    }

    await page.reload();
    await expect(
      page.getByRole('heading', { exact: true, name: savedName }),
    ).toBeVisible();
    await expect(switcher).toBeVisible();

    await page.goto(`/shopping?listId=${crypto.randomUUID()}`);
    await expect(
      page.getByRole('alert').filter({
        hasText: 'This shopping list is unavailable',
      }),
    ).toBeVisible();
    const pantryChoices = await showListChoices(page, mobile);
    await pantryChoices
      .locator(`a[href="/shopping?listId=${duplicateId}"]`)
      .click();
    await expect(
      page.getByRole('heading', { exact: true, name: pantryName }),
    ).toBeVisible();
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === duplicateId,
    );
  });
}
