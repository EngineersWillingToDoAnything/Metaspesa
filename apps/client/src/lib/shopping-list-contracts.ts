import type {
  ShoppingListSummaryResponse,
  ShoppingMoneyResponse,
  ShoppingQuantityResponse,
} from '@/infrastructure/openapi_generated/types.gen';

export const MAX_SHOPPING_ITEM_AMOUNT = 2_147_483_647;

export interface ProductMessage {
  productFormatUid: string;
  name: string;
  quantity?: string;
  price?: number;
  checked: boolean;
}

export interface ShoppingItemMessage {
  shoppingItemId: string;
  productFormatId: string;
  name: string;
  amount: number;
  brand: string;
  imageUrl?: string;
  marketName: string;
  quantity: ShoppingQuantityResponse;
  unitPrice: ShoppingMoneyResponse;
  checked: boolean;
}

export interface ShoppingListMessage {
  id: string;
  products: ShoppingItemMessage[];
  name: string;
}

export const shoppingListIcons = ['home', 'pin', 'bag', 'cart'] as const;
export const shoppingListColors = [
  'green',
  'blue',
  'orange',
  'purple',
] as const;

export type ShoppingListAppearance = {
  icon: (typeof shoppingListIcons)[number];
  color: (typeof shoppingListColors)[number];
};

export type ShoppingListSummaryMessage = Omit<
  ShoppingListSummaryResponse,
  keyof ShoppingListAppearance
> &
  ShoppingListAppearance;

export const defaultShoppingListAppearance = {
  color: 'green',
  icon: 'cart',
} as const satisfies ShoppingListAppearance;

export interface ShoppingItemUpdateMessage {
  amount?: number;
  checked?: boolean;
}

export interface ShoppingListUpdateMessage extends Partial<ShoppingListAppearance> {
  name?: string;
}
