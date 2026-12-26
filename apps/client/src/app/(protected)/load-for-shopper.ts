import 'server-only';

import { authHref } from '@/features/identity/destination';
import { redirect } from 'next/navigation';

import RestShoppingApiService, {
  ShoppingApiError,
} from '@/infrastructure/rest-shopping-api-service';
import { getAuthToken } from '@/lib/server/auth-cookie';

const unauthorized = 401;

export async function loadForShopper<T>(
  destination: string,
  load: (shopping: RestShoppingApiService) => Promise<T>,
): Promise<T> {
  const signIn = authHref('/auth/login', destination);
  const token = await getAuthToken();
  if (!token) redirect(signIn);

  try {
    return await load(new RestShoppingApiService(token));
  } catch (error) {
    if (error instanceof ShoppingApiError && error.status === unauthorized) {
      redirect(signIn);
    }
    throw error;
  }
}
