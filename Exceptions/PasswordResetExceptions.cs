namespace NotesApp.Api.Exceptions;

// Link de redefinição inexistente, usado ou vencido. Vira 400 com errors.code = "invalid_reset_token";
// a mensagem é a mesma nos três casos para não dar pistas sobre o token
public class InvalidResetTokenException : Exception
{
    public const string Code = "invalid_reset_token";

    public InvalidResetTokenException() : base("Este link é inválido ou já expirou. Peça um novo") { }
}

// O envio de e-mail não está configurado (vira 503)
public class PasswordResetUnavailableException : Exception
{
    public PasswordResetUnavailableException() : base("A recuperação de senha está indisponível no momento") { }
}
