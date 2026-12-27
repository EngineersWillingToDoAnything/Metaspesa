import 'server-only';

import { cache } from 'react';

import RestShoppingApiService from '@/infrastructure/rest-shopping-api-service';

import { getAuthToken } from './auth-cookie';

export const loadShoppingListSummaries = cache(async () => {
  const token = await getAuthToken();
  return token
    ? new RestShoppingApiService(token).getShoppingListSummaries()
    : [];
});
