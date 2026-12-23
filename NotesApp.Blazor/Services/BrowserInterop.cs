using System.Runtime.ExceptionServices;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NotesApp.Blazor.Models;

namespace NotesApp.Blazor.Services;

public interface IDialogInterop
{
    /// <summary>Abre um &lt;dialog&gt; como modal (foco preso e Esc por conta do navegador).</summary>
    Task ShowAsync(ElementReference dialog);

    /// <summary>Devolve o foco a quem abriu o modal. Chamado quando ele sai da tela.</summary>
    Task RestoreFocusAsync();
}

/// <summary>Todo o JavaScript do app passa por aqui (wwwroot/js/interop.js).</summary>
public sealed class BrowserInterop(IJSRuntime js) : ISessionStorage, IDialogInterop
{
    private Task<IJSObjectReference>? _module;

    private Task<IJSObjectReference> Module => _module ??= js.InvokeAsync<IJSObjectReference>("import", "./js/interop.js").AsTask();

    public async Task<Session?> ReadAsync()
    {
        var json = await (await Module).InvokeAsync<string?>("readSession");
        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            var session = JsonSerializer.Deserialize<Session>(json, JsonSerializerOptions.Web);
            return session is { AccessToken: not null, RefreshToken: not null, User: not null } ? session : null;
        }
        catch (JsonException)
        {
            return null; // conteúdo adulterado ou de uma versão antiga: trata como deslogado
        }
    }

    public async Task WriteAsync(Session? session)
    {
        var json = session is null ? null : JsonSerializer.Serialize(session, JsonSerializerOptions.Web);
        await (await Module).InvokeVoidAsync("writeSession", json);
    }

    public async Task RunExclusiveAsync(Func<Task> work)
    {
        // Uma exceção que atravessa o JavaScript perde o tipo: guardamos e relançamos do lado de cá
        ExceptionDispatchInfo? failure = null;
        using var callback = DotNetObjectReference.Create(new JsCallback(async () =>
        {
            try { await work(); }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
        }));

        await (await Module).InvokeVoidAsync("runExclusive", callback);
        failure?.Throw();
    }

    // A referência fica viva de propósito: o app escuta as outras abas enquanto estiver aberto
    public async Task WatchAsync(Func<Task> onChanged)
        => await (await Module).InvokeVoidAsync("watchSession", DotNetObjectReference.Create(new JsCallback(onChanged)));

    public async Task ShowAsync(ElementReference dialog) => await (await Module).InvokeVoidAsync("showDialog", dialog);

    public async Task RestoreFocusAsync() => await (await Module).InvokeVoidAsync("restoreFocus");

    public sealed class JsCallback(Func<Task> action)
    {
        [JSInvokable]
        public Task InvokeAsync() => action();
    }
}
