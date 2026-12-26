/* @vitest-environment jsdom */
import EvolutionPage from '@/app/(protected)/evolution/page';
import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { ShoppingApiError } from '@/infrastructure/rest-shopping-api-service';

const session = vi.hoisted(() => ({ checkShopperSession: vi.fn() }));

vi.mock('@/app/(protected)/load-for-shopper', () => ({
  loadForShopper: (_: string, load: (api: typeof session) => unknown) =>
    load(session),
}));

describe('Evolution entry', () => {
  afterEach(cleanup);

  const serviceFailure = 503;
  const accessDenied = 403;

  it('lets the Shopper retry when the API cannot verify the session', async () => {
    session.checkShopperSession.mockRejectedValueOnce(
      new ShoppingApiError('Service unavailable', serviceFailure),
    );

    render(await EvolutionPage());

    expect(
      screen.getByRole('heading', { name: 'Evolution unavailable' }),
    ).toBeVisible();
    expect(screen.getByRole('button', { name: 'Try again' })).toBeVisible();
  });

  it('denies access when the API rejects the Shopper’s permissions', async () => {
    session.checkShopperSession.mockRejectedValueOnce(
      new ShoppingApiError('Forbidden', accessDenied),
    );

    render(await EvolutionPage());

    expect(
      screen.getByRole('heading', { name: 'Access denied' }),
    ).toBeVisible();
    expect(
      screen.queryByRole('button', { name: 'Try again' }),
    ).not.toBeInTheDocument();
  });
});
