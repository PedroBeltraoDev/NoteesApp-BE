using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NotesApp.Blazor;
using NotesApp.Blazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("Defina ApiBaseUrl em wwwroot/appsettings.json");

builder.Services.AddNotesApp(new Uri(apiBaseUrl));

var host = builder.Build();

// Antes do primeiro render: assim o app já nasce sabendo se há login e a tela de login não pisca
await host.Services.GetRequiredService<SessionStore>().InitializeAsync();

await host.RunAsync();
