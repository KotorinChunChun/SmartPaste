namespace SmartPaste;

internal sealed partial class TrayApp
{
    private async Task PasteFiles(PasteSnapshot context)
    {
        IReadOnlyList<CopyChoice> choices = context.Files.Select(p => new CopyChoice(p)).ToArray();
        var review = CopyReviewPolicy.NeedsReview(settings.AlwaysReview, choices);
        var recipes = settings.Recipes.ToArray();
        int recipeIndex = 0;
        var created = new List<string>();
        while (choices.Count > 0 && !exitRequested)
        {
            if (review)
            {
                using var dialog = new CopyForm(choices, context.Directory, recipes, recipeIndex);
                activeDialog = dialog;
                if (dialog.ShowDialog(new ExplorerOwner(context.Window)) != DialogResult.OK) break;
                choices = dialog.ConfirmedChoices;
                recipeIndex = dialog.RecipeIndex;
            }
            using var cancellation = new CancellationTokenSource();
            copyCancellation = cancellation;
            var results = await CopyBatch(context, choices, cancellation);
            copyCancellation = null;
            foreach (var result in results)
            {
                if (result.Destination != null) created.Add(result.Destination);
                Report(result.Error == null ? $"コピー：{result.Destination}" : $"{Path.GetFileName(result.Source)}：{result.Error}",
                    result.Error != null && result.Pending == null);
            }
            choices = results.Select(r => r.Pending).OfType<CopyChoice>().ToArray();
            if (choices.Count == 0 || cancellation.IsCancellationRequested || exitRequested ||
                Native.GetForegroundWindow() != context.Window ||
                !string.Equals(Explorer.DirectoryFor(context.Window), context.Directory, StringComparison.OrdinalIgnoreCase)) break;
        }
        await Explorer.SelectCreatedAsync(context.Window, context.Directory, created.ToArray());
    }

    private async Task<IReadOnlyList<CopyResult>> CopyBatch(PasteSnapshot context, IReadOnlyList<CopyChoice> choices,
        CancellationTokenSource cancellation)
    {
        using var progress = new ProgressForm(cancellation);
        activeDialog = progress;
        var status = new Progress<string>(name =>
        {
            if (!progress.IsDisposed) progress.State.Text = name;
        });
        // 小さい自動コピーでは、従来と同じ500ms後まで進捗画面を表示しない。
        var copying = Task.Run(() => CopyService.CopyAsync(choices, context.Directory, status, cancellation.Token));
        if (await Task.WhenAny(copying, Task.Delay(500)) != copying) progress.Show(new ExplorerOwner(context.Window));
        var results = await copying;
        progress.Finished = true;
        progress.Close();
        return results;
    }
}
