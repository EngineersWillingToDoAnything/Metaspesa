/* @vitest-environment jsdom */
import { ToastProvider } from '@/app/(protected)/components/toast-provider';
import ShoppingLists from '@/features/shopping/shopping-lists';
import { act, cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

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

function renderShoppingList(includePantry = false) {
  render(
    <ToastProvider>
      <ShoppingLists
        initialSelectedListId={listId}
        initialShoppingList={{
          id: listId,
          name: 'Groceries',
          products: [
            {
              checked: false,
              name: 'Milk',
              price: 1.25,
              quantity: '1 l',
              shoppingItemId: milkItemId,
            },
            {
              checked: true,
              name: 'Bread',
              price: 2.35,
              shoppingItemId: breadItemId,
            },
          ],
        }}
        initialShoppingListSummaries={[
          { id: listId, isTemporary: false, name: 'Groceries' },
          ...(includePantry
            ? [{ id: pantryListId, isTemporary: false, name: 'Pantry' }]
            : []),
        ]}
      />
    </ToastProvider>,
  );
}

function renderUserWithoutShoppingLists() {
  render(
    <ToastProvider>
      <ShoppingLists
        initialShoppingList={{ products: [] }}
        initialShoppingListSummaries={[]}
      />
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
    expect(screen.getByText('2 items')).toBeVisible();
    expect(screen.getByText('$3.60')).toBeVisible();
  });

  it('guides users without shopping lists', () => {
    renderUserWithoutShoppingLists();

    expect(
      screen.getByRole('heading', { name: 'No shopping lists yet' }),
    ).toBeVisible();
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
          isTemporary: false,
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
      expect.objectContaining({ body: '{"name":"Pantry"}', method: 'POST' }),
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
          isTemporary: false,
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

  it('keeps the default temporary list selected when naming it', async () => {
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
            isTemporary: false,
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
          initialShoppingList={{ id: pantryListId, products: [] }}
          initialShoppingListSummaries={[
            { id: listId, isTemporary: false, name: 'Groceries' },
            { id: pantryListId, isTemporary: true },
          ]}
        />
      </ToastProvider>,
    );

    await user.click(screen.getByRole('button', { name: 'List details' }));
    await user.type(
      screen.getByRole('textbox', { name: 'List name' }),
      'Pantry',
    );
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
          isTemporary: false,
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
});
