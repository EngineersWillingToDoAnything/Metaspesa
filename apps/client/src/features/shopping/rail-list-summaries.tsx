'use client';

import { usePathname } from 'next/navigation';
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';

import { ShoppingListClient } from '@/lib/shopping-list';
import type { ShoppingListSummaryMessage } from '@/lib/shopping-list-contracts';

type SummaryState = ShoppingListSummaryMessage[] | undefined;
const RailListSummaries = createContext<{
  summaries: SummaryState;
  refresh: () => Promise<SummaryState>;
} | null>(null);

export function RailListSummariesProvider({
  children,
  initialSummaries,
}: Readonly<{
  children: ReactNode;
  initialSummaries: SummaryState;
}>) {
  const [summaries, setSummaries] = useState(initialSummaries);
  const pathname = usePathname();
  const [client] = useState(() => new ShoppingListClient());
  const previousPathname = useRef(pathname);
  const latestRequest = useRef(0);
  const refresh = useCallback(async () => {
    const request = ++latestRequest.current;
    try {
      const lists = await client.getShoppingListSummaries({
        recoverSession: false,
      });
      if (request === latestRequest.current) {
        setSummaries(lists);
        return lists;
      }
    } catch {
      // Keep the last successfully loaded collection.
    }
  }, [client]);

  useEffect(() => {
    if (previousPathname.current === pathname) return;
    previousPathname.current = pathname;
    void refresh();
  }, [pathname, refresh]);

  useEffect(() => {
    function foreground() {
      if (document.visibilityState === 'visible') void refresh();
    }
    window.addEventListener('focus', foreground);
    document.addEventListener('visibilitychange', foreground);
    return () => {
      window.removeEventListener('focus', foreground);
      document.removeEventListener('visibilitychange', foreground);
    };
  }, [refresh]);

  const value = useMemo(() => ({ refresh, summaries }), [refresh, summaries]);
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
