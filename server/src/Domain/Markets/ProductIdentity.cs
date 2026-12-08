namespace Metaspesa.Domain.Markets;

public readonly record struct ProductIdentity(
  MarketId MarketId,
  BrandId BrandId,
  ProductName Name
) {
  public static ProductIdentity Create(Guid marketId, Guid brandId, string name) {
    return new ProductIdentity(
      MarketId.Create(marketId),
      BrandId.Create(brandId),
      ProductName.Create(name));
  }
};