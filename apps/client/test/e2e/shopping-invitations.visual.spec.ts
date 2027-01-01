/* eslint-disable @typescript-eslint/no-magic-numbers */
import { expect, test, type Page } from '@playwright/test';

import { password, seedShoppingList } from './e2e-helpers';

async function signInAs(page: Page, displayName: string, username: string) {
  const { origin } = new URL(page.url());
  const credentials = { password, username };
  const headers = { Origin: origin };
  await expect(
    await page.request.post('/api/v1/auth/registrations', {
      data: { displayName, ...credentials },
      headers,
    }),
  ).toBeOK();
  await expect(
    await page.request.post('/api/v1/auth/sessions', {
      data: credentials,
      headers,
    }),
  ).toBeOK();
}

for (const viewport of [
  { height: 844, width: 390 },
  { height: 900, width: 1440 },
]) {
  test(`Shopping List sharing dialogs at ${viewport.width}px`, async ({
    baseURL,
    browser,
    page,
  }) => {
    await page.setViewportSize(viewport);
    const recipientContext = await browser.newContext({ baseURL, viewport });
    const recipient = await recipientContext.newPage();
    const suffix = viewport.width === 390 ? 'mobile' : 'desktop';
    const username = `luna_${suffix}`;

    try {
      await page.goto('/auth/login');
      await signInAs(page, 'Alex Lee', `alex_${suffix}`);
      await recipient.goto('/auth/login');
      await signInAs(recipient, 'Luna García', username);

      const listId = await seedShoppingList(page, { name: 'Weekly groceries' });
      await page.goto(`/shopping?listId=${listId}`);
      await page.getByRole('button', { name: 'Share list' }).click();
      const share = page.getByRole('dialog', { name: 'Share list' });
      await share
        .getByRole('textbox', { name: 'Invite by username' })
        .fill(username);
      await share.getByRole('button', { exact: true, name: 'Invite' }).click();
      await expect(share.getByText('Pending', { exact: true })).toBeVisible();
      await page.mouse.move(0, 0);
      await expect(share).toHaveScreenshot(`share-list-${viewport.width}.png`, {
        animations: 'disabled',
      });

      await recipient.goto('/shopping');
      await recipient
        .getByRole('button', { name: 'Invitations (1 unread)' })
        .click();
      const inbox = recipient.getByRole('dialog', { name: 'Invitations' });
      await expect(
        inbox.getByRole('article', { name: 'Weekly groceries' }),
      ).toBeVisible();
      await recipient.mouse.move(0, 0);
      await expect(inbox).toHaveScreenshot(
        `invitations-${viewport.width}.png`,
        {
          animations: 'disabled',
        },
      );
    } finally {
      await recipientContext.close();
    }
  });
}
