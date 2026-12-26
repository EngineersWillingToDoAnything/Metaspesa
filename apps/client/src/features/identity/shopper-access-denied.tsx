import Link from 'next/link';

import { authHref } from './destination';

export default function ShopperAccessDenied({
  destination,
}: Readonly<{ destination: string }>) {
  return (
    <div className="space-y-stack-sm p-container-margin">
      <h1 className="font-headline-lg text-headline-lg">
        Shopper access required
      </h1>
      <p>This account does not have permission to use this page.</p>
      <Link
        className="inline-block rounded-lg bg-primary px-4 py-2 text-on-primary"
        href={authHref('/auth/login', destination)}
      >
        Sign in with a Shopper account
      </Link>
    </div>
  );
}
