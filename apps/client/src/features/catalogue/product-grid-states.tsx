import styles from './catalogue.module.css';

export function EmptyState() {
  return <output className={styles.status}>No products found</output>;
}

export function LoadingState() {
  return <output className={styles.status}>Loading products…</output>;
}

export function RetryButton({ onRetry }: Readonly<{ onRetry: () => void }>) {
  return (
    <div className={styles.status}>
      <p role="alert">Could not load products.</p>
      <button className={styles.button} type="button" onClick={onRetry}>
        Retry
      </button>
    </div>
  );
}
