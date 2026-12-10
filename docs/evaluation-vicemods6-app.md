# 评估：figa-0/vicemods6-app 与本启动器的成熟度对比 / 移植可行性

日期：2026-12-10 · 对象：https://github.com/figa-0/vicemods6-app（Vice Mods VI，闭源 alpha 的 GTA VI Mod 管理器 + 启动平台）

## 结论（TL;DR）

1. **平台工程成熟度：对方明显更高。** Tauri 2 + React + Rust、26 份 ADR、架构/设计系统文档、CI（CodeQL、release、签名、SBOM、smoke）、签名安装包、后端服务、Mod 目录与审核流水线。属于团队级产品工程。
2. **产品与场景成熟度：我们更高。** 对方 2026-12-05 才创建（5 天），官方状态 "in development (closed alpha)"，不支持 larp（其 launch method 只有 Darner / Foxhound / VIctory，且均为 experimental、仅限预发布 build 1.0.2.1）。我们围绕 larp 的功能是完整且已交付的：自动找游戏、全量设置（env + options.ini）、哈希校验、维护清理、图标修复、自我更新、larp 构建下载、按机器自动配置。
3. **不建议整体迁移代码。** 对方仓库**没有项目许可证**（默认保留所有权利），后端仓库私有，且其架构明确要求 launcher 专用逻辑放在 "package bootstrap 或 launcher 自己的配置 UI"，而不是桌面 app 里。直接 fork/并入在法律与架构上都不成立。
4. **可行且划算的路线：** 给他们的 app 发布一个 `kind: launcher` 启动包（声明式，承载 larp 的启动参数与 LARP_* 环境变量），需要更深功能时按 ADR-0025 写 native bootstrap；同时可选把我们的 WPF 界面改造成他们的 dashboard 布局风格（独立实现，不搬代码）。

## 1. 对方基本情况（据 GitHub API / 仓库文档）

| 项 | 值 |
|---|---|
| 技术栈 | Tauri 2（Rust 核心）+ React 前端；pnpm workspace；shared 子模块（设计系统/catalog 组件） |
| 代码量 | 仓库 977 个文件，`app/` 下约 414 个（Rust crates + React UI） |
| 许可证 | **无顶层 LICENSE**（仅第三方组件的 LICENSE 文本）→ 默认全保留 |
| 状态 | 闭源 alpha（"in development (closed alpha)"），README 明示 |
| 后端 | `vicemods6-backend` 私有（404）；网站 vicemods6.com 已上线 |
| 发布 | `app-v0.2.14`（2026-12-09），Windows 安装包 13.3 MB，附 `.sig` 签名、SHA256SUMS、SBOM |
| 工程化 | GitHub Actions：CI、CodeQL、release-app、native-runtime-contract、nightly；release-keys/allowed_signers |
| 文档 | shared/docs：vision、glossary、architecture×9、ADR 0001–0026、mod-format 规范 |
| 功能定位 | Mod 浏览器/安装/版本更新、Load Order、Profiles、Creator Studio（发布 Mod）、通用启动方式（launch method 作为 `kind: launcher` 包） |
| 社区 | 22 stars / 1 fork（5 天） |

关键架构约束（ADR-0024、README）：
- app 自身**不内置任何 launch method**；启动方式以 `kind: launcher` 包声明：`launch.program.fileNames`（只允许 exe 文件名，不含路径）、argv 数组、`{gameRoot}/{gameExe}/{launcherDir}/{launcherExe}/{mode}` 占位符、包 `options` + `launch.optionArgs` 映射参数与环境变量。
- "Runtime discovery, launcher-specific settings, profile migration and native preparation belong in the package bootstrap or the launcher's own configuration UI." —— 即 larp 这类深度集成的逻辑属于 bootstrap 或我们自己的配置 UI，不属于他们的桌面 app。
- 原生适配器/运行时由 loader 自己分发（ADR-0025 `launcher:vm6-native-v1`），不嵌入他们的 app。

## 2. 成熟度对比

| 维度 | Vice Mods VI | 我们的 KIRA 启动器 |
|---|---|---|
| 架构 | Tauri2+React+Rust 多 crate、契约代码生成、后端分离 | 单 exe WPF（.NET 4.8），~6,000 行 C# + 824 行 XAML，14 文件 |
| 工程化 | CI/CodeQL/签名/SBOM/nightly/契约测试 | 无 CI、无签名，内置 selftest/mainttest/manifesttest/icontest |
| 文档 | 26 ADR + 架构文档 + 设计系统 | README（功能/设置逐项）+ docs/configuration.md |
| 发布 | 签名安装包 + SBOM + 更新通道 | 无安装器（解压即用），GitHub Release zip + 自更新 |
| 功能完整度（GTA VI 启动） | 启动包机制 + Mod 管理，larp 未支持 | larp 全功能：找目录、env 矩阵、ini 写入、哈希、清理、图标、自更新、构建下载、机器预设 |
| 生态 | Mod 目录 + Creator Studio + 审核（需后端） | 无生态，单机工具 |
| 上手成本 | Node26+pnpm+Rust+VS Build Tools+WebView2+私有后端 | 系统自带 .NET 4.8，`build.ps1` 一条命令 |
| 许可 | 无（不可复用代码） | GPL-3.0-or-later |
| 成熟期 | alpha，5 天 | 已迭代多轮、当前在用 |

**判断**：对方是"更大的项目"，我们是"更成熟的 larp 工具"。两者不是同一类产品：对方是 mod 平台 + 通用启动壳，我们是单一运行时的配置中心。

## 3. UI 对比

- 对方 Dashboard：左侧栏（Dashboard/Browse/Mods/Load Order/Profiles/Downloads/Updates/Creator Studio/Settings）+ 状态卡（Play modded / Play clean）+ 统计卡 + 列表卡片 + Update all + Trending。紫粉渐变、卡面圆角、图标线性风，React 设计系统（shared catalog 组件），信息密度高、层次清晰。
- 我们：单窗口，左状态卡 + 右设置面板，VICE Art Deco/霓虹风，功能导向。
- 结论：对方 UI 更"产品化"，你喜欢它是合理的。**但它的 UI 代码（React/TS）无法合法搬进我们的 GPL 仓库**（对方无许可证）；"界面风格接近"只能独立实现。

## 4. 我们的功能 → 在 VM6 架构中的落点

| 我们的功能 | VM6 落点 | 可行性 |
|---|---|---|
| 启动游戏（larp.exe run … + 全部 LARP_* env + 参数） | `kind: launcher` 包的 `launch` 块（argv/env/占位符/mode） | ✅ 声明式即可 |
| 主机模式 / 跳过片头 / 流送预算 / 帧率上限 等可由 env 或参数表达的设置 | 包 `options` + `optionArgs` | ✅ 声明式 |
| options.ini 三项（frame_rate/stream_budget/reflex_sleep）写入 | 需要写文件 → bootstrap 或 launcher 自己的配置 UI | ⚠️ 需 native 组件 |
| 自动扫描游戏目录 / game-dir.txt | 他们的 README 明确划给 bootstrap（runtime discovery） | ⚠️ 需 bootstrap |
| 游戏 exe 哈希、109 文件源清单快速/深度校验 | 无对应机制；需 native 组件 | ⚠️ 需 bootstrap/插件 |
| 维护清理、图标修复、larp 构建下载、自更新 | 无对应机制；属于 launcher 自身工具 | ⚠️ 保留在我们的 exe 中更合理 |
| 按机器自动配置（GPU/显存探测） | 无对应机制；属 launcher 配置 | ⚠️ 保留在我们侧 |
| Mod 浏览/安装/更新/排序 | 他们的强项（我们完全没有） | — |

结论：**能声明的只有"启动方式 + 环境/参数型设置"；我们最有价值的一批能力（哈希、清理、图标、自更新、机器预设）不在他们契约表达范围内**，按他们的设计应当留在 bootstrap 或我们的配置 UI 里，而不是"移植进他们的界面"。

## 5. 移植方案与工作量

**方案 A（推荐，成本最低）：发布 launcher 包 + 保留我们的工具**
- 写一个 `kind: launcher` 清单：program=`larp.exe`，args=`run {gameExe} --execute --stream-budget {value} -- -skipToIIS`，env 模板，options（主机模式/预算/帧率等），`launch.roots.launcher` 指向我们 Launcher 目录。
- 他们的用户在 VM6 里即可"Play modded/clean"启动 larp。深度功能留在我们的 exe 里，可被包调用（bootstrap 方式）。
- 工作量：3–5 天（含按 package-spec 校验、在他们 closed alpha 目录里测试需要 owner 配合）。

**方案 B：native bootstrap / 插件（完整集成）**
- 按 ADR-0025 `launcher:vm6-native-v1` 实现 larp 的原生适配器（Rust），承载 ini 写入、目录发现等；哈希/清理/图标等仍在 bootstrap 的扩展里。
- 工作量：2–4 周（Rust + 他们的验收标准 + closed alpha 变动风险）；且这部分代码若由我们发布，需要明确 GPL 与对方无许可证仓库的边界（独立仓库分发可行）。

**方案 C：UI 改造（不迁移）**
- 把我们的 WPF 界面改成类似 dashboard 布局（左侧栏 + 卡片）、保持 VICE 配色；功能全部不动。
- 工作量：1–2 周（含设计稿与逐页调整），无法律风险（独立实现，不复制其素材/Logo/代码）。

**方案 D：fork 他们的项目并在其中开发**
- 不可行：无许可证（默认保留所有权利）、后端私有、构建链复杂；且我们的 GPL 代码并入无许可证仓库会产生许可冲突。除非 owner 明确给出许可证并邀请协作。

## 6. 建议

1. **不迁代码库。** 保持 kira-launcher（GPL-3.0-or-later）作为 larp 的配置与维护工具。
2. 如果你想"用他们的界面启动 larp"：做**方案 A**，我们出 launcher 包清单（并可选出一个小的 bootstrap 供其调用）。
3. 如果你更想要"我们自己的界面也变成那个样子"：做**方案 C**，我可以先出一版 dashboard 布局的视觉稿与改造计划。
4. 与合作方接触时注意：对方仓库当前无许可证，任何"把我们的代码给他们/把他们的代码给我们"都需要先解决许可证问题。

## 7. 数据来源

- GitHub API：仓库元数据、tree、releases（2026-12-10 抓取）；应用包 `Vice.Mods.VI_0.2.14_x64-setup.exe` 13.3 MB，含签名/SBOM/SHA256。
- shared 文档：`docs/decisions/0024-launch-methods.md`（launch method 包格式）、ADR-0025（native runtime）、README（bootstrap 归属说明）。
- UI 截图：`vicemods6-shared/docs/design/screens/app-dashboard-dark.png`。
