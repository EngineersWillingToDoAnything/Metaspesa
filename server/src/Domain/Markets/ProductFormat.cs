using System.Collections.Immutable;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.Markets;

public sealed class ProductFormat {
  private readonly ImageUrl? _imageUrl;
  private PriceSnapshot _latestSnapshot;
  private readonly List<PriceSnapshot> _pendingSnapshots = [];

  public ProductFormatId Id { get; }
  internal ProductFormatIdentity Identity { get; }

  private ProductFormat(
    ProductFormatId id,
    ProductFormatIdentity identity,
    ImageUrl? imageUrl,
    PriceSnapshot latestSnapshot
  ) {
    Id = id;
    Identity = identity;
    _imageUrl = imageUrl;
    _latestSnapshot = latestSnapshot;
  }

  internal static PreparedFormatObservation PrepareObservation(
    ProductFormatObservationParams observation
  ) {
    ArgumentNullException.ThrowIfNull(observation);

    return new PreparedFormatObservation(
      ProductFormatIdentity.Create(observation),
      observation.Price,
      observation.ImageUrl);
  }

  internal static ProductFormat Create(
    PreparedFormatObservation observation, DateOnly rawObservedOn
  ) {
    var id = ProductFormatId.Create(Uid.Create());
    var price = Money.Create(observation.Price);
    var observedOn = ObservationDate.Create(rawObservedOn);

    var format = new ProductFormat(
      id,
      observation.Identity,
      ImageUrl.Create(observation.ImageUrl),
      PriceSnapshot.Create(price, observedOn));
    format._pendingSnapshots.Add(format._latestSnapshot);
    return format;
  }

  internal static ProductFormat Rehydrate(
    ProductFormatPrimitives primitives
  ) {
    var identity = new ProductFormatIdentity(new Quantity(
      primitives.Quantity,
      new UnitOfMeasure(primitives.UnitOfMeasure)));
    ImageUrl? imageUrl = primitives.ImageUrl is null
      ? null
      : new ImageUrl(new Uri(primitives.ImageUrl, UriKind.RelativeOrAbsolute));

    return new ProductFormat(
      new ProductFormatId(primitives.Id),
      identity,
      imageUrl,
      PriceSnapshot.Rehydrate(primitives.LatestSnapshot));
  }

  public ProductFormatPrimitives ToPrimitives() {
    return new ProductFormatPrimitives(
      Id.Value,
      Identity.Quantity.Amount,
      Identity.Quantity.UnitOfMeasure.Value,
      _imageUrl?.Value.ToString(),
      _latestSnapshot.ToPrimitives(),
      [.. _pendingSnapshots.Select(s => s.ToPrimitives())]);
  }

  internal bool RecordSnapshot(decimal rawPrice, DateOnly rawObservedOn) {
    var price = Money.Create(rawPrice);
    var observedOn = ObservationDate.Create(rawObservedOn);

    EnsureIsLaterObservation(observedOn);
    EnsureDoesNotConflictCurrentObservation(price, observedOn);

    if (_latestSnapshot.HasSamePrice(price)) {
      return false;
    }

    _latestSnapshot = PriceSnapshot.Create(price, observedOn);
    _pendingSnapshots.Add(_latestSnapshot);
    return true;
  }

  private void EnsureDoesNotConflictCurrentObservation(
    Money price, ObservationDate observedOn
  ) {
    if (_latestSnapshot.IsConflictingWith(price, observedOn)) {
      throw new ConflictingPriceObservationException(Id, observedOn);
    }
  }

  private void EnsureIsLaterObservation(ObservationDate observedOn) {
    if (_latestSnapshot.IsLaterThan(observedOn)) {
      throw new EarlierPriceObservationException(Id, observedOn);
    }
  }

  internal bool IsIllustratedBy(Uri? imageUrl) => _imageUrl?.Value == imageUrl;

  internal bool HasPriceObservation(decimal price, DateOnly observedOn) =>
    _latestSnapshot.MatchesObservation(price, observedOn);

  internal bool HasPendingPriceObservation(decimal price, DateOnly observedOn) =>
    _pendingSnapshots.Any(snapshot => snapshot.MatchesObservation(price, observedOn));

  internal int CountPendingPriceObservations() => _pendingSnapshots.Count;

}

internal sealed record PreparedFormatObservation(
  ProductFormatIdentity Identity, decimal Price, Uri ImageUrl);

#pragma warning disable CA1054, CA1056 // Persistence snapshots intentionally represent URLs as primitive strings.

public sealed record ProductFormatPrimitives(
  Guid Id,
  decimal Quantity,
  string UnitOfMeasure,
  string? ImageUrl,
  PriceSnapshotPrimitives LatestSnapshot,
  ImmutableArray<PriceSnapshotPrimitives> PendingSnapshots
);

#pragma warning restore CA1054, CA1056