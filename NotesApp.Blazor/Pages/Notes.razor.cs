using System.Globalization;
using Microsoft.AspNetCore.Components;
using NotesApp.Blazor.Models;
using NotesApp.Blazor.Services;

namespace NotesApp.Blazor.Pages;

public partial class Notes
{
    private enum Dialog { None, NewNote, EditNote, DeleteNote, NewFolder, RenameFolder, DeleteFolder }

    private IReadOnlyList<Folder> _folders = [];
    private IReadOnlyList<string> _tags = [];
    private NotesPage? _page;
    private bool _sidebarLoaded;

    private bool _isLoading;
    private bool _pinning;
    private string? _error;
    private string? _status;
    private int _statusId;
    private CancellationTokenSource? _loading;

    private Dialog _dialog;
    private Note? _selected;
    private ElementReference _heading;

    // Os filtros moram na URL: dá para favoritar, compartilhar e usar o botão Voltar.
    // São texto porque o Blazor lança exceção ao converter um ?pagina=abc para int.
    [SupplyParameterFromQuery(Name = "pasta")] public string? FolderQuery { get; set; }
    [SupplyParameterFromQuery(Name = "tag")] public string? TagQuery { get; set; }
    [SupplyParameterFromQuery(Name = "pagina")] public string? PageQuery { get; set; }

    private int? FolderId => int.TryParse(FolderQuery, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
    private string? Tag => string.IsNullOrWhiteSpace(TagQuery) ? null : TagQuery;
    private int PageNumber => int.TryParse(PageQuery, NumberStyles.None, CultureInfo.InvariantCulture, out var page) && page > 0 ? page : 1;

    private Folder? CurrentFolder => _folders.FirstOrDefault(f => f.Id == FolderId);

    private string Heading => (FolderId, Tag) switch
    {
        (not null, _) => CurrentFolder?.Name ?? (_sidebarLoaded ? "Pasta não encontrada" : "Pasta"),
        (_, not null) => $"Tag: {Tag}",
        _ => "Todas as notas"
    };

    private bool IsCurrentTag(string tag) => string.Equals(tag, Tag, StringComparison.OrdinalIgnoreCase);

    private static string? Current(bool isCurrent) => isCurrent ? "page" : null;

    private string Href(int? folderId, string? tag, int page = 1)
        => Navigation.GetUriWithQueryParameters(Navigation.BaseUri, new Dictionary<string, object?>
        {
            ["pasta"] = folderId,
            ["tag"] = tag,
            ["pagina"] = page > 1 ? page : null
        });

    // ---------- Carga

    // Roda na abertura e a cada mudança dos filtros na URL
    protected override Task OnParametersSetAsync()
    {
        _status = null;
        return _sidebarLoaded ? LoadNotesAsync() : ReloadAsync();
    }

    private Task ReloadAsync()
    {
        _error = null;
        return Task.WhenAll(LoadSidebarAsync(), LoadNotesAsync());
    }

    private async Task LoadSidebarAsync()
    {
        try
        {
            var folders = Api.GetFoldersAsync();
            var tags = Api.GetTagsAsync();
            await Task.WhenAll(folders, tags);

            _folders = await folders;
            _tags = await tags;
            _sidebarLoaded = true;
        }
        catch (ApiException ex)
        {
            _error = ex.Message;
        }
    }

    private async Task LoadNotesAsync()
    {
        // Trocar de filtro rápido: a resposta atrasada do filtro anterior não pode sobrescrever a atual
        _loading?.Cancel();
        var loading = _loading = new CancellationTokenSource();
        _isLoading = true;

        try
        {
            var page = await Api.GetNotesAsync(new NotesQuery(PageNumber, FolderId, Tag), loading.Token);
            if (loading.IsCancellationRequested)
                return;

            // A página ficou vazia (ex.: excluiu a última nota dela): volta para a última que existe
            if (page.Items.Count == 0 && PageNumber > 1)
            {
                Navigation.NavigateTo(Href(FolderId, Tag, page.Pagination.TotalPages), replace: true);
                return;
            }

            _page = page;
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (ApiException ex) when (!loading.IsCancellationRequested)
        {
            // Some com a lista do filtro anterior: mostrá-la sob o título novo seria informação errada
            _page = null;
            _error = ex.Message;
        }
        catch (ApiException)
        {
        }
        finally
        {
            if (_loading == loading)
                _isLoading = false;
        }
    }

    // ---------- Ações. Os erros sobem para o modal que chamou, que continua aberto com o que foi digitado.

    private void Open(Dialog dialog, Note? note = null) => (_dialog, _selected) = (dialog, note);

    private void CloseDialog() => (_dialog, _selected) = (Dialog.None, null);

    private void ShowStatus(string status) => (_status, _statusId) = (status, _statusId + 1);

    private async Task FinishAsync(string status)
    {
        CloseDialog();
        await ReloadAsync();
        ShowStatus(status);
        StateHasChanged();
    }

    private async Task CreateNoteAsync(NoteInput input)
    {
        await Api.CreateNoteAsync(input);
        await FinishAsync("Nota criada");
    }

    private async Task UpdateNoteAsync(NoteInput input)
    {
        await Api.UpdateNoteAsync(_selected!.Id, input);
        await FinishAsync("Nota salva");
    }

    private async Task DeleteNoteAsync()
    {
        await Api.DeleteNoteAsync(_selected!.Id);
        await FinishAsync("Nota excluída");
        await _heading.FocusAsync(); // o botão que tinha o foco sumiu junto com a nota
    }

    private async Task CreateFolderAsync(string name)
    {
        await Api.CreateFolderAsync(name);
        await FinishAsync("Pasta criada");
    }

    private async Task RenameFolderAsync(string name)
    {
        await Api.RenameFolderAsync(CurrentFolder!.Id, name);
        await FinishAsync("Pasta renomeada");
    }

    private async Task DeleteFolderAsync()
    {
        await Api.DeleteFolderAsync(CurrentFolder!.Id);
        CloseDialog();
        _sidebarLoaded = false; // a navegação abaixo recarrega também as pastas
        Navigation.NavigateTo(Href(null, null));
    }

    private async Task TogglePinAsync(Note note)
    {
        if (_pinning)
            return;

        _pinning = true;
        _error = null;
        try
        {
            // O PUT troca a nota inteira: vão todos os campos, só com IsPinned invertido
            await Api.UpdateNoteAsync(note.Id, NoteInput.From(note) with { IsPinned = !note.IsPinned });
            await LoadNotesAsync();
            ShowStatus(note.IsPinned ? "Nota desafixada" : "Nota fixada");
        }
        catch (ApiException ex)
        {
            _error = ex.Message;
        }
        finally
        {
            _pinning = false;
        }
    }

    public void Dispose() => _loading?.Cancel();
}
