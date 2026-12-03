param(
    [Parameter(Mandatory)] [string] $Exe
)

$root = Join-Path ([IO.Path]::GetTempPath()) ("SmartPaste-cli-" + [Guid]::NewGuid().ToString("N"))
$settings = Join-Path $root "settings.json"
$sourceDir = Join-Path $root "source"
$targetDir = Join-Path $root "target"
$recipePath = Join-Path $root "recipe.json"
$requestPath = Join-Path $root "request.json"
New-Item -ItemType Directory -Path $sourceDir, $targetDir | Out-Null
try {
    $source = Join-Path $sourceDir "202612_月報.txt"
    Set-Content -LiteralPath $source -Value "CLI試験" -Encoding utf8
    [ordered]@{ id = "monthly-report"; name = "月報"; filePatterns = @("*_月報.txt"); token = "year-month"; prefix = "控え_"; suffix = "_確認" } |
        ConvertTo-Json | Set-Content -LiteralPath $recipePath -Encoding utf8
    [ordered]@{ targetDirectory = $targetDir; sourceFiles = @($source); recipeId = "monthly-report"; today = "2026-12-03" } |
        ConvertTo-Json | Set-Content -LiteralPath $requestPath -Encoding utf8

    function Invoke-Cli([string[]] $arguments) {
        $start = [Diagnostics.ProcessStartInfo]::new()
        $start.FileName = $Exe
        $start.RedirectStandardOutput = $true
        $start.RedirectStandardError = $true
        $start.UseShellExecute = $false
        foreach ($argument in $arguments) { [void]$start.ArgumentList.Add($argument) }
        $process = [Diagnostics.Process]::Start($start)
        $stdout = $process.StandardOutput.ReadToEnd()
        $stderr = $process.StandardError.ReadToEnd()
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "CLI failed ($($process.ExitCode)): $stderr$stdout" }
        return $stdout | ConvertFrom-Json
    }

    $saved = Invoke-Cli @("--cli", "recipe-save", "--settings", $settings, "--request", $recipePath)
    if (-not $saved.ok -or $saved.recipe.id -ne "monthly-report") { throw "recipe-save result is invalid" }
    $listed = Invoke-Cli @("--cli", "recipe-list", "--settings", $settings)
    if ($listed.recipes.Count -ne 1) { throw "recipe-list result is invalid" }
    $plan = Invoke-Cli @("--cli", "paste-plan", "--settings", $settings, "--request", $requestPath)
    if ($plan.files[0].name -ne "控え_202701_月報_確認.txt") { throw "paste-plan name is invalid: $($plan.files[0].name)" }
    $executed = Invoke-Cli @("--cli", "paste-execute", "--settings", $settings, "--request", $requestPath)
    if (-not $executed.ok -or -not (Test-Path (Join-Path $targetDir "控え_202701_月報_確認.txt"))) { throw "paste-execute result is invalid" }
    $deleted = Invoke-Cli @("--cli", "recipe-delete", "--settings", $settings, "--id", "monthly-report")
    if (-not $deleted.ok) { throw "recipe-delete result is invalid" }
    Write-Output "PASS: recipe CLI smoke (recipe-save/list, paste-plan/execute, recipe-delete)"
}
finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
