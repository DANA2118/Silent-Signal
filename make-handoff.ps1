# Put this in the Silent-Signal root folder. Builds silent-signal-handoff.zip on the Desktop.
$root = $PSScriptRoot
$tmp = Join-Path $env:TEMP "ss-handoff"
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory $tmp | Out-Null

foreach ($item in "CONTEXT.md", "START_HERE.md", "Agent.md", "Credits.md", "Docs", "Packages\manifest.json", "Assets\Project\Scripts") {
    $src = Join-Path $root $item
    if (Test-Path $src) { Copy-Item $src $tmp -Recurse } else { Write-Warning "Missing: $item" }
}
Get-ChildItem $tmp -Recurse -File | Where-Object { $_.Name -like "*.meta" -or $_.Name -like ".gitkeep*" } | Remove-Item

Push-Location $root
@("--- git status", (git status --short), "--- git log", (git log --oneline -15)) | Out-File (Join-Path $tmp "git-state.txt") -Encoding utf8
Pop-Location

$zip = Join-Path ([Environment]::GetFolderPath("Desktop")) "silent-signal-handoff.zip"
Compress-Archive -Path "$tmp\*" -DestinationPath $zip -Force
Write-Host "Created $zip"
