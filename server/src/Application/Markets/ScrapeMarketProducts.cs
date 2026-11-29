using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;

namespace Metaspesa.Application.Markets;

public static class ScrapeMarketProducts {
  public sealed record Command(string MarketName, string PostalCode);

  public sealed class Handler(
    IMarketScraper marketScraper,
    IRawProductObservationProcessor observationProcessor,
    IMarketRepository marketRepository,
    IBrandRepository brandRepository,
    IProductRepository productRepository,
    TimeProvider timeProvider
  ) : ICommandHandler<Command> {
    private sealed record NamedProduct(
      ProcessedProductObservation Source, BrandName Brand, ProductName Name) {
      public ProductIdentity CreateIdentity(
        Guid marketId, Dictionary<BrandName, Guid> brands
      ) {
        return new ProductIdentity(
          MarketId.Create(marketId),
          BrandId.Create(brands[Brand]),
          Name);
      }
    };

    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);
      ArgumentException.ThrowIfNullOrWhiteSpace(command.PostalCode);

      Guid marketId = await ResolveMarketAsync(
        command.MarketName, cancellationToken);

      IReadOnlyCollection<string> categories = await marketScraper
        .GetCategoriesAsync(
          command.MarketName, command.PostalCode, cancellationToken);
      foreach (string category in categories) {
        await ProcessCategoryAsync(command, marketId, category, cancellationToken);
      }
    }

    private async Task ProcessCategoryAsync(
      Command command,
      Guid marketId,
      string category,
      CancellationToken cancellationToken
    ) {
      IReadOnlyCollection<RawProductObservation> categoryProducts =
        await marketScraper.GetCategoryProductsAsync(
          command.MarketName, category, command.PostalCode, cancellationToken);
      if (categoryProducts.Count != 0) {
        await ProcessProductsAsync(
          categoryProducts, marketId, cancellationToken);
      }
    }

    private async Task<Guid> ResolveMarketAsync(
      string marketName, CancellationToken cancellationToken
    ) {
      IReadOnlyDictionary<string, Guid> resolvedMarkets =
        await marketRepository.ResolveMarketsAsync(
          [marketName], cancellationToken);

      if (!resolvedMarkets.TryGetValue(marketName, out Guid marketId)) {
        throw new UnknownMarketException(MarketName.Create(marketName));
      }

      return marketId;
    }

    private async Task ProcessProductsAsync(
      IReadOnlyCollection<RawProductObservation> observations,
      Guid marketId,
      CancellationToken cancellationToken
    ) {
      var observedOn = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

      IGrouping<ProductIdentity, NamedProduct>[] grouped =
        await GroupObservationsByIdentityAsync(
          observations, marketId, cancellationToken);
      IReadOnlyDictionary<ProductIdentity, Product> existing =
        await productRepository.GetBatchAsync(
          [.. grouped.Select(group => group.Key)], cancellationToken);

      var batch = new List<Product>(grouped.Length);
      foreach (IGrouping<ProductIdentity, NamedProduct> group in grouped) {
        ProductObservationParams observation = CreateObservation(
          marketId, observedOn, group);
        if (existing.TryGetValue(group.Key, out Product? product)) {
          product.RegisterObservation(observation);
        } else {
          product = Product.Create(observation);
        }
        batch.Add(product);
      }

      await productRepository.SaveBatchAsync(batch, cancellationToken);
    }

    private static ProductObservationParams CreateObservation(
      Guid marketId,
      DateOnly observedOn,
      IGrouping<ProductIdentity, NamedProduct> group
    ) {
      return new ProductObservationParams(
        marketId,
        group.Key.BrandId.Value,
        group.Key.Name.Value,
        observedOn,
        [.. group.Select(product => new ProductFormatObservationParams(
          product.Source.Quantity,
          product.Source.UnitOfMeasure,
          product.Source.Price,
          product.Source.ImageUrl))]);
    }

    private async Task<IGrouping<ProductIdentity, NamedProduct>[]>
    GroupObservationsByIdentityAsync(
      IReadOnlyCollection<RawProductObservation> observations,
      Guid marketId,
      CancellationToken cancellationToken
    ) {
      NamedProduct[] products = [.. observations
        .Select(observationProcessor.Process)
        .Select(p => new NamedProduct(
          p, BrandName.Create(p.BrandName), ProductName.Create(p.Name)))
      ];

      Dictionary<BrandName, Guid> brands = await ResolveBrandsAsync(
        products, cancellationToken);

      return [.. products.GroupBy(p => p.CreateIdentity(marketId, brands))];
    }

    private async Task<Dictionary<BrandName, Guid>> ResolveBrandsAsync(
      NamedProduct[] products,
      CancellationToken cancellationToken
    ) {
      IReadOnlyCollection<string> brandNames = [.. products
        .Select(product => product.Brand.Value)
        .Distinct(StringComparer.InvariantCultureIgnoreCase)
      ];
      IReadOnlyDictionary<string, Guid> resolvedBrands = await brandRepository
        .ResolveBrandsAsync(brandNames, cancellationToken);

      var brands = resolvedBrands.ToDictionary(
        pair => BrandName.Create(pair.Key), pair => pair.Value);

      NamedProduct? unknownBrand = products.FirstOrDefault(
        product => !brands.ContainsKey(product.Brand));
      if (unknownBrand is not null) {
        throw new UnknownProductBrandException(
          unknownBrand.Name, unknownBrand.Brand);
      }

      return brands;
    }
  }
}