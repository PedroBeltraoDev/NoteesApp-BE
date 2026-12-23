using System.Net;
using NotesApp.Blazor.Models;

namespace NotesApp.Blazor.Services;

/// <summary>
/// Renova o access token. O refresh token é de uso único e a API trata a reapresentação como roubo, derrubando
/// todas as sessões do usuário. Por isso a renovação acontece uma vez só, mesmo com várias chamadas falhando
/// juntas (semáforo) e com várias abas abertas (lock do navegador).
/// </summary>
public sealed class TokenRefresher(ApiClient publicApi, SessionStore session, ISessionStorage storage)
{
    public const string ExpiredMessage = "Sua sessão expirou. Entre novamente.";

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <returns>Um token diferente de <paramref name="staleToken"/>, ou null se a sessão acabou.</returns>
    /// <exception cref="ApiException">Falha passageira (rede, 429, 5xx): a sessão continua valendo.</exception>
    public async Task<string?> RefreshAsync(string staleToken, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Quem esperou na fila encontra o token já renovado
            if (session.Current is { } current && current.AccessToken != staleToken)
                return current.AccessToken;

            string? renewed = null;
            await storage.RunExclusiveAsync(async () => renewed = await RenewAsync(staleToken));
            return renewed;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string?> RenewAsync(string staleToken)
    {
        // Já com o lock: outra aba pode ter renovado enquanto esperávamos
        await session.ReloadAsync();

        if (session.Current is not { } current)
            return null;

        if (current.AccessToken != staleToken)
            return current.AccessToken;

        try
        {
            // Sem CancellationToken: se a página desistisse no meio, o servidor já teria trocado o token
            // e nós perderíamos o novo. O próximo uso do antigo derrubaria a sessão.
            var renewed = await publicApi.SendForDataAsync<Session>(
                HttpMethod.Post, "api/auth/refresh", new { current.RefreshToken });
            await session.SetAsync(renewed);
            return renewed.AccessToken;
        }
        catch (ApiException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
        {
            await session.ClearAsync(ex.Code == "demo_expired" ? ex.Message : ExpiredMessage);
            return null;
        }
    }
}
