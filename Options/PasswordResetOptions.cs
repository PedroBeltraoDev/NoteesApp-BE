using System.ComponentModel.DataAnnotations;

namespace NotesApp.Api.Options;

public class PasswordResetOptions
{
    public const string SectionName = "PasswordReset";

    // Página do front que recebe o link, ex.: https://meu-front/reset-password. Vem sempre da configuração: montar o
    // link com o Host da requisição deixaria um atacante fazer a vítima receber um link para o site dele.
    [Url]
    public string? Url { get; set; }

    [Range(5, 1440)]
    public int Minutes { get; set; } = 30;

    // Intervalo mínimo entre dois e-mails para a mesma conta: evita que alguém lote a caixa de entrada de outra pessoa
    [Range(0, 3600)]
    public int CooldownSeconds { get; set; } = 60;
}
