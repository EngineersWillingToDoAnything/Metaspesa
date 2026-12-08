using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;
using Microsoft.Kiota.Abstractions.Serialization;
using Microsoft.Kiota.Serialization.Json;

namespace Metaspesa.Infrastructure.Scraping;

internal sealed class ScraperJsonParseNodeFactory : IParseNodeFactory {
  public string ValidContentType => MediaTypeNames.Application.Json;

  public async Task<IParseNode> GetRootParseNodeAsync(
    string contentType, Stream content, CancellationToken cancellationToken = default
  ) {
    if (!MediaTypeHeaderValue.TryParse(contentType, out MediaTypeHeaderValue? header)) {
      throw new JsonException("Scraper API returned an invalid media type.");
    }
    JsonValueKind expected = GetExpectedJsonValueKind(header);

    using JsonDocument document = await JsonDocument.ParseAsync(
      content, cancellationToken: cancellationToken);
    if (document.RootElement.ValueKind != expected) {
      throw new JsonException("Scraper API returned an unexpected JSON response shape.");
    }
    return new JsonParseNode(document.RootElement.Clone());
  }

  private static JsonValueKind GetExpectedJsonValueKind(
    MediaTypeHeaderValue header
  ) {
    return header.MediaType switch {
      string mediaType when string.Equals(
        mediaType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase
      ) => JsonValueKind.Array,
      string mediaType when string.Equals(
        mediaType, MediaTypeNames.Application.ProblemJson, StringComparison.OrdinalIgnoreCase
      ) => JsonValueKind.Object,
      _ => throw new JsonException("Scraper API returned an unsupported media type."),
    };
  }
}