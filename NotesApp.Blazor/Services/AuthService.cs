using NotesApp.Blazor.Models;

namespace NotesApp.Blazor.Services;

public interface IAuthService
{
    Task LoginAsync(string email, string password);
    Task RegisterAsync(string email, string password);
    Task StartDemoAsync();
    Task LogoutAsync();
    Task RequestPasswordResetAsync(string email);
    Task ResetPasswordAsync(string token, string newPassword);
}

/// <summary>Usa o cliente público (sem token): aqui um 401 é "senha errada", não "token vencido".</summary>
public sealed class AuthService(ApiClient publicApi, SessionStore session) : IAuthService
{
    public Task LoginAsync(string email, string password) => StartAsync("api/auth/login", new { email, password });

    public Task RegisterAsync(string email, string password) => StartAsync("api/auth/register", new { email, password });

    public Task StartDemoAsync() => StartAsync("api/auth/demo", null);

    public async Task LogoutAsync()
    {
        var refreshToken = session.Current?.RefreshToken;

        // Primeiro sai localmente: servidor fora do ar não pode impedir o usuário de sair
        await session.ClearAsync();

        if (refreshToken is null)
            return;

        try
        {
            await publicApi.SendAsync<object>(HttpMethod.Post, "api/auth/logout", new { refreshToken });
        }
        catch (ApiException)
        {
            // Melhor esforço: sem a revogação, o refresh token vence sozinho
        }
    }

    public Task RequestPasswordResetAsync(string email)
        => publicApi.SendAsync<object>(HttpMethod.Post, "api/auth/forgot-password", new { email });

    public async Task ResetPasswordAsync(string token, string newPassword)
    {
        await publicApi.SendAsync<object>(HttpMethod.Post, "api/auth/reset-password", new { token, password = newPassword });

        // A API encerrou todas as sessões da conta: a deste navegador também não vale mais
        await session.ClearAsync("Senha alterada. Entre com a senha nova.");
    }

    private async Task StartAsync(string path, object? body)
        => await session.SetAsync(await publicApi.SendForDataAsync<Session>(HttpMethod.Post, path, body));
}
