using System.ComponentModel.DataAnnotations;

namespace NotesApp.Blazor.Models;

// As regras repetem as da API só para responder na hora ao usuário. Quem garante a regra é o servidor.

public sealed class LoginModel
{
    [Required(ErrorMessage = "Informe o e-mail")]
    [MaxLength(254, ErrorMessage = "E-mail deve ter no máximo 254 caracteres")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a senha")]
    [MaxLength(128, ErrorMessage = "Senha deve ter no máximo 128 caracteres")]
    public string Password { get; set; } = string.Empty;
}

public sealed class RegisterModel
{
    [Required(ErrorMessage = "Informe o e-mail")]
    [EmailAddress(ErrorMessage = "E-mail inválido")]
    [MaxLength(254, ErrorMessage = "E-mail deve ter no máximo 254 caracteres")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a senha")]
    [MinLength(8, ErrorMessage = "Senha deve ter pelo menos 8 caracteres")]
    [MaxLength(128, ErrorMessage = "Senha deve ter no máximo 128 caracteres")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repita a senha")]
    [Compare(nameof(Password), ErrorMessage = "As senhas não são iguais")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class ForgotPasswordModel
{
    [Required(ErrorMessage = "Informe o e-mail")]
    [EmailAddress(ErrorMessage = "E-mail inválido")]
    [MaxLength(254, ErrorMessage = "E-mail deve ter no máximo 254 caracteres")]
    public string Email { get; set; } = string.Empty;
}

public sealed class ResetPasswordModel
{
    [Required(ErrorMessage = "Informe a senha")]
    [MinLength(8, ErrorMessage = "Senha deve ter pelo menos 8 caracteres")]
    [MaxLength(128, ErrorMessage = "Senha deve ter no máximo 128 caracteres")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repita a senha")]
    [Compare(nameof(Password), ErrorMessage = "As senhas não são iguais")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class FolderModel
{
    [Required(ErrorMessage = "Informe o nome da pasta")]
    [MaxLength(100, ErrorMessage = "Nome da pasta deve ter no máximo 100 caracteres")]
    public string Name { get; set; } = string.Empty;
}

public sealed class NoteModel : IValidatableObject
{
    public const int MaxTitleLength = 200;
    public const int MaxContentLength = 1000;
    public const int MaxTags = 20;
    public const int MaxTagLength = 50;

    [Required(ErrorMessage = "Informe o título")]
    [MaxLength(MaxTitleLength, ErrorMessage = "Título deve ter no máximo 200 caracteres")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(MaxContentLength, ErrorMessage = "Anotação deve ter no máximo 1000 caracteres")]
    public string? Content { get; set; } = string.Empty;

    public int? FolderId { get; set; }

    // Um campo de texto só, separado por vírgulas
    public string? TagsText { get; set; } = string.Empty;

    public bool IsPinned { get; set; }

    public IReadOnlyList<string> Tags => (TagsText ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Tags.Count > MaxTags)
            yield return new ValidationResult($"Use no máximo {MaxTags} tags", [nameof(TagsText)]);

        if (Tags.Any(t => t.Length > MaxTagLength))
            yield return new ValidationResult($"Cada tag deve ter no máximo {MaxTagLength} caracteres", [nameof(TagsText)]);
    }

    public static NoteModel From(Note note) => new()
    {
        Title = note.Title,
        Content = note.Content,
        FolderId = note.FolderId,
        TagsText = string.Join(", ", note.Tags),
        IsPinned = note.IsPinned
    };

    // Conteúdo vazio vai como "": a API recusa null
    public NoteInput ToInput() => new(Title.Trim(), Content ?? string.Empty, FolderId, Tags, IsPinned);
}
