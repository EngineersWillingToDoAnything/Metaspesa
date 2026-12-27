import { expect, test, type Page } from '@playwright/test';

import { registerAndLogin } from './e2e-helpers';

async function showListChoices(page: Page, mobile: boolean) {
  if (!mobile) return page.getByRole('navigation', { name: 'My lists' });

  await page.getByRole('button', { name: /^Switch shopping list:/ }).click();
  return page.getByRole('navigation', { name: 'List choices' });
}

async function createList(page: Page, name: string, mobile: boolean) {
  const choices = await showListChoices(page, mobile);
  await choices.getByRole('button', { name: 'Create shopping list' }).click();
  const editor = page.getByRole('dialog', { name: 'New list' });
  await editor.getByRole('textbox', { name: 'List name' }).fill(`  ${name}  `);
  await editor.getByRole('button', { name: 'Create list' }).click();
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

for (const { height, name: viewportName, width } of viewports) {
  test(`a Shopper can create, switch and rename lists on ${viewportName}`, async ({
    page,
  }) => {
    const mobile = viewportName === 'mobile';
    await page.setViewportSize({ height, width });
    await registerAndLogin(page);
    await page.goto('/shopping');
    const groceriesId = await createList(page, 'Groceries', mobile);
    const pantryId = await createList(page, 'Pantry', mobile);
    expect(pantryId).not.toBe(groceriesId);

    await switchList(page, 'Groceries', mobile);
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === groceriesId,
    );
    await expect(
      page.getByRole('heading', { exact: true, name: 'Groceries' }),
    ).toBeVisible();
    await page.goBack();
    await expect(
      page.getByRole('heading', { exact: true, name: 'Pantry' }),
    ).toBeVisible();
    await switchList(page, 'Groceries', mobile);

    await page.getByRole('button', { name: 'List details' }).click();
    const editor = page.getByRole('dialog', { name: 'List details' });
    const name = editor.getByRole('textbox', { name: 'List name' });
    await expect(name).toHaveValue('Groceries');
    await name.fill('  Pantry  ');
    await editor.getByRole('button', { name: 'Save' }).click();
    await expect(editor.getByRole('alert')).toBeVisible();
    await expect(name).toHaveValue('  Pantry  ');

    await name.fill('  Weekend shop  ');
    await editor.getByRole('button', { name: 'Save' }).click();
    await expect(
      page.getByRole('heading', { exact: true, name: 'Weekend shop' }),
    ).toBeVisible();
    const switcher = page.getByRole('button', {
      name: 'Switch shopping list: Weekend shop',
    });
    const choices = await showListChoices(page, mobile);
    const selected = choices.getByRole('link', { name: 'Weekend shop' });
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

    await page.reload();
    await expect(
      page.getByRole('heading', { exact: true, name: 'Weekend shop' }),
    ).toBeVisible();
    await expect(switcher).toBeVisible();

    await page.goto(`/shopping?listId=${crypto.randomUUID()}`);
    await expect(
      page.getByRole('alert').filter({
        hasText: 'This shopping list is unavailable',
      }),
    ).toBeVisible();
    await switchList(page, 'Pantry', mobile);
    await expect(
      page.getByRole('heading', { exact: true, name: 'Pantry' }),
    ).toBeVisible();
    await expect(page).toHaveURL(
      url => url.searchParams.get('listId') === pantryId,
    );
  });
}
