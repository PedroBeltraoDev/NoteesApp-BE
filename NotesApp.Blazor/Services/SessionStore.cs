using NotesApp.Blazor.Models;

namespace NotesApp.Blazor.Services;

/// <summary>Onde a sessão fica guardada entre recargas da página.</summary>
public interface ISessionStorage
{
    Task<Session?> ReadAsync();
    Task WriteAsync(Session? session);

    /// <summary>Executa <paramref name="work"/> com exclusividade entre todas as abas do navegador.</summary>
    Task RunExclusiveAsync(Func<Task> work);

    /// <summary>Avisa quando outra aba altera a sessão salva.</summary>
    Task WatchAsync(Func<Task> onChanged);
}

/// <summary>Sessão atual em memória, espelhada no storage. Fonte única para o token e para o estado de login.</summary>
public sealed class SessionStore(ISessionStorage storage, TimeProvider time)
{
    public event Action? Changed;

    public Session? Current { get; private set; }

    /// <summary>Por que a sessão acabou sem o usuário pedir. A tela de login mostra uma vez.</summary>
    public string? Notice { get; private set; }

    // Logado = o refresh token ainda vale. O access token vence em minutos e é renovado sozinho.
    public bool IsAuthenticated => Current is not null && Current.RefreshTokenExpiresAt > time.GetUtcNow().UtcDateTime;

    public async Task InitializeAsync()
    {
        Current = await storage.ReadAsync();
        await storage.WatchAsync(ReloadAsync);
    }

    /// <summary>Relê o storage: outra aba pode ter renovado os tokens ou saído.</summary>
    public async Task ReloadAsync()
    {
        var stored = await storage.ReadAsync();
        if (stored == Current)
            return;

        Current = stored;
        Changed?.Invoke();
    }

    public async Task SetAsync(Session session)
    {
        Current = session;
        Notice = null;
        await storage.WriteAsync(session);
        Changed?.Invoke();
    }

    public async Task ClearAsync(string? notice = null)
    {
        Current = null;
        Notice = notice;
        await storage.WriteAsync(null);
        Changed?.Invoke();
    }
}
