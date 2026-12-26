'use client';

import { useSearchParams } from 'next/navigation';
import { useEffect, useMemo, useState } from 'react';

import RestMarketApiService from '@/infrastructure/rest-market-api-service';
import { MarketFilter } from '@/lib/market-api-service';
import { MarketProductsResult } from '@/lib/market-contracts';
import { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

import { LoadingState, RetryButton } from './product-grid-states';
import { ProductGridView } from './product-grid-view';
import { useProductGridController } from './use-product-grid-controller';

const PAGE_SIZE = 24;

function LoadedProductGrid({
  filter,
  initialPage,
  shoppingListSummaries,
}: Readonly<{
  filter: MarketFilter;
  initialPage: MarketProductsResult;
  shoppingListSummaries: ShoppingListSummaryMessage[];
}>) {
  const controller = useProductGridController({
    filter,
    initialPage,
    initialShoppingListSummaries: shoppingListSummaries,
  });

  return (
    <ProductGridView
      hasFailed={controller.hasFailed}
      hasMore={controller.hasMore}
      isLoading={controller.isLoading}
      isModalOpen={controller.isModalOpen}
      products={controller.products}
      selectedProduct={controller.selectedProduct}
      sentinelRef={controller.sentinelRef}
      shoppingListSummaries={controller.shoppingListSummaries}
      onAddProduct={controller.openAddToListModal}
      onCloseModal={controller.closeAddToListModal}
      onCreateList={controller.handleCreateList}
      onLoadPage={controller.loadNextPage}
      onSelectList={controller.handleSelectList}
    />
  );
}

function MarketProducts({
  filter,
  shoppingListSummaries,
}: Readonly<{
  filter: MarketFilter;
  shoppingListSummaries: ShoppingListSummaryMessage[];
}>) {
  const [page, setPage] = useState<MarketProductsResult>();
  const [error, setError] = useState(false);
  const [retry, setRetry] = useState(0);

  useEffect(() => {
    let cancelled = false;
    new RestMarketApiService().getMarketProducts(filter).then(
      result => {
        if (!cancelled) setPage(result);
      },
      () => {
        if (!cancelled) setError(true);
      },
    );
    return () => {
      cancelled = true;
    };
  }, [filter, retry]);

  if (error) {
    return (
      <RetryButton
        onRetry={() => {
          setError(false);
          setRetry(value => value + 1);
        }}
      />
    );
  }
  if (!page) {
    return <LoadingState />;
  }
  return (
    <LoadedProductGrid
      filter={filter}
      initialPage={page}
      shoppingListSummaries={shoppingListSummaries}
    />
  );
}

export default function ProductGrid({
  shoppingListSummaries,
}: Readonly<{
  shoppingListSummaries: ShoppingListSummaryMessage[];
}>) {
  const params = useSearchParams();
  const query = params.get('query') ?? '';
  const filter: MarketFilter = useMemo(
    () => ({
      page: 1,
      pageSize: PAGE_SIZE,
      query: query || undefined,
    }),
    [query],
  );

  return (
    <MarketProducts
      key={query}
      filter={filter}
      shoppingListSummaries={shoppingListSummaries}
    />
  );
}
