# 命名レシピCLI

SmartPasteの正式CLIは、貼り付け時の命名レシピを設定し、同じ名前計画を確認・実行するために使います。CLIは監視や常駐処理を開始せず、指定された入力だけを処理します。

## レシピJSON

```json
{
  "id": "monthly-report",
  "name": "月報",
  "filePatterns": ["*_月報.txt"],
  "token": "year-month",
  "prefix": "控え_",
  "suffix": "_確認"
}
```

`token`は`auto`、`number`、`year-month`、`date`、`today`のいずれかです。`filePatterns`はファイル名に対する`*`と`?`のワイルドカードです。前後文字列は拡張子を保持してファイル名本体へ付与します。

## 貼り付け要求JSON

```json
{
  "targetDirectory": "C:/work/output",
  "sourceFiles": ["C:/work/source/202612_月報.txt"],
  "recipeId": "monthly-report",
  "today": "2026-12-03"
}
```

## コマンド

```powershell
SmartPaste.exe --cli recipe-list --settings settings.json
SmartPaste.exe --cli recipe-save --settings settings.json --request recipe.json
SmartPaste.exe --cli recipe-delete --settings settings.json --id monthly-report
SmartPaste.exe --cli paste-plan --settings settings.json --request paste.json
SmartPaste.exe --cli paste-execute --settings settings.json --request paste.json
```

`paste-plan`はファイルを作成せず、`paste-execute`は指定した貼り付け先だけへ原子的にコピーします。試験や自動化では`--settings`を一時ファイルへ向けて、利用者の設定を変更しないでください。
