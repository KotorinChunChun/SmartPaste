using SmartPaste;

internal static partial class Tests
{
    private static void TestReviewedCopies(string root)
    {
        string At(string name) => Path.Combine(root, name);
        File.WriteAllText(At("202612_月報.txt"), "月報");
        File.WriteAllText(At("資料01.txt"), "資料");
        using var form = new CopyForm([new(At("202612_月報.txt")), new(At("資料01.txt"))], root);
        Layout(form, new Size(920, 540));
        var grid = (DataGridView)Find(form, "FileList");
        var copy = Find(form, "CopyButton");
        File.WriteAllText(At("202701_月報.txt"), "先着");
        Click(copy);
        Check(form.DialogResult != DialogResult.OK && (string?)grid[1, 0].Value == "202702_月報.txt",
            "表示後に同名が作成された場合は更新後の一覧で再確認");
        File.Delete(At("202701_月報.txt"));
        Click(copy);
        var confirmed = form.ConfirmedChoices;
        Check(form.DialogResult == DialogResult.OK && confirmed[0].ConfirmedName == "202702_月報.txt",
            "若い番号が空いても確認した表示名を維持");
        Throws(() => confirmed[0].Confirm("../逸脱.txt"), "確定名はファイル名のみ");
        Directory.CreateDirectory(At("202702_月報.txt"));
        var results = Task.Run(() => CopyService.CopyAsync(confirmed, root)).GetAwaiter().GetResult();
        Check(results[0].Pending == confirmed[0] && results[1].Destination == At("資料02.txt")
            && !File.Exists(At("202701_月報.txt")) && !File.Exists(At("202703_月報.txt"))
            && !Directory.EnumerateFiles(root, ".smartpaste-*.tmp").Any(), "確定後のフォルダ競合は該当行のみ保留");
        using var retry = new CopyForm([results[0].Pending!], root);
        Check(Find(retry, "CopyError").Text.Contains("使用済み") && retry.Choices.Single().ConfirmedName == null,
            "保留した行だけを再編集");
        Click(Find(retry, "CopyButton"));
        File.WriteAllText(At("202701_月報.txt"), "競合");
        var conflict = Task.Run(() => CopyService.CopyAsync(retry.ConfirmedChoices, root)).GetAwaiter().GetResult().Single();
        Check(conflict.Pending != null && File.ReadAllText(At("202701_月報.txt")) == "競合"
            && !File.Exists(At("202703_月報.txt")), "確定後に作成された同名ファイルを上書きせず別名にも変えない");
        var exact = new CopyChoice(At("資料01.txt")).Confirm("資料09.txt");
        var saved = Task.Run(() => CopyService.CopyAsync([exact], root)).GetAwaiter().GetResult().Single();
        Check(saved.Destination == At("資料09.txt") && File.ReadAllText(saved.Destination) == "資料",
            "実コピーでも確認名を優先");
        TestAdjustedNames(root);
        TestRecipeRollback(root);
    }

    private static void TestAdjustedNames(string root)
    {
        string At(string name) => Path.Combine(root, name);
        File.WriteAllText(At("報告02.txt"), "");
        Directory.CreateDirectory(At("報告03.txt"));
        var first = new CopyChoice(At("報告01.txt"));
        var month = Planner.Plan(new CopyChoice(At("202612_月報.txt")), root);
        Check(month.Name == "202703_月報.txt" && month.Adjustment!.Contains("202701～202702"), "年月の調整範囲");
        var date = Planner.Plan(new CopyChoice(At("2024-02-28.txt")), root, new HashSet<string> { "2024-02-29.txt" });
        Check(date.Name == "2024-03-01.txt" && date.Adjustment!.Contains("2024-02-29（一覧内で予約済み）"), "うるう日の一覧内予約");
        var today = Planner.Plan(new CopyChoice(At("yyyymmdd.txt"), new DateTime(2024, 2, 29)), root,
            new HashSet<string> { "20240229.txt", "20240229 (コピー).txt" });
        Check(today.Adjustment!.Contains("20240229.txt～20240229 (コピー).txt"), "固定日付は飛ばしたファイル名を案内");
        using var form = new CopyForm([first, first.Clone(), new(At("未使用01.txt"))], root);
        Layout(form, new Size(920, 540));
        var grid = (DataGridView)Find(form, "FileList");
        var cell = grid[1, 0];
        Check(cell.ToolTipText.Contains("02～03（使用済み）") && cell.AccessibilityObject.Name!.Contains(cell.ToolTipText)
            && cell.FormattedValue!.ToString()!.StartsWith("↷") && (string?)cell.Value == "報告04.txt", "印と読み上げを保存名から分離");
        Check(grid[1, 1].ToolTipText.Contains("使用済み 2 件、一覧内で予約済み 1 件"), "既存と一覧内の重複を区別");
        Check(grid[1, 2].ToolTipText == "" && (string?)grid[1, 2].FormattedValue == "未使用02.txt", "未調整の行は通常表示");
        grid.CurrentCell = grid[0, 0];
        var input = (TextBox)Find(form, "NewValue");
        input.Text = "03";
        Check(cell.ToolTipText == "" && !Find(form, "CopyButton").Enabled, "手動重複は自動調整の印を消して拒否");
        input.Text = "08";
        Click(Find(form, "CopyButton"));
        Check(form.ConfirmedChoices[1].ConfirmedName == "報告04.txt", "印を含めず確定");
    }

    private static void TestRecipeRollback(string root)
    {
        NamingRecipe[] recipes =
        [
            new() { Id = "base", Name = "控え", Prefix = "控え_", Token = "number" },
            new() { Id = "txt", Name = "文書", Prefix = "文書_", FilePatterns = ["*.txt"] },
            new() { Id = "day", Name = "日報", Token = "date", Suffix = "_日報" },
            new() { Id = "bad", Name = "禁止文字", Prefix = "?" },
            new() { Id = "all", Name = "共通", Suffix = "_確認" }
        ];
        using var form = new CopyForm([new("版01_20261201.txt"), new("版03.csv")], root, recipes);
        Layout(form, new Size(920, 540));
        var grid = (DataGridView)Find(form, "FileList");
        var recipe = (ComboBox)Find(form, "RecipeSelector");
        var value = (TextBox)Find(form, "NewValue");
        recipe.SelectedIndex = 1;
        grid.CurrentCell = grid[0, 1];
        Check(value.Text == "04", "行移動時に現在行の編集値を表示");
        value.Text = "88";
        grid.CurrentCell = grid[0, 0];
        Check(value.Text == "02" && ((ComboBox)Find(form, "TokenSelector")).Items.Count == 2,
            "元の行に戻ったときに変更箇所を復元");
        ((ComboBox)Find(form, "TokenSelector")).SelectedIndex = 1;
        value.Text = "20261220";
        string[] expected = ["控え_版01_20261220.txt", "控え_版88.csv"];
        foreach (int invalid in new[] { 2, 3, 4 })
        {
            grid.CurrentCell = grid[0, 0];
            recipe.SelectedIndex = invalid;
            Check(recipe.SelectedIndex == 1 && form.Choices.All(c => c.Edited)
                && form.Choices.Select(c => c.ProposedName).SequenceEqual(expected)
                && expected.Select((name, i) => name == (string?)grid[1, i].Value).All(ok => ok),
                $"レシピ失敗 {invalid} で前後文字・手入力・変更箇所・表示を全行維持");
            Check(grid.CurrentRow?.Index == (invalid == 4 ? 0 : 1) && Find(form, "CopyError").Text.Contains("適用できません"),
                $"レシピ失敗 {invalid} で対象行に移動");
        }
        grid.CurrentCell = grid[0, 0];
        value.Text = "20261221";
        Check(form.Choices[1].ProposedName == expected[1] && form.Choices[0].ProposedName == "控え_版01_20261221.txt",
            "失敗後の編集で部分適用が復活しない");
        value.Text = "";
        recipe.SelectedIndex = 2;
        Check(!Find(form, "CopyButton").Enabled && form.Choices[0].Value == "", "失敗前の入力不備も維持");
        recipe.SelectedIndex = 5;
        Check(Find(form, "CopyButton").Enabled && Find(form, "CopyError").Text == "" &&
            form.Choices.All(c => c.RecipeSuffix == "_確認" && !c.Edited), "有効なレシピは全行に反映");
        recipe.SelectedIndex = 0;
        Check(form.Choices.All(c => c.RecipePrefix == "" && c.RecipeSuffix == ""), "既存方式への復帰");
    }
}
