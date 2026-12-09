# 界面素材

启动器运行时需要以下文件（缺图片时 WPF 会加载失败或空白）：

| 文件 | 用途 |
|---|---|
| `cover.jpg` | 启动卡封面 |
| `hero.jpg` | 主背景 |
| `vi-trim.png` | 装饰用的 VI 标志（透明 PNG） |
| `vi-original.ico` | 启动器窗口图标，也是写进 `larp.exe` 的图标 |

## 当前素材的来源

当前仓库里的这几张图来自本机游戏目录内的 Rockstar 官方商店图（`xbs_logo_480.png` 等）与官方 VI 美术素材。它们只应在本机使用；**公开分发前请替换**。

## 替换为自制素材

1. 用任意绘图工具做同名的 4 个文件，放回 `assets\`。
2. 或生成中性占位素材（不需要任何外部资源）：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\make-placeholder-assets.ps1
   ```

   脚本用 `System.Drawing` 生成渐变底 + 文字的 `cover.jpg`、`hero.jpg`、`vi-trim.png` 和 256×256 的 `vi-original.ico`，纯 ASCII，PS 5.1 可直接运行。

3. 替换后重新执行 `build.ps1`，图标会在构建时通过 `/win32icon` 嵌入。

字体 `fonts\BebasNeue-Regular.ttf`、`fonts\Limelight-Regular.ttf` 为 OFL 授权，可随包分发。
