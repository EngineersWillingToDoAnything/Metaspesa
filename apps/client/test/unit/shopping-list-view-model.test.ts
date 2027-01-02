/* eslint-disable @typescript-eslint/no-magic-numbers */
import { describe, expect, it } from 'vitest';

import {
  ShoppingListTabsViewModel,
  ShoppingListViewModel,
} from '@/lib/shopping-list';

const privateCart = {
  coOwnerLabels: [] as string[],
  color: 'green',
  icon: 'cart',
  itemCount: 0,
} as const;

describe('ShoppingListViewModel', () => {
  it('creates an empty named list view model', () => {
    const viewModel = new ShoppingListViewModel({
      id: '7',
      name: 'Groceries',
      products: [],
    });

    expect(viewModel.listName).toBe('Groceries');
    expect(viewModel.progress.checkedCount).toBe(0);
    expect(viewModel.progress.totalCount).toBe(0);
    expect(viewModel.checkedTotal).toBe('—');
  });

  it('formats totals by currency, package quantities, and check progress', () => {
    const viewModel = new ShoppingListViewModel({
      id: '7',
      name: 'Groceries',
      products: [
        {
          amount: 3,
          brand: 'Brand',
          checked: false,
          marketName: 'Market',
          name: 'Milk',
          productFormatId: 'format-1',
          quantity: { amount: 0.75, unit: 'l' },
          shoppingItemId: '1',
          unitPrice: { amount: 1.2, currency: 'EUR' },
        },
        {
          amount: 2,
          brand: 'Brand',
          checked: true,
          marketName: 'Market',
          name: 'Bread',
          productFormatId: 'format-2',
          quantity: { amount: 1, unit: 'unit' },
          shoppingItemId: '2',
          unitPrice: { amount: 2.35, currency: 'GBP' },
        },
        {
          amount: 1,
          brand: 'Brand',
          checked: true,
          marketName: 'Market',
          name: 'Eggs',
          productFormatId: 'format-3',
          quantity: { amount: 6, unit: 'unit' },
          shoppingItemId: '3',
          unitPrice: { amount: 2, currency: 'EUR' },
        },
      ],
    });

    expect(viewModel.listName).toBe('Groceries');
    expect(viewModel.checkedTotal).toBe('€2.00 + £4.70');
    expect(viewModel.progress.checkedCount).toBe(2);
    expect(viewModel.progress.totalCount).toBe(3);
    expect(viewModel.items.map(item => item.item.name)).toEqual([
      'Milk',
      'Bread',
      'Eggs',
    ]);
    expect(viewModel.items.map(item => item.price)).toEqual([
      '€3.60',
      '£4.70',
      '€2.00',
    ]);
    expect(viewModel.items[0].packageSize).toBe('0.75 l');
  });
});

describe('ShoppingListTabsViewModel', () => {
  it('creates one tab per shopping list summary', () => {
    const viewModel = new ShoppingListTabsViewModel([
      { ...privateCart, id: '8', name: 'Pantry' },
      { ...privateCart, id: '7', name: 'Groceries' },
    ]);

    expect(viewModel.tabs).toHaveLength(2);
  });

  it('formats named list tab label', () => {
    const viewModel = new ShoppingListTabsViewModel([
      { ...privateCart, id: '7', name: 'Groceries' },
    ]);

    expect(viewModel.tabs[0].label).toBe('Groceries');
  });

  it('marks the selected named tab active', () => {
    const viewModel = new ShoppingListTabsViewModel(
      [{ ...privateCart, id: '7', name: 'Groceries' }],
      '7',
    );

    expect(viewModel.tabs[0].active).toBe(true);
  });

  it('has no tabs when there are no shopping lists', () => {
    const viewModel = new ShoppingListTabsViewModel([]);

    expect(viewModel.tabs).toEqual([]);
  });

  it('sorts tabs alphabetically', () => {
    const viewModel = new ShoppingListTabsViewModel(
      [
        { ...privateCart, id: '7', name: 'Vegetables' },
        { ...privateCart, id: '8', name: 'Fruits' },
        { ...privateCart, id: '9', name: 'Dairy' },
      ],
      undefined,
    );

    expect(viewModel.tabs).toHaveLength(3);
    expect(viewModel.tabs[0].label).toBe('Dairy');
    expect(viewModel.tabs[1].label).toBe('Fruits');
    expect(viewModel.tabs[2].label).toBe('Vegetables');
  });
});
