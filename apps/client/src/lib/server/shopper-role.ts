import 'server-only';

import type { ShopperRole } from '@/lib/auth-contracts';

import { getAuthToken } from './auth-cookie';

const roleClaim =
  'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';

// This claim controls presentation. The REST API verifies the session for reads and writes.
export async function readShopperRole(): Promise<ShopperRole | undefined> {
  const [, payload] = (await getAuthToken()).split('.');
  if (!payload) return undefined;

  try {
    const claims = JSON.parse(
      Buffer.from(payload, 'base64url').toString('utf8'),
    ) as Record<string, unknown>;
    const role = claims[roleClaim];
    return role === 'Shopper' ||
      role === 'CatalogAdmin' ||
      role === 'ProductManager'
      ? role
      : undefined;
  } catch {
    return undefined;
  }
}
