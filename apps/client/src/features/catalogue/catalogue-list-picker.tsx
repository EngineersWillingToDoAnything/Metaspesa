import { ListSwitcher } from '@/features/shopping/list-switcher';
import Link from 'next/link';

import { ShoppingListTabsViewModel } from '@/lib/shopping-list';
import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';
import { shoppingListHref } from '@/lib/shopping-list/selection';

import type { CatalogueAddResult } from './use-catalogue-shopping-list';

import styles from './catalogue.module.css';

export function CatalogueListPicker({
  onSelect,
  pendingMessage,
  result,
  selectedId,
  summaries,
}: Readonly<{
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
      aria-label="Add to shopping list"
      className={styles.listPicker}
      data-empty={!selectedId}
    >
      {selectedId && selected && (
        <ListSwitcher
          label={selected.label}
          tabs={tabs}
          variant="catalogue"
          onSelectList={onSelect}
        />
      )}
      <Link
        className={styles.manageLists}
        href={selectedId ? shoppingListHref(selectedId) : '/shopping'}
        prefetch={false}
      >
        Manage lists
      </Link>
      <div className={styles.listFeedback}>
        <output>
          {pendingMessage ?? (!result?.isError && result?.message)}
        </output>
        {result?.isError && <p role="alert">{result.message}</p>}
        {result?.list && (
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
        )}
      </div>
    </aside>
  );
}
