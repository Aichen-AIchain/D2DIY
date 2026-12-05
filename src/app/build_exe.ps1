# 把 D2DIY.html 封装成独立的桌面版 D2DIY.exe（输出到仓库根目录）。
# 依赖：
#   1. 系统自带的 .NET Framework 4 编译器（C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe）
#   2. NuGet 包 Microsoft.Web.WebView2 1.0.2903.40，解压到 src\vendor\webview2\pkg\
# 先运行 src\build.ps1 生成 D2DIY.html，再运行本脚本。
$ErrorActionPreference = "Stop"
$srcDir = Split-Path $PSScriptRoot -Parent
$root = Split-Path $srcDir -Parent
$app = $PSScriptRoot
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wv = Join-Path $srcDir "vendor\webview2\pkg"
$core = Join-Path $wv "lib\net462\Microsoft.Web.WebView2.Core.dll"
$winforms = Join-Path $wv "lib\net462\Microsoft.Web.WebView2.WinForms.dll"
$loader = Join-Path $wv "build\native\x64\WebView2Loader.dll"
$html = Join-Path $root "D2DIY.html"
foreach ($f in $csc, $core, $winforms, $loader, $html) { if (-not (Test-Path $f)) { throw "缺少文件：$f" } }

$tmp = Join-Path $env:TEMP ("d2exe-" + [guid]::NewGuid())
New-Item -ItemType Directory -Force $tmp | Out-Null
$edFile = Join-Path $tmp "edition.txt"
[IO.File]::WriteAllText($edFile, "safe", (New-Object System.Text.UTF8Encoding($false)))
$htmlTmp = Join-Path $tmp "index.html"
Copy-Item -LiteralPath $html -Destination $htmlTmp
$outTmp = Join-Path $tmp "D2DIY.exe"
$args = @(
  "/nologo", "/target:winexe", "/platform:x64", "/optimize+", "/codepage:65001",
  "/out:$outTmp",
  "/win32icon:$(Join-Path $app 'icon.ico')",
  "/win32manifest:$(Join-Path $app 'app.manifest')",
  "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll",
  "/r:$core", "/r:$winforms",
  "/resource:$htmlTmp,index.html",
  "/resource:$edFile,edition.txt",
  "/resource:$core,Microsoft.Web.WebView2.Core.dll",
  "/resource:$winforms,Microsoft.Web.WebView2.WinForms.dll",
  "/resource:$loader,WebView2Loader.dll",
  (Join-Path $app "D2DIYApp.cs")
)
& $csc @args
if ($LASTEXITCODE -ne 0) { throw "编译失败" }
$dest = Join-Path $root "D2DIY.exe"
Copy-Item -LiteralPath $outTmp -Destination $dest -Force
Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
"已生成 $dest  ($([Math]::Round((Get-Item -LiteralPath $dest).Length / 1KB)) KB)"
