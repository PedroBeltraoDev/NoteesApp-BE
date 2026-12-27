using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace NotesApp.Api.Tests;

public class SwaggerTests
{
    // Endpoint novo sem comentário /// falha aqui: a documentação não fica para trás do código
    [Fact]
    public async Task EveryEndpoint_HasADescription()
    {
        await using var factory = new MockedServiceApiFactory();
        var client = factory.WithWebHostBuilder(b => b.UseSetting("ENABLE_SWAGGER", "true")).CreateClient();

        var document = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var operations = document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject(), (path, operation) => (
                Name: $"{operation.Name.ToUpperInvariant()} {path.Name}",
                HasSummary: operation.Value.TryGetProperty("summary", out var summary) && !string.IsNullOrWhiteSpace(summary.GetString())))
            .ToList();

        Assert.NotEmpty(operations);
        Assert.Empty(operations.Where(o => !o.HasSummary).Select(o => o.Name));
    }
}
