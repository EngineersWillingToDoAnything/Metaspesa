import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

export class ShoppingListTabViewModel {
  public constructor(
    private readonly summary: ShoppingListSummaryMessage,
    private readonly selectedListId?: string,
  ) {}

  public get active(): boolean {
    return this.id === this.selectedListId;
  }

  public get label(): string {
    return this.summary.name;
  }

  public get id(): string {
    return this.summary.id;
  }
}

export class ShoppingListTabsViewModel {
  public constructor(
    private readonly summaries: ShoppingListSummaryMessage[],
    private readonly selectedListId?: string,
  ) {}

  public get tabs(): ShoppingListTabViewModel[] {
    return this.summaries
      .toSorted((a, b) => a.name.localeCompare(b.name))
      .map(
        summary => new ShoppingListTabViewModel(summary, this.selectedListId),
      );
  }
}
