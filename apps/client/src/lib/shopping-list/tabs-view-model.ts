import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

export class ShoppingListTabViewModel {
  public constructor(
    private readonly summary: ShoppingListSummaryMessage,
    private readonly selectedListId?: string,
    public readonly reference?: string,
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

  public get icon() {
    return this.summary.icon;
  }

  public get color() {
    return this.summary.color;
  }

  public get ownershipLabel() {
    const owners = this.summary.coOwnerLabels.join(', ');
    return owners ? `With ${owners}` : 'Private';
  }

  public get itemCount() {
    return this.summary.itemCount;
  }

  public get itemCountLabel() {
    const count = this.itemCount;
    return `${count} ${count === 1 ? 'item' : 'items'}`;
  }

  public get displayKey() {
    return JSON.stringify([
      this.label,
      this.icon,
      this.color,
      this.ownershipLabel,
      this.itemCountLabel,
    ]);
  }
}

export class ShoppingListTabsViewModel {
  public constructor(
    private readonly summaries: ShoppingListSummaryMessage[],
    private readonly selectedListId?: string,
  ) {}

  public get tabs(): ShoppingListTabViewModel[] {
    const rows = this.summaries
      .toSorted(
        (a, b) => a.name.localeCompare(b.name) || a.id.localeCompare(b.id),
      )
      .map(summary => ({
        summary,
        tab: new ShoppingListTabViewModel(summary, this.selectedListId),
      }));
    const groups = Map.groupBy(rows, row => row.tab.displayKey);
    return rows.map(({ summary, tab }) => {
      const group = groups.get(tab.displayKey) ?? [];
      if (group.length < 2) return tab;
      const others = group.filter(row => row.tab.id !== tab.id);
      let length = 6;
      while (
        others.some(row => row.tab.id.slice(-length) === tab.id.slice(-length))
      ) {
        length++;
      }
      return new ShoppingListTabViewModel(
        summary,
        this.selectedListId,
        tab.id.slice(-length),
      );
    });
  }
}
