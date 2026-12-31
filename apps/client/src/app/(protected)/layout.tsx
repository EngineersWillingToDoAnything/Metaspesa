import SignedInShell from '@/features/identity/signed-in-shell';
import { BrowsingListRail } from '@/features/shopping/browsing-list-rail';
import { RailListSummariesProvider } from '@/features/shopping/rail-list-summaries';

import RestAuthService from '@/infrastructure/rest-auth-service';
import { getAuthToken } from '@/lib/server/auth-cookie';
import { readShopperRole } from '@/lib/server/shopper-role';
import { loadShoppingListSummaries } from '@/lib/server/shopping-list-summaries';

import { ToastProvider } from './components/toast-provider';

export default async function ProtectedLayout({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  const token = await getAuthToken();
  const [summaries, role, profile] = await Promise.all([
    loadShoppingListSummaries().catch(() => undefined),
    readShopperRole(),
    token
      ? new RestAuthService().getProfile(token).catch(() => undefined)
      : undefined,
  ]);
  return (
    <ToastProvider>
      <RailListSummariesProvider initialSummaries={summaries}>
        <SignedInShell profile={profile} role={role}>
          <BrowsingListRail />
          {children}
        </SignedInShell>
      </RailListSummariesProvider>
    </ToastProvider>
  );
}
