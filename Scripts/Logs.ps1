param([string]$Adb = 'adb', [string]$Serial, [switch]$Live)
[string[]]$target = if ($Serial) { @('-s', $Serial) } else { @('-d') }
[string[]]$flags = if ($Live) { @() } else { @('-d') }
& $Adb @target logcat @flags -v threadtime | Select-String 'MatrixMR|localmr\.matrixmr'

