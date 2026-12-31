import { ProductPack } from '@/components/product-pack';
import { useId, useRef, type KeyboardEvent } from 'react';

import type { ShoppingItemViewModel } from '@/lib/shopping-list';
import { MAX_SHOPPING_ITEM_AMOUNT } from '@/lib/shopping-list-contracts';
import { shoppingItemAnchor } from '@/lib/shopping-list/selection';

import { ShoppingIcon } from './shopping-icon';

import styles from './shopping.module.css';

export function ShoppingListItemRow({
  isConfirmingRemoval,
  item,
  onCancelDelete,
  onChangeAmount,
  onConfirmDelete,
  onRequestDelete,
  onToggleChecked,
}: Readonly<{
  isConfirmingRemoval: boolean;
  item: ShoppingItemViewModel;
  onCancelDelete: () => void;
  onChangeAmount: (id: string, amount: number) => void;
  onConfirmDelete: () => void;
  onRequestDelete: (id: string, name: string) => void;
  onToggleChecked: (id: string, checked: boolean) => void;
}>) {
  const {
    amount,
    brand,
    checked,
    imageUrl,
    marketName,
    name,
    quantity,
    shoppingItemId,
  } = item.item;
  const confirmationId = useId();
  const removeButton = useRef<HTMLButtonElement>(null);

  function cancelRemoval() {
    onCancelDelete();
    removeButton.current?.focus();
  }

  function cancelRemovalOnEscape(event: KeyboardEvent<HTMLButtonElement>) {
    if (event.key === 'Escape' && isConfirmingRemoval) {
      event.preventDefault();
      cancelRemoval();
    }
  }

  return (
    <article
      aria-label={name}
      className={styles.itemRow}
      data-checked={checked}
      id={shoppingItemAnchor(shoppingItemId)}
    >
      <button
        aria-label={
          checked ? `Mark ${name} as unchecked` : `Mark ${name} as checked`
        }
        className={styles.checkButton}
        type="button"
        onClick={() => onToggleChecked(shoppingItemId, !checked)}
      >
        <span aria-hidden="true">
          {checked ? <ShoppingIcon kind="check" /> : null}
        </span>
      </button>
      <ProductPack
        className={styles.itemPack}
        compact
        imageUrl={imageUrl}
        quantity={quantity}
      />
      <div className={styles.itemInfo}>
        {brand ? <small className={styles.itemBrand}>{brand}</small> : null}
        <strong className={styles.itemName}>{name}</strong>
        <small>
          {item.packageSize}
          {marketName ? ` · ${marketName}` : null}
        </small>
      </div>
      <strong className={styles.itemPrice}>{item.price}</strong>
      <fieldset
        aria-label={`Package count for ${name}`}
        className={styles.stepper}
      >
        <button
          aria-label={`Decrease ${name}`}
          disabled={amount <= 1}
          type="button"
          onClick={() => onChangeAmount(shoppingItemId, amount - 1)}
        >
          <ShoppingIcon kind="minus" />
        </button>
        <span>{amount}</span>
        <button
          aria-label={`Increase ${name}`}
          disabled={amount >= MAX_SHOPPING_ITEM_AMOUNT}
          type="button"
          onClick={() => onChangeAmount(shoppingItemId, amount + 1)}
        >
          <ShoppingIcon kind="plus" />
        </button>
      </fieldset>
      <button
        ref={removeButton}
        aria-controls={isConfirmingRemoval ? confirmationId : undefined}
        aria-expanded={isConfirmingRemoval}
        aria-label={`Remove ${name}`}
        className={styles.removeItem}
        type="button"
        onClick={() => {
          if (isConfirmingRemoval) cancelRemoval();
          else onRequestDelete(shoppingItemId, name);
        }}
        onKeyDown={cancelRemovalOnEscape}
      >
        <ShoppingIcon kind="trash" />
      </button>
      {isConfirmingRemoval ? (
        <fieldset className={styles.removalPrompt} id={confirmationId}>
          <legend className="sr-only">Remove {name}?</legend>
          <strong aria-hidden="true">Remove {name}?</strong>
          <div className={styles.removalActions}>
            <button
              className={styles.outlineButton}
              type="button"
              onClick={cancelRemoval}
              onKeyDown={cancelRemovalOnEscape}
            >
              Cancel
            </button>
            <button
              className={styles.primaryButton}
              type="button"
              onClick={onConfirmDelete}
              onKeyDown={cancelRemovalOnEscape}
            >
              Remove
            </button>
          </div>
        </fieldset>
      ) : null}
    </article>
  );
}
