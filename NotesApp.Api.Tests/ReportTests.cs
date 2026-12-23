using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Moq;
using NotesApp.Api.Models;
using NotesApp.Api.Repositories;
using NotesApp.Api.Services;
using Xunit;

namespace NotesApp.Api.Tests;

// O agrupamento em si roda no banco: é coberto pelo projeto NotesApp.IntegrationTests
public class ReportServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly Mock<IReportRepository> _repository = new();
    private readonly ReportService _service;

    public ReportServiceTests()
    {
        _repository.Setup(r => r.GetNotesByFolderAndTagAsync(It.IsAny<Guid>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
            .ReturnsAsync([]);
        _service = new ReportService(_repository.Object);
    }

    [Fact]
    public async Task Period_BecomesUtcRangeWithExclusiveEnd()
    {
        await _service.GetNotesByFolderAndTagAsync(UserId, new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 10));

        _repository.Verify(r => r.GetNotesByFolderAndTagAsync(
            UserId,
            It.Is<DateTime?>(d => d == new DateTime(2026, 1, 10) && d.Value.Kind == DateTimeKind.Utc),
            It.Is<DateTime?>(d => d == new DateTime(2026, 1, 11) && d.Value.Kind == DateTimeKind.Utc)));
    }

    [Fact]
    public async Task WithoutDates_DoesNotLimit()
    {
        await _service.GetNotesByFolderAndTagAsync(UserId, null, null);
        _repository.Verify(r => r.GetNotesByFolderAndTagAsync(UserId, null, null));
    }

    [Fact]
    public async Task LastPossibleDay_DoesNotOverflow()
    {
        await _service.GetNotesByFolderAndTagAsync(UserId, null, DateOnly.MaxValue);
        _repository.Verify(r => r.GetNotesByFolderAndTagAsync(UserId, null, null));
    }

    [Fact]
    public async Task InvertedPeriod_IsRejected()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetNotesByFolderAndTagAsync(UserId, new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1)));
        _repository.VerifyNoOtherCalls();
    }
}

public class ReportEndpointTests : IClassFixture<MockedServiceApiFactory>
{
    private const string Url = "/api/reports/notes-by-folder-tag";

    private readonly MockedServiceApiFactory _factory;

    public ReportEndpointTests(MockedServiceApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task WithoutToken_IsUnauthorized()
    {
        var response = await _factory.CreateClient().GetAsync(Url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("?from=2026-02-01&to=2026-01-01")]
    [InlineData("?from=ontem")]
    public async Task InvalidPeriod_IsBadRequest(string query)
    {
        var response = await _factory.CreateClientFor(Guid.NewGuid()).GetAsync(Url + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("success").GetBoolean());
    }
}
