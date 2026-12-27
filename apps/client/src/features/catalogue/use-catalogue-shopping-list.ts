import { useRef, useState } from 'react';

import { ShoppingApiError } from '@/infrastructure/rest-shopping-api-service';
import {
  ShoppingListClient,
  ShoppingListTabViewModel,
} from '@/lib/shopping-list';
import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';
import { defaultShoppingListId } from '@/lib/shopping-list/selection';

const conflictStatus = 409;

export type CatalogueAddResult = {
  message: string;
  list?: { id: string; name: string };
  isError?: boolean;
  offerOpenList?: boolean;
};

export function useCatalogueShoppingList(
  summaries: ShoppingListSummaryMessage[],
) {
  const [client] = useState(() => new ShoppingListClient());
  const [choice, setChoice] = useState<string>();
  const [pendingMessage, setPendingMessage] = useState<string>();
  const [result, setResult] = useState<CatalogueAddResult>();
  const adding = useRef(false);
  const savedWithoutRefresh = useRef(new Set<string>());
  const selectedId = summaries.some(list => list.id === choice)
    ? choice
    : defaultShoppingListId(summaries);

  async function add(formatId: string) {
    if (!selectedId || adding.current) return;

    const target = summaries.find(list => list.id === selectedId);
    if (!target) return;
    const { label: name } = new ShoppingListTabViewModel(target);
    const list = { id: selectedId, name };
    const itemKey = `${list.id}/${formatId}`;
    const needsRefresh = savedWithoutRefresh.current.has(itemKey);

    adding.current = true;
    setPendingMessage(needsRefresh ? 'Refreshing list…' : 'Adding item…');
    setResult(undefined);
    try {
      if (!needsRefresh) {
        try {
          await client.addItemsToList(list.id, [
            { checked: false, productFormatUid: formatId },
          ]);
        } catch (error) {
          if (
            error instanceof ShoppingApiError &&
            error.status === conflictStatus
          ) {
            setResult({
              list,
              message: `Already in ${list.name}.`,
              offerOpenList: true,
            });
          } else {
            setResult({
              isError: true,
              message:
                error instanceof Error ? error.message : 'Could not add item.',
            });
          }
          return;
        }
      }

      try {
        const detail = await client.getShoppingList(list.id, {
          resumeAfterSignIn: true,
        });
        savedWithoutRefresh.current.delete(itemKey);
        const { label } = new ShoppingListTabViewModel({
          id: list.id,
          name: detail.name,
        });
        setResult({
          list: { id: list.id, name: label },
          message: needsRefresh ? `Refreshed ${label}.` : `Added to ${label}.`,
          offerOpenList: needsRefresh,
        });
      } catch {
        savedWithoutRefresh.current.add(itemKey);
        setResult({
          list,
          message: `Item saved to ${list.name}. The list could not be refreshed.`,
          offerOpenList: true,
        });
      }
    } finally {
      adding.current = false;
      setPendingMessage(undefined);
    }
  }

  return { add, pendingMessage, result, selectedId, setChoice };
}
