using System.Net;

namespace NotesApp.Blazor.Services;

/// <summary>Falha de uma chamada à API, com mensagem pronta para mostrar ao usuário.</summary>
/// <param name="status">null = a requisição nem chegou ao servidor (rede, CORS).</param>
public sealed class ApiException(HttpStatusCode? status, string message, string? code = null) : Exception(message)
{
    public HttpStatusCode? Status { get; } = status;

    /// <summary>Código que a API manda em errors.code quando o cliente precisa distinguir o motivo.</summary>
    public string? Code { get; } = code;
}
