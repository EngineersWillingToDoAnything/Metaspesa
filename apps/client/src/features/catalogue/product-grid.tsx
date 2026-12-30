'use client';

import { catalogueMarket } from '@/features/identity/destination';
import { useRailListSummaries } from '@/features/shopping/rail-list-summaries';
import { useSearchParams } from 'next/navigation';
import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';

import RestMarketApiService from '@/infrastructure/rest-market-api-service';
import { MarketFilter } from '@/lib/market-api-service';
import { MarketProductsResult } from '@/lib/market-contracts';
import { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

import { CatalogueListPicker } from './catalogue-list-picker';
import { LoadingState, RetryButton } from './product-grid-states';
import { ProductGridView } from './product-grid-view';
import { useCatalogueShoppingList } from './use-catalogue-shopping-list';
import { useProductGridController } from './use-product-grid-controller';

import styles from './catalogue.module.css';

const PAGE_SIZE = 24;

function LoadedProductGrid({
  filter,
  initialPage,
  isAddDisabled,
  onAddProduct,
}: Readonly<{
  filter: MarketFilter;
  initialPage: MarketProductsResult;
  isAddDisabled: boolean;
  onAddProduct: (formatId: string) => void;
}>) {
  const controller = useProductGridController({
    filter,
    initialPage,
  });

  return (
    <ProductGridView
      hasFailed={controller.hasFailed}
      hasMore={controller.hasMore}
      isAddDisabled={isAddDisabled}
      isLoading={controller.isLoading}
      products={controller.products}
      sentinelRef={controller.sentinelRef}
      onAddProduct={onAddProduct}
      onLoadPage={controller.loadNextPage}
    />
  );
}

function MarketProducts({
  filter,
  isAddDisabled,
  onAddProduct,
}: Readonly<{
  filter: MarketFilter;
  isAddDisabled: boolean;
  onAddProduct: (formatId: string) => void;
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
      isAddDisabled={isAddDisabled}
      onAddProduct={onAddProduct}
    />
  );
}

export default function ProductGrid({
  header,
  shoppingListSummaries,
}: Readonly<{
  header?: ReactNode;
  shoppingListSummaries: ShoppingListSummaryMessage[];
}>) {
  const params = useSearchParams();
  const summaries = useRailListSummaries()?.summaries ?? shoppingListSummaries;
  const shopping = useCatalogueShoppingList(summaries);
  const bodyRef = useRef<HTMLDivElement>(null);
  const listPickerRef = useRef<HTMLElement>(null);
  const query = params.get('query')?.trim() ?? '';
  const market = catalogueMarket(params);
  const filter: MarketFilter = useMemo(
    () => ({
      marketId: market ? [market] : undefined,
      page: 1,
      pageSize: PAGE_SIZE,
      search: query || undefined,
    }),
    [market, query],
  );

  useEffect(() => {
    const body = bodyRef.current;
    const picker = listPickerRef.current;
    if (!body || !picker || typeof ResizeObserver === 'undefined') return;

    const reservePickerHeight = () => {
      body.style.setProperty(
        '--catalogue-picker-height',
        `${picker.getBoundingClientRect().height}px`,
      );
    };

    const observer = new ResizeObserver(reservePickerHeight);
    observer.observe(picker, { box: 'border-box' });
    reservePickerHeight();
    return () => observer.disconnect();
  }, []);

  return (
    <div ref={bodyRef} className={styles.catalogueBody}>
      <CatalogueListPicker
        ref={listPickerRef}
        canCheckout={shopping.canCheckout}
        hasCheckoutAvailabilityError={shopping.hasCheckoutAvailabilityError}
        pendingMessage={shopping.pendingMessage}
        result={shopping.result}
        selectedId={shopping.selectedId}
        summaries={summaries}
        onRetryCheckoutAvailability={shopping.retryCheckoutAvailability}
        onRetryRefresh={shopping.retryRefresh}
        onSelect={shopping.setChoice}
      />
      <div className={styles.results}>
        {header}
        <MarketProducts
          key={JSON.stringify([query, market])}
          filter={filter}
          isAddDisabled={
            !shopping.selectedId || Boolean(shopping.pendingMessage)
          }
          onAddProduct={shopping.add}
        />
      </div>
    </div>
  );
}
