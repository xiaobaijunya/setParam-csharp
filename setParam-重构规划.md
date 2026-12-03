# setParam 重写规划（高性能 / 跨平台）

> 目标：保留 setParam 的全部核心工作流（打开声库 → 看波形/频谱 → 调 5 个原音参数 → 保存 oto.ini → 批量自动估算），
> 但把"加载慢、改一个数字就卡、拖动参数线掉帧"这三个问题从架构上消灭掉。
>
> 本文基于对 `setParam-english-4.0-b170506` 全部源码的静态分析写成，所有瓶颈结论在 M0 阶段用探针实测复核。

---

## 1. 现状摸底

### 1.1 技术栈

| 项目 | 内容 |
| --- | --- |
| 语言/运行时 | Tcl 8.6.4 + Tk 8.6.4（`tclkit` / `starpack` 打包成单文件 `setParam.exe`，3.3 MB） |
| 音频与绘图 | Snack 2.2（waveform / spectrogram / pitch / power / 播放，全部画在 Tk canvas 上） |
| 控件 | Tktable（参数表）、tkdnd 2.8（拖放） |
| 外部进程 | `tools/sox/sox.exe`、`modifyPre.exe`、`frame.exe`、`mfcc.exe`、`wavdump.exe`、`window.exe`、`plugins/utau_lib_analyze110/utau_lib_analyze.exe` |
| 算法库 | SPTK 3.5（原音分析）、Snack 内建 ESPS 音高提取、自写 FIR 系数（`hpf-2500-31.txt` / `lpf-4000-31.txt`） |
| 授权 | GPL（重写版必须继续 GPL） |

### 1.2 代码规模

| 文件 | 行数 | 说明 |
| --- | ---: | --- |
| `source/setParam.tcl` | 1,082 | 入口、窗口搭建、**全部键鼠绑定、菜单** |
| `source/proc-setParam.tcl` | 10,484（**204 个 proc**） | 业务逻辑、绘图、撤销、估算、批量工具，单文件巨型脚本 |
| `source/globalVar.tcl` | 372 | 全局配置数组（`v` `f0` `power` `estimate` `genParam` …） |
| `source/proc-plugin.tcl` | 401 | 插件协议 |
| `source/tools/*.c` | 698 | `wavdump.c`、`modifyPre.c`（小而独立，易移植） |
| `message/*.tcl` | 653 | 界面文案（i18n 资源，可直接转 JSON） |

### 1.3 数据与文件格式（兼容性红线）

```text
oto.ini  (Shift-JIS / CP932)
  <wav文件名>=<别名>,<S>,<C>,<E>,<P>,<O>
  例: a.wav=あ,50,90,200,70,30

同目录附属文件
  oto-comment.txt      逐行注释（与 oto.ini 同序）
  setParam-cache.ini   缓存
  setParam-backup.ini  自动备份
setParam-init.tcl      用户配置（Tcl 数组序列化，需迁移到 TOML/JSON）
setParam-setting.ini   路径历史
plugins/inParam.txt    插件握手文件（6 行文本，Tcl 风格路径 "C:/foo/bar"）
```

参数表固定 8 列：`0 文件名 | 1 S | 2 O | 3 P | 4 C | 5 E | 6 别名 | 7 注释`（`paramUsizeC = 8`）。

### 1.4 "卡"到底卡在哪（按影响排序）

| # | 瓶颈 | 证据 | 后果 |
| --- | --- | --- | --- |
| 1 | **`Redraw` 是全量重建** | `proc Redraw`（行 7775）：先 `$c delete obj / delete axis`，再重建 waveform、spectrogram、power、F0、坐标轴；`$opt` 参数只影响 F0 缓存判断，**任何一次调用都等于全量** | 缩放、改窗口大小、切样本都触发整条链路 |
| 2 | **频谱每次都重算 FFT** | `$c create spectrogram …` 由 Snack 在调用时做 FFT（512 点 / Hamming / 8 kHz 上限），>30000 px 才分块 | 长样本缩放一次几百毫秒起步 |
| 3 | **F0 / Power 同步阻塞 UI** | `sndF0 pitch -method ESPS`、`snd power` 直接在主线程调用，只用 `f0(fid)`（文件名）做缓存 | 切样本 200–800 ms 白屏；来回切换重复计算 |
| 4 | **每个帧一个 canvas item** | F0 每帧 `create oval`，Power 每帧 `create line`（行 7903、8046） | 30 s 样本 → 数千 item，重绘/命中测试线性变慢 |
| 5 | **巨大 canvas 区域** | 画布 `scrollregion` 上限 48000 px，波形是整宽的 Snack 图像 item | Tk 8.6 纯软件光栅，配大图 + 多 item，拖动时每帧都要重合成 |
| 6 | **拖动事件不合并** | `<Motion>` / `<B1-Motion>` 每个事件直接跑 `setParam` → 参数约束 + `paramS2paramU` + `RedrawParam` | 高采样率鼠标下每秒上百次 Tcl 解释执行 |
| 7 | **撤销用字符串快照** | `pushUndo`（行 10121）：`array set`/`array get` 把参数数组序列化成 Tcl 字符串，`whl` 连整个 `v` 打包；上限 50 MB / 权重 8 | 大表（数千行）一步 `all` ≈ 数十毫秒、内存翻倍 |
| 8 | **表格每敲一个字符就全链路** | Tktable `-validate` → `changeParam` → `pushUndo` + 可能遍历 4 列重算 + `RedrawParam` | 连续输入数字明显掉字/延迟 |
| 9 | **加载路径同步且串行** | `glob` + `lsort` + `initParamU` + 逐行 `array set`；`readWavFile` 整段读盘 | 1000 个 wav 的声库启动 1–3 s |
| 10 | **批量估算每文件开进程** | `exec sox.exe …`、`exec modifyPre.exe …`（行 6144、3775），逐个 spawn，Tcl 里跑循环 | 100 个样本的自动估算要几分钟 |

结论：**不是"Tcl 太慢"这么简单，而是"全量重绘 + 主线程算 DSP + 字符串化快照"三件事叠在一起**。换语言只是必要条件，架构必须一起换。

---

## 2. 选型

### 2.1 需求排序（按你的原话）

1. **运行要快**：拖动 120 Hz 不掉帧；缩放 < 1 帧；切换样本 < 50 ms 可交互。
2. **跨平台**：Windows 为主，最好 macOS / Linux 能跑。
3. **加载快**：大目录、大 oto.ini 秒开。
4. 隐式需求：日文输入法、日语/Shift-JIS 文件、剪贴板、右键菜单、可分发（双击即用）。

### 2.2 候选对比

| 方案 | 运行性能 | 绘图性能 | 表格/文本/IME | 跨平台 | 二进制体积 | 开发速度 | 结论 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Rust 核心 + Tauri 2 + Svelte** | ★★★★★（原生多线程） | ★★★★★（Canvas2D/WebGL2） | ★★★★★（HTML 天然强） | Win/mac/Linux | 8–15 MB | ★★★☆ | **推荐** |
| Rust + egui | ★★★★★ | ★★★★（GPU，立即模式） | ★★（表格/IME 要自造） | 三平台 | 8–12 MB | ★★★ | 备选（想单语言时） |
| C++ / Qt 6 | ★★★★★ | ★★★★★ | ★★★★ | 三平台 | 40–80 MB | ★★ | 成熟但重 |
| C# / Avalonia (.NET 9) | ★★★★ | ★★★★（Skia） | ★★★★★ | 三平台 | 30–60 MB（自包含） | ★★★★★ | 单人最快出活 |
| Flutter (Dart) | ★★★★ | ★★★★ | ★★★（桌面文本/表格一般） | 三平台+移动 | 25–40 MB | ★★★★ | 不推荐 |
| Python + PySide6 | ★★☆ | ★★★★ | ★★★★ | 三平台 | 60 MB+ | ★★★★★ | 性能不达标 |
| 继续给 Tcl 打补丁 | ★★ | ★★ | ★★★★ | 实际仅 Win | 3 MB | — | 见 §7 Plan B |

### 2.3 推荐：Rust + Tauri 2 + Svelte 5 / TypeScript

**为什么是这个组合**

- **性能分层放对位置**：解码 / FFT / 音高 / 滤波 / 批量估算这些 CPU 密集且可并行的活放 Rust（`rayon`），比 Tcl 快 1–2 个数量级，且能真正多线程；UI 渲染和交互放 Web，Canvas2D + WebGL2 走 GPU，60/120 fps 无压力。
- **表格和文本正是 Web 的强项**：8 列 × 数千行的虚拟滚动表格、单元格编辑、IME、复制粘贴矩形选区、右键菜单、多语言，全部有成熟轮子，比在 egui 里造轮子快得多。而这恰恰是 Tcl 版最"能用但难维护"的部分。
- **跨平台真实**：Tauri 2 在 Win 用 WebView2、mac 用 WKWebView、Linux 用 WebKitGTK；Rust 侧代码完全共享。原版虽然 Tcl/Tk 名义跨平台，但硬编码了 `C:/Program Files/UTAU/...`、`.exe` 工具链和 Snack 2.2，实际只能跑 Windows。
- **分发**：`tauri build` 出 MSI/NSIS（~10 MB）、.dmg、.AppImage；Rust 核心同时可以编出 `sp-cli`，批量处理和无头自动化测试共用一套代码。
- **风险可控**：核心算法在一个不依赖 UI 的 crate 里，先用 CLI + golden 文件对齐旧版输出，UI 后接，不会"写到一半发现算法不对"。

**唯一代价**：要会一点 Rust + 一点 TS。如果更看重"一个人尽快写完"，替代方案是 **C# / Avalonia**（第 2.2 节表格里开发速度满星），性能目标也能达到，只是长期单二进制分发和 DSP 生态略逊。

> ⚠️ **本节结论已被 §15.4 修订**：当"波形像素级一致 + 插件模式秒启动 + 单人尽快完成"三条同时成立时，推荐改为 **C# + Avalonia + .NET 10 NativeAOT**，Tauri 退出竞争。请先读 §10（启动）与 §13（波形一致性）、§15（成本对比），再回看本节。

### 2.4 关键技术选型明细

| 关注点 | 选择 | 备注 |
| --- | --- | --- |
| WAV 解码 | `hound`（PCM/float）或 `symphonia`（更多格式） | 保留 8/16/24/32-bit、单/双声道混单 |
| 重采样 | `rubato` | 播放与目标采样率转换 |
| FFT | `realfft` + `rustfft` | 频谱瓦片、MFCC 用 |
| 音频输出 | `cpal`（低延迟，WASAPI/CoreAudio/ALSA） | 设备选择、采样率协商；需要时加 `rubato` 重采样 |
| 文件编码 | `encoding_rs`（SHIFT_JIS） | oto.ini / comment 双向兼容 |
| 配置 | `serde` + `toml` | 替代 `setParam-init.tcl`，并提供一次性迁移器 |
| 并行 | `rayon` | 声库扫描、批量估算 |
| 前端 | Svelte 5 + TypeScript + Vite | 轻、无虚拟 DOM 开销 |
| 表格 | TanStack Table（headless）+ 自写虚拟滚动 | 只渲染可见行 |
| 波形/频谱 | Canvas2D（包络、网格、参数线）+ WebGL2（频谱纹理） | 分层绘制，见 §3.2 |
| 打包 | Tauri 2 bundler | MSI/NSIS/dmg/AppImage |
| 测试 | `insta`（快照）+ golden oto.ini 语料 | 见 §6 |

---

## 3. 目标架构

### 3.1 分层

```text
┌──────────────────────────────────────────────────────────────┐
│ web/  Svelte 5 + TS                                          │
│  ├─ 声库列表 / 参数表（虚拟滚动，8 列）                       │
│  ├─ 波形视图：Canvas2D 分层（底图 / 网格 / 参数线 / 播放头）   │
│  ├─ 频谱视图：WebGL2 纹理（瓦片拼接）                         │
│  ├─ 菜单 / 对话框 / 快捷键 / i18n(JSON)                       │
│  └─ 状态：UI 只存视图状态，模型真值在 Rust                     │
└───────────────▲──────────────────────────┬───────────────────┘
       命令(JSON)│                          │二进制通道(字节/共享内存)
                │                          ▼
┌───────────────┴──────────────────────────────────────────────┐
│ crates/app  (Tauri 命令层：薄，只做编排 + 事件推送)            │
├──────────────────────────────────────────────────────────────┤
│ crates/oto    模型 · Shift-JIS 读写 · 撤销/事务 · 参数约束     │
│ crates/dsp    包络金字塔 · 频谱瓦片 · F0 · Power · FIR · 过零   │
│ crates/audio  解码 · 播放 · 设备 · 波形缓存                    │
│ crates/batch  批量工具(别名转换/切wav/DC/合并/CV·VCV生成)      │
│ crates/plugin 外部插件协议兼容(inParam.txt)                    │
│ crates/cli    sp-cli：批量 + 回归测试入口                      │
└──────────────────────────────────────────────────────────────┘
```

### 3.2 让"拖动 / 缩放"不再卡的三件事

1. **包络金字塔（Envelope Mipmap）**
   解码后一次性构建多级 min/max 金字塔（1×、2×、4×、8×、…、1024×）。
   任意缩放级别只需选一层，按当前可见窗口取像素列 → **绘制成本只与视口宽度有关，与样本长度、缩放倍率无关**。
   旧版每次缩放都让 Snack 重新生成整宽波形图像，这是最大浪费。

2. **频谱瓦片缓存（Spectrogram Tiles）**
   按时间切块（如 0.5 s/块）× 固定 FFT 参数预计算，产出 RGBA 纹理块。
   - LRU 缓存（按声库总预算，如 256 MB）；
   - 缩放只做纹理采样，不重算 FFT；
   - 仅在 **换文件 / 改 FFT 参数（长度、窗、上限频率、对比度）** 时作废；
   - 后台线程按可见范围优先计算，先出低分辨率占位再细化。

3. **分层画布 + 事件合并**
   - 底层：波形/频谱位图（只在视图尺寸或数据变化时重画）；
   - 中层：参数线/色块（拖动时**只重画这一层**）；
   - 顶层：播放头/选区。
   - `pointermove` 合并到 `requestAnimationFrame`（每帧最多一次）；
   - 参数约束（S/C/E/P/O 互相不能越界、`setS`/`setP`/`blockBroom` 三种模式）写成 Rust 纯函数，立即返回，可单测。

### 3.3 让"编辑"不再卡的两件事

1. **撤销改为区间快照 + 命令**
   旧版把整个数组序列化成字符串（50 MB 上限、字符串长度计费）。
   新版：`EditOp { Rows(Vec<RowId>, RowBefore), Rect(range), Cell(..), All }`，直接存结构体，内存按需分配；`undo/redo` 只回放受影响的区间。
   语义对齐旧版 6 种类型：`whl / all / row / col / rct / cel`，`agn` 合并逻辑保留（连续拖动只算一步）。

2. **表格编辑**：单元格在本地状态里即时回显，`commit` 一次 IPC（防抖 16 ms），提交后才进撤销栈；旧版每敲一个字符就 `pushUndo` + 全链路重算。

### 3.4 加载路径

```text
选目录
 └─ rayon 并行: 枚举 wav 名（不读文件内容）
 └─ 解析 oto.ini（Shift-JIS，单遍，~1 MB / 10 ms）
 └─ 合并: 有 oto 行用 oto，无则占位
 └─ 只对"当前样本"解码 + 建金字塔 + 起后台 F0/频谱任务
 └─ 其余样本惰性加载（切换时按需，LRU 保留最近 8 个）
```
旧版一次性 `glob` + 建全量数组，`readWavFile` 在 UI 线程同步读盘。

---

## 4. 性能预算（验收标准）

| 场景 | 旧版（静态分析估计） | 新版目标 | 验收方法 |
| --- | ---: | ---: | --- |
| 冷启动到可交互 | 0.8–2.5 s | 原生 < 150 ms；Tauri 首次 < 600 ms、常驻后 < 100 ms（见 §10） | 计时打点，10 次取 P95 |
| 打开 1000 wav 声库 | 1–3 s | **< 400 ms** | 同上 |
| 切换样本 → 波形+参数线可动 | 200–800 ms | **< 50 ms** | 事件时间戳 |
| 切换样本 → F0/频谱补齐 | 同步阻塞 | **< 300 ms 后台渐进**，UI 不阻塞 | 帧间隔监控 |
| 拖动参数线 | 掉帧（估 30–60 fps 抖动） | **稳定 120 fps，单帧 < 4 ms** | DevTools Performance / 自建帧统计 |
| 滚轮缩放 | 300 ms–2 s | **< 33 ms** | 同上 |
| 表格输入数字 | 每键 20–80 ms | **< 8 ms** | 同上 |
| 撤销 / 重做一步 | 50–500 ms（大表） | **< 10 ms** | 单元测试 + 计时 |
| 批量自动估算 100 个样本 | 分钟级 | **快 10–30×** | 固定语料基准 |
| 常驻内存（1000 行声库） | — | **< 400 MB**（含纹理/音频缓存） | 任务管理器 |

> 旧版数字是代码结构推算的区间，M0 阶段先用实测替换，再作为回归基线。

---

## 5. 里程碑

假设 1 人、每周 10–15 小时投入；并行度低，工期按自然周。

| 阶段 | 内容 | 产出 | 工期 |
| --- | --- | --- | --- |
| **M0 探针** | ① 用 Tcl `time` / `profiler` + Windows ETW 实测旧版 5 个场景；② 搭 Tauri 骨架，做一个"30 s 波形 + 1000 条参数线 + 拖动"的渲染 spike，量 120 fps 是否达标；③ 验证 oto.ini Shift-JIS 往返、WebView2 可用性 | 性能基线报告 + spike 结论 → **决策门** | 2 周 |
| **M1 核心** | `crates/oto`：模型、解析/序列化、约束、撤销；`sp-cli`：`parse`/`save`/`diff`；golden 语料回归 | oto.ini 字节级兼容（除换行符差异需显式确认） | 3 周 |
| **M2 只读浏览** | 目录打开、列表、波形金字塔、缩放/平移、时间轴/电平轴、播放（`cpal`）、播放头 | 可替代旧版"看"的部分 | 4 周 |
| **M3 编辑** | 参数线拖动（F1–F5/Alt 变体）、8 列表格、矩形选择/复制粘贴、行复制删除、撤销重做、保存/自动备份、快捷键全表 | **日常改原音已可用** | 4 周 |
| **M4 分析** | 频谱瓦片、F0（pYIN/YIN 起步，向旧 ESPS 结果对齐）、Power、音叉/目标线、三种播放范围、合成试听（调 UTAU `resampler.exe` 或内置重采样） | 分析面板完整 | 4 周 |
| **M5 批处理 + 兼容** | 单音/连音自动估算（含 HPF/LPF、过零、母音判定）、别名批量转换、切 wav、DC 去除、oto 合并、ust 读取筛选、插件协议兼容层、i18n 迁移 | 与旧版功能对齐 | 4 周 |
| **M6 收尾** | 打包三平台、性能复测、交互打磨、文档、可选的"导入旧配置"向导 | 可发布 v0.1 | 2 周 |

合计约 **23 周（5–6 个月）**；若只求"Windows 上单人可用"，砍到 M0–M3 + M6 的裁剪版约 **12–13 周**。

---

## 6. 兼容性与测试策略

### 6.1 必须对齐的行为（顺序即优先级）

1. **oto.ini 读写**：字段顺序 `alias,S,C,E,P,O`、小数位数（旧版 `cut3`，3 位）、负值/`_UNSET_`/空别名、编码 SHIFT_JIS（含 `-comment.txt`）。
2. **参数约束**：S↔C,E,P,O 的挤压规则、`setS`（是否连带移动）、`setP`（是否保持相对位置）、`blockBroom`、`minusO`（O 可否为负）。
3. **撤销粒度**：一次拖动 = 一步；连续输入 = 合并（`agn`）。
4. **快捷键与鼠标**：`setParam.tcl` 里约 90 条绑定是可用性核心，逐条列成对照表（含 vi-like 的 h/j/k/l 数字键别名）。
5. **插件协议**：`plugins/*/plugin.txt` + `inParam.txt` 6 行格式 + `%S %s %R %r %f %p %n %l` 展开 + Tcl 风格路径（`C:/...`）。**建议保留为兼容层**，否则现有第三方插件全部失效。
6. **配置迁移**：`setParam-init.tcl`（Tcl 数组）→ `config.toml`，写一次性转换器，保留未知键。

### 6.2 测试

- **golden 语料**：准备 3 个真实声库（CV 单音、VCV 连音、带子文件夹），旧版输出的 oto.ini / comment / 估算结果全部入库；新版跑 `sp-cli` 对比，要求**语义完全一致**（数值容差 0 或显式白名单）。
- **DSP 对齐**：F0/Power 与旧版逐帧比对，允许 ±3% 偏差（算法不同），偏差超限的样本进报告；提供"旧算法兼容模式"开关。
- **UI 回归**：Playwright 驱动 Tauri 窗口做关键路径（打开 → 改 S → 撤销 → 保存 → 重开校验）。
- **性能回归**：CI 跑固定语料的切换/缩放/批量基准，超预算即失败。

---

## 7. Plan B：如果暂时不重写

若想先止血，Tcl 版可以做 5 处改动，预计 2–4× 提升，但天花板明显（语言 + 全量重绘架构仍在）：

1. F0/Power 抽到后台线程（Tcl Thread 扩展 + Snack 线程安全需验证），先出波形再补曲线；
2. 频谱按 FFT 参数 + 文件名缓存为 Tk photo，缩放只做图像缩放，不重算；
3. `Redraw` 拆成 `Redraw scale`（仅轴）/`Redraw wave`/`Redraw spec`，各自判断脏区；
4. `<Motion>` 合并：只在 `after idle` 里跑一次 `setParam`；
5. `pushUndo all/whl` 改为只存差异行，`undoLimitStrLen` 按实际结构计费。

这条路适合"先让旧版能用"，不适合作为长期方案。

---

## 8. 风险清单

| 风险 | 影响 | 应对 |
| --- | --- | --- |
| Rust 学习曲线 | 进度 | 先用 `sp-cli` 打通数据层，UI 层薄；关键算法可先照抄旧 Tcl 逻辑再优化 |
| ESPS 音高算法无法完全复刻 | F0 结果差异 | pYIN/YIN 起步 + 与旧版对比报告；提供兼容模式与参数面板 |
| WebView2 在旧 Win7/8 缺失 | 装机失败 | 安装包内置引导；或用 egui 版兜底（核心 crate 不变） |
| 插件生态断裂 | 用户流失 | `crates/plugin` 保留原协议（含 Tcl 路径风格与空格拆分怪癖） |
| 快捷键/交互细节遗漏 | 手感变差 | 把 `setParam.tcl` 的 90 条绑定做成对照 checklist，逐条勾 |
| 大文件内存 | 崩溃 | 包络金字塔 + 纹理 LRU + 只解码当前样本，预算上限可配 |
| 音频延迟/设备兼容 | 试听体验 | `cpal` + 可切 WASAPI 共享/独占；采样率不匹配走 `rubato` |
| GPL 传染 | 授权 | 全项目 GPL-3.0；选 MIT/Apache 的 Rust crate 与 Tauri 均兼容 |

---

## 9. 目录结构（建议）

```text
setparam-rs/
├─ Cargo.toml                # workspace
├─ crates/
│  ├─ oto/                   # 模型 + 编解码 + 撤销 + 约束
│  ├─ dsp/                   # 金字塔/FFT/F0/Power/FIR/过零/合成
│  ├─ audio/                 # 解码/播放/设备/缓存
│  ├─ batch/                 # 批量工具
│  ├─ plugin/                # 外部插件兼容
│  ├─ cli/                   # sp-cli
│  └─ app/                   # Tauri 命令 + 事件
├─ web/                      # Svelte 5 + TS
│  ├─ src/routes/
│  ├─ src/lib/wave/          # 分层 canvas 渲染
│  ├─ src/lib/table/         # 虚拟表格
│  └─ src/i18n/*.json        # 由 message/*.tcl 转换
├─ tests/golden/             # 声库语料 + 期望输出
└─ docs/perf.md              # 基线与回归结果
```

---

## 10. 启动延迟专项：插件模式、常驻热进程、以及"Web 是不是更快"

这一节回答两个问题：**（1）每次从 UTAU 调起插件都要秒开，Web 方案能做到吗？（2）Avalonia 的性能真的不如 Web 吗？**

### 10.1 插件模式的真实生命周期（源码事实，不是猜测）

| 步骤 | 源码位置 | 行为 |
| --- | --- | --- |
| UTAU 以 `.ust` / `.tmp` 路径启动 setParam | `setParam.tcl` 行 202（`regexp {\.(ust\|tmp)$}`） | 参数被识别为插件调用 |
| `utaup_readUst` | `proc-plugin.tcl` 行 15 | 置 `ustData(pluginMode) = 1`，解析歌词、音高、`voiceDir`、`cacheDir` |
| 只挑出相关的 oto 行 | 同上 行 112–173 | 生成 `tmp-setParamPlugin-oto.ini`，界面里 **`.` 列表被裁掉、部分菜单禁用** |
| 用户编辑 | `setParam.tcl` 行 929 | `pluginMode` 下隐藏保存目录按钮等 |
| 关闭时写回 | `proc-setParam.tcl` 行 8682 `Exit` → `utaup_updateTargetParamFile` | 弹"覆盖保存？"，把改动合并回各 `oto.ini` |

**结论**：每次从 UTAU 双击原音编辑，都是一个**全新进程**，启动那段是纯等待、纯冷启动；但窗口打开后会活几十秒到几分钟，期间的重活（频谱、F0、解码）完全可以后台算。

所以"秒开"要拆成两个指标：

| 指标 | 目标 | 说明 |
| --- | --- | --- |
| `exec → 窗口出现且可点` | **< 150 ms**（理想）/ 300 ms（可接受） | 用户唯一能感知的"卡不卡" |
| `exec → 波形+参数线就绪` | **< 400 ms** | 采样缓存可再压到 100 ms 内 |
| `exec → 频谱/F0 补齐` | 不阻塞，< 1 s 后台补完 | 骨架先出 |

### 10.2 各栈的冷启动与内存预期（估算区间，M0 必须实测替换）

| 方案 | 冷启动到首帧 | 二次启动（同会话） | 常驻内存 RSS | Win7/8 兼容 | 备注 |
| --- | ---: | ---: | ---: | --- | --- |
| 旧 Tcl 版（现状） | 800–2500 ms | 800–2000 ms | 60–120 MB | ✅ | tclkit 解包 + 插件扫描 + 文本文件 |
| Rust + egui | **40–120 ms** | 40–100 ms | 80–150 MB | ⚠️（需自建） | 无运行时，GPU 初始化即全部成本 |
| C++ / Qt Widgets | 100–250 ms | 100–200 ms | 90–160 MB | ✅ | 依赖打包较重 |
| C# / Avalonia | 150–400 ms | 100–250 ms | 100–180 MB | ⚠️（net8 需 Win10+） | 含 JIT；ReadyToRun 可降到 100–250 ms |
| Tauri 2 + WebView2 | **250–600 ms** | 150–300 ms | **180–300 MB（多进程）** | ❌（需 WebView2） | Chromium 子进程 4–6 个 |
| Flutter Desktop | 200–500 ms | 150–300 ms | 150–250 MB | ❌ | 引擎初始化 |

> 这些数字是架构层面的合理估算，**不要当承诺**：M0 阶段在同一台机器上用 `Measure-Command` 跑 20 次取 P50/P95。

### 10.3 Web 方案能做到"秒开"吗

**能到"1 秒内可用"，但做不到"无感"。** 关键事实：

- Tauri 的资源是**本地打包**的，不走网络，所以"web = 慢"不是加载问题；
- 真正的固定成本是 **WebView2 初始化**（Chromium 内核起来、起子进程、建立 IPC），150–300 ms 起步，冷开机后第一次更慢；
- 后续每次都得重新付一遍，除非用 §10.5 的常驻进程方案；
- **额外风险**：WebView2 在 Win10/11 由 Edge 自带，Win7/8 没有。UTAU 用户里老机器比例不低，这一条可能直接毙掉 Tauri。

结论：**Tauri 裸跑 = 300–600 ms**，达不到"秒开"的体感目标；但它可以通过懒加载 + 常驻进程把**第二次及以后**压到 100 ms 级。

### 10.4 "Avalonia 不如 Web"——这个判断不成立

拆开四层看：

| 维度 | Tauri / Web | C# / Avalonia | 谁赢 |
| --- | --- | --- | --- |
| 绘制 1 张波形位图 + 几十条线 | Canvas2D（Skia 光栅）/ WebGL2 | Skia + GPU 合成 | **平**，都是过剩性能 |
| 每帧几千个图元 | 会掉帧 | 也会掉帧 | **平**（正确做法都是预渲染成位图/纹理，两者都支持） |
| 冷启动 | 250–600 ms | 150–400 ms | **Avalonia** |
| 常驻内存 | 180–300 MB（多进程） | 100–180 MB（单进程） | **Avalonia** |
| 大表格/日文 IME/文本排版/富交互 | HTML 生态成熟 | 够用但要写 | **Web** |
| 打包与运行时依赖 | 依赖系统 WebView2 | 自包含或依赖 .NET | 各有取舍 |
| 跨平台一致性 | 三个 WebView 内核，行为有差异 | 一套 Skia，行为一致 | **Avalonia** |

也就是说：**渲染帧率不是这两者的分水岭**——你这个应用的绘制量（1 张波形图 + 1 张频谱纹理 + 十几条参数线）对两者都太轻了。真正的差异在**启动、内存、老系统兼容、UI 工程效率**。

而且注意方向：**越追求"秒开"，越应该往原生走**（egui / Qt / Avalonia），而不是往 Web 走。Web 的优势是"写 UI 快、交互细节多"，不是"启动快"。

### 10.5 真正的"秒开"：常驻热进程 + 极薄启动器

不管前端用哪个框架，**这一招才是把启动延迟变成确定性的关键**（且对框架中立）：

```text
UTAU ──exec──► setparam-plugin.exe   (Rust，5–15 ms 启动，唯一被 UTAU 等待的进程)
                    │
                    │ 连接命名管道 \\.\pipe\setparam-daemon
                    │ 发送 { ustPath, sessionId, argv }
                    ▼
            setparam-daemon.exe       (常驻：UI 全在这里，框架初始化只付一次)
                    │ 立即唤起窗口（< 50 ms），带回上次的声库/样本缓存
                    │ 用户编辑 → 写 oto.ini → 回 send { done, exitCode }
                    ▼
              启动器收到 done → 退出（exit 0）
              UTAU 认为"插件结束"，继续原来的流程
```

要点：

- **语义不变**：启动器保持存活直到编辑结束，UTAU 仍然看到"进程退出 = 插件完成"，不需要改 UTAU 侧任何东西。
- **代价只付一次**：daemon 冷启动的那 300–600 ms 只在开机后第一次发生；之后每次调起 < 100 ms。
- **兜底**：管道连不上 / daemon 崩溃 → 启动器直接原地跑完整版（退化成现在的行为，不会坏）。
- **单实例**：daemon 只允许一个，第二次调起直接激活已有窗口并切到对应行。
- **可选**：登录时预热（计划任务或托盘自启），把"第一次"也藏起来。
- **成本**：约 1–1.5 周（IPC 协议 + 会话管理 + 兜底 + 关闭语义）。

### 10.6 更新后的选型建议（按"启动优先"重排）

```text
插件模式是否一等公民（每次 <300 ms、Win7/8 也要跑）？
├─ 是 → 原生 UI
│        ├─ 你熟 C#  → Avalonia（自包含发布 / net472 兼容老系统）+ 常驻 daemon
│        └─ 接受 Rust → egui（启动最快，40–120 ms）+ 常驻 daemon
└─ 否（只 Win10+，能接受 300–600 ms 首次）→ Tauri 2 + Svelte + 常驻 daemon + 懒加载
```

**修正上一版的说法**：如果"秒启动"是第一优先级，我原来把 Tauri 排第一是不对的——应该优先 **Avalonia 或 egui**。Tauri 仍然值得选的理由是 UI 开发效率和表格/文本体验，但那就必须接受"首次 300–600 ms"，并靠常驻进程把日常调用压到 100 ms 级。

---

## 11. 需要你确认的五件事

1. **启动优先级**：插件模式多久用一次？是否必须 `<300 ms`，还是"1 秒内"就行？（这条直接决定原生 vs Tauri）
2. **目标平台**：只要 Windows，还是必须 Win + macOS + Linux？需要兼容 Win7/8 吗？
3. **插件兼容**：现有 `plugins/` 下的外部 exe 插件是否必须继续可用？（必须 → 保留协议层，约 +1 周）
4. **技术栈偏好**：可接受 Rust 吗？如果更熟 C#，**Avalonia** 是更稳的选择，架构与里程碑不变。
5. **范围**：是否保留录音相关（OREMO 遗留）功能？原版里录音部分已被弱化，建议直接砍掉。

---

## 12. M0 第一周待办（可直接开工）

- [ ] 用旧版开一个真实声库，录 5 段 ETW/xperf 与 Tcl `time`：启动、开目录、切样本、拖动、缩放。
- [ ] 用 `Measure-Command` 量旧版从 UTAU 插件调起的 20 次启动耗时（P50/P95），作为硬基线。
- [ ] `cargo new --workspace`，建 `crates/oto`，实现 oto.ini 解析/保存 + 往返测试（先跑通 3 个真实 oto.ini）。
- [ ] 做三个"空窗口"最小样例并量冷启动：egui / Avalonia / Tauri，同机 20 次取 P50/P95。
- [ ] `pnpm create tauri-app`，画 30 s 波形 + 1000 条竖线，用 Performance 面板量拖动帧时间。
- [ ] 用 `realfft` 生成一张 30 s 频谱纹理，量生成耗时与显存占用。
- [ ] 决策门：启动 P95 < 150 ms 且 spike 单帧 < 4 ms → 按该栈推进；启动不达标就直接上常驻 daemon 方案（§10.5）。

---

## 13. 波形"效果完全一致"：可以做到像素级

### 13.1 结论

**可以，而且是像素级一致，不是"很像"。** 原因：Snack 的 `waveform` 是**纯软件光栅**、1px 线宽、无抗锯齿、无插值、无次像素定位。它的绘制算法全部在 `jkCanvWave.c` 的 `ComputeWaveCoords()` + `DisplayWave()` 里，不到 100 行，可以逐行移植。

参考源码：[snack 2.2.10 `generic/jkCanvWave.c`](https://sources.debian.org/src/snack/2.2.10.20090623-dfsg-10/generic/jkCanvWave.c/)

### 13.2 必须照抄的 7 个细节（漏一个就会"看起来不对"）

| # | 细节 | 源码位置 | 说明 |
| --- | --- | --- | --- |
| 1 | **每像素列取一段样本** | `ComputeWaveCoords` | `nPoints = width`（=`int(sndLength*pps)`），第 i 列取 `[ssmp + (int)(i*fraq), ssmp + (int)((i+1)*fraq)]`，`fraq` 是 **float**，相邻列**重叠 1 个样本** |
| 2 | **min/max 的初值与多声道** | `WaveMaxMin` | 初值 `-8388608 / 8388607`；`-channel -1` 时把各声道**相加后除以声道数（float）**；`-limit` 命中时截断 |
| 3 | **竖轴缩放是"粘滞"的** | `ComputeWaveCoords` | `maxv/minv` 从 `sound->maxsamp/minsamp` **起步**，且只增不减（`if (maxv < wtop) maxv = wtop`）。**同一个 Sound 对象上缩放/重画，竖轴不会回缩**，只有换文件才重置。这个 quirk 必须复刻，否则 autoscale 下的高度对不上 |
| 4 | **scale 公式** | `DisplayWave` | `scale = 2*max(maxv,-minv)/(height-2)`，下限 `1e-5`；`y = yo + height/2 - value/scale` |
| 5 | **每列画 3 点折线** | `DisplayWave` | `(x0,y0) → (x1,y1) → (x1+1, y1)`：1px 竖线 + 右边 1px 加粗，不是单纯竖线 |
| 6 | **零电平线由 item 自己画** | `DisplayWave` | `-zerolevel` 默认 yes，横贯整宽，颜色同 `-fill` |
| 7 | **坐标取整** | `Tk_CanvasDrawableCoords` | Tk 用 `int` 截断转换到设备像素，`+0.5` 的取整位置要照做 |

### 13.3 实现方式：软件光栅到像素缓冲

**不要用 GPU 画这些线**——GPU 抗锯齿/次像素定位会立刻破坏一致性。正确做法：

```rust
// Rust: 直接填 RGBA/U32 缓冲
let mut buf = vec![bg_color; w * h];
for x in 0..w {
    let (top, bot) = column_minmax(&samples, x, fraq, ssmp);
    let y_top = map_y(top, scale, h);
    let y_bot = map_y(bot, scale, h);
    draw_vline_1px(&mut buf, w, h, x, y_top, y_bot, fg);   // 纯整数写像素
    buf[x + 1 + y_bot * w] = fg;                            // 第 5 条：右侧加粗那 1px
}
image.set_pixels(buf);
```

```csharp
// Avalonia: WriteableBitmap + 1:1 blit（插值模式必须 None）
using var fb = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888);
using (var buf = fb.Lock()) {
    // 同上，纯整数写像素
}
ctx.DrawImage(fb, new Rect(0, 0, w, h), new Rect(0, 0, w, h),
              new DrawingOptions { BitmapInterpolationMode = BitmapInterpolationMode.None });
```

这样既一致又快：**一次 memcpy 一屏，比 Tk 逐列 `XDrawLines` 还快一个量级**，而且天然可缓存、可增量更新。

### 13.4 验收方法

- **黄金图对比**：旧版在固定窗口尺寸/缩放/文件下 `PrintWindow` 截图，新版同参数截图，逐像素 diff，要求 **0 差异**；
- **场景矩阵**：全览 / 中等缩放 / 逐样本（1 sample ≥ 1px）/ `waveScale=0` autoscale / `waveScale>0` 固定 / 静音 / DC 偏移 / 单声道与立体声混单 / 首尾边界列；
- 若因 Tk 取整细节差 1px，接受 ≤0.1% 像素差异并**记录差异位置**，不要默认"差不多"。

### 13.5 一个前提要说清楚

旧版 Tk 8.6 没有 per-monitor DPI 感知，在 150%/200% 缩放下是**系统位图拉伸**（糊的）。新版是矢量/整数像素绘制，会清晰。**所以"完全一致"的基准是 100% 缩放**；在 HiDPI 上新版更清晰，这是升级不是退化。验收时也只在 100% 缩放下做像素 diff。

---

## 14. 频谱：不用一致，但"观感"由 4 件事决定

用户说频谱用开源算法即可——对，**STFT 幅度算出来的数值各家都一样**，观感差异全部来自下面 4 个参数，照抄旧版即可看起来一样：

| 参数 | 旧版值 | 位置 |
| --- | --- | --- |
| FFT 长度 / 窗长 | `512` / `128` | `v(fftlen)` / `v(winlen)` |
| 窗函数 / 预加重 | `Hamming` / `0.97` | `v(window)` / `v(preemph)` |
| 上限频率 | `8000` Hz | `v(topfr)` |
| dB 映射 | `-contrast 0 -brightness 0` | `v(contrast)` / `v(brightness)` |
| 调色板 | `grey`（无 colormap，纯灰度）；另有 `color1` / `color2` 两套 | `v(cmap)`、`sv(color1/color2)` |

建议：先做灰度（`grey`），再做两套彩色调色板；F0 面板同理（`ESPS` → 先用 pYIN/YIN，允许 ±3% 偏差并出对比报告）。

---

## 15. Rust 与 Avalonia 的真实成本对比

### 15.1 分项工程量（同一套架构，只换语言/UI 栈）

| 工作项 | Rust + egui | C# + Avalonia | 说明 |
| --- | ---: | ---: | --- |
| oto 模型 / SJIS / 撤销 | 1.5 周 | 1 周 | `encoding_rs` vs `CodePagesEncodingProvider` |
| DSP（包络/FFT/F0/Power/FIR/过零） | 2 周 | 2.5 周 | Rust 生态更好（`realfft`/`rubato`/`cpal`）；C# 要自己接 |
| **波形像素级渲染** | 1 周 | 0.8 周 | 都要手写光栅；Avalonia 的 `WriteableBitmap` 更省事 |
| 表格 / 编辑 / 撤销 UI | 4 周 | 2.5 周 | **最大差距**：Avalonia 有 `DataGrid`，egui 要从零做虚拟滚动+单元格编辑 |
| 菜单 / 对话框 / 快捷键 / i18n | 2.5 周 | 1.5 周 | egui 没有原生菜单栏/模态对话框 |
| 频谱 / F0 面板 | 2 周 | 1.8 周 | 相当 |
| 批量工具 / 插件兼容 | 3 周 | 2.5 周 | 相当 |
| 打包 / 启动 / 性能打磨 | 1 周 | 1.5 周 | AOT 的 trimming/绑定坑更多 |
| **合计（单人）** | **≈17–18 周** | **≈13–14 周** | **Avalonia 约省 25–30%** |

### 15.2 隐性成本（比表格更影响体感）

| | Rust | Avalonia + AOT |
| --- | --- | --- |
| 迭代循环 | 编译慢，借用检查在"画布 + 模型 + 多线程"交叉处会反复重构 | 编译快，但 XAML/绑定错误运行时才炸 |
| 首次 ramp-up | 陡（生命周期、`Rc<RefCell>` vs `Arc<Mutex>`） | 平 |
| 生态缺口 | 表格、菜单、模态框、IME 都要自己搭 | 都有现成的 |
| 分发 | 单 exe 8–12 MB，无运行时 | AOT 自包含 18–25 MB |
| 老系统 | 可到 Win7（需自己处理） | net10 需 Win10+；要 Win7 得降 net472 且放弃 AOT |

### 15.3 .NET 10 + NativeAOT 到底带来什么

| 指标 | JIT | NativeAOT |
| --- | ---: | ---: |
| 冷启动 | 150–400 ms | **40–120 ms** |
| 常驻内存 | 100–180 MB | 60–120 MB |
| 稳态吞吐（拖动/缩放） | 基准 | **基本不变**，数值循环有时略慢（JIT 有分层编译/PGO） |
| 体积 | 依赖运行时 | 18–25 MB |

**关键认知：AOT 优化的是"启动 + 内存"，不是"帧率"。** 你这个应用拖动卡不卡，取决于有没有做包络金字塔和分层绘制，跟 AOT 无关。

用 AOT 必须注意的坑（都是会真的卡住你的）：

1. **`RuntimeXamlLoader` 不可用** → 全部走编译期 XAML（`AvaloniaResource`）；
2. **必须开 CompiledBindings**（`AvaloniaUseCompiledBindingsByDefault=true`），反射绑定会被裁掉；
3. `DataGrid` 自动生成列依赖反射 → 显式写列定义；
4. `System.Text.Json` 用 source generator；
5. **Shift-JIS 需要 `System.Text.Encoding.CodePages` 包 + `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`**，否则 `Encoding.GetEncoding(932)` 直接抛异常（这个坑最容易在移植 oto.ini 时踩）；
6. **跨平台 AOT 不能随便交叉编译**：Windows/macOS/Linux 各要自己的原生工具链，CI 要三条流水线；
7. AOT 编译本身慢（分钟级），开发期用 JIT 调试、发布期才 AOT。

### 15.4 修正后的选型结论

| 你的三条硬需求 | 最合适的栈 |
| --- | --- |
| 波形像素级一致 | 两者都能（软件光栅）；Avalonia 写 `WriteableBitmap` 更直接 |
| 插件模式秒启动（<150 ms） | **Avalonia + NativeAOT（40–120 ms）≈ Rust + egui**，都优于 Tauri（250–600 ms） |
| 单人尽快做完 | **Avalonia（省 25–30%，主要是 UI 层）** |

**结论：按你现在这三条需求，我改推 Avalonia + .NET 10 + NativeAOT。** Rust 只在下面这些情况才更合适：

- 想要 <10 MB 的单文件、不依赖 .NET 运行时；
- 对内存和启动有更极端的执念（egui 可到 40–80 ms）；
- 你本人更愿意长期写 Rust。

Tauri 在"像素级 + 秒启动 + 单人"这三条同时成立时，基本退出竞争（首次 300–600 ms，且多进程内存翻倍）。

**但无论选哪个，"包络金字塔 + 视口裁剪 + 软件光栅 + 后台 DSP"这套架构都必须照做**——语言只决定你写得多快，架构才决定它跑得多快。

