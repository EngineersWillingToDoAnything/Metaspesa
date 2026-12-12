using System.Text;
using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Users;
using Metaspesa.Infrastructure.Events;
using Metaspesa.Infrastructure.Scraping;
using Metaspesa.Infrastructure.Scraping.Generated;
using Metaspesa.Infrastructure.Scraping.Processing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;
using Polly;

namespace Metaspesa.Infrastructure;

public static class InfrastructureDependencyInjection {
  public static IServiceCollection AddInfrastructure(
    this IServiceCollection services
  ) {
    services.AddOpenTelemetry()
      .WithTracing(tracing => tracing.AddSource(SecretsLoaderWorker.ActivitySourceName));

    services.AddSingleton(TimeProvider.System);
    services.AddSingleton<ISecretVault, LocalSecretVault>();
    services.AddHostedService<SecretsLoaderWorker>();

    services.AddSingleton<ITokenProvider, JwtTokenProvider>();
    services.AddSingleton<IHasher, Pbkdf2Hasher>();

    return services.AddScraperClient()
      .AddMarketScraping()
      .AddTokenAuthentication()
      .AddEventHandling();
  }

  private static IServiceCollection AddScraperClient(this IServiceCollection services) {
    services.AddOptionsWithValidateOnStart<ScraperApiOptions>()
      .BindConfiguration("ScraperApi")
      .Validate(options => options.BaseAddress.IsAbsoluteUri &&
        options.BaseAddress.Scheme is "http" or "https",
        "ScraperApi:BaseAddress must be an absolute HTTP or HTTPS URI")
      .Validate(options => !string.IsNullOrWhiteSpace(options.TokenSecretName),
        "ScraperApi:TokenSecretName must be provided")
      .Validate(options => options.TimeoutSeconds is > 0 and <= 43200,
        "ScraperApi:TimeoutSeconds must be between 1 and 43200 seconds")
      .Validate(options => options.MaxAttempts > 0,
        "ScraperApi:MaxAttempts must be greater than zero")
      .Validate(options => options.TotalTimeoutSeconds <= TimeSpan.FromDays(1).TotalSeconds,
        "ScraperApi:TimeoutSeconds and MaxAttempts must fit within a 24-hour total timeout");

    services.AddTransient<ScraperAuthenticationHandler>();
    IHttpClientBuilder scraperClient = services.AddHttpClient("ScraperApi")
      .AddTypedClient(client => new HttpClientRequestAdapter(
          new AnonymousAuthenticationProvider(),
          parseNodeFactory: new ScraperJsonParseNodeFactory(),
          httpClient: client
        ) {
        BaseUrl = client.BaseAddress!.AbsoluteUri.TrimEnd('/'),
      });

    scraperClient.AddStandardResilienceHandler()
      .Configure((resilience, provider) => {
        ScraperApiOptions options = provider.GetRequiredService<IOptions<ScraperApiOptions>>().Value;
        var timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        resilience.AttemptTimeout.Timeout = timeout;
        resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(options.TotalTimeoutSeconds);
        resilience.Retry.MaxDelay = TimeSpan.FromSeconds(ScraperApiOptions.MaximumRetryDelaySeconds);
        if (options.MaxAttempts == 1) {
          resilience.Retry.ShouldHandle = static _ => PredicateResult.False();
        } else {
          resilience.Retry.MaxRetryAttempts = options.MaxAttempts - 1;
        }
        if (resilience.CircuitBreaker.SamplingDuration < timeout * 2) {
          resilience.CircuitBreaker.SamplingDuration = timeout * 2;
        }
      });

    scraperClient.AddHttpMessageHandler<ScraperAuthenticationHandler>()
      .ConfigureHttpClient((provider, client) => {
        ScraperApiOptions options = provider.GetRequiredService<IOptions<ScraperApiOptions>>().Value;
        client.BaseAddress = options.BaseAddress;
        client.Timeout = TimeSpan.FromSeconds(options.TotalTimeoutSeconds);
      });

    services.AddScoped(provider => new ScraperApiClient(
      provider.GetRequiredService<HttpClientRequestAdapter>()));
    services.AddScoped<IMarketScraper, HttpMarketScraper>();
    return services;
  }

  private static IServiceCollection AddMarketScraping(
    this IServiceCollection services
  ) {
    services.AddOptionsWithValidateOnStart<ProductProcessingOptions>()
      .BindConfiguration("ProductProcessing")
      .Validate(settings => settings.KnownBrands.All(
        brand => !string.IsNullOrWhiteSpace(brand)),
        "ProductProcessing:KnownBrands must not contain empty names")
      .Validate(settings => settings.BrandAliases.All(pair =>
        !string.IsNullOrWhiteSpace(pair.Key) && pair.Value is not null &&
        pair.Value.All(alias => !string.IsNullOrWhiteSpace(alias))),
        "ProductProcessing:BrandAliases must contain nonempty names");

    services.AddScoped<QuantityTextParser>();
    services.AddScoped<ProductNameCleaner>();
    services.AddScoped<BrandExtractor>();
    services.AddScoped<UnitOfMeasureNormalizer>();
    services.AddScoped<IRawProductObservationProcessor,
      RawProductObservationProcessor>();

    services.AddOptionsWithValidateOnStart<MarketScrapingOptions>()
      .BindConfiguration("MarketScraping")
      .PostConfigure<IConfiguration>((settings, configuration) => {
        if (configuration["MarketScraping:Markets"] is string markets) {
          settings.Markets = markets.Split(',', StringSplitOptions.TrimEntries);
        }
      })
      .Validate(settings => !settings.Enabled ||
        settings.Markets.Length > 0 && settings.Markets.All(
          market => !string.IsNullOrWhiteSpace(market)),
        "MarketScraping:Markets must contain market names when enabled")
      .Validate(settings => !settings.Enabled ||
        !string.IsNullOrWhiteSpace(settings.PostalCode),
        "MarketScraping:PostalCode must be provided when enabled")
      .Validate(settings => settings.Interval > TimeSpan.Zero &&
        settings.Interval.TotalMilliseconds <= uint.MaxValue - 1,
        "MarketScraping:Interval must be positive and below timer limits");

    return services.AddHostedService<MarketScrapingWorker>();
  }

  private static IServiceCollection AddEventHandling(
    this IServiceCollection services
  ) {
    services.AddSingleton<InMemoryDomainEventPublisher>();
    services.AddSingleton<IDomainEventPublisher>(provider =>
      provider.GetRequiredService<InMemoryDomainEventPublisher>());

    services.AddScoped<IDomainEventHandler, ShoppingListCheckedOutHandler>();

    return services.AddHostedService<DomainEventDispatcher>();
  }

  public static IServiceCollection AddTokenAuthentication(
    this IServiceCollection services
  ) {
    services.AddOptionsWithValidateOnStart<JwtOptions>()
      .BindConfiguration("Jwt")
      .Validate(o => !string.IsNullOrWhiteSpace(o.KeySecretName), "Jwt:KeySecretName must be provided")
      .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer), "Jwt:Issuer must be provided")
      .Validate(o => !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Audience must be provided")
      .Validate(o => o.ExpirationMinutes > 0, "Jwt:ExpirationMinutes must be greater than 0");
    services.AddOptionsWithValidateOnStart<SessionCookieOptions>()
      .BindConfiguration("BrowserSession")
      .Validate(
        options => !string.IsNullOrWhiteSpace(options.CookieName),
        "BrowserSession:CookieName must be provided");

    services
      .AddAuthorization()
      .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
      .AddJwtBearer();

    services
      .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
      .Configure<IOptions<JwtOptions>, IOptions<SessionCookieOptions>>(
        (bearerOptions, jwtOptions, sessionOptions) => {
          bearerOptions.TokenValidationParameters = new TokenValidationParameters {
            ValidIssuer = jwtOptions.Value.Issuer,
            ValidAudience = jwtOptions.Value.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
              Encoding.UTF8.GetBytes(jwtOptions.Value.Key!)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
          };
          bearerOptions.Events = new JwtBearerEvents {
            OnMessageReceived = context => {
              if (string.IsNullOrEmpty(context.Token) &&
                context.Request.Cookies.TryGetValue(
                  sessionOptions.Value.CookieName, out string? token)) {
                context.Token = token;
              }
              return Task.CompletedTask;
            },
          };
        });

    return services;
  }
}