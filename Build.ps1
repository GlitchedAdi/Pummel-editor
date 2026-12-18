param(
    [Parameter(Mandatory)]
    [string]$GameDirectory,
    # Adds the developer self-test (src\PartyCameraFix\SelfTest.cs). Do not ship these builds.
    [switch]$SelfTest
)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GameDirectory).Path
$managed = Join-Path $game 'PummelParty_Data\Managed'
$loader = Join-Path $game 'MelonLoader\net35'
$userLibs = Join-Path $game 'UserLibs'
$output = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force $output | Out-Null

$sdk = @(dotnet --list-sdks | Select-Object -Last 1)[0]
if ($sdk -notmatch '^([^ ]+) \[(.+)\]$') { throw 'Install a .NET SDK to build the mods.' }
$compiler = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"

$modSource = Join-Path $PSScriptRoot 'src\SchummelPartie'
$project = [xml](Get-Content (Join-Path $modSource 'SchummelPartie.csproj') -Raw)
$references = foreach ($reference in $project.Project.ItemGroup.Reference.Include) {
    if (!$reference) { continue }
    $name = $reference.Split(',')[0] + '.dll'
    foreach ($directory in $loader, $userLibs, $managed) {
        $dependency = Join-Path $directory $name
        if (Test-Path -LiteralPath $dependency) { "/r:$dependency"; break }
    }
}
$baseReferences = @("/r:$managed\mscorlib.dll", "/r:$managed\netstandard.dll", "/r:$managed\System.dll", "/r:$managed\System.Core.dll")
$modFiles = (Get-ChildItem $modSource -Recurse -Filter '*.cs' -File).FullName
$modDll = Join-Path $output 'SchummelPartie.dll'
dotnet $compiler /nologo /langversion:latest /target:library "/out:$modDll" $baseReferences $references $modFiles
if ($LASTEXITCODE) { throw 'SchummelPartie build failed.' }

$cameraReferences = @(
    "/r:$loader\MelonLoader.dll", "/r:$loader\0Harmony.dll", "/r:$modDll",
    "/r:$managed\Assembly-CSharp.dll", "/r:$managed\UnityEngine.dll", "/r:$managed\Newtonsoft.Json.dll",
    "/r:$userLibs\UrGUI.dll"
)
foreach ($module in 'CoreModule','InputLegacyModule','IMGUIModule','PhysicsModule','AIModule','TextRenderingModule','ScreenCaptureModule') {
    $cameraReferences += "/r:$managed\UnityEngine.$module.dll"
}
$cameraFiles = (Get-ChildItem (Join-Path $PSScriptRoot 'src\PartyCameraFix') -Recurse -Filter '*.cs' -File | Where-Object { $SelfTest -or $_.Name -ne 'SelfTest.cs' }).FullName
$cameraDll = Join-Path $output 'ZZ_PartyCameraFix.dll'
dotnet $compiler /nologo /langversion:latest /target:library "/out:$cameraDll" $baseReferences $cameraReferences $cameraFiles
if ($LASTEXITCODE) { throw 'Companion mod build failed.' }
