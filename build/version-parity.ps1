# 双仓版本锁一致性检查（技术方案 §6.1）：对比共有 PackageVersion 的版本，漂移即判红。
# 用法：pwsh build/version-parity.ps1 [-MainRepoProps <path>]
param([string]$MainRepoProps = (Join-Path $PSScriptRoot '../../onlineEducation/build/Directory.Packages.props'))
$ErrorActionPreference = 'Stop'
$libProps = Join-Path $PSScriptRoot '../Directory.Packages.props'

function Read-Versions([string]$path) {
  if (-not (Test-Path $path)) { Write-Error "找不到版本锁文件：$path"; exit 1 }
  [xml]$doc = Get-Content $path -Raw
  $map = @{}
  foreach ($node in $doc.Project.ItemGroup.PackageVersion) {
    if ($node -and $node.Include -and $node.Version) { $map[$node.Include] = $node.Version }
  }
  return $map
}

$lib = Read-Versions $libProps
$main = Read-Versions $MainRepoProps
$fail = $false
$compared = 0
foreach ($name in ($lib.Keys | Sort-Object)) {
  if (-not $main.ContainsKey($name)) { continue }
  $compared++
  if ($lib[$name] -ne $main[$name]) {
    Write-Error "版本漂移：$name 本仓=$($lib[$name])，主仓=$($main[$name])"
    $fail = $true
  }
}
if ($fail) { exit 1 }
Write-Host "版本一致性通过：共有包 $compared 个版本一致（本仓 $($lib.Count) 个锁项，主仓 $($main.Count) 个锁项）。"
