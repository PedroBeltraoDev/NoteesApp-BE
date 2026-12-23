using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotesApp.Api.DTOs;
using NotesApp.Api.Extensions;
using NotesApp.Api.Models;
using NotesApp.Api.Services;

namespace NotesApp.Api.Controllers;

// Relatórios do usuário autenticado: o dono vem do token, nunca de um parâmetro
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    private static NotesReportRowDto ToResponse(NotesReportRow row) => new()
    {
        FolderId = row.FolderId,
        FolderName = row.FolderName,
        Tag = row.Tag,
        NoteCount = row.NoteCount,
        PinnedCount = row.PinnedCount,
        LastActivityAt = row.LastActivityAt
    };

    /// <summary>
    /// Total de notas por pasta e tag, pela data de criação (dias em UTC, <c>from</c> e <c>to</c> incluídos).
    /// Uma nota com duas tags aparece em duas linhas: a soma das linhas não é o total de notas.
    /// </summary>
    [HttpGet("notes-by-folder-tag")]
    public async Task<ActionResult<ApiResponseDto<IEnumerable<NotesReportRowDto>>>> GetNotesByFolderAndTag(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to)
    {
        var rows = await _reportService.GetNotesByFolderAndTagAsync(User.GetUserId(), from, to);
        return Ok(ApiResponseDto<IEnumerable<NotesReportRowDto>>.Ok(rows.Select(ToResponse).ToList()));
    }
}
