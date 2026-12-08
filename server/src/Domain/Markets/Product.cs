using System.Collections.Immutable;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.Markets;

public sealed class Product : AggregateRoot {
  private readonly ProductIdentity _identity;
  private readonly List<ProductFormat> _formats;
  private readonly List<ProductFormat> _pendingFormats = [];

  public ProductId Id { get; }

  private Product(
    ProductId id,
    ProductIdentity identity,
    IEnumerable<ProductFormat> formats
  ) {
    Id = id;
    _identity = identity;
    _formats = [.. formats];
  }

  public static Product Create(ProductObservationParams observation) {
    ArgumentNullException.ThrowIfNull(observation);

    var identity = ProductIdentity.Create(
      observation.MarketId, observation.BrandId, observation.ProductName);
    var product = new Product(ProductId.Create(Uid.Create()), identity, []);
    product.RegisterObservation(observation);
    return product;
  }

  public static Product Rehydrate(ProductPrimitives primitives) {
    ArgumentNullException.ThrowIfNull(primitives);

    var id = new ProductId(primitives.Id);
    var identity = new ProductIdentity(
      new MarketId(primitives.MarketId),
      new BrandId(primitives.BrandId),
      new ProductName(primitives.Name));
    IEnumerable<ProductFormat> formats = primitives.Formats
      .Select(ProductFormat.Rehydrate);

    return new Product(id, identity, formats);
  }

  public ProductPrimitives ToPrimitives() {
    ImmutableArray<ProductFormatPrimitives> formats = [..
      _formats.Select(format => format.ToPrimitives())
    ];
    ImmutableArray<Guid> pendingFormatIds = [..
      _pendingFormats.Select(format => format.Id.Value)
    ];

    return new ProductPrimitives(
      Id.Value,
      _identity.Name.Value,
      _identity.BrandId.Value,
      _identity.MarketId.Value,
      formats,
      pendingFormatIds);
  }

  public void RegisterObservation(ProductObservationParams observation) {
    ArgumentNullException.ThrowIfNull(observation);
    EnsureHasSameIdentity(observation);
    EnsureObservationIsNotEmpty(observation);

    List<PreparedFormatObservation> prepared = PrepareFormats(observation);
    var existing = _formats.ToDictionary(format => format.Identity);

    foreach (PreparedFormatObservation incoming in prepared) {
      if (existing.TryGetValue(incoming.Identity, out ProductFormat? format)) {
        format.RecordSnapshot(incoming.Price, observation.ObservedOn);
      } else {
        AddFormat(incoming, observation.ObservedOn);
      }
    }
  }

  public void RegisterHistoricalObservation(ProductObservationParams observation) {
    ArgumentNullException.ThrowIfNull(observation);
    EnsureHasSameIdentity(observation);
    EnsureObservationIsNotEmpty(observation);

    List<PreparedFormatObservation> prepared = PrepareFormats(observation);
    var existing = _formats.ToDictionary(format => format.Identity);

    foreach (PreparedFormatObservation incoming in prepared) {
      if (existing.TryGetValue(incoming.Identity, out ProductFormat? format)) {
        format.RecordHistoricalSnapshot(incoming.Price, observation.ObservedOn);
      } else {
        AddFormat(incoming, observation.ObservedOn);
      }
    }
  }

  private void AddFormat(PreparedFormatObservation incoming, DateOnly observedOn) {
    var format = ProductFormat.Create(incoming, observedOn);
    _formats.Add(format);
    _pendingFormats.Add(format);
  }

  private static List<PreparedFormatObservation> PrepareFormats(
    ProductObservationParams observation
  ) {
    var identities = new HashSet<ProductFormatIdentity>();
    var prepared = new List<PreparedFormatObservation>();
    foreach (ProductFormatObservationParams format in observation.Formats) {
      PreparedFormatObservation incoming = PrepareFormatObservation(format);
      if (!identities.Add(incoming.Identity)) {
        throw new DuplicateObservedProductFormatException(incoming.Identity);
      }
      prepared.Add(incoming);
    }
    return prepared;
  }

  private static PreparedFormatObservation PrepareFormatObservation(
    ProductFormatObservationParams observation
  ) {
    return new PreparedFormatObservation(
      ProductFormatIdentity.Create(observation),
      observation.Price,
      observation.ImageUrl);
  }

  private void EnsureHasSameIdentity(ProductObservationParams observation) {
    var identity = ProductIdentity.Create(
      observation.MarketId, observation.BrandId, observation.ProductName);
    if (identity != _identity) {
      throw new ProductObservationIdentityMismatchException(_identity, identity);
    }
  }

  private static void EnsureObservationIsNotEmpty(
    ProductObservationParams observation
  ) {
    if (observation.Formats is null || observation.Formats.Count == 0) {
      throw new EmptyProductObservationException();
    }
  }

  public bool IsIdentifiedBy(Guid marketId, Guid brandId, string name) =>
    _identity.MarketId.Value == marketId &&
    _identity.BrandId.Value == brandId &&
    _identity.Name == new ProductName(name);

  public bool IsNamed(string name) => _identity.Name.Value == name;

  public bool OffersFormat(ProductFormatObservationParams observation) =>
    _formats.Any(format =>
      format.Identity == ProductFormatIdentity.Create(observation));

  public int CountFormats() => _formats.Count;

  public bool HasPriceObservation(
    ProductFormatObservationParams observation, DateOnly observedOn
  ) {
    return _formats.Any(format =>
      format.Identity == ProductFormatIdentity.Create(observation) &&
      format.HasPriceObservation(observation.Price, observedOn));
  }

  public bool HasPendingFormat(ProductFormatObservationParams observation) {
    return _pendingFormats.Any(format =>
      format.Identity == ProductFormatIdentity.Create(observation));
  }

  public int CountPendingFormats() => _pendingFormats.Count;

  public bool HasPendingPriceObservation(
    ProductFormatObservationParams observation, DateOnly observedOn
  ) {
    return _formats.Any(format =>
      format.Identity == ProductFormatIdentity.Create(observation) &&
      format.HasPendingPriceObservation(observation.Price, observedOn));
  }

  public int CountPendingPriceObservations() {
    return _formats.Sum(format => format.CountPendingPriceObservations());
  }
}

public sealed record ProductPrimitives(
  Guid Id,
  string Name,
  Guid BrandId,
  Guid MarketId,
  ImmutableArray<ProductFormatPrimitives> Formats,
  ImmutableArray<Guid> PendingFormatIds
);