namespace Metaspesa.Application.Abstractions.Markets;

public interface IRawProductObservationProcessor {
  ProcessedProductObservation Process(RawProductObservation observation);
}