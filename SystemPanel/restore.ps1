$ErrorActionPreference = 'Stop'
$cache = Join-Path $PSScriptRoot '.packages'
New-Item -ItemType Directory -Force -Path $cache | Out-Null
$nuget = Join-Path $cache 'nuget.exe'
if (!(Test-Path $nuget)) {
    Invoke-WebRequest 'https://dist.nuget.org/win-x86-commandline/v6.14.0/nuget.exe' -UseBasicParsing -OutFile $nuget
}
if ((Get-FileHash $nuget).Hash -ne '92DBED160DDEE0F64B901E907439E021211B428E57C089ECC12FC38DCC4BD9A5') {
    throw 'NuGet CLI checksum mismatch'
}
& $nuget install LibreHardwareMonitorLib -Version 0.9.6 -Source https://api.nuget.org/v3/index.json -Framework net48 -OutputDirectory $cache -NonInteractive -Verbosity quiet
if ($LASTEXITCODE) { throw 'NuGet restore failed' }

foreach ($pkg in Get-ChildItem $cache -Directory) {
    if ($pkg.Name -eq 'LibreHardwareMonitorLib.0.9.6') { continue }
    foreach ($tfm in 'net48','net472','net462','net461','net46','net35') {
        $lib = Join-Path $pkg.FullName "lib\$tfm"
        if (Test-Path $lib) {
            Get-ChildItem $lib -Filter '*.dll' | Copy-Item -Destination $PSScriptRoot
            break
        }
    }
}
Copy-Item "$cache\LibreHardwareMonitorLib.0.9.6\runtimes\win-x64\lib\net472\LibreHardwareMonitorLib.dll" $PSScriptRoot
