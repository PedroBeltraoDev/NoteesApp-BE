using System.Globalization;
using System.Text;

namespace NotesApp.Blazor.Services;

/// <summary>Cada pasta tem sempre a mesma cor, igual à do front Vue. A cor só ajuda a agrupar: o nome da pasta está sempre escrito.</summary>
public static class FolderColor
{
    private static readonly string[] Palette = ["green", "sky", "amber", "violet", "coral", "teal"];

    public static string Style(string? folder) => $"--folder: var(--folder-{Name(folder)})";

    public static string Name(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return "none";

        // Sem acento e em minúsculas: "Família" e "familia" têm a mesma cor.
        // string.GetHashCode não serve: muda a cada execução.
        var hash = 5381u;
        foreach (var letter in folder.Trim().Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) is not (UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark))
                hash = unchecked(hash * 33 + letter);
        }

        return Palette[hash % Palette.Length];
    }
}
