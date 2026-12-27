import { SignedInRailContent } from '@/features/identity/signed-in-shell';

import type { ShoppingListTabViewModel } from '@/lib/shopping-list';

import { ListChoices } from './list-switcher';

import styles from './shopping.module.css';

export function ListRail({
  isSavingName,
  onCreateList,
  onSelectList,
  tabs,
}: Readonly<{
  isSavingName: boolean;
  onCreateList: () => void;
  onSelectList: (id: string) => void;
  tabs: ShoppingListTabViewModel[];
}>) {
  return (
    <SignedInRailContent>
      <nav aria-label="My lists" className={styles.railLists}>
        <h2>My lists</h2>
        <ListChoices onSelect={onSelectList} tabs={tabs} />
        <button
          aria-label="Create shopping list"
          className={styles.railCreate}
          disabled={isSavingName}
          type="button"
          onClick={onCreateList}
        >
          <span aria-hidden="true">+</span> New list
        </button>
      </nav>
    </SignedInRailContent>
  );
}
