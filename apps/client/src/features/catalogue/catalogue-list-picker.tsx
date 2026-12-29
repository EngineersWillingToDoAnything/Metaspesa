import { ListSwitcher } from '@/features/shopping/list-switcher';
import { ShoppingIcon } from '@/features/shopping/shopping-icon';
import Link from 'next/link';
import type { Ref } from 'react';

import { ShoppingListTabsViewModel } from '@/lib/shopping-list';
import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';
import {
  shoppingCheckoutHref,
  shoppingListHref,
} from '@/lib/shopping-list/selection';

import type { CatalogueAddResult } from './use-catalogue-shopping-list';

import styles from './catalogue.module.css';

function CatalogueCheckout({
  canCheckout,
  listId,
}: Readonly<{ canCheckout: boolean; listId: string }>) {
  const label = (
    <>
      <ShoppingIcon kind="checkout" />
      Checkout
    </>
  );
  return canCheckout ? (
    <Link
      className={styles.checkout}
      href={shoppingCheckoutHref(listId)}
      prefetch={false}
    >
      {label}
    </Link>
  ) : (
    <button className={styles.checkout} disabled type="button">
      {label}
    </button>
  );
}

export function CatalogueListPicker({
  ref,
  canCheckout,
  hasCheckoutAvailabilityError,
  onRetryCheckoutAvailability,
  onRetryRefresh,
  onSelect,
  pendingMessage,
  result,
  selectedId,
  summaries,
}: Readonly<{
  ref?: Ref<HTMLElement>;
  canCheckout: boolean;
  hasCheckoutAvailabilityError: boolean;
  onRetryCheckoutAvailability: () => void;
  onRetryRefresh: () => void;
  onSelect: (id: string) => void;
  pendingMessage?: string;
  result?: CatalogueAddResult;
  selectedId?: string;
  summaries: ShoppingListSummaryMessage[];
}>) {
  const { tabs } = new ShoppingListTabsViewModel(summaries, selectedId);
  const selected = tabs.find(tab => tab.active);

  return (
    <aside
      ref={ref}
      aria-label="Add to shopping list"
      className={styles.listPicker}
      data-empty={!selectedId}
    >
      {selectedId && selected ? (
        <ListSwitcher
          label={selected.label}
          tabs={tabs}
          variant="catalogue"
          onSelectList={onSelect}
        />
      ) : null}
      <Link
        className={styles.manageLists}
        href={selectedId ? shoppingListHref(selectedId) : '/shopping'}
        prefetch={false}
      >
        Manage lists
      </Link>
      {selectedId && selected ? (
        <CatalogueCheckout canCheckout={canCheckout} listId={selectedId} />
      ) : null}
      <div className={styles.listFeedback}>
        {hasCheckoutAvailabilityError ? (
          <>
            <p role="alert">Could not check checkout availability.</p>
            <button
              className={styles.listLink}
              onClick={onRetryCheckoutAvailability}
              type="button"
            >
              Retry checkout availability
            </button>
          </>
        ) : null}
        <output>
          {pendingMessage ?? (!result?.isError && result?.message)}
        </output>
        {result?.isError ? <p role="alert">{result.message}</p> : null}
        {result?.canRetryRefresh ? (
          <button
            className={styles.listLink}
            type="button"
            onClick={onRetryRefresh}
          >
            Retry refresh
          </button>
        ) : null}
        {result?.list ? (
          <Link
            className={
              !result.offerOpenList && result.list.id === selectedId
                ? `${styles.listLink} ${styles.currentListLink}`
                : styles.listLink
            }
            href={shoppingListHref(result.list.id)}
            prefetch={false}
          >
            Open {result.list.name}
          </Link>
        ) : null}
      </div>
    </aside>
  );
}
