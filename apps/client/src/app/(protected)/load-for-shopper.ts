import 'server-only';

import { authHref } from '@/features/identity/destination';
import { redirect } from 'next/navigation';

import RestShoppingApiService, {
  ShoppingApiError,
} from '@/infrastructure/rest-shopping-api-service';
import { getAuthToken } from '@/lib/server/auth-cookie';

const unauthorized = 401;
const forbidden = 403;

type ShopperLoad<T> = { data: T; status: 'loaded' } | { status: 'forbidden' };

export async function loadForShopper<T>(
  destination: string,
  load: (shopping: RestShoppingApiService) => Promise<T>,
): Promise<ShopperLoad<T>> {
  const signIn = authHref('/auth/login', destination);
  const token = await getAuthToken();
  if (!token) redirect(signIn);

  try {
    const data = await load(new RestShoppingApiService(token));
    return { data, status: 'loaded' };
  } catch (error) {
    if (error instanceof ShoppingApiError) {
      if (error.status === unauthorized) redirect(signIn);
      if (error.status === forbidden) return { status: 'forbidden' };
    }
    throw error;
  }
}
