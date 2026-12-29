/* @vitest-environment jsdom */
import MarketsPage from '@/app/(protected)/markets/page';
import ShoppingPage from '@/app/(protected)/shopping/page';
import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';

vi.mock('@/lib/server/auth-cookie', () => ({
  getAuthToken: () => 'session-cookie',
}));

describe('protected page entry', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  const accessDenied = 403;

  const searchParams = Promise.resolve({});
  it.each([
    { destination: '/markets', openPage: () => MarketsPage({ searchParams }) },
    {
      destination: '/shopping',
      openPage: () => ShoppingPage({ searchParams }),
    },
  ])(
    'offers Shopper sign-in when access to $destination is denied',
    async ({ destination, openPage }) => {
      vi.stubGlobal(
        'fetch',
        vi.fn().mockResolvedValue(new Response(null, { status: accessDenied })),
      );

      render(await openPage());

      expect(
        screen.getByRole('heading', { name: 'Shopper access required' }),
      ).toBeVisible();
      expect(
        screen.getByRole('link', { name: 'Sign in with a Shopper account' }),
      ).toHaveAttribute(
        'href',
        `/auth/login?next=${encodeURIComponent(destination)}`,
      );
    },
  );
});
