import { ProductPack } from '@/components/product-pack';

import type {
  MarketProductFormatMessage,
  MarketProductMessage,
} from '@/lib/market-contracts';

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
  isAddDisabled,
  onAdd,
  product,
}: Readonly<{
  format: MarketProductFormatMessage;
  isAddDisabled?: boolean;
  onAdd: () => void;
  product: MarketProductMessage;
}>) {
  const { currentPrice, quantity } = format;
  const packageQuantity = `${quantity.amount} ${quantity.unit}`;
  const currency = new Intl.NumberFormat('en-IE', {
    currency: currentPrice.currency,
    style: 'currency',
  });
  const unitPrice = comparisonPrice(format, currency);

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
      <button
        aria-label={`Add ${product.name}, ${packageQuantity}, from ${product.market.name} to a list`}
        className={styles.add}
        disabled={isAddDisabled}
        type="button"
        onClick={onAdd}
      >
        <span className={styles.plus} aria-hidden="true">
          +
        </span>
        <span>Add</span>
      </button>
    </article>
  );
}
