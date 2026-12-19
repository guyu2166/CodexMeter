$ErrorActionPreference='Stop'
$cc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$homeDir=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $homeDir 'CodexMeter.exe'
Push-Location -LiteralPath $PSScriptRoot
try{
  $argsList=@('/nologo','/codepage:65001','/optimize+','/target:winexe','/platform:x64','/nowarn:0649','/win32manifest:app.manifest','/resource:Bears.jpg,LocalQuota.Bears.jpg','/resource:Puppies.png,LocalQuota.Puppies.png','/r:System.Runtime.Serialization.dll','/r:Accessibility.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll',"/out:$exe")
  if(Test-Path -LiteralPath 'meter.ico'){$argsList+='/win32icon:meter.ico'}
  & $cc @argsList 'Program.cs' 'Shell.cs' 'Quota.cs' 'Meter.cs' 'Appearance.cs' 'Themes.cs' 'Portrait.cs' 'AnimePack.cs' 'Gallery.cs' 'Motion.cs' 'ActivityMeter.cs' 'LocalActivity.cs' 'UsageSampler.cs' 'UsageWeek.cs' 'UsagePanel.cs' 'IpData.cs' 'IpRegionHistory.cs' 'RadarData.cs' 'ResetData.cs' 'ResetPanel.cs' 'Sampling.cs' 'HoverPanel.cs' 'AccountRefresh.cs' 'LoginStart.cs'
  if($LASTEXITCODE -ne 0){throw 'Build failed'}
}finally{Pop-Location}
