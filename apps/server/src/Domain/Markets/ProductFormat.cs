using System.Collections.Immutable;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.Markets;

public sealed class ProductFormat {
  private static Comparer<PriceSnapshot> HistoryOrder => Comparer<PriceSnapshot>.Create(
    static (left, right) => left.CompareChronologicallyTo(right));

  private readonly ImageUrl? _imageUrl;
  private readonly List<PriceSnapshot> _history;
  private readonly DateOnly? _historyFrom;
  private readonly List<PriceSnapshot> _pendingSnapshots = [];
  private ObservationDate _lastObservedOn;

  public ProductFormatId Id { get; }
  internal ProductFormatIdentity Identity { get; }

  private PriceSnapshot LatestSnapshot => _history[^1];

  private ProductFormat(
    ProductFormatId id,
    ProductFormatIdentity identity,
    ImageUrl? imageUrl,
    ObservationDate lastObservedOn,
    IEnumerable<PriceSnapshot> history,
    DateOnly? historyFrom
  ) {
    Id = id;
    Identity = identity;
    _imageUrl = imageUrl;
    _lastObservedOn = lastObservedOn;
    _history = [.. history];
    _history.Sort(HistoryOrder);
    _historyFrom = historyFrom;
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

    var snapshot = PriceSnapshot.Create(price, observedOn);
    var format = new ProductFormat(
      id,
      observation.Identity,
      ImageUrl.Create(observation.ImageUrl),
      observedOn,
      [snapshot],
      DateOnly.MinValue);
    format._pendingSnapshots.Add(snapshot);
    return format;
  }

  internal static ProductFormat Rehydrate(ProductFormatPrimitives primitives) {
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
      new ObservationDate(primitives.LastObservedOn),
      primitives.History.Select(PriceSnapshot.Rehydrate),
      primitives.HistoryFrom);
  }

  public ProductFormatPrimitives ToPrimitives() {
    return new ProductFormatPrimitives(
      Id.Value,
      Identity.Quantity.Amount,
      Identity.Quantity.UnitOfMeasure.Value,
      _imageUrl?.Value.ToString(),
      _lastObservedOn.Value,
      [.. _history.Select(snapshot => snapshot.ToPrimitives())],
      [.. _pendingSnapshots.Select(snapshot => snapshot.ToPrimitives())],
      _historyFrom);
  }

  internal void RecordSnapshot(decimal rawPrice, DateOnly rawObservedOn) {
    var price = Money.Create(rawPrice);
    var observedOn = ObservationDate.Create(rawObservedOn);

    EnsureIsLaterObservation(observedOn);
    EnsureDoesNotConflictCurrentObservation(price, observedOn);

    _lastObservedOn = observedOn;
    if (LatestSnapshot.HasSamePrice(price)) {
      return;
    }

    var snapshot = PriceSnapshot.Create(price, observedOn);
    _history.Add(snapshot);
    _pendingSnapshots.Add(snapshot);
  }

  internal void RecordHistoricalSnapshot(decimal rawPrice, DateOnly rawObservedOn) {
    if (!_lastObservedOn.IsLaterThan(rawObservedOn)) {
      RecordSnapshot(rawPrice, rawObservedOn);
      return;
    }

    var price = Money.Create(rawPrice);
    var observedOn = ObservationDate.Create(rawObservedOn);
    EnsureHistoryIncludesObservationDate(observedOn);
    EnsureDoesNotConflictAnyObservation(price, observedOn);

    PriceSnapshot? preceding = _history.LastOrDefault(snapshot =>
      !snapshot.IsLaterThan(observedOn));
    if (
      preceding?.WasObservedOn(observedOn) == true ||
      preceding?.HasSamePrice(price) == true
    ) {
      return;
    }

    if (!LatestSnapshot.IsLaterThan(observedOn)) {
      PriceSnapshot baseline = LatestSnapshot.DuplicateOn(_lastObservedOn);
      _history.Add(baseline);
      _pendingSnapshots.Add(baseline);
    }

    var recovered = PriceSnapshot.Create(price, observedOn);
    int position = _history.BinarySearch(recovered, HistoryOrder);
    _history.Insert(position < 0 ? ~position : position, recovered);
    _pendingSnapshots.Add(recovered);
  }

  private void EnsureHistoryIncludesObservationDate(ObservationDate observedOn) {
    if (!_historyFrom.HasValue) {
      throw new InsufficientPriceHistoryException(Id, observedOn);
    }
    if (observedOn.Value < _historyFrom.Value) {
      throw new InsufficientPriceHistoryException(Id, observedOn, _historyFrom.Value);
    }
  }

  private void EnsureDoesNotConflictAnyObservation(
    Money price, ObservationDate observedOn
  ) {
    if (_history.Any(snapshot => snapshot.IsConflictingWith(price, observedOn))) {
      throw new ConflictingPriceObservationException(Id, observedOn);
    }
  }

  private void EnsureDoesNotConflictCurrentObservation(
    Money price, ObservationDate observedOn
  ) {
    if (observedOn == _lastObservedOn && !LatestSnapshot.HasSamePrice(price)) {
      throw new ConflictingPriceObservationException(Id, observedOn);
    }
  }

  private void EnsureIsLaterObservation(ObservationDate observedOn) {
    if (observedOn < _lastObservedOn) {
      throw new EarlierPriceObservationException(Id, observedOn);
    }
  }

  internal bool IsIllustratedBy(Uri? imageUrl) => _imageUrl?.Value == imageUrl;

  internal bool HasPriceObservation(decimal price, DateOnly observedOn) =>
    _history.Any(snapshot => snapshot.MatchesObservation(price, observedOn));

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
  DateOnly LastObservedOn,
  ImmutableArray<PriceSnapshotPrimitives> History,
  ImmutableArray<PriceSnapshotPrimitives> PendingSnapshots,
  DateOnly? HistoryFrom
);

#pragma warning restore CA1054, CA1056