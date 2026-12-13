[CmdletBinding()]
param(
    [string]$OutDir,
    [string]$OpenCCArchive,
    [switch]$Checks
)
$ErrorActionPreference = 'Stop'
if (!$OutDir) { $OutDir = Join-Path $PSScriptRoot ('out\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')) }
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$source = Join-Path $PSScriptRoot 'src'
$assets = Join-Path $PSScriptRoot 'assets'
$compiler = Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '请安装 .NET Framework 4.8 x64。' }
$OutDir = [IO.Path]::GetFullPath($OutDir)
[void][IO.Directory]::CreateDirectory($OutDir)
$file = if ($Checks) { 'DaDa.Checks.exe' } else { 'DaDa-Windows-x64.exe' }
$out = Join-Path $OutDir $file
if (Test-Path -LiteralPath $out) { throw '文件已存在，请使用新的 -OutDir。' }
$staging = Join-Path $OutDir ('deps-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($staging)
$archive = Join-Path $staging 'OpenCC-1.4.2-windows-x64-portable.zip'
if (!$OpenCCArchive) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $url = 'https://github.com/BYVoid/OpenCC/releases/download/ver.1.4.2/OpenCC-1.4.2-windows-x64-portable.zip'
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $archive
} else {
    [IO.File]::Copy((Resolve-Path -LiteralPath $OpenCCArchive).Path,$archive,$false)
}
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne 'DAB0142FF6401219A5E556CEE215323753EEAC38752DDE4CFDDF8035746605F1') {
    throw 'OpenCC 压缩包 SHA-256 校验失败。'
}
$options = @(
    '/nologo','/platform:x64','/optimize+','/codepage:65001','/utf8output',"/out:$out",
    "/win32icon:$assets\DA.ico","/resource:$assets\DA.png,DA.png","/resource:$assets\DA.ico,DA.ico",
    "/resource:$assets\phrases.tsv,phrases.tsv","/resource:$source\Panel.xaml,Panel.xaml",
    "/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll",
    '/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',
    '/r:System.Xaml.dll','/r:System.Web.Extensions.dll'
)
foreach ($name in 'dada.lua','default.custom.yaml','luna_pinyin.custom.yaml','luna_pinyin_simp.custom.yaml','weasel.custom.yaml') {
    $options += "/resource:$PSScriptRoot\rime\$name,$name"
}
foreach ($name in 'LICENSE','THIRD_PARTY.md','licenses\OpenCC.txt','licenses\darts-clone-0.32h.txt',
         'licenses\marisa-0.3.1.txt','licenses\RapidJSON.txt','licenses\TCLAP.txt') {
    $options += "/resource:$PSScriptRoot\$name,license.$([IO.Path]::GetFileName($name))"
}
$entries = @('bin/opencc.exe','share/opencc/s2t.json','share/opencc/t2s.json',
    'share/opencc/CJK_Compatibility_Ideographs.ocd2','share/opencc/STPhrases.ocd2',
    'share/opencc/STPhrases_GeneratedFromRegionalPhrases.ocd2','share/opencc/STCharacters.ocd2',
    'share/opencc/TSPhrases.ocd2','share/opencc/TSCharactersExt.ocd2','share/opencc/TSCharacters.ocd2')
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($entry in $entries) {
        $dest = Join-Path $staging $entry
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($entry),$dest,$false)
        $options += "/resource:$dest,opencc.$entry"
    }
} finally { $zip.Dispose() }
$sources = @("$source\Native.cs","$source\Engine.cs","$source\Weasel.cs","$source\DaDa.cs","$source\Connect.cs")
if ($Checks) {
    $options += @('/target:exe','/define:CHECKS')
    $sources += "$PSScriptRoot\tests\Checks.cs"
} else { $options += '/target:winexe' }
& $compiler @options @sources
if ($LASTEXITCODE -ne 0) { throw "编译失败 $LASTEXITCODE" }
Get-Item -LiteralPath $out | Select-Object FullName,Length
