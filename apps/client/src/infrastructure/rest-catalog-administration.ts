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
  | { kind: 'created' }
  | { kind: 'duplicate' }
  | {
      kind: 'error';
      message: string;
      reason: 'access' | 'connection' | 'rejected' | 'server';
    };

type RegistrationOptions = { recoverSession?: boolean; signal?: AbortSignal };

const marketPath = '/api/v1/markets' satisfies CreateMarketData['url'];
const brandPath = '/api/v1/brands' satisfies CreateBrandData['url'];
const unauthorized = 401;
const forbidden = 403;
const invalid = 400;
const conflict = 409;

async function register(
  path: typeof marketPath | typeof brandPath,
  body: CreateMarketData['body'] | CreateBrandData['body'],
  { recoverSession = true, signal }: RegistrationOptions,
): Promise<RegistrationResult> {
  const baseUrl = getRestApiUrl().replace(/\/$/, '');
  const resource = path.slice('/api/v1'.length);
  const init: RequestInit = {
    body: JSON.stringify(body),
    credentials: 'include',
    headers: {
      Accept: 'application/json',
      'Content-Type': 'application/json',
    },
    method: 'POST',
    signal,
  };
  let response: Response;
  try {
    response = recoverSession
      ? await fetchWithSessionRecovery(
          globalThis.fetch.bind(globalThis),
          baseUrl,
          resource,
          init,
        )
      : await fetch(`${baseUrl}${resource}`, init);
  } catch {
    return {
      kind: 'error',
      message: 'Registration could not be confirmed.',
      reason: 'connection',
    };
  }
  if (response.status === conflict) return { kind: 'duplicate' };
  if (response.status === invalid) {
    const problem = zProblemDetails.safeParse(
      await response.json().catch(() => undefined),
    );
    return {
      kind: 'error',
      message: problem.data?.title ?? 'Check the registration details.',
      reason: 'rejected',
    };
  }
  if (response.status === forbidden || response.status === unauthorized) {
    return {
      kind: 'error',
      message: 'Catalog Admin access is required.',
      reason: 'access',
    };
  }
  if (response.ok) {
    const schema =
      path === marketPath ? zCreateMarketResponse : zCreateBrandResponse;
    const bodyResult = schema.safeParse(
      await response.json().catch(() => undefined),
    );
    if (bodyResult.success) return { kind: 'created' };
  }
  return {
    kind: 'error',
    message: 'Registration could not be confirmed.',
    reason: 'server',
  };
}

export function registerMarket(
  body: CreateMarketData['body'],
  options: RegistrationOptions = {},
) {
  return register(marketPath, body, options);
}

export function registerBrand(
  body: CreateBrandData['body'],
  options: RegistrationOptions = {},
) {
  return register(brandPath, body, options);
}
