import {
  fetchWithSessionRecovery,
  withBrowserSessionResume,
} from '@/features/identity/recover-browser-session';
import { afterEach, expect, it, vi } from 'vitest';

afterEach(() => vi.unstubAllGlobals());

it('keeps the list destination when a second confirmation finishes before navigation commits', async () => {
  const replace = vi.fn();
  vi.stubGlobal('window', {
    location: {
      href: 'http://localhost/markets?query=milk',
      pathname: '/markets',
      replace,
    },
  });
  const unauthorized = 401;
  const expired = () => new Response(null, { status: unauthorized });
  const listConfirmation = Promise.withResolvers<Response>();
  const searchConfirmation = Promise.withResolvers<Response>();
  const confirmingList = Promise.withResolvers<void>();
  const confirmingSearch = Promise.withResolvers<void>();
  const baseUrl = 'http://localhost/api/v1';
  const collectionUrl = `${baseUrl}/shopping-lists`;
  const list = withBrowserSessionResume(
    '/shopping?listId=pantry',
    new AbortController().signal,
    () =>
      fetchWithSessionRecovery(
        url => {
          if (url !== collectionUrl) return Promise.resolve(expired());
          confirmingList.resolve();
          return listConfirmation.promise;
        },
        baseUrl,
        '/shopping-lists/pantry',
        { method: 'GET' },
      ),
  );
  const search = fetchWithSessionRecovery(
    url => {
      if (url !== collectionUrl) return Promise.resolve(expired());
      confirmingSearch.resolve();
      return searchConfirmation.promise;
    },
    baseUrl,
    '/products',
    { method: 'QUERY' },
  );

  await Promise.all([confirmingList.promise, confirmingSearch.promise]);
  listConfirmation.resolve(expired());
  await list;
  searchConfirmation.resolve(expired());
  await search;

  expect(replace).toHaveBeenCalledExactlyOnceWith(
    '/auth/login?next=%2Fshopping%3FlistId%3Dpantry',
  );
});
