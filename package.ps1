$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet restore DeepDelver/DeepDelver.csproj --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Locked restore failed' }
    dotnet build DeepDelver/DeepDelver.csproj --no-restore -c Release --no-incremental -warnaserror
    if ($LASTEXITCODE -ne 0) { throw 'Release build failed' }
    dotnet run --project Tests/Tests.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }

    $build = Join-Path $PSScriptRoot 'DeepDelver/bin/Release'
    $manifest = Get-Content -LiteralPath (Join-Path $build 'DeepDelver.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $version = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $build 'DeepDelver.dll')).Version.ToString()
    if ($manifest.AssemblyVersion -ne $version -or $manifest.Author -ne 'Roxyz0501' -or
        $manifest.InternalName -ne 'DeepDelver' -or $manifest.DalamudApiLevel -ne 15 -or
        $manifest.RepoUrl -ne 'https://github.com/Roxyz0501/DeepDelver' -or
        $manifest.IconUrl -ne 'https://raw.githubusercontent.com/Roxyz0501/DeepDelver/main/DeepDelver/images/icon.png' -or
        $manifest.LoadRequiredState -ne 1 -or !$manifest.LoadSync) { throw 'Manifest mismatch' }
    $source = Get-Content -LiteralPath 'DeepDelver/DeepDelver.json' -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($key in @('InternalName', 'AssemblyVersion', 'Punchline', 'Description')) {
        if ([string]::IsNullOrWhiteSpace($source.$key) -or $source.$key -cne $manifest.$key) {
            throw "Source and Release manifests differ for $key"
        }
    }
    if ($source.Punchline -notmatch ' / ' -or $source.Description -cnotmatch '(?s)^できること　.+\n主な操作　.+\n主なコマンド　.+\n\nFeatures — .+\nHow to use — .+\nCommands — .+') {
        throw 'Missing Japanese or English listing section'
    }
    $files = @('DeepDelver.dll', 'DeepDelver.json', 'LICENSE', 'images/icon.png')
    $out = New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'artifacts')
    $path = Join-Path $out.FullName ("DeepDelver-" + $version + ".zip")
    $pending = Join-Path $out.FullName ([Guid]::NewGuid().ToString('N') + '.zip')
    $zip = [IO.Compression.ZipFile]::Open($pending,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $files) {
            $entry = $zip.CreateEntry($name)
            $entry.LastWriteTime = [DateTimeOffset]::new(2026,12,27,0,0,0,[TimeSpan]::Zero)
            $stream = $entry.Open()
            try { $stream.Write([IO.File]::ReadAllBytes((Join-Path $build $name))) }
            finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    $zip = [IO.Compression.ZipFile]::OpenRead($pending)
    try {
        if ($zip.Entries.Count -ne $files.Length) { throw 'Unexpected ZIP content' }
        foreach ($name in $files) {
            $entry = $zip.GetEntry($name)
            $fromZip = $entry.Open()
            try { $hash = (Get-FileHash -InputStream $fromZip -Algorithm SHA256).Hash }
            finally { $fromZip.Dispose() }
            if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $build $name) -Algorithm SHA256).Hash) {
                throw "Package checksum mismatch for $name"
            }
        }
    } finally { $zip.Dispose() }
    Move-Item -LiteralPath $pending -Destination $path -Force
    Get-Item -LiteralPath $path | Select-Object Name, Length | Format-List
    Get-FileHash -LiteralPath $path -Algorithm SHA256 | Format-List
} finally { Pop-Location }
