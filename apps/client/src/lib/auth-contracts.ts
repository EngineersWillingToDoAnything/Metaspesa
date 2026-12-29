export interface CredentialsMessage {
  username: string;
  password: string;
}

export type ShopperRole = 'Shopper' | 'CatalogAdmin' | 'ProductManager';
