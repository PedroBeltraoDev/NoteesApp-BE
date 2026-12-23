using System.ComponentModel.DataAnnotations;
using NotesApp.Blazor.Models;
using Xunit;

namespace NotesApp.Blazor.Tests;

public class FormModelTests
{
    private static List<string?> Errors(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage).ToList();
    }

    [Fact]
    public void Tags_AreTrimmedAndDeduplicatedIgnoringCase()
    {
        var model = new NoteModel { TagsText = " casa, Trabalho ,, trabalho,  " };

        Assert.Equal(["casa", "Trabalho"], model.Tags);
    }

    [Fact]
    public void Note_NeedsOnlyATitle() => Assert.Empty(Errors(new NoteModel { Title = "Só título" }));

    [Fact]
    public void Note_BlankTitleIsRejected() => Assert.Equal(["Informe o título"], Errors(new NoteModel { Title = "   " }));

    [Fact]
    public void Note_TagLimits()
    {
        Assert.Empty(Errors(new NoteModel { Title = "t", TagsText = string.Join(',', Enumerable.Range(1, 20)) }));
        Assert.Equal(["Use no máximo 20 tags"], Errors(new NoteModel { Title = "t", TagsText = string.Join(',', Enumerable.Range(1, 21)) }));
        Assert.Equal(["Cada tag deve ter no máximo 50 caracteres"], Errors(new NoteModel { Title = "t", TagsText = new string('x', 51) }));
    }

    [Fact]
    public void Note_ClearedContentIsSentAsEmptyTextNotNull()
        => Assert.Equal(string.Empty, new NoteModel { Title = "t", Content = null }.ToInput().Content);

    [Fact]
    public void Register_PasswordsMustMatch()
        => Assert.Equal(["As senhas não são iguais"],
            Errors(new RegisterModel { Email = "a@b.com", Password = "12345678", ConfirmPassword = "12345679" }));
}
