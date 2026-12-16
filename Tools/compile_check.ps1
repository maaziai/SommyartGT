# Fast C# compile check without opening Unity.
# Builds every SommyartGT script (runtime, editor, tests) as one assembly with the same Unity
# references Unity put into the generated Editor csproj. Needs the .NET SDK and a Game/Library
# folder from at least one Unity import. Unity remains the final judge: run its tests too.
param([string]$GameDir = (Join-Path $PSScriptRoot "..\Game"), [string]$Extra = "")

$GameDir = (Resolve-Path $GameDir).Path
$src = Join-Path $GameDir "SommyartGT.Tests.EditMode.csproj"
if (-not (Test-Path $src)) { $src = Join-Path $GameDir "SommyartGT.Editor.csproj" }
$xml = [xml](Get-Content $src -Raw)
$ns = $xml.Project.NamespaceURI

$refs = @()
foreach ($r in $xml.SelectNodes("//*[local-name()='Reference']")) {
    $hint = $r.SelectSingleNode("*[local-name()='HintPath']")
    if ($hint -ne $null -and $hint.InnerText -notmatch "SommyartGT") {
        $path = $hint.InnerText
        if (-not [IO.Path]::IsPathRooted($path)) { $path = Join-Path $GameDir $path }
        if (Test-Path $path) { $refs += (Resolve-Path $path).Path }
    }
}
Get-ChildItem (Join-Path $GameDir "Library\PackageCache") -Recurse -Filter nunit.framework.dll -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "unity-custom" } | Select-Object -First 1 | ForEach-Object { $refs += $_.FullName }
Get-ChildItem (Join-Path $GameDir "Library\ScriptAssemblies\*.dll") |
    Where-Object { $_.Name -notmatch "^SommyartGT|Documentation\.Examples|^Assembly-CSharp" } |
    ForEach-Object { $refs += $_.FullName }
$refs = $refs | Sort-Object -Unique
$defines = $xml.SelectSingleNode("//*[local-name()='DefineConstants']").InnerText

$out = Join-Path $env:TEMP "sgt_compile_check"
New-Item -ItemType Directory -Force $out | Out-Null
function Esc([string]$s) { [Security.SecurityElement]::Escape($s) }   # paths may contain & < > or quotes
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('<Project Sdk="Microsoft.NET.Sdk">')
[void]$sb.AppendLine('<PropertyGroup><TargetFramework>netstandard2.1</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultItems>false</EnableDefaultItems><NoStdLib>true</NoStdLib><DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences><NoWarn>0169;0649;CS1701;CS1702</NoWarn><GenerateAssemblyInfo>false</GenerateAssemblyInfo>')
[void]$sb.AppendLine("<DefineConstants>$(Esc $defines)</DefineConstants></PropertyGroup>")
[void]$sb.AppendLine('<ItemGroup>')
[void]$sb.AppendLine("<Compile Include=`"$(Esc "$GameDir\Assets\_SommyartGT\**\*.cs")`" />")
# -Extra adds a folder of scripts not yet in the project (staged work).
if ($Extra) { [void]$sb.AppendLine("<Compile Include=`"$(Esc "$((Resolve-Path $Extra).Path)\**\*.cs")`" />") }
foreach ($r in $refs) {
    $n = [IO.Path]::GetFileNameWithoutExtension($r)
    [void]$sb.AppendLine("<Reference Include=`"$(Esc $n)`"><HintPath>$(Esc $r)</HintPath><Private>false</Private></Reference>")
}
[void]$sb.AppendLine('</ItemGroup></Project>')
Set-Content (Join-Path $out "CompileCheck.csproj") $sb.ToString()
$buildOutput = dotnet build (Join-Path $out "CompileCheck.csproj") -nologo -v q -clp:NoSummary 2>&1
$buildExit = $LASTEXITCODE
$buildOutput |
    Select-String -Pattern "error|warning CS0(108|114|162|168|219|414)" | Where-Object { $_.Line -notmatch "MSB3245|MSB3243|MSB3277" } |
    ForEach-Object { $_.Line -replace [regex]::Escape("$GameDir\"), "" } | Select-Object -Unique
if ($buildExit -eq 0) { "COMPILE_OK"; exit 0 } else { "COMPILE_FAILED"; exit $buildExit }
