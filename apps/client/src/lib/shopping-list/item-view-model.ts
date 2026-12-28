import type { ShoppingItemMessage } from '@/lib/shopping-list-contracts';

import { formatShoppingPrice } from './price-view-model';

export class ShoppingItemViewModel {
  public constructor(public readonly item: ShoppingItemMessage) {}

  public get price(): string {
    const { amount, unitPrice } = this.item;
    return formatShoppingPrice(amount * unitPrice.amount, unitPrice.currency);
  }

  public get packageSize(): string {
    const { amount, unit } = this.item.quantity;
    return `${amount} ${unit}`;
  }
}
