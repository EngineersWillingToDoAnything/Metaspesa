namespace Metaspesa.Database.Entities;

internal class ObservationQuarantineIncidentDbEntity {
  public Guid Id { get; set; }
  public Guid AttemptId { get; set; }
  public Guid MarketId { get; set; }
  public string Category { get; set; } = null!;
  public DateOnly ObservedOn { get; set; }
  public DateTimeOffset CreatedAt { get; set; }
  public string ErrorCode { get; set; } = null!;
  public string ErrorMessage { get; set; } = null!;
  public string Diagnostics { get; set; } = null!;
  public string SourceObservations { get; set; } = null!;

  public MarketDbEntity Market { get; set; } = null!;
}