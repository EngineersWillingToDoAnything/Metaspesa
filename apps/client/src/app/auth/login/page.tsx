import SignInForm from '@/features/identity/sign-in-form';
import type { Metadata } from 'next';

import { stringParam, type PageSearchParams } from '@/lib/search-params';
import { pageMetadata } from '@/lib/seo';

export const metadata: Metadata = pageMetadata({
  canonicalPath: '/auth/login',
  noIndex: true,
  title: 'Sign in',
});

export default async function LoginPage({
  searchParams,
}: Readonly<{ searchParams: Promise<PageSearchParams> }>) {
  return <SignInForm next={stringParam(await searchParams, 'next')} />;
}
