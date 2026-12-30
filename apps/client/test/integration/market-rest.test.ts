import { expect, it } from 'vitest';

import {
  describeIfRest,
  marketClient,
  registerAndLogin,
  restApiUrl,
} from './rest-test-client';

async function shopperMarketService() {
  const { token } = await registerAndLogin();
  return marketClient(token);
}

describeIfRest('market REST integration', () => {
  it('requires a role to read markets or query products', async () => {
    const unauthorized = 401;
    expect((await fetch(`${restApiUrl}/markets`)).status).toBe(unauthorized);
    const response = await fetch(`${restApiUrl}/products`, {
      body: '{}',
      headers: { 'Content-Type': 'application/json' },
      method: 'QUERY',
    });
    expect(response.status).toBe(unauthorized);
  });

  it('returns seeded markets', async () => {
    const service = await shopperMarketService();
    const markets = await service.getMarkets();

    expect(markets.map(market => market.name)).toEqual(
      expect.arrayContaining(['Integration Market A', 'Integration Market B']),
    );
  });

  it('filters products by name', async () => {
    const service = await shopperMarketService();
    const result = await service.getMarketProducts({ search: 'milk' });

    expect(result.items.map(product => product.name)).toContain(
      'Integration Milk 1L',
    );
  });

  it('searches a literal phrase across Product and Brand names before counting and paging', async () => {
    const service = await shopperMarketService();
    const search = '  hArVeSt %_  ';
    const match = await service.getMarketProducts({ search });
    expect(match.items.map(product => product.name)).toEqual([
      'Harvest %_ Oats',
      'Harvest %_ Oats',
      'Rolled Oats',
    ]);
    const ids = match.items.map(product => product.id);
    expect(new Set(ids).size).toBe(match.items.length);
    expect(ids.slice(0, 2)).toEqual(
      ids.slice(0, 2).sort((left, right) => left.localeCompare(right)),
    );

    const first = await service.getMarketProducts({ pageSize: 1, search });
    const second = await service.getMarketProducts({
      page: 2,
      pageSize: 1,
      search,
    });
    expect(first).toMatchObject({ page: 1, totalItems: 3, totalPages: 3 });
    expect(first.items.map(product => product.id)).toEqual(ids.slice(0, 1));
    expect(second.items.map(product => product.id)).toEqual(ids.slice(1, 2));
    expect(
      (await service.getMarketProducts({ search: 'Harvest Oats' })).totalItems,
    ).toBe(0);

    const market = (await service.getMarkets()).find(
      item => item.name === 'Integration Market B',
    )!;
    const filtered = await service.getMarketProducts({
      marketId: [market.id],
      pageSize: 1,
      search,
    });
    expect(filtered).toMatchObject({ totalItems: 1, totalPages: 1 });
    expect(filtered.items[0]).toMatchObject({
      brand: 'Harvest %_',
      market: { id: market.id },
    });
    const blank = await service.getMarketProducts({
      marketId: [market.id],
      search: '  ',
    });
    expect(blank).toEqual(
      await service.getMarketProducts({ marketId: [market.id] }),
    );
  });

  it('returns product formats with prices and quantities', async () => {
    const service = await shopperMarketService();
    const result = await service.getMarketProducts({ search: 'Integration' });
    const milk = result.items.find(
      product => product.name === 'Integration Milk 1L',
    );

    expect(milk?.formats).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          currentPrice: { amount: 1.25, currency: 'EUR' },
          quantity: { amount: 1000, unit: 'ml' },
        }),
      ]),
    );

    const [oats] = (await service.getMarketProducts({ search: 'Rolled Oats' }))
      .items;
    expect(oats?.formats).toEqual([
      expect.objectContaining({
        currentPrice: { amount: 2.4, currency: 'EUR' },
        quantity: { amount: 500, unit: 'g' },
      }),
    ]);
  });
});
