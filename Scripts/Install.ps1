param([string]$Adb = 'adb', [string]$Serial)
$ErrorActionPreference = 'Stop'
$apk = Join-Path (Split-Path $PSScriptRoot -Parent) 'Builds\Matrix-MR.apk'
if (!(Test-Path -LiteralPath $apk)) { throw "APK not found: $apk" }
[string[]]$target = if ($Serial) { @('-s', $Serial) } else { @('-d') }
$model = (& $Adb @target shell getprop ro.product.model | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $model -notmatch 'Quest[ _]3$') { throw "Expected an authorized Quest 3, found: $model" }
& $Adb @target install -r $apk
if ($LASTEXITCODE -ne 0) { throw 'ADB install failed.' }

