# KIRA · GTA VI 启动器

> 为 **larp** D3D12 兼容层制作的图形启动器。  
> 界面：**VICE**（GTA6 副城霓虹 / Art Deco）。  
> 单 exe、无安装器、无后台服务、无遥测；不修改游戏本体。

---

## 1. 快速开始

1. 保持目录结构不变：`Launcher\` 与 `Larp\` 是兄弟目录。
2. 双击 `Kira-Launcher.exe`。
3. 首次运行会自动定位游戏目录（含 `game_scarlett_master.exe` 的文件夹），并写入 `Larp\game-dir.txt`。找不到时用 **浏览…** 手动选择。
4. 点 **启动游戏**。等价于 `series-x.cmd` / `bin\launch.ps1` 的启动逻辑。
5. 顶部右侧可切换 **中文 / EN**；选择会记住。

要求：Windows 10/11 x64，.NET Framework 4.8（Win10/11 自带）。不需要安装 .NET SDK。

---

## 1.5 仓库结构（启动器 + larp 源码）

本仓库是单一仓库：

```
Kira-Launcher\
  src\                    启动器源码（C# / XAML）
  docs\configuration.md   配置参考（实测数字与失效开关）
  larp\                   larp 源码子树（git subtree）
  assets\ fonts\          界面素材（assets 首次启动自动从官网下载）
  build.ps1               启动器构建脚本
  larp\bin\launch.ps1     运行时启动脚本（随 larp 子树）
```

- `larp\` 是 `MoonYueya/larp` 的 `agent/vram-clipfix-20261209` 分支（HEAD `6e54c77`）的 **git subtree**，squash 导入，来源提交写在合并提交信息里。
- 同步：

  ```powershell
  git remote add larp-src <larp 仓库路径或 URL>   # 只需一次
  git fetch larp-src agent/vram-clipfix-20261209
  git subtree pull --prefix=larp larp-src agent/vram-clipfix-20261209 --squash
  ```

  `larp-src` 指向本机 larp 仓库（或换成 GitHub URL）。
- 对 larp 的改动应先在 larp 仓库完成再 pull 进来；不要在子树里直接改后指望能回流。
- `larp\` 不含游戏文件，也不含 `target\` 构建产物。界面美术（背景海报、VI 标志、图标）不在仓库里：首次启动时启动器自动从 <https://www.rockstargames.com/VI> 下载并缓存在本机 `assets\`，离线时界面以纯色渐变运行。

---

## 2. 功能

### 自动定位游戏
- 先读 `Larp\game-dir.txt`，再查常见位置，最后后台扫描各磁盘（跳过系统目录、不跟随扫描时的目录联接）。
- 选中或找到后写回 `game-dir.txt`。
- 支持手动 **浏览…** 选择。

### 启动 / 停止
- **启动游戏**：按 `launch.ps1` 的逻辑直接拉起 `Larp\bin\larp.exe`，设置全部 `LARP_*` 环境变量与参数（见 §5）。
- **停止游戏**：先发关闭窗口请求，数秒后仍不退出才强制结束。
- 启动器也会检测由 `series-x.cmd` 等外部方式启动的 larp 实例，并显示运行状态。
- 可选 **启动后最小化**。
- 游戏运行时，着色器缓存清理会被阻止（文件被占用）。

### 获取 / 更新 larp

- 维护页 → **下载 larp 构建**：列出 `larpcity/larp` 的 GitHub Releases（NVIDIA / AMD / Intel Arc，可选测试版），下载 Windows 的 FULL/UPDATE zip 并解压到 `Larp\`。
- `Larp\bin\larp.exe` 缺失时，点“启动游戏”会提示并打开这个下载窗口。
- 下载前会明确询问：**覆盖安装**会替换 `Larp\bin\larp.exe` 与其他运行时文件；`data\`、`cache\`、`options.ini` 保留，旧 exe 会备份为 `.bak-update-<时间>`。
- 不做哈希校验：构建可能来自本地或上游，按版本号与发布渠道判断即可。
- 维护页 **旧版 larp 构建 → 一键删除** 清理 `bin` 下所有 `larp*.exe` 与 `.exe.bak-*`（本机约 1.4 GB），不动 `data` / `cache` / `options.ini`。

### 下载 larp 构建
维护页 → 工具 → **下载 larp 构建**：列出 GitHub Releases（默认最新稳定版），按显卡厂商（NVIDIA / AMD / Intel Arc）筛选，提供**完整包 FULL**与**更新包 UPDATE**，下载并自动安装到 `Larp\`。
- 下载源可在对话框内点击切换：默认 `larpcity/larp`，可切到 `MoonYueya/larp`（自己的构建）。
- 安装前确认；解压时**跳过** `data\`、`cache\`、`logs\`、`options.ini`、`game-dir.txt`，存档与设置保留；旧 `larp.exe` 备份为 `larp.exe.bak-update-*`。
- 游戏运行时不可安装；不校验构建哈希。安装后会为新的 `larp.exe` 补回图标。

### 启动器更新
维护页 → 工具 → **启动器更新**：从 GitHub（`MoonYueya/kira-launcher`）检查新的正式版 `vX.Y.Z`，确认后下载、替换 `Kira-Launcher.exe` 并自动重启（运行中的 exe 先改名为 `.old`，新实例启动后清理）；字体随包更新。启动时也会静默检查一次，发现新版时右下角提示。失败会弹出具体错误；更新结果在下次启动时提示。版本号唯一来源是 `src/SelfUpdater.cs` 的 `Version` 常量，发版时随 tag 一起更新。

### 哈希校验
- **larp.exe 构建**：显示 `BUILD.txt` 中的版本与就绪状态，不做哈希校验（larp.exe 会随构建更新）。
- **游戏 exe**：首次运行记录哈希；之后每次启动比对，变化时提示并可“记录当前哈希”。
- **游戏源文件清单**：记录游戏目录下所有文件（含 `data`、`pack` 联接指向的内容）的 SHA-256 清单。
  - 清单默认包含 109 个文件（当前约 208.6 GB）。
  - **快速校验**：比对大小/修改时间，并对每个文件抽样哈希（约读取 0.7 GB），几秒完成。
  - **深度校验**：完整读取全部文件计算 SHA-256（数百 GB，可能数分钟到更久），带进度与取消。
  - 发现变化时列出不同的文件；可用 **重建** 重新建立基线。
  - 清单保存在 `Launcher\game-manifest.json`。

### 设置
- 所有设置即时保存：`options.ini` 中的 3 项写回 `Larp\options.ini`（保留原注释），其余写入 `Launcher\kira.json`。
- 下一节逐项说明。

### 维护 / 清理
“维护”页可清理测试与运行残留：

| 项目 | 内容 | 默认 |
|---|---|---|
| 运行日志 | `Larp\logs\*.log`、`*.log.err` | 选 |
| 抓帧截图 | `cap-*`、`targets-*`、`_crop_tmp`、`_zoom_tmp`、PNG | 选 |
| 测试测量文件 | `baseline.*`、`clip*`、`mfg2x.*`、`pacing2x.*`、`selftest.*` | 选 |
| 着色器缓存 | `Larp\cache\` 下编译结果（默认不选） | 不选 |
| 启动器调试文件 | `Launcher\shots\`、`debug.log`、`crash.log` | 选 |
| 组件日志 | `Larp\bin\*.log`（RTXMFG 等） | 选 |

- **绝不触碰**：`Larp\data\`（存档/设置）、`options.ini`、`cache-shared`。
- 着色器缓存大小在勾选时才后台计算（可能 50 万+ 文件、数十 GB，需要几秒）。
- 清理前会确认并列出总大小；删除后无法恢复。
- 删除着色器缓存后，下次启动会重新编译，耗时较长。

---

## 3. 界面

深色玻璃拟态、霓虹粉/橙、Art Deco、官方 VI 标志与副城日落；左侧启动卡 + 右侧设置面板。

---

## 4. 启动参数与固定环境变量

启动器复刻 `bin\launch.ps1` 的行为：

- 可执行：`Larp\bin\larp.exe`
- 工作目录：`Larp\`
- 参数：`run "<游戏目录>\game_scarlett_master.exe" --execute [--console series-s] [--stream-budget <MB>] -- [-skipToIIS]`
- 清空继承的 `LARP_*` 后设置：

固定：
```
LARP_CACHE_DIR=<Larp>\cache
LARP_DATA_DIR=<Larp>\data
LARP_DLSS_PATH=<Larp>\bin\dlss
LARP_FSR_PATH=<Larp>\bin\fsr
LARP_TRAINER=0
LARP_BORDERLESS_EXACT=1        （无边框模式时）
LARP_LAST_INPUT=1              （原生输入时）
...
```
其余按设置写入：`LARP_DISPLAY_MODE`、`LARP_RESOLUTION`、`LARP_HDR`、`LARP_EXPOSURE`、`LARP_UPSCALER`、`LARP_FRAME_GENERATION`、`LARP_PROMPTS`、`LARP_PRELOAD_THREADS` 等。

启动器不经过 `launch.ps1`，所以还会把 `options.ini` 的 `frame_rate` / `reflex_sleep` 转成 `LARP_FRAME_RATE` / `LARP_REFLEX_SLEEP`，并从 `options.ini` 读 `stream_budget` 走 `--stream-budget`。

标准输出写入 `Larp\logs\play.log`，错误输出合并进同一文件。

---

## 5. 设置逐项说明

> “默认（游戏）”表示不写该环境变量，沿用游戏内 F10 或 `settings.ini` 的设置。  
> 修改在下次启动游戏时生效（游戏内 F10 的部分选项可实时修改）。

### 设置如何随 exe 更新

larp.exe 支持 `settings --json` 时，启动器会在后台探测（3 秒超时、失败不阻塞界面），并按 larp.exe 的 SHA-256 缓存到 `Launcher\settings-cache.json` —— exe 变了才重新探测。行为：

- **已知设置**：默认值与可选值以清单为准（UI 控件不变）；
- **新设置**：清单里有、启动器不认识的，自动出现在「高级」页（bool→开关、choice→下拉、int/float→滑条或数字框、string→输入框），写入对应的 `LARP_*` 环境变量；
- **过期设置**：当前 exe 不再提供的旧设置会被隐藏，并在设置页底部提示「以下设置当前 exe 不支持，已隐藏：…」；
- **兜底**：旧版 exe 没有 `settings --json` 时，退回内置设置列表，界面行为与之前一致。
`--plan` 也会按清单输出动态项。

### 性能预设（按机器自动配置）

常规页顶部的 **性能预设** 有三档：**自动（按机器）** / **强制 30 FPS** / **强制 40 FPS**，默认自动。启动时（以及切换预设时）会探测 GPU、专用显存（注册表 `qwMemorySize`，避免 WMI 4 GB 溢出）、CPU 逻辑核数、物理内存与驱动版本，并按下表写入 `options.ini`：

| 探测结果 | frame_rate | stream_budget | reflex_sleep | 帧生成 |
|---|---|---|---|---|
| 显存 ≥ 10 GB 且为 RTX 30/40/50 级 | **40** | 4800 | on | off |
| 显存 8–10 GB（或显存未知） | 30 | 4800 | on | off |
| 显存 < 8 GB | 30 | **3800**（牺牲纹理驻留） | on | off |

规则依据（10 GB RTX 3080 实测）：
- **40 FPS**：中轻场景两次实测 40.6 / 41.1 fps、中位帧时间 24 ms、零停顿窗口；重场景自然回落 25–29，不受影响。60 FPS 实测更慢（36.2 ms）。
- **reflex_sleep=on**：帧间距 p95 21.2 ms，对比 off 的 37.2 ms，更稳。
- **stream_budget=4800**：4200 实测更差（fps 24.9、中位 40.3 ms、超预算窗口 8/30），所以能力足够的机器不低于 4800。
- **帧生成保持关闭**：2× 虽能到 55 fps 但顿挫明显，且多吃约 600 MB 显存。

安全规则：**不覆盖你手动改过的值**。每台机器记录上一次自动写入的值；`options.ini` 中仍是出厂默认或被自动写入过的键才会更新，其他情况跳过并在 `Launcher\auto-config.log` 记一行（含探测结果与每个键的 write/skip 决定）。强制档只覆盖帧率，不改流送预算与 Reflex。

命令行检查（不写入）：`Kira-Launcher.exe --autoconfig out.txt`；可用 `--fake-vram 8 --fake-gpu "NVIDIA GeForce RTX 3070"` 模拟其他机器。

### 常规

| 设置 | 可选值 | 作用 / 推荐 |
|---|---|---|
| 帧率上限 | 30 / 40 / 60 FPS | 写入 `options.ini`。30 是原生稳定值；40/60 需要显卡有余量。 |
| 流送预算 | 自动 / 数值 MB | 写入 `options.ini`。纹理与几何的显存预算；本机 10 GB 卡实测 4800 不溢出（5500/6236 会超），Series S 用 3977，自动则交给游戏。 |
| 显存目标 | 自动 / 7.0–9.5 GB | `LARP_CARD_TARGET_MB`。自动=预算减 max(预算/16, 256MB)；固定值超过实际预算会换页掉帧；本机 10 GB 卡实测 9.5 GB 帧时间中性、丢纹理减半（9,477→4,470 MB）、停顿窗口 3/12→0/12，但需后台程序让出显存。 |
| Reflex 预眠 | 开 / 关 | 写入 `options.ini`。开=恢复驱动帧前 CPU 睡眠；关=只跳过这段睡眠，延迟更低。 |
| Bink 影片 | 保留 / 跳过一次性 / 全部跳过 | `LARP_SKIP_BINK`。全部会连菜单循环背景也跳过（背景变黑）。 |
| 游戏语言 | 自动 / 12 种语言 | `LARP_LANGUAGE`。游戏内 UI 与字幕语言；自动跟随系统。 |

### 画面

| 设置 | 可选值 | 作用 / 推荐 |
|---|---|---|
| 显示模式 | 无边框全屏 / 窗口 | `LARP_DISPLAY_MODE`。无边框更像主机；窗口方便切出。 |
| 输出分辨率 | 默认 / 1080p / 1440p / 4K / 3440×1440 / 5120×1440 | `LARP_RESOLUTION`。覆盖输出尺寸；默认沿用游戏。超宽两项启用原生超宽。 |
| HDR10 输出 | 开 / 关 | `LARP_HDR`。Windows 开启 HDR 时输出原生 HDR10；SDR 屏幕保持关闭。 |
| 曝光补偿 | 默认 / -1.0 … +1.0 EV | `LARP_EXPOSURE`。画面亮度偏移；默认跟随游戏内 F10。 |
| 性能面板 | 默认 / 关 / 迷你 / 中 | `LARP_PERF_OVERLAY`。启动时显示 F9 面板；游戏中 F9 切换。 |
| 禁止撕裂 | 开 / 关 | `LARP_NO_TEARING`。呈现等待显示步进；使用 VRR 可关闭。 |

### 图形

| 设置 | 可选值 | 作用 / 推荐 |
|---|---|---|
| 上采样器 | 默认 / 关 / DLSS / FSR / DittoSR / DLSS 光线重建 | `LARP_UPSCALER`。默认沿用 F10 选择；也写入 `options.ini` 的 `upscaler`。 |
| RR 反射命中距离 | 开 / 关 | `LARP_DLSS_RR_HIT_DIST`。仅在 DLSS 光线重建下生效，给反射提供命中距离；实测约多 3.3 ms/帧（1% low 再差约 7 ms），默认关。 |
| 上采样质量 | 默认 / 原生 / 超质量 / 质量 / 均衡 / 性能 / 超性能 | `LARP_UPSCALER_SCALE`。渲染分辨率占输出的比例；性能最流畅，质量更清晰。 |
| 锐化 | 默认 / 关 / 0.25 / 0.5 / 0.75 / 1.0 | `LARP_SHARPENING`。默认不覆盖游戏设置。 |
| DLSS 预设 | 自动（默认 M）/ K / J / L / N / O / A–I、M | `LARP_DLSS_PRESET`。DLSS 超分重建模型（层支持 A–O）；J/K/L 等新预设需较新 DLL，缺失时层告警并回落 M；重启游戏生效。 |
| 帧生成 | 关 / 2× / 3× / 4× / 5× / 6× | `LARP_FRAME_GENERATION`。需要上采样；由 larp 的 MVFG 提供，任意显卡可用；默认关闭，2× 最稳。 |
| 纹理细节 | 默认 / 全细节 / 降一级 / 降两级 | `LARP_TEXTURE_DETAIL`。显存紧张时降低纹理细节。 |
| 拉伸画面 | 开 / 关 | `LARP_STRETCH`。非 16:9 窗口拉伸铺满而不是加黑边。 |

### 输入

| 设置 | 可选值 | 作用 / 推荐 |
|---|---|---|
| 按键图标 | 自动 / Xbox / PlayStation / 键鼠键帽 | `LARP_PROMPTS`。按键提示样式。 |
| 原生提示图标 | 开 / 关 | `LARP_PROMPT_ICONS`。按当前设备显示真实按键/鼠标图标。 |
| 鼠标灵敏度 | 0.10–3.00× | `LARP_MOUSE_SENS`。默认 1.0。 |
| 反转 Y 轴 | 开 / 关 | `LARP_MOUSE_INVERT_Y`。上下反转鼠标视角。 |
| 车辆镜头回中 | 默认 / 开 / 智能 / 关 | `LARP_VEHICLE_AUTO_CENTER`。智能=停手 1.5 秒后回正；关=保持角度。 |
| 键盘驾驶 | 默认 / 开 / 关 | `LARP_KEYBOARD_DRIVING`。W/S 油门刹车、A/D 转向。 |
| DualSense 自适应扳机 | 开 / 关 | `LARP_DS_TRIGGERS`。PS5 手柄的自适应扳机、灯条与震动；无 PS 手柄时无效。 |

### 性能

| 设置 | 可选值 | 作用 / 推荐 |
|---|---|---|
| 管线编译线程 | 自动 / 低 / 中 / 高 / 最高 | `LARP_PRELOAD_THREADS`。后台编译着色器的线程数；自动按 CPU 与内存选择。 |
| DirectStorage 线程 | 自动 / 4 / 6 / 8 / 12 / 16 / 24 | `LARP_DSTORAGE_WORKERS`。纹理解压线程；自动按 CPU 与内存选择。 |
| DirectStorage 暂存 | 自动 / 32 / 64 / 128 / 256 MB | `LARP_DSTORAGE_STAGING_MB`。NVMe 读取暂存；自动使用游戏请求值。 |
| 管线等待预算 | 0–24 ms | `LARP_PIPELINE_WAIT_MS`。每帧最多等待多少毫秒来消除着色器卡顿；0 为关闭。 |
| 内存检查缓存 | 0–5000 ms | `LARP_MEMCHECK_TTL_MS`。原生输入模块缓存 `VirtualQuery` 的时间；实测 1000 ms 把 HLE 钩子从 594 降到 150 ms/5 s。 |
| 后台回收线程 | 开 / 关 | `LARP_RETIRE_THREAD`。在独立线程释放退役资源；实测把最长同步释放从 168 ms 降到 7 ms。关闭仅用于 A/B。 |
| 显存驻留优先级 | 开 / 关 | `LARP_RESIDENCY_PRIORITY`。在这台 10 GB 显卡上实测会拖慢模糊通道，建议关闭。 |
| 复制合并 | 开 / 关 | `LARP_COPY_MERGE`。当前构建没有读取该变量，开启无效。 |
| 保留已绘制管线 | 开 / 关 | `LARP_KEEP_DRAWN_PIPELINES`。把上次实际用到的图形管线留在内存，减少首次使用卡顿。 |

### 诊断

| 设置 | 可选值 | 作用 / 推荐 |
|---|---|---|
| 日志级别 | 标准 / 详细 | `LARP_LOG`。详细会加入 larp 调试日志，文件更大、帧时间略增。 |
| GPU 逐通道计时 | 开 / 关 | `LARP_CARD_TIMES`。本场景实测每帧约 48.6 ms 同步读回；关闭后 16.1→20.7 fps。正常游玩关闭。 |
| DRED 崩溃报告 | 开 / 关 | `LARP_D3D12_DRED`。设备移除时记录出错命令与地址；开销很小，建议开启。 |
| 帧环回放 | 开 / 关 | `LARP_FRAME_RING`。保留最近约 90 帧（约 187 MB 显存），F8 导出；默认关闭，仅取证时开启。 |
| 诊断预设 | 应用 | 一键打开详细日志、DRED 与 GPU 计时，用于排查崩溃。 |

### 启动卡选项

| 选项 | 作用 |
|---|---|
| 主机模式 | Series X 或 Series S；Series S 追加 `--console series-s`。 |
| 跳过片头 | 追加 `-skipToIIS`，直接进主菜单。 |
| 原生键鼠 | 启用启动脚本的原生键鼠/原生提示图标整组变量；关闭则回退旧输入路径。 |
| 启动后最小化 | 启动器自动最小化，把屏幕让给游戏。 |

---

## 6. 文件与配置

```
Launcher\
  Kira-Launcher.exe       启动器（图标已嵌入）
  kira.json               语言、启动模式、哈希记录、其余设置
  game-manifest.json      游戏源文件清单与哈希
  options.ini 的 3 项     仍在 Larp\options.ini（与 series-x.cmd 共用）
  larp\                   larp 源码子树（subtree，含 bin\launch.ps1）
  docs\configuration.md   配置项参考与实测结论
  assets\                 首启自动下载的官方素材（仓库不含）
  fonts\                  Limelight / Bebas Neue（OFL）
  src\                     C# 与 XAML 界面
  tools\                  图标工具与恢复脚本
  build.ps1               构建脚本
  README.md               本文件
```

`kira.json` 主要字段：
```json
{
  "language": "zh-CN",
  "console": "series-x",
  "minimizeOnLaunch": true,
  "skipIntro": true,
  "nativeInput": true,
  "gameHash": "…",
  "settings": { "frame_rate": "30", "…": "…" }
}
```
`frame_rate`、`stream_budget`、`reflex_sleep` 以 `Larp\options.ini` 为准，启动器不会把它们写进 `kira.json`。

---

## 7. 图标

- 游戏 exe 本身没有图标资源；启动器用首次启动时从 <https://www.rockstargames.com/VI> 下载的官方 VI 标志自动生成 `assets\vi-original.ico`，并写入 `Larp\bin\larp.exe`。
- 写入图标不再备份 exe；旧备份（`larp.exe.bak-*`）可在维护页“旧版 larp 构建 → 一键删除”中清理。
larp.exe 被重新编译后图标会丢失，启动器已内置修复：
- **自动**：启动器检测到 larp.exe 无图标且游戏未运行时，自动备份并写回（维护页可关闭该开关）。
- **手动**：维护页 → 工具 → 修复 larp.exe 图标。游戏运行时不可用。

也可以用脚本：
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\reapply-icon.ps1
  ```
  脚本会备份、写入图标并打印新的 SHA-256。启动器不校验 larp.exe 的哈希，因此重建后无需改任何列表。
- 启动器 exe 的图标在构建时通过 `/win32icon` 嵌入。

---

## 8. 从源码构建

```powershell
.\build.ps1
```
- 使用 Windows 自带的 .NET Framework 4.8 `csc.exe`，无 NuGet/无额外运行时。
- `src\Ui.xaml` 作为资源嵌入 exe。
- 可选自检：
  ```powershell
  .\Kira-Launcher.exe --selftest shots\selftest.txt
  .\Kira-Launcher.exe --manifesttest shots\manifesttest.txt
  .\Kira-Launcher.exe --scantest shots\scantest.txt
  .\Kira-Launcher.exe --buildmanifest shots\buildmanifest.txt
    ```
- 截图：`--shot <png> --lang zh-CN|en --tab general|...`。

---

## 9. 说明与边界

- 非官方工具，与 Rockstar Games 无关；仅在本机使用。
- 不含任何游戏文件。请使用你自己合法取得的本机游戏副本；启动器**不提供、也不内置种子/BT 下载游戏文件的功能**。官方信息：<https://www.rockstargames.com/VI>。
- 图标素材来自本机游戏目录内的官方商店图（`xbs_logo_480.png` 等），仅用于本机启动器图标。
- 不修改游戏本体；写入仅涉及 `game-dir.txt`、`options.ini`（3 个键）、`Larp\cache` / `Larp\data` 的常规启动目录，以及启动器自己的 `kira.json` / `game-manifest.json`。

---

## 10. 故障排查

| 现象 | 处理 |
|---|---|
| 找不到游戏 | 用“浏览…”选择包含 `game_scarlett_master.exe` 的目录；自动扫描会跳过系统目录。 |
| 启动后立刻退出 | 查看 `Larp\logs\play.log` 与同目录的 `.err`；常见原因是 options.ini 值不合法或显卡驱动问题。 |
| 缓存清理很慢 | 着色器缓存可能有 50 万+ 文件；大小在勾选时后台计算。清理前请退出游戏。 |
| 需要 .NET | Windows 10/11 自带 .NET Framework 4.8；精简系统如缺失，安装 4.8 Runtime 即可。 |
