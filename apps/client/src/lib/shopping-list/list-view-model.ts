import type { ShoppingListMessage } from '@/lib/shopping-list-contracts';

import { ShoppingItemViewModel } from './item-view-model';
import { formatCheckedEstimate } from './price-view-model';
import { ShoppingProgressViewModel } from './progress-view-model';

export class ShoppingListViewModel {
  public constructor(private readonly shoppingList: ShoppingListMessage) {}

  public get items(): ShoppingItemViewModel[] {
    return this.shoppingList.products.map(
      item => new ShoppingItemViewModel(item),
    );
  }

  public get checkedTotal(): string {
    return formatCheckedEstimate(this.shoppingList.products);
  }

  public get listName(): string {
    return this.shoppingList.name || 'Temporary List';
  }

  public get progress(): ShoppingProgressViewModel {
    return new ShoppingProgressViewModel(this.shoppingList.products);
  }
}
