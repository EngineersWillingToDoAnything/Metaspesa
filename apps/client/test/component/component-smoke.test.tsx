import { ToastProvider } from '@/app/(protected)/components/toast-provider';
import { ProductGridView } from '@/features/catalogue/product-grid-view';
import ShoppingLists from '@/features/shopping/shopping-lists';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it, vi } from 'vitest';

vi.mock('next/navigation', () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));

describe('component smoke tests', () => {
  it('renders an empty product grid state', () => {
    const markup = renderToStaticMarkup(
      <ToastProvider>
        <ProductGridView
          hasFailed={false}
          hasMore={false}
          isAddDisabled={false}
          isLoading={false}
          products={[]}
          sentinelRef={{ current: null }}
          onAddProduct={() => undefined}
          onLoadPage={() => undefined}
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
