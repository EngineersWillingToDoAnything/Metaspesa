import type { ShoppingListTabViewModel } from '@/lib/shopping-list';

import { ListSwitcher } from './list-switcher';

import styles from './shopping.module.css';

export function ListHeader({
  canEdit,
  isBusy,
  isSavingName,
  label,
  onCreateList,
  onEditListName,
  onSelectList,
  tabs,
}: Readonly<{
  canEdit: boolean;
  isBusy: boolean;
  isSavingName: boolean;
  label: string;
  onCreateList: () => void;
  onEditListName: () => void;
  onSelectList: (id: string) => void;
  tabs: ShoppingListTabViewModel[];
}>) {
  return (
    <header className={styles.header}>
      <ListSwitcher
        isSavingName={isSavingName}
        label={label}
        tabs={tabs}
        onCreateList={onCreateList}
        onSelectList={onSelectList}
      />
      {canEdit && (
        <button
          aria-label="List details"
          className={styles.iconButton}
          disabled={isSavingName || isBusy}
          title="List details"
          type="button"
          onClick={onEditListName}
        >
          <span aria-hidden="true" className="material-symbols-outlined">
            edit
          </span>
        </button>
      )}
    </header>
  );
}
