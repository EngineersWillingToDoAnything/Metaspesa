namespace Metaspesa.Domain.Shopping;

public sealed record CreateShoppingListParams(Guid OwnerId, string Name, string Icon, string Color);

public sealed record UpdateShoppingListParams(string? Name, string? Icon, string? Color);