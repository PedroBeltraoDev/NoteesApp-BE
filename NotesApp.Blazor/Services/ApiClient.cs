using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NotesApp.Blazor.Models;

namespace NotesApp.Blazor.Services;

/// <summary>Envia a requisição e abre o envelope { success, message, data }. Toda falha vira <see cref="ApiException"/>.</summary>
public sealed class ApiClient(HttpClient http)
{
    private const string NetworkMessage = "Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.";
    private const string ServerMessage = "Erro no servidor. Tente novamente em instantes.";

    public async Task<ApiResponse<T>> SendAsync<T>(
        HttpMethod method, string path, object? body = null, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType());

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            return await ReadAsync<T>(response, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw new ApiException(null, NetworkMessage);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Ninguém cancelou: foi o tempo limite do HttpClient
            throw new ApiException(null, NetworkMessage);
        }
    }

    /// <summary>Para as rotas que sempre devolvem dados: resposta sem <c>data</c> é erro, não um null que estoura depois.</summary>
    public async Task<T> SendForDataAsync<T>(
        HttpMethod method, string path, object? body = null, CancellationToken cancellationToken = default) where T : class
        => (await SendAsync<T>(method, path, body, cancellationToken)).Data
           ?? throw new ApiException(HttpStatusCode.OK, ServerMessage);

    private static async Task<ApiResponse<T>> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        ApiResponse<T>? envelope = null;
        try
        {
            envelope = await response.Content.ReadFromJsonAsync<ApiResponse<T>>(cancellationToken);
        }
        catch (JsonException)
        {
            // Corpo vazio ou que não é JSON (ex.: página de erro do proxy)
        }

        if (response.IsSuccessStatusCode && envelope is { Success: true })
            return envelope;

        var message = !string.IsNullOrWhiteSpace(envelope?.Message) ? envelope.Message
            : response.IsSuccessStatusCode || (int)response.StatusCode >= 500 ? ServerMessage
            : $"Não foi possível concluir a operação (erro {(int)response.StatusCode}).";

        var code = envelope?.Errors?.GetValueOrDefault("code")?.FirstOrDefault();
        throw new ApiException(response.StatusCode, message, code);
    }
}
