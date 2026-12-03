using System.Text.Json;

namespace SmartPaste;

internal static class Cli
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };

    internal static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0 || !args[0].Equals("--cli", StringComparison.OrdinalIgnoreCase)) return false;
        try { exitCode = Run(args.Skip(1).ToArray()); }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or JsonException or FormatException)
        { Write(new { ok = false, error = ex.Message }); exitCode = 2; }
        return true;
    }

    private static int Run(string[] args)
    {
        if (args.Length == 0) throw new ArgumentException("使い方: SmartPaste.exe --cli <recipe-list|recipe-save|recipe-delete|paste-plan|paste-execute>");
        var command = args[0].ToLowerInvariant();
        var options = Options(args.Skip(1));
        var settingsPath = options.GetValueOrDefault("settings") ?? AppSettings.PathName;
        return command switch
        {
            "recipe-list" => ListRecipes(settingsPath),
            "recipe-save" => SaveRecipe(settingsPath, Required(options, "request")),
            "recipe-delete" => DeleteRecipe(settingsPath, Required(options, "id")),
            "paste-plan" => Paste(settingsPath, Required(options, "request"), false),
            "paste-execute" => Paste(settingsPath, Required(options, "request"), true),
            _ => throw new ArgumentException($"不明なCLIコマンドです：{command}")
        };
    }

    private static int ListRecipes(string path)
    {
        var settings = AppSettings.Load(path);
        Write(new { ok = true, recipes = settings.Recipes });
        return 0;
    }

    private static int SaveRecipe(string path, string requestPath)
    {
        var recipe = Read<NamingRecipe>(requestPath);
        recipe.Validate();
        var settings = AppSettings.Load(path);
        settings.Recipes.RemoveAll(item => item.Id.Equals(recipe.Id, StringComparison.OrdinalIgnoreCase));
        settings.Recipes.Add(recipe);
        settings.Save(path);
        Write(new { ok = true, recipe });
        return 0;
    }

    private static int DeleteRecipe(string path, string id)
    {
        var settings = AppSettings.Load(path);
        var removed = settings.Recipes.RemoveAll(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (removed == 0) { Write(new { ok = false, error = "レシピが見つかりません。" }); return 3; }
        settings.Save(path);
        Write(new { ok = true, id });
        return 0;
    }

    private static int Paste(string settingsPath, string requestPath, bool execute)
    {
        var request = Read<PasteRequest>(requestPath);
        if (string.IsNullOrWhiteSpace(request.TargetDirectory) || !Directory.Exists(request.TargetDirectory)) throw new DirectoryNotFoundException("貼り付け先が見つかりません。");
        if (request.SourceFiles is null || request.SourceFiles.Length == 0) throw new ArgumentException("sourceFilesを1件以上指定してください。");
        var today = request.Today is null ? DateTime.Today : DateTime.ParseExact(request.Today, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var settings = AppSettings.Load(settingsPath);
        NamingRecipe? recipe = null;
        if (!string.IsNullOrWhiteSpace(request.RecipeId) && !request.RecipeId.Equals("legacy", StringComparison.OrdinalIgnoreCase))
            recipe = settings.Recipes.FirstOrDefault(item => item.Id.Equals(request.RecipeId, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidDataException("指定したレシピが見つかりません。");
        var choices = request.SourceFiles.Select(source => new CopyChoice(source, today)).ToArray();
        foreach (var choice in choices)
            if (!NamingRecipeEngine.TryApply(choice, recipe, out var error)) { Write(new { ok = false, error = $"{choice.OriginalName}：{error}" }); return 3; }
        if (!execute)
        {
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var plan = choices.Select(choice => { var name = Planner.Available(choice, request.TargetDirectory, reserved); reserved.Add(name); return new { source = choice.Source, name }; }).ToArray();
            Write(new { ok = true, mode = "plan", recipeId = request.RecipeId ?? "legacy", files = plan });
            return 0;
        }
        var results = CopyService.CopyAsync(choices, request.TargetDirectory).GetAwaiter().GetResult();
        Write(new { ok = results.All(item => item.Error is null), mode = "execute", files = results });
        return results.All(item => item.Error is null) ? 0 : 4;
    }

    private static Dictionary<string, string> Options(IEnumerable<string> args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var values = args.ToArray();
        for (int i = 0; i < values.Length; i++)
        {
            if (!values[i].StartsWith("--") || i + 1 >= values.Length) throw new ArgumentException("CLIオプションは--name value形式で指定してください。");
            result[values[i][2..]] = values[++i];
        }
        return result;
    }

    private static string Required(IReadOnlyDictionary<string, string> options, string name) => options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException($"--{name}を指定してください。");
    private static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("JSONが空です。");
    private static void Write(object value) => Console.WriteLine(JsonSerializer.Serialize(value, Json));

    private sealed class PasteRequest
    {
        public string TargetDirectory { get; set; } = "";
        public string[] SourceFiles { get; set; } = [];
        public string? RecipeId { get; set; }
        public string? Today { get; set; }
    }
}
