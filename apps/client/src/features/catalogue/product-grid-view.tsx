import { RefObject } from 'react';

import { MarketProductMessage } from '@/lib/market-contracts';

import ProductCard from './product-card';
import { EmptyState, LoadingState, RetryButton } from './product-grid-states';

import styles from './catalogue.module.css';

export function ProductGridView({
  hasFailed,
  hasMore,
  isLoading,
  isAddDisabled,
  products,
  onAddProduct,
  onLoadPage,
  sentinelRef,
}: Readonly<{
  hasFailed: boolean;
  hasMore: boolean;
  isLoading: boolean;
  isAddDisabled: boolean;
  products: MarketProductMessage[];
  onAddProduct: (formatId: string) => void;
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
              isAddDisabled={isAddDisabled}
              product={product}
              onAdd={() => onAddProduct(format.id)}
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
