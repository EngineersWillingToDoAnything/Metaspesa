namespace Metaspesa.Application.Abstractions.Markets;

public interface IMarketScraper {
  Task<IReadOnlyCollection<string>> GetCategoriesAsync(
    string marketName,
    string postalCode,
    CancellationToken cancellationToken = default);

  Task<IReadOnlyCollection<RawProductObservation>> GetCategoryProductsAsync(
    string marketName,
    string categoryName,
    string postalCode,
    CancellationToken cancellationToken = default);
}