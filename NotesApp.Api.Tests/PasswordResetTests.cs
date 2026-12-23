using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NotesApp.Api.Data;
using NotesApp.Api.Exceptions;
using NotesApp.Api.Models;
using NotesApp.Api.Options;
using NotesApp.Api.Repositories;
using NotesApp.Api.Services;
using Xunit;

namespace NotesApp.Api.Tests;

public sealed record SentEmail(string To, string Subject, string Text)
{
    public string Token => Regex.Match(Text, "#token=([A-Za-z0-9_-]+)").Groups[1].Value;
}

public sealed class FakeEmailSender : IEmailSender
{
    public List<SentEmail> Sent { get; } = [];
    public bool IsAvailable { get; set; } = true;
    public bool Fails { get; set; }

    public Task SendAsync(string to, string subject, string text)
    {
        if (Fails)
            throw new IOException("SMTP fora do ar");

        Sent.Add(new SentEmail(to, subject, text));
        return Task.CompletedTask;
    }
}

// Regras que dependem do relógio ou de falhas (repositório mockado)
public class PasswordResetServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly FakeEmailSender _email = new();
    private readonly FixedTimeProvider _time = new();
    private readonly PasswordHasher<User> _hasher = new();
    private readonly PasswordResetOptions _options = new() { Url = "https://front.teste/reset-password" };
    private readonly User _user = new() { Email = "ana@teste.com", PasswordHash = "hash-antigo" };

    public PasswordResetServiceTests()
    {
        _users.Setup(u => u.GetByEmailAsync(_user.Email)).ReturnsAsync(_user);
        _users.Setup(u => u.GetByPasswordResetTokenAsync(It.IsAny<string>()))
            .ReturnsAsync((string hash) => hash == _user.PasswordResetTokenHash ? _user : null);
        _users.Setup(u => u.TryResetPasswordAsync(_user, It.IsAny<DateTime>())).ReturnsAsync(true);
    }

    private PasswordResetService Service => new(_users.Object, _email, _hasher, _time,
        Microsoft.Extensions.Options.Options.Create(_options), NullLogger<PasswordResetService>.Instance);

    [Fact]
    public async Task Request_SendsTheConfiguredLinkAndStoresOnlyTheHash()
    {
        await Service.RequestAsync("  ANA@teste.com ");

        var sent = Assert.Single(_email.Sent);
        Assert.Equal("ana@teste.com", sent.To);
        Assert.Contains($"https://front.teste/reset-password#token={sent.Token}", sent.Text);
        Assert.Equal(43, sent.Token.Length); // 32 bytes em base64url
        Assert.Equal(64, _user.PasswordResetTokenHash!.Length);
        Assert.DoesNotContain(sent.Token, _user.PasswordResetTokenHash);
    }

    [Fact]
    public async Task Request_ForUnknownOrDemoAccount_SendsNothingAndDoesNotFail()
    {
        _users.Setup(u => u.GetByEmailAsync("demo@x.com")).ReturnsAsync(new User { Email = "demo@x.com", IsDemo = true });

        await Service.RequestAsync("ninguem@teste.com");
        await Service.RequestAsync("demo@x.com");

        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task Request_RespectsTheIntervalBetweenEmails()
    {
        await Service.RequestAsync(_user.Email);
        _time.Now = _time.Now.AddSeconds(59);
        await Service.RequestAsync(_user.Email);
        Assert.Single(_email.Sent);

        _time.Now = _time.Now.AddSeconds(1);
        await Service.RequestAsync(_user.Email);
        Assert.Equal(2, _email.Sent.Count);
    }

    [Fact]
    public async Task Request_NewLinkCancelsThePreviousOne()
    {
        await Service.RequestAsync(_user.Email);
        _time.Now = _time.Now.AddMinutes(2);
        await Service.RequestAsync(_user.Email);

        await Assert.ThrowsAsync<InvalidResetTokenException>(() => Service.ResetAsync(_email.Sent[0].Token, "senha-nova-123"));
        await Service.ResetAsync(_email.Sent[1].Token, "senha-nova-123");
    }

    [Fact]
    public async Task Request_WhenTheEmailFails_AllowsAskingAgainRightAway()
    {
        _email.Fails = true;
        await Service.RequestAsync(_user.Email); // não lança: um erro revelaria que a conta existe
        Assert.Null(_user.PasswordResetTokenHash);

        _email.Fails = false;
        await Service.RequestAsync(_user.Email);
        Assert.Single(_email.Sent);
    }

    [Theory]
    [InlineData(false, "https://front.teste/reset-password")]
    [InlineData(true, null)]
    public async Task Request_WithoutConfiguration_FailsBeforeLookingUpTheAccount(bool emailAvailable, string? url)
    {
        _email.IsAvailable = emailAvailable;
        _options.Url = url;

        await Assert.ThrowsAsync<PasswordResetUnavailableException>(() => Service.RequestAsync(_user.Email));

        _users.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(29, true)]
    [InlineData(30, false)]
    public async Task Reset_OnlyWorksWithinTheDeadline(int minutesLater, bool works)
    {
        await Service.RequestAsync(_user.Email);
        _time.Now = _time.Now.AddMinutes(minutesLater);

        var reset = () => Service.ResetAsync(_email.Sent[0].Token, "senha-nova-123");

        if (works)
        {
            await reset();
            Assert.Equal(PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(_user, _user.PasswordHash, "senha-nova-123"));
        }
        else
        {
            await Assert.ThrowsAsync<InvalidResetTokenException>(reset);
            Assert.Equal("hash-antigo", _user.PasswordHash);
        }
    }

    [Fact]
    public async Task Reset_WhenAnotherRequestUsedTheLinkFirst_IsRefused()
    {
        await Service.RequestAsync(_user.Email);
        _users.Setup(u => u.TryResetPasswordAsync(_user, It.IsAny<DateTime>())).ReturnsAsync(false);

        await Assert.ThrowsAsync<InvalidResetTokenException>(() => Service.ResetAsync(_email.Sent[0].Token, "senha-nova-123"));
    }
}

public class PasswordResetApiFactory : InMemoryApiFactory
{
    public FakeEmailSender Email { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("PasswordReset:Url", "https://front.teste/reset-password");
        builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(Email));
    }
}

// Fluxo completo pela API (pipeline real, banco em memória, e-mail capturado)
public class PasswordResetFlowTests
{
    private const string OldPassword = "senha-antiga-123";
    private const string NewPassword = "senha-nova-456";

    private static async Task<(HttpStatusCode Status, JsonElement Body)> PostAsync(HttpClient client, string action, object body)
    {
        var response = await client.PostAsJsonAsync($"/api/auth/{action}", body);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task ForgotAndReset_ChangesThePasswordAndEndsEverySession()
    {
        await using var factory = new PasswordResetApiFactory();
        var client = factory.CreateClient();
        var (_, session) = await PostAsync(client, "register", new { email = "ana@teste.com", password = OldPassword });
        var refreshToken = session.GetProperty("data").GetProperty("refreshToken").GetString();

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, "forgot-password", new { email = "ana@teste.com" })).Status);
        var token = Assert.Single(factory.Email.Sent).Token;
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, "reset-password", new { token, password = NewPassword })).Status);

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(client, "login", new { email = "ana@teste.com", password = OldPassword })).Status);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, "login", new { email = "ana@teste.com", password = NewPassword })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(client, "refresh", new { refreshToken })).Status);

        var (status, again) = await PostAsync(client, "reset-password", new { token, password = "outra-senha-789" });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("invalid_reset_token", again.GetProperty("errors").GetProperty("code")[0].GetString());
    }

    [Fact]
    public async Task Forgot_AnswersTheSameWhetherTheAccountExistsOrNot()
    {
        await using var factory = new PasswordResetApiFactory();
        var client = factory.CreateClient();
        await PostAsync(client, "register", new { email = "ana@teste.com", password = OldPassword });

        var existing = await PostAsync(client, "forgot-password", new { email = "ana@teste.com" });
        var unknown = await PostAsync(client, "forgot-password", new { email = "ninguem@teste.com" });

        Assert.Equal(existing.Status, unknown.Status);
        Assert.Equal(existing.Body.GetRawText(), unknown.Body.GetRawText());
        Assert.Single(factory.Email.Sent);
    }

    [Fact]
    public async Task Forgot_WithoutAnEmailServer_Returns503()
    {
        await using var factory = new InMemoryApiFactory();

        var (status, _) = await PostAsync(factory.CreateClient(), "forgot-password", new { email = "ana@teste.com" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
    }

    [Fact]
    public async Task Reset_RejectsAShortPassword()
    {
        await using var factory = new PasswordResetApiFactory();

        var (status, body) = await PostAsync(factory.CreateClient(), "reset-password", new { token = "x", password = "curta" });

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Senha deve ter pelo menos 8 caracteres", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task TwoRequestsHoldingTheSameLink_OnlyTheFirstWins()
    {
        await using var factory = new PasswordResetApiFactory();
        using var scopeA = factory.Services.CreateScope();
        using var scopeB = factory.Services.CreateScope();
        var usersA = new UserRepository(scopeA.ServiceProvider.GetRequiredService<AppDbContext>());
        var usersB = new UserRepository(scopeB.ServiceProvider.GetRequiredService<AppDbContext>());
        await usersA.AddAsync(new User { Email = "ana@teste.com", PasswordHash = "antigo", PasswordResetTokenHash = "h" });

        // As duas leem o token ainda válido antes de qualquer uma gravar
        var userA = (await usersA.GetByPasswordResetTokenAsync("h"))!;
        var userB = (await usersB.GetByPasswordResetTokenAsync("h"))!;
        (userA.PasswordHash, userA.PasswordResetTokenHash) = ("A", null);
        (userB.PasswordHash, userB.PasswordResetTokenHash) = ("B", null);

        Assert.True(await usersA.TryResetPasswordAsync(userA, DateTime.UtcNow));
        Assert.False(await usersB.TryResetPasswordAsync(userB, DateTime.UtcNow));
    }
}
