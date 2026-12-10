using System;
using System.Collections.Generic;

namespace Kira
{
    public static class L
    {
        public static string Lang = "zh-CN";
        static readonly Dictionary<string, string> Zh = new Dictionary<string, string>();
        static readonly Dictionary<string, string> En = new Dictionary<string, string>();

        static void K(string key, string zh, string en)
        {
            Zh[key] = zh;
            En[key] = en;
        }

        static L()
        {
            K("app.kicker", "GRAND THEFT AUTO VI", "GRAND THEFT AUTO VI");
            K("app.launcher", "VICE CITY LAUNCHER", "VICE CITY LAUNCHER");
            K("app.tagline", "为 larp 兼容层打造的 GTA VI 启动器", "A GTA VI launcher built for the larp compatibility layer");
            K("app.tagline2", "罪恶都市，再次启程。", "Vice City, one more time.");
            K("window.title", "KIRA · GTA VI 启动器", "KIRA · GTA VI Launcher");

            K("launch.status", "游戏状态", "GAME STATUS");
            K("launch.refresh", "刷新", "Refresh");
            K("launch.gameDir", "游戏目录", "GAME FOLDER");
            K("launch.autoFind", "自动查找", "Auto-find");
            K("launch.browse", "浏览…", "Browse…");
            K("launch.findIdle", "尚未定位游戏，请自动查找或手动选择。", "Game not located yet — auto-find or browse.");
            K("launch.finding", "正在查找游戏目录…", "Looking for the game folder…");
            K("launch.found", "已找到游戏目录", "Game folder found");
            K("launch.notFound", "没有找到 game_scarlett_master.exe", "game_scarlett_master.exe not found");
            K("launch.badgeGame", "游戏文件", "Game files");
            K("launch.badgeLarp", "larp.exe 构建", "larp.exe build");
            K("launch.badgeHash", "游戏文件哈希", "Game file hash");
            K("launch.stateFound", "已找到", "Found");
            K("launch.stateMissing", "缺失", "Missing");
            K("launch.stateChecking", "校验中…", "Checking…");
            K("launch.stateFirst", "首次记录", "Recorded");
            K("launch.stateMatch", "与记录一致", "Matches record");
            K("launch.stateChanged", "与记录不同", "Changed");
            K("launch.start", "启动游戏", "Launch Game");
            K("launch.startSub", "LAUNCH GRAND THEFT AUTO VI", "LAUNCH GRAND THEFT AUTO VI");
            K("launch.stop", "停止游戏", "Stop Game");
            K("launch.stopSub", "STOP THE GAME", "STOP THE GAME");
            K("launch.ready", "就绪", "Ready");
            K("launch.running", "运行中", "Running");
            K("launch.starting", "正在启动…", "Starting…");
            K("launch.stopping", "正在停止…", "Stopping…");
            K("launch.exited", "已退出 · 代码 {0}", "Exited · code {0}");
            K("launch.failed", "启动失败：{0}", "Launch failed: {0}");
            K("launch.blocked", "已有 larp 实例在运行。", "A larp instance is already running.");
            K("launch.console", "主机模式", "CONSOLE");
            K("launch.consoleX", "Series X", "Series X");
            K("launch.consoleS", "Series S", "Series S");
            K("launch.skipIntro", "跳过片头", "Skip intro");
            K("launch.native", "原生键鼠", "Native KB+M");
            K("launch.minimize", "启动后最小化", "Minimize on launch");
            K("launch.summary", "{0} FPS · {1} · {2}", "{0} FPS · {1} · {2}");
            K("launch.budgetAuto", "预算自动", "budget auto");
            K("launch.recheck", "重新校验", "Re-check");
            K("launch.record", "记录当前哈希", "Record current hash");

            K("settings.kicker", "SETTINGS", "SETTINGS");
            K("settings.title", "游戏设置", "Game Settings");
            K("settings.reset", "恢复默认", "Reset to defaults");
            K("settings.autosave", "更改即时写入 options.ini 与 kira.json", "Changes are written to options.ini and kira.json");
            K("settings.saved", "已保存", "Saved");
            K("tips.quick", "F10 游戏内设置 · F9 性能面板 · F8 帧环截图", "F10 in-game settings · F9 performance overlay · F8 frame ring");
            K("manifest.label", "源文件清单", "SOURCE FILES");
            K("manifest.none", "未建立", "Not recorded");
            K("manifest.recorded", "{0} 文件 · {1}", "{0} files · {1}");
            K("manifest.ok", "{0} 个文件 · 一致", "{0} files · match");
            K("manifest.okQuick", "{0} 文件 · 快速一致", "{0} files · quick match");
            K("manifest.okDeep", "{0} 文件 · 深度一致", "{0} files · deep match");
            K("manifest.changed", "{0} 文件 · 有改动", "{0} files · changed");
            K("manifest.checking", "校验中 {0}%", "Checking {0}%");
            K("manifest.fast", "快速", "Quick");
            K("manifest.deep", "深度", "Deep");
            K("manifest.build", "建立", "Record");
            K("manifest.rebuild", "重建", "Rebuild");
            K("manifest.cancel", "取消", "Cancel");
            K("manifest.tipFast", "快速校验：比对文件大小与修改时间，并抽样计算每个文件的哈希（约读取 0.7 GB）。",
              "Quick check: compare sizes and timestamps and hash samples of each file (~0.7 GB read).");
            K("manifest.tipDeep", "深度校验：完整读取所有游戏文件并计算 SHA-256（约数百 GB，可能需要数分钟）。",
              "Deep check: read every game file and compute SHA-256 (hundreds of GB; may take minutes).");
            K("manifest.confirmDeep", "将完整读取约 {0} 的游戏文件并计算 SHA-256，可能需要数分钟。继续？",
              "This will read about {0} of game files and compute SHA-256. Continue?");
            K("manifest.quickDone", "快速校验完成：全部一致", "Quick check complete: all match");
            K("manifest.deepDone", "深度校验完成：全部一致", "Deep check complete: all match");
            K("manifest.changedDone", "校验完成：{0} 个文件与清单不同", "Check done: {0} files differ");
            K("manifest.canceled", "已取消校验", "Check canceled");
            K("manifest.recordedToast", "已记录游戏源文件清单", "Game source file list recorded");
            K("tab.general", "常规", "General");
            K("tab.display", "画面", "Display");
            K("tab.graphics", "图形", "Graphics");
            K("tab.input", "输入", "Input");
            K("tab.performance", "性能", "Performance");
            K("tab.diagnostics", "诊断", "Diagnostics");
            K("tab.general.desc", "帧率、流送预算与语言", "Frame rate, stream budget and language");
            K("tab.display.desc", "分辨率、HDR 与呈现方式", "Resolution, HDR and presentation");
            K("tab.graphics.desc", "上采样、帧生成与画面细节", "Upscaling, frame generation and detail");
            K("tab.input.desc", "键鼠、手柄与按键提示", "Mouse, keyboard, gamepad and prompts");
            K("tab.performance.desc", "编译线程与显存策略", "Compile threads and VRAM policy");
            K("tab.diagnostics.desc", "日志与崩溃排查", "Logging and crash diagnostics");
            K("tab.advanced", "高级", "Advanced");
            K("tab.advanced.desc", "此版本 larp 提供的额外设置，随 larp.exe 更新", "Extra settings this larp build advertises; follows larp.exe");
            K("set.dynamic.desc", "由 larp 提供（{0}）", "Provided by larp ({0})");
            K("set.hiddenNote", "以下设置当前 exe 不支持，已隐藏：{0}", "Hidden — the current exe doesn't support: {0}");
            K("set.manifestApplied", "设置已随 larp 更新：{0} 项", "Settings refreshed from larp: {0}");
            K("tab.maintenance", "维护", "Maintenance");
            K("maint.kicker", "MAINTENANCE", "MAINTENANCE");
            K("maint.title", "清理与维护", "Cleanup & Maintenance");
            K("tab.maintenance.desc", "清理测试日志、截图与缓存", "Clean test logs, captures and caches");
            K("maint.item.runLogs", "运行日志", "Run logs");
            K("maint.item.runLogs.desc", "logs\\ 下的 play.log、错误输出与单次运行日志。", "play.log, error output and per-run logs under logs\\.");
            K("maint.item.captures", "抓帧截图", "Captures");
            K("maint.item.captures.desc", "F8/F3 产生的 cap-*、targets-* 目录与 PNG。", "cap-*, targets-* folders and PNGs from F8/F3.");
            K("maint.item.tests", "测试测量文件", "Test artifacts");
            K("maint.item.tests.desc", "baseline、clip*、mfg2x、pacing2x、selftest 等测量输出。", "baseline, clip*, mfg2x, pacing2x, selftest measurements.");
            K("maint.item.cache", "着色器缓存", "Shader cache");
            K("maint.item.cache.desc", "cache\\ 下的编译结果；删除后下次启动会重新编译，耗时较长。", "Compiled results under cache\\. Removing them means a long recompile next launch.");
            K("maint.item.launcher", "启动器调试文件", "Launcher debug files");
            K("maint.item.launcher.desc", "shots\\ 截图、debug.log 与 crash.log。", "shots\\ screenshots, debug.log and crash.log.");
            K("maint.item.binLogs", "组件日志", "Component logs");
            K("maint.item.binLogs.desc", "bin\\ 下的 RTXMFG 等日志。", "RTXMFG and other logs under bin\\.");
            K("maint.scan", "重新扫描", "Rescan");
            K("maint.tools", "工具", "TOOLS");
            K("maint.icon.title", "修复 larp.exe 图标", "Repair larp.exe icon");
            K("maint.icon.desc", "重新编译 larp.exe 会丢失图标；修复会备份原 exe 并写回 VI 图标。",
              "Rebuilding larp.exe drops its icon; repair backs it up and restores the VI icon.");
            K("maint.icon.button", "修复", "Repair");
            K("maint.icon.auto", "启动时自动修复", "Auto-repair on launch");
            K("maint.icon.autoDesc", "检测到图标缺失时自动写回（游戏未运行时）。",
              "Write the icon back automatically when missing (game closed).");
            K("maint.icon.running", "游戏正在运行，请先退出游戏。", "The game is running; exit it first.");
            K("maint.icon.done", "已写回 VI 图标（原 exe 已备份）", "VI icon written (original exe backed up)");
            K("maint.icon.fail", "写入图标失败：{0}", "Failed to write the icon: {0}");
            K("maint.build.title", "下载 larp 构建", "Download larp builds");
            K("maint.build.desc", "从 larpcity/larp 的 GitHub Releases 获取 Windows 构建；更新包保留存档与缓存。",
              "Fetch Windows builds from larpcity/larp GitHub Releases; UPDATE keeps saves and cache.");
            K("maint.build.button", "打开", "Open");
            K("dl.title", "下载 larp 构建", "Download larp builds");
            K("dl.current", "当前构建：{0}", "Current build: {0}");
            K("dl.pre", "测试版", "Pre-release");
            K("dl.source", "下载源：{0}（点击切换）", "Source: {0} (click to switch)");
            K("dl.latest", "最新", "Latest");
            K("dl.refresh", "刷新", "Refresh");
            K("dl.loading", "正在获取版本列表…", "Loading releases…");
            K("dl.empty", "没有可用的构建。", "No builds available.");
            K("dl.full", "完整包", "FULL");
            K("dl.update", "更新包", "UPDATE");
            K("dl.downloading", "正在下载 {0}", "Downloading {0}");
            K("dl.installing", "正在解压安装…", "Extracting…");
            K("dl.done", "已安装 {0}。重启游戏后生效，存档与着色器缓存已保留。",
              "Installed {0}. Restart the game; saves and shader cache were kept.");
            K("dl.fail", "操作失败：{0}", "Failed: {0}");
            K("dl.needStop", "游戏正在运行，请先退出游戏再安装。", "The game is running; exit it before installing.");
            K("selfup.title", "启动器更新", "Launcher update");
            K("selfup.desc", "当前 KIRA v{0}。从 GitHub 检查正式版，安装后自动重启。",
              "Current KIRA v{0}. Checks GitHub for stable releases and restarts after installing.");
            K("selfup.button", "检查更新", "Check for updates");
            K("selfup.checking", "检查中…", "Checking…");
            K("selfup.latest", "已是最新版本（KIRA v{0}）", "Up to date (KIRA v{0})");
            K("selfup.available", "发现启动器新版本 {0}，可在维护页更新。", "Launcher update {0} is available (Maintenance page).");
            K("selfup.confirm", "当前 KIRA v{0} → 新版本 {1}（{2}）。\n\n下载并安装吗？安装后启动器会自动重启。",
              "KIRA v{0} → {1} ({2}).\n\nDownload and install? The launcher restarts afterwards.");
            K("selfup.downloading", "下载更新 {0}%", "Downloading {0}%");
            K("selfup.fail", "更新失败：{0}", "Update failed: {0}");
            K("selfup.updated", "已更新到 KIRA {0}", "Updated to KIRA {0}");
            K("selfup.markerFail", "上次更新未完成，当前仍为 v{0}。", "Last update did not complete; still on v{0}.");
            K("set.auto_tune.label", "性能预设", "Performance preset");
            K("set.auto_tune.desc", "自动=按显卡与显存选择推荐值（能力足够 40 FPS，否则 30）；强制档只覆盖帧率。不会改动你手动改过的选项。",
              "Auto picks 40/30 FPS and stream budget from the GPU and VRAM; forced modes only override the frame rate. Values you edited by hand are never changed.");
            K("opt.autotune.auto", "自动（按机器）", "Auto (by machine)");
            K("opt.autotune.30", "强制 30 FPS", "Force 30 FPS");
            K("opt.autotune.40", "强制 40 FPS", "Force 40 FPS");
            K("autotune.applied", "性能预设已应用：{0}", "Preset applied: {0}");
            K("dl.confirmInstall", "未检测到 larp.exe。下载并安装 {0} 的{1}吗？", "No larp.exe found. Download and install {1} of {0}?");
            K("dl.confirmOverwrite", "将覆盖安装 {0} 的{1}：替换 Larp\\bin\\larp.exe 与其他运行时文件，data\\、cache\\ 与 options.ini 保留。继续吗？",
              "Overwrite install of {1} from {0}: replaces Larp\\bin\\larp.exe and the other runtime files; data\\, cache\\ and options.ini are kept. Continue?");
            K("toast.iconFixed", "已自动修复 larp.exe 图标", "larp.exe icon repaired");
            K("maint.scanning", "正在扫描可清理项目…", "Scanning for cleanable items…");
            K("maint.measuring", "计算中…", "Calculating…");
            K("maint.waitCache", "正在计算缓存大小，请稍候…", "Calculating cache size, please wait…");
            K("maint.clean", "清理选中", "Clean selected");
            K("maint.cleaning", "正在清理…", "Cleaning…");
            K("maint.total", "已选 {0} · {1}", "Selected {0} · {1}");
            K("maint.none", "没有选中任何项目", "Nothing selected");
            K("maint.confirm", "将删除以下内容，共 {0}：\n\n{1}\n\n此操作不可撤销。继续？",
              "This will delete the following, {0} in total:\n\n{1}\n\nThis cannot be undone. Continue?");
            K("maint.cacheWarn", "\n\n注意：删除着色器缓存后，下次启动会重新编译，可能耗时数分钟。",
              "\n\nNote: after removing the shader cache, the next launch recompiles and may take several minutes.");
            K("maint.running", "游戏运行时无法清理着色器缓存，请先退出游戏。", "Cannot clean the shader cache while the game is running. Exit the game first.");
            K("maint.done", "已释放 {0}", "Freed {0}");
            K("maint.skipped", "部分文件被占用，已跳过。", "Some files were in use and were skipped.");
            K("maint.files", "{0} 个文件", "{0} files");
            K("maint.empty", "无可清理内容", "Nothing to clean");

            K("set.frame_rate.label", "帧率上限", "Frame rate cap");
            K("set.frame_rate.desc", "游戏每秒尝试渲染的帧数。30 是原生稳定值，40/60 需要显卡有富余。写入 options.ini。",
              "Frames per second the game targets. 30 is the native, stable value; 40/60 need GPU headroom. Written to options.ini.");
            K("set.stream_budget.label", "流送预算", "Stream budget");
            K("set.stream_budget.desc", "纹理与几何可用的显存预算（MB）。10 GB 显卡推荐 5500，Series S 用 3977；自动则交给游戏。",
              "VRAM budget for streamed textures and geometry (MB). 5500 is recommended for 10 GB cards, 3977 for Series S; Auto leaves it to the game.");
            K("set.card_target.label", "显存目标", "VRAM target");
            K("set.card_target.desc", "自动最安全（预算 - max(预算/16, 256MB)）。固定值超过实际预算会触发换页、反而掉帧；10 GB 卡上 9.5 GB 可把资源丢弃减半，但需要后台程序让出显存。",
              "Auto is safest (budget minus max(budget/16, 256MB)). A fixed value above the real budget causes paging and costs frames; on a 10 GB card 9.5 GB halves resource drops but needs other programs to give up VRAM.");
            K("opt.cartarget.auto", "自动（默认）", "Auto (default)");
            K("set.reflex_sleep.label", "Reflex 预眠", "Reflex pre-tick sleep");
            K("set.reflex_sleep.desc", "开启会恢复驱动在帧前的 CPU 睡眠；关闭只跳过这段睡眠，延迟更低。写入 options.ini。",
              "On restores the driver's pre-tick CPU sleep; Off skips only that sleep for lower latency. Written to options.ini.");
            K("set.skip_bink.label", "Bink 影片", "Bink movies");
            K("set.skip_bink.desc", "跳过一次性 Bink 影片；选“全部”连菜单循环背景也跳过（背景会变黑）。",
              "Skip one-shot Bink movies; All also skips looping menu backgrounds (they go dark).");
            K("set.game_language.label", "游戏语言", "Game language");
            K("set.game_language.desc", "游戏内 UI 与字幕语言；“自动”跟随系统。", "In-game UI and subtitle language; Auto follows Windows.");

            K("set.display_mode.label", "显示模式", "Display mode");
            K("set.display_mode.desc", "无边框全屏更像主机；窗口模式方便切出。", "Borderless fullscreen feels console-like; windowed is easier to alt-tab.");
            K("set.resolution.label", "输出分辨率", "Output resolution");
            K("set.resolution.desc", "覆盖输出尺寸；默认沿用游戏设置。3440×1440 与 5120×1440 为原生超宽。",
              "Override the output size; default uses the game's own. 3440×1440 and 5120×1440 enable native ultrawide.");
            K("set.hdr.label", "HDR10 输出", "HDR10 output");
            K("set.hdr.desc", "Windows 开启 HDR 时输出原生 HDR10；SDR 屏幕请关闭。", "Native HDR10 when Windows HDR is on; keep off for SDR displays.");
            K("set.exposure.label", "曝光补偿", "Exposure");
            K("set.exposure.desc", "画面亮度偏移（EV）；默认跟随游戏内 F10 设置。", "Brightness offset in EV; default follows the in-game F10 setting.");
            K("set.perf_overlay.label", "性能面板", "Performance overlay");
            K("set.perf_overlay.desc", "启动时显示 F9 面板；默认关闭，游戏中按 F9 切换。", "Show the F9 panel at start; off by default, F9 toggles in game.");
            K("set.no_tearing.label", "禁止撕裂", "Disable tearing");
            K("set.no_tearing.desc", "呈现等待显示步进，避免生成帧的撕裂带；使用 VRR 时可关闭。",
              "Present in step with the display to avoid a tear band with generated frames; turn off when using VRR.");

            K("set.upscaler.label", "上采样器", "Upscaler");
            K("set.upscaler.desc", "DLSS / FSR / DittoSR / DLSS 光线重建；默认沿用游戏内 F10 的选择。", "DLSS, FSR, DittoSR or DLSS Ray Reconstruction; default keeps the in-game F10 setting.");
            K("set.hit_distance.label", "RR 反射命中距离", "RR hit distance");
            K("set.hit_distance.desc", "给 DLSS 光线重建提供反射命中距离；上采样器须为 DLSS 光线重建。实测约多 3.3 ms/帧（1% low 再差约 7 ms），默认关。",
              "Feeds reflection hit distances to DLSS Ray Reconstruction; needs the upscaler set to DLSS Ray Reconstruction. Measured about 3.3 ms a frame more (1% low about 7 ms worse); off by default.");
            K("set.upscaler_scale.label", "上采样质量", "Upscaler quality");
            K("set.upscaler_scale.desc", "渲染分辨率占输出的比例。性能最流畅，质量更清晰。", "Render resolution as a share of output; Performance is fastest, Quality is sharper.");
            K("set.sharpening.label", "锐化", "Sharpening");
            K("set.sharpening.desc", "上采样后的锐化强度；默认不覆盖游戏设置。", "Sharpening after upscaling; default leaves the game's setting alone.");
            K("set.dlss_preset.label", "DLSS 预设", "DLSS preset");
            K("set.dlss_preset.desc", "决定 DLSS 超分使用的重建模型（层支持 A–O）。J/K/L 等新预设需要较新的 DLSS DLL，缺失时层会告警并回落到 M；默认“自动”即不设置、层使用 M。重启游戏生效。",
              "Reconstruction model used by DLSS upscaling (the layer accepts A–O). Newer presets (J/K/L…) need a newer DLSS DLL; when missing, the layer warns and falls back to M. Auto sets nothing, so the layer uses M. Restart the game to apply.");
            K("opt.preset.auto", "自动（默认 M）", "Auto (layer default M)");
            K("set.frame_generation.label", "帧生成", "Frame generation");
            K("set.frame_generation.desc", "在真实帧之间插入生成帧，需要上采样；由 larp 的 MVFG 提供，任意显卡可用；默认关闭，2× 最稳。",
              "Insert generated frames between real ones; provided by larp's MVFG on any GPU. Off by default; 2× is the safe choice.");
            K("set.texture_detail.label", "纹理细节", "Texture detail");
            K("set.texture_detail.desc", "整体降低纹理细节等级，显存紧张时使用；默认跟随游戏。",
              "Lower streamed texture detail globally when VRAM is tight; default follows the game.");
            K("set.stretch.label", "拉伸画面", "Stretch picture");
            K("set.stretch.desc", "非 16:9 窗口时拉伸铺满，而不是加黑边。", "Stretch to fill non-16:9 windows instead of letterboxing.");

            K("set.prompts.label", "按键图标", "Button prompts");
            K("set.prompts.desc", "手柄与键鼠的提示样式；键鼠模式会显示键帽。", "Controller and keyboard prompt style; keyboard mode shows key caps.");
            K("set.prompt_icons.label", "原生提示图标", "Native prompt icons");
            K("set.prompt_icons.desc", "按当前设备显示真实按键或鼠标图标；关闭则用兼容层默认图标。",
              "Show real key and mouse icons for the active device; off uses larp's default icons.");
            K("set.mouse_sens.label", "鼠标灵敏度", "Mouse sensitivity");
            K("set.mouse_sens.desc", "鼠标视角灵敏度倍率；默认 1.0。", "Mouse look sensitivity multiplier; default 1.0.");
            K("set.ads_sens.label", "瞄准灵敏度（ADS）", "Aim sensitivity (ADS)");
            K("set.ads_sens.desc", "举枪瞄准时视角灵敏度的倍率；1.00 为不改变。", "Look sensitivity multiplier while aiming; 1.00 changes nothing.");
            K("set.walk_scale.label", "行走速度", "Walk speed");
            K("set.walk_scale.desc", "按住行走键时左摇杆的行程；0.40 为默认。", "Left-stick travel while the walk key is held; 0.40 by default.");
            K("set.wheel_invert.label", "滚轮反转", "Invert scroll wheel");
            K("set.wheel_invert.desc", "反转滚轮切换武器与电台的方向。", "Reverse the scroll wheel's weapon/radio cycling direction.");
            K("set.ds_haptics.label", "DualSense 触觉震动", "DualSense haptics");
            K("set.ds_haptics.desc", "PS5 手柄的触觉音效；检测到 PS 手柄时默认开启，关闭即停用。", "PS5 pad haptic audio; on by default when a PlayStation pad is present, off disables it.");
            K("set.ds_lightbar.label", "DualSense 灯条", "DualSense light bar");
            K("set.ds_lightbar.desc", "手柄灯条颜色；默认由游戏控制。", "Controller light-bar colour; default follows the game.");
            K("opt.lightbar.off", "关闭", "Off");
            K("opt.lightbar.blue", "蓝色", "Blue");
            K("opt.lightbar.red", "红色", "Red");
            K("opt.lightbar.amber", "琥珀", "Amber");
            K("opt.lightbar.magenta", "品红", "Magenta");
            K("opt.lightbar.white", "白色", "White");
            K("set.invert_y.label", "反转 Y 轴", "Invert Y");
            K("set.invert_y.desc", "上下反转鼠标视角。", "Invert vertical mouse look.");
            K("set.vehicle_center.label", "车辆镜头回中", "Vehicle auto-center");
            K("set.vehicle_center.desc", "开：始终回正；智能：停手 1.5 秒后回正；关：保持你留下的角度。",
              "On: always recenter; Smart: after 1.5 s idle; Off: keep the angle you left.");
            K("set.keyboard_driving.label", "键盘驾驶", "Keyboard driving");
            K("set.keyboard_driving.desc", "W/S 油门刹车、A/D 转向；默认跟随游戏布局。",
              "W/S throttle and brake, A/D steer; default follows the game's layout.");
            K("set.ds_triggers.label", "DualSense 自适应扳机", "DualSense triggers");
            K("set.ds_triggers.desc", "为 PS5 手柄启用原生自适应扳机、灯条与震动；没有 PS 手柄时无效。",
              "Native adaptive triggers, lightbar and haptics for PS5 pads; no effect without one.");

            K("set.preload_threads.label", "管线编译线程", "Pipeline compile threads");
            K("set.preload_threads.desc", "后台编译着色器的线程数；自动按 CPU 与内存选择。",
              "Worker threads for background shader compilation; Auto scales with CPU and RAM.");
            K("set.dstorage_workers.label", "DirectStorage 线程", "DirectStorage workers");
            K("set.dstorage_workers.desc", "纹理解压线程数；自动按 CPU 与内存选择。", "Texture decompression workers; Auto scales with CPU and RAM.");
            K("set.dstorage_staging.label", "DirectStorage 暂存", "DirectStorage staging");
            K("set.dstorage_staging.desc", "NVMe 读取的暂存缓冲；自动使用游戏请求的值。", "Staging buffer for NVMe reads; Auto uses the game's request.");
            K("set.pipeline_wait.label", "管线等待预算", "Pipeline wait budget");
            K("set.pipeline_wait.desc", "每帧最多等待多少毫秒来消除着色器卡顿；0 为关闭。",
              "Max per-frame wait in ms to avoid shader hitches; 0 is off.");
            K("set.memcheck_ttl.label", "内存检查缓存", "Memory check cache");
            K("set.memcheck_ttl.desc", "原生输入模块缓存 VirtualQuery 结果的时间。实测 1000 ms 把 HLE 钩子从 594 降到 150 ms/5 s；0 为每次都查询。",
              "How long native input modules cache VirtualQuery answers. Measured 1000 ms cut HLE hooks from 594 to 150 ms per 5 s; 0 queries every time.");
            K("set.retire_thread.label", "后台回收线程", "Background retire thread");
            K("set.retire_thread.desc", "在 larp-retire 线程释放退役资源。实测把最长的同步释放从 168 ms 降到 7 ms；关闭仅用于 A/B。",
              "Drops retired resources on the larp-retire thread. Measured the worst synchronous drop fell from 168 ms to 7 ms; off is only for A/B.");
            K("set.residency.label", "显存驻留优先级", "Residency priority");
            K("set.residency.desc", "在这台 10 GB 显卡上实测会拖慢模糊通道，建议保持关闭。",
              "Measured slower on this 10 GB card (blur pass 14→54 ms); keep off.");
            K("set.copy_merge.label", "复制合并", "Copy merge");
            K("set.copy_merge.desc", "合并相邻的小复制任务；实验项。当前构建没有读取该变量，开启无效。",
              "Merge adjacent small copy runs; experimental. This build does not read the variable, so it has no effect.");
            K("set.keep_drawn.label", "保留已绘制管线", "Keep drawn pipelines");
            K("set.keep_drawn.desc", "把上次实际用到的图形管线留在内存，减少首次使用卡顿。",
              "Keep graphics pipelines that were actually drawn resident to cut first-use hitches.");

            K("set.log_level.label", "日志级别", "Log level");
            K("set.log_level.desc", "标准只记录信息；详细会加入 larp 调试日志，文件更大。",
              "Standard logs info; Detailed adds larp debug output and a larger log.");
            K("set.card_times.label", "GPU 逐通道计时", "Per-pass GPU timings");
            K("set.card_times.desc", "逐通道 GPU 计时：本场景实测每帧约 48.6 ms 的同步读回；关闭后 16.1→20.7 fps。正常游玩关闭。",
              "Per-pass GPU timings: measured ~48.6 ms of synchronous read-back per frame here; off raised 16.1 to 20.7 fps. Keep off for play.");
            K("set.dred.label", "DRED 崩溃报告", "DRED reports");
            K("set.dred.desc", "设备移除时记录出错命令与地址；开销很小，建议开启。",
              "On a device removal, log the failing command and address. Cheap; recommended on.");
            K("set.frame_ring.label", "帧环回放", "Frame ring");
            K("set.frame_ring.desc", "保留最近约 90 帧（约 187 MB 显存），F8 导出截图；默认关闭，仅取证时开启。",
              "Keep the last ~90 frames (~187 MB VRAM) for F8 captures; off by default, enable only for evidence runs.");
            K("set.diag_preset.label", "诊断预设", "Diagnostics preset");
            K("set.diag_preset.desc", "一键开启详细日志、DRED 与 GPU 计时，用于排查崩溃。",
              "One click enables detailed logging, DRED and GPU timings for troubleshooting.");

            K("opt.on", "开", "On");
            K("opt.off", "关", "Off");
            K("opt.auto", "自动", "Auto");
            K("opt.gameDefault", "默认（游戏）", "Default (game)");
            K("opt.custom", "自定义…", "Custom…");
            K("opt.apply", "应用", "Apply");
            K("opt.xbox", "Xbox 图标", "Xbox icons");
            K("opt.playstation", "PlayStation 图标", "PlayStation icons");
            K("opt.keys", "键鼠键帽", "Key caps");
            K("opt.prompts.auto", "自动", "Auto");
            K("opt.borderless", "无边框全屏", "Borderless");
            K("opt.windowed", "窗口模式", "Windowed");
            K("opt.res.1080", "1080p", "1080p");
            K("opt.res.1440", "1440p", "1440p");
            K("opt.res.2160", "4K", "4K");
            K("opt.res.uw", "带鱼屏 3440×1440", "Ultrawide 3440×1440");
            K("opt.res.uw2", "超宽 5120×1440", "Super ultrawide 5120×1440");
            K("opt.up.off", "关闭", "Off");
            K("opt.up.dlss", "DLSS", "DLSS");
            K("opt.up.fsr", "FSR", "FSR");
            K("opt.up.dittosr", "DittoSR", "DittoSR");
            K("opt.up.dlssrr", "DLSS 光线重建", "DLSS Ray Reconstruction");
            K("opt.scale.native", "原生", "Native");
            K("opt.scale.ultra", "超质量", "Ultra Quality");
            K("opt.scale.quality", "质量", "Quality");
            K("opt.scale.balanced", "均衡", "Balanced");
            K("opt.scale.performance", "性能", "Performance");
            K("opt.scale.ultraperf", "超性能", "Ultra Performance");
            K("opt.sharp.off", "关闭", "Off");
            K("opt.fg.off", "关闭", "Off");
            K("opt.texture.full", "全细节", "Full");
            K("opt.texture.one", "降一级", "One level down");
            K("opt.texture.two", "降两级", "Two levels down");
            K("opt.vehicle.on", "开", "On");
            K("opt.vehicle.smart", "智能", "Smart");
            K("opt.vehicle.off", "关", "Off");
            K("opt.perf.off", "关闭", "Off");
            K("opt.perf.mini", "迷你", "Mini");
            K("opt.perf.medium", "中", "Mid");
            K("opt.threads.low", "低", "Low");
            K("opt.threads.medium", "中", "Medium");
            K("opt.threads.high", "高", "High");
            K("opt.threads.max", "最高", "Max");
            K("opt.staging.32", "32 MB", "32 MB");
            K("opt.staging.64", "64 MB", "64 MB");
            K("opt.staging.128", "128 MB", "128 MB");
            K("opt.staging.256", "256 MB", "256 MB");
            K("opt.log.info", "标准", "Standard");
            K("opt.log.debug", "详细", "Detailed");
            K("opt.bink.keep", "保留", "Keep");
            K("opt.bink.once", "跳过一次性", "One-shot");
            K("opt.bink.all", "全部跳过", "All");
            K("opt.lang.auto", "自动（系统）", "Auto (system)");
            K("opt.lang.en", "English", "English");
            K("opt.lang.zhCN", "简体中文", "简体中文");
            K("opt.lang.zhTW", "繁體中文", "繁體中文");
            K("opt.lang.de", "Deutsch", "Deutsch");
            K("opt.lang.fr", "Français", "Français");
            K("opt.lang.es", "Español", "Español");
            K("opt.lang.it", "Italiano", "Italiano");
            K("opt.lang.pl", "Polski", "Polski");
            K("opt.lang.ptBR", "Português (BR)", "Português (BR)");
            K("opt.lang.ru", "Русский", "Русский");
            K("opt.lang.tr", "Türkçe", "Türkçe");
            K("opt.fps30", "30 FPS", "30 FPS");
            K("opt.fps40", "40 FPS", "40 FPS");
            K("opt.fps60", "60 FPS", "60 FPS");

            K("toast.saved", "已保存", "Saved");
            K("toast.reset", "当前页已恢复默认", "Tab defaults restored");
            K("toast.hashRecorded", "已记录游戏文件哈希", "Game file hash recorded");
            K("toast.gameFound", "已找到游戏目录", "Game folder found");
            K("toast.diag", "诊断预设已开启", "Diagnostics preset enabled");
            K("dialog.browse", "选择包含 game_scarlett_master.exe 的游戏目录", "Select the game folder containing game_scarlett_master.exe");
            K("dialog.noGame", "没有在该文件夹找到 game_scarlett_master.exe。", "game_scarlett_master.exe was not found in that folder.");
            K("dialog.error", "出错了", "Something went wrong");
            K("dialog.notFoundScan", "没有扫描到游戏目录，请手动选择。", "No game folder was found — please browse manually.");
            K("dialog.larpMissing", "缺少 larp 运行时（Larp\\bin\\larp.exe）。现在打开 larp 构建下载吗？",
              "The larp runtime is missing (Larp\\bin\\larp.exe). Open the larp build downloader now?");

            K("maint.oldBuild.title", "旧版 larp 构建", "Old larp builds");
            K("maint.oldBuild.desc", "bin 下有 {0} 个 larp 构建/备份，共 {1}", "{0} larp builds/backups in bin, {1} in all");
            K("maint.oldBuild.none", "没有可删除的旧构建", "No old builds to delete");
            K("maint.oldBuild.button", "一键删除", "Delete all");
            K("maint.oldBuild.confirm", "将删除 bin 下 {0} 个 larp 构建/备份，共 {1}；data、cache 与 options.ini 不受影响。继续？",
              "This deletes {0} larp builds/backups in bin, {1} in all; data, cache and options.ini are untouched. Continue?");
            K("maint.oldBuild.done", "已删除 {0} 个文件，释放 {1}", "Deleted {0} files, freed {1}");
            K("footer.disclaimer", "非官方启动器 · 与 Rockstar Games 无关 · 仅在本机使用",
              "Unofficial launcher · not affiliated with Rockstar Games · local use only");
            K("footer.build", "larp {0}", "larp {0}");
            K("footer.logs", "日志文件夹", "Log folder");
            K("footer.openLarp", "打开部署目录", "Open deploy folder");
            K("cmd.button", "复制启动命令", "Copy launch command");
            K("cmd.title", "启动命令", "Launch command");
            K("cmd.text", "可执行文件：{0}\r\n工作目录： {1}\r\n参数：     {2}",
              "Executable: {0}\r\nWorking directory: {1}\r\nArguments: {2}");
            K("cmd.copy", "复制", "Copy");
            K("cmd.save", "保存为 PIX 启动.cmd", "Save as PIX launch .cmd");
            K("cmd.close", "关闭", "Close");
            K("cmd.copyToast", "已复制，可直接粘贴到 PIX 的 Command Line Args", "Copied — paste into PIX's Command Line Args");
            K("cmd.noGameDir", "还没有设置游戏目录：先选择包含 game_scarlett_master.exe 的文件夹。",
              "No game folder yet: choose the folder containing game_scarlett_master.exe first.");
            K("cmd.saveDone", "已保存：{0}", "Saved: {0}");
            K("cmd.saveFail", "保存失败：{0}", "Save failed: {0}");
            K("cmd.pixFileName", "PIX 启动.cmd", "PIX launch.cmd");
            K("cmd.pixFilter", "批处理 (*.cmd)|*.cmd", "Batch file (*.cmd)|*.cmd");
            K("common.min", "最小化", "Minimize");
            K("common.close", "关闭", "Close");
            K("common.refresh", "刷新", "Refresh");
        }

        public static string T(string key)
        {
            var d = Lang == "en" ? En : Zh;
            string v;
            if (d.TryGetValue(key, out v)) return v;
            if (Zh.TryGetValue(key, out v)) return v;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            try { return string.Format(T(key), args); }
            catch { return T(key); }
        }

        public static bool IsChinese
        {
            get { return Lang != "en"; }
        }
    }
}
