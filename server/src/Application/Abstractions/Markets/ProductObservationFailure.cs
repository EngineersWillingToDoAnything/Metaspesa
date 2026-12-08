using System.Collections.Immutable;
using Metaspesa.Domain.SharedKernel.Errors;

namespace Metaspesa.Application.Abstractions.Markets;

public sealed record ProductObservationFailure(
  Guid MarketId,
  string Category,
  DateOnly ObservedOn,
  ImmutableArray<RawProductObservation> Sources,
  DomainException Error);