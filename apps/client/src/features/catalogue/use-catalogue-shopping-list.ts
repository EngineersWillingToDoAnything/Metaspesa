import { useRef, useState } from 'react';

import { ShoppingApiError } from '@/infrastructure/rest-shopping-api-service';
import { ShoppingListClient } from '@/lib/shopping-list';
import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';
import { defaultShoppingListId } from '@/lib/shopping-list/selection';

const conflictStatus = 409;

export type CatalogueAddResult = {
  message: string;
  list?: { id: string; name: string };
  isError?: boolean;
};

export function useCatalogueShoppingList(
  summaries: ShoppingListSummaryMessage[],
) {
  const [client] = useState(() => new ShoppingListClient());
  const [choice, setChoice] = useState<string>();
  const [isAdding, setIsAdding] = useState(false);
  const [result, setResult] = useState<CatalogueAddResult>();
  const adding = useRef(false);
  const savedWithoutRefresh = useRef(new Set<string>());
  const selectedId = summaries.some(list => list.id === choice)
    ? choice
    : defaultShoppingListId(summaries);

  async function add(formatId: string) {
    if (!selectedId || adding.current) return;

    const target = summaries.find(list => list.id === selectedId);
    const list = { id: selectedId, name: target?.name ?? 'Temporary List' };
    const itemKey = `${list.id}/${formatId}`;
    const savedMessage = `Added to ${list.name}. Open the list to see the saved item.`;
    if (savedWithoutRefresh.current.has(itemKey)) {
      setResult({ list, message: savedMessage });
      return;
    }

    adding.current = true;
    setIsAdding(true);
    setResult(undefined);
    try {
      try {
        await client.addItemsToList(list.id, [
          { checked: false, productFormatUid: formatId },
        ]);
      } catch (error) {
        if (
          error instanceof ShoppingApiError &&
          error.status === conflictStatus
        ) {
          setResult({ list, message: `Already in ${list.name}.` });
        } else {
          setResult({
            isError: true,
            message:
              error instanceof Error ? error.message : 'Could not add item.',
          });
        }
        return;
      }

      try {
        const detail = await client.getShoppingList(list.id, {
          resumeAfterSignIn: true,
        });
        const refreshedList = { ...list, name: detail.name ?? list.name };
        setResult({
          list: refreshedList,
          message: `Added to ${refreshedList.name}.`,
        });
      } catch {
        savedWithoutRefresh.current.add(itemKey);
        setResult({ list, message: savedMessage });
      }
    } finally {
      adding.current = false;
      setIsAdding(false);
    }
  }

  return { add, isAdding, result, selectedId, setChoice };
}
