using System.ComponentModel.DataAnnotations;
using MailKit.Security;

namespace NotesApp.Api.Options;

// Servidor SMTP usado para enviar e-mails. Funciona com qualquer provedor; sem Host, o envio fica desligado
public class EmailOptions
{
    public const string SectionName = "Email";

    public string? Host { get; set; }

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    // StartTls recusa o envio se o servidor não oferecer criptografia. None só serve para um servidor local de teste
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    public string? Username { get; set; }

    // Segredo: vem de variável de ambiente (Email__Password), nunca do repositório
    public string? Password { get; set; }

    [EmailAddress]
    public string From { get; set; } = "nao-responda@localhost";

    public string FromName { get; set; } = "NoteesApp";
}
