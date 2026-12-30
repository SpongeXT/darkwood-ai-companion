# Run with PowerShell 7 on Windows. Does not deploy or load the game.
param(
    [Parameter(Mandatory)][string]$Repo,
    [Parameter(Mandatory)][string]$GameDir
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Repo).Path
$proj=Join-Path $root 'DarkwoodAICompanion'
$game=(Resolve-Path -LiteralPath $GameDir).Path
$buildFile=Join-Path $root 'build.sh'
$dest=Join-Path $PSScriptRoot 'out'
New-Item -Path $dest -ItemType Directory -Force | Out-Null
$core = "$game\BepInEx\core"
$managed = "$game\Darkwood_Data\Managed"
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"

function Invoke-ReviewBuild([string]$Name, [switch]$VoiceTests, [switch]$WithTests) {
    $refs = [System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
    $trees = [System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
    $parseOpts = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::CSharp9)
    $build = Get-Content -LiteralPath $buildFile -Raw -Encoding utf8
    foreach ($match in [regex]::Matches($build, '-r:"\$(FW|CORE|MANAGED)/([^"]+)"')) {
      if ($VoiceTests -and $match.Groups[1].Value -ne 'FW') {continue}
      $dir = Get-Variable -Name $match.Groups[1].Value -ValueOnly
      $file = Join-Path $dir $match.Groups[2].Value
      if (-not (Test-Path -LiteralPath $file)) {throw ('missing reference '+ $match.Groups[2].Value)}
      $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file))
    }
    $srcs = @(Get-ChildItem -LiteralPath $proj -Filter *.cs -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' })
    if ($VoiceTests) { $srcs = @(Get-Item -LiteralPath "$proj\Voice\VoiceChat.cs") }
    $kind = [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
    $ext = 'dll'
    if ($WithTests -or $VoiceTests) {
      $testName=if($VoiceTests){'VoiceTests.cs'}else{'BehaviorTests.cs'}
      $srcs += Get-Item -LiteralPath "$PSScriptRoot\$testName"; $kind = [Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication; $ext = 'exe' }
    foreach ($file in $srcs) {
      $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName),$parseOpts,$file.Name))
    }
    $opts = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new($kind).WithAssemblyIdentityComparer([Microsoft.CodeAnalysis.DesktopAssemblyIdentityComparer]::Default).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
    $comp = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($Name, $trees, $refs, $opts)
    $ms=[System.IO.MemoryStream]::new()
    $res=$comp.Emit($ms)
    $errors=@($res.Diagnostics | Where-Object Severity -eq Error)
    $warnings=@($res.Diagnostics | Where-Object Severity -eq Warning)
    Write-Output "$Name files=$($trees.Count) references=$($refs.Count) success=$($res.Success) errors=$($errors.Count) warnings=$($warnings.Count)"
    $errors | Select-Object -First 8 | ForEach-Object { $_.ToString() }
    if (-not $res.Success) {throw 'compile failed'}
    $filePath=Join-Path $dest "$Name.$ext"
    [IO.File]::WriteAllBytes($filePath,$ms.ToArray())
    $ms.Dispose()
    if ($ext -eq 'exe') {
        & $filePath
        if ($LASTEXITCODE -ne 0) {throw "$Name failed"}
    }
}
$previous=$env:GAME_DIR
try {
    $env:GAME_DIR=$game
    Invoke-ReviewBuild -Name ReviewPlugin
    Invoke-ReviewBuild -Name BehaviorTests -WithTests
    Invoke-ReviewBuild -Name VoiceTests -VoiceTests
} finally {
    $env:GAME_DIR=$previous
}
