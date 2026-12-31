import { ProductPack } from '@/components/product-pack';
import { ShoppingIcon } from '@/features/shopping/shopping-icon';
import Link from 'next/link';

import type {
  MarketProductFormatMessage,
  MarketProductMessage,
} from '@/lib/market-contracts';
import {
  MAX_SHOPPING_ITEM_AMOUNT,
  type ShoppingItemMessage,
} from '@/lib/shopping-list-contracts';
import { shoppingItemHref } from '@/lib/shopping-list/selection';

import styles from './catalogue.module.css';

const comparisonUnits: Record<string, { unitsPerBase: number; label: string }> =
  {
    cl: { label: 'L', unitsPerBase: 100 },
    g: { label: 'kg', unitsPerBase: 1_000 },
    kg: { label: 'kg', unitsPerBase: 1 },
    l: { label: 'L', unitsPerBase: 1 },
    mg: { label: 'kg', unitsPerBase: 1_000_000 },
    ml: { label: 'L', unitsPerBase: 1_000 },
  };

function comparisonPrice(
  { currentPrice, quantity }: MarketProductFormatMessage,
  currency: Intl.NumberFormat,
) {
  const unit = quantity.unit.toLowerCase();
  if (
    !Object.hasOwn(comparisonUnits, unit) ||
    !Number.isFinite(quantity.amount) ||
    quantity.amount <= 0
  ) {
    return undefined;
  }

  const { unitsPerBase, label } = comparisonUnits[unit];
  const amount = currentPrice.amount / (quantity.amount / unitsPerBase);
  return Number.isFinite(amount)
    ? `${currency.format(amount)}/${label}`
    : undefined;
}

export default function ProductCard({
  format,
  isPending,
  item,
  listId,
  onChangeAmount,
  product,
}: Readonly<{
  format: MarketProductFormatMessage;
  isPending?: boolean;
  item?: ShoppingItemMessage;
  listId?: string;
  onChangeAmount: (
    formatId: string,
    direction: 'increase' | 'decrease',
  ) => void;
  product: MarketProductMessage;
}>) {
  const { currentPrice, quantity } = format;
  const packageQuantity = `${quantity.amount} ${quantity.unit}`;
  const currency = new Intl.NumberFormat('en-IE', {
    currency: currentPrice.currency,
    style: 'currency',
  });
  const unitPrice = comparisonPrice(format, currency);
  const description = `${product.name}, ${packageQuantity}, from ${product.market.name}`;

  return (
    <article className={styles.product}>
      <ProductPack
        className={styles.pack}
        imageUrl={format.imageUrl}
        quantity={quantity}
      />
      <div className={styles.description}>
        {product.brand ? <p className={styles.brand}>{product.brand}</p> : null}
        <h2>{product.name}</h2>
        <p>
          <span>{packageQuantity}</span>
          {' · '}
          <span>{product.market.name}</span>
        </p>
      </div>
      <div className={styles.packPrice}>
        <strong>{currency.format(currentPrice.amount)}</strong>
        <span>{unitPrice ?? 'per pack'}</span>
      </div>
      {listId && item?.checked ? (
        <Link
          aria-label={`Manage checked ${description}: ${item.amount} packages`}
          className={styles.checkedItem}
          href={shoppingItemHref(listId, item.shoppingItemId)}
          prefetch={false}
        >
          <ShoppingIcon kind="check" />
          <strong>Checked · {item.amount}</strong>
        </Link>
      ) : null}
      {listId && item && !item.checked ? (
        <fieldset
          aria-label={`Package count for ${description}`}
          className={styles.stepper}
          disabled={isPending}
        >
          <button
            aria-label={`Decrease ${description}`}
            type="button"
            onClick={() => onChangeAmount(format.id, 'decrease')}
          >
            <ShoppingIcon kind="minus" />
          </button>
          <span>{item.amount}</span>
          <button
            aria-label={`Increase ${description}`}
            disabled={item.amount >= MAX_SHOPPING_ITEM_AMOUNT}
            type="button"
            onClick={() => onChangeAmount(format.id, 'increase')}
          >
            <ShoppingIcon kind="plus" />
          </button>
        </fieldset>
      ) : null}
      {listId && !item ? (
        <button
          aria-label={`Add ${description} to a list`}
          className={styles.add}
          disabled={isPending}
          type="button"
          onClick={() => onChangeAmount(format.id, 'increase')}
        >
          <span className={styles.plus} aria-hidden="true">
            +
          </span>
          <span>Add</span>
        </button>
      ) : null}
    </article>
  );
}
