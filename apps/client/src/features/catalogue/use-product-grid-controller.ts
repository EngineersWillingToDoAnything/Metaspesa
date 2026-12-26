'use client';

import { useToast } from '@/app/(protected)/components/toast-provider';
import { useRef, useState } from 'react';

import { useInfiniteScroll } from '@/lib/hooks/use-infinite-scroll';
import { MarketFilter } from '@/lib/market-api-service';
import { MarketProductsResult } from '@/lib/market-contracts';
import { ShoppingListClient } from '@/lib/shopping-list';
import { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

import { usePaginatedMarketProducts } from './use-paginated-market-products';

export function useProductGridController({
  filter,
  initialPage,
  initialShoppingListSummaries,
}: Readonly<{
  filter: MarketFilter;
  initialPage: MarketProductsResult;
  initialShoppingListSummaries: ShoppingListSummaryMessage[];
}>) {
  const sentinelRef = useRef<HTMLDivElement | null>(null);
  const [selectedProduct, setSelectedProduct] = useState<{
    formatId: string;
    name: string;
  }>();
  const [shoppingListSummaries, setShoppingListSummaries] = useState(
    initialShoppingListSummaries,
  );
  const { showToast } = useToast();
  const client = new ShoppingListClient();
  const { hasFailed, hasMore, isLoading, loadNextPage, products } =
    usePaginatedMarketProducts({
      filter,
      initialPage,
    });
  const [isModalOpen, setIsModalOpen] = useState(false);

  useInfiniteScroll({
    hasMore: hasMore && !hasFailed && !isLoading,
    onLoadMore: loadNextPage,
    sentinelRef,
  });

  function openAddToListModal(name: string, formatId: string) {
    setSelectedProduct({ formatId, name });
    setIsModalOpen(true);
  }

  function closeAddToListModal() {
    setIsModalOpen(false);
  }

  async function addSelectedProductToList(listId: string) {
    if (!selectedProduct) {
      return;
    }
    await client.addItemsToList(listId, [
      {
        checked: false,
        productFormatUid: selectedProduct.formatId,
      },
    ]);
    const summaries = await client.getShoppingListSummaries();
    setShoppingListSummaries(summaries);
    const listName = summaries.find(summary => summary.id === listId)?.name;
    showToast({
      message: `Item added to ${listName ?? 'Temporary List'}.`,
      tone: 'success',
    });
  }

  async function handleCreateList() {
    closeAddToListModal();
    try {
      const id = await client.createShoppingList();
      await addSelectedProductToList(id);
    } catch (requestError) {
      showToast({
        message:
          requestError instanceof Error
            ? requestError.message
            : 'Could not add item to shopping list.',
        tone: 'error',
      });
    }
  }

  async function handleSelectList(listId: string) {
    closeAddToListModal();
    try {
      await addSelectedProductToList(listId);
    } catch (requestError) {
      showToast({
        message:
          requestError instanceof Error
            ? requestError.message
            : 'Could not add item to shopping list.',
        tone: 'error',
      });
    }
  }

  return {
    closeAddToListModal,
    handleCreateList,
    handleSelectList,
    hasFailed,
    hasMore,
    isLoading,
    isModalOpen,
    loadNextPage,
    openAddToListModal,
    products,
    selectedProduct,
    sentinelRef,
    shoppingListSummaries,
  };
}
