using System.Collections.Immutable;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel.Errors;

namespace Metaspesa.Application.Abstractions.Markets;

public sealed record QuarantinedProductObservation(
  Guid Id,
  Guid MarketId,
  string Category,
  DateOnly ObservedOn,
  ImmutableArray<RawProductObservation> Sources,
  string ErrorCode,
  string ErrorMessage,
  string Diagnostics,
  DateTimeOffset? ReplayTime = null,
  DateTimeOffset? ResolvedAt = null
) {
  public bool IsResolved => ResolvedAt.HasValue;

  public static QuarantinedProductObservation Create(ProductObservationFailure failure) {
    ArgumentNullException.ThrowIfNull(failure);

    return new QuarantinedProductObservation(
      Guid.CreateVersion7(),
      failure.MarketId,
      failure.Category,
      failure.ObservedOn,
      failure.Sources,
      GetErrorCode(failure.Error),
      failure.Error.Message,
      failure.Error.ToString());
  }

  public QuarantinedProductObservation WithResolution(DateTimeOffset replayTime) {
    if (IsResolved) { return this; }
    return this with {
      ReplayTime = replayTime,
      ResolvedAt = replayTime
    };
  }

  public QuarantinedProductObservation WithRejection(
    ImmutableArray<DomainException> errors, DateTimeOffset replayTime
  ) {
    if (IsResolved) { return this; }
    return this with {
      ReplayTime = replayTime,
      ErrorCode = GetErrorCode(errors[0]),
      ErrorMessage = errors[0].Message,
      Diagnostics = string.Join(Environment.NewLine, errors.Select(error => error.ToString()))
    };
  }

  private static string GetErrorCode(DomainException exception) =>
    exception is MarketDomainException marketError
      ? marketError.Code
      : exception.GetType().FullName!;
}