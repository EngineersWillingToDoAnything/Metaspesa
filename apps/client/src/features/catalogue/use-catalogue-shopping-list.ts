import { withBrowserSessionResume } from '@/features/identity/recover-browser-session';
import {
  getCheckoutActivity,
  useCheckoutActivity,
} from '@/features/shopping/checkout-activity';
import { useCallback, useEffect, useRef, useState } from 'react';

import { ShoppingApiError } from '@/infrastructure/rest-shopping-api-service';
import {
  ShoppingListClient,
  ShoppingListTabViewModel,
} from '@/lib/shopping-list';
import type {
  ShoppingListMessage,
  ShoppingListSummaryMessage,
} from '@/lib/shopping-list-contracts';
import {
  defaultShoppingListId,
  shoppingListHref,
} from '@/lib/shopping-list/selection';

const conflictStatus = 409;

type ListTarget = { id: string; name: string };
type CheckoutAvailability = {
  activity: ReturnType<typeof getCheckoutActivity>;
} & ({ canCheckout: boolean } | { failed: true });

export type CatalogueAddResult = {
  message: string;
  list?: ListTarget;
  isError?: boolean;
  offerOpenList?: boolean;
  canRetryRefresh?: boolean;
};

export function useCatalogueShoppingList(
  summaries: ShoppingListSummaryMessage[],
) {
  const [client] = useState(() => new ShoppingListClient());
  const [choice, setChoice] = useState<string>();
  const [pendingMessage, setPendingMessage] = useState<string>();
  const [result, setResult] = useState<CatalogueAddResult>();
  const adding = useRef(false);
  const workflow = useRef<AbortController>(null);
  const selectedId = summaries.some(list => list.id === choice)
    ? choice
    : defaultShoppingListId(summaries);
  const checkoutActivity = useCheckoutActivity(selectedId);
  const [availability, setAvailability] = useState(
    () => new Map<string, CheckoutAvailability>(),
  );
  const [availabilityAttempt, setAvailabilityAttempt] = useState(0);
  const selectedAvailability = selectedId
    ? availability.get(selectedId)
    : undefined;
  const currentAvailability =
    selectedAvailability?.activity === checkoutActivity
      ? selectedAvailability
      : undefined;
  const hasCheckoutAvailabilityError = Boolean(
    currentAvailability && 'failed' in currentAvailability,
  );
  const canCheckout = Boolean(
    !checkoutActivity.pending &&
    currentAvailability &&
    'canCheckout' in currentAvailability &&
    currentAvailability.canCheckout,
  );

  const rememberCheckoutAvailability = useCallback(
    (
      id: string,
      list: ShoppingListMessage,
      activity: CheckoutAvailability['activity'],
    ) => {
      if (getCheckoutActivity(id) !== activity) return;
      const state = {
        activity,
        canCheckout: list.products.some(item => item.checked),
      };
      setAvailability(current => new Map(current).set(id, state));
    },
    [],
  );

  useEffect(() => {
    const lifetime = new AbortController();
    workflow.current = lifetime;
    return () => lifetime.abort();
  }, []);

  useEffect(() => {
    if (!selectedId || checkoutActivity.pending) return;
    let active = true;
    void client
      .getShoppingList(selectedId)
      .then(list => {
        if (active) {
          rememberCheckoutAvailability(selectedId, list, checkoutActivity);
        }
      })
      .catch(() => {
        if (active && getCheckoutActivity(selectedId) === checkoutActivity) {
          setAvailability(current => {
            const previous = current.get(selectedId);
            if (
              previous?.activity === checkoutActivity &&
              'canCheckout' in previous
            ) {
              return current;
            }
            return new Map(current).set(selectedId, {
              activity: checkoutActivity,
              failed: true,
            });
          });
        }
      });
    return () => {
      active = false;
    };
  }, [
    availabilityAttempt,
    checkoutActivity,
    client,
    rememberCheckoutAvailability,
    selectedId,
  ]);

  function retryCheckoutAvailability() {
    if (!selectedId || !hasCheckoutAvailabilityError) return;
    setAvailability(current => {
      const updated = new Map(current);
      updated.delete(selectedId);
      return updated;
    });
    setAvailabilityAttempt(attempt => attempt + 1);
  }

  function add(formatId: string) {
    if (!selectedId) return;
    const target = summaries.find(list => list.id === selectedId);
    if (!target) return;
    const { label: name } = new ShoppingListTabViewModel(target);
    return updateList({ id: selectedId, name }, formatId);
  }

  function retryRefresh() {
    if (result?.canRetryRefresh && result.list) return updateList(result.list);
  }

  async function updateList(list: ListTarget, formatId?: string) {
    const signal = workflow.current?.signal;
    if (!signal || signal.aborted || adding.current) return;
    const { pathname } = window.location;
    const isRefresh = formatId === undefined;

    adding.current = true;
    setPendingMessage(isRefresh ? 'Refreshing list…' : 'Adding item…');
    setResult(undefined);
    try {
      if (formatId !== undefined) {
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

      if (signal.aborted || window.location.pathname !== pathname) return;

      try {
        const activity = getCheckoutActivity(list.id);
        const detail = await withBrowserSessionResume(
          shoppingListHref(list.id),
          signal,
          () => client.getShoppingList(list.id),
        );
        rememberCheckoutAvailability(list.id, detail, activity);
        const { label } = new ShoppingListTabViewModel({
          id: list.id,
          name: detail.name,
        });
        setResult({
          list: { id: list.id, name: label },
          message: isRefresh ? `Refreshed ${label}.` : `Added to ${label}.`,
          offerOpenList: isRefresh,
        });
      } catch {
        setResult({
          canRetryRefresh: true,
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

  return {
    add,
    canCheckout,
    hasCheckoutAvailabilityError,
    pendingMessage,
    result,
    retryCheckoutAvailability,
    retryRefresh,
    selectedId,
    setChoice,
  };
}
