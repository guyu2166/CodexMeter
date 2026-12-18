# Local offline checks. Never queries the account, starts the desktop widget or changes user settings.
$ErrorActionPreference = 'Stop'
$cc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$rootDir = Split-Path -Parent $PSScriptRoot
$code = Get-ChildItem -LiteralPath (Join-Path $rootDir 'source') -File -Filter '*.cs' | Select-Object -ExpandProperty FullName
$build = Join-Path $rootDir 'work'
New-Item -ItemType Directory -Path $build -Force | Out-Null
Push-Location -LiteralPath $rootDir
try {
    foreach ($test in @('QuotaTests','DesignCheck','ThemeCheck','ThemeSheet','ThemeMenuTest','MotionCheck','AlphaCheck','CountdownCheck','DockCheck','RadarTests','IpTests','ActivityCheck','SamplingCheck','HoverCheck','PanelRefreshCheck','LoginStartCheck','AccountRefreshCheck')) {
        $exe = Join-Path $build ($test+'.exe')
        $src = Join-Path $PSScriptRoot ($test+'.cs')
        & $cc /nologo /codepage:65001 /resource:source\Art.png,LocalQuota.Art.png /resource:source\Classic.png,LocalQuota.Classic.png /target:exe /optimize+ /nowarn:0649 /platform:x64 /r:System.Runtime.Serialization.dll /r:Accessibility.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "/main:$test" "/out:$exe" @code $src
        if ($LASTEXITCODE -ne 0) { throw "Compilation error in $test" }
        & $exe
        if ($LASTEXITCODE -ne 0) { throw "Check failed in $test" }
    }
} finally {
    Pop-Location
}

