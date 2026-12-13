$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$s=(Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamPath
$m="$s/steamapps/common/OxygenNotIncluded/OxygenNotIncluded_Data/Managed"
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs=@('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','Assembly-CSharp.dll','Assembly-CSharp-firstpass.dll','0Harmony.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.UI.dll')|ForEach-Object {"/reference:$(Join-Path $m $_)"}
New-Item -ItemType Directory -Force package\MaterialAccessControl | Out-Null
& $csc (@('/nologo','/noconfig','/target:library','/optimize+','/nostdlib+','/langversion:5','/codepage:65001','/out:package\MaterialAccessControl\MaterialAccessControlDiagnostics.dll')+$refs+@('src\DiagnosticDoor.cs','src\Diagnostic.cs','src\GuidedSearch.cs','src\MovementTrace.cs','src\Enforcement.cs','src\TransferPolicy.cs','src\PickupProtection.cs','src\Preflight.cs','src\PreflightPolicy.cs','src\RetryPolicy.cs','src\RetryFeedback.cs','src\PickupRouteCheck.cs','src\PickupState.cs','src\CandidateCache.cs','src\TransportGraph.cs','src\GateGeometry.cs','src\Policy.cs'))
if($LASTEXITCODE -ne 0){throw 'compile failed'}
Get-FileHash package\MaterialAccessControl\MaterialAccessControlDiagnostics.dll

Copy-Item mod\*.yaml package\MaterialAccessControl\ -Force