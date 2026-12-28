import type {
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
  id?: string;
  products: ShoppingItemMessage[];
  name?: string;
}

export interface ShoppingListSummaryMessage {
  id?: string;
  name?: string;
  isTemporary?: boolean;
}

export interface ShoppingItemUpdateMessage {
  amount?: number;
  checked?: boolean;
}

export interface ShoppingListUpdateMessage {
  name?: string;
}
