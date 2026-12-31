using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Users;

namespace Metaspesa.Application.Identity;

public static class GetShopperProfile {
  public sealed record Query(Guid ShopperId);

  public sealed class Handler(
    IUserRepository repository
  ) : IQueryHandler<Query, ShopperProfile?> {
    public async Task<ShopperProfile?> Handle(
      Query query, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(query);
      return await repository.GetProfileAsync(
        query.ShopperId, cancellationToken);
    }
  }
}