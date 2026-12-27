import { ToastProvider } from '@/app/(protected)/components/toast-provider';
import AddToListModal from '@/features/catalogue/add-to-list-modal';
import { ProductGridView } from '@/features/catalogue/product-grid-view';
import ShoppingLists from '@/features/shopping/shopping-lists';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it, vi } from 'vitest';

vi.mock('next/navigation', () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));

describe('component smoke tests', () => {
  it('renders add-to-list modal list choices', () => {
    const markup = renderToStaticMarkup(
      <AddToListModal
        isOpen
        productName="Milk"
        shoppingListSummaries={[
          { id: 'temporary', isTemporary: true },
          { id: 'groceries', name: 'Groceries' },
        ]}
        onClose={() => undefined}
        onCreateList={() => undefined}
        onSelectList={() => undefined}
      />,
    );

    expect(markup).toContain('Add to List');
    expect(markup).toContain('Milk');
    expect(markup).toContain('Temporary List');
    expect(markup).toContain('Groceries');
  });

  it('does not render a closed add-to-list modal', () => {
    const markup = renderToStaticMarkup(
      <AddToListModal
        isOpen={false}
        shoppingListSummaries={[]}
        onClose={() => undefined}
        onCreateList={() => undefined}
        onSelectList={() => undefined}
      />,
    );

    expect(markup).toBe('');
  });

  it('renders an empty product grid state', () => {
    const markup = renderToStaticMarkup(
      <ToastProvider>
        <ProductGridView
          hasFailed={false}
          hasMore={false}
          isLoading={false}
          isModalOpen={false}
          products={[]}
          sentinelRef={{ current: null }}
          shoppingListSummaries={[]}
          onAddProduct={() => undefined}
          onCloseModal={() => undefined}
          onCreateList={() => undefined}
          onLoadPage={() => undefined}
          onSelectList={() => undefined}
        />
      </ToastProvider>,
    );

    expect(markup).toContain('No products found');
  });

  it('renders shopping list container summary state', () => {
    const markup = renderToStaticMarkup(
      <ToastProvider>
        <ShoppingLists
          initialShoppingList={{
            name: 'Groceries',
            products: [
              {
                checked: true,
                name: 'Milk',
                price: 1.25,
                shoppingItemId: '1',
              },
            ],
          }}
          initialShoppingListSummaries={[{ id: '7', name: 'Groceries' }]}
          initialSelectedListId="7"
        />
      </ToastProvider>,
    );

    expect(markup).toContain('Groceries');
    expect(markup).toContain('1 item');
    expect(markup).toContain('$1.25');
  });
});
