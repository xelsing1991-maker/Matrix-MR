param(
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.59f2\Editor\Unity.exe",
    [string]$AndroidSdk = "$env:LOCALAPPDATA\Android\Sdk-Unity-6000.0.59f2"
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$log = Join-Path $project 'build.log'
if (Test-Path -LiteralPath $AndroidSdk) { $env:MATRIX_ANDROID_SDK = $AndroidSdk }
$args = @('-batchmode','-quit','-projectPath',('"{0}"' -f $project),'-buildTarget','Android','-executeMethod','MatrixBuild.BuildAndroid','-logFile',('"{0}"' -f $log))
$process = Start-Process -FilePath $Unity -ArgumentList $args -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Unity exited with $($process.ExitCode). See $log" }
$apk = Join-Path $project 'Builds\Matrix-MR.apk'
if (!(Test-Path $apk) -or !(Select-String -LiteralPath $log -SimpleMatch 'MatrixMR build: Succeeded' -Quiet)) { throw "APK build not confirmed. See $log" }
if (Select-String -LiteralPath $log -Pattern "Shader error in 'MatrixMR/" -Quiet) {
    throw "Matrix shaders failed to compile. See $log"
}
Get-Item -LiteralPath $apk

