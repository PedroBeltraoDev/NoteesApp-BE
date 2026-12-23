using System.Net;
using System.Net.Http.Headers;

namespace NotesApp.Blazor.Services;

/// <summary>Coloca o access token em cada chamada e, num 401, renova o token e repete a chamada uma única vez.</summary>
public sealed class AuthHeaderHandler(SessionStore session, TokenRefresher refresher) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = session.Current?.AccessToken;
        if (token is null)
            return await base.SendAsync(request, cancellationToken);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        var renewed = await refresher.RefreshAsync(token, cancellationToken);
        if (renewed is null)
            return response;

        response.Dispose();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", renewed);
        response = await base.SendAsync(request, cancellationToken);

        // Token recém-emitido e ainda assim recusado: não adianta insistir
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            await session.ClearAsync(TokenRefresher.ExpiredMessage);

        return response;
    }
}
