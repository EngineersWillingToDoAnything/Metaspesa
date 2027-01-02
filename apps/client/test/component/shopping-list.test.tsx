/* @vitest-environment jsdom */
import { ToastProvider } from '@/app/(protected)/components/toast-provider';
import ShoppingLists from '@/features/shopping/shopping-lists';
import { act, cleanup, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const privateCart = {
  coOwnerLabels: [] as string[],
  color: 'green',
  icon: 'cart',
  itemCount: 0,
} as const;

const httpStatus = {
  conflict: 409,
  created: 201,
  noContent: 204,
  ok: 200,
} as const;
const listId = '00000000-0000-7000-8000-000000000007';
const pantryListId = '00000000-0000-7000-8000-000000000009';
const milkItemId = '00000000-0000-7000-8000-000000000001';
const breadItemId = '00000000-0000-7000-8000-000000000002';

vi.mock('next/navigation', async () => {
  const { useSyncExternalStore } = await import('react');
  const subscribe = (notify: () => void) => {
    window.addEventListener('popstate', notify);
    return () => window.removeEventListener('popstate', notify);
  };
  return {
    useSearchParams: () =>
      new URLSearchParams(
        useSyncExternalStore(subscribe, () => location.search),
      ),
  };
});

function jsonResponse(body: unknown, status: number = httpStatus.ok): Response {
  return new Response(JSON.stringify(body), {
    headers: { 'Content-Type': 'application/json' },
    status,
  });
}

function renderShoppingList(includePantry = false, seedListId = listId) {
  return render(
    <ToastProvider>
      <ShoppingLists
        initialSelectedListId={seedListId}
        initialShoppingList={{
          id: seedListId,
          name: 'Groceries',
          products: [
            {
              amount: 1,
              brand: 'Brand',
              checked: false,
              marketName: 'Market',
              name: 'Milk',
              productFormatId: milkItemId,
              quantity: { amount: 1, unit: 'l' },
              shoppingItemId: milkItemId,
              unitPrice: { amount: 1.25, currency: 'EUR' },
            },
            {
              amount: 1,
              brand: 'Brand',
              checked: true,
              marketName: 'Market',
              name: 'Bread',
              productFormatId: breadItemId,
              quantity: { amount: 1, unit: 'unit' },
              shoppingItemId: breadItemId,
              unitPrice: { amount: 2.35, currency: 'EUR' },
            },
          ],
        }}
        initialShoppingListSummaries={[
          { ...privateCart, id: seedListId, name: 'Groceries' },
          ...(includePantry
            ? [{ ...privateCart, id: pantryListId, name: 'Pantry' }]
            : []),
        ]}
      />
    </ToastProvider>,
  );
}

function renderUserWithoutShoppingLists() {
  render(
    <ToastProvider>
      <ShoppingLists initialShoppingListSummaries={[]} />
    </ToastProvider>,
  );
}

describe('shopping list component', () => {
  beforeEach(() => {
    for (const method of ['pushState', 'replaceState'] as const) {
      const update = window.history[method].bind(window.history);
      vi.spyOn(window.history, method).mockImplementation((...args) => {
        update(...args);
        window.dispatchEvent(new PopStateEvent('popstate'));
      });
    }
  });

  afterEach(() => {
    cleanup();
    window.history.replaceState(null, '', '/shopping');
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('renders selected shopping list and totals', () => {
    renderShoppingList();

    expect(screen.getByRole('heading', { name: 'Groceries' })).toBeVisible();
    expect(screen.getByText('1 of 2 checked')).toBeVisible();
    expect(screen.getByRole('definition')).toHaveTextContent('€2.35');
  });

  it('requires a fresh list before checkout can be retried after an uncertain submission', async () => {
    const uncertainListId = '00000000-0000-7000-8000-000000000010';
    const refresh = Promise.withResolvers<Response>();
    const fetcher = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Connection lost'))
      .mockReturnValueOnce(refresh.promise);
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList(false, uncertainListId);

    await user.click(screen.getByRole('button', { name: 'Checkout' }));
    await user.click(screen.getByRole('button', { name: 'Confirm' }));

    const submitting = screen.getByRole('button', { name: 'Submitting…' });
    expect(submitting).toBeDisabled();
    await user.click(submitting);
    expect(fetcher.mock.calls.map(([, init]) => init.method)).toEqual([
      'POST',
      'GET',
    ]);

    await act(() => {
      refresh.reject(new TypeError('Connection lost'));
      return refresh.promise.catch(() => undefined);
    });
    expect(
      screen.getByRole('button', { name: 'Retry loading list' }),
    ).toBeVisible();
    expect(
      screen.queryByRole('button', { name: 'Checkout' }),
    ).not.toBeInTheDocument();
  });

  it('requires a same-list read when returning with a seed from before a failed checkout refresh', async () => {
    const returningListId = '00000000-0000-7000-8000-000000000011';
    const refresh = Promise.withResolvers<Response>();
    const fetcher = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Connection lost'))
      .mockReturnValueOnce(refresh.promise)
      .mockResolvedValueOnce(
        jsonResponse({
          id: pantryListId,
          items: [],
          name: 'Pantry',
        }),
      )
      .mockResolvedValueOnce(
        jsonResponse({
          id: returningListId,
          items: [],
          name: 'Groceries',
        }),
      );
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    const shopping = renderShoppingList(false, returningListId);

    await user.click(screen.getByRole('button', { name: 'Checkout' }));
    await user.click(screen.getByRole('button', { name: 'Confirm' }));
    shopping.unmount();
    await act(() => {
      refresh.reject(new TypeError('Connection lost'));
      return refresh.promise.catch(() => undefined);
    });

    renderShoppingList(false, returningListId);
    expect(screen.getByRole('alert')).toHaveTextContent(
      'Reload it before trying again.',
    );
    expect(
      screen.queryByRole('button', { name: 'Checkout' }),
    ).not.toBeInTheDocument();
    await user.click(
      screen.getByRole('button', { name: 'Retry loading list' }),
    );
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not load this shopping list.',
    );
    expect(
      screen.queryByRole('button', { name: 'Checkout' }),
    ).not.toBeInTheDocument();
    await user.click(
      screen.getByRole('button', { name: 'Retry loading list' }),
    );
    expect(await screen.findByText('No products yet')).toBeVisible();
    expect(screen.getByRole('button', { name: 'Checkout' })).toBeDisabled();
    expect(fetcher.mock.calls.map(([, init]) => init.method)).toEqual([
      'POST',
      'GET',
      'GET',
      'GET',
    ]);
  });

  it('refreshes checkout after another client has already cleared the checks', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse({ code: 'Checkout.Empty' }, httpStatus.conflict),
      )
      .mockResolvedValueOnce(
        jsonResponse({
          id: listId,
          items: [
            {
              amount: 1,
              brand: 'Brand',
              checked: false,
              id: breadItemId,
              market: { ...privateCart, id: milkItemId, name: 'Market' },
              productFormatId: breadItemId,
              productName: 'Bread',
              quantity: { amount: 1, unit: 'unit' },
              unitPrice: { amount: 2.35, currency: 'EUR' },
            },
          ],
          name: 'Groceries',
        }),
      );
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList();

    await user.click(screen.getByRole('button', { name: 'Checkout' }));
    await user.click(screen.getByRole('button', { name: 'Confirm' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'No checked items to checkout.',
    );
    expect(screen.getByRole('button', { name: 'Confirm' })).toBeDisabled();
    await user.click(screen.getByRole('button', { name: 'Back to list' }));
    expect(screen.getByText('0 of 1 checked')).toBeVisible();
    expect(screen.getByRole('button', { name: 'Checkout' })).toBeDisabled();
    expect(fetcher.mock.calls.map(([, init]) => init.method)).toEqual([
      'POST',
      'GET',
    ]);
  });

  it('restores the package count and row price after an item update is rejected', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse(
          { title: 'The item could not be updated.' },
          httpStatus.conflict,
        ),
      );
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList();

    expect(
      screen.getByRole('button', { name: 'Decrease Milk' }),
    ).toBeDisabled();
    await user.click(screen.getByRole('button', { name: 'Increase Milk' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'The item could not be updated.',
    );
    const packages = screen.getByRole('group', {
      name: 'Package count for Milk',
    });
    expect(within(packages).getByText('1')).toBeVisible();
    expect(
      within(screen.getByRole('article', { name: 'Milk' })).getByText('€1.25'),
    ).toBeVisible();
    expect(screen.getByRole('button', { name: 'Increase Milk' })).toBeEnabled();
    expect(fetcher).toHaveBeenCalledExactlyOnceWith(
      expect.stringMatching(
        new RegExp(`/shopping-lists/${listId}/items/${milkItemId}$`),
      ),
      expect.objectContaining({ body: '{"amount":2}', method: 'PATCH' }),
    );
  });

  it('guides users without shopping lists', () => {
    renderUserWithoutShoppingLists();

    expect(
      screen.getByRole('heading', { name: 'No shopping lists yet' }),
    ).toBeVisible();
  });

  it('cancels inline removal with Escape and returns focus to the remove button', async () => {
    const fetcher = vi.fn();
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList();

    const remove = screen.getByRole('button', { name: 'Remove Milk' });
    await user.click(remove);
    const prompt = screen.getByRole('group', { name: 'Remove Milk?' });
    await user.tab();
    expect(
      within(prompt).getByRole('button', { name: 'Cancel' }),
    ).toHaveFocus();
    await user.keyboard('{Escape}');

    expect(prompt).not.toBeInTheDocument();
    expect(remove).toHaveFocus();
    expect(fetcher).not.toHaveBeenCalled();
  });

  it('creates a named list from trimmed input and navigates by stable ID', async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse({ id: pantryListId }, httpStatus.created),
      )
      .mockResolvedValueOnce(
        jsonResponse({
          id: pantryListId,
          items: [],
          name: 'Pantry',
        }),
      );
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderUserWithoutShoppingLists();

    await user.click(
      screen.getByRole('button', { name: /^Switch shopping list:/ }),
    );
    await user.click(
      screen.getByRole('button', { name: 'Create shopping list' }),
    );
    const name = screen.getByRole('textbox', { name: 'List name' });
    const create = screen.getByRole('button', { name: 'Create list' });
    await user.type(name, '   ');
    expect(create).toBeDisabled();
    expect(fetcher).not.toHaveBeenCalled();
    await user.type(name, 'Pantry  ');
    await user.click(create);

    expect(
      await screen.findByRole('heading', { name: 'Pantry' }),
    ).toBeVisible();
    expect(location.search).toBe(`?listId=${pantryListId}`);
    expect(fetcher).toHaveBeenCalledWith(
      expect.stringMatching(/\/shopping-lists$/),
      expect.objectContaining({
        body: '{"name":"Pantry","color":"green","icon":"cart"}',
        method: 'POST',
      }),
    );
  });

  it('shows duplicate-name feedback and keeps the failed create input', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(
      jsonResponse(
        {
          title: 'A shopping list with this name already exists.',
        },
        httpStatus.conflict,
      ),
    );
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList();

    await user.click(
      screen.getByRole('button', { name: /^Switch shopping list:/ }),
    );
    await user.click(
      screen.getByRole('button', { name: 'Create shopping list' }),
    );
    const name = screen.getByRole('textbox', { name: 'List name' });
    await user.type(name, '  Groceries ');
    await user.click(screen.getByRole('button', { name: 'Create list' }));

    expect(
      await screen.findByText('A shopping list with this name already exists.'),
    ).toBeVisible();
    expect(name).toHaveValue('  Groceries ');
  });

  it('preloads the current list name and skips an unchanged trimmed value', async () => {
    const fetcher = vi.fn();
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList();

    await user.click(screen.getByRole('button', { name: 'List details' }));
    const name = screen.getByRole('textbox', { name: 'List name' });
    expect(name).toHaveValue('Groceries');
    await user.type(name, '  ');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(fetcher).not.toHaveBeenCalled();
  });

  it('keeps the selection and updates both labels after retrying a failed rename', async () => {
    window.history.replaceState(null, '', `/shopping?listId=${listId}`);
    const save = Promise.withResolvers<Response>();
    const fetcher = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse(
          {
            title: 'A shopping list with this name already exists.',
          },
          httpStatus.conflict,
        ),
      )
      .mockReturnValueOnce(save.promise)
      .mockResolvedValueOnce(
        jsonResponse({
          id: listId,
          items: [],
          name: 'Weekend',
        }),
      );
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList();

    await user.click(screen.getByRole('button', { name: 'List details' }));
    const name = screen.getByRole('textbox', { name: 'List name' });
    await user.clear(name);
    await user.type(name, '  Pantry ');
    await user.click(screen.getByRole('button', { name: 'Save' }));
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'A shopping list with this name already exists.',
    );
    expect(name).toHaveValue('  Pantry ');

    act(() =>
      window.history.replaceState(null, '', `/shopping?listId=${pantryListId}`),
    );
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    act(() =>
      window.history.replaceState(null, '', `/shopping?listId=${listId}`),
    );

    const restoredName = screen.getByRole('textbox', { name: 'List name' });
    expect(restoredName).toHaveValue('  Pantry ');
    await user.clear(restoredName);
    await user.type(restoredName, '  Weekend 🛒 ');
    await user.click(screen.getByRole('button', { name: 'Save' }));
    expect(screen.getByRole('button', { name: 'Saving list…' })).toBeDisabled();
    await act(() => {
      save.resolve(new Response(null, { status: httpStatus.noContent }));
      return save.promise;
    });

    expect(
      await screen.findByRole('heading', { name: 'Weekend' }),
    ).toBeVisible();
    await user.click(
      screen.getByRole('button', { name: 'Switch shopping list: Weekend' }),
    );
    expect(screen.getByRole('link', { name: 'Weekend' })).toHaveAttribute(
      'aria-current',
      'page',
    );
    expect(location.search).toBe(`?listId=${listId}`);
    expect(fetcher).toHaveBeenCalledWith(
      expect.stringMatching(new RegExp(`/shopping-lists/${listId}$`)),
      expect.objectContaining({
        body: '{"name":"Weekend 🛒"}',
        method: 'PATCH',
      }),
    );
  });

  it('keeps the default list selected when renaming it', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn()
        .mockResolvedValueOnce(
          new Response(null, { status: httpStatus.noContent }),
        )
        .mockResolvedValueOnce(
          jsonResponse({
            id: pantryListId,
            items: [],
            name: 'Pantry',
          }),
        ),
    );
    const user = userEvent.setup();
    render(
      <ToastProvider>
        <ShoppingLists
          initialSelectedListId={pantryListId}
          initialShoppingList={{
            id: pantryListId,
            name: 'Cupboard',
            products: [],
          }}
          initialShoppingListSummaries={[
            { ...privateCart, id: pantryListId, name: 'Cupboard' },
            { ...privateCart, id: listId, name: 'Groceries' },
          ]}
        />
      </ToastProvider>,
    );

    await user.click(screen.getByRole('button', { name: 'List details' }));
    const name = screen.getByRole('textbox', { name: 'List name' });
    await user.clear(name);
    await user.type(name, 'Pantry');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(
      await screen.findByRole('heading', { name: 'Pantry' }),
    ).toBeVisible();
    expect(location.search).toBe(`?listId=${pantryListId}`);
  });

  it('keeps the current selection when another list finishes loading', async () => {
    const pantry = Promise.withResolvers<Response>();
    const fetcher = vi.fn().mockReturnValue(pantry.promise);
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList(true);
    async function selectList(label: string) {
      await user.click(
        screen.getByRole('button', { name: /^Switch shopping list:/ }),
      );
      await user.click(screen.getByRole('link', { name: label }));
    }

    await selectList('Pantry');
    expect(await screen.findByText('Loading current list...')).toBeVisible();
    await selectList('Groceries');

    await act(() => {
      pantry.resolve(
        jsonResponse({
          id: pantryListId,
          items: [],
          name: 'Pantry',
        }),
      );
      return pantry.promise;
    });
    expect(screen.getByRole('heading', { name: 'Groceries' })).toBeVisible();
    expect(location.search).toBe(`?listId=${listId}`);
    await selectList('Pantry');
    expect(
      await screen.findByRole('heading', { name: 'Pantry' }),
    ).toBeVisible();
    expect(fetcher).toHaveBeenCalledTimes(1);
  });

  it('refreshes the edited list without changing the selection when a write finishes late', async () => {
    const write = Promise.withResolvers<Response>();
    const fetcher = vi.fn(async (url: string, init: RequestInit) => {
      if (init.method === 'PATCH') return await write.promise;
      if (url.endsWith(pantryListId)) {
        return jsonResponse({
          id: pantryListId,
          items: [],
          name: 'Pantry',
        });
      }
      return jsonResponse({
        id: listId,
        items: [
          {
            amount: 2,
            brand: 'Brand',
            checked: false,
            id: milkItemId,
            market: { ...privateCart, id: breadItemId, name: 'Market' },
            productFormatId: milkItemId,
            productName: 'Milk',
            quantity: { amount: 1, unit: 'l' },
            unitPrice: { amount: 1.5, currency: 'EUR' },
          },
        ],
        name: 'Groceries',
      });
    });
    vi.stubGlobal('fetch', fetcher);
    const user = userEvent.setup();
    renderShoppingList(true);

    await user.click(screen.getByRole('button', { name: 'Increase Milk' }));
    await user.click(
      screen.getByRole('button', { name: 'Switch shopping list: Groceries' }),
    );
    await user.click(screen.getByRole('link', { name: 'Pantry' }));
    expect(await screen.findByText('No products yet')).toBeVisible();

    await act(() => {
      write.resolve(new Response(null, { status: httpStatus.noContent }));
      return write.promise;
    });
    expect(screen.getByRole('heading', { name: 'Pantry' })).toBeVisible();
    expect(location.search).toBe(`?listId=${pantryListId}`);
    expect(screen.queryByText('Milk')).not.toBeInTheDocument();

    await user.click(
      screen.getByRole('button', { name: 'Switch shopping list: Pantry' }),
    );
    await user.click(screen.getByRole('link', { name: 'Groceries' }));
    const packages = await screen.findByRole('group', {
      name: 'Package count for Milk',
    });
    expect(within(packages).getByText('2')).toBeVisible();
    expect(
      within(screen.getByRole('article', { name: 'Milk' })).getByText('€3.00'),
    ).toBeVisible();
    expect(fetcher).toHaveBeenCalledWith(
      expect.stringMatching(new RegExp(`/shopping-lists/${listId}$`)),
      expect.objectContaining({ method: 'GET' }),
    );
  });
});
