'use client';

import { useRef } from 'react';

import { useInfiniteScroll } from '@/lib/hooks/use-infinite-scroll';
import { MarketFilter } from '@/lib/market-api-service';
import { MarketProductsResult } from '@/lib/market-contracts';

import { usePaginatedMarketProducts } from './use-paginated-market-products';

export function useProductGridController({
  filter,
  initialPage,
}: Readonly<{
  filter: MarketFilter;
  initialPage: MarketProductsResult;
}>) {
  const sentinelRef = useRef<HTMLDivElement | null>(null);
  const { hasFailed, hasMore, isLoading, loadNextPage, products } =
    usePaginatedMarketProducts({
      filter,
      initialPage,
    });

  useInfiniteScroll({
    hasMore: hasMore && !hasFailed && !isLoading,
    onLoadMore: loadNextPage,
    sentinelRef,
  });

  return {
    hasFailed,
    hasMore,
    isLoading,
    loadNextPage,
    products,
    sentinelRef,
  };
}
