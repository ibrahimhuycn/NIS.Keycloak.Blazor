using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;

namespace NIS.Keycloak.Blazor.Services;

/// <summary>
/// A delegating handler that attaches the Keycloak access token as a Bearer authorization header
/// on outgoing HTTP requests.
/// </summary>
public class ApiAccessTokenHandler : DelegatingHandler
{
    private readonly AccessTokenAccessor _tokenAccessor;
    private readonly ILogger<ApiAccessTokenHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApiAccessTokenHandler"/> class.
    /// </summary>
    /// <param name="tokenAccessor">The scoped accessor that holds the current access token.</param>
    /// <param name="loggerFactory">The logger factory used to create a typed logger.</param>
    public ApiAccessTokenHandler(AccessTokenAccessor tokenAccessor, ILoggerFactory loggerFactory)
    {
        _tokenAccessor = tokenAccessor;
        _logger = loggerFactory.CreateLogger<ApiAccessTokenHandler>();
    }

    /// <summary>
    /// Sends an HTTP request with the access token attached as a Bearer header, if available.
    /// </summary>
    /// <param name="request">The HTTP request message.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The HTTP response message.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(_tokenAccessor.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _tokenAccessor.AccessToken);
            _logger.LogDebug("Attached Bearer token to request: {RequestUri}", request.RequestUri);
        }
        else
        {
            _logger.LogWarning("No access token available for request: {RequestUri}", request.RequestUri);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
