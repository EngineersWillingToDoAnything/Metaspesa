import ItemsContainer from '@/app/(protected)/shopping/components/list-items';
import { ProgressTracker } from '@/app/(protected)/shopping/components/progress-tracker';
import SummaryFooter from '@/app/(protected)/shopping/components/summary-footer';

import type { ShoppingListViewModel } from '@/lib/shopping-list';

import styles from './shopping.module.css';

export function ShoppingListDetail({
  isUpdating,
  onRequestDeleteItem,
  onToggleItemChecked,
  viewModel,
}: Readonly<{
  isUpdating: boolean;
  onRequestDeleteItem: (id: string, name: string) => void;
  onToggleItemChecked: (id: string, checked: boolean) => void;
  viewModel: ShoppingListViewModel;
}>) {
  return (
    <>
      <section aria-label="List items" className="pb-36">
        <p className={styles.itemCount}>{viewModel.itemCountLabel}</p>
        <ProgressTracker progress={viewModel.progress} />
        <fieldset className={styles.items} disabled={isUpdating}>
          <ItemsContainer
            checkedItems={viewModel.checkedItems}
            hasItems={viewModel.hasItems}
            uncheckedSections={viewModel.uncheckedSections}
            onRequestDeleteItem={onRequestDeleteItem}
            onToggleItemChecked={onToggleItemChecked}
          />
        </fieldset>
      </section>
      <SummaryFooter
        checkedTotal={viewModel.checkedTotal}
        estimatedTotal={viewModel.estimatedTotal}
      />
    </>
  );
}
