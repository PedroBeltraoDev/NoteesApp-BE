using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace NotesApp.Blazor.Services;

/// <summary>
/// Traduz a sessão para o sistema de autorização do Blazor ([Authorize], AuthorizeView).
/// Isso só decide o que a tela mostra: quem protege os dados é a API, que valida o JWT em toda chamada.
/// </summary>
public sealed class SessionAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private readonly SessionStore _session;

    public SessionAuthenticationStateProvider(SessionStore session)
    {
        _session = session;
        _session.Changed += OnSessionChanged;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(BuildState());

    private AuthenticationState BuildState()
    {
        if (!_session.IsAuthenticated)
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        var user = _session.Current!.User;
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Email)],
            authenticationType: "jwt");

        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    private void OnSessionChanged() => NotifyAuthenticationStateChanged(Task.FromResult(BuildState()));

    public void Dispose() => _session.Changed -= OnSessionChanged;
}
