param(
    [string]$UnityEditorPath = 'E:/Unity/Editor/6000.0.79f1/Editor',
    [string]$CompilerPath = 'C:/Program Files/dotnet/sdk/10.0.202/Roslyn/bincore/csc.dll'
)

$ErrorActionPreference = 'Stop'
$accessMazePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$referencePath = Join-Path $UnityEditorPath 'Data/UnityReferenceAssemblies/unity-4.8-api'
$nunitPath = Join-Path $UnityEditorPath 'Data/Resources/PackageManager/BuiltInPackages/com.unity.ext.nunit/net40/unity-custom/nunit.framework.dll'
$outputPath = Join-Path $PSScriptRoot 'RulesVerification.exe'
$resultPath = Join-Path $PSScriptRoot 'results.xml'
$compilerArguments = @(
    '/nologo',
    '/noconfig',
    '/nostdlib+',
    '/target:exe',
    '/langversion:9.0',
    '/warnaserror+',
    "/out:$outputPath",
    "/reference:$referencePath/mscorlib.dll",
    "/reference:$referencePath/System.dll",
    "/reference:$referencePath/System.Core.dll",
    "/reference:$referencePath/System.Xml.dll",
    "/reference:$nunitPath"
)
$compilerArguments += @(Get-ChildItem -LiteralPath (Join-Path $accessMazePath 'Runtime/Rules') -Filter '*.cs' | ForEach-Object FullName)
$compilerArguments += @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..') -Filter '*Tests.cs' | ForEach-Object FullName)
$compilerArguments += Join-Path $PSScriptRoot 'Program.cs'

& dotnet $CompilerPath @compilerArguments
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

# 仅使用 Mono 运行独立测试，不启动或操作 Unity 编辑器。
Copy-Item -LiteralPath $nunitPath -Destination (Join-Path $PSScriptRoot 'nunit.framework.dll') -Force
& (Join-Path $UnityEditorPath 'Data/MonoBleedingEdge/bin/mono.exe') $outputPath $resultPath
exit $LASTEXITCODE
