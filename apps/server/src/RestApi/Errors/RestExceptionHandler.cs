using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Database.Exceptions;
using Metaspesa.Domain.Identity.Errors;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel.Errors;
using Metaspesa.Domain.Shopping.Errors;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Metaspesa.RestApi.Errors;

internal sealed partial class RestExceptionHandler(
  IProblemDetailsService problemDetailsService,
  ILogger<RestExceptionHandler> logger
) : IExceptionHandler {
  public async ValueTask<bool> TryHandleAsync(
    HttpContext httpContext,
    Exception exception,
    CancellationToken cancellationToken
  ) {
    (int status, string code, string title, string problemType) = exception switch {
      EarlierUnresolvedObservationsException earlier => (
        StatusCodes.Status409Conflict, earlier.Code, earlier.Message, "earlier-unresolved-observations"),
      MarketAlreadyExistsException market => (
        StatusCodes.Status409Conflict, market.Code, market.Message, "market-already-exists"),
      BrandAlreadyExistsException brand => (
        StatusCodes.Status409Conflict, brand.Code, brand.Message, "brand-already-exists"),
      UsernameAlreadyExistsException identity => (
        StatusCodes.Status409Conflict,
        identity.Code,
        "Username already exists",
        "username-already-exists"),
      InvalidCredentialsException identity => (
        StatusCodes.Status401Unauthorized,
        identity.Code,
        "Invalid credentials",
        "invalid-credentials"),
      UserDoesNotExistException identity => (
        StatusCodes.Status401Unauthorized, identity.Code, "Invalid user", "invalid-user"),
      UnauthorizedAccessException => (
        StatusCodes.Status401Unauthorized,
        "Auth.InvalidUser", "Invalid user", "invalid-user"),
      ShoppingListNotFoundException => (
        StatusCodes.Status404NotFound, "ShoppingList.NotFound",
        "Shopping list not found", "shopping-list-not-found"),
      ShoppingItemNotFoundException shopping => (
        StatusCodes.Status404NotFound, shopping.Code,
        "Shopping item not found", "shopping-item-not-found"),
      ShoppingListInvitationSenderNotOwnerException => (
        StatusCodes.Status404NotFound, "ShoppingList.NotFound",
        "Shopping list not found", "shopping-list-not-found"),
      ShoppingListInvitationNotFoundException or InvalidShoppingListInvitationRecipientException => (
        StatusCodes.Status404NotFound, ShoppingListInvitationNotFoundException.ErrorCode,
        ShoppingListInvitationNotFoundException.ErrorMessage, "shopping-invitation-not-found"),
      ShoppingListInvitationRecipientNotFoundException invitation => (
        StatusCodes.Status404NotFound, invitation.Code, invitation.Message, "shopping-invitation-recipient-not-found"),
      ShoppingDomainException invitation when invitation is
        ShoppingListInvitationExpiredException or
        ShoppingListInvitationAlreadyResolvedException or
        ShoppingListInvitationRecipientAlreadyOwnsListException => (
        StatusCodes.Status409Conflict, invitation.Code, invitation.Message, "shopping-invitation"),
      ShoppingProductFormatNotFoundException shopping => (
        StatusCodes.Status404NotFound, shopping.Code,
        "Product format not found", "product-format-not-found"),
      ShoppingListAlreadyExistsException shopping => (
        StatusCodes.Status409Conflict, shopping.Code,
        "Shopping list already exists", "shopping-list-already-exists"),
      DuplicateShoppingItemException shopping => (
        StatusCodes.Status409Conflict, shopping.Code,
        "Shopping item already exists", "shopping-item-already-exists"),
      EmptyCheckoutException shopping => (
        StatusCodes.Status409Conflict, shopping.Code,
        shopping.Message, "no-checked-items"),
      PurchasePriceSnapshotNotFoundException purchase => (
        StatusCodes.Status409Conflict, purchase.Code,
        "Price snapshot not found", "price-snapshot-not-found"),
      ShoppingDomainException shopping => (
        StatusCodes.Status400BadRequest, shopping.Code,
        shopping.Message, "shopping-validation"),
      IdentityDomainException identity => (
        StatusCodes.Status400BadRequest,
        identity.Code,
        identity.Message,
        "identity-validation"),
      DatabaseException => (
        StatusCodes.Status500InternalServerError,
        "Server.DatabaseError",
        "Database error",
        "database-error"),
      UnknownMarketException market => (
        StatusCodes.Status409Conflict, market.Code, market.Message, "unknown-market"),
      UnknownProductBrandException brand => (
        StatusCodes.Status422UnprocessableEntity, brand.Code, brand.Message, "unknown-brand"),
      MarketDomainException market => (
        StatusCodes.Status400BadRequest, market.Code, market.Message, "market-validation"),
      DomainException domain => (
        StatusCodes.Status400BadRequest, "Ingestion.InvalidProduct",
        domain.Message, "ingestion-validation"),
      BadHttpRequestException request => (
        request.StatusCode, "Request.Invalid", request.Message, "invalid-request"),
      _ => (
        StatusCodes.Status500InternalServerError,
        "Server.InternalError",
        "Internal server error",
        "internal-error"),
    };

    if (status >= StatusCodes.Status500InternalServerError) {
      LogRequestFailure(logger, exception);
    }

    httpContext.Response.StatusCode = status;
    var problem = new ProblemDetails {
      Type = $"https://metaspesa.app/problems/{problemType}",
      Title = title,
      Status = status,
      Extensions = {
        ["code"] = code,
        ["traceId"] = httpContext.TraceIdentifier,
      },
    };
    if (exception is EarlierUnresolvedObservationsException replay) {
      problem.Extensions["requestedDate"] = replay.RequestedDate;
      problem.Extensions["earliestUnresolvedDate"] = replay.EarliestUnresolvedDate;
    } else if (exception is UnknownProductBrandException unknownBrand) {
      problem.Extensions["marketName"] = unknownBrand.MarketName.Value;
      problem.Extensions["productName"] = unknownBrand.ProductName.Value;
      problem.Extensions["brandName"] = unknownBrand.BrandName.Value;
    } else if (exception is UnknownMarketException unknownMarket) {
      problem.Extensions["marketName"] = unknownMarket.MarketName.Value;
    }
    await problemDetailsService.WriteAsync(new ProblemDetailsContext {
      HttpContext = httpContext,
      Exception = exception,
      ProblemDetails = problem,
    });
    return true;
  }

  [LoggerMessage(LogLevel.Error, "REST request failed")]
  private static partial void LogRequestFailure(
    ILogger logger, Exception exception);
}