using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;

namespace Metaspesa.Domain.UnitTests.Markets;

public class ProductIdentityTests {
  [Fact]
  public void Create_PreservesMarketId() {
    var marketId = Guid.Parse("00000000-0000-7000-8000-000000000001");
    var brandId = Guid.Parse("00000000-0000-7000-8000-000000000002");
    var observation = new ProductObservationParams(
      marketId, brandId, " Milk ", new DateOnly(2026, 7, 28), []);

    var identity = ProductIdentity.Create(observation.MarketId, observation.BrandId, observation.ProductName);

    Assert.Equal(MarketId.Create(marketId), identity.MarketId);
  }

  [Fact]
  public void Create_PreservesBrandId() {
    var marketId = Guid.Parse("00000000-0000-7000-8000-000000000001");
    var brandId = Guid.Parse("00000000-0000-7000-8000-000000000002");
    var observation = new ProductObservationParams(
      marketId, brandId, " Milk ", new DateOnly(2026, 7, 28), []);

    var identity = ProductIdentity.Create(observation.MarketId, observation.BrandId, observation.ProductName);

    Assert.Equal(BrandId.Create(brandId), identity.BrandId);
  }

  [Fact]
  public void Equality_DistinguishesDifferentMarket() {
    var marketId = MarketId.Create(Guid.Parse("00000000-0000-7000-8000-000000000001"));
    var brandId = BrandId.Create(Guid.Parse("00000000-0000-7000-8000-000000000002"));
    var first = new ProductIdentity(marketId, brandId, new ProductName("Milk"));
    var second = new ProductIdentity(MarketId.Create(Guid.Parse("00000000-0000-7000-8000-000000000099")), brandId, new ProductName("Milk"));

    Assert.NotEqual(first, second);
  }

  [Fact]
  public void Equality_DistinguishesDifferentBrand() {
    var marketId = MarketId.Create(Guid.Parse("00000000-0000-7000-8000-000000000001"));
    var brandId = BrandId.Create(Guid.Parse("00000000-0000-7000-8000-000000000002"));
    var first = new ProductIdentity(marketId, brandId, new ProductName("Milk"));
    var second = new ProductIdentity(marketId, BrandId.Create(Guid.Parse("00000000-0000-7000-8000-000000000099")), new ProductName("Milk"));

    Assert.NotEqual(first, second);
  }

  [Fact]
  public void Equality_DistinguishesDifferentProductName() {
    var marketId = MarketId.Create(Guid.Parse("00000000-0000-7000-8000-000000000001"));
    var brandId = BrandId.Create(Guid.Parse("00000000-0000-7000-8000-000000000002"));
    var first = new ProductIdentity(marketId, brandId, new ProductName("Milk"));
    var second = new ProductIdentity(marketId, brandId, new ProductName("Bread"));

    Assert.NotEqual(first, second);
  }

  [Fact]
  public void GetHashCode_MatchesEquivalentIdentity() {
    var marketId = MarketId.Create(Guid.Parse("00000000-0000-7000-8000-000000000001"));
    var brandId = BrandId.Create(Guid.Parse("00000000-0000-7000-8000-000000000002"));
    var first = new ProductIdentity(marketId, brandId, new ProductName("Milk"));
    var second = new ProductIdentity(marketId, brandId, new ProductName("MILK"));

    Assert.Equal(first.GetHashCode(), second.GetHashCode());
  }

  [Fact]
  public void Grouping_CombinesEquivalentProductIdentities() {
    var marketId = MarketId.Create(Guid.Parse("00000000-0000-7000-8000-000000000001"));
    var brandId = BrandId.Create(Guid.Parse("00000000-0000-7000-8000-000000000002"));
    var first = new ProductIdentity(marketId, brandId, new ProductName("Milk"));
    var second = new ProductIdentity(marketId, brandId, new ProductName("MILK"));
    ProductIdentity[] identities = [first, second];

    IEnumerable<IGrouping<ProductIdentity, ProductIdentity>> groups = identities.GroupBy(identity => identity);

    Assert.Single(groups);
  }
}