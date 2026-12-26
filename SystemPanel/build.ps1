param([switch]$Diagnostics)
$define = if ($Diagnostics) { "/define:DIAGNOSTICS" } else { "/define:RELEASE" }
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!(Test-Path .\LibreHardwareMonitorLib.dll)) { & .\restore.ps1 }
    $net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    & "$net\csc.exe" $define /nologo /target:winexe /platform:x64 /optimize+ /win32manifest:app.manifest /out:SystemPanel.exe /lib:"$net\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Management.dll,System.Windows.Forms.dll,System.Drawing.dll,LibreHardwareMonitorLib.dll MainWindow.cs Services.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
} finally { Pop-Location }
