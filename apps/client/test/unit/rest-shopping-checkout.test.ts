import { describe, expect, it, vi } from 'vitest';

import RestShoppingApiService from '@/infrastructure/rest-shopping-api-service';

describe('shopping checkout response', () => {
  const listId = '00000000-0000-7000-8000-000000000001';
  const checkoutId = '00000000-0000-7000-8000-000000000002';
  const accepted = 202;

  it('returns checkout ID from an accepted response', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValue(Response.json({ checkoutId }, { status: accepted }));
    const service = new RestShoppingApiService(
      undefined,
      'https://api.example/api/v1',
      fetcher,
    );

    const result = await service.checkoutShoppingList(listId);

    expect(result).toBe(checkoutId);
  });

  it('keeps the accepted outcome when the checkout ID is unreadable', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValue(new Response(null, { status: accepted }));
    const service = new RestShoppingApiService(
      undefined,
      'https://api.example/api/v1',
      fetcher,
    );

    await expect(service.checkoutShoppingList(listId)).resolves.toBeUndefined();
  });
});
