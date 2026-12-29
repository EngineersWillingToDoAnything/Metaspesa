import { fetchWithSessionRecovery } from '@/features/identity/recover-browser-session';

import {
  zGetMarketsResponse,
  zProductPageResponse,
} from '@/infrastructure/openapi_generated/zod.gen';
import MarketApiService, { MarketFilter } from '@/lib/market-api-service';
import {
  MarketProductsResult,
  MarketSummaryMessage,
} from '@/lib/market-contracts';
import { getRestApiUrl } from '@/lib/rest-api-url';

type Fetcher = (input: string, init: RequestInit) => Promise<Response>;
type MarketRequestOptions = Pick<RequestInit, 'cache' | 'signal'> & {
  recoverSession?: boolean;
  token?: string;
};

export class MarketApiError extends Error {
  public constructor(public readonly status: number) {
    super(`Market request failed (${status}).`);
  }
}

export default class RestMarketApiService implements MarketApiService {
  private readonly baseUrl: string;

  public constructor(
    baseUrl = getRestApiUrl(),
    private readonly fetcher: Fetcher = globalThis.fetch.bind(globalThis),
  ) {
    this.baseUrl = baseUrl.replace(/\/$/, '');
  }

  public async getMarkets(
    options?: MarketRequestOptions,
  ): Promise<MarketSummaryMessage[]> {
    const response = await this.request('/markets', 'GET', undefined, options);
    const body = zGetMarketsResponse.parse(await response.json());
    return body.items;
  }

  public async getMarketProducts(
    filter: MarketFilter = {},
  ): Promise<MarketProductsResult> {
    const response = await this.request('/products', 'QUERY', filter);
    return zProductPageResponse.parse(await response.json());
  }

  private async request(
    path: string,
    method: string,
    body?: unknown,
    { recoverSession = true, token, ...options }: MarketRequestOptions = {},
  ): Promise<Response> {
    const init: RequestInit = {
      ...options,
      body: body === undefined ? undefined : JSON.stringify(body),
      credentials: 'include',
      headers: {
        Accept: 'application/json',
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      },
      method,
    };
    const response = recoverSession
      ? await fetchWithSessionRecovery(this.fetcher, this.baseUrl, path, init)
      : await this.fetcher(`${this.baseUrl}${path}`, init);
    if (!response.ok) {
      throw new MarketApiError(response.status);
    }
    return response;
  }
}
