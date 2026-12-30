import { appDestination, authHref } from '@/features/identity/destination';
import { NextResponse, type NextRequest } from 'next/server';

import { catalogueFilters } from '@/lib/catalogue-search-params';

export function proxy(request: NextRequest) {
  const token = request.cookies.get('metaspesa_session')?.value;
  const { pathname, searchParams } = request.nextUrl;
  const destination = appDestination(pathname, searchParams);
  if (!token && destination) {
    return NextResponse.redirect(
      new URL(authHref('/auth/login', destination), request.url),
    );
  }

  if (
    destination &&
    pathname === '/markets' &&
    (['brand', 'marketId', 'sort'].some(key => searchParams.has(key)) ||
      searchParams.getAll('query').length > 1 ||
      (searchParams.has('market') && !catalogueFilters(searchParams).market))
  ) {
    return NextResponse.redirect(new URL(destination, request.url));
  }

  return NextResponse.next();
}

export const config = {
  matcher: ['/markets', '/shopping', '/administration'],
};
