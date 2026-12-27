param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
# 使用系统编译器，发行版不依赖额外 NuGet 包
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = (Get-ChildItem src/*.cs).FullName
foreach ($lang in 'ZH','EN') {
    $out = "bin/$lang"
    New-Item -ItemType Directory -Force $out | Out-Null
    $options = @('/nologo','/win32icon:assets\LiteRemove.ico','/codepage:65001','/warnaserror+','/optimize+',"/define:$lang",'/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.Management.dll','/r:System.Security.dll','/r:System.IO.Compression.dll')
    $wpf=Join-Path (Split-Path $csc) WPF
    $options+=@("/r:$wpf\UIAutomationClient.dll","/r:$wpf\UIAutomationTypes.dll","/r:$wpf\WindowsBase.dll")
    & $csc @options /target:winexe /win32manifest:src/app.manifest "/out:$out/LiteRemove.exe" $src
    if ($LASTEXITCODE) { throw 'Build failed' }
    # 随中英文构建产物分发许可和来源说明。
    Copy-Item LICENSE,MIT-NOTICE.txt,OPEN_SOURCE.md,README.md,README.en.md -Destination $out -Force
    if ($Test) {
        & $csc @options /main:RightClickUninstall.Tests "/out:bin/Test-$lang.exe" $src tests\Tests.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & "./bin/Test-$lang.exe"
        if ($LASTEXITCODE) { throw 'Tests failed' }
    }
}
