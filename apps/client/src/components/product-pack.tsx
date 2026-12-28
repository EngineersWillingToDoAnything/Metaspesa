import Image from 'next/image';

import type { QuantityResponse } from '@/infrastructure/openapi_generated/types.gen';

import styles from './product-pack.module.css';

export function ProductPack({
  className,
  compact = false,
  imageUrl,
  quantity,
}: Readonly<{
  className: string;
  compact?: boolean;
  imageUrl?: string | null;
  quantity: QuantityResponse;
}>) {
  const { amount, unit } = quantity;
  return (
    <div
      className={`${styles.pack} ${compact ? styles.compact : ''} ${className}`}
      data-unit={imageUrl ? undefined : unit.toLowerCase()}
    >
      {imageUrl ? (
        <Image
          alt=""
          fill
          sizes={
            compact
              ? '(max-width: 720px) 36px, 60px'
              : '(max-width: 767px) 50vw, 240px'
          }
          src={imageUrl}
          unoptimized
        />
      ) : (
        <span
          aria-hidden="true"
          className={styles.illustration}
          data-quantity={`${amount} ${unit}`}
        />
      )}
    </div>
  );
}
