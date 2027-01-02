/* @vitest-environment jsdom */
import { ToastProvider } from '@/app/(protected)/components/toast-provider';
import ProductGrid from '@/features/catalogue/product-grid';
import {
  act,
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import type {
  MarketProductMessage,
  MarketProductsResult,
} from '@/lib/market-contracts';

const privateCart = {
  coOwnerLabels: [] as string[],
  color: 'green',
  icon: 'cart',
  itemCount: 0,
} as const;

const navigationMocks = vi.hoisted(() => ({
  searchParams: new URLSearchParams(),
}));

const marketServiceMocks = vi.hoisted(() => ({ getMarketProducts: vi.fn() }));

vi.mock('@/infrastructure/rest-market-api-service', () => ({
  default: class {
    getMarketProducts = marketServiceMocks.getMarketProducts;
  },
}));

vi.mock('next/navigation', () => ({
  useSearchParams: () => navigationMocks.searchParams,
}));

function product(name: string, market = 'Mercadona'): MarketProductMessage {
  return {
    brand: 'Hacendado',
    formats: [
      {
        currentPrice: { amount: 1.29, currency: 'EUR' },
        id: `${name}-format`,
        observedOn: '2026-08-20',
        quantity: { amount: 1, unit: 'l' },
      },
    ],
    id: name,
    market: { id: market, name: market },
    name,
  };
}

function page(
  items: MarketProductMessage[],
  pageNumber = 1,
  totalPages = 1,
): MarketProductsResult {
  return {
    items,
    page: pageNumber,
    pageSize: 24,
    totalItems: items.length,
    totalPages,
  };
}

function grid() {
  return (
    <ToastProvider>
      <ProductGrid shoppingListSummaries={[]} />
    </ToastProvider>
  );
}

describe('product grid component', () => {
  beforeEach(() => {
    navigationMocks.searchParams = new URLSearchParams();
    marketServiceMocks.getMarketProducts
      .mockReset()
      .mockResolvedValue(page([product('Whole Milk')]));
  });
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('loads the selected list again before enabling checkout and quantity controls', async () => {
    const listId = '00000000-0000-7000-8000-000000000007';
    const itemId = '00000000-0000-7000-8000-000000000001';
    const pending = Promise.withResolvers<Response>();
    const fetcher = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Connection lost'))
      .mockReturnValueOnce(pending.promise);
    vi.stubGlobal('fetch', fetcher);

    render(
      <ProductGrid
        shoppingListSummaries={[{ ...privateCart, id: listId, name: 'Weekly' }]}
      />,
    );

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not refresh the shopping list.',
    );
    expect(screen.getByRole('button', { name: 'Checkout' })).toBeDisabled();
    fireEvent.click(screen.getByRole('button', { name: 'Retry refresh' }));
    expect(screen.getByRole('button', { name: 'Checkout' })).toBeDisabled();

    pending.resolve(
      Response.json({
        id: listId,
        items: [
          {
            amount: 1,
            brand: 'Brand',
            checked: true,
            id: itemId,
            market: { ...privateCart, id: itemId, name: 'Market' },
            productFormatId: itemId,
            productName: 'Milk',
            quantity: { amount: 1, unit: 'l' },
            unitPrice: { amount: 1, currency: 'EUR' },
          },
        ],
        name: 'Weekly',
      }),
    );

    expect(
      await screen.findByRole('link', { name: 'Checkout' }),
    ).toHaveAttribute('href', `/shopping?listId=${listId}&checkout=1`);
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(fetcher.mock.calls.map(([url, init]) => [url, init.method])).toEqual(
      [
        [expect.stringMatching(`/shopping-lists/${listId}$`), 'GET'],
        [expect.stringMatching(`/shopping-lists/${listId}$`), 'GET'],
      ],
    );
  });

  it('lets a Shopper switch from the default list to a named destination', async () => {
    const weeklyId = '00000000-0000-7000-8000-000000000009';
    vi.stubGlobal(
      'fetch',
      vi
        .fn()
        .mockImplementation(() =>
          Promise.resolve(
            Response.json({ id: weeklyId, items: [], name: 'Weekly' }),
          ),
        ),
    );
    render(
      <ProductGrid
        shoppingListSummaries={[
          { ...privateCart, id: 'groceries', name: 'Groceries' },
          { ...privateCart, id: weeklyId, name: 'Weekly' },
        ]}
      />,
    );

    const picker = screen.getByRole('button', {
      name: 'Switch shopping list: Groceries',
    });
    fireEvent.click(picker);
    const choices = within(screen.getByRole('group', { name: 'List choices' }));
    expect(
      choices.queryByRole('button', { name: 'Create shopping list' }),
    ).toBeNull();
    const weekly = choices.getByRole('button', { name: 'Weekly' });
    weekly.focus();
    fireEvent.keyDown(weekly, { key: 'Escape' });
    expect(picker).toHaveFocus();
    expect(picker).toHaveAttribute('aria-expanded', 'false');
    fireEvent.click(picker);
    fireEvent.click(weekly);
    expect(
      screen.getByRole('button', { name: 'Switch shopping list: Weekly' }),
    ).toHaveFocus();
    expect(screen.getByRole('link', { name: 'Manage list' })).toHaveAttribute(
      'href',
      `/shopping?listId=${weeklyId}`,
    );
    expect(
      await screen.findByRole('button', { name: /^Add Whole Milk/ }),
    ).toBeEnabled();
  });

  it('offers Shopping when a Shopper has no destination list', async () => {
    render(grid());

    expect(screen.getByRole('link', { name: 'Manage lists' })).toHaveAttribute(
      'href',
      '/shopping',
    );
    await screen.findByRole('heading', { name: 'Whole Milk' });
    expect(
      screen.queryByRole('button', { name: /^Add Whole Milk/ }),
    ).toBeNull();
  });

  it('renders each Product Format as a separate card with its own quantity and pack price', async () => {
    const milk = product('Whole Milk');
    milk.formats.push({
      currentPrice: { amount: 2.29, currency: 'EUR' },
      id: 'large-milk-format',
      observedOn: '2026-08-20',
      quantity: { amount: 2, unit: 'l' },
    });
    marketServiceMocks.getMarketProducts.mockResolvedValue(page([milk]));

    render(grid());

    const [regular, large] = await screen.findAllByRole('article');
    expect(within(regular).getByText('1 l')).toBeVisible();
    expect(within(large).getByText('2 l')).toBeVisible();
    expect(within(large).getByText('€2.29')).toBeVisible();
    expect(within(large).getByText('€1.15/L')).toBeVisible();
  });

  it('keeps API order across Markets and retries the failed next page', async () => {
    marketServiceMocks.getMarketProducts
      .mockResolvedValueOnce(
        page([product('Apple'), product('Bread', 'Hiperdino')], 1, 2),
      )
      .mockRejectedValueOnce(new Error('Unavailable'))
      .mockResolvedValueOnce(page([product('Carrots')], 2, 2));
    render(grid());

    fireEvent.click(await screen.findByRole('button', { name: 'Load more' }));
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not load products',
    );
    expect(screen.getByRole('heading', { name: 'Bread' })).toBeVisible();
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));

    await screen.findByRole('heading', { name: 'Carrots' });
    expect(
      screen.getAllByRole('heading').map(heading => heading.textContent),
    ).toEqual(['Apple', 'Bread', 'Carrots']);
    expect(
      marketServiceMocks.getMarketProducts.mock.calls.map(
        ([filter]) => filter.page,
      ),
    ).toEqual([1, 2, 2]);
    expect(screen.queryByRole('button', { name: 'Load more' })).toBeNull();
  });

  it.each([
    {
      expectedFilter: { search: 'olive oil' },
      label: 'search',
      params: 'query=olive+oil&brand=Old&marketId=1&sort=priceDesc',
    },
    {
      expectedFilter: { marketId: ['00000000-0000-7000-8000-000000000001'] },
      label: 'Market',
      params: 'market=00000000-0000-7000-8000-000000000001',
    },
  ])(
    'starts at page one after changing $label and discards the previous page',
    async ({ expectedFilter, params }) => {
      const latePage = Promise.withResolvers<MarketProductsResult>();
      marketServiceMocks.getMarketProducts
        .mockResolvedValueOnce(page([product('Whole Milk')], 1, 2))
        .mockReturnValueOnce(latePage.promise)
        .mockResolvedValueOnce(page([product('Olive Oil')]));
      const { rerender } = render(grid());

      fireEvent.click(await screen.findByRole('button', { name: 'Load more' }));
      expect(
        screen.getByText('Loading products', { exact: false }),
      ).toBeVisible();
      navigationMocks.searchParams = new URLSearchParams(params);
      rerender(grid());

      expect(
        await screen.findByRole('heading', { name: 'Olive Oil' }),
      ).toBeVisible();
      await act(async () => {
        latePage.resolve(page([product('Skimmed Milk')], 2, 2));
        await latePage.promise;
      });
      expect(screen.queryByRole('heading', { name: /milk/i })).toBeNull();
      expect(marketServiceMocks.getMarketProducts).toHaveBeenLastCalledWith({
        page: 1,
        pageSize: 24,
        ...expectedFilter,
      });
    },
  );

  it('distinguishes a first-page error from an empty result after retry', async () => {
    marketServiceMocks.getMarketProducts
      .mockRejectedValueOnce(new Error('Unavailable'))
      .mockResolvedValueOnce(page([]));
    render(grid());

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not load products',
    );
    expect(screen.queryByText('No products found')).toBeNull();
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(await screen.findByText('No products found')).toBeVisible();
  });
});
