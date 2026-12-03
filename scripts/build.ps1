param([string]$Dotnet='dotnet',[string]$Makensis='makensis')
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1';$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$root=Split-Path $PSScriptRoot -Parent
$project=Join-Path $root 'src\FlydigiKeyMapper.csproj'
$metadata=([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup
$version=$metadata.Version
$app=Join-Path $root 'artifacts\app';$dep=Join-Path $root 'artifacts\dependencies'
New-Item -ItemType Directory $app,$dep -Force | Out-Null
function Download([string[]]$Urls,[string]$Path,[string]$Hash){
 if((Test-Path $Path)-and (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $Hash){return}
 foreach($url in $Urls){try{Invoke-WebRequest $url -OutFile $Path;if((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $Hash){return}}catch{Write-Warning $_}}
 throw "Could not download a verified dependency: $Path"
}
Download @('https://github.com/desowin/usbpcap/releases/download/1.5.4.0/USBPcapSetup-1.5.4.0.exe') (Join-Path $dep 'USBPcapSetup-1.5.4.0.exe') '87A7EDF9BBBCF07B5F4373D9A192A6770D2FF3ADD7AA1E276E82E38582CCB622'
$sourceArchive=Join-Path $root 'third-party\usbpcap-src-incl-pdb-1.5.4.0.7z'
if((Get-FileHash -LiteralPath $sourceArchive -Algorithm SHA256).Hash -ne '3A66CF03425F5860FF8ACD64D11CC0BB50669C7F449754F47788011259A5B15E'){throw 'USBPcap source hash mismatch'}
Copy-Item -LiteralPath $sourceArchive -Destination $dep -Force
if((Get-AuthenticodeSignature (Join-Path $dep 'USBPcapSetup-1.5.4.0.exe')).Status -ne 'Valid'){throw 'USBPcap signature verification failed'}
$seven=(Get-Command 7z.exe -ErrorAction SilentlyContinue).Source;if(-not$seven){$seven=Join-Path $env:ProgramFiles '7-Zip\7z.exe'}
& $seven e (Join-Path $dep 'usbpcap-src-incl-pdb-1.5.4.0.7z') 'usbpcap\nsis\bsd-2clause.txt' 'usbpcap\nsis\gpl-2.0.txt' ('-o'+$dep) -y | Out-Null
if($LASTEXITCODE -ne 0){throw 'USBPcap license extraction failed'}
((Get-Content (Join-Path $dep 'bsd-2clause.txt') -Raw)+"`r`n"+(Get-Content (Join-Path $dep 'gpl-2.0.txt') -Raw)) | Set-Content (Join-Path $dep 'USBPcap-LICENSES.txt')
& $Dotnet run --project (Join-Path $root 'tests\Tests.csproj') -c Release;if($LASTEXITCODE -ne 0){throw 'Tests failed'}
& $Dotnet publish $project -c Release -o $app;if($LASTEXITCODE -ne 0){throw 'Publish failed'}
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vcvars=if($vs){Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'}else{(Get-Item "$env:ProgramFiles\Microsoft Visual Studio\*\*\VC\Auxiliary\Build\vcvars64.bat" -ErrorAction SilentlyContinue | Select-Object -First 1).FullName}
if(-not$vcvars){throw 'MSVC C++ tools and Windows SDK are required'}
$gameInputVersion='4.1.315'
$packages=Join-Path $dep 'packages'
& nuget install Microsoft.GameInput -Version $gameInputVersion -OutputDirectory $packages -NonInteractive -Source 'https://api.nuget.org/v3/index.json'
if($LASTEXITCODE -ne 0){throw 'Microsoft.GameInput restore failed'}
$package=Join-Path $packages "Microsoft.GameInput.$gameInputVersion"
$header=Get-ChildItem $package -Recurse -File -Filter GameInput.h | Select-Object -First 1
$gameInputLib=Get-ChildItem $package -Recurse -File -Filter GameInput.lib | Where-Object {$_.DirectoryName -match '[\\/](x64|amd64)([\\/]|$)'} | Select-Object -First 1
$redist=Get-ChildItem $package -Recurse -File -Filter GameInputRedist.msi | Select-Object -First 1
if(!$header -or !$gameInputLib -or !$redist){throw 'GameInput headers, x64 library or redistributable missing'}
$signature=Get-AuthenticodeSignature -LiteralPath $redist.FullName
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation'){throw 'GameInput redistributable signature failed verification'}
Copy-Item -LiteralPath $redist.FullName -Destination (Join-Path $dep 'GameInputRedist.msi') -Force
$native=Join-Path $root 'artifacts\build-native.cmd'
@"
@call "$vcvars" >nul
cl /nologo /LD /MT /EHsc /std:c++17 "$root\src\VendorBridge.cpp" "$root\src\UsbDiscovery.cpp" /Fe:"$app\VendorBridge.dll" /Fo:"$root\artifacts\\" /link windowsapp.lib user32.lib bcrypt.lib
@if errorlevel 1 exit /b 1
cl /nologo /LD /MT /EHsc /std:c++17 /I"$($header.DirectoryName)" "$root\src\DirectGameInput.cpp" /Fe:"$app\DirectGameInput.dll" /Fo:"$root\artifacts\\" /link windowsapp.lib user32.lib "$($gameInputLib.FullName)"
"@ | Set-Content -LiteralPath $native -Encoding ascii
& cmd.exe /c $native;if($LASTEXITCODE -ne 0){throw 'Native build failed'}
$selfTest=Start-Process -FilePath (Join-Path $app 'FlydigiKeyMapper.exe') -ArgumentList '--self-test' -Wait -PassThru
if($selfTest.ExitCode -ne 0){throw "Mapper self-test failed: $($selfTest.ExitCode)"}
# Copy runtime licensing from the exact restored NuGet runtime packs.
$nuget=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $env:USERPROFILE '.nuget\packages'}
$assets=Get-Content (Join-Path $root 'src\obj\project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
$runtimePacks=@($assets.project.frameworks.Values | ForEach-Object { $_.downloadDependencies } | Where-Object {$_.name -match '^Microsoft\.(NETCore|WindowsDesktop)\.App\.Runtime\.win-x64$'})
foreach($entry in $runtimePacks){
 $package=$entry.name.ToLowerInvariant();$packageVersion=([regex]::Match($entry.version,'\d+\.\d+\.\d+')).Value
 $packageRoot=Join-Path $nuget "$package/$packageVersion"
 $licenses=@(Get-ChildItem -LiteralPath $packageRoot -File | Where-Object {$_.Name -match '^LICENSE|^THIRD-PARTY-NOTICES'})
 if($licenses.Count -eq 0){throw "Missing runtime licenses: $package"}
 foreach($license in $licenses){Copy-Item -LiteralPath $license.FullName -Destination (Join-Path $app ($package+'-'+$license.Name)) -Force}
}
if($runtimePacks.Count -ne 2){throw 'Expected both core and desktop runtime licenses'}
# Generate an exact uninstall manifest; never recursively delete the installation directory.
$files=Get-ChildItem -LiteralPath $app -File -Recurse | Where-Object {$_.FullName -notmatch '[\\/]VendorRuntimeCache[\\/]' -and $_.Extension -notin '.pdb','.lib','.exp' -and $_.Name -ne 'settings.json' -and $_.Name -notlike '*-preview.png'}
$remove=@($files | ForEach-Object {'Delete "$INSTDIR\'+[IO.Path]::GetRelativePath($app,$_.FullName)+'"'})
$remove+=@(Get-ChildItem -LiteralPath $app -Directory -Recurse | Sort-Object {$_.FullName.Length} -Descending | ForEach-Object {'RMDir "$INSTDIR\'+[IO.Path]::GetRelativePath($app,$_.FullName)+'"'})
$remove | Set-Content (Join-Path $root 'installer\uninstall-files.nsh')
& $Makensis '/WX' ('/DVERSION='+$version) ('/DPRODUCT_VERSION='+$metadata.FileVersion) (Join-Path $root 'installer\setup.nsi');if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
$artifacts=Join-Path $root 'artifacts'
Copy-Item (Join-Path $dep 'usbpcap-src-incl-pdb-1.5.4.0.7z') $artifacts -Force
Copy-Item (Join-Path $dep 'USBPcap-LICENSES.txt') $artifacts -Force
$release=@(Get-Item (Join-Path $artifacts "FlydigiKeyMapper-Setup-$version-x64.exe"), (Join-Path $artifacts 'usbpcap-src-incl-pdb-1.5.4.0.7z'), (Join-Path $artifacts 'USBPcap-LICENSES.txt'))
$release | ForEach-Object {((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())+'  '+$_.Name} | Set-Content (Join-Path $artifacts 'SHA256SUMS.txt')
Write-Host "Release $version built in $artifacts"






