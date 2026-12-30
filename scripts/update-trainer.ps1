param(
    [string]$TrainerPath = $env:BIORAND_TRAINER_PATH
)

$ErrorActionPreference = "Stop"

$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$target = Join-Path $repoRoot "src/BioRand.RE7/data/lua/shared"
$files = @("biorand_dev.lua", "biorand_trainer.lua")

if (-not $TrainerPath) {
    $TrainerPath = Join-Path (Split-Path $repoRoot -Parent) "biorand-trainer"
}
if (-not (Test-Path -LiteralPath (Join-Path $TrainerPath ".git"))) {
    throw "No biorand-trainer checkout at '$TrainerPath'. Pass -TrainerPath or set BIORAND_TRAINER_PATH."
}

$commit = (git -C $TrainerPath rev-parse HEAD).Trim()
$branch = (git -C $TrainerPath rev-parse --abbrev-ref HEAD).Trim()
$dirty = git -C $TrainerPath status --porcelain -- $files
if ($dirty) {
    throw "biorand-trainer has uncommitted changes to the trainer files. Commit them first so the copy matches $commit."
}

New-Item -ItemType Directory -Force $target | Out-Null
$changed = @()
foreach ($file in $files) {
    $source = Join-Path $TrainerPath $file
    $destination = Join-Path $target $file
    $before = if (Test-Path -LiteralPath $destination) { (Get-FileHash -LiteralPath $destination).Hash } else { "" }
    [System.IO.File]::WriteAllBytes($destination, [System.IO.File]::ReadAllBytes($source))
    if ((Get-FileHash -LiteralPath $destination).Hash -ne $before) { $changed += $file }
}

if ($changed.Count -eq 0) {
    Write-Host "unchanged: trainer already matches biorand-trainer $($commit.Substring(0,10)) ($branch)" -ForegroundColor DarkGray
} else {
    Write-Host "updated from biorand-trainer $commit ($branch): $($changed -join ', ')" -ForegroundColor Green
    Write-Host "Commit src/BioRand.RE7/data/lua/shared and name that commit in the message." -ForegroundColor Yellow
}
