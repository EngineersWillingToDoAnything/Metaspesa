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
  expanded,
  id,
  products,
}: Readonly<{
  expanded: boolean;
  id: string;
  products: ShoppingItemMessage[];
}>) {
  return (
    <div className={styles.preview} data-expanded={expanded} id={id}>
      {products.length > 0 ? (
        <section
          aria-label="Shopping List preview"
          className={styles.previewItems}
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
      ) : (
        <p className={styles.emptyPreview}>No products yet</p>
      )}
      <dl className={styles.listEstimate}>
        <dt>List estimate</dt>
        <dd>{formatListEstimate(products)}</dd>
      </dl>
    </div>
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
    selectList,
  } = shopping;
  const { tabs } = new ShoppingListTabsViewModel(summaries, selectedId);
  const selected = tabs.find(tab => tab.active);
  const [previewExpanded, setPreviewExpanded] = useState(false);
  const previewId = useId();
  const products = detail?.products ?? [];
  const checked = products.filter(item => item.checked).length;
  const estimate = formatCheckedEstimate(products);
  const count = `${checked} of ${products.length} checked`;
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
          onSelectList={id => {
            if (id !== selectedId) setPreviewExpanded(false);
            selectList(id);
          }}
        />
      ) : null}
      {detail ? (
        <CataloguePreview
          expanded={previewExpanded}
          id={previewId}
          products={products}
        />
      ) : null}
      <Link
        className={styles.manageLists}
        href={selectedId ? shoppingListHref(selectedId) : '/shopping'}
        prefetch={false}
      >
        <ShoppingIcon kind="items" />
        {selectedId ? 'Manage list' : 'Manage lists'}
      </Link>
      {selectedId ? (
        <div className={styles.checkoutPanel}>
          <div className={styles.checkedEstimate}>
            <span>Checked estimate</span>
            <strong>{estimate}</strong>
            <small>{count}</small>
          </div>
          {detail ? (
            <button
              aria-controls={previewId}
              aria-describedby={`${previewId}-estimate ${previewId}-count`}
              aria-expanded={previewExpanded}
              aria-label={
                previewExpanded ? 'Hide list items' : 'Preview list items'
              }
              className={styles.previewToggle}
              type="button"
              onClick={() => setPreviewExpanded(expanded => !expanded)}
            >
              <strong id={`${previewId}-estimate`}>{estimate}</strong>
              <small id={`${previewId}-count`}>{count}</small>
            </button>
          ) : null}
          <CatalogueCheckout
            listId={selectedId}
            canCheckout={!isPending && checked > 0}
          />
        </div>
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
          <output className={!needsRefresh && !message ? 'sr-only' : undefined}>
            {isPending ? 'Updating list…' : status}
          </output>
        </div>
      ) : null}
    </aside>
  );
}
