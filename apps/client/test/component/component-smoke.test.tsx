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
            id: '7',
            name: 'Groceries',
            products: [
              {
                amount: 1,
                brand: 'Brand',
                checked: true,
                marketName: 'Market',
                name: 'Milk',
                quantity: { amount: 1, unit: 'l' },
                shoppingItemId: '1',
                unitPrice: { amount: 1.25, currency: 'EUR' },
              },
            ],
          }}
          initialShoppingListSummaries={[{ id: '7', name: 'Groceries' }]}
          initialSelectedListId="7"
        />
      </ToastProvider>,
    );

    expect(markup).toContain('Groceries');
    expect(markup).toContain('Checked estimate');
    expect(markup).toContain('€1.25');
  });
});
