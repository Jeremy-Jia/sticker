#Requires -Version 7.0
param([string]$Output = "$PSScriptRoot/dist/DeskNotes.exe")

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'DeskNotes must be built on Windows.' }
$source = Join-Path $PSScriptRoot 'src'
$cache = Join-Path $PSScriptRoot '.build'
$thirdParty = Join-Path $PSScriptRoot 'third-party'
$framework = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319"
$libraries = @('WindowsBase', 'PresentationCore', 'PresentationFramework', 'System.Xaml', 'System.Runtime.Serialization',
    'System.Windows.Forms', 'System.Drawing', 'UIAutomationTypes', 'System.Xml')
$destination = [IO.Path]::GetFullPath($Output, (Get-Location).ProviderPath)
[void][IO.Directory]::CreateDirectory($cache)
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))

$manifest = Import-PowerShellDataFile "$PSScriptRoot/scripts/packages.psd1"
$compiler = $null
$assemblyArguments = foreach ($package in $manifest.Packages) {
    $key = "$($package.Id).$($package.Version)"
    $archive = Join-Path $cache "$key.zip"
    $expanded = Join-Path $cache $key
    $entry = if ($package.Compiler) { Join-Path $expanded $package.Compiler }
        else { Join-Path $expanded "lib/net462/$($package.Assembly)" }
    if (!(Test-Path -LiteralPath $entry)) {
        if (!(Test-Path -LiteralPath $archive)) {
            $url = "https://api.nuget.org/v3-flatcontainer/$($package.Id)/$($package.Version)/$key.nupkg"
            Write-Host "Restoring $key"
            Invoke-WebRequest -Uri $url -OutFile $archive
        }
        $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
        if ($hash -ne $package.Sha256) {
            throw "Checksum mismatch for $key. Remove the cached archive $archive before retrying."
        }
        Expand-Archive -LiteralPath $archive -DestinationPath $expanded -Force
    }
    if ($package.Compiler) { $compiler = $entry }
    else {
        "/resource:$entry,Deps.$($package.Assembly)"
        "/reference:$entry"
    }
}

$icon = Join-Path $cache 'DeskNotes.ico'
$license = Join-Path $cache 'Licenses.txt'
& "$PSScriptRoot/scripts/make-icon.ps1" $icon
$libraryNames = $manifest.Packages | Where-Object { $_.Assembly -and $_.Id -ne 'markdig' } |
    ForEach-Object { "$($_.Id) $($_.Version)" }
$markdigVersion = ($manifest.Packages | Where-Object Id -eq 'markdig').Version
$licenseText = @(
    "Markdig $markdigVersion",
    (Get-Content -LiteralPath "$thirdParty/Markdig-LICENSE.txt" -Raw),
    ($libraryNames -join ', '),
    (Get-Content -LiteralPath "$thirdParty/dotnet-LICENSE.txt" -Raw),
    (Get-Content -LiteralPath "$thirdParty/dotnet-NOTICES.txt" -Raw)
) -join "`r`n`r`n"
[IO.File]::WriteAllText($license, $licenseText, [Text.UTF8Encoding]::new($false))

$compileArguments = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/deterministic+', '/codepage:65001',
    "/out:$destination", "/win32icon:$icon", "/win32manifest:$source/DeskNotes.manifest", "/pathmap:$PSScriptRoot=/_/sticker",
    "/resource:$icon,DeskNotes.Icon", "/resource:$license,DeskNotes.Licenses", "/lib:$framework,$framework/WPF")
$compileArguments += $libraries | ForEach-Object { "/reference:$_.dll" }
$compileArguments += $assemblyArguments
$compileArguments += (Get-ChildItem -LiteralPath $source -Filter '*.cs' | Sort-Object Name).FullName
& $compiler @compileArguments
if ($LASTEXITCODE -ne 0) { throw "DeskNotes compilation failed with exit code $LASTEXITCODE." }
$assemblyName = [Reflection.AssemblyName]::GetAssemblyName($destination)
Write-Host "Built $destination ($($assemblyName.Version))"
