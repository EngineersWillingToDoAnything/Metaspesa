import { ProductPack } from '@/components/product-pack';
import { useEffect, useRef } from 'react';

import type { ShoppingListViewModel } from '@/lib/shopping-list';
import { formatShoppingPrice } from '@/lib/shopping-list/price-view-model';

import { ShoppingIcon } from './shopping-icon';

import styles from './shopping.module.css';

export function CheckoutReview({
  isSubmitting,
  onBack,
  onSubmit,
  viewModel,
}: Readonly<{
  isSubmitting: boolean;
  onBack: () => void;
  onSubmit: () => void;
  viewModel: ShoppingListViewModel;
}>) {
  const heading = useRef<HTMLHeadingElement>(null);
  useEffect(() => heading.current?.focus(), []);

  const items = viewModel.items.filter(({ item }) => item.checked);
  const packs = items.reduce((total, { item }) => total + item.amount, 0);

  return (
    <>
      <header className={`${styles.header} ${styles.checkoutHeader}`}>
        <div>
          <p className={styles.checkoutKicker}>{viewModel.listName}</p>
          <h1 className={styles.title} ref={heading} tabIndex={-1}>
            Checkout
          </h1>
        </div>
        <button className={styles.outlineButton} onClick={onBack} type="button">
          <ShoppingIcon kind="back" />
          Back to list
        </button>
      </header>
      <section
        aria-label="Checked items"
        className={`${styles.sheet} ${styles.checkoutPreview}`}
      >
        <div className={styles.checkoutEstimate}>
          <div>
            <h2>Buy everything</h2>
            <small>
              Products · {items.length} &nbsp; Packs · {packs}
            </small>
          </div>
          <strong>{viewModel.checkedTotal}</strong>
        </div>
        {items.length > 0 ? (
          <ul className={styles.checkoutLines}>
            {items.map(({ item, packageSize, price }) => (
              <li className={styles.checkoutLine} key={item.shoppingItemId}>
                <ProductPack
                  className={styles.checkoutPack}
                  imageUrl={item.imageUrl}
                  quantity={item.quantity}
                />
                <div className={styles.itemInfo}>
                  {item.brand ? (
                    <small className={styles.itemBrand}>{item.brand}</small>
                  ) : null}
                  <strong className={styles.itemName}>{item.name}</strong>
                  <small>
                    {packageSize}
                    {item.marketName ? ` · ${item.marketName}` : null}
                  </small>
                  <small>
                    {item.amount} ×{' '}
                    {formatShoppingPrice(
                      item.unitPrice.amount,
                      item.unitPrice.currency,
                    )}
                  </small>
                </div>
                <strong>{price}</strong>
              </li>
            ))}
          </ul>
        ) : (
          <p className={styles.emptyItems}>No checked items to checkout.</p>
        )}
        <button
          className={styles.primaryButton}
          disabled={isSubmitting || !items.length}
          onClick={onSubmit}
          type="button"
        >
          {isSubmitting ? 'Submitting…' : 'Confirm'}
        </button>
      </section>
    </>
  );
}
