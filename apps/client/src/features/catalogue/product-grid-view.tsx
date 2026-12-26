import { RefObject } from 'react';

import { MarketProductMessage } from '@/lib/market-contracts';
import { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

import AddToListModal from './add-to-list-modal';
import ProductCard from './product-card';
import { EmptyState, LoadingState, RetryButton } from './product-grid-states';

import styles from './catalogue.module.css';

export function ProductGridView({
  hasFailed,
  hasMore,
  isLoading,
  isModalOpen,
  products,
  onAddProduct,
  onCloseModal,
  onCreateList,
  onLoadPage,
  onSelectList,
  selectedProduct,
  sentinelRef,
  shoppingListSummaries,
}: Readonly<{
  hasFailed: boolean;
  hasMore: boolean;
  isLoading: boolean;
  isModalOpen: boolean;
  products: MarketProductMessage[];
  onAddProduct: (name: string, formatId: string) => void;
  onCloseModal: () => void;
  onCreateList: () => void;
  onLoadPage: () => void;
  onSelectList: (listId: string) => void;
  selectedProduct?: { name: string };
  sentinelRef: RefObject<HTMLDivElement | null>;
  shoppingListSummaries: ShoppingListSummaryMessage[];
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
              product={product}
              onAdd={() => onAddProduct(product.name, format.id)}
            />
          )),
        )}
      </div>
      {isLoading && <LoadingState />}
      {hasFailed && <RetryButton onRetry={onLoadPage} />}
      {hasMore && !hasFailed && (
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
      )}
      <AddToListModal
        isOpen={isModalOpen}
        productName={selectedProduct?.name}
        shoppingListSummaries={shoppingListSummaries}
        onClose={onCloseModal}
        onCreateList={onCreateList}
        onSelectList={onSelectList}
      />
    </>
  );
}
