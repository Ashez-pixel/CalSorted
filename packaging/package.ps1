# Run after dotnet publish src/CalSorted.csproj -c Release -o build -p:DebugType=None
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$version=(Get-Content -LiteralPath (Join-Path $root 'package.json') -Raw|ConvertFrom-Json).version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
$name="CalSorted-v$version-win-x64"
$dest=Join-Path $root "out\$name"
if(Test-Path -LiteralPath $dest){throw "Use a clean output directory: $dest"}
$versionBuilt=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'build\CalSorted.dll')).ProductVersion
if($versionBuilt.Split('+')[0] -ne $version){throw 'Rebuild before packaging'}
foreach($item in @('build','docs')){
 New-Item -Path (Join-Path $dest $item) -ItemType Directory -Force|Out-Null
}
foreach($item in @('CalSorted.exe','CalSorted.dll','CalSorted.deps.json','CalSorted.runtimeconfig.json','CalSorted.ico','reader.cjs','unattended.cjs','local-auth-store.cjs','login.cjs','vault.cjs')){
 Copy-Item -LiteralPath (Join-Path $root "build\$item") -Destination (Join-Path $dest 'build')
}
foreach($item in @('package.json','package-lock.json','README.md','LICENSE','docs\review.png','docs\edit.png','docs\calsorted.png','docs\strategy.png','docs\interaction.md')){
 Copy-Item -LiteralPath (Join-Path $root $item) -Destination (Join-Path $dest $item)
}
foreach($item in @('start.cmd','demo.cmd')){
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot $item) -Destination $dest
}
Compress-Archive -LiteralPath $dest -DestinationPath "$dest.zip"
Get-FileHash -LiteralPath "$dest.zip" -Algorithm SHA256
