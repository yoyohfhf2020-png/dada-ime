[CmdletBinding()]
param(
    [string]$OutDir,
    [string]$OpenCCArchive,
    [string]$WeaselInstaller,
    [string]$WanxiangArchive,
    [string]$NativeDir,
    [string]$NativeCache,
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
function Get-VerifiedDependency([string]$LocalPath,[string]$Url,[string]$Digest) {
    $dest = Join-Path $staging ([IO.Path]::GetFileName($Url))
    if ($LocalPath) {
        [IO.File]::Copy((Resolve-Path -LiteralPath $LocalPath).Path,$dest,$false)
    } else {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $dest
    }
    if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ne $Digest) { throw "$dest SHA-256 校验失败。" }
    return $dest
}
$archive = Get-VerifiedDependency $OpenCCArchive 'https://github.com/BYVoid/OpenCC/releases/download/ver.1.4.2/OpenCC-1.4.2-windows-x64-portable.zip' 'DAB0142FF6401219A5E556CEE215323753EEAC38752DDE4CFDDF8035746605F1'
$installer = Get-VerifiedDependency $WeaselInstaller 'https://github.com/rime/weasel/releases/download/0.17.4/weasel-0.17.4.0-installer.exe' 'cf509534a8f5f8af9c98ed7cbb8f135439f145a8cbe7e50ede42bb5b5ab45c29'
$wanxiang = Get-VerifiedDependency $WanxiangArchive 'https://github.com/amzxyz/rime-wanxiang/releases/download/v18.4.0/rime-wanxiang-lite.zip' '68c847cdf964721f25d5a541b9d077422e7e509c23136be146d50b9a65f2993b'

# Use only dictionary data. Never ship another schema's Lua or user settings.
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
# The upstream installer is a hash-pinned source of Rime data and librime.
# It is never executed or included as a second installer.
if (!$NativeDir) {
    $nativeOut = Join-Path $staging 'native'
    $nativeArgs = @('-B','-X','utf8',"$PSScriptRoot\native\build.py",'--out',$nativeOut)
    if ($NativeCache) { $nativeArgs += @('--cache',$NativeCache) }
    & python.exe @nativeArgs
    if ($LASTEXITCODE -ne 0) { throw '原生输入组件构建失败。' }
    $NativeDir = Join-Path $nativeOut 'bin'
}
$keyboard = Join-Path $staging 'keyboard'
$payload = Join-Path $staging 'DaDaKeyboard.zip'
# NSIS stores x64 and ARM files with identical names. Keep the first and verify it.
& 7z.exe x -aos -y "-o$keyboard" $installer 'rime.dll' 'data\*' | Out-Null
if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath "$keyboard\rime.dll").Hash -ne
    '2D8F1BC3737635A11D9FB1BFCA4DC9E70533633930A8A0142A81CA879C39C45B') { throw 'Rime x64 校验失败。' }
foreach ($name in 'DaDaInput.exe','DaDaTools.exe','DaDaTip32.dll','DaDaTip64.dll') {
    $inputFile = Get-Item -LiteralPath (Join-Path $NativeDir $name)
    $bytes = [IO.File]::ReadAllBytes($inputFile.FullName)
    $machine = [BitConverter]::ToUInt16($bytes,[BitConverter]::ToInt32($bytes,60)+4)
    $expected = if ($name -eq 'DaDaTip32.dll') { 0x14C } else { 0x8664 }
    if ($machine -ne $expected -or $inputFile.VersionInfo.FileVersion -ne '2.5.0.0') { throw "原生组件版本或架构错误 $name" }
    if ([Text.Encoding]::ASCII.GetString($bytes) -match 'FixtureButton|DaDaFixture' -or
        [Text.Encoding]::Unicode.GetString($bytes) -match 'DaDaFixture') { throw "禁止打包隔离测试组件 $name" }
    if ([Text.Encoding]::ASCII.GetString($bytes) -match '(?i)[a-z]:[\\/]Users[\\/]' -or
        [Text.Encoding]::Unicode.GetString($bytes) -match '(?i)[a-z]:[\\/]Users[\\/]') { throw "组件包含本机用户路径，请重新编译 $name" }
    [IO.File]::Copy($inputFile.FullName,(Join-Path $keyboard $name),$false)
}
$notice = Join-Path $keyboard 'licenses'
[void][IO.Directory]::CreateDirectory($notice)
foreach ($name in 'LICENSE','THIRD_PARTY.md','licenses\Weasel-0.17.4.txt','licenses\librime-1.13.1.txt',
         'licenses\Boost-1.84.0.txt','licenses\WTL-MS-PL.txt','licenses\Wanxiang-CC-BY-4.0.txt') {
    [IO.File]::Copy((Join-Path $PSScriptRoot $name),(Join-Path $notice ([IO.Path]::GetFileName($name))),$false)
}
$manifest = Join-Path $staging 'keyboard.sha256'
$rows = foreach ($item in (Get-ChildItem -LiteralPath $keyboard -File -Recurse | Sort-Object FullName)) {
    (Get-FileHash -LiteralPath $item.FullName).Hash.ToLowerInvariant() + '  ' + $item.FullName.Substring($keyboard.Length+1).Replace('\','/')
}
[IO.File]::WriteAllLines($manifest,[string[]]$rows,[Text.UTF8Encoding]::new($false))
[IO.Compression.ZipFile]::CreateFromDirectory($keyboard,$payload,[IO.Compression.CompressionLevel]::Optimal,$false)
$dict = Join-Path $staging 'dada_wanxiang.dict.yaml.gz'
$lua = Join-Path $staging 'dada.lua'
function Read-WanxiangTable([string]$Name) {
    $reader = [IO.StreamReader]::new($zip.GetEntry("dicts/$Name.dict.yaml").Open(),[Text.Encoding]::UTF8)
    try {
        do { $line = $reader.ReadLine() } while ($null -ne $line -and $line -ne '...')
        if ($null -eq $line) { throw "无效的万象词表 $Name" }
        return $reader.ReadToEnd()
    } finally { $reader.Dispose() }
}
$zip = [IO.Compression.ZipFile]::OpenRead($wanxiang)
try {
    $gzip = [IO.Compression.GZipStream]::new([IO.File]::Open($dict,[IO.FileMode]::CreateNew),[IO.Compression.CompressionLevel]::Optimal)
    $writer = [IO.StreamWriter]::new($gzip,[Text.UTF8Encoding]::new($false))
    try {
        $writer.NewLine = [string][char]10
        $writer.WriteLine('# 万象拼音 Lite v18.4.0 · amzxyz and contributors · CC BY 4.0')
        $writer.WriteLine('# https://github.com/amzxyz/rime-wanxiang/releases/tag/v18.4.0')
        $writer.WriteLine('# https://creativecommons.org/licenses/by/4.0/ · Seven tables merged by DaDa')
        $writer.WriteLine('---')
        $writer.WriteLine('name: dada_wanxiang')
        $writer.WriteLine('version: "18.4.0"')
        $writer.WriteLine('sort: by_weight')
        $writer.WriteLine('use_preset_vocabulary: false')
        $writer.WriteLine('...')
        foreach ($table in 'zi','jichu','cuoyin','duoyin','diming','mingren','yiren') {
            $writer.WriteLine("# $table.lite")
            $writer.WriteLine((Read-WanxiangTable "$table.lite"))
        }
    } finally { $writer.Dispose() }
    # Rank exact English matches offline. A complete pinyin spelling or a short
    # abbreviation should leave the first Chinese choices in place.
    $syllables = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($row in (Read-WanxiangTable 'zi.lite').Split([char]10)) {
        if ($row -cmatch '^[^#\t]+\t([a-z]+)(?:\t|\r?$)') { [void]$syllables.Add($Matches[1]) }
    }
    $pinyin = [regex]::new('\A(?:' + ($syllables -join '|') + ')+\z')
    $words = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    foreach ($row in (Read-WanxiangTable 'en').Split([char]10)) {
        if ($row -cmatch '^([A-Za-z]{2,})\t([A-Za-z]+)(?:\t|\r?$)' -and $Matches[1] -ieq $Matches[2]) {
            [void]$words.Add($Matches[1].ToLowerInvariant())
        }
    }
    if ($words.Count -ne 70640 -or $syllables.Count -ne 416) { throw '万象英文词表或拼音音节表校验失败。' }
    $lexicon = [Text.StringBuilder]::new()
    foreach ($word in $words) {
        $rank = if ($word.Length -le 3 -or $pinyin.IsMatch($word)) { '3' } else { '1' }
        [void]$lexicon.Append($word).Append($rank).Append([char]10)
    }
    $template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'rime\dada.lua'))
    [IO.File]::WriteAllText($lua,$template.Replace('-- DADA_ENGLISH',$lexicon.ToString()),[Text.UTF8Encoding]::new($false))
} finally { $zip.Dispose() }
$options = @(
    '/nologo','/platform:x64','/optimize+','/codepage:65001','/utf8output',"/out:$out",
    "/win32icon:$assets\DA.ico","/resource:$assets\DA.png,DA.png","/resource:$assets\DA.ico,DA.ico",
    "/resource:$assets\phrases.tsv,phrases.tsv","/resource:$source\Panel.xaml,Panel.xaml",
    "/resource:$payload,keyboard.zip","/resource:$manifest,keyboard.sha256","/resource:$dict,dada_wanxiang.dict.yaml.gz","/resource:$lua,dada.lua",
    "/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll",
    '/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',
    '/r:System.Xaml.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.IO.Compression.dll','/r:Microsoft.CSharp.dll'
)
foreach ($name in 'dada_wanxiang.schema.yaml','default.custom.yaml','luna_pinyin.custom.yaml','luna_pinyin_simp.custom.yaml','weasel.custom.yaml') {
    $options += "/resource:$PSScriptRoot\rime\$name,$name"
}
foreach ($name in 'LICENSE','THIRD_PARTY.md','licenses\OpenCC.txt','licenses\darts-clone-0.32h.txt',
         'licenses\marisa-0.3.1.txt','licenses\RapidJSON.txt','licenses\TCLAP.txt',
         'licenses\Weasel-0.17.4.txt','licenses\librime-1.13.1.txt','licenses\Boost-1.84.0.txt',
         'licenses\WTL-MS-PL.txt','licenses\Wanxiang-CC-BY-4.0.txt') {
    $options += "/resource:$PSScriptRoot\$name,license.$([IO.Path]::GetFileName($name))"
}
$entries = @('bin/opencc.exe','share/opencc/s2t.json','share/opencc/t2s.json',
    'share/opencc/CJK_Compatibility_Ideographs.ocd2','share/opencc/STPhrases.ocd2',
    'share/opencc/STPhrases_GeneratedFromRegionalPhrases.ocd2','share/opencc/STCharacters.ocd2',
    'share/opencc/TSPhrases.ocd2','share/opencc/TSCharactersExt.ocd2','share/opencc/TSCharacters.ocd2')
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($entry in $entries) {
        $dest = Join-Path $staging $entry
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($entry),$dest,$false)
        $options += "/resource:$dest,opencc.$entry"
    }
} finally { $zip.Dispose() }
$sources = @("$source\Native.cs","$source\Engine.cs","$source\Api.cs","$source\ApiPage.cs","$source\Weasel.cs",
    "$source\Keyboard.cs","$source\Registration.cs","$source\Setup.cs","$source\InputTools.cs","$source\DaDa.cs","$source\Connect.cs")
if ($Checks) {
    $options += @('/target:exe','/define:CHECKS')
    $sources += @("$PSScriptRoot\tests\Checks.cs","$PSScriptRoot\tests\ApiChecks.cs","$PSScriptRoot\tests\SetupChecks.cs")
} else { $options += '/target:winexe' }
& $compiler @options @sources
if ($LASTEXITCODE -ne 0) { throw "编译失败 $LASTEXITCODE" }
Get-Item -LiteralPath $out | Select-Object FullName,Length
