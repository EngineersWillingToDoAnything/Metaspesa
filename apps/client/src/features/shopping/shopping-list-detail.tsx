import Link from 'next/link';

import type { ShoppingListViewModel } from '@/lib/shopping-list';

import { ShoppingIcon } from './shopping-icon';
import { ShoppingListItemRow } from './shopping-list-item-row';

import styles from './shopping.module.css';

export function ShoppingListDetail({
  isUpdating,
  itemPendingDelete,
  onCancelDeleteItem,
  onChangeItemAmount,
  onCheckout,
  onConfirmDeleteItem,
  onRequestDeleteItem,
  onToggleItemChecked,
  viewModel,
}: Readonly<{
  isUpdating: boolean;
  itemPendingDelete?: string;
  onCancelDeleteItem: () => void;
  onChangeItemAmount: (id: string, amount: number) => void;
  onCheckout: () => void;
  onConfirmDeleteItem: () => void;
  onRequestDeleteItem: (id: string, name: string) => void;
  onToggleItemChecked: (id: string, checked: boolean) => void;
  viewModel: ShoppingListViewModel;
}>) {
  const { checkedCount, totalCount } = viewModel.progress;
  const { items } = viewModel;

  return (
    <div className={styles.detail}>
      <section aria-label="List items" className={styles.sheet}>
        <div className={styles.listToolbar}>
          <div>
            <strong>{totalCount - checkedCount} left</strong>
            <small>of {totalCount}</small>
          </div>
          <Link className={styles.addProducts} href="/markets">
            <ShoppingIcon kind="plus" />
            Add products
          </Link>
        </div>
        <progress
          aria-label="Shopping progress"
          className={styles.progressBar}
          max={Math.max(1, totalCount)}
          value={checkedCount}
        />
        {items.length ? (
          <fieldset
            aria-label="Shopping Items"
            className={styles.items}
            disabled={isUpdating}
          >
            {items.map(item => (
              <ShoppingListItemRow
                key={item.item.shoppingItemId}
                isConfirmingRemoval={
                  itemPendingDelete === item.item.shoppingItemId
                }
                item={item}
                onCancelDelete={onCancelDeleteItem}
                onChangeAmount={onChangeItemAmount}
                onConfirmDelete={onConfirmDeleteItem}
                onRequestDelete={onRequestDeleteItem}
                onToggleChecked={onToggleItemChecked}
              />
            ))}
          </fieldset>
        ) : (
          <p className={styles.emptyItems}>No products yet</p>
        )}
      </section>
      <section aria-label="Shopping summary" className={styles.totals}>
        <dl>
          <dt>Checked estimate</dt>
          <dd className={styles.checkedEstimate}>
            <strong>{viewModel.checkedTotal}</strong>
            <small>
              {checkedCount} of {totalCount} checked
            </small>
          </dd>
        </dl>
        <button
          className={styles.checkoutButton}
          disabled={isUpdating || checkedCount === 0}
          onClick={onCheckout}
          type="button"
        >
          <ShoppingIcon kind="checkout" />
          Checkout
        </button>
      </section>
    </div>
  );
}
