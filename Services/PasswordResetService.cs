using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using NotesApp.Api.Exceptions;
using NotesApp.Api.Models;
using NotesApp.Api.Options;
using NotesApp.Api.Repositories;

namespace NotesApp.Api.Services;

public interface IPasswordResetService
{
    /// <summary>Envia o link de redefinição. Não informa a quem chama se o e-mail existe.</summary>
    Task RequestAsync(string email);

    /// <summary>Troca a senha usando o token do link (uso único) e encerra todas as sessões da conta.</summary>
    Task ResetAsync(string token, string newPassword);
}

public class PasswordResetService : IPasswordResetService
{
    private readonly IUserRepository _users;
    private readonly IEmailSender _email;
    private readonly IPasswordHasher<User> _hasher;
    private readonly TimeProvider _time;
    private readonly PasswordResetOptions _options;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        IUserRepository users,
        IEmailSender email,
        IPasswordHasher<User> hasher,
        TimeProvider time,
        IOptions<PasswordResetOptions> options,
        ILogger<PasswordResetService> logger)
    {
        _users = users;
        _email = email;
        _hasher = hasher;
        _time = time;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RequestAsync(string email)
    {
        // Antes de procurar a conta: assim o 503 não revela se o e-mail existe
        if (!_email.IsAvailable || string.IsNullOrWhiteSpace(_options.Url))
        {
            _logger.LogError("Recuperação de senha sem configuração: defina Email:Host e PasswordReset:Url");
            throw new PasswordResetUnavailableException();
        }

        var user = await _users.GetByEmailAsync(email.Trim().ToLowerInvariant());

        // Conta demo não tem senha (nem e-mail de verdade)
        if (user is null || user.IsDemo)
            return;

        var now = _time.GetUtcNow().UtcDateTime;
        if (user.PasswordResetExpiresAt is { } previous
            && now < previous.AddMinutes(-_options.Minutes).AddSeconds(_options.CooldownSeconds))
        {
            _logger.LogInformation("Pedido de nova senha repetido em pouco tempo - ID: {UserId}", user.Id);
            return;
        }

        // Um pedido novo substitui o anterior: só o último link vale
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        user.PasswordResetTokenHash = Hash(token);
        user.PasswordResetExpiresAt = now.AddMinutes(_options.Minutes);
        await _users.UpdateAsync(user);

        try
        {
            // O token vai depois do "#": essa parte o navegador nunca envia, então não aparece em logs nem no Referer
            await _email.SendAsync(user.Email, "Redefinir a senha do NoteesApp", $"""
                Olá!

                Recebemos um pedido para redefinir a senha da sua conta no NoteesApp. Para escolher uma senha nova, abra:

                {_options.Url}#token={token}

                O link vale por {_options.Minutes} minutos e só pode ser usado uma vez.
                Se não foi você que pediu, ignore este e-mail: sua senha continua a mesma.
                """);
            _logger.LogInformation("Link de redefinição de senha enviado - ID: {UserId}", user.Id);
        }
        catch (Exception ex)
        {
            // A resposta continua igual (um erro aqui revelaria que a conta existe). Sem o token, dá para pedir de novo já
            _logger.LogError(ex, "Falha ao enviar o link de redefinição - ID: {UserId}", user.Id);
            user.PasswordResetTokenHash = null;
            user.PasswordResetExpiresAt = null;
            await _users.UpdateAsync(user);
        }
    }

    public async Task ResetAsync(string token, string newPassword)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var user = await _users.GetByPasswordResetTokenAsync(Hash(token));

        if (user is null || user.PasswordResetExpiresAt is not { } expiresAt || expiresAt <= now)
            throw new InvalidResetTokenException();

        user.PasswordHash = _hasher.HashPassword(user, newPassword);
        user.PasswordResetTokenHash = null;
        user.PasswordResetExpiresAt = null;

        if (!await _users.TryResetPasswordAsync(user, now))
            throw new InvalidResetTokenException();

        _logger.LogInformation("Senha redefinida pelo link - ID: {UserId}", user.Id);
    }

    // SHA-256 basta (sem sal nem PBKDF2): o token tem 256 bits aleatórios, não dá para adivinhar como uma senha
    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
