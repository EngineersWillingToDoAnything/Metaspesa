import { ProductPack } from '@/components/product-pack';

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
