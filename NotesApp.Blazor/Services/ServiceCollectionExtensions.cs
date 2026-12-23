using Microsoft.AspNetCore.Components.Authorization;

namespace NotesApp.Blazor.Services;

public static class ServiceCollectionExtensions
{
    private const string PublicClient = "public";
    private const string AuthenticatedClient = "authenticated";

    // Tudo singleton: no WebAssembly cada aba é um processo de um usuário só. Além disso, o IHttpClientFactory cria
    // os handlers num escopo de DI próprio; com Scoped, o AuthHeaderHandler receberia OUTRA SessionStore, vazia.
    public static IServiceCollection AddNotesApp(this IServiceCollection services, Uri apiBaseUrl)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<BrowserInterop>();
        services.AddSingleton<ISessionStorage>(sp => sp.GetRequiredService<BrowserInterop>());
        services.AddSingleton<IDialogInterop>(sp => sp.GetRequiredService<BrowserInterop>());
        services.AddSingleton<SessionStore>();

        services.AddTransient<AuthHeaderHandler>();
        services.AddHttpClient(PublicClient, client => client.BaseAddress = apiBaseUrl);
        services.AddHttpClient(AuthenticatedClient, client => client.BaseAddress = apiBaseUrl)
            .AddHttpMessageHandler<AuthHeaderHandler>();

        services.AddSingleton(sp => new TokenRefresher(
            CreateApi(sp, PublicClient), sp.GetRequiredService<SessionStore>(), sp.GetRequiredService<ISessionStorage>()));
        services.AddSingleton<IAuthService>(sp => new AuthService(
            CreateApi(sp, PublicClient), sp.GetRequiredService<SessionStore>()));
        services.AddSingleton<INotesApi>(sp => new NotesApi(CreateApi(sp, AuthenticatedClient)));

        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();
        services.AddSingleton<AuthenticationStateProvider, SessionAuthenticationStateProvider>();

        return services;
    }

    private static ApiClient CreateApi(IServiceProvider services, string clientName)
        => new(services.GetRequiredService<IHttpClientFactory>().CreateClient(clientName));
}
