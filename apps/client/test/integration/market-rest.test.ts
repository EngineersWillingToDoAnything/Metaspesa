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
    const result = await service.getMarketProducts({ query: 'milk' });

    expect(result.items.map(product => product.name)).toContain(
      'Integration Milk 1L',
    );
  });

  it('returns product formats with prices and quantities', async () => {
    const service = await shopperMarketService();
    const result = await service.getMarketProducts({ query: 'Integration' });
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
  });
});
