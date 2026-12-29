import { readFile } from 'node:fs/promises';

import { expect, test, type Page } from '@playwright/test';

import { signInShopper } from './e2e-helpers';

async function openImport(page: Page, entity: 'markets' | 'brands') {
  await signInShopper(page, 'integration_catalog_admin');
  await page.getByRole('link', { name: 'Administration' }).click();
  if (entity === 'brands') {
    await page.getByRole('button', { exact: true, name: 'Brands' }).click();
  }
  await page.getByRole('button', { name: 'Import JSON' }).click();
}

async function preview(page: Page, contents: string) {
  await page
    .getByRole('region', { name: /^Register (?:markets|brands)$/ })
    .getByLabel('JSON file')
    .setInputFiles({
      buffer: Buffer.from(contents),
      mimeType: 'application/json',
      name: 'import.json',
    });
  await page.getByRole('button', { name: 'Preview import' }).click();
}

for (const entity of ['markets', 'brands'] as const) {
  test(`previews ${entity} without writes and imports valid rows in order`, async ({
    page,
  }) => {
    await openImport(page, entity);
    const filename = `${entity}.json`;
    const downloadReady = page.waitForEvent('download');
    await page.getByRole('link', { name: `Download ${filename}` }).click();
    const download = await downloadReady;
    expect(download.suggestedFilename()).toBe(filename);
    expect(JSON.parse(await readFile(await download.path(), 'utf8'))).toEqual(
      expect.arrayContaining([
        expect.objectContaining({ name: expect.any(String) }),
      ]),
    );
    const seed = crypto.randomUUID();
    const first = `First ${seed}`;
    const last = `Last ${seed}`;
    const originalLogo = 'https://example.com/original.png';
    const writes: string[] = [];
    await page.route(`**/api/v1/${entity}`, async route => {
      if (route.request().method() === 'POST') {
        writes.push((route.request().postDataJSON() as { name: string }).name);
      }
      await route.continue();
    });

    await preview(page, '[{');
    await expect(page.getByText('Malformed JSON')).toBeVisible();
    expect(writes).toEqual([]);
    await page.getByRole('button', { name: 'Change file' }).click();
    await preview(page, '{"name":"Wrong shape"}');
    await expect(page.getByText('Expected a JSON array')).toBeVisible();
    expect(writes).toEqual([]);
    await page.getByRole('button', { name: 'Change file' }).click();

    const invalidRow =
      entity === 'markets'
        ? { logoUrl: 'relative', name: 'Invalid logo' }
        : { name: ' ' };
    const rows = [
      { ...(entity === 'markets' && { logoUrl: originalLogo }), name: first },
      invalidRow,
      {
        ...(entity === 'markets' && {
          logoUrl: 'https://example.com/replacement.png',
        }),
        name: first.toUpperCase(),
      },
      { name: last },
    ];
    await preview(page, JSON.stringify(rows));
    const report = page.getByRole('region', { name: 'Import report' });
    await expect(
      report.getByText('3 valid · 1 invalid · Nothing sent'),
    ).toBeVisible();
    await expect(report.getByRole('listitem').nth(1)).toContainText('Invalid');
    expect(writes).toEqual([]);

    await page.getByRole('button', { name: 'Confirm import' }).click();
    await expect(
      report.getByRole('heading', { name: 'Import complete' }),
    ).toBeVisible();
    await expect(report.getByRole('listitem').nth(2)).toContainText(
      'Already registered',
    );
    await expect(
      report.getByText('2 created · 1 already registered · 1 invalid'),
    ).toBeVisible();
    expect(writes).toEqual([first, first.toUpperCase(), last]);

    if (entity === 'markets') {
      await expect(
        page
          .getByRole('region', { name: 'Registered markets' })
          .getByText(last),
      ).toBeVisible();
      const markets = await page.request.get('/api/v1/markets');
      expect(markets.ok()).toBe(true);
      const { items } = (await markets.json()) as {
        items: { logoUrl?: string; name: string }[];
      };
      expect(items.find(market => market.name === first)?.logoUrl).toBe(
        originalLogo,
      );
    } else {
      const results = page.getByRole('region', {
        name: 'Brand registration results',
      });
      await expect(
        results.getByText('Row 3 · Already registered'),
      ).toBeVisible();
      await expect(results.getByText('Row 4 · Created')).toBeVisible();
      await page.getByRole('button', { name: 'One brand' }).click();
      await page.getByLabel('Brand name').fill(`Single ${seed}`);
      await page.getByRole('button', { name: 'Register brand' }).click();
      await expect(
        results.getByText('Brand registered', { exact: true }),
      ).toBeVisible();
      await expect(results.getByRole('status')).toHaveText(
        `Single ${seed} · Brand registered`,
      );
      await expect(results.getByText('Row 4 · Created')).toBeVisible();
    }
  });
}

test('resumes a committed Market create after a lost response and retries the registry independently', async ({
  page,
}) => {
  const unavailable = 503;
  const expectedRefreshes = 3;
  const suffix = crypto.randomUUID();
  const first = `First ${suffix}`;
  const duplicate = first.toUpperCase();
  const lost = `Lost ${suffix}`;
  const last = `Last ${suffix}`;
  const writes: string[] = [];
  let loseResponse = true;
  let refreshes = 0;
  const firstWrite = Promise.withResolvers<void>();
  await openImport(page, 'markets');
  await page.route('**/api/v1/markets', async route => {
    if (route.request().method() === 'GET') {
      refreshes++;
      if (refreshes === 1) {
        await route.fulfill({ status: unavailable });
        return;
      }
    } else {
      const { name } = route.request().postDataJSON() as { name: string };
      writes.push(name);
      if (name === first) await firstWrite.promise;
      if (name === lost && loseResponse) {
        loseResponse = false;
        const response = await route.fetch();
        expect(response.ok()).toBe(true);
        await route.abort('connectionreset');
        return;
      }
    }
    await route.continue();
  });

  await preview(
    page,
    JSON.stringify([first, duplicate, lost, last].map(name => ({ name }))),
  );
  const report = page.getByRole('region', { name: 'Import report' });
  const rows = report.getByRole('listitem');
  await report.getByRole('button', { name: 'Confirm import' }).click();
  try {
    await expect(report.getByText(`Sending row 1 · ${first}`)).toBeVisible();
    await expect.poll(() => writes).toEqual([first]);
  } finally {
    firstWrite.resolve();
  }
  await expect(
    report.getByRole('heading', { name: 'Import paused' }),
  ).toBeVisible();
  await expect(report.getByRole('progressbar')).toHaveAttribute('value', '2');
  await expect(rows.filter({ hasText: lost })).toContainText('Unknown');
  await expect(rows.filter({ hasText: last })).toContainText('Unsent');
  expect(writes).toEqual([first, duplicate, lost]);

  const registry = page.getByRole('region', { name: 'Registered markets' });
  await expect(registry.getByText('Registry refresh failed')).toBeVisible();
  await expect(registry.getByText('Integration Market A')).toBeVisible();
  await registry.getByRole('button', { name: 'Retry registry' }).click();
  await expect(registry.getByText(lost, { exact: true })).toBeVisible();
  await expect(rows.filter({ hasText: lost })).toContainText('Unknown');
  expect(writes).toEqual([first, duplicate, lost]);

  await report.getByRole('button', { name: 'Resume import' }).click();
  await expect(
    report.getByRole('heading', { name: 'Import complete' }),
  ).toBeVisible();
  await expect(rows.filter({ hasText: lost })).toContainText(
    'Already registered',
  );
  await expect(registry.getByText(last, { exact: true })).toBeVisible();
  expect(writes).toEqual([first, duplicate, lost, lost, last]);
  expect(refreshes).toBe(expectedRefreshes);
});

test('pauses on a denied Brand write and continues past a rejected row after resuming', async ({
  page,
}) => {
  const forbidden = 403;
  const invalid = 400;
  const suffix = crypto.randomUUID();
  const first = `First ${suffix}`;
  const denied = `Denied ${suffix}`;
  const rejected = `Rejected ${suffix}`;
  const last = `Last ${suffix}`;
  const writes: string[] = [];
  let denyRequest = true;

  await openImport(page, 'brands');
  await page.route('**/api/v1/brands', async route => {
    const { name } = route.request().postDataJSON() as { name: string };
    writes.push(name);
    if (name === denied && denyRequest) {
      denyRequest = false;
      await route.fulfill({ status: forbidden });
    } else if (name === rejected) {
      await route.fulfill({ status: invalid });
    } else {
      await route.continue();
    }
  });

  await preview(
    page,
    JSON.stringify([first, denied, rejected, last].map(name => ({ name }))),
  );
  const report = page.getByRole('region', { name: 'Import report' });
  await report.getByRole('button', { name: 'Confirm import' }).click();
  await expect(report.getByText('Access interrupted')).toBeVisible();
  await expect(
    report.getByRole('listitem').filter({ hasText: denied }),
  ).toContainText('Access denied');
  await expect(
    report.getByRole('listitem').filter({ hasText: last }),
  ).toContainText('Unsent');
  expect(writes).toEqual([first, denied]);

  await report.getByRole('button', { name: 'Resume import' }).click();
  await expect(
    report.getByRole('heading', { name: 'Import complete' }),
  ).toBeVisible();
  await expect(report.getByText('3 created · 1 rejected')).toBeVisible();
  expect(writes).toEqual([first, denied, denied, rejected, last]);
  const results = page.getByRole('region', {
    name: 'Brand registration results',
  });
  await expect(results.getByText('Row 3 · Rejected')).toBeVisible();
});
