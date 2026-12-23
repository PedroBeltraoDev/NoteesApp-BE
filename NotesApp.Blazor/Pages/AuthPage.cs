using Microsoft.AspNetCore.Components;
using NotesApp.Blazor.Services;

namespace NotesApp.Blazor.Pages;

/// <summary>O que login e cadastro têm em comum: envio, erro e para onde ir depois.</summary>
public abstract class AuthPage : ComponentBase
{
    [Inject] protected IAuthService Auth { get; set; } = default!;
    [Inject] protected SessionStore Session { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;

    [SupplyParameterFromQuery] public string? ReturnUrl { get; set; }

    protected bool Busy { get; private set; }
    protected string? Error { get; private set; }

    /// <summary>Mantém o destino ao alternar entre login e cadastro.</summary>
    protected string WithReturnUrl(string path)
        => string.IsNullOrEmpty(ReturnUrl) ? path : $"{path}?returnUrl={Uri.EscapeDataString(ReturnUrl)}";

    protected override void OnInitialized()
    {
        if (Session.IsAuthenticated)
            GoToApp();
    }

    protected async Task SubmitAsync(Func<Task> authenticate)
    {
        if (Busy)
            return;

        Busy = true;
        Error = null;
        try
        {
            await authenticate();
            GoToApp();
        }
        catch (ApiException ex)
        {
            Error = ex.Message;
        }
        finally
        {
            Busy = false;
        }
    }

    private void GoToApp() => Navigation.NavigateTo(Services.ReturnUrl.Sanitize(ReturnUrl, Navigation.BaseUri), replace: true);
}
