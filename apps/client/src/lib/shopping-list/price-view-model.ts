import type { ShoppingItemMessage } from '@/lib/shopping-list-contracts';

export function formatShoppingPrice(amount: number, currency: string): string {
  return new Intl.NumberFormat('en-IE', { currency, style: 'currency' }).format(
    amount,
  );
}

export function formatCheckedEstimate(
  products: readonly ShoppingItemMessage[],
): string {
  return formatListEstimate(products, true);
}

export function formatListEstimate(
  products: readonly ShoppingItemMessage[],
  checkedOnly = false,
): string {
  const totals = new Map<string, number>();
  for (const product of products) {
    const { amount, currency } = product.unitPrice;
    const subtotal =
      !checkedOnly || product.checked ? amount * product.amount : 0;
    totals.set(currency, (totals.get(currency) ?? 0) + subtotal);
  }
  return (
    [...totals.keys()]
      .sort((first, second) => first.localeCompare(second))
      .map(currency => formatShoppingPrice(totals.get(currency) ?? 0, currency))
      .join(' + ') || '—'
  );
}
