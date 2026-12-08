using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Domain.Markets;

namespace Metaspesa.Application.Abstractions.Markets;

public interface IProductRepository {
  Task<Product?> GetByIdAsync(
    ProductId productId, CancellationToken cancellationToken);
  Task<IReadOnlyDictionary<ProductIdentity, Product>> GetBatchAsync(
    IReadOnlyCollection<ProductIdentity> identities,
    CancellationToken cancellationToken);
  Task<IReadOnlyDictionary<ProductIdentity, Product>> GetBatchWithHistoryAsync(
    IReadOnlyCollection<ProductIdentity> identities,
    DateOnly observedOn,
    CancellationToken cancellationToken);
  Task SaveBatchAsync(
    IReadOnlyCollection<Product> products, CancellationToken cancellationToken);
  Task<PagedResult<CatalogProduct>> GetProductsAsync(
    GetMarketProductsFilter filter, CancellationToken cancellationToken);
  Task<bool> CheckFormatsExistAsync(
    IEnumerable<Guid> formatIds, CancellationToken cancellationToken);
}