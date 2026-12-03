using System.Text.Json;

namespace SmartPaste;

internal sealed class AppSettings
{
    public bool Enabled { get; set; } = true;
    public bool AlwaysReview { get; set; }
    public OcrEngineKind OcrEngine { get; set; } = OcrEngineKind.OneOcr;
    public string ImageSeparator { get; set; } = "_";
    public string CodexPath { get; set; } = CodexNames.FindExecutable() ?? "";
    public List<NamingRecipe> Recipes { get; set; } = [];
    public static string PathName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmartPaste", "settings.json");

    public static AppSettings Load(string? path = null)
    {
        path ??= PathName;
        return File.Exists(path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new() : new();
    }

    public void Save(string? path = null)
    {
        path ??= PathName;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, path, true);
    }
}
