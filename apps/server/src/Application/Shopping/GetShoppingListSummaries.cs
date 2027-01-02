using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;

namespace Metaspesa.Application.Shopping;

public static class GetShoppingListSummaries {
  public record Query(Guid UserUid);
  public record Response(
    string Name,
    Guid Id,
    string Icon,
    string Color,
    int ItemCount,
    IReadOnlyCollection<string> CoOwnerLabels
  );

  public class Handler(
    IShoppingListRepository repository
  ) : IQueryHandler<Query, IReadOnlyCollection<Response>> {
    public async Task<IReadOnlyCollection<Response>> Handle(
      Query query, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(query);

      return await repository.GetByOwnerAsync(
        query.UserUid, cancellationToken);
    }
  }
}