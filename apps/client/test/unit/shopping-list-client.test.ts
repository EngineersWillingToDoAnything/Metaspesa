import { describe, expect, it, vi } from 'vitest';

import RestShoppingApiService from '@/infrastructure/rest-shopping-api-service';

const httpStatus = { conflict: 409, ok: 200 } as const;
const namedListId = '00000000-0000-7000-8000-000000000007';
const productFormatId = '00000000-0000-7000-8000-000000000093';
const shoppingItemId = '00000000-0000-7000-8000-000000000094';

function jsonResponse(body: unknown, status: number = httpStatus.ok): Response {
  return new Response(JSON.stringify(body), {
    headers: { 'Content-Type': 'application/json' },
    status,
  });
}

describe('REST shopping client', () => {
  it('reads stable list IDs from summaries', async () => {
    const fetcher = vi.fn().mockResolvedValue(
      jsonResponse({
        items: [
          { id: namedListId, isTemporary: false, name: 'Weekly' },
          { id: '00000000-0000-7000-8000-000000000009', isTemporary: true },
        ],
      }),
    );
    const client = new RestShoppingApiService(
      undefined,
      'http://api.test/api/v1',
      fetcher,
    );

    await expect(client.getShoppingListSummaries()).resolves.toEqual([
      { id: namedListId, isTemporary: false, name: 'Weekly' },
      {
        id: '00000000-0000-7000-8000-000000000009',
        isTemporary: true,
        name: undefined,
      },
    ]);
  });

  it('keeps package count, package size and price numeric and preserves currency', async () => {
    const fetcher = vi.fn().mockResolvedValue(
      jsonResponse({
        id: namedListId,
        isTemporary: false,
        items: [
          {
            amount: 2,
            brand: 'Brand',
            checked: true,
            id: shoppingItemId,
            market: {
              id: '00000000-0000-7000-8000-000000000001',
              name: 'Market',
            },
            productName: 'Milk',
            quantity: { amount: 0.75, unit: 'l' },
            unitPrice: { amount: 1.25, currency: 'EUR' },
          },
        ],
        name: 'Weekly',
      }),
    );
    const client = new RestShoppingApiService(
      undefined,
      'http://api.test/api/v1',
      fetcher,
    );

    await expect(client.getShoppingList(namedListId)).resolves.toEqual({
      id: namedListId,
      name: 'Weekly',
      products: [
        {
          amount: 2,
          brand: 'Brand',
          checked: true,
          imageUrl: undefined,
          marketName: 'Market',
          name: 'Milk',
          quantity: { amount: 0.75, unit: 'l' },
          shoppingItemId,
          unitPrice: { amount: 1.25, currency: 'EUR' },
        },
      ],
    });
  });

  it('posts only REST item fields and accepts empty 204 response', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValue(new Response(null, { status: 204 }));
    const client = new RestShoppingApiService(
      undefined,
      'http://api.test/api/v1',
      fetcher,
    );

    await client.addItemsToList(namedListId, [
      { checked: false, productFormatUid: productFormatId },
    ]);

    expect(fetcher).toHaveBeenCalledWith(
      `http://api.test/api/v1/shopping-lists/${namedListId}/items`,
      expect.objectContaining({
        body: JSON.stringify({
          items: [{ amount: 1, checked: false, productFormatId }],
        }),
        method: 'POST',
      }),
    );
  });

  it('uses ID in item patch path', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValue(new Response(null, { status: 204 }));
    const client = new RestShoppingApiService(
      undefined,
      'http://api.test/api/v1',
      fetcher,
    );

    await client.updateItem(namedListId, shoppingItemId, { checked: true });

    expect(fetcher).toHaveBeenCalledWith(
      `http://api.test/api/v1/shopping-lists/${namedListId}/items/${shoppingItemId}`,
      expect.objectContaining({ body: '{"checked":true}', method: 'PATCH' }),
    );
  });

  it('uses shopping item ID in item delete path', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValue(new Response(null, { status: 204 }));
    const client = new RestShoppingApiService(
      undefined,
      'http://api.test/api/v1',
      fetcher,
    );

    await client.removeItem(namedListId, shoppingItemId);

    expect(fetcher).toHaveBeenCalledWith(
      `http://api.test/api/v1/shopping-lists/${namedListId}/items/${shoppingItemId}`,
      expect.objectContaining({ method: 'DELETE' }),
    );
  });

  it('exposes problem code for duplicate temporary list', async () => {
    const fetcher = vi.fn().mockResolvedValue(
      jsonResponse(
        {
          code: 'ShoppingList.Temporary.AlreadyExists',
          title: 'Temporary shopping list already exists',
        },
        httpStatus.conflict,
      ),
    );
    const client = new RestShoppingApiService(
      undefined,
      'http://api.test/api/v1',
      fetcher,
    );

    await expect(client.createShoppingList()).rejects.toMatchObject({
      code: 'ShoppingList.Temporary.AlreadyExists',
      status: httpStatus.conflict,
    });
  });

  it('sends server render token as bearer authentication', async () => {
    const fetcher = vi.fn().mockResolvedValue(jsonResponse({ items: [] }));
    const client = new RestShoppingApiService(
      'server-token',
      'http://api.test/api/v1',
      fetcher,
    );

    await client.getShoppingListSummaries();

    expect(fetcher).toHaveBeenCalledWith(
      'http://api.test/api/v1/shopping-lists',
      expect.objectContaining({
        headers: expect.objectContaining({
          Authorization: 'Bearer server-token',
        }),
      }),
    );
  });
});
