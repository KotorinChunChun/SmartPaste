using System.Text.RegularExpressions;

namespace SmartPaste;

internal sealed class NamingRecipe
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string[] FilePatterns { get; set; } = ["*"];
    public string Token { get; set; } = "auto";
    public string Prefix { get; set; } = "";
    public string Suffix { get; set; } = "";

    public void Validate()
    {
        if (!Regex.IsMatch(Id, "^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")) throw new InvalidDataException("レシピIDは英数字、ピリオド、ハイフン、アンダースコアで指定してください。");
        if (string.IsNullOrWhiteSpace(Name)) throw new InvalidDataException("レシピ名を指定してください。");
        if (FilePatterns is null || FilePatterns.Length == 0 || FilePatterns.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException("対象ファイル名パターンを1件以上指定してください。");
        if (!new[] { "auto", "number", "year-month", "date", "today" }.Contains(Token, StringComparer.OrdinalIgnoreCase)) throw new InvalidDataException("tokenはauto、number、year-month、date、todayのいずれかです。");
    }

    public bool Matches(string fileName) => FilePatterns.Any(pattern => Wildcard(pattern, fileName));

    private static bool Wildcard(string pattern, string value)
    {
        var regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return Regex.IsMatch(value, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}

internal static class NamingRecipeEngine
{
    public static bool TryApply(CopyChoice choice, NamingRecipe? recipe, out string error)
    {
        error = "";
        if (recipe is null)
        {
            choice.SetRecipe("", "");
            choice.TokenIndex = 0;
            choice.Edited = false;
            choice.Value = choice.Token?.InitialValue(choice.Today) ?? "";
            return true;
        }
        try { recipe.Validate(); }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException) { error = ex.Message; return false; }
        if (!recipe.Matches(choice.OriginalName)) { error = $"対象パターンに一致しません：{choice.OriginalName}"; return false; }
        var index = FindToken(choice.Tokens, recipe.Token);
        if (recipe.Token != "auto" && index < 0) { error = $"指定した変更箇所が見つかりません：{choice.OriginalName}"; return false; }
        choice.TokenIndex = index < 0 ? 0 : index;
        choice.SetRecipe(recipe.Prefix, recipe.Suffix);
        choice.Edited = false;
        choice.Value = choice.Token?.InitialValue(choice.Today) ?? "";
        return true;
    }

    private static int FindToken(IReadOnlyList<NameToken> tokens, string mode)
    {
        if (mode.Equals("auto", StringComparison.OrdinalIgnoreCase)) return tokens.Count == 0 ? -1 : 0;
        return mode.ToLowerInvariant() switch
        {
            "number" => IndexOf(tokens, t => !t.IsDate && !t.IsYearMonth),
            "year-month" => IndexOf(tokens, t => t.IsYearMonth),
            "date" => IndexOf(tokens, t => t.IsDate && !t.IsTodayPlaceholder),
            "today" => IndexOf(tokens, t => t.IsTodayPlaceholder),
            _ => -1
        };
    }

    private static int IndexOf(IReadOnlyList<NameToken> tokens, Func<NameToken, bool> predicate)
    {
        for (int i = 0; i < tokens.Count; i++) if (predicate(tokens[i])) return i;
        return -1;
    }
}
