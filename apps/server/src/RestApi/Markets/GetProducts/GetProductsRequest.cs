namespace Metaspesa.RestApi.Markets.GetProducts;

/// <summary>Product catalog query filters.</summary>
internal sealed record GetProductsRequest {
  /// <summary>Case-insensitive literal fragment of either the product or brand name. Surrounding whitespace is ignored.</summary>
  public string? Search { get; init; }

  /// <summary>Include products from several markets. IDs must be UUIDs.</summary>
  public IReadOnlyCollection<Guid>? MarketId { get; init; }

  /// <summary>One-based page number; defaults to 1.</summary>
  public int? Page { get; init; }

  /// <summary>Maximum products per page, from 1 to 100; defaults to 24.</summary>
  public int? PageSize { get; init; }

  /// <summary>Sort by name or lowest latest format price. Defaults to name.</summary>
  public string? Sort { get; init; }
}