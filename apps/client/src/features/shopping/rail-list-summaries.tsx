'use client';

import {
  createContext,
  useContext,
  useMemo,
  useState,
  type Dispatch,
  type ReactNode,
  type SetStateAction,
} from 'react';

import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

type SummaryState = ShoppingListSummaryMessage[] | undefined;
const RailListSummaries = createContext<{
  summaries: SummaryState;
  setSummaries: Dispatch<SetStateAction<SummaryState>>;
} | null>(null);

export function RailListSummariesProvider({
  children,
  initialSummaries,
}: Readonly<{
  children: ReactNode;
  initialSummaries: SummaryState;
}>) {
  const [summaries, setSummaries] = useState(initialSummaries);
  const value = useMemo(() => ({ setSummaries, summaries }), [summaries]);
  return (
    <RailListSummaries.Provider value={value}>
      {children}
    </RailListSummaries.Provider>
  );
}

export function useRailListSummaries() {
  return useContext(RailListSummaries);
}

export function recordListSummary(
  summaries: ShoppingListSummaryMessage[],
  summary: ShoppingListSummaryMessage,
) {
  if (!summaries.some(list => list.id === summary.id)) {
    return [...summaries, summary];
  }
  return summaries.map(list => (list.id === summary.id ? summary : list));
}
