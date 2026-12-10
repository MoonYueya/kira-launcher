# 配置参考（Kira 启动器 + larp 运行时）

本文对应本机实际在跑的这套东西：

- 启动器：本仓库根目录（`Kira-Launcher.exe`），源码 `src\`。
- 运行时：`larp\` 子树（larp 仓库 `agent/vram-clipfix-20261209`，HEAD `6e54c77`）。
- 实际生效的配置：`larp\..\Larp\options.ini` 与 `Larp\bin\launch.ps1`。
- 本文写作日期：2026-12-09。

## 0. 先读：证据等级

这个项目已经在“注释归因”上错过两次（“池化导致穿模”、“建堆限流有效”）。所以本文每一项都标出处：

| 标记 | 含义 |
|---|---|
| **实测** | 本机做过 A/B 或带数据测量，给出场景与数字 |
| **源码** | 读过当前构建的代码，确认开关存在、默认值和解析方式 |
| **注释** | 只来自 `launch.ps1` / 代码注释，未在本机复测 |
| **❌ 无效** | 注释或启动脚本里出现，但当前构建没有任何代码读取它 |

> “实测”也不等于普遍成立：都是 RTX 3080 10 GB、4K（DLSS 超性能）、同一存档/路线的单场景结果。

---

## 1. 两条启动链（先搞清楚谁在读配置）

```
series-x.cmd / series-s.cmd
    └─ Larp\bin\launch.ps1       读 Larp\options.ini，清空继承的 LARP_*，再逐个设置
        └─ Larp\bin\larp.exe run <game> --execute ...

Kira-Launcher.exe（本仓库）
    └─ 直接启动 Larp\bin\larp.exe，不经过 launch.ps1
        └─ 自己清空 LARP_*，按 kira.json / options.ini 重建同一组变量
```

两条链现在是等价的（本次已对齐），但注意：

- `options.ini` 只有 `launch.ps1` 会解析；启动器是自己读这三个键再转成环境变量。
- `launch.ps1` **只认三个键**，出现其它键会直接报错退出（`not an option`）。不要往 `options.ini` 里加自定义键。
- 启动器已补上 `LARP_FRAME_RATE`、`LARP_REFLEX_SLEEP`。之前从启动器进游戏时这两个值不生效，是本次修掉的 bug。
- 游戏内 `settings.ini` 由游戏和 larp 自己读写；环境变量优先级更高（见 §3）。

---

## 2. `options.ini`（只有三个键）

文件：`Larp\options.ini`。格式 `key = value`，`;` 或 `#` 起注释。

| 键 | 取值 | 当前值 | 作用 | 证据 | 什么时候改 |
|---|---|---|---|---|---|
| `frame_rate` | `30` / `40` / `60` | `30` | 游戏目标帧率，覆盖游戏内 F10 的帧率上限 | **实测**：30 是稳定值；40/60 未测 | 显卡有富余才试 40/60 |
| `stream_budget` | `default` 或 1–7 位 MB 数 | `4800` | 流送纹理/几何的显存预算；游戏会按它降纹理细节 | **实测**：5500/6236 会超出本卡预算；4800 未溢出 | 换显卡或换场景后按 F9 显存行重调 |
| `reflex_sleep` | `on` / `off` | `off` | `off` 只跳过驱动帧前 CPU 睡眠；Reflex 标记与帧率上限仍在 | **注释**；上游文档明确写“仅 Linux/Proton 观察，原生 Windows 未验证” | 只有做延迟 A/B 时切换 |

说明：

- `stream_budget` 是**上限**。低于游戏自身值（Series X 6236 / Series S 3977）才有效；等于或更高等于没设。
- 太低的副作用：纹理反复加载又丢弃（F9 能看到），画面糊、IO 抖。
- `reflex_sleep=off` 的收益没有在本机 Windows 上单独测过，别把它当性能开关。

---

## 3. 游戏内 `settings.ini` 的关键项

文件：`Larp\data\7952987A\settings.ini`（由游戏/larp 共同读写）。

| 键 | 当前值 | 作用 | 备注 |
|---|---|---|---|
| `resolution` | `3840x2160` | 输出分辨率 | 环境变量 `LARP_RESOLUTION` 会覆盖 |
| `upscaler` | `dlss` | 上采样器 | `LARP_UPSCALER` 覆盖 |
| `upscaler_mode` | `ultra performance` | 渲染比例 0.333（4K 下约 1280×720） | `LARP_UPSCALER_SCALE` 覆盖 |
| `upscaler_sharpening` | `0` | 锐化 | `LARP_SHARPENING` 覆盖 |
| `frame_rate` | `default` | 游戏自己的帧率上限 | 被 `LARP_FRAME_RATE=30` 覆盖 |
| `desired_fps` | `60` | 游戏期望帧率（UI/时钟步长） | 同上，实际以 `LARP_FRAME_RATE` 为准 |
| `frame_generation` | `default` | 帧生成 | 被 `LARP_FRAME_GENERATION` 覆盖（启动器默认关） |
| `frame_generator` | `default` | 帧生成后端 | 启动器不再写 `LARP_FRAME_GENERATOR`；由 larp 使用自身 MVFG |
| `reflex` | `on` | NVIDIA Reflex | 与 `reflex_sleep` 不是同一个东西 |
| `sync_interval` | `1` | 垂直同步间隔 | — |
| `taa` | `0` | 时间抗锯齿 | 配合 DLSS 时通常关 |
| `texture_detail` | `full` | 纹理细节 | `LARP_TEXTURE_DETAIL` 覆盖 |

优先级：`LARP_*` 环境变量 > `settings.ini` > 游戏默认。游戏内 F10 改的值会写回这里，但被环境变量钉住的项在下次启动仍以环境变量为准。

---

## 4. `launch.ps1` 设置的全部环境变量

下面是脚本里实际出现的每一个 `LARP_*`（含条件分支），以及当前值。

### 4.1 路径与固定项

| 变量 | 当前值 | 作用 | 证据 |
|---|---|---|---|
| `LARP_CACHE_DIR` | `Larp\cache` | 派生数据（翻译后的着色器、管线缓存） | **源码** |
| `LARP_DATA_DIR` | `Larp\data` | 存档与设置，不能随便删 | **源码** |
| `LARP_DLSS_PATH` | `bin\dlss` | DLSS 模型目录 | **源码** |
| `LARP_FSR_PATH` | `bin\fsr` | FSR 运行库目录 | **源码** |
| `LARP_DS_TRIGGERS` | `1` | PS5 自适应扳机/灯条/震动 | **源码** |
| `LARP_TRAINER` | `0` | Z-ROX 训练器共享页 | **源码**；置 1 会扣住 D-pad/肩键，见脚本注释 |
| `LARP_DISPLAY_MODE` | `borderless` | 无边框全屏 | **源码** |
| `LARP_BORDERLESS_EXACT` | `1` | 无边框时严格铺满显示器 | **源码** |

### 4.2 输入（原生键鼠整组）

| 变量 | 当前值 | 作用 | 证据 |
|---|---|---|---|
| `LARP_PROMPTS` | `xbox` | 按键提示样式 | **源码** |
| `LARP_NATIVE_KBM` | `1` | 挂接引擎自己的键鼠设备 | **源码** |
| `LARP_NATIVE_KEYMAP` | `1` | 按动作映射键位（PC 参考布局） | **源码** |
| `LARP_NATIVE_KBM_MOUSE` | `1` | 鼠标按键/滚轮走原生发送器 | **源码** |
| `LARP_MENU_MAPPINGS` | `1` | 给菜单补鼠标光标映射 | **源码** |
| `LARP_NATIVE_MOUSE_LOOK` | `1` | 原生鼠标视角公式 | **源码** |
| `LARP_LAST_INPUT` | `1` | “当前设备”跟随最后输入 | **源码** |
| `LARP_PROMPT_ICONS` | `native` | 按动作显示真实键帽/鼠标图标 | **源码** |
| `LARP_PROMPT_DEVICE` | `auto` | 提示跟随当前设备 | **源码** |

`-LegacyInput` 时整组关闭，只设 `LARP_PROMPTS=auto`。

### 4.3 画面与帧生成

| 变量 | 当前值 | 作用 | 证据 |
|---|---|---|---|
| `LARP_FRAME_RATE` | 来自 `options.ini`（30） | 帧率上限 | **源码** |
| `LARP_REFLEX_SLEEP` | 来自 `options.ini`（off） | 帧前 CPU 睡眠 | **源码**；效果未在 Windows A/B |
| `LARP_FRAME_GENERATION` | `off` | 是否插入生成帧（由 larp 自带的 MVFG 提供，任意显卡可用） | **实测**：开 FG 时 8,861/7,382 MB 超预算、纹理每帧重放 12–39 次、30→12 fps，并撕裂；关 |
| `LARP_DLSS_PRESET` | 未设置（层用 M） | DLSS 超分重建模型，字母 A–O | **源码**（`crates/larp-gpu/src/dlss.rs`，默认 PRESET_M = 13）；未知预设回落 M 并告警 |
| `LARP_NO_TEARING` | `1` | 关掉 ALLOW_TEARING，按显示步进呈现 | **源码**；这是为生成帧的撕裂带设的 |

### 4.4 显存与持有

| 变量 | 当前值 | 作用 | 证据 |
|---|---|---|---|
| `LARP_RESIDENCY_PRIORITY` | `0` | WDDM 驻留优先级 | **实测**（RTX 3080 10 GB）：开启后模糊通道 14→54 ms，世界 3.0→1.7–2.1 fps；关 |
| `LARP_CARD_TARGET_MB` | 未设置（自动） | 显存目标（MiB）：`预算 - max(预算/16, 256MB)` | **实测**（10 GB，40 上限）：固定 9500 帧时间基本中性，丢纹理 9,477→4,470 MB、停顿窗口 3/12→0/12；少量超预算窗口 |
| `LARP_KEEP_DRAWN_PIPELINES` | 启动器默认 `1` | 保留上次实际用到的管线 | **源码**；未单独 A/B |
| `LARP_PIPELINE_WAIT_MS` | `0` | 每帧等待管线编译的预算 | **源码**；本项目未测 |
| `LARP_PRELOAD_THREADS` / `LARP_DSTORAGE_*` | 未设（自动） | 编译/解压线程与暂存 | **源码**；未测 |

### 4.5 诊断与记录

| 变量 | 当前值 | 作用 | 证据 |
|---|---|---|---|
| `LARP_LOG` | `info` | 日志级别 | **源码** |
| `LARP_CARD_TIMES` | `0` | 逐通道 GPU 计时 | **实测**：本场景 1,561 种管线、4,177 draws；开启时每帧 224 次同步读回，`the present` 48.6 ms、帧 59 ms 而 GPU 工作只有 13 ms；关闭后 16.1→20.7 fps |
| `LARP_MEMCHECK_TTL_MS` | `1000` | `VirtualQuery` 结果缓存时长 | **实测**：默认 200 ms 时 290 次查询/5 s 花 546–662 ms；1000 ms 后 HLE 钩子 594→150 ms/5 s。代码默认 200，上限 5000 |
| `LARP_D3D12_DRED` | `1` | 设备移除时记录出错命令 | **源码**；开销小 |
| `LARP_FRAME_RING` | 未设（关） | 最近 ~90 帧环回（~187 MB 显存），F8 导出 | **源码** |
| `LARP_HEAP_CHECK` | 仅 `-Diagnostics` | 喂养堆自检 | **源码**；诊断用 |
| `LARP_ASK_WHY` | 仅 `-Diagnostics` | 解释每次刷新原因 | **源码**；诊断用 |
| `LARP_GPU_TIMING` | 未设 | 关闭迟到提交、逐 list 计时 | **源码**；已排除与本 bug 相关 |
| `LARP_POSTED_KEYS` | 仅 `-PostedKeys` | 信任带扫描码的 `WM_KEY*` | **源码**；测量脚本专用 |
| `LARP_RECORD*`、`LARP_DUMP_DRAW_BYTES` | 仅 `-SkinRecord` | 逐帧记录调色板/常量/顶点 | **源码**；取证专用，显存开销大 |

### 4.6 注释里出现、但当前构建**没有实现**的变量（❌ 无效）

| 变量 | 当前值 | 曾经的作用 | 现状 |
|---|---|---|---|
| `LARP_HEAP_LATE_FIX` | `0` | 喂养堆迟到修复（2026-12-08 A/B：开 11.5 fps / 关 25.8 fps） | **❌ 无效**：全仓库 grep 不到读取代码；2026-12-09 的 copy-slow 修复已移除它针对的过期拷贝来源 |
| `LARP_HEAP_LATE_FIX_MB` | `8` | 迟到修复的比较阈值 | **❌ 无效**：同上 |
| `LARP_WC_SHARED` | `0` | 系统内存堆改用 write-combined | **❌ 无效**：无读取代码 |
| `LARP_ROOT_SIZE_OFF` | 注释掉 | 整视图刷新代替声明尺寸 | **❌ 无效**：无读取代码，且注释记录已排除 |
| `LARP_COPY_MERGE` | `0` | 合并相邻小复制 | **❌ 无效**：无读取代码；启动器里这一项也是空操作 |

> 这些值留在 `launch.ps1` 里没有坏处，但**不要**根据它们判断性能。启动器不提供对应 UI（避免误导）。

---

## 5. 实验性开关

| 开关 | 默认 | 状态 | 说明 |
|---|---|---|---|
| `LARP_RETIRE_THREAD` | 开（未设即开） | **实测** | 后台线程释放退役资源。改动前最长同步释放 168.4 ms；改动后旧字段 0 次、线程内 p99 4.6 ms / max 7.3 ms，帧时间 p90 276→181 ms。`0` 回到 inline，仅用于 A/B |
| `LARP_COMPACT_HEAPS` | 关 | **源码 + 缺口** | 代码存在，但本构建**没有 drain**：`take_move()` 无调用者，sweep 只入队不搬运。打开只会扫、不会搬，功能等于冻结。别开 |
| `LARP_RETIRE_THREAD=0` | — | A/B 臂 | 仅在怀疑后台释放造成顺序/花屏时使用 |
| `LARP_HEAP_CHECK` / `LARP_ASK_WHY` | 关 | 诊断 | 正常游玩不设；日志量和 CPU 都会涨 |
| `LARP_TEXTURE_AT_CACHE` / `LARP_COPY_MEMO` | 关 | 上游实验 | 上游注明只在 Linux/Proton 测过 |
| `LARP_QUAD_PREWARM` / `LARP_KEEP_WORLD_LOAD` / `LARP_KEEP_GRAPHICS_PIPELINES` | 关 | 上游实验 | 吃 RAM，未在本机评估 |

---

## 6. 诚实总结：哪些配置真的有用

按“本机实测收益 ÷ 风险”排序：

1. **`LARP_CARD_TIMES=0`** — 最大单项。16.1→20.7 fps，且消除每帧 224 次同步读回。
2. **`LARP_MEMCHECK_TTL_MS=1000`** — 输入钩子从 594 降到 150 ms/5 s，无画面副作用。
3. **`LARP_RETIRE_THREAD` 开**（已是默认）— 消除 168 ms 级同步释放尖峰，帧时间 p90 明显下降。
4. **`LARP_FRAME_GENERATION=off`** — 显存直接省 ~650 MB，避免 12 fps 与撕裂。
5. **`stream_budget=4800`** — 把显存压在预算内；5500/6236 会溢出。
6. **`LARP_RESIDENCY_PRIORITY=0`** — 本卡实测开启明显更慢。

其余大多是**功能正确性**（原生键鼠、提示图标、无边框、扳机），不是性能项。

明确**没用或不能用**的：

- `LARP_HEAP_LATE_FIX` / `_MB`、`LARP_WC_SHARED`、`LARP_ROOT_SIZE_OFF`、`LARP_COPY_MERGE`：当前构建无实现。
- `LARP_COMPACT_HEAPS`：有代码但无 drain，冻结。
- `reflex_sleep=off`：上游只说 Linux/Proton 观察到队列变化，Windows 未验证；别当性能开关。

未验证、别照抄注释当结论的：`preload_threads`、`dstorage_*`、`pipeline_wait`、`keep_drawn`、`no_tearing` 的收益、`PROMPT_ICONS` 的开销。

---

## 7. 怎么验证一项改动

1. 一次只改一项，同一存档、同一路线、同一分辨率。
2. 看 `Larp\logs\play.log` 的 5 秒窗口行：帧率/帧时间、`the layer's memory on the host device`（card memory in use / budget）、`retired objects dropped ...`、`times between presents`。
3. 需要 GPU 分解才开 `LARP_CARD_TIMES=1`；测完立刻关。
4. 需要 F8 取证才开 `LARP_FRAME_RING=1`（~190 MB 显存）。
5. 本会话/子会话不自行启动游戏：需要 in-game 验证时报给主会话统一安排。

---

## 8. 运行时获取与更新

- 维护页 **下载 larp 构建** 直接查询 `larpcity/larp` 的 GitHub Releases，列出 NVIDIA / AMD / Intel Arc 的 Windows FULL/UPDATE zip；`Larp\bin\larp.exe` 缺失时点“启动游戏”也会转到这个窗口。
- 安装语义：解压覆盖到 `Larp\`，替换 `bin\larp.exe` 与运行时文件；`data\`、`cache\`、`options.ini` 保留。下载前会询问是否覆盖安装。
- 不做哈希校验：构建可能来自本地或上游，按版本号与发布渠道判断。
- **旧版 larp 构建 → 一键删除**：删除 `bin` 下 `larp*.exe` 与 `.exe.bak-*`（本机约 1.4 GB），不碰存档与缓存。
- 发布新版时不需要改启动器：它实时读取 GitHub Releases 列表。

## 9. 启动器设置 → 变量对照

| kira 设置 id | 写入目标 | 说明 |
|---|---|---|
| `frame_rate` | `options.ini` + `LARP_FRAME_RATE` | 双写，保证两条启动链一致 |
| `stream_budget` | `options.ini` + `--stream-budget` | 启动器走命令行参数 |
| `reflex_sleep` | `options.ini` + `LARP_REFLEX_SLEEP` | 双写 |
| `card_times` | `LARP_CARD_TIMES` | 默认 0 |
| `frame_ring` | `LARP_FRAME_RING` | 默认 0 |
| `memcheck_ttl` | `LARP_MEMCHECK_TTL_MS` | 默认 1000 |
| `retire_thread` | `LARP_RETIRE_THREAD` | 默认 1 |
| `residency` | `LARP_RESIDENCY_PRIORITY` | 默认 0 |
| `copy_merge` | `LARP_COPY_MERGE` | ❌ 当前构建无效 |
| 其余输入/画面项 | 同名 `LARP_*` | 见 §4 |
