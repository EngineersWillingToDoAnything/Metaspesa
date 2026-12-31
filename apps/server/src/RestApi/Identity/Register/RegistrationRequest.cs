using System.ComponentModel.DataAnnotations;

namespace Metaspesa.RestApi.Identity.Register;

/// <summary>Shopper credentials and the name shown in the app.</summary>
/// <param name="Username">Unique sign-in username.</param>
/// <param name="Password">Plaintext password for this request.</param>
/// <param name="DisplayName">Required name shown in the app.</param>
internal sealed record RegistrationRequest(
  string Username, string Password, [property: MaxLength(255)] string DisplayName);