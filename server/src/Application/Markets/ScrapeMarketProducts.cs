using System.Collections.Immutable;
using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel.Errors;

namespace Metaspesa.Application.Markets;

public static class ScrapeMarketProducts {
  public sealed record Command(string MarketName, string PostalCode);

  public sealed class Handler(
    IMarketScraper marketScraper,
    IRawProductObservationProcessor observationProcessor,
    IMarketRepository marketRepository,
    IBrandRepository brandRepository,
    IProductRepository productRepository,
    TimeProvider timeProvider,
    IObservationQuarantineRepository quarantineRepository
  ) : ICommandHandler<Command> {
    private sealed record NamedProduct(
      RawProductObservation Original,
      ProcessedProductObservation Source,
      BrandName Brand,
      ProductName Name
    ) {
      public ProductIdentity CreateIdentity(
        Guid marketId, Dictionary<BrandName, Guid> brands
      ) {
        return ProductIdentity.Create(marketId, brands[Brand], Name.Value);
      }
    };

    private sealed record GroupedObservations(
      ImmutableArray<IGrouping<ProductIdentity, NamedProduct>> Groups,
      ImmutableArray<ProductObservationFailure> Failures);

    private sealed record PreparedProducts(
      ImmutableArray<Product> Products,
      ImmutableArray<ProductObservationFailure> Failures
    ) {
      public bool HasProducts => !Products.IsEmpty;
    }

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
          categoryProducts, marketId, category, cancellationToken);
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
      string category,
      CancellationToken cancellationToken
    ) {
      var observedOn = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

      GroupedObservations grouped = await GroupObservationsByIdentityAsync(
        observations, marketId, category, observedOn, cancellationToken);
      PreparedProducts prepared = await PrepareProductsAsync(
        grouped.Groups, marketId, category, observedOn, cancellationToken);

      if (prepared.HasProducts) {
        await productRepository.SaveBatchAsync(prepared.Products, cancellationToken);
      }
      ImmutableArray<ProductObservationFailure> failures = [
        .. grouped.Failures, .. prepared.Failures
      ];
      if (!failures.IsEmpty) {
        await quarantineRepository.SaveBatchAsync(failures, cancellationToken);
      }
    }

    private async Task<PreparedProducts> PrepareProductsAsync(
      ImmutableArray<IGrouping<ProductIdentity, NamedProduct>> grouped,
      Guid marketId,
      string category,
      DateOnly observedOn,
      CancellationToken cancellationToken
    ) {
      if (grouped.IsEmpty) { return new PreparedProducts([], []); }

      IReadOnlyDictionary<ProductIdentity, Product> existing =
        await productRepository.GetBatchAsync(
          [.. grouped.Select(group => group.Key)], cancellationToken);

      var batch = new List<Product>(grouped.Length);
      var failures = new List<ProductObservationFailure>();
      foreach (IGrouping<ProductIdentity, NamedProduct> group in grouped) {
        try {
          Product product = RegisterObservation(marketId, observedOn, existing, group);
          batch.Add(product);
        } catch (DomainException error) {
          failures.Add(new ProductObservationFailure(
            marketId,
            category,
            observedOn,
            [.. group.Select(product => product.Original)],
            error));
        }
      }
      return new PreparedProducts([.. batch], [.. failures]);
    }

    private static Product RegisterObservation(
      Guid marketId,
      DateOnly observedOn,
      IReadOnlyDictionary<ProductIdentity, Product> existing,
      IGrouping<ProductIdentity, NamedProduct> group
    ) {
      ProductObservationParams observation = CreateObservation(
        marketId, observedOn, group);
      if (existing.TryGetValue(group.Key, out Product? product)) {
        product.RegisterObservation(observation);
        return product;
      }

      return Product.Create(observation);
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

    private async Task<GroupedObservations> GroupObservationsByIdentityAsync(
      IReadOnlyCollection<RawProductObservation> observations,
      Guid marketId,
      string category,
      DateOnly observedOn,
      CancellationToken cancellationToken
    ) {
      var products = new List<NamedProduct>();
      var failures = new List<ProductObservationFailure>();
      foreach (RawProductObservation source in observations) {
        try {
          ProcessedProductObservation processed = observationProcessor.Process(source);
          products.Add(new NamedProduct(
            source,
            processed,
            BrandName.Create(processed.BrandName),
            ProductName.Create(processed.Name)));
        } catch (DomainException error) {
          failures.Add(new ProductObservationFailure(
            marketId, category, observedOn, [source], error));
        }
      }

      if (products.Count == 0) {
        return new GroupedObservations([], [.. failures]);
      }

      Dictionary<BrandName, Guid> brands = await ResolveBrandsAsync(
        products, cancellationToken);

      var knownProducts = new List<NamedProduct>();
      foreach (NamedProduct product in products) {
        if (brands.ContainsKey(product.Brand)) {
          knownProducts.Add(product);
        } else {
          failures.Add(new ProductObservationFailure(
            marketId, category, observedOn, [product.Original],
            new UnknownProductBrandException(product.Name, product.Brand)));
        }
      }

      return new GroupedObservations(
        [.. knownProducts.GroupBy(p => p.CreateIdentity(marketId, brands))],
        [.. failures]);
    }

    private async Task<Dictionary<BrandName, Guid>> ResolveBrandsAsync(
      IReadOnlyCollection<NamedProduct> products,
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

      return brands;
    }
  }
}