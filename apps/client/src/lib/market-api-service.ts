import { MarketProductsResult, MarketSummaryMessage } from './market-contracts';

export type MarketFilter = {
  marketId?: string[];
  page?: number;
  pageSize?: number;
  search?: string;
  sort?: 'name' | 'priceAsc' | 'priceDesc';
};

export default interface MarketApiService {
  getMarketProducts(filter: MarketFilter): Promise<MarketProductsResult>;
  getMarkets(): Promise<MarketSummaryMessage[]>;
}
