namespace NotesApp.Api.Models;

public class User
{
    public Guid Id { get; init; } = Guid.NewGuid();

    // Sempre normalizado (trim + minúsculas); único no banco
    public string Email { get; init; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    // Conta de demonstração: temporária (vale até DemoExpiresAt) e sem senha utilizável
    public bool IsDemo { get; init; }

    public DateTime? DemoExpiresAt { get; init; }

    // SHA-256 (hex) do último link de "esqueci a senha"; null quando não há pedido em aberto
    public string? PasswordResetTokenHash { get; set; }

    public DateTime? PasswordResetExpiresAt { get; set; }
}
