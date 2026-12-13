# Windows 构建与本机检查

## 本地运行

需要 Windows x64 与 .NET 10 SDK。项目使用 WPF，内置通用模板 Pipeline.json，无需安装模型生成工具即可打开画布。

```powershell
dotnet build .\CharacterStudio.csproj -c Release
dotnet publish .\CharacterStudio.csproj -c Release -r win-x64 --self-contained true
```

输出文件为 `bin/Release/net10.0-windows/win-x64/publish/人物工作台.exe`。程序已内置模板。修改 Pipeline.json 后重新构建，再新建人物即可应用。发行版将 .NET 运行时包含在 EXE 内。首次启动会在本机缓存运行时文件。

## 测试

在工程根目录运行下列命令。它使用新建的临时样例目录，验证建稿、子图导航、改线、撤销、保存回读、复制、并发写入保护和新人物隔离，并输出三十九张界面图及 checks.txt。

```powershell
$exe = (Resolve-Path '.\bin\Release\net10.0-windows\win-x64\publish\人物工作台.exe').Path
$dir = Join-Path $env:TEMP ('StudioTest-' + [guid]::NewGuid().ToString('N'))
$test = Start-Process -FilePath $exe -ArgumentList @('--tour', ('"' + $dir + '"')) -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode -ne 0) { throw '测试失败，请检查输出目录' }
Get-Content -LiteralPath (Join-Path $dir 'checks.txt')
```

