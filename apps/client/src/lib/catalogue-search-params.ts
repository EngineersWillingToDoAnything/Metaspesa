import { singleStringParam, type SearchParamSource } from './search-params';

const marketIdFormat = /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i;
const emptyMarketId = '00000000-0000-0000-0000-000000000000';

export function catalogueFilters(params: SearchParamSource) {
  const market = singleStringParam(params, 'market');
  return {
    market:
      market && market !== emptyMarketId && marketIdFormat.test(market)
        ? market.toLowerCase()
        : undefined,
    query: singleStringParam(params, 'query')?.trim() ?? '',
  };
}
