using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NotesApp.Api.DTOs;
using NotesApp.Api.Extensions;
using NotesApp.Api.Services;

namespace NotesApp.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IPasswordResetService _passwordReset;

    public AuthController(IAuthService authService, IPasswordResetService passwordReset)
    {
        _authService = authService;
        _passwordReset = passwordReset;
    }

    /// <summary>Cria a conta e já devolve os tokens.</summary>
    /// <response code="201">Conta criada.</response>
    /// <response code="400">Dados inválidos; <c>errors</c> traz as mensagens por campo.</response>
    /// <response code="409">Já existe uma conta com esse e-mail.</response>
    /// <response code="429">Muitas tentativas: 10 por minuto por IP.</response>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<AuthResponseDto>>> Register([FromBody] RegisterDto dto)
    {
        var response = await _authService.RegisterAsync(dto);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponseDto<AuthResponseDto>.Ok(response, "Conta criada com sucesso"));
    }

    /// <summary>Cria uma conta de demonstração temporária (sem e-mail nem senha) e já devolve os tokens.</summary>
    /// <response code="201">Conta demo criada.</response>
    /// <response code="429">Muitas tentativas: 10 por minuto por IP.</response>
    /// <response code="503">Há contas demo demais ativas.</response>
    [HttpPost("demo")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<AuthResponseDto>>> Demo()
    {
        var response = await _authService.CreateDemoAsync();
        return StatusCode(StatusCodes.Status201Created,
            ApiResponseDto<AuthResponseDto>.Ok(response, "Conta demo criada"));
    }

    /// <summary>Troca e-mail e senha pelos tokens.</summary>
    /// <response code="401">E-mail ou senha inválidos.</response>
    /// <response code="429">Muitas tentativas: 10 por minuto por IP.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<AuthResponseDto>>> Login([FromBody] LoginDto dto)
    {
        var response = await _authService.LoginAsync(dto);
        return Ok(ApiResponseDto<AuthResponseDto>.Ok(response, "Login realizado com sucesso"));
    }

    /// <summary>Troca o refresh token por um novo par de tokens (o refresh token antigo deixa de valer).</summary>
    /// <response code="401">Refresh token inválido, vencido ou já usado.</response>
    /// <response code="429">Muitas tentativas: 10 por minuto por IP.</response>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<AuthResponseDto>>> Refresh([FromBody] RefreshRequestDto dto)
    {
        var response = await _authService.RefreshAsync(dto.RefreshToken);
        return Ok(ApiResponseDto<AuthResponseDto>.Ok(response));
    }

    /// <summary>Revoga o refresh token informado. Idempotente.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<object?>>> Logout([FromBody] RefreshRequestDto dto)
    {
        await _authService.LogoutAsync(dto.RefreshToken);
        return Ok(ApiResponseDto<object?>.Ok(null, "Logout realizado com sucesso"));
    }

    /// <summary>Envia por e-mail o link para redefinir a senha. A resposta é a mesma, exista a conta ou não.</summary>
    /// <response code="429">Muitas tentativas: 10 por minuto por IP.</response>
    /// <response code="503">O envio de e-mail não está configurado.</response>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<object?>>> ForgotPassword([FromBody] ForgotPasswordDto dto)
    {
        await _passwordReset.RequestAsync(dto.Email);
        return Ok(ApiResponseDto<object?>.Ok(null, "Se houver uma conta com esse e-mail, enviaremos um link para redefinir a senha"));
    }

    /// <summary>Troca a senha com o token recebido por e-mail e encerra todas as sessões da conta.</summary>
    /// <response code="400">Senha inválida, ou link inválido, usado ou vencido.</response>
    /// <response code="429">Muitas tentativas: 10 por minuto por IP.</response>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<object?>>> ResetPassword([FromBody] ResetPasswordDto dto)
    {
        await _passwordReset.ResetAsync(dto.Token, dto.Password);
        return Ok(ApiResponseDto<object?>.Ok(null, "Senha alterada com sucesso"));
    }

    /// <summary>
    /// Exclui a conta de quem está logado, com as notas, pastas e sessões. É definitivo.
    /// Pede a senha atual (a conta demo, que não tem senha, pode mandar o corpo vazio).
    /// </summary>
    /// <response code="400">Senha errada.</response>
    /// <response code="429">Muitas tentativas: 10 por minuto por IP.</response>
    [HttpPost("delete-account")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponseDto<object?>>> DeleteAccount([FromBody] DeleteAccountDto? dto)
    {
        await _authService.DeleteAccountAsync(User.GetUserId(), dto?.Password);
        return Ok(ApiResponseDto<object?>.Ok(null, "Conta excluída com sucesso"));
    }

    /// <summary>Dados de quem está logado.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponseDto<UserDto>>> Me()
    {
        var user = await _authService.GetCurrentUserAsync(User.GetUserId());
        return Ok(ApiResponseDto<UserDto>.Ok(user));
    }
}
