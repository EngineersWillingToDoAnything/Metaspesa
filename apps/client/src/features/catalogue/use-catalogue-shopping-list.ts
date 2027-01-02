import { withBrowserSessionResume } from '@/features/identity/recover-browser-session';
import {
  getCheckoutActivity,
  useCheckoutActivity,
} from '@/features/shopping/checkout-activity';
import { useRailListSummaries } from '@/features/shopping/rail-list-summaries';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';

import { ShoppingApiError } from '@/infrastructure/rest-shopping-api-service';
import { ShoppingListClient } from '@/lib/shopping-list';
import {
  MAX_SHOPPING_ITEM_AMOUNT,
  type ShoppingListMessage,
  type ShoppingListSummaryMessage,
} from '@/lib/shopping-list-contracts';
import {
  defaultShoppingListId,
  shoppingListHref,
} from '@/lib/shopping-list/selection';

const conflictStatus = 409;

type ListState = {
  activity: ReturnType<typeof getCheckoutActivity>;
  detail?: ShoppingListMessage;
  needsRefresh?: boolean;
  pending?: boolean;
  message?: string;
  resumeShopping?: boolean;
};

type RefreshOptions = Pick<ListState, 'message' | 'resumeShopping'>;

export function useCatalogueShoppingList(
  summaries: ShoppingListSummaryMessage[],
) {
  const refreshSummaries = useRailListSummaries()?.refresh;
  const [client] = useState(() => new ShoppingListClient());
  const [choice, setChoice] = useState(() => defaultShoppingListId(summaries));
  const [lists, setLists] = useState(() => new Map<string, ListState>());
  const busy = useRef(new Set<string>());
  const workflow = useRef<AbortController>(null);
  const selectedId = summaries.some(list => list.id === choice)
    ? choice
    : defaultShoppingListId(summaries);
  const checkout = useCheckoutActivity(selectedId);
  const saved = selectedId ? lists.get(selectedId) : undefined;
  const selected = saved?.activity === checkout ? saved : undefined;
  const detail = selected?.detail;
  const items = useMemo(
    () => new Map(detail?.products.map(item => [item.productFormatId, item])),
    [detail],
  );

  const save = useCallback((id: string, state: ListState) => {
    setLists(current => new Map(current).set(id, state));
  }, []);

  useEffect(() => {
    const lifetime = new AbortController();
    workflow.current = lifetime;
    return () => lifetime.abort();
  }, []);

  const refresh = useCallback(
    async (
      id: string,
      activity: ListState['activity'],
      { message, resumeShopping }: RefreshOptions = {},
    ) => {
      try {
        const signal = workflow.current?.signal;
        if (!signal || signal.aborted) return;
        const latest = resumeShopping
          ? await withBrowserSessionResume(
              shoppingListHref(id),
              signal,
              resume => client.getShoppingList(id, resume),
            )
          : await client.getShoppingList(id);
        save(id, { activity, detail: latest, message });
      } catch {
        save(id, { activity, needsRefresh: true, resumeShopping });
      } finally {
        busy.current.delete(id);
      }
    },
    [client, save],
  );

  useEffect(() => {
    if (
      !selectedId ||
      selected ||
      checkout.pending ||
      busy.current.has(selectedId)
    ) {
      return;
    }
    busy.current.add(selectedId);
    void refresh(selectedId, checkout);
  }, [checkout, refresh, saved, selected, selectedId]);

  function selectList(id: string) {
    if (id === selectedId) return;
    if (!busy.current.has(id)) {
      setLists(current => {
        const next = new Map(current);
        next.delete(id);
        return next;
      });
    }
    setChoice(id);
  }

  function retryRefresh() {
    if (
      !selectedId ||
      !selected?.needsRefresh ||
      busy.current.has(selectedId)
    ) {
      return;
    }
    busy.current.add(selectedId);
    save(selectedId, { activity: checkout, pending: true });
    const summary = summaries.find(list => list.id === selectedId);
    const name = summary?.name ?? 'shopping list';
    void refresh(selectedId, checkout, {
      message: `Refreshed ${name}.`,
      resumeShopping: selected.resumeShopping,
    });
  }

  async function changeAmount(
    formatId: string,
    direction: 'increase' | 'decrease',
  ) {
    const signal = workflow.current?.signal;
    if (
      !selectedId ||
      !detail ||
      checkout.pending ||
      signal?.aborted ||
      busy.current.has(selectedId)
    ) {
      return;
    }
    const item = items.get(formatId);
    if (item?.checked || (!item && direction === 'decrease')) return;
    const currentAmount = item?.amount ?? 0;
    const amount =
      direction === 'increase' ? currentAmount + 1 : currentAmount - 1;
    if (amount > MAX_SHOPPING_ITEM_AMOUNT) return;

    const id = selectedId;
    const { pathname } = window.location;
    busy.current.add(id);
    save(id, { activity: checkout, detail, pending: true });

    let message: string | undefined;
    try {
      if (!item) {
        await client.addItemsToList(id, [
          { checked: false, productFormatUid: formatId },
        ]);
      } else if (amount === 0) {
        await client.removeItem(id, item.shoppingItemId);
      } else {
        await client.updateItem(id, item.shoppingItemId, { amount });
      }
      if (!item || amount === 0) void refreshSummaries?.();
    } catch (error) {
      message =
        !item &&
        error instanceof ShoppingApiError &&
        error.status === conflictStatus
          ? `Already in ${detail.name}.`
          : 'The list has been refreshed. Review the saved quantities before trying again.';
    }

    if (signal?.aborted || window.location.pathname !== pathname) {
      busy.current.delete(id);
      return;
    }

    await refresh(id, getCheckoutActivity(id), {
      message,
      resumeShopping: true,
    });
  }

  return {
    changeAmount,
    detail,
    isPending: Boolean(selected?.pending) || checkout.pending,
    items,
    message: selected?.message,
    needsRefresh: Boolean(selected?.needsRefresh),
    retryRefresh,
    selectList,
    selectedId,
  };
}

export type CatalogueShoppingList = ReturnType<typeof useCatalogueShoppingList>;
