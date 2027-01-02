import {
  ProductMessage,
  ShoppingItemUpdateMessage,
  ShoppingListAppearance,
  ShoppingListMessage,
  ShoppingListSummaryMessage,
  ShoppingListUpdateMessage,
} from './shopping-list-contracts';

export default interface ApiService {
  addItemsToList(
    shoppingListName: string | undefined,
    products: ProductMessage[],
  ): Promise<void>;
  createShoppingList(
    name: string,
    appearance: ShoppingListAppearance,
  ): Promise<void>;
  getShoppingList(name?: string): Promise<ShoppingListMessage>;
  getShoppingListSummaries(): Promise<ShoppingListSummaryMessage[]>;
  removeItem(
    shoppingListName: string | undefined,
    shoppingItemId: string,
  ): Promise<void>;
  recordShoppingList(shoppingListName?: string): Promise<void>;
  updateItem(
    shoppingListName: string | undefined,
    shoppingItemId: string,
    update: ShoppingItemUpdateMessage,
  ): Promise<void>;
  updateShoppingList(
    shoppingListName: string | undefined,
    update: ShoppingListUpdateMessage,
  ): Promise<void>;
}
