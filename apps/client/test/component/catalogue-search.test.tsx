/* @vitest-environment jsdom */
import CatalogueSearch from '@/features/catalogue/catalogue-search';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const navigationMocks = vi.hoisted(() => ({
  searchParams: new URLSearchParams(),
}));

vi.mock('next/navigation', () => ({
  useSearchParams: () => navigationMocks.searchParams,
}));

describe('Catalogue search', () => {
  beforeEach(() => {
    navigationMocks.searchParams = new URLSearchParams();
    window.history.replaceState(null, '', '/markets');
  });

  afterEach(cleanup);

  it('writes a submitted Product name to the URL', () => {
    render(<CatalogueSearch />);

    fireEvent.change(screen.getByRole('searchbox'), {
      target: { value: '  milk & honey  ' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Search' }));

    expect(window.location.search).toBe('?query=milk+%26+honey');
  });

  it('reflects product name from URL navigation', () => {
    const { rerender } = render(<CatalogueSearch />);
    navigationMocks.searchParams = new URLSearchParams('query=olive%20oil');

    rerender(<CatalogueSearch />);

    expect(screen.getByRole('searchbox')).toHaveValue('olive oil');
  });
});
