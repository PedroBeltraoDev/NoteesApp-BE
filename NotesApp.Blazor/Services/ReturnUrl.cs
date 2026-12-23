namespace NotesApp.Blazor.Services;

public static class ReturnUrl
{
    /// <summary>
    /// Só aceita caminhos do próprio app. Sem isso, um link /login?returnUrl=https://site-falso levaria
    /// o usuário para fora logo depois de digitar a senha (open redirect).
    /// </summary>
    public static string Sanitize(string? returnUrl, string baseUri)
    {
        var root = new Uri(baseUri);

        return !string.IsNullOrWhiteSpace(returnUrl)
               && Uri.TryCreate(root, returnUrl, out var target)
               && root.IsBaseOf(target)
            ? target.AbsoluteUri
            : root.AbsoluteUri;
    }
}
