namespace SmartPaste;

internal sealed class CopyForm : Form
{
    private readonly List<CopyChoice> choices;
    private readonly string directory;
    private readonly DataGridView grid = new()
    {
        Name = "FileList",
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle
    };
    private readonly ComboBox token = new()
    {
        Name = "TokenSelector",
        Dock = DockStyle.Fill,
        DropDownStyle = ComboBoxStyle.DropDownList
    };
    private readonly TextBox value = Ui.Text("NewValue");
    private readonly ComboBox recipe = new() { Name = "RecipeSelector", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly IReadOnlyList<NamingRecipe> recipes;
    private readonly Label error = Ui.Label("");
    private readonly Button accept;
    private bool updating;
    private int appliedRecipeIndex;
    public IReadOnlyList<CopyChoice> Choices => choices.Select(c => c.Clone()).ToArray();
    public IReadOnlyList<CopyChoice> ConfirmedChoices { get; private set; } = [];
    public int RecipeIndex => recipe.SelectedIndex;

    public CopyForm(IEnumerable<CopyChoice> choices, string directory, IEnumerable<NamingRecipe>? recipes = null, int recipeIndex = 0)
    {
        this.choices = choices.Select(c => c.Clone()).ToList();
        this.directory = directory;
        this.recipes = recipes?.ToArray() ?? [];
        Ui.Style(this, "コピー名", new Size(920, 540));
        var root = Ui.Table(1, 5);
        root.RowStyles.Add(new(SizeType.Absolute, 38));
        root.RowStyles.Add(new(SizeType.Percent, 100));
        root.RowStyles.Add(new(SizeType.Absolute, 42));
        root.RowStyles.Add(new(SizeType.Absolute, 42));
        root.RowStyles.Add(new(SizeType.Absolute, 80));
        root.Controls.Add(Ui.Label(directory), 0, 0);
        grid.Columns.Add("Original", "コピー元");
        grid.Columns.Add(new DataGridViewColumn(new ProposedNameCell()) { Name = "Proposed", HeaderText = "貼り付け後" });
        grid.CellFormatting += (_, e) =>
        {
            if (e.ColumnIndex == 1 && e.RowIndex >= 0 && grid[1, e.RowIndex].ToolTipText.Length > 0)
            {
                e.Value = $"↷  {e.Value}";
                e.FormattingApplied = true;
            }
        };
        foreach (DataGridViewColumn column in grid.Columns)
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
        grid.RowTemplate.Height = 32;
        foreach (var choice in this.choices)
            grid.Rows.Add(choice.OriginalName, "");
        root.Controls.Add(grid, 0, 1);
        var recipeFields = Ui.Table(2, 1);
        recipeFields.ColumnStyles.Add(new(SizeType.Absolute, 86));
        recipeFields.ColumnStyles.Add(new(SizeType.Percent, 100));
        recipeFields.Controls.Add(Ui.Label("命名レシピ"), 0, 0);
        recipe.Items.Add("既存方式");
        foreach (var item in this.recipes) recipe.Items.Add(item.Name);
        appliedRecipeIndex = recipe.SelectedIndex = recipeIndex;
        recipeFields.Controls.Add(recipe, 1, 0);
        root.Controls.Add(recipeFields, 0, 2);
        var fields = Ui.Table(4, 1);
        fields.ColumnStyles.Add(new(SizeType.Absolute, 86));
        fields.ColumnStyles.Add(new(SizeType.Percent, 55));
        fields.ColumnStyles.Add(new(SizeType.Absolute, 86));
        fields.ColumnStyles.Add(new(SizeType.Percent, 45));
        fields.Controls.Add(Ui.Label("変更箇所"), 0, 0);
        fields.Controls.Add(token, 1, 0);
        fields.Controls.Add(Ui.Label("変更後"), 2, 0);
        fields.Controls.Add(value, 3, 0);
        root.Controls.Add(fields, 0, 3);
        var bottom = Ui.Table(1, 2);
        bottom.RowStyles.Add(new(SizeType.Percent, 100));
        bottom.RowStyles.Add(new(SizeType.Absolute, 42));
        error.ForeColor = Color.Firebrick;
        error.Name = "CopyError";
        bottom.Controls.Add(error, 0, 0);
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(3, 0, 3, 0),
            FlowDirection = FlowDirection.RightToLeft
        };
        accept = Ui.Button("CopyButton", "コピー", (_, _) =>
        {
            if (!accept!.Enabled) return;
            var snapshot = choices.Select((choice, i) => choice.Confirm((string)grid[1, i].Value!)).ToArray();
            int conflict = Array.FindIndex(snapshot, c => Path.Exists(Path.Combine(directory, c.ConfirmedName!)));
            if (conflict >= 0)
            {
                RefreshPlan();
                grid.CurrentCell = grid[1, conflict];
                if (accept.Enabled)
                    error.Text = $"「{snapshot[conflict].ConfirmedName}」が使用中です。新しい候補を確認してください。";
                return;
            }
            ConfirmedChoices = snapshot;
            DialogResult = DialogResult.OK;
            Close();
        });
        var cancel = Ui.Button("CancelButton", "キャンセル", (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        });
        actions.Controls.Add(accept);
        actions.Controls.Add(cancel);
        bottom.Controls.Add(actions, 0, 1);
        root.Controls.Add(bottom, 0, 4);
        Controls.Add(root);
        AcceptButton = accept;
        CancelButton = cancel;
        // SelectionChanged の時点では CurrentRow が移動前の行を指すことがある。
        grid.CurrentCellChanged += (_, _) => BindChoice();
        token.SelectedIndexChanged += (_, _) =>
        {
            if (updating || Selected is not { } choice || token.SelectedIndex < 0)
                return;
            choice.TokenIndex = token.SelectedIndex;
            choice.Edited = false;
            try
            {
                choice.Value = choice.Token!.InitialValue();
            }
            catch (ArgumentException ex)
            {
                error.Text = ex.Message;
                accept.Enabled = false;
                return;
            }

            updating = true;
            value.Text = choice.Value;
            updating = false;
            RefreshPlan();
        };
        value.TextChanged += (_, _) =>
        {
            if (!updating && Selected is { } choice)
            {
                choice.Value = value.Text;
                choice.Edited = true;
                RefreshPlan();
            }
        };
        recipe.SelectedIndexChanged += (_, _) => ApplyRecipe();
        if (grid.Rows.Count > 0)
            grid.CurrentCell = grid.Rows[0].Cells[0];
        BindChoice();
        RefreshPlan();
        if (accept.Enabled && choices.FirstOrDefault()?.ConfirmedName is { } previous)
            error.Text = $"「{previous}」など、使用済みになった行だけを表示しています。";
    }

    private CopyChoice? Selected => grid.CurrentRow is { } row ? choices[row.Index] : null;

    private void BindChoice()
    {
        if (Selected is not { } choice)
            return;
        updating = true;
        token.Items.Clear();
        foreach (var candidate in choice.Tokens)
            token.Items.Add(candidate);
        token.Enabled = choice.Tokens.Count > 1;
        if (choice.Tokens.Count > 0)
            token.SelectedIndex = choice.TokenIndex;
        value.Enabled = choice.Tokens.Count > 0;
        value.Text = choice.Value;
        updating = false;
    }

    private void ApplyRecipe()
    {
        if (updating || recipe.SelectedIndex < 0) return;
        var selected = recipe.SelectedIndex == 0 ? null : recipes[recipe.SelectedIndex - 1];
        var preview = choices.Select(c => c.Clone()).ToArray();
        var plans = new NamePlan[preview.Length];
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < preview.Length; i++)
        {
            try
            {
                if (!NamingRecipeEngine.TryApply(preview[i], selected, out var message))
                {
                    RejectRecipe(i, message);
                    return;
                }
                plans[i] = Planner.Plan(preview[i], directory, reserved);
                reserved.Add(plans[i].Name);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException)
            {
                RejectRecipe(i, ex.Message);
                return;
            }
        }
        appliedRecipeIndex = recipe.SelectedIndex;
        for (int i = 0; i < preview.Length; i++)
        {
            choices[i] = preview[i];
            ShowPlan(i, plans[i]);
        }
        BindChoice();
        error.Text = "";
        accept.Enabled = true;
    }

    private void RejectRecipe(int index, string message)
    {
        updating = true;
        recipe.SelectedIndex = appliedRecipeIndex;
        updating = false;
        grid.CurrentCell = grid[1, index];
        BindChoice();
        error.Text = $"レシピを適用できませんでした（{index + 1}行目）。{message}";
    }

    private void ShowPlan(int index, NamePlan plan)
    {
        grid[1, index].ToolTipText = plan.Adjustment ?? "";
        grid[1, index].Value = plan.Name;
    }

    private void RefreshPlan()
    {
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? failure = null;
        for (int i = 0; i < choices.Count; i++)
        {
            try
            {
                var plan = Planner.Plan(choices[i], directory, reserved);
                reserved.Add(plan.Name);
                ShowPlan(i, plan);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or ArgumentOutOfRangeException)
            {
                grid[1, i].ToolTipText = "";
                grid[1, i].Value = "";
                failure ??= $"{choices[i].OriginalName}：{ex.Message}";
            }
        }

        error.Text = failure ?? "";
        accept.Enabled = failure == null;
    }

    private sealed class ProposedNameCell : DataGridViewTextBoxCell
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new NameAccessibility(this);

        private sealed class NameAccessibility(ProposedNameCell cell) : DataGridViewCellAccessibleObject(cell)
        {
            public override string? Description => cell.ToolTipText;
            public override string? Name
            {
                get => cell.ToolTipText.Length == 0 ? base.Name : $"{base.Name}、{cell.ToolTipText}";
                set => base.Name = value;
            }
        }
    }
}
