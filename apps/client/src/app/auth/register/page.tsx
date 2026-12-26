import RegistrationForm from '@/features/identity/registration-form';
import type { Metadata } from 'next';

import { stringParam, type PageSearchParams } from '@/lib/search-params';
import { pageMetadata } from '@/lib/seo';

export const metadata: Metadata = pageMetadata({
  canonicalPath: '/auth/register',
  noIndex: true,
  title: 'Create account',
});

export default async function RegisterPage({
  searchParams,
}: Readonly<{ searchParams: Promise<PageSearchParams> }>) {
  return <RegistrationForm next={stringParam(await searchParams, 'next')} />;
}
