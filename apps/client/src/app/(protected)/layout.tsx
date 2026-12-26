import SignedInShell from '@/features/identity/signed-in-shell';

import { ToastProvider } from './components/toast-provider';

export default function ProtectedLayout({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  return (
    <ToastProvider>
      <SignedInShell>{children}</SignedInShell>
    </ToastProvider>
  );
}
