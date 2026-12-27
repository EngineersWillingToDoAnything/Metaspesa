'use client';

import { ShoppingListView } from './shopping-list-view';
import {
  useShoppingListController,
  type ShoppingListSeed,
} from './use-shopping-list-controller';

export default function ShoppingLists(seed: ShoppingListSeed) {
  const controller = useShoppingListController(seed);
  return <ShoppingListView {...controller} />;
}
