param([switch]$Test)
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$meta = "$env:WINDIR\System32\WinMetadata"
$refs = @("$fx\WPF\PresentationFramework.dll","$fx\WPF\PresentationCore.dll","$fx\System.Xaml.dll","$fx\Microsoft.CSharp.dll","$fx\System.Runtime.WindowsRuntime.dll","$fx\WPF\UIAutomationClient.dll","$fx\WPF\UIAutomationTypes.dll","$fx\WPF\WindowsBase.dll","$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll","$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime.InteropServices.WindowsRuntime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.InteropServices.WindowsRuntime.dll","$meta\Windows.Foundation.winmd","$meta\Windows.Media.winmd","$meta\Windows.Graphics.winmd","$meta\Windows.Storage.winmd","$meta\Windows.Globalization.winmd")
if($Test){
    $out=Join-Path $PSScriptRoot 'build'
    New-Item -ItemType Directory -Force $out | Out-Null
    & "$fx\csc.exe" /nologo /utf8output /target:exe /platform:x64 /optimize+ /codepage:65001 "/reference:$($refs -join ',')" /main:Practice.WindowSelectionTests /out:"$out\WindowSelectionTests.exe" "$PSScriptRoot\Practice.cs" "$PSScriptRoot\..\tests\WindowSelection.cs"
    if($LASTEXITCODE -ne 0){throw "Test compilation failed"}
    & "$out\WindowSelectionTests.exe"
    if($LASTEXITCODE -ne 0){throw "Window selection test failed"}
    return
}
& "$fx\csc.exe" /nologo /utf8output /target:winexe /platform:x64 /optimize+ /codepage:65001 "/reference:$($refs -join ',')"  /win32icon:"$PSScriptRoot\practice.ico"  /out:"$PSScriptRoot\Practice.exe" "$PSScriptRoot\Practice.cs"
if($LASTEXITCODE -ne 0){throw "Compilation failed"}
