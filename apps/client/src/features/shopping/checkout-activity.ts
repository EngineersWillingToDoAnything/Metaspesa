import { useSyncExternalStore } from 'react';

import type { ShoppingListMessage } from '@/lib/shopping-list-contracts';

export type ListDetail = { list: ShoppingListMessage } | { error: string };
type CheckoutActivity = Readonly<{ pending: boolean; detail?: ListDetail }>;

const idle: CheckoutActivity = { pending: false };
const activity = new Map<string, CheckoutActivity>();
const listeners = new Set<() => void>();

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

function publish(listId: string, state: CheckoutActivity) {
  activity.set(listId, state);
  listeners.forEach(listener => listener());
}

export function getCheckoutActivity(listId: string) {
  return activity.get(listId) ?? idle;
}

export function useCheckoutActivity(listId?: string) {
  return useSyncExternalStore(
    subscribe,
    () => (listId ? getCheckoutActivity(listId) : idle),
    () => idle,
  );
}

export async function runCheckout(
  listId: string,
  submit: () => Promise<ListDetail | undefined>,
) {
  if (activity.get(listId)?.pending) return;
  publish(listId, { pending: true });
  let detail: ListDetail | undefined;
  try {
    detail = await submit();
  } finally {
    publish(listId, { detail, pending: false });
  }
}
