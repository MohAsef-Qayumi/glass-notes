# Builds GlassNotes.exe with the C# compiler that ships with Windows (no SDK needed).
$ErrorActionPreference = 'Stop'
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$out = Join-Path $PSScriptRoot 'GlassNotes.exe'
$src = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { $_.FullName }

& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$out" `
    "/reference:$wpf\PresentationFramework.dll" "/reference:$wpf\PresentationCore.dll" `
    "/reference:$wpf\WindowsBase.dll" "/reference:$fw\System.Xaml.dll" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll `
    /reference:System.Core.dll `
    "/win32icon:$PSScriptRoot\assets\glassnotes.ico" "/resource:$PSScriptRoot\assets\logo-128.png,GlassNotes.logo.png" `
    $src
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
"Built: $out  ($([math]::Round((Get-Item $out).Length / 1KB)) KB)"
