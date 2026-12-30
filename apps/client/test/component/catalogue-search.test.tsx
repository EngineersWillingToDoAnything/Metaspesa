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

const partialPauseMs = 200;

describe('Catalogue search', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    navigationMocks.searchParams = new URLSearchParams();
    window.history.replaceState(null, '', '/markets');
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
  });

  it('writes only the latest Product name after typing pauses', () => {
    render(<CatalogueSearch />);

    fireEvent.change(screen.getByRole('searchbox'), {
      target: { value: 'mi' },
    });
    vi.advanceTimersByTime(partialPauseMs);
    fireEvent.change(screen.getByRole('searchbox'), {
      target: { value: '  milk & honey  ' },
    });
    vi.advanceTimersByTime(partialPauseMs);

    expect(window.location.search).toBe('');
    vi.runOnlyPendingTimers();

    expect(window.location.search).toBe('?query=milk+%26+honey');
  });

  it('reflects URL navigation and cancels pending edits', () => {
    const { rerender } = render(<CatalogueSearch />);
    fireEvent.change(screen.getByRole('searchbox'), {
      target: { value: 'milk' },
    });
    window.history.pushState(null, '', '/markets?query=olive%20oil');
    navigationMocks.searchParams = new URLSearchParams('query=olive%20oil');

    rerender(<CatalogueSearch />);
    vi.runOnlyPendingTimers();

    expect(screen.getByRole('searchbox')).toHaveValue('olive oil');
    expect(window.location.search).toBe('?query=olive%20oil');
  });

  it('waits for text composition to finish before searching', () => {
    render(<CatalogueSearch />);
    const search = screen.getByRole('searchbox');

    fireEvent.compositionStart(search);
    fireEvent.change(search, { target: { value: 'milk' } });
    vi.runOnlyPendingTimers();
    expect(window.location.search).toBe('');

    fireEvent.compositionEnd(search);
    vi.runOnlyPendingTimers();
    expect(window.location.search).toBe('?query=milk');
  });

  it('restores the committed search when Back changes only the Market', () => {
    const restoredUrl = '/markets?query=milk';
    const market = '00000000-0000-7000-8000-000000000001';
    window.history.replaceState(null, '', `${restoredUrl}&market=${market}`);
    navigationMocks.searchParams = new URLSearchParams(window.location.search);
    render(<CatalogueSearch />);

    const search = screen.getByRole('searchbox');
    fireEvent.change(search, { target: { value: 'oats' } });
    window.history.replaceState(null, '', restoredUrl);
    fireEvent.popState(window);
    vi.runOnlyPendingTimers();

    expect(search).toHaveValue('milk');
    expect(window.location.search).toBe('?query=milk');
  });
});
