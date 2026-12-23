using System.Net;
using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NotesApp.Blazor.Models;
using NotesApp.Blazor.Pages;
using NotesApp.Blazor.Services;
using Xunit;
using static NotesApp.Blazor.Tests.TestData;

namespace NotesApp.Blazor.Tests;

public class LoginTests : BunitContext
{
    private readonly Mock<IAuthService> _auth = new();
    private readonly SessionStore _session = new(new FakeSessionStorage(), TimeProvider.System);

    public LoginTests()
    {
        Services.AddSingleton(_auth.Object);
        Services.AddSingleton(_session);
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<Login> RenderFilled()
    {
        var page = Render<Login>();
        page.Find("#email").Change("ana@teste.com");
        page.Find("#password").Change("senha-segura");
        return page;
    }

    [Fact]
    public void EmptyForm_ShowsErrorsAndDoesNotCallTheApi()
    {
        var page = Render<Login>();

        page.Find("form").Submit();

        Assert.Equal(["Informe o e-mail", "Informe a senha"], page.FindAll(".validation-message").Select(e => e.TextContent));
        Assert.Equal("true", page.Find("#email").GetAttribute("aria-invalid"));
        _auth.VerifyNoOtherCalls();
    }

    [Fact]
    public void Success_GoesBackToTheRequestedPage()
    {
        Navigation.NavigateTo("login?returnUrl=" + Uri.EscapeDataString("?pasta=3"));

        RenderFilled().Find("form").Submit();

        _auth.Verify(a => a.LoginAsync("ana@teste.com", "senha-segura"), Times.Once);
        Assert.Equal("http://localhost/?pasta=3", Navigation.Uri);
    }

    [Fact]
    public void WrongPassword_ShowsTheMessageAndAllowsRetry()
    {
        _auth.Setup(a => a.LoginAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new ApiException(HttpStatusCode.Unauthorized, "E-mail ou senha inválidos"));

        var page = RenderFilled();
        page.Find("form").Submit();

        Assert.Equal("E-mail ou senha inválidos", page.Find("[role=alert]").TextContent);
        Assert.False(page.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public void ShowPassword_RevealsWhatWasTyped()
    {
        var page = RenderFilled();

        page.Find("button[aria-label='Mostrar senha']").Click();

        Assert.Equal("text", page.Find("#password").GetAttribute("type"));
        Assert.Equal("senha-segura", page.Find("#password").GetAttribute("value"));
        Assert.Equal("true", page.Find("button[aria-label='Mostrar senha']").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void WhileSending_TheButtonsAreDisabled()
    {
        var pending = new TaskCompletionSource();
        _auth.Setup(a => a.LoginAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(pending.Task);

        var page = RenderFilled();
        page.Find("form").Submit();

        Assert.All(page.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
        pending.SetResult();
    }

    [Fact]
    public async Task ExpiredSession_ExplainsWhy()
    {
        await _session.ClearAsync("Sua sessão expirou. Entre novamente.");

        Assert.Equal("Sua sessão expirou. Entre novamente.", Render<Login>().Find("[role=status]").TextContent);
    }
}

public class PasswordResetPageTests : BunitContext
{
    private readonly Mock<IAuthService> _auth = new();

    public PasswordResetPageTests() => Services.AddSingleton(_auth.Object);

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<ResetPassword> RenderFilled()
    {
        Navigation.NavigateTo("reset-password#token=abc-123_X");
        var page = Render<ResetPassword>();
        page.Find("#password").Change("senha-nova-1");
        page.Find("#confirm").Change("senha-nova-1");
        return page;
    }

    [Fact]
    public void Forgot_AfterSending_DoesNotSayWhetherTheAccountExists()
    {
        var page = Render<ForgotPassword>();
        page.Find("#email").Change("ana@teste.com");
        page.Find("form").Submit();

        _auth.Verify(a => a.RequestPasswordResetAsync("ana@teste.com"), Times.Once);
        Assert.StartsWith("Se houver uma conta com ana@teste.com", page.Find("[role=status]").TextContent);
    }

    [Fact]
    public void Forgot_Failure_KeepsTheForm()
    {
        _auth.Setup(a => a.RequestPasswordResetAsync(It.IsAny<string>()))
            .ThrowsAsync(new ApiException(HttpStatusCode.ServiceUnavailable, "Indisponível"));

        var page = Render<ForgotPassword>();
        page.Find("#email").Change("ana@teste.com");
        page.Find("form").Submit();

        Assert.Equal("Indisponível", page.Find("[role=alert]").TextContent);
        Assert.Equal("ana@teste.com", page.Find("#email").GetAttribute("value"));
    }

    [Fact]
    public void Reset_UsesTheTokenFromTheLinkAndGoesToLogin()
    {
        RenderFilled().Find("form").Submit();

        _auth.Verify(a => a.ResetPasswordAsync("abc-123_X", "senha-nova-1"), Times.Once);
        Assert.Equal("http://localhost/login", Navigation.Uri);
    }

    [Fact]
    public void Reset_WithoutAToken_OffersANewLink()
    {
        Navigation.NavigateTo("reset-password");

        var page = Render<ResetPassword>();

        Assert.Empty(page.FindAll("form"));
        Assert.Equal("Pedir um novo link", page.Find("a.btn").TextContent);
    }

    [Theory]
    [InlineData("invalid_reset_token", 0)] // link morto: não adianta tentar de novo
    [InlineData(null, 1)]                  // falha passageira: o formulário continua lá
    public void Reset_Failure(string? code, int forms)
    {
        _auth.Setup(a => a.ResetPasswordAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new ApiException(HttpStatusCode.BadRequest, "Não deu", code));

        var page = RenderFilled();
        page.Find("form").Submit();

        Assert.Equal("Não deu", page.Find("[role=alert]").TextContent);
        Assert.Equal(forms, page.FindAll("form").Count);
    }
}

public class NotesPageTests : BunitContext
{
    private readonly Mock<INotesApi> _api = new();

    public NotesPageTests()
    {
        Services.AddSingleton(_api.Object);
        Services.AddSingleton(Mock.Of<IDialogInterop>());
        this.AddAuthorization().SetAuthorized("ana@teste.com");

        _api.Setup(a => a.GetFoldersAsync()).ReturnsAsync([Folder(3, "Trabalho", 2)]);
        _api.Setup(a => a.GetTagsAsync()).ReturnsAsync(["urgente"]);
        SetupNotes(Page([Note(1, "Comprar café", tags: "casa")]));
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private void SetupNotes(NotesPage page)
        => _api.Setup(a => a.GetNotesAsync(It.IsAny<NotesQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(page);

    private void VerifyQuery(NotesQuery query, Times times)
        => _api.Verify(a => a.GetNotesAsync(query, It.IsAny<CancellationToken>()), times);

    private static IElement Button(IRenderedComponent<Notes> page, string text)
        => page.FindAll("button").Single(b => (b.GetAttribute("aria-label") ?? b.TextContent.Trim()) == text);

    [Fact]
    public void ShowsNotesFoldersAndTags()
    {
        var page = Render<Notes>();

        Assert.Equal("Comprar café", page.Find("article h2").TextContent);
        Assert.Contains("Trabalho", page.Find("nav[aria-label=Pastas]").TextContent);
        Assert.Contains("urgente", page.Find("nav[aria-label=Tags]").TextContent);
        VerifyQuery(new NotesQuery(), Times.Once());
    }

    [Fact]
    public void NoteContent_IsNeverInterpretedAsHtml()
    {
        SetupNotes(Page([Note(content: "<img src=x onerror=alert(1)>")]));

        var page = Render<Notes>();

        Assert.Empty(page.FindAll("img"));
        Assert.Equal("<img src=x onerror=alert(1)>", page.Find(".note-content").TextContent);
    }

    [Fact]
    public void ChangingTheUrl_ReloadsWithTheNewFilter()
    {
        var page = Render<Notes>();

        Navigation.NavigateTo("?pasta=3&pagina=2");

        page.WaitForAssertion(() => Assert.Equal("Trabalho", page.Find("h1").TextContent));
        VerifyQuery(new NotesQuery(2, 3), Times.Once());
        _api.Verify(a => a.GetFoldersAsync(), Times.Once); // só as notas são recarregadas
    }

    [Theory]
    [InlineData("?pagina=abc&pasta=x")]
    [InlineData("?pagina=0")]
    [InlineData("?pagina=-1")]
    public void InvalidUrlValues_FallBackToTheDefault(string url)
    {
        Navigation.NavigateTo(url);

        Render<Notes>();

        VerifyQuery(new NotesQuery(), Times.Once());
    }

    [Fact]
    public void LateAnswerFromThePreviousFilter_IsIgnored()
    {
        var slow = new TaskCompletionSource<NotesPage>();
        _api.Setup(a => a.GetNotesAsync(new NotesQuery(1, null, null), It.IsAny<CancellationToken>())).Returns(slow.Task);
        _api.Setup(a => a.GetNotesAsync(new NotesQuery(1, 3, null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page([Note(2, "Da pasta")]));

        var page = Render<Notes>();
        Navigation.NavigateTo("?pasta=3");
        page.WaitForAssertion(() => Assert.Equal("Da pasta", page.Find("article h2").TextContent));
        slow.SetResult(Page([Note(1, "Atrasada")]));

        page.Render();
        Assert.Equal("Da pasta", page.Find("article h2").TextContent);
    }

    [Fact]
    public void EmptyPageAfterDeleting_GoesToTheLastExistingPage()
    {
        _api.Setup(a => a.GetNotesAsync(new NotesQuery(3, null, null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page([], page: 3, totalPages: 2));
        Navigation.NavigateTo("?pagina=3");

        Render<Notes>();

        Assert.Equal("http://localhost/?pagina=2", Navigation.Uri);
    }

    [Fact]
    public void NoNotesYet_OffersToCreateTheFirstOne()
    {
        SetupNotes(Page([]));

        var page = Render<Notes>();
        Button(page, "Criar primeira nota").Click();

        Assert.Equal("Nova nota", page.Find("dialog h2").TextContent);
    }

    [Fact]
    public void LoadFailure_CanBeRetried()
    {
        _api.SetupSequence(a => a.GetNotesAsync(It.IsAny<NotesQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ApiException(null, "Sem conexão"))
            .ReturnsAsync(Page([Note()]));

        var page = Render<Notes>();
        Assert.Contains("Sem conexão", page.Find("[role=alert]").TextContent);

        Button(page, "Tentar novamente").Click();

        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Single(page.FindAll("article"));
    }

    [Fact]
    public void NewNote_InsideAFolder_StartsInThatFolder()
    {
        NoteInput? sent = null;
        _api.Setup(a => a.CreateNoteAsync(It.IsAny<NoteInput>())).Callback<NoteInput>(n => sent = n).ReturnsAsync(Note());
        Navigation.NavigateTo("?pasta=3");

        var page = Render<Notes>();
        Button(page, "Nova nota").Click();
        page.Find("#note-title").Change("  Reunião ");
        page.Find("#note-tags").Change("a, b");
        page.Find("form").Submit();

        Assert.Equal(("Reunião", "", 3, false), (sent!.Title, sent.Content, sent.FolderId, sent.IsPinned));
        Assert.Equal(["a", "b"], sent.Tags);
        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal("Nota criada", page.Find("[role=status]").TextContent);
    }

    [Fact]
    public void SaveFailure_KeepsTheDialogOpenWithWhatWasTyped()
    {
        _api.Setup(a => a.UpdateNoteAsync(1, It.IsAny<NoteInput>())).ThrowsAsync(new ApiException(HttpStatusCode.NotFound, "Nota não encontrada"));

        var page = Render<Notes>();
        Button(page, "Editar Comprar café").Click();
        page.Find("#note-title").Change("Comprar chá");
        page.Find("form").Submit();

        Assert.Equal("Nota não encontrada", page.Find("dialog [role=alert]").TextContent);
        Assert.Equal("Comprar chá", page.Find("#note-title").GetAttribute("value"));
    }

    [Fact]
    public void Pin_SendsTheWholeNoteBecauseThePutReplacesIt()
    {
        SetupNotes(Page([Note(5, "Fixar", "corpo", false, 3, "Trabalho", "x")]));
        NoteInput? sent = null;
        _api.Setup(a => a.UpdateNoteAsync(5, It.IsAny<NoteInput>())).Callback<int, NoteInput>((_, n) => sent = n).ReturnsAsync(Note());

        Button(Render<Notes>(), "Fixar Fixar").Click();

        Assert.Equal(("Fixar", "corpo", 3, true), (sent!.Title, sent.Content, sent.FolderId, sent.IsPinned));
        Assert.Equal(["x"], sent.Tags);
    }

    [Theory]
    [InlineData(0, "Criada em")]
    [InlineData(60, "Editada em")]
    public void Date_OnlySaysEditedAfterARealEdit(int secondsAfterCreation, string expected)
    {
        SetupNotes(Page([Note() with { UpdatedAt = Now.AddSeconds(secondsAfterCreation) }]));

        Assert.StartsWith(expected, Render<Notes>().Find(".note-meta").TextContent.Trim());
    }

    [Fact]
    public void Delete_OnlyAfterConfirming()
    {
        var page = Render<Notes>();

        Button(page, "Excluir Comprar café").Click();
        _api.Verify(a => a.DeleteNoteAsync(It.IsAny<int>()), Times.Never);
        page.Find("dialog .btn-danger").Click();

        _api.Verify(a => a.DeleteNoteAsync(1), Times.Once);
        Assert.Empty(page.FindAll("dialog"));
        JSInterop.VerifyFocusAsyncInvoke(); // o foco vai para o título: o botão clicado sumiu com a nota
    }

    [Fact]
    public void DeleteFolder_GoesBackToAllNotesAndReloadsTheFolders()
    {
        Navigation.NavigateTo("?pasta=3");
        var page = Render<Notes>();

        Button(page, "Excluir pasta").Click();
        page.Find("dialog .btn-danger").Click();

        _api.Verify(a => a.DeleteFolderAsync(3), Times.Once);
        Assert.Equal("http://localhost/", Navigation.Uri);
        _api.Verify(a => a.GetFoldersAsync(), Times.Exactly(2));
    }
}
