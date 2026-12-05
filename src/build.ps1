# 生成单文件的 D2DIY.html（安全素材版）：把 vendor 里的 html-to-image 内嵌进页面，输出到仓库根目录。
$ErrorActionPreference = "Stop"
$dir = $PSScriptRoot
$root = Split-Path $dir -Parent
$utf8 = New-Object System.Text.UTF8Encoding($false)
$src = Get-Content -Raw -Encoding UTF8 (Join-Path $dir "D2DIY.src.html")
$lib = Get-Content -Raw -Encoding UTF8 (Join-Path $dir "vendor\html-to-image.js")
$lib = ($lib -replace '//# sourceMappingURL=.*', '').Trim()
$tag = '<script src="vendor/html-to-image.js"></script>'
$ph = '<!--D2_ASSETS-->'
if (-not $src.Contains($tag) -or -not $src.Contains($ph)) { throw "源文件缺少占位标签" }
$out = $src.Replace($tag, "<script>/* html-to-image 1.11.11 | MIT License | github.com/bubkoo/html-to-image */`n" + $lib + "`n</script>").Replace($ph, "")
$dest = Join-Path $root "D2DIY.html"
[IO.File]::WriteAllText($dest, $out, $utf8)
"已生成 $dest  ($([Math]::Round((Get-Item $dest).Length/1KB)) KB)"
