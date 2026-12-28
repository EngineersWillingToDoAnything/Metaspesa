import type { ShoppingItemMessage } from '@/lib/shopping-list-contracts';

export class ShoppingProgressViewModel {
  public constructor(private readonly products: ShoppingItemMessage[]) {}

  public get checkedCount(): number {
    return this.products.filter(product => product.checked).length;
  }

  public get totalCount(): number {
    return this.products.length;
  }
}
