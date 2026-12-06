using System.Text.Json.Serialization;

namespace Metaspesa.RestApi.Markets.ReplayFailedObservations;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ReplayFailedObservationsRequest(DateOnly ObservedOn);
