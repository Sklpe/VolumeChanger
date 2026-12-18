#Requires -Version 7.0
param([string]$RuntimeInstaller)

$ErrorActionPreference = 'Stop'
if ($RuntimeInstaller) {
    $installer = Get-Item -LiteralPath $RuntimeInstaller
    $signature = Get-AuthenticodeSignature -LiteralPath $installer.FullName
    if ($installer.Name -notmatch '^windowsdesktop-runtime-10\.0\.\d+-win-x64\.exe$' -or
        $signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
        throw 'Expected a signed Microsoft .NET 10 Desktop Runtime installer for Windows x64.'
    }
}

Push-Location $PSScriptRoot
try {
    $version = ([xml](Get-Content -Raw Directory.Build.props)).Project.PropertyGroup.Version
    $name = "VolumeChanger-$version-win-x64"
    $stage = New-Item -ItemType Directory -Force -Path 'dist/Windows'
    foreach ($project in 'UI', 'Cmd') {
        dotnet publish $project -c Release -r win-x64 -o $stage.FullName `
            -p:SelfContained=false -p:PublishSingleFile=true -p:DebugType=none -p:ContinuousIntegrationBuild=true
        if ($LASTEXITCODE -ne 0) { throw "Publish failed for $project" }
    }
    # Keep unrelated local files out of the release, even on repeated builds.
    $files = 'VolumeChanger.exe', 'VolumeChanger.CMD.exe' | ForEach-Object { Join-Path $stage.FullName $_ }
    $files += 'README.md', 'README.ru.md', 'THIRD-PARTY-NOTICES.txt', 'QUICKSTART.md'
    $archives = @("dist/$name.zip")
    Compress-Archive -LiteralPath $files -DestinationPath $archives[0] -Force
    if ($RuntimeInstaller) {
        $archives += "dist/$name-with-runtime.zip"
        Compress-Archive -LiteralPath ($files + $installer.FullName) -DestinationPath $archives[1] -Force
    }
    foreach ($path in $archives) {
        $zip = [IO.Compression.ZipFile]::Open((Resolve-Path $path).Path, 'Update')
        try {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, (Resolve-Path 'docs/mixer.png').Path, 'docs/mixer.png') | Out-Null
        } finally { $zip.Dispose() }
    }
    Get-FileHash -LiteralPath $archives -Algorithm SHA256 | ForEach-Object {
        '{0}  {1}' -f $_.Hash.ToLowerInvariant(), (Split-Path $_.Path -Leaf)
    } | Set-Content -Encoding ascii -Path 'dist/SHA256SUMS.txt'
}
finally {
    Pop-Location
}
