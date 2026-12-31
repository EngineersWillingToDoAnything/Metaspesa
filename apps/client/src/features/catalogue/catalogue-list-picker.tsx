import { ProductPack } from '@/components/product-pack';
import { ListSwitcher } from '@/features/shopping/list-switcher';
import { ShoppingIcon } from '@/features/shopping/shopping-icon';
import Link from 'next/link';
import { useId, useState, type Ref } from 'react';

import {
  ShoppingItemViewModel,
  ShoppingListTabsViewModel,
} from '@/lib/shopping-list';
import type {
  ShoppingItemMessage,
  ShoppingListSummaryMessage,
} from '@/lib/shopping-list-contracts';
import {
  formatCheckedEstimate,
  formatListEstimate,
  formatShoppingPrice,
} from '@/lib/shopping-list/price-view-model';
import {
  shoppingCheckoutHref,
  shoppingListHref,
} from '@/lib/shopping-list/selection';

import type { CatalogueShoppingList } from './use-catalogue-shopping-list';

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

function CataloguePreview({
  products,
}: Readonly<{ products: ShoppingItemMessage[] }>) {
  const [expanded, setExpanded] = useState(false);
  const previewId = useId();
  if (!products.length) {
    return <p className={styles.emptyPreview}>No products yet</p>;
  }
  const checked = products.filter(item => item.checked).length;
  return (
    <>
      <section
        aria-label="Shopping List preview"
        className={styles.previewItems}
        data-expanded={expanded}
        id={previewId}
        tabIndex={0}
      >
        <ul aria-label="List products">
          {products.map(item => {
            const preview = new ShoppingItemViewModel(item);
            return (
              <li className={styles.previewItem} key={item.shoppingItemId}>
                <ProductPack
                  className={styles.previewPack}
                  compact
                  imageUrl={item.imageUrl}
                  quantity={item.quantity}
                />
                <div>
                  {item.brand ? (
                    <small className={styles.brand}>{item.brand}</small>
                  ) : null}
                  <strong>{item.name}</strong>
                  <small>
                    {preview.packageSize} · {item.marketName}
                  </small>
                  <small>
                    {item.amount} ×{' '}
                    {formatShoppingPrice(
                      item.unitPrice.amount,
                      item.unitPrice.currency,
                    )}
                  </small>
                </div>
                <strong>{preview.price}</strong>
              </li>
            );
          })}
        </ul>
      </section>
      <dl className={styles.previewTotals}>
        <div>
          <dt>List estimate</dt>
          <dd>{formatListEstimate(products)}</dd>
        </div>
        <div>
          <dt>
            Checked estimate{' '}
            <small>
              {checked} of {products.length} checked
            </small>
          </dt>
          <dd>{formatCheckedEstimate(products)}</dd>
        </div>
      </dl>
      <button
        aria-controls={previewId}
        aria-expanded={expanded}
        className={styles.previewToggle}
        type="button"
        onClick={() => setExpanded(open => !open)}
      >
        {expanded ? 'Hide list items' : 'Preview list items'}
      </button>
    </>
  );
}

export function CatalogueListPicker({
  ref,
  shopping,
  summaries,
}: Readonly<{
  ref?: Ref<HTMLElement>;
  shopping: CatalogueShoppingList;
  summaries: ShoppingListSummaryMessage[];
}>) {
  const {
    selectedId,
    detail,
    isPending,
    message,
    needsRefresh,
    retryRefresh,
    setChoice,
  } = shopping;
  const { tabs } = new ShoppingListTabsViewModel(summaries, selectedId);
  const selected = tabs.find(tab => tab.active);
  const isLoading = !detail && !needsRefresh;
  const status = isLoading ? 'Loading list…' : message;

  return (
    <aside
      ref={ref}
      aria-label="Add to shopping list"
      className={styles.listPicker}
      data-empty={!selectedId}
    >
      {selected ? (
        <ListSwitcher
          label={selected.label}
          tabs={tabs}
          variant="catalogue"
          onSelectList={setChoice}
        />
      ) : null}
      {detail ? (
        <CataloguePreview key={detail.id} products={detail.products} />
      ) : null}
      <Link
        className={styles.manageLists}
        href={selectedId ? shoppingListHref(selectedId) : '/shopping'}
        prefetch={false}
      >
        Manage lists
      </Link>
      {selectedId ? (
        <CatalogueCheckout
          listId={selectedId}
          canCheckout={
            !isPending && Boolean(detail?.products.some(item => item.checked))
          }
        />
      ) : null}
      {selectedId ? (
        <div className={styles.listFeedback}>
          {needsRefresh ? (
            <>
              <p role="alert">Could not refresh the shopping list.</p>
              <button
                className={styles.listLink}
                onClick={retryRefresh}
                type="button"
              >
                Retry refresh
              </button>
            </>
          ) : null}
          <output>{isPending ? 'Updating list…' : status}</output>
        </div>
      ) : null}
    </aside>
  );
}
