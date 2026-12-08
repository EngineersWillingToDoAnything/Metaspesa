namespace Metaspesa.Database.Entities;

internal class ObservationQuarantineIncidentDbEntity {
  public Guid Id { get; set; }
  public Guid MarketId { get; set; }
  public string Category { get; set; } = null!;
  public DateOnly ObservedOn { get; set; }
  public DateTimeOffset? ReplayTime { get; set; }
  public DateTimeOffset? ResolvedAt { get; set; }
  public string ErrorCode { get; set; } = null!;
  public string ErrorMessage { get; set; } = null!;
  public string Diagnostics { get; set; } = null!;
  public string SourceObservations { get; set; } = null!;

  public MarketDbEntity Market { get; set; } = null!;
}