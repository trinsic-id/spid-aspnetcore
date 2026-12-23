using System.Net.Http.Json;
using SPID.AspNetCore.Authentication.Models;
using Xunit;

namespace SPID.AspNetCore.Authentication.Tests;

public class SpidOptionsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LookupsCombineConfiguredProvidersWithOnlyTheCurrentRegistry(bool cache)
    {
        var options = new SpidOptions
        {
            CacheIdpMetadata = cache,
            IsLocalValidatorEnabled = true,
            IsStagingValidatorEnabled = true
        };
        options.AddIdentityProviders(new[] { new IdentityProvider { Name = "configured" } });
        using var registry = new Registry();
        using var client = new HttpClient(registry);
        var factory = new ClientFactory(client);

        var first = await options.GetIdentityProviders(factory);
        var second = await options.GetIdentityProviders(factory);
        Assert.Equal(cache ? 1 : 2, registry.Requests);

        registry.Code = "replacement";
        // Force expiration even if the clock has not advanced since the first lookup.
        options.IdpMetadataCacheDurationInMinutes = -1;
        var refreshed = await options.GetIdentityProviders(factory);

        Assert.Equal(new[] { "configured", "original" }, first.Select(p => p.Name));
        Assert.Equal(new[] { "configured", "original" }, second.Select(p => p.Name));
        Assert.Equal(new[] { "configured", "replacement" }, refreshed.Select(p => p.Name));
    }

    private sealed class ClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class Registry : HttpMessageHandler
    {
        public string Code { get; set; } = "original";
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var provider = new IdPRegistryName
            {
                entity_id = $"https://{Code}.example",
                code = Code,
                single_sign_on_service = new(),
                single_logout_service = new()
            };
            return Task.FromResult(new HttpResponseMessage { Content = JsonContent.Create(new[] { provider }) });
        }
    }
}
