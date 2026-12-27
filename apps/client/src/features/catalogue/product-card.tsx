import Image from 'next/image';

import type {
  MarketProductFormatMessage,
  MarketProductMessage,
} from '@/lib/market-contracts';

import styles from './catalogue.module.css';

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
  const price = new Intl.NumberFormat('en-IE', {
    currency: currentPrice.currency,
    style: 'currency',
  }).format(currentPrice.amount);

  return (
    <article className={styles.product}>
      <div
        className={styles.pack}
        data-unit={format.imageUrl ? undefined : quantity.unit.toLowerCase()}
      >
        {format.imageUrl ? (
          <Image
            fill
            unoptimized
            alt=""
            sizes="(max-width: 767px) 50vw, 240px"
            src={format.imageUrl}
          />
        ) : (
          <span
            aria-hidden="true"
            className={styles.illustration}
            data-quantity={packageQuantity}
          />
        )}
      </div>
      <div className={styles.description}>
        {product.brand && <p className={styles.brand}>{product.brand}</p>}
        <h2>{product.name}</h2>
        <p>
          <span>{packageQuantity}</span>
          {' · '}
          <span>{product.market.name}</span>
        </p>
      </div>
      <div className={styles.packPrice}>
        <strong>{price}</strong>
        <span>per pack</span>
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
