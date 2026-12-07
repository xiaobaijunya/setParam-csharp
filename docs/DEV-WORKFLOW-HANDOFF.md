# setParam C# / Avalonia：下一个窗口的开发交接（bug 修复与优化）

> 目的：把「怎么改、怎么验、怎么发版」交接给下一个会话，避免重新啃 2800 行审计报告。
> 当前基线：**v1.1.13**（F0 钢琴卷帘 + `ui-state.json`），`dotnet test` **317 passed**。
> 详细审计/历史见：`docs/ALIGN-AUDIT.md`、`TEST-REPORT.md`、`docs/ALIGN-HANDOFF.md`（本文件只讲工作流）。

---

## 0. 一分钟上手

```powershell
cd G:\Coding\newsetparam
Get-Process setParam -ErrorAction SilentlyContinue | Stop-Process -Force   # 跑着 exe 时 build 会文件锁
dotnet build setParam.slnx -c Release                                      # 必须 0 warning / 0 error
dotnet test src\SetParam.Core.Tests\SetParam.Core.Tests.csproj -c Release  # 317 passed
.\run.cmd                                                                  # 启动刚编译的 Release
# 指定声库：
.\src\SetParam.App\bin\Release\net10.0\setParam.exe --voicebank G:\Coding\newsetparam\sandbox-run\multi
```

- 旧版 Tcl 唯一事实来源：`ref-b170506\setParam-english-4.0-b170506\`（**Shift-JIS**，直接读会乱码；见 §6）。
- 测试声库：`sandbox-run\voicebank`（正记法 1 行）、`sandbox-run\neg`（负记法 1 行）、`sandbox-run\multi`（5 行同 wav）、
  `sandbox-run\long`（本机生成，18s wav + 5 行 P 相差 2s，用于 AutoFocus / 缩放 / 滚动验证；被 .gitignore 忽略）。
- 用户设置：`%LOCALAPPDATA%\setParam\settings.json`；**界面状态**：`%LOCALAPPDATA%\setParam\ui-state.json`
  （窗口/分栏/列宽/面板显隐与高度；删掉它就恢复默认界面，不会动详细设置）。
  **每次 GUI 测试前先复制备份两个 json，测完还原**（我们改了面板高度/显隐会影响用户下次启动）。

---

## 1. 工作流（照做，别跳）

1. **先复现**：用 Release 二进制 + 合适声库，截图/记录具体数值。
2. **找原版证据**：在旧 Tcl 里定位 proc / 全局量 / bind 的具体行号。任何“我觉得应该这样”都不接受。
3. **小步改**：一次只改一个主题；改完立刻 build + test。
4. **实机验证**：截图必须有“改前/改后”，能用表格数值、像素测量或日志作客观证据。
5. **写文档**：`TEST-REPORT.md` 追加一节（原版语义 → 根因 → 修复 → 实测）。
6. **版本 +1**：`src\SetParam.App\SetParam.App.csproj` 四个字段（`Version/AssemblyVersion/FileVersion/InformationalVersion`）。
7. **commit → push → tag → 等 Actions → 核对 Release 资产**（§5）。

> 历史教训：本项目 90% 的 bug 来自“按命名猜语义”和“设置项有 UI 没消费者”。改前先查：
> `grep` 该设置字段的所有写入点、读取点；没有读取点就是 bug。

---

## 2. 代码地图（改哪里）

| 文件 | 职责 | 注意 |
| --- | --- | --- |
| `src\SetParam.App\MainWindow.axaml.cs`（≈5800 行） | 菜单、快捷键、命令、对话框接线、设置应用/持久化、文件 I/O、播放 | 巨型文件；按方法名搜，不要通读。关键：`OnKeyDown`、`BuildMenu`、`ApplySettings`、`CaptureViewState`、`OpenSettings`、`ShowSet`、`LoadVoicebank`、`OnClosing`、`LayoutPanels` |
| `src\SetParam.App\Ui\ParamCanvas.cs`（≈2000 行） | 波形/频谱/能量/F0 绘制、参数线拖拽、缩放/滚动、面板高度拖拽、右键菜单 | 面板高度模型见 §3.3；绘制顺序：各面板 → 时间轴 → `DrawParams`；F0 semitone 钢琴卷帘在 `DrawPianoRoll`（旧版 `myAxis`） |
| `src\SetParam.App\Ui\TkTable.cs`（≈1200 行） | 自绘参数表：列宽、选区、编辑、右键菜单、横向滚动 | 列宽/拉伸/滚动见 §3.2；`GetColumnWidths/SetColumnWidths` + `ColumnWidthsChanged` 供 ui-state 持久化 |
| `src\SetParam.App\SettingsWindow.axaml(.cs)` | 详细设置；与 `SetParamSettings` 双向同步 | 它直接修改共享的 `Settings` 对象，**不碰 `View`/`UiState`** |
| `src\SetParam.Core\Settings\UiStateSettings.cs` / `UiStateStore.cs` | 界面状态（窗口/分栏/列宽/面板）与 `%LOCALAPPDATA%\setParam\ui-state.json` | 每次变化防抖写盘；启动 `ApplyUiState` 恢复；删除文件=默认界面 |
| `src\SetParam.App\Views\**` | 各工具窗（Estimate/GenParam/UttTiming/CutWav/...） | 大部分有独立 JSON 持久化 |
| `src\SetParam.Core\Oto\**` | oto 解析/写回、参数约束、别名/モーラ | `ParamConstraints` 是拖拽语义核心 |
| `src\SetParam.Core\Dsp\**` | 频谱/功率/F0/推定/合成辅助 | F0 用 pYIN 移植 |
| `src\SetParam.Core\Settings\**` | `SetParamSettings` + 各子设置 + `ViewStateSettings` + Store | 加设置字段时同步 JSON 源生成上下文 |
| `src\SetParam.App\Localization\Translations.cs` | 英文 key → 日/中文 | 表头也是这里（`Voice`） |

---

## 3. 已经踩过的坑 / 现有实现要点

### 3.1 设置与持久化

- `SetParamSettings` 分层：`Encoding/Editing/Appearance/Waveform/Spectrum/F0/Power/View/RecentFolders...`。
- **`View` 里的面板显隐/高度已不再参与启动恢复**：它们和窗口尺寸、分栏、列宽一起由独立的
  `%LOCALAPPDATA%\setParam\ui-state.json`（`UiStateSettings`/`UiStateStore`）负责。
  - 变化即存：窗口 `SizeChanged`、GridSplitter 释放（Thumb 会 Handled，必须 `AddHandler(..., handledEventsToo:true)`）、
    `TkTable.ColumnWidthsChanged`、`Canvas.HeightRequested`、菜单勾选、详细设置 Apply/OK、`OnClosing`。
  - 600ms 防抖；启动 `OnAfterFirstRender → ApplySettings → ApplyUiState`。
  - **删掉 `ui-state.json` = 默认界面**（1506×560、左表 812、只显示波形）；不要把面板状态再读回 `settings.View`。
- `ViewStateSettings` 仍存：setS/setP、minusO/blankBroom、cutBlank、timing/clickPlay、时间轴/BPM、alpha、
  alwaysOnTop、sampleRate；`View.Show*/Height` 字段只为兼容旧 JSON 保留，不读。
- `ApplySettings()` 是“模型 → 画布”的单向应用，不负责保存，也不再改写面板显隐/高度。
- 画布上的面板显隐/高度只在 `CaptureViewState()` 时回写 `_settings.View`；`ApplyUiState()`/`CaptureUiState()` 负责 ui-state。
- 任何“会调用 `ApplySettings()`”的入口都**不需要**先 `CaptureViewState()` 来保护面板了（ApplySettings 已不碰面板），
  但保留调用无副作用。

### 3.2 表格（`TkTable`）

- 纯自绘（`TkTableSurface.Render` → `TkTable.Draw`），没有子控件；**列宽不是 XAML 布局**。
- 默认宽度：`TitleWidth=120`，`ColumnWidth=58`；每列实际宽度在 `_columnWidths[]`，`WidthOf(column)` 返回显示宽度。
- **最后一列（注释）自动铺满**表格剩余宽度（`WidthOf` 里特判）；列总宽超出可视区时走横向滚动。
- 横向滚动：`_xOffset` + 底部 `_hbar`（`TkScrollBar`）；“音频”列冻结；数据区绘制用 `PushClip` 裁剪到标题列右侧。
- 表头选择：`_titleSelectMode` 0=单元格/矩形、1=整行（点“音频”列）、2=整列（点顶部表头）、3=全表（左上角）。
  表头点选**不触发** `SelectionChanged`（避免 `LoadEntry`/AutoFocus 打塌选区）。
- **AutoFocus（`FocusAutoFocusParam`）**：点行标题（整行选择）或普通单元格换行时**必须滚动**到
  `autoFocus` 参数线（旧版 `jumpRec:3044-3049` 无条件 `xview moveto`）。只对“真正拖选”用
  `TkTable.IsSelectionDragging`（`_dragSelect && _dragMoved`）提前返回；
  不要用 `IsDragSelecting`——它按下即 true，会把单击换行也挡掉（v1.1.13 回归）。
  整行选择时允许改活动列（`IsRowSelection`）；整列/全表/多选格不切列，但仍滚动。
- 列宽拖拽：表头边界 ±3px，`HeaderBorderAt` → `BeginColumnResize/ResizeColumn/EndColumnResize`；40–400px。
- 右键：**不改变选区**，只让 `ContextMenu` 弹出（旧版 Tktable 行为）。
- 复制/粘贴：`GetSelectionText` 每行带 `\n`、整行含列 0；`PasteSelection` 按选区平铺、`apply:false` 先预检。
- 行标题列（`音频`）显示 `entry.FileId`。

### 3.3 面板高度（`ParamCanvas`）

- 面板顺序：wave(0) / spectrum(1) / power(2) / F0(3) / time axis。
- **wave 是“剩余高度”**：`MainWindow.LayoutPanels()` 用 `available - 固定面板和 - 时间轴` 设置 `WaveHeight`。
- 拖动分界线：
  - 按下 `BeginPanelResize` 快照 `_resizeStartHeights[4]`、`_resizeStartY`、下方最近可见面板；
  - 移动 `ResizePanelTo(y)`：本面板 = 起始 + 位移，**下方相邻面板让出/吃进同样高度**（总高不变）；
  - **不要**用“当前 y − 当前面板顶部”直接算高度（会自加速，v1.1.11 已修）。
  - 松手 / Ctrl+Shift+滚轮后必须 `RebuildBitmap()`（重建波形/频谱位图，否则只是拉伸）。
- 启动 `LayoutPanels` 会把“固定面板总高挤掉波形最小高度”的坏存档按比例缩回（旧版拖坏可能存下 `powerHeight=425`）。
- 功率面板：`RebuildAnalysis` 的触发条件是 `ShowSpectrum || ShowF0 || ShowPower`（漏了 power 会空白）；
  `DrawPower` 在 `max-min < 1dB` 时按中点 ±0.5 显示（避免恒定音量被浮点噪声放大成满幅锯齿）。
- F0 面板 semitone 模式：纵轴不是三条数字，而是钢琴卷帘（`DrawPianoRoll`，旧版 `myAxis`
  `proc-setParam.tcl:4737-4794`）——左 20 DIP 黑键 `#d0d0d0` 短块、右 20 DIP 黑键横线/C 音名、
  E/F 与 B/C 整宽分界、最低可见音补白线+音名。Hz 模式仍显示 max/中值/min 三条数字。
  y 坐标必须和 F0 数据点共用同一个 `MapY`，否则音名会和蓝点错位。

### 3.4 参数拖拽 / 约束

- `ParamConstraints` 是纯函数；语义见 `ALIGN-HANDOFF.md` §4（**不要推翻**）：
  - E 永远是绝对位置，记法只影响写回符号；
  - `setS=0` / `setP=0` 是整块平移（含 E）；
  - `setS=1` 其它参数绝对位置不变，只重算数值；`blankBroom` 决定推/挡。
- `ParamCanvas.ReadValues/WriteValues`：空 C 用 `+∞` 表示无约束、空 E 用文件末尾；只写“原本非空或本次拖动”的字段。
- Alt+F1/F3 联动只在 `setS==0`/`setP==0` 时生效；负记法行也要移动 S/P，只跳过 E 补偿。
- F1–F5 支持按住拖动：`_pressedParamKind` + pointer move，一次按下只压一次撤销。

### 3.5 播放 / 其他

- `AudioPlayback` 用 winmm `PlaySound` + 时长定时器复位 `IsPlaying`（自然结束事件 `PlaybackEnded`）。
- 无真实音频后端；`sampleRate` 设置不参与播放/分析（HANDOFF §5 明确不做）。
- 详细设置里 F0 分析范围 `F0.MinHz/MaxHz` 已接到提取器（`PitchRenderer.EstimateF0Series` 的 min/max 参数）；显示范围是独立的 `ShowMinHz/ShowMaxHz`。

---

## 4. 实机验证（Windows Computer Use）

- 启动：`launch_app` → `desktop:"current"`（要真实键鼠）或 `background`（只能 UIA/截图，收不到键鼠）。
- **坐标换算**：窗口在 `(139,322)` 左右，客户区 DPI 缩放 **1.5**（物理像素 = DIP×1.5）。
  - 表格：屏幕 `(150,507)` 起；表头 y≈522；列边界按 DIP 算：`screenX = 150 + dip*1.5`。
  - 画布顶部约 `y=507`；面板边界 = `507 + 面板累计高度*1.5`。
  - 截图经过 `maxWidth` 缩放（`imageScale` 常 0.6192）；**不要直接按截图像素点击**，用 UIA 的 `boundingBox`（屏幕坐标）或上面公式。
- 常用 UIA：`accessibility_tree` 拿菜单/控件 id → `invoke`；对话框按钮用 `find query=确定/取消/应用`。
- 截图证据：`windows_computer_use_screenshot`（窗格）；测量像素可用 PowerShell `System.Drawing.Bitmap.GetPixel`（注意截图缩放）。
- 输入文本/值：`set_value`（对 Avalonia TextBox 有效）；右键菜单项可用 UIA `invoke`。
- 对话框：`list_windows` 找标题；关闭未保存对话框选“不保存”。
- **测完恢复** `%LOCALAPPDATA%\setParam\settings.json`（仓库外，不会自动还原）。

> 调 UI 行为时的快速定位法：临时在事件里 `File.AppendAllText("%TEMP%\xxx-dbg.txt", ...)`，
> 跑一次、读日志、立刻删掉。比猜坐标快得多（本项目调列宽/面板高度就是这么定位的）。

---

## 5. 发版（Release）

```powershell
# 1) 确认干净
git status --short
# 2) 版本号（csproj 四个字段）
# 3) 构建 + 测试（0 warning / 0 error；317+ passed）
# 4) 提交（一个主题一个 commit，中文说明，带 TEST-REPORT/ALIGN-AUDIT 编号）
git add ...; git commit -m "fix: ..."
git push origin master
git tag -a v1.1.x -m "v1.1.x: ..."
git push origin v1.1.x
# 5) 等 Actions（tag 触发 .github/workflows/build-release.yml）
#    https://api.github.com/repos/xiaobaijunya/setParam-csharp/actions/runs?per_page=2
# 6) 核对 Release
#    https://api.github.com/repos/xiaobaijunya/setParam-csharp/releases/tags/v1.1.x
#    资产 setParam-csharp-win-x64.zip + digest
# 7) 本地同参数 publish 核对 FileVersion
dotnet publish src\SetParam.App\SetParam.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o .audit\publish-verify
(Get-Item .audit\publish-verify\setParam.exe).VersionInfo
```

- 网络下载 44MB 资产很慢（约 30KB/s）；**可用 API 的 `size` + `digest` + 本地 publish 的 `FileVersion` 作为核对下限**，能完整下载时再比 SHA-256。
- Release workflow 会打包 `publish/*`（exe + tools 目录：5 个 exe + 3 个 Estimate 资源 txt）。

---

## 6. 旧版 Tcl 读取（Shift-JIS）

`.audit\tcl-utf8\` 是本机临时目录（**被 .gitignore 忽略，不一定存在**）。没有时重新生成：

```powershell
$src = "ref-b170506\setParam-english-4.0-b170506"
$dst = ".audit\tcl-utf8"; New-Item -ItemType Directory -Force $dst | Out-Null
$enc = [System.Text.Encoding]::GetEncoding(932)
foreach ($rel in @("source\proc-setParam.tcl","source\setParam.tcl","source\globalVar.tcl","message\proc-text.tcl")) {
  $text = $enc.GetString([System.IO.File]::ReadAllBytes((Join-Path $src $rel)))
  [System.IO.File]::WriteAllText((Join-Path $dst ([IO.Path]::GetFileName($rel))), $text, (New-Object System.Text.UTF8Encoding($false)))
}
```

行号与原文件一致，可直接引用 `proc-setParam.tcl:1234`。

---

## 7. 当前已知限制 / 建议的下一步

按优先级：

1. ~~列宽/滚动位置持久化~~：列宽已进 `ui-state.json`；表格/画布的横向滚动位置还没存。
2. **表格横向滚动只靠底部条**：可加 Shift+滚轮 / 横向滚轮。
3. **表格区域宽度**：现在由 `ui-state.json` 的 `tableWidth` 记住 GridSplitter 位置（默认 812）；若用户更想要
   “表格缩到内容宽、波形变宽”，可把 `MainWindow.axaml` 的 `ColumnDefinitions="812,4,*"` 改成 Auto + 动态 `Width`。
4. **面板显隐时主窗口高度不联动**（旧版 `wm geometry` 会随面板增高/变矮）；目前只做面板高度记忆。
5. **`preEstimateParam`** 还没把 HPF/LPF 滤波后的 wav 传进去（统计量按未滤波 wav 算）。
6. **`doGenParam` 的 F0 窗长**仍 0.02s（旧版 `f0(windowLength)=0.01`）。
7. **`f0(checkVol/guideVol)`** 试听音量仍硬编码。
8. 详细设置里若还有“改了没反应”的项：按 §3.1 检查“UI → 模型 → 读取点 → 持久化”四段，缺哪段补哪段。
9. 文案：部分硬编码中文/英文未走 `T()`；表头 `Voice` 已改中文“音频”。

**明确不做**：Tcl 插件宿主、旧 `.tcl` 初始化文件、真实 Audio I/O、`.setParam-Scache` 缓存、独立参数表窗口。

---

## 8. 约束与习惯

- 不按命名猜语义；每条行为改动指到 Tcl 行号或现有 C# 调用链。
- 不推翻 `docs/ALIGN-HANDOFF.md` §4 的 10 条已知结论。
- 文本文件 CRLF；用 PowerShell/Python 整段替换时注意编码（UTF-8 无 BOM）。
- 不 commit 生成物：`bin/obj/.audit` 已忽略。
- 版本号只在发版提交里改；不要一个 bug 改一次版本。
- 改完必须重启程序再截图（`dotnet build` 不会更新正在跑的 exe）。
- UI 没有自动化测试：Core 逻辑尽量补单测（当前 317 个），UI 只做手工截图验证。
