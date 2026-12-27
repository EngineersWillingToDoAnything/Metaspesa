import SignedInShell from '@/features/identity/signed-in-shell';
import { BrowsingListRail } from '@/features/shopping/browsing-list-rail';
import { RailListSummariesProvider } from '@/features/shopping/rail-list-summaries';

import { loadShoppingListSummaries } from '@/lib/server/shopping-list-summaries';

import { ToastProvider } from './components/toast-provider';

export default async function ProtectedLayout({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  const summaries = await loadShoppingListSummaries().catch(() => undefined);
  return (
    <ToastProvider>
      <RailListSummariesProvider initialSummaries={summaries}>
        <SignedInShell>
          <BrowsingListRail />
          {children}
        </SignedInShell>
      </RailListSummariesProvider>
    </ToastProvider>
  );
}
