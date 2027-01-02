import { expect, test } from '@playwright/test';

import {
  createShoppingList,
  registerShopper,
  seedShoppingList,
  signInShopper,
  uniqueUsername,
} from './e2e-helpers';

const unavailableStatus = 503;

test('Shoppers can share a list and reconcile the inbox across sessions', async ({
  baseURL,
  browser,
  page: owner,
}) => {
  const recipientContext = await browser.newContext({ baseURL });
  const secondSessionContext = await browser.newContext({ baseURL });
  const recipient = await recipientContext.newPage();
  const secondSession = await secondSessionContext.newPage();
  const ownerName = uniqueUsername('owner');
  const recipientName = uniqueUsername('recipient');
  const listName = 'Weekly groceries';

  try {
    await registerShopper(owner, ownerName);
    await signInShopper(owner, ownerName);
    await expect(owner).toHaveURL(/\/markets$/);
    await registerShopper(recipient, recipientName);
    await signInShopper(recipient, recipientName);
    await expect(recipient).toHaveURL(/\/markets$/);
    await createShoppingList(recipient, listName);

    const listId = await seedShoppingList(owner, { name: listName });
    await owner.goto(`/shopping?listId=${listId}`);
    await owner.getByRole('button', { name: 'Share list' }).click();
    const sharing = owner.getByRole('dialog', { name: 'Share list' });
    await expect(sharing.getByRole('region', { name: 'Owners' })).toContainText(
      `@${ownerName}`,
    );
    const sendInvite = async (count: number) => {
      await sharing
        .getByRole('textbox', { name: 'Invite by username' })
        .fill(recipientName);
      await sharing
        .getByRole('button', { exact: true, name: 'Invite' })
        .click();
      await expect(sharing.getByText('Pending', { exact: true })).toHaveCount(
        count,
      );
    };
    await sendInvite(1);

    await recipient.reload();
    const firstInbox = recipient.getByRole('dialog', { name: 'Invitations' });
    await recipient
      .getByRole('button', { name: 'Invitations (1 unread)' })
      .click();
    await expect(
      firstInbox.getByRole('article', { name: listName }),
    ).toContainText(`From @${ownerName}`);
    await firstInbox.getByRole('button', { name: 'Close' }).click();
    await expect(
      recipient.getByRole('button', { exact: true, name: 'Invitations' }),
    ).toBeVisible();

    await sendInvite(2);
    await signInShopper(secondSession, recipientName);
    await expect(secondSession).toHaveURL(/\/markets$/);
    await secondSession
      .getByRole('button', { name: 'Invitations (1 unread)' })
      .click();
    const inbox = secondSession.getByRole('dialog', { name: 'Invitations' });
    await expect(inbox.getByRole('article', { name: listName })).toHaveCount(2);

    await inbox
      .getByRole('button', { exact: true, name: 'Decline' })
      .first()
      .click();
    await inbox.getByRole('button', { name: 'Confirm decline' }).click();
    await expect(inbox.getByRole('article', { name: listName })).toHaveCount(1);
    await inbox.getByRole('button', { exact: true, name: 'Accept' }).click();
    const listSummariesUrl = /\/api\/v1\/shopping-lists$/;
    await secondSession.route(listSummariesUrl, route =>
      route.fulfill({ json: { items: [] } }),
    );
    await inbox.getByRole('button', { name: 'Confirm acceptance' }).click();
    await expect(inbox.getByText(/Acceptance submitted/)).toBeVisible();
    const openList = inbox.getByRole('link', { name: 'Open list' });
    await expect(openList).toHaveCount(0);
    await inbox.getByRole('button', { name: 'Close' }).click();
    await secondSession
      .getByRole('button', { exact: true, name: 'Invitations' })
      .click();
    await expect(inbox.getByText(/Acceptance submitted/)).toBeVisible();
    await secondSession.unroute(listSummariesUrl);
    await openList.click();
    await expect(secondSession).toHaveURL(
      url => url.searchParams.get('listId') === listId,
    );
    await expect(
      secondSession.getByRole('heading', { name: listName }),
    ).toBeVisible();
    await secondSession.getByRole('button', { name: 'Share list' }).click();
    const roster = secondSession.getByRole('region', { name: 'Owners' });
    await expect(roster).toContainText(`@${ownerName}`);
    await expect(roster).toContainText(`@${recipientName}`);
    await secondSession
      .getByRole('dialog', { name: 'Share list' })
      .getByRole('button', { name: 'Close' })
      .click();
    await secondSession.getByRole('button', { name: 'List details' }).click();
    const editor = secondSession.getByRole('dialog', { name: 'List details' });
    await editor.getByRole('radio', { name: 'bag' }).check();
    await editor.getByRole('radio', { name: 'purple' }).check();
    await editor.getByRole('button', { name: 'Save' }).click();
    await expect(editor).toBeHidden();

    await sharing.getByRole('button', { name: 'Close' }).click();
    const ownerSwitcher = owner.getByRole('button', {
      name: /^Switch shopping list:/,
    });
    await owner.evaluate(() => window.dispatchEvent(new Event('focus')));
    await expect(
      ownerSwitcher.locator('[data-icon="bag"][data-color="purple"]'),
    ).toBeVisible();
    await ownerSwitcher.click();
    const sharedRow = owner
      .getByRole('navigation', { name: 'List choices' })
      .getByRole('link', { name: listName });
    await expect(sharedRow).toHaveAccessibleDescription(
      'With Alex Lee · 2 items',
    );
    await expect(
      sharedRow.locator('[data-icon="bag"][data-color="purple"]'),
    ).toBeVisible();
    await ownerSwitcher.press('Escape');

    await owner.route(listSummariesUrl, route =>
      route.fulfill({ status: unavailableStatus }),
    );
    const failedSummaryRefresh = owner.waitForResponse(
      response =>
        listSummariesUrl.test(response.url()) &&
        response.status() === unavailableStatus,
    );
    await ownerSwitcher.click();
    await failedSummaryRefresh;
    await expect(
      sharedRow.locator('[data-icon="bag"][data-color="purple"]'),
    ).toBeVisible();
    await ownerSwitcher.press('Escape');
    await owner.unroute(listSummariesUrl);

    await owner.getByRole('button', { name: 'List details' }).click();
    const ownerEditor = owner.getByRole('dialog', { name: 'List details' });
    await expect(ownerEditor.getByRole('radio', { name: 'bag' })).toBeChecked();
    await expect(
      ownerEditor.getByRole('radio', { name: 'purple' }),
    ).toBeChecked();
  } finally {
    await secondSessionContext.close();
    await recipientContext.close();
  }
});
