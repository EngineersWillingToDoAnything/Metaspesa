using System.Collections.Immutable;
using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel.Errors;

namespace Metaspesa.Application.Markets;

public static class ReplayFailedObservations {
  public sealed record Command(DateOnly ObservedOn);

  public sealed class Handler(
    IObservationQuarantineRepository quarantineRepository,
    IRawProductObservationProcessor observationProcessor,
    IBrandRepository brandRepository,
    IProductRepository productRepository,
    TimeProvider timeProvider
  ) : ICommandHandler<Command, bool> {
    private sealed record NamedProduct(
      Guid IncidentId,
      Guid MarketId,
      ProcessedProductObservation Source,
      BrandName Brand,
      ProductName Name
    ) {
      public static NamedProduct Create(
        QuarantinedProductObservation incident,
        ProcessedProductObservation processed
      ) {
        return new NamedProduct(
          incident.Id,
          incident.MarketId,
          processed,
          BrandName.Create(processed.BrandName),
          ProductName.Create(processed.Name));
      }
    };

    private sealed record Rejection(Guid IncidentId, DomainException Error) {
      public static Rejection Create(NamedProduct product) {
        return new Rejection(
          product.IncidentId,
          new UnknownProductBrandException(product.Name, product.Brand));
      }
    }

    private sealed record ProcessedObservations(
      ImmutableArray<NamedProduct> Products, ImmutableArray<Rejection> Failures);
    private sealed record IncidentProductGroup(
      Guid IncidentId,
      ProductIdentity Identity,
      ImmutableArray<ProcessedProductObservation> Sources);
    private sealed record GroupedObservations(
      ImmutableArray<IncidentProductGroup> Groups,
      ImmutableArray<Rejection> Failures);
    private sealed record PreparedProducts(
      ImmutableArray<Product> Products, ImmutableArray<Rejection> Failures);

    public async Task<bool> Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);
      _ = ObservationDate.Create(command.ObservedOn);
      await EnsureDateMatchesEarliestFailureDateAsync(command.ObservedOn, cancellationToken);

      IReadOnlyCollection<QuarantinedProductObservation> incidents = await quarantineRepository
        .GetUnresolvedAsync(command.ObservedOn, cancellationToken);
      if (incidents.Count == 0) {
        return true;
      }

      ProcessedObservations processed = ProcessObservations(incidents);
      GroupedObservations grouped = await GroupObservationsAsync(
        processed.Products, cancellationToken);
      var failures = new List<Rejection>([.. processed.Failures, .. grouped.Failures]);
      ImmutableArray<IncidentProductGroup> remaining = grouped.Groups;
      while (!remaining.IsEmpty) {
        ImmutableArray<IncidentProductGroup> batch = [..
          remaining.DistinctBy(group => group.Identity)
        ];
        PreparedProducts prepared = await PrepareProductsAsync(
          batch, command.ObservedOn, cancellationToken);
        if (!prepared.Products.IsEmpty) {
          await productRepository.SaveBatchAsync(
            prepared.Products, cancellationToken);
        }
        failures.AddRange(prepared.Failures);
        HashSet<IncidentProductGroup> completed = [.. batch];
        remaining = [.. remaining.Where(group => !completed.Contains(group))];
      }

      await SaveIncidentsAsync(incidents, failures, cancellationToken);
      return failures.Count == 0;
    }

    private async Task EnsureDateMatchesEarliestFailureDateAsync(
      DateOnly observedOn, CancellationToken cancellationToken
    ) {
      DateOnly? earliestUnresolvedDate = await quarantineRepository
        .GetEarliestUnresolvedDateAsync(cancellationToken);
      if (earliestUnresolvedDate.HasValue && observedOn > earliestUnresolvedDate.Value) {
        throw new EarlierUnresolvedObservationsException(observedOn, earliestUnresolvedDate.Value);
      }
    }

    private ProcessedObservations ProcessObservations(
      IReadOnlyCollection<QuarantinedProductObservation> incidents
    ) {
      var products = new List<NamedProduct>();
      var failures = new List<Rejection>();

      foreach (QuarantinedProductObservation incident in incidents) {
        foreach (RawProductObservation source in incident.Sources) {
          try {
            ProcessedProductObservation processed = observationProcessor
              .Process(source);
            products.Add(NamedProduct.Create(incident, processed));
          } catch (DomainException error) {
            failures.Add(new Rejection(incident.Id, error));
          }
        }
      }
      return new ProcessedObservations([.. products], [.. failures]);
    }

    private async Task<GroupedObservations> GroupObservationsAsync(
      ImmutableArray<NamedProduct> products, CancellationToken cancellationToken
    ) {
      if (products.IsEmpty) {
        return new GroupedObservations([], []);
      }
      Dictionary<BrandName, Guid> brands = await ResolveBrandsAsync(
        products, cancellationToken);
      var known = new List<NamedProduct>();
      var failures = new List<Rejection>();
      foreach (NamedProduct product in products) {
        if (brands.ContainsKey(product.Brand)) {
          known.Add(product);
        } else {
          failures.Add(Rejection.Create(product));
        }
      }

      ImmutableArray<IncidentProductGroup> groups = [.. known.GroupBy(product =>
        (
          product.IncidentId,
          Identity: ProductIdentity.Create(product.MarketId, brands[product.Brand], product.Name.Value)
        ))
        .Select(group => new IncidentProductGroup(
          group.Key.IncidentId,
          group.Key.Identity,
          [.. group.Select(product => product.Source)]))];

      return new GroupedObservations(groups, [.. failures]);
    }

    private async Task<Dictionary<BrandName, Guid>> ResolveBrandsAsync(
      ImmutableArray<NamedProduct> products,
      CancellationToken cancellationToken
    ) {
      IReadOnlyCollection<string> names = [.. products
        .Select(product => product.Brand.Value)
        .Distinct(StringComparer.InvariantCultureIgnoreCase)
      ];

      IReadOnlyDictionary<string, Guid> resolved = await brandRepository
        .ResolveBrandsAsync(names, cancellationToken);

      return resolved.ToDictionary(
        pair => BrandName.Create(pair.Key),
        pair => pair.Value);
    }

    private async Task<PreparedProducts> PrepareProductsAsync(
      ImmutableArray<IncidentProductGroup> groups,
      DateOnly observedOn,
      CancellationToken cancellationToken
    ) {
      IReadOnlyDictionary<ProductIdentity, Product> existing = await productRepository.GetBatchWithHistoryAsync(
        [.. groups.Select(group => group.Identity)],
        observedOn,
        cancellationToken);
      var products = new List<Product>();
      var failures = new List<Rejection>();
      foreach (IncidentProductGroup group in groups) {
        try {
          ProductObservationParams observation = CreateProductObservation(
            observedOn, group);
          if (existing.TryGetValue(group.Identity, out Product? product)) {
            product.RegisterHistoricalObservation(observation);
          } else {
            product = Product.Create(observation);
          }
          products.Add(product);
        } catch (DomainException error) {
          failures.Add(new Rejection(group.IncidentId, error));
        }
      }
      return new PreparedProducts([.. products], [.. failures]);
    }

    private static ProductObservationParams CreateProductObservation(
      DateOnly observedOn, IncidentProductGroup group
    ) {
      return new ProductObservationParams(
        group.Identity.MarketId.Value,
        group.Identity.BrandId.Value,
        group.Identity.Name.Value,
        observedOn,
        [.. group.Sources.Select(source => new ProductFormatObservationParams(
          source.Quantity,
          source.UnitOfMeasure,
          source.Price,
          source.ImageUrl))
        ]);
    }

    private async Task SaveIncidentsAsync(
      IReadOnlyCollection<QuarantinedProductObservation> incidents,
      List<Rejection> failures,
      CancellationToken cancellationToken
    ) {
      DateTimeOffset replayTime = timeProvider.GetUtcNow();
      ILookup<Guid, Rejection> rejected = failures.ToLookup(failure => failure.IncidentId);
      QuarantinedProductObservation[] updated = [.. incidents.Select(incident =>
        rejected.Contains(incident.Id)
          ? incident.WithRejection([.. rejected[incident.Id].Select(failure => failure.Error)], replayTime)
          : incident.WithResolution(replayTime))];
      await quarantineRepository.SaveBatchAsync(updated, cancellationToken);
    }
  }
}