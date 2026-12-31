import { RefObject } from 'react';

import { MarketProductMessage } from '@/lib/market-contracts';

import ProductCard from './product-card';
import { EmptyState, LoadingState, RetryButton } from './product-grid-states';
import type { CatalogueShoppingList } from './use-catalogue-shopping-list';

import styles from './catalogue.module.css';

export function ProductGridView({
  hasFailed,
  hasMore,
  isLoading,
  products,
  shopping,
  onLoadPage,
  sentinelRef,
}: Readonly<{
  hasFailed: boolean;
  hasMore: boolean;
  isLoading: boolean;
  products: MarketProductMessage[];
  shopping: Pick<
    CatalogueShoppingList,
    'changeAmount' | 'detail' | 'isPending' | 'items'
  >;
  onLoadPage: () => void;
  sentinelRef: RefObject<HTMLDivElement | null>;
}>) {
  const hasFormats = products.some(product => product.formats.length > 0);
  if (!hasFormats && !hasMore && !isLoading && !hasFailed) {
    return <EmptyState />;
  }

  return (
    <>
      <div className={styles.products}>
        {products.flatMap(product =>
          product.formats.map(format => (
            <ProductCard
              key={`${product.id}:${format.id}`}
              format={format}
              isPending={shopping.isPending}
              item={shopping.items.get(format.id)}
              listId={shopping.detail?.id}
              product={product}
              onChangeAmount={shopping.changeAmount}
            />
          )),
        )}
      </div>
      {isLoading ? <LoadingState /> : null}
      {hasFailed ? <RetryButton onRetry={onLoadPage} /> : null}
      {hasMore && !hasFailed ? (
        <div ref={sentinelRef} className={styles.pageControl}>
          <button
            className={styles.button}
            disabled={isLoading}
            type="button"
            onClick={onLoadPage}
          >
            Load more
          </button>
        </div>
      ) : null}
    </>
  );
}
