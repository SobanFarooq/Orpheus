# Build a self-contained Windows x64 installer and a portable ZIP.
[CmdletBinding()]
param([string]$Compiler)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $root
try {
    if (Test-Path '.tools/dotnet/dotnet.exe') {
        $env:DOTNET_ROOT = Join-Path $root '.tools/dotnet'
        $env:Path = "$env:DOTNET_ROOT;$env:Path"
    }
    if (!$Compiler) {
        $Compiler = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source) |
            Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
    }
    if (!$Compiler) { throw 'Install Inno Setup 6 or supply -Compiler with the path to ISCC.exe.' }
    $version = ([xml](Get-Content 'src/Orpheus.App/Orpheus.App.csproj' -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a three-part version.' }
    $helper = Join-Path $root '.tools/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe'
    $helperHash = '3256173F3F8BFFD7DF12227C68ADF68025EDB1832273A9530688A7BB1ED8EDEC'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (!(Test-Path -LiteralPath $helper)) {
        New-Item -ItemType Directory -Path (Split-Path $helper) -Force | Out-Null
        $wheel = Join-Path $root '.tools/imageio_ffmpeg-0.8.2-win64.whl'
        $uri = 'https://files.pythonhosted.org/packages/d9/07/73b19acba7237928a8199c5526d9370b842bf51db457c4cbe835d7d2b9cd/imageio_ffmpeg-0.8.2-py3-none-win_amd64.whl'
        Invoke-WebRequest -UseBasicParsing -Uri $uri -OutFile $wheel
        if ((Get-FileHash $wheel).Hash -ne 'C5D528E1DAA9C17C71D7A600C31E1A0983CA739A20DD014159B2B7431B0B1EA7') { throw 'Unexpected FFmpeg wheel.' }
        $archive = [IO.Compression.ZipFile]::OpenRead($wheel)
        try {
            $entry = $archive.GetEntry('imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe')
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $helper)
        } finally { $archive.Dispose() }
        Remove-Item -LiteralPath $wheel
    }
    if ((Get-FileHash $helper).Hash -ne $helperHash) { throw 'Unexpected FFmpeg executable.' }
    dotnet restore Orpheus.slnx --locked-mode
    if ($LASTEXITCODE) { throw 'Restore failed.' }
    dotnet test tests/Orpheus.Tests -c Release --no-restore
    if ($LASTEXITCODE) { throw 'Tests failed.' }

    # A unique empty staging folder prevents old files or personal music from entering a release.
    $output = Join-Path $root 'artifacts/release'
    $stage = Join-Path $root ('artifacts/stage-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    New-Item -ItemType Directory -Path $stage | Out-Null
    dotnet publish src/Orpheus.App -c Release -r win-x64 --self-contained true --no-restore -p:PublicRelease=true -p:DebugType=None -p:DebugSymbols=false -o $stage
    if ($LASTEXITCODE) { throw 'Publish failed.' }
    foreach ($file in 'Orpheus.exe','libvlc/win-x64/libvlc.dll','tools/ffmpeg.exe','tools/FFmpeg-GPL.txt','licenses/LGPL-2.1.txt','THIRD-PARTY-NOTICES.md') {
        if (!(Test-Path -LiteralPath (Join-Path $stage $file))) { throw "Missing $file" }
    }
    if (Get-ChildItem -LiteralPath $stage -Recurse -Force -File | Where-Object { $_.Extension -in '.mp3','.pdb','.db','.sqlite','.bin','.gif' }) {
        throw "Unexpected file in $stage. Inspect the staging folder."
    }
    Copy-Item -LiteralPath 'README.md' -Destination $stage
    & $Compiler /Qp "/DAppVersion=$version" "/DPayload=$stage" 'packaging/Orpheus.iss'
    if ($LASTEXITCODE) { throw 'Setup compiler failed.' }
    $installer = Join-Path $output "Orpheus-Setup-$version-x64.exe"
    $zip = Join-Path $output "Orpheus-Portable-$version-x64.zip"
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
    Get-FileHash -LiteralPath $installer,$zip -Algorithm SHA256 | ForEach-Object {
        "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))"
    } | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding Ascii
    Write-Host "Packages in $output"
    Write-Host "Unpacked test build in $stage"
} finally { Pop-Location }
