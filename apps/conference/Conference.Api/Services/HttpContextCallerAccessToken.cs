using System.Net.Http.Headers;
using Conference.Application.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Conference.Api.Services;

/// <summary>Reads the access token from the current request's <c>Authorization</c> header.</summary>
/// <param name="httpContextAccessor">Gives access to the current request, if any.</param>
public sealed class HttpContextCallerAccessToken(IHttpContextAccessor httpContextAccessor) : ICallerAccessToken
{
    /// <inheritdoc />
    public string? Value =>
        AuthenticationHeaderValue.TryParse(httpContextAccessor.HttpContext?.Request.Headers.Authorization, out AuthenticationHeaderValue? header)
        && string.Equals(header.Scheme, JwtBearerDefaults.AuthenticationScheme, StringComparison.OrdinalIgnoreCase)
            ? header.Parameter
            : null;
}
