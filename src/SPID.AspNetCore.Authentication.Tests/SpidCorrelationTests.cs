using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SPID.AspNetCore.Authentication.Exceptions;
using SPID.AspNetCore.Authentication.Models;
using Xunit;

namespace SPID.AspNetCore.Authentication.Tests;

public class SpidCorrelationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    [InlineData("N")]
    public async Task OnlyAMatchingCookieCanValidateAndOnlyOnce(string? cookie)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthentication().AddSpid(options =>
        {
            options.SignInScheme = "test-signin";
            options.CorrelationCookie.Name = "test-correlation.";
        });
        await using var provider = services.BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = provider };
        if (cookie != null)
        {
            context.Request.Headers.Cookie = $"test-correlation.challenge={cookie}";
        }
        var handler = Assert.IsType<SpidHandler>(await provider
            .GetRequiredService<IAuthenticationHandlerProvider>()
            .GetHandlerAsync(context, SpidDefaults.AuthenticationScheme));
        var properties = new AuthenticationProperties();
        properties.Items[".xsrf"] = "challenge";

        if (cookie == "N")
        {
            Assert.Null(handler.ValidateCorrelation(properties));
            Assert.False(properties.Items.ContainsKey(".xsrf"));
        }

        // The valid case now has the same state as a repeated POST after a successful sign-in.
        var result = handler.ValidateCorrelation(properties);
        Assert.NotNull(result);
        Assert.False(result.Succeeded);
        Assert.Equal(SpidErrorCode.CorrelationFailed, Assert.IsType<SpidException>(result.Failure).ErrorCode);
    }
}
