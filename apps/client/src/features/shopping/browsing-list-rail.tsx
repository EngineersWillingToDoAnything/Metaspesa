'use client';

import { usePathname, useRouter } from 'next/navigation';
import { useState } from 'react';

import {
  ShoppingListClient,
  ShoppingListTabsViewModel,
} from '@/lib/shopping-list';
import type {
  ShoppingListAppearance,
  ShoppingListSummaryMessage,
} from '@/lib/shopping-list-contracts';
import { shoppingListHref } from '@/lib/shopping-list/selection';

import { ListNameDialog } from './list-name-dialog';
import { ListRail } from './list-rail';
import { useRailListSummaries } from './rail-list-summaries';

type Props = Readonly<{ summaries: ShoppingListSummaryMessage[] }>;

function ListRailWithCreate({ summaries }: Props) {
  const router = useRouter();
  const rail = useRailListSummaries();
  const [name, setName] = useState<string>();
  const [error, setError] = useState<string>();
  const [isSaving, setIsSaving] = useState(false);
  const tabs = summaries.length
    ? new ShoppingListTabsViewModel(summaries).tabs
    : [];

  async function createList(value: string, appearance: ShoppingListAppearance) {
    setIsSaving(true);
    setError(undefined);
    try {
      const client = new ShoppingListClient();
      const id = await client.createShoppingList(value, appearance);
      const freshSummaries = await rail?.refresh();
      setName(undefined);
      if (freshSummaries?.some(list => list.id === id)) {
        router.push(shoppingListHref(id));
      } else {
        window.location.assign(shoppingListHref(id));
      }
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : 'Could not create the shopping list.',
      );
    } finally {
      setIsSaving(false);
    }
  }

  return (
    <>
      <ListRail
        isSavingName={isSaving}
        tabs={tabs}
        onCreateList={() => {
          setError(undefined);
          setName('');
        }}
        onSelectList={id => router.push(shoppingListHref(id))}
      />
      {name !== undefined && (
        <ListNameDialog
          error={error}
          isSaving={isSaving}
          kind="create"
          name={name}
          onCancel={() => setName(undefined)}
          onChangeName={setName}
          onConfirm={createList}
        />
      )}
    </>
  );
}

export function BrowsingListRail() {
  const pathname = usePathname();
  const rail = useRailListSummaries();
  if (pathname === '/shopping' || !rail?.summaries) return null;
  return <ListRailWithCreate summaries={rail.summaries} />;
}
