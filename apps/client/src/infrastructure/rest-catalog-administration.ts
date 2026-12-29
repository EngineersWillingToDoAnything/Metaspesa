import { fetchWithSessionRecovery } from '@/features/identity/recover-browser-session';

import type {
  CreateBrandData,
  CreateMarketData,
} from '@/infrastructure/openapi_generated/types.gen';
import {
  zCreateBrandResponse,
  zCreateMarketResponse,
  zProblemDetails,
} from '@/infrastructure/openapi_generated/zod.gen';
import { getRestApiUrl } from '@/lib/rest-api-url';

export type RegistrationResult =
  { kind: 'created' | 'duplicate' } | { kind: 'error'; message: string };

const marketPath = '/api/v1/markets' satisfies CreateMarketData['url'];
const brandPath = '/api/v1/brands' satisfies CreateBrandData['url'];
const unauthorized = 401;
const forbidden = 403;
const invalid = 400;
const conflict = 409;

function request(path: string, init: RequestInit) {
  return fetchWithSessionRecovery(
    globalThis.fetch.bind(globalThis),
    getRestApiUrl().replace(/\/$/, ''),
    path.slice('/api/v1'.length),
    { ...init, credentials: 'include' },
  );
}

async function register(
  path: typeof marketPath | typeof brandPath,
  body: CreateMarketData['body'] | CreateBrandData['body'],
): Promise<RegistrationResult> {
  try {
    const response = await request(path, {
      body: JSON.stringify(body),
      headers: {
        Accept: 'application/json',
        'Content-Type': 'application/json',
      },
      method: 'POST',
    });
    if (response.status === conflict) return { kind: 'duplicate' };
    if (response.status === invalid) {
      const problem = zProblemDetails.safeParse(
        await response.json().catch(() => undefined),
      );
      return {
        kind: 'error',
        message: problem.data?.title ?? 'Check the registration details.',
      };
    }
    if (response.status === forbidden || response.status === unauthorized) {
      return { kind: 'error', message: 'Catalog Admin access is required.' };
    }
    if (response.ok) {
      const schema =
        path === marketPath ? zCreateMarketResponse : zCreateBrandResponse;
      schema.parse(await response.json());
      return { kind: 'created' };
    }
  } catch {
    // The request may have reached the server before the response was lost.
  }
  return { kind: 'error', message: 'Registration could not be confirmed.' };
}

export function registerMarket(body: CreateMarketData['body']) {
  return register(marketPath, body);
}

export function registerBrand(body: CreateBrandData['body']) {
  return register(brandPath, body);
}
