using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Metaspesa.Application.Abstractions.Markets;

namespace Metaspesa.Database.Repositories;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ImmutableArray<RawProductObservation>))]
internal sealed partial class ObservationQuarantineJsonContext : JsonSerializerContext;