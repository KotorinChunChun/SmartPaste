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
    }
}
