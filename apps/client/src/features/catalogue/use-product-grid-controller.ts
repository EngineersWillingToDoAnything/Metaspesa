'use client';

import { useToast } from '@/app/(protected)/components/toast-provider';
import { useRailListSummaries } from '@/features/shopping/rail-list-summaries';
import { useRef, useState } from 'react';

import { useInfiniteScroll } from '@/lib/hooks/use-infinite-scroll';
import { MarketFilter } from '@/lib/market-api-service';
import { MarketProductsResult } from '@/lib/market-contracts';
import { ShoppingListClient } from '@/lib/shopping-list';
import { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

import { usePaginatedMarketProducts } from './use-paginated-market-products';

export type ProductFormatSelection = {
  formatId: string;
  productName: string;
};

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
  const [selectedFormat, setSelectedFormat] =
    useState<ProductFormatSelection>();
  const [shoppingListSummaries, setShoppingListSummaries] = useState(
    initialShoppingListSummaries,
  );
  const { showToast } = useToast();
  const rail = useRailListSummaries();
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

  function openAddToListModal(format: ProductFormatSelection) {
    setSelectedFormat(format);
    setIsModalOpen(true);
  }

  function closeAddToListModal() {
    setIsModalOpen(false);
  }

  async function addSelectedProductToList(listId: string) {
    if (!selectedFormat) {
      return;
    }
    await client.addItemsToList(listId, [
      {
        checked: false,
        productFormatUid: selectedFormat.formatId,
      },
    ]);
    const summaries = await client.getShoppingListSummaries();
    setShoppingListSummaries(summaries);
    rail?.setSummaries(summaries);
    const listName = summaries.find(summary => summary.id === listId)?.name;
    showToast({
      message: `Item added to ${listName ?? 'Temporary List'}.`,
      tone: 'success',
    });
  }

  async function handleCreateList() {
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
    selectedFormat,
    sentinelRef,
    shoppingListSummaries,
  };
}
