/* @vitest-environment jsdom */
import ProductCard from '@/features/catalogue/product-card';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';

import './next-image-mock';

const format = {
  currentPrice: { amount: 1.29, currency: 'EUR' },
  id: 'bottle',
  imageUrl: 'https://example.test/milk.png',
  observedOn: '2026-08-20',
  quantity: { amount: 1, unit: 'l' },
};

const product = {
  brand: 'Dairy Co.',
  formats: [format],
  id: 'milk',
  market: { id: '1', name: 'Mercadona' },
  name: 'Whole Milk',
};

function renderProductCard(onAdd = vi.fn()) {
  render(
    <ProductCard
      format={format}
      listId="list"
      product={product}
      onChangeAmount={onAdd}
    />,
  );
  return { onAdd };
}

describe('product card component', () => {
  afterEach(cleanup);

  it('renders a product photo without the illustrated background', () => {
    renderProductCard();

    const image = screen.getByAltText('');
    expect(image).toHaveAttribute('src', 'https://example.test/milk.png');
    expect(image.parentElement).not.toHaveAttribute('data-unit');
  });

  it('renders the unit-specific illustration when a photo is missing', () => {
    const { container } = render(
      <ProductCard
        format={{ ...format, imageUrl: undefined }}
        product={product}
        onChangeAmount={vi.fn()}
      />,
    );

    expect(screen.queryByAltText('')).not.toBeInTheDocument();
    expect(
      container.querySelector('[data-unit="l"] [data-quantity="1 l"]'),
    ).toBeInTheDocument();
  });

  it('shows the Product name, Brand, Market, package quantity and pack price', () => {
    renderProductCard();

    expect(screen.getByText('Dairy Co.')).toBeInTheDocument();
    expect(screen.getByText('Mercadona')).toBeInTheDocument();
    expect(screen.getByText('Whole Milk')).toBeInTheDocument();
    expect(screen.getByText('€1.29')).toBeInTheDocument();
    expect(screen.getByText('1 l')).toBeInTheDocument();
  });

  it('calls add handler from add button', () => {
    const { onAdd } = renderProductCard();

    fireEvent.click(screen.getByRole('button', { name: /add/i }));

    expect(onAdd).toHaveBeenCalledExactlyOnceWith(format.id, 'increase');
  });

  it.each([
    { amount: 1, unit: 'unit' },
    { amount: 0, unit: 'g' },
  ])('keeps pack information for a $amount $unit format', quantity => {
    render(
      <ProductCard
        format={{ ...format, quantity }}
        product={product}
        onChangeAmount={vi.fn()}
      />,
    );
    expect(screen.getByText('€1.29')).toBeVisible();
    expect(
      screen.getByText(`${quantity.amount} ${quantity.unit}`),
    ).toBeVisible();
    expect(screen.getByText('per pack')).toBeVisible();
  });
});
