using NotesApp.Api.Models;
using NotesApp.Api.Repositories;

namespace NotesApp.Api.Services;

public class ReportService : IReportService
{
    private readonly IReportRepository _repository;

    public ReportService(IReportRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<NotesReportRow>> GetNotesByFolderAndTagAsync(Guid userId, DateOnly? from, DateOnly? to)
    {
        if (from > to)
            throw new ArgumentException("A data inicial não pode ser maior que a final");

        // O último dia entra inteiro: o banco recebe o começo do dia seguinte como limite exclusivo.
        // Em DateOnly.MaxValue não há dia seguinte, e o limite não faria diferença.
        var toExclusive = to is null || to == DateOnly.MaxValue ? null : StartOfDayUtc(to.Value.AddDays(1));

        return _repository.GetNotesByFolderAndTagAsync(userId, from is null ? null : StartOfDayUtc(from.Value), toExclusive);
    }

    private static DateTime? StartOfDayUtc(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
}
