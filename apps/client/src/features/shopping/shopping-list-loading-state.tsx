import styles from './shopping.module.css';

export function ShoppingListLoadingState() {
  return <output className={styles.notice}>Loading current list...</output>;
}
