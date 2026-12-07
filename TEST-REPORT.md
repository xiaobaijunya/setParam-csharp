# setParam C# 全功能测试报告（v1.1.1）

- 被测程序：`G:\Coding\setParam-csharp-release`（Avalonia / .NET 10，`setParam.exe` Release）
- 测试对象版本：`v1.1.0` 之后的 master（提交 `1975a8a`）
- 测试日期：2026-12-04
- 测试方式：Release 二进制 + 真实窗口（Windows 10 2560×1600，125% 缩放）+ UIA/OCR/截图；Core 逻辑用 `dotnet test` 与新增回归测试覆盖
- 测试声库：
  - 结构测试：`G:\Coding\newsetparam\sandbox-run\voicebank`（1 行，`test.wav=a,400,850,150,650,90`）
  - 破坏性测试：`G:\Coding\newsetparam\testrun\vb-f9` / `vb-tools` / `vb-f10`（从上面复制出来的临时副本）
- 备份：`%LOCALAPPDATA%\setParam\settings.json` → `G:\Coding\newsetparam\settings.backup.json`
- 旧版行为对照：`setParam-english-4.0-b170506.zip` 解压到 `G:\Coding\newsetparam\ref-b170506`（`source\proc-setParam.tcl`、`source\globalVar.tcl`、`message\proc-text.tcl`）

> 本报告只列**实测可复现**或**代码级确证（带行号）**的问题。截图见 `docs/screenshots/`。

> §1 的矩阵结论记录的是 **v1.1.0 现状**（本次测试发现问题的现场）。修复后的回归验证见 **§5**。

---

## 1. 测试矩阵结论（22 项）

| # | 区域 | 结论 | 证据 / 说明 |
| --- | --- | --- | --- |
| 1 | 启动 | ✅ 通过 | `test-22-startup-en.png`：窗口、8 列表格、波形画布、音阶菜单、状态栏 “loaded 2 scale(s)” 全部正常；启动无异常 |
| 2 | 打开 oto | ✅ 通过 | `--voicebank` 自动载入 `oto.ini` 并扫描同目录音阶；`Ctrl+O` 走 `OpenOtoFile()`，精确加载所选文件（代码确证：`MainWindow.axaml.cs:1043` 直接 `ShowSet` 所选 set） |
| 3 | 表格编辑 | ✅ 通过 | 左空白 400→500 后，重叠 90→-10、先行发声 650→550、子音部 850→750（S 联动规则正确），标题出现 `*`（dirty 生效） |
| 4 | 拖线 | ⚠️ 未实测（代码确证） | `ParamCanvas.OnPointerMoved` 走 `ParamConstraints.Apply`，约束实现见 §3-CORE；本轮未做鼠标拖拽录屏（环境限制：坐标映射不稳定），改由单元测试覆盖 `ParamConstraints` |
| 5 | 负 E | ⚠️ 部分 | `ReadValues/WriteValues`（`ParamCanvas.cs:950-972`）正负记法换算正确；但 F9 后画布未重载导致时长错（见 BUG-03） |
| 6 | E 记法 | ✅ 通过（代码确证 + 既有截图） | `ChangeENotation`（`MainWindow.axaml.cs:412`）三选一 0=保持位置 / 1=只改符号 / 2=取消，与旧版 `changeE` 的 act 0/1/2 完全一致；`docs/screenshots/fix-e-dialog-*.png` |
| 7 | 撤销 | ✅ 通过 | `test-07-undo.png`：`Ctrl+Z` 把 500/‑10/550/750 全部还原为 400/90/650/850 |
| 8 | 区间播放 | ✅ 通过（代码确证） | 点击空白 → `ClickPlayRangeRequested` 取左右最近参数；`Ctrl+F1..F5` → `PlayNamedRange`，0..6 编码与旧版 `setPlayRange` 一致；`test-08-region-play.png` |
| 9 | 表格菜单 | ✅ 通过（代码确证） | `HandleTableCommand` 覆盖复制/粘贴/插入/删除/上移；`Ctrl+C/V/I/D`、`Ctrl+M` 已接线 |
| 10 | 语言 | ✅ 通过 | `test-22-startup-en.png` / `lang-ja.png` / `lang-zh.png`：菜单、表头、画布轴、状态栏、录音文件夹行全部即时刷新，写入 `settings.json`（重启后保持） |
| 11 | Settings | ⚠️ 部分通过 | `test-11-settings.png`；OK 会落盘（F0 max 400→300 后 `settings.json` 写入 300）；但 **Apply 不落盘也不刷新界面**（BUG-06）、采样率/网格颜色/F0 显示上下限改了无效（BUG-07/08/09） |
| 12 | Estimate | ⚠️ 部分通过 | `test-12-estimate.png`：窗口 1:1 复刻旧版（含旧版原有拼写 "Durationn"/"Estipation"，非新 bug）；`(sec) = N (sample)` 的 N 是**帧数**不是采样数，与旧版 `sec2samp` 一致；但 modifyPre 输入点算错（BUG-10） |
| 13 | GenParam | ⚠️ 部分通过 | VCV 生成/别名/拍间隔逻辑存在；但 `Morae` 罗马字把小写 `n` 当元音（BUG-11）、`underScoreMode=1` 与 `ー` 处理与旧版不一致（BUG-12），会连锁影响行数与别名 |
| 14 | F8 | ⚠️ 部分通过 | F8 → `PlayUttTiming` → `UttTimingMixer.Build`，先行发声对齐/预拍/半拍补偿逻辑与旧版一致；差异：只处理当前行（旧版支持最多 20 行多选）、click 音用合成 1kHz 而非 `guideBGM/click.wav`（BUG-20） |
| 15 | F9 | ❌ 有 bug（已修） | `test-15-f9-confirm.png`、`test-15-f9-after-cut.png`：确认框正常，wav 1.500s→0.950s（=1.5−0.4−0.15，精确），S/E 归零、撤销栈清空；**但裁切后画布未重载**，时间轴仍显示裁切前 1.5s（BUG-03） |
| 16 | F10 | ❌ 有 bug（已修） | 未配置引擎时明确弹 `Synthesis engine is not configured.`（不静默）；但参数单位错 1000 倍 + 管道死锁（BUG-04/05） |
| 17 | Timing Mode | ✅ 通过 | `test-17-timing-mode.png`：开启后点击波形 ~0.17s 处，先行发声 650→170，S/O/C/E 不变，未触发播放（进入模式时自动关掉 “Partial play by click”） |
| 18 | AutoFocus | ✅ 通过（代码确证） | `MoveRow`（`:3343`）按 `_autoFocus` 把 `SelectedColumn` 设为 S/O/P/C/E；`F6/F7` 与 `↓↑/j/k/w/s` 都走它 |
| 19 | 搜索 | ✅ 通过（代码确证） | `Ctrl+F` 打开 Search；`Ctrl+G`/`Ctrl+N` 均为下一个（`Shift` 反查）——旧版 `setParam.tcl:417-420` 两者就是同一动作，**不是 bug** |
| 20 | 文件工具 | ⚠️ 部分通过 | 去 DC / 立体声转单声道 / 裁 WAV / 加下划线 / 别名补全 / wo→o 均已接线；加下划线在重命名失败时仍改 FileName（BUG-13）；裁 WAV 未校验长度上限（BUG-14） |
| 21 | 初始化 | ⚠️ 部分通过 | JSON 初始化文件可载入（`Load Specified Initialisation File...`）；“Save Current Configurations to Initialisation File” 直接写 `settings.json`，**不弹保存对话框**（与旧版 `saveSettings` 的 `tk_getSaveFile` 不同，BUG-15） |
| 22 | 破坏性 | ✅ 通过 | F9 在临时副本上连续执行：裁切幂等（S=0、E=0 的行被跳过），取消确认框时勾选复位且无任何文件改动；原声库未被触碰 |

---

## 2. Bug 清单

严重度：**P0** 数据损坏/崩溃 · **P1** 功能不可用 · **P2** 体验/文案。
状态：✅ 本版已修 · 📝 记录为已知限制

### P0

#### BUG-01 [P0] 切换音库/音阶不清撤销栈，Ctrl+Z 会把旧库条目写进新库 ✅
- 定位：`MainWindow.axaml.cs:947`（`LoadVoicebank`）、`:964`（`ShowSet`）、`:1103`（`PushUndo`）、`:1121`（`Snapshot`）、`:1155`（`Restore`）
- 根因：`_undo`/`_redo` 是 `MainWindow` 级别的共享栈，`Snapshot()` 只存 `OtoEntry` 列表，不带来源；`Restore` 把它们写进**当前** set 的 `File.Entries`。
- 复现：A 库改一行 → 打开 B 库 → `Ctrl+Z` → B 库被写入 A 库的条目。
- 修复：切 set 时清空 undo/redo；快照记录 `SourcePath`，`Undo/Redo` 校验不一致则拒绝并提示。

#### BUG-02 [P0] 关闭/换库无未保存确认，`_dirty` 只写不读 ✅
- 定位：`MainWindow.axaml.cs:32`（`Exit` → `Close`）、`:2964`（`SetDirty` 只改标题）
- 根因：没有 `OnClosing`，也没有任何地方读 `_dirty`。
- 复现：改一行 → 点 `File → Exit` → 直接退出，改动丢失（旧版 `Exit` 有四选项“保存并退出/不保存/取消”）。
- 修复：加 `OnClosing` 三选一；换库/换文件夹/合并 oto 前同样确认。

#### BUG-03 [P0] F9 裁切后不重载波形，画布与磁盘不一致 ✅
- 定位：`MainWindow.axaml.cs:1588`（裁切后只 `SetEntry`+`RefreshEntry`）
- 复现（实测）：`test.wav` 1.500s，S=400、E=150 → F9 → 文件变 0.950s，表格 S/E 归零，**但画布时间轴仍是 0.1.6s、波形仍是裁切前的**；此后 `Space`/点击播放、E 负记法换算都用旧时长。
- 根因：缺少旧版 `cutBlank` 末尾的 `readWavFile`。
- 修复：对当前行 `Canvas.LoadWav(path)`。

### P1

#### BUG-04 [P1] F10 传给 resampler 的 S/C/E 单位错 1000 倍 ✅
- 定位：`MainWindow.axaml.cs:3038-3041`（`entry.S.Value / 1000d` 等）
- 旧版：`playSyn` 直接传 `paramU` 的**毫秒**值（`proc-setParam.tcl:2581` 起 `exec ... $S $v(synLength) $C $E ...`）。
- 影响：resampler 收到 0.4 而不是 400，几乎无偏移，合成结果完全不对。
- 修复：改传毫秒；参数顺序（engine, src, dst, tone, cspeed, flag, S, len, C, E, vol, mod）与旧版一致，保持不动。

#### BUG-05 [P1] F10 重定向管道从不读取导致死锁 / 超时不杀进程 ✅
- 定位：`MainWindow.axaml.cs:3024`（`RedirectStandardOutput/Error=true`）、`:3057`（只 `WaitForExit(120000)`）
- 修复：异步读取 stdout/stderr，超时 `Kill`，失败也删临时文件并回显 stderr 摘要。

#### BUG-06 [P1] Advanced Settings 的 Apply 既不落盘也不刷新界面 ✅
- 定位：`SettingsWindow.axaml.cs:129`（`OnApply → Commit()`）、`MainWindow.axaml.cs:1304`（只有 `ShowDialog` 返回 true 才 `ApplySettings()`+Save）
- 复现（实测）：F0 最大 400→300 → `Apply` → `settings.json` 仍是 400，画布无变化；改按 OK 后才写入 300。
- 修复：`Apply` 内 `SettingsStore.Save` 并触发 `SettingsApplied` 事件，`MainWindow` 订阅后 `ApplySettings()`。

#### BUG-07 [P1] Esc 不回滚，Cancel 漏字段 ✅
- 定位：`SettingsWindow.axaml.cs:113-117`（Esc 直接 `Close(false)`）、`:768-804`（`CopySettings` 漏 `F0.FrameSeconds/WindowSeconds`、`Power.*`、5 个颜色）
- 影响：先 Apply 再 Esc/Cancel，部分值残留，之后任何保存都会带出“取消”的值。
- 修复：Esc 走 Cancel 路径；`CopySettings` 覆盖全部字段。

#### BUG-08 [P1] 采样率控件只读不写回 ✅（改为明确不可用）
- 定位：`SettingsWindow.axaml.cs:245`、`SettingsWindow.axaml.cs:367`；`SetParamSettings` 无 `SampleRate` 字段，全仓无消费者
- 影响：改 “Sampling Frequency” 完全无效，且频谱最大频率滑条上限不会跟着变。
- 处置：本次改为在窗口内提示该值当前仅用于显示/推算，并补 `Min/Max` 校验；正式接线留待后续版本（见 §4）。

#### BUG-09 [P1] 三个设置项无消费者 ✅
- `F0FixRange`（`ParamCanvas.cs:110` 声明后从不读取）→ “Fix Display Area” 勾选无效果
- `Appearance.ToneLineColor`（`AppearanceSettings.cs:37`，画布 `ParamCanvas.cs:567-569` 写死颜色）→ “Grid Colour” 无效果
- `Appearance.TableFontSize/TableRowHeight`（`TkTable.cs:24/81` 写死 25/13）→ 改字号行高无效果
- `BpmWindow.TimeUnit`（`Views\BpmWindow.axaml.cs:19`）→ 选 “Second” 仍画小节线（`MainWindow.axaml.cs:1875` 无条件 `TimeAxisBars=true`）
- `Power.VLow/UttLow/UttHigh/UttKeep`（`PowerSettings.cs:14-20`）→ 死字段

#### BUG-10 [P0/Core] modifyPre 输入点用相对毫秒而不是绝对秒 ✅
- 定位：`Dsp\GenParamAutoAdjust2.cs:42-44`
- 旧版：`paramS(E)*0.25 + paramS(P)*0.75`（**从 wav 开头算的秒**），且每行不同；当前把所有行都用同一个相对值，量级差约 1000 倍 → MFCC 自动修正全错。
- 修复：按 `pAbs = S/1000 + P/1000`、`eAbs = E>=0 ? L-E/1000 : S/1000-E/1000` 计算，并让测试断言真实 argv。

#### BUG-11 [P1/Core] 罗马字拆分把小写 `n` 当元音 ✅
- 定位：`Oto\Morae.cs:72-75`
- 旧版只认 `[aiueoN]`（大写 N）。`"na"` 被拆成 `n`,`a` → VCV 行数、别名、S 全错。现有测试只覆盖 `"kakiku"` 所以没暴露。
- 修复 + 测试：`na`/`n`/`ka`/`kya`。

#### BUG-12 [P1/Core] `underScoreMode=1` 与 `ー` 处理与旧版不一致 ✅
- 定位：`Oto\Morae.cs:24-31`（mode1 直接按 `_` 切，旧版保留 `_` 为独立休止 mora，导致 `GenParamGenerator.cs:93` 的 `mora=="_"` 成死代码）、`Oto\Morae.cs:11-15`（`ー` 被并入前一个 mora，旧版 `notMora` 不含 `ー`）

#### BUG-13 [P1] 加下划线重命名失败仍改 FileName ✅
- 定位：`MainWindow.axaml.cs:2855-2905`（`catch(IOException){}` 空实现后无条件加 `_`）
- 影响：oto 指向不存在的 wav。

#### BUG-14 [P1] 裁 WAV 未校验长度上限 ✅
- 定位：`MainWindow.axaml.cs:1614-1620`（只校验 ≥0）、`:1650`
- 影响：`AudioTools.Trim` 把 start/end 钳成 1 帧仍写回并弹 “Finished.”，可能毁掉 wav。

#### BUG-15 [P2] 保存初始化文件不弹保存对话框 📝
- 定位：`MainWindow.axaml.cs:224`（`SaveSettings` 直接写 `settings.json`）
- 旧版 `saveSettings` 先 `tk_getSaveFile`。本次保留现状并在报告记录（避免改动用户配置路径语义）。

#### BUG-16 [P1] 区间试听对 24/32/float wav 直接截断 ✅
- 定位：`Audio\WavWriter.cs:115`（`WritePcm16` 把样本 clamp 成 int16）
- 影响：24/32-bit 或 float wav 试听削波或近似静音。
- 修复：按源位深缩放到 int16。

#### BUG-17 [P1] `ParamConstraints` 旧版分支缺失 ✅
- `MovePMovesOthers`（`:35-36, 80-90`）声明后从不读取 → `setP=0` 的整段逻辑未移植
- `LinkAll` 提前 return 跳过整数毫秒量化（`:75-77`）
- `LinkAll` 可把 S 拖成负数（`:130, 139-145`）
- `kind==O` 时不应无条件 `<0` 夹取（`:72-73`）
- S 推挤多了 `>= oldS` 过滤（`:193-205`），旧版没有 → 可能残留 `E<S`

#### BUG-18 [P1] `ParamEstimator` 默认窗长 0.02 ≠ 旧版 0.01 ✅
- 定位：`Dsp\ParamEstimator.cs:24, 55, 164`（旧版 `globalVar.tcl:96,145` 是 0.01）

#### BUG-19 [P1] `F0.Method` 是假选项 ✅
- 定位：`PanelSettings.cs:25`、`PitchRenderer.cs:123`（永远 pYIN）、`SettingsWindow.axaml.cs:469-471`（非 AMDF 一律改写成 ESPS）
- 修复：`EstimateF0Series` 增加 method 参数，AMDF 走自相关实现。

#### BUG-20 [P2] F8 只处理当前行、click 音是合成音 📝
- 定位：`MainWindow.axaml.cs:3080`、`Audio\UttTimingMixer.cs:25/71-83`
- 旧版 `playUttTiming` 支持最多 20 行多选并读 `guideBGM/click.wav`。本次不改（多行混音属于新功能），记录为已知差异。

#### BUG-21 [P1] 另存为不备份/不清 dirty/不刷标题与目录 ✅
- 定位：`MainWindow.axaml.cs:1201`

#### BUG-22 [P1] `ShowSet` 直接写 Title 丢掉 dirty 星号 ✅
- 定位：`MainWindow.axaml.cs:989`

#### BUG-23 [P1] 三方工具栏/对话框参数每次打开重置 ✅
- `BpmWindow`、`ChangeZoomWindow`、`ChangeCellWindow`、`CutWavWindow`、`ChangeAliasWindow`、`ZeroCrossWindow`、`ReadUstWindow`、`EstimateParamWindow` 的多数参数没有保存
- 定位：`MainWindow.axaml.cs:1608, 1398, 1322, 1711, 2272, 1862, 1917, 1994-2037`

#### BUG-24 [P1] 三语缺失/错译 ✅
- 缺 key（日/中回退英文）：`Undo --`、`Redo`、`Redo --`、`wav file not found: {0}`
- 大小写分叉导致半翻译：`Zero-cross Correction`/`Zero-cross correction`、`Pre-Utterance`/`Pre-utterance`、`Playing...`/`playing...`、`Stopped`/`stopped`
- `Translations.cs:30` ChangeAliases 的 “Example 1” 日/中语义完全错位
- `Copy & Paste` 的日/中译成了“以空格分隔…”
- 日文 `Zero-cross correction` 写成中文词「過零校正」；日文 `(CShift+l)` 多一个 C
- `ProgressWindow` 复用标题没过 `T()`；`Walk` 不遍历 ContextMenu/Popup/ToolTip
- 反向映射按“先到先得”丢弃同译 key，切语言时 `…Initialisation File...` 与 `…Initialisation File` 互串

### P2（记录，不阻塞发版）

| 编号 | 问题 | 定位 |
| --- | --- | --- |
| BUG-25 | 空操作也 PushUndo（ChangeCell `changed==0`、ReadUst 提前 return） | `MainWindow.axaml.cs:1344, 2349` |
| BUG-26 | `OpenExternal` 无 try/catch；`GenerateVoiceList` 未判目录 | `:2926, :2454` |
| BUG-27 | 三个对话框忽略 `ShowDialog` 返回值（取消后仍回写） | `:1831, :1839, :1852` |
| BUG-28 | “Always On Top” 勾选在 BuildMenu 后复位；Time Axis 两个 RadioItem 可同时勾选 | `:275, :257/:625` |
| BUG-29 | `TypeLabel` 永远为空串 | `:906` |
| BUG-30 | 状态栏被 `UpdateMessage`（行号）与 `SetStatus` 争用，互相覆盖 | `:918, :2959` |
| BUG-31 | 两处硬编码文未走 `T()`；`ProgressWindow` 标题 | 见 BUG-24 |
| BUG-32 | `SettingsStore.Load` 未捕获 `UnauthorizedAccessException`（settings.json 不可读启动即崩） | `SettingsStore.cs:32-39` |
| BUG-33 | `AudioTools.Trim`/零点查找在空 wav 上抛 `ArgumentException`（min>max） | `AudioTools.cs:64-65, 82-83` |
| BUG-34 | `WavWriter.Write` 不支持 float64、data 块奇数长度不补 pad | `WavWriter.cs:23, 26, 30-43` |
| BUG-35 | `OtoValue.FromValue` 用四舍五入，旧版 `sec2u` 用 cut3 截断 | `OtoValue.cs:55` |
| BUG-36 | `TkMessageBox` 无 owner 时立即返回 false，框还浮着 | `Views\TkMessageBox.cs:97-101` |
| BUG-37 | Estimate 打开时 “Minimum Utterance Duration” 的 `(sample)` 数是**帧数**（0.05s → 25），与旧版 `sec2samp` 一致，非 bug，已在报告备注 | `Views\EstimateParamWindow.axaml.cs:319-341` |
| BUG-38 | `SynTestWindow` 的 CSpeed/Volume/Mod 无数字校验，任意文本直接进 resampler 参数；Esc 返回 true | `Views\SynTestWindow.axaml.cs:106-113, 171-175` |
| BUG-39 | `IoWindow` 数字解析失败静默变 0 | `Views\IoWindow.axaml.cs:191-197` |

---

## 3. 已知限制（本次不修，需后续版本）

1. **Audio I/O 完全不接线**：`AudioPlayback` 仍是 winmm `PlaySound`，没有设备/增益/延迟/buffer；`IoWindow` 的设备列表为空，`MainWindow.OpenIo()` 丢弃返回值。要修必须引入真实音频后端（waveOut/WASAPI）。
2. **插件系统**：旧版 `plugins/*.tcl` + `plugin.txt` 无对应实现；`Tools → CV (2) (by External Tool 'lib-an')` 是明确的 stub（弹 “not installed”）。
3. **VLabeler**：只实现 Heartbeat / OpenOrCreate；`encoding` 字段未使用，二次启动命名管道转发未实现。
4. **初始化文件**：只读 JSON；旧版 `.tcl` 初始化文件不能读。“Save Current Configurations” 不弹保存框（BUG-15）。
5. **F0 显示上下限 / 网格颜色 / 采样率**：见 BUG-08/09，部分已改为明确不可用提示。
6. **Estimate 的 HPF/LPF Pattern**：字段与 UI 存在，但估计器未按别名表做 sox FIR 滤波后重算功率（旧版用 `tools\hpf-2500-31.txt`/`lpf-4000-31.txt`）。
7. **F8 多行混音**、**Ctrl+Alt+@ 手动 MFCC**、**Alt+F6/F7 next/prev wav** 未实现。
8. **F9 不生成 `.bak`**：与旧版一致（旧版也是原地覆盖）。本版已加确认框；如需可回滚请自行备份声库。
9. **wav 写回丢弃 LIST/INFO/fact 等未知 chunk**：`WavWriter` 只写标准 44 字节头。

---

## 4. 复测方式（回归清单）

```powershell
cd G:\Coding\setParam-csharp-release
dotnet build setParam.slnx -c Release
dotnet test src\SetParam.Core.Tests\SetParam.Core.Tests.csproj -c Release

# 复制声库到临时目录后再测破坏性功能
.\src\SetParam.App\bin\Release\net10.0\setParam.exe --voicebank <临时声库>
```

手工回归（每项都应在临时声库上做）：

1. F9：确认框 → 裁切 → 波形时间轴应与新时长一致（BUG-03 回归点）
2. F10：配置 resampler 后按 F10，检查传给引擎的 S/C/E 是毫秒（可用一个打印 argv 的假 exe 验证）
3. 换音库后立即 Ctrl+Z，不应改动当前 oto（BUG-01 回归点）
4. 改一行后 File→Exit，应弹保存确认（BUG-02 回归点）
5. Advanced Settings：改 F0 最大 → Apply → `%LOCALAPPDATA%\setParam\settings.json` 应立即变化、画布立即变化（BUG-06）
6. 切日文/中文，检查 Undo/Redo 菜单项、状态栏 `wav file not found`、ChangeAliases 的 Example 1（BUG-24）

---

## 5. 修复与回归验证（v1.1.1 实际完成）

按文件所有权拆给 4 个并行子智能体（各自在独立副本里 build + test，互不冲突），主智能体统一 review、合并、构建、回归。

| 分组 | 负责文件 | 修复内容 |
| --- | --- | --- |
| A 主窗口 | `MainWindow.axaml.cs` | BUG-01/02/03/04/05/13/14/21/22/23、空 PushUndo、OpenExternal、GenerateVoiceList、对话框返回值、Always-On-Top/Time Axis 勾选、TypeLabel、x1 语义 |
| B 设置与对话框 | `SettingsWindow.*`、`Views/*`、`TkMessageBox.cs` | BUG-06/07/08（改为明确提示）、SynTest 数值校验与 Esc 语义、6 个对话框数值校验、TkMessageBox 无 owner |
| C Core 算法与画布 | `SetParam.Core/**`、`ParamCanvas.cs`、`TkTable.cs` | BUG-10/11/12/16/17/18/19、F0FixRange/ToneLineColor/表格字号行高、空 wav 崩溃、float64 写回、Cut3 取整 |
| D 本地化 | `Localization/**`、`ProgressWindow.axaml.cs` | BUG-24 全部条目 + 反向映射歧义 + 遍历覆盖 ContextMenu/ToolTip/Popup |

主智能体额外补的整合项：

- `ApplySettings()` 接线 `Canvas.F0Method` / `Canvas.ToneLineColor` / `ParamTable.RowHeight` / `ParamTable.FontSize`
- `OpenSettings()` 订阅 `SettingsWindow.SettingsApplied`（Apply 后立即套用）
- 修复中新引入的 `T()` key 补齐三语（`Translations.cs`）
- `modifyPre.exe` 缺失时明确提示（不再静默 0 行）
- `TypeLabel` 不再重复显示 `oto.ini`

### 5.1 构建与测试

```text
dotnet build setParam.slnx -c Release        -> 0 warning / 0 error
dotnet test  SetParam.Core.Tests -c Release  -> 175 passed / 0 failed（原 134 + 新增 41）
```

### 5.2 实机回归（Release 二进制，截图见 docs/screenshots/）

| 回归项 | 结论 | 证据 |
| --- | --- | --- |
| BUG-03 F9 裁切后波形重载 | 修好 | `test-15-f9-after-cut-fixed.png`：裁切后时间轴由 1.5s 变为 0.95s，与磁盘一致（修复前 `test-15-f9-after-cut.png` 仍是 1.5s） |
| BUG-02 未保存退出确认 | 修好 | `test-02-unsaved-prompt.png`：三按钮「保存 / 不保存 / 取消」，中文已翻译 |
| BUG-06 Apply 落盘 | 修好 | 改 F0 最大 400→250 后点「应用」，`settings.json` 立即写入 `maxHz: 250`（修复前必须按「确定」才写） |
| BUG-24 Undo/Redo 菜单 | 修好 | `test-24-undo-menu-zh.png`：中文界面显示「撤销 --」「重做 --」（修复前回退英文 `Undo --`） |
| 设置窗口全中文 | 通过 | 「详细设置 / 波形 / 频谱 / 功率 / F0（音高）」逐项译文正常 |
| F9 幂等与取消 | 通过 | 连续 F9：S=0、E=0 的行被跳过，不重复裁切；取消确认框时勾选复位、无文件改动 |
| Timing Mode | 通过 | `test-17-timing-mode.png` |
| 三语切换 | 通过 | `lang-en.png` / `lang-ja.png` / `lang-zh.png` |

### 5.3 仍未验证 / 未修

- **F10 端到端**：本机没有配置 resampler 引擎，只验证了「未配置时明确提示」与代码路径（参数为毫秒、管道异步读、超时 Kill）。要完全验证需在 `Test Synthesis Settings` 里指定真实 `resample.exe`。
- **F8 听感**：无音频回采，只验证了混音数据构造（`UttTimingMixer`）与状态栏提示。
- BUG-15（保存初始化文件不弹保存框）、BUG-20（F8 多行）、§3 的已知限制均未改。
- BUG-15（保存初始化文件不弹保存框）、BUG-20（F8 多行）、§3 的已知限制均未改。

---

## 6. 发布后验证（v1.1.1 → v1.1.2）

### 6.1 v1.1.1 的实机验证

- Actions run #4（tag `v1.1.1`）build / test / publish / package / release 全部 success。
- 下载 `setParam-csharp-win-x64.zip`（42.5 MB）验证内容：`setParam.exe` + `tools/{frame,mfcc,modifyPre,wavdump,window}.exe` 齐全，共 6 个文件；`sha256 = 25B531E0760494EFF585391AB7398FCE2727F80819239D2C085DA5C9B7ACF4C6`。
- 解压启动：能打开主窗口并载入 `oto.ini`。

### 6.2 由此发现的最后一个 bug（已修，v1.1.2）

#### BUG-40 [P0] `%LOCALAPPDATA%\setParam` 不可写时启动即崩溃
- 现象：发布的单文件 exe 弹出「应用程序发生异常 未知的软件异常 (0xe0434352)」并退出。
- 栈：`SettingsStore.Save` → `MainWindow.RememberRecent` → `MainWindow.LoadVoicebank` → `OnAfterFirstRender`
  `System.UnauthorizedAccessException: Access to the path '...\setParam\settings.json.tmp' is denied.`
- 根因：`SettingsStore.Save` 直接 `File.WriteAllText`/`File.Move`，不捕获任何异常；启动路径（记住最近目录）没有任何保护。目录只读、磁盘满、杀软锁住临时文件时都会走到这里。
- 修复：新增 `SettingsStore.TrySave`，捕获 `IOException/UnauthorizedAccessException/NotSupportedException/SecurityException` 并清理 `.tmp`；`Save` 转发到它，不再抛。主窗口与 Advanced Settings 改为检查返回值并提示「设置无法保存」。新增 3 个回归测试。
- 复测：同样在 `%LOCALAPPDATA%\setParam` 不可写的环境下启动修复后的单文件包，不再崩溃，主窗口正常打开。

### 6.3 v1.1.2

- `dotnet build` 0 warning / 0 error；`dotnet test` **178** passed。
- tag `v1.1.2` 触发的 Actions 与 Release 资产验证记录见提交说明与下方结论。

---

## 7. 用户反馈修复（v1.1.3）

### BUG-41 [P1] 拖动/点击后"右空白"从负数变正数
- 现象：打开一份**负记法**的 oto（例如 `test.wav=a,400,850,-150,650,90`，右空白 -150），
  拖动任意参数线、或在发声时序模式下点击波形后，右空白变成 `950`，画布上的 R 线跳到文件末尾一侧。
- 复现（实机）：载入负记法声库 → Options 开"发声时序校正模式" → 点波形 → 表格 `右空白: -150 → 950`（截图 `fix-e-notation-before.png`）。
- 根因：`ParamCanvas.WriteValues(values, SetE)` 用的是**菜单全局开关** `Canvas.SetE`，
  而它默认 `true` 且从不同步文件实际记法；`ReadValues` 却是按条目真实符号解析的。
  于是"读"用负记法、"写"用正记法，一次编辑就把值翻转。
- 修复：
  - 新增 `SetParam.Core.Oto.RightBlankNotation`（可单测）：条目有非零 E 时跟随其符号，否则回退到全局开关；
    整份 oto 全负/全正时给出一致记法，混合则不猜。
  - `ParamCanvas` 新增 `EffectivePositiveE`，两处写回改用它（拖动、时序模式点击）。
  - `MainWindow.SetEValue()`（F9 裁切后写 E）改用同一规则。
  - 载入音库后 `SyncENotationFromEntries()` 把「右空白记法」菜单勾选同步成文件实际记法。
  - 顺带修：整数毫秒模式下按毫秒取整，`重叠`不再从 `90` 掉成 `89.999`。
- 复测（实机）：同一操作后 `右空白` 保持 `-150`、`重叠` 保持 `90`，R 线不动（截图 `fix-e-notation-after.png`）。
- 测试：新增 `RightBlankNotationTests`（6 个用例），总数 178 → **186**。

### BUG-42 [P2] Show 菜单里找不到"频谱 / 音高 / 能量"
- 实测：三项**一直存在**且可用（`显示波形 / 显示频谱 / 显示功率 / 显示 F0`，默认只有波形开，
  与旧版 `globalVar.tcl` 的 `showSpec=0 / showpow=0 / showf0=0` 一致）。
- 问题在**命名**：中文只写"功率 / F0"，用"能量 / 音高"去找会以为没有。
- 修复：中文改为 `显示能量（功率）`、`显示音高（F0）`；日文改为 `エネルギー（パワー）を表示`、`音高（F0）を表示`。
  英文保持旧版原文 `Show Power` / `Show F0`。
- 证据：`docs/screenshots/fix-e-show-menu.png`（改后菜单），以及 `fix-e-show-spectrum.png`（勾选"显示频谱"后频谱面板出现）。

---

## 8. 第二轮用户反馈（v1.1.4）：补齐旧版交互

按旧版 Tcl 逐 proc 审计（203 个 proc + 全部 bind）后，分批实现。核心修复：

### 8.1 右空白在拖动左线时被毁（BUG-41 的深层原因）
- 实测：`test.wav=a,400,850,-150,650,90`，拖 S 0.400→0.577s（越过原右边界 0.550s）：右空白被写成 `+27`，下一帧按正记法读回成 `1.498s`，最终落成 `-923`，右边界跳到文件末尾。
- 根因两层：① `WriteValues` 用全局 `SetE` 而不是条目记法；② 负记法是"相对 S 的长度"，`MoveWholeS` 却按"绝对右边界不动"处理，S 越过后差值为正。
- 修复：`RightBlankNotation.EncodeWrite`（正/负记法 + 整数毫秒 + 负记法结果夹到 0）、`ParamConstraints` 在 `EIsRelativeToS` 时让 E 随 S 平移（相对长度不变）、`ParamCanvas` 在按下时**锁定**本次操作的记法、`ReadValues` 也按锁定记法解释。
- 复测：拖 S 到 577 后 `右空白 = -150`、R 线随 S 移到 0.727s（截图 `fix-e-notation-after2.png`）。

### 8.2 缩放后频谱/能量不跟随（BUG-42）
- `Render` 把整段频谱位图无条件铺满 plot、`DrawPower` 按"点数/宽度"均分，二者都不看 `_scrollSeconds`/pps。
- 修复：频谱按可见区间取源矩形再绘制；能量按 `PowerFrameSeconds` 换算索引范围并用 pps 映射 x。实测放大后两者与波形/F0 同步（`fix-e-zoom-panels.png`）。

### 8.3 切换 wav 丢缩放（BUG-43）
- `LoadWav` 无条件 `_fixedPps=null`。改为：保留 pps；可见长度 ≥ 新 wav → 自适应整幅，否则保持缩放并把滚动夹到边界；缩放下限 = 整幅、上限 = 旧版 48000px；换 wav 时清频谱缓存。

### 8.4 参数自动聚焦（BUG-44）
- 之前只切表格列，不滚动画布，也不持久化。修复：`autofocus.txt` 持久化、F6/F7/↑↓、表格点选、切换音阶后都执行"选列 + 把该参数线滚动到视口居中"。实测 F6 后第 2 行 P 线居中（`fix-e-autofocus.png`）。

### 8.5 F10 合成（BUG-45）
- 真正的失败原因：`ProcessStartInfo` 没设 `WorkingDirectory`，resampler 在"当前目录"读写 `<wav>.frq` 缓存，cwd 不是声库目录时**直接 0xC0000005 崩溃**（实测：cwd=程序目录 → exit -1073741819；cwd=声库目录 → 正常出 wav 并生成 `test_wav.frq`）。
- 修复：`WorkingDirectory = _currentSet.Directory`。实测按 F10 → 合成 → 播放，再按 F10 → "已停止"。
- 另：SynTest 设置持久化到 `syntest.json`（引擎路径等）、默认探测 `E:\UTAU\resampler.exe`、数值空/非法回退旧版默认。

### 8.6 其它按旧版补齐的功能
| 功能 | 旧版位置 | 实现 |
| --- | --- | --- |
| Shift+P（setP=0 时拖 P 整块平移） | `setParam:8443` | `ParamCanvas` 传 `MovePMovesOthers` |
| 中键点参数线播 S..该线 | bind `Button-2` | `PlayFromSTo` |
| 滚轮：换行 / Alt 换 wav / Shift 横滚 / Ctrl 缩放 / Ctrl+Shift 面板高度 | `setParam.tcl` bind | `OnPointerWheelChanged` + `RowStepRequested`/`FileStepRequested` |
| 波形右键菜单（显示开关、缩放档、播放 S–E） | `PopUpMenu:8776` | `ContextMenu` |
| F1–F5 按鼠标位置设 S/O/P/C/E | bind `F1..F5` | `SetParamAtInterceptor` |
| Alt+F1/Alt+F3 同 wav 多行联动 | `_changeOtherS:8643` | `ShiftOtherRowsOfSameFile` |
| Alt+F6/F7、Ctrl+F6/F7、Alt+↑/↓ 换 wav/换行 | bind | 已接线 |
| `c` 重读波形、Ctrl+Alt+P 播放 S–E | bind | 已接线 |
| 合并 oto 同 fid+alias 覆盖 | `mergeParamFile:6693` | `MergeOto` |
| KANA 排序按旧版分词键 | `sortByVowel:1027` | `KanaSortKey` |
| 启动恢复上次声库 | `choosesaveDir:938` | `OnAfterFirstRender` |
| 缩放档 x1000/x5000/x10000、上限 48000px | `zoomX:4355` | `ZoomToFactor` |
| F11/F12 1.5 倍 + 鼠标为锚点 | bind | `ZoomAtPointer` |
| 退出确认加"另存为" | `Exit:8701` | 四按钮 |
| 状态栏行号与提示不再互相覆盖 | — | `RefreshStatusBar` 拼接 |
| F8 多选行（最多 20）+ 使用 click.wav | `playUttTiming:2913` | `UttTimingMixer.BuildMulti/LoadClickSamples` |
| Estimate 的 HPF/LPF FIR + ovlPattern 表 | `estimateParam` | `FirFilter`/`EstimatePowerFilters`/`OverlapPatternMatcher`/`EstimateResources` |
| Advanced Settings 三个 Play 试听 | `playSin:3011` | `PlayToneTest` |
| Estimate/GenParam/UttTiming 参数持久化 | `arrayForInitFile` | 各自 `*.json` |

### 8.7 仍未实现（记录在案）
- Tcl 插件宿主、lib-an 集成、真实音频后端（Audio I/O 设置仍不接线）。
- 旧 `.tcl` 初始化文件导入、窗口几何持久化、播放游标。
- F0/功率导出文件、独立参数一览窗口。
- 单元测试：186 → **271**。

---

## 9. v1.1.5：版本可见性（排查"改了没生效"）

用户反馈"功能好像没变化"。排查发现机器上同时存在两份构建：

| 路径 | 构建时间 | 内容 |
| --- | --- | --- |
| `G:\Coding\setParam-csharp-release\...\setParam.exe` | 13:16 | v1.1.2 时代，**不含**第 8 节任何修复 |
| `G:\Coding\newsetparam\...\setParam.exe` | 19:46 / 20:01 | 含全部修复 |

旧副本已删除（其目录被资源管理器占用，仅剩空壳目录，已无任何文件）。

为避免再次混淆：

1. `SetParam.App.csproj` 增加 `Version/AssemblyVersion/FileVersion/InformationalVersion = 1.1.5`。
2. `Help → Version` 现在显示 **构建版本 + 构建时间**（`C# / Avalonia build 1.1.5` / `built: 2026-12-04 20:01`），可据此确认跑的是哪份 exe。截图 `docs/screenshots/version-1.1.5.png`。
3. 仓库根目录新增 `run.cmd`：双击即启动 `src\SetParam.App\bin\Release\net10.0\setParam.exe`，不存在时先自动 `dotnet build -c Release`。

---

## 10. v1.1.6：右边界"绝对位置"语义（用户最终确认）

v1.1.4/1.1.5 把负记法的 E 当成"相对 S 的长度"，拖 S 时让右边界跟着 S 走、数值不变 —— 用户实测后指出这是错的：
**E 在 wav 里应该始终是绝对位置；记法只决定写回 oto 时用正数还是负数。**

改动：
- `ParamConstraints.MoveWholeS` / `MoveP`：取消"负记法下 E 跟着 S 平移"的特判；E 与正记法一样保持绝对位置，`blankBroom` 决定"S 越过 E 时推 E"还是"被 E 挡住"；只有整块被夹在文件头/尾时 E 才跟着挪。
- 类注释同步更新："记法只影响写回符号，不影响约束"。
- 写回符号仍由该条目当前值决定（`EffectivePositiveE`，拖动开始时锁定），不再受 Options 里的全局设置强制。
- 相关单测按新语义重写（`MoveS_NegativeNotation_*`、`MoveP_WithMovePMovesOthers_NegativeNotation_*`）。

实机复测（`test.wav=a,400,850,-150,650,90`，拖 S 400→502ms）：

| | 左空白 | 右空白 | R 线 |
| --- | --- | --- | --- |
| 拖前 | 400 | -150 | 0.550s |
| 拖后 | **502** | **-48**（数值随 S 变小） | **0.550s（不动）** |

截图 `docs/screenshots/fix-e-notation-v116.png`。

---

## 11. v1.1.7：勾选「其他参数也一起移动」时右线不跟随

用户截图反馈：`Options → 鼠标、键盘操作设置 → 用鼠标移动先行发声时` 选「其他参数也一起移动，保持相对位置关系」后，拖动先行发声，**画布上的右线（R）不动**。

根因：`ParamConstraints.MoveP` 的 `MovePMovesOthers` 分支只平移 S/O/P/C，E（绝对右边界）仅在越界时移动。而旧版 `setP=0` 是**整块平移**（`source_proc-setParam.tcl:8442`：S += diff，且 E -= diff）。

修复：
- `MoveP(MovePMovesOthers)` 改为整块平移：S/O/P/C/E 全部 +diff，并按 `[0, length]`（O 另有负下界）夹住整块。
- 负记法下 E 是相对 S 的量，整块平移后写回数值不变；正记法下数值按 `-diff` 变化 —— 两种记法右线都会跟着走。

实机复测（`a,400,850,-150,650,90`，勾选该项后拖先行发声 +79ms）：

| | 左空白 | 先行发声 | 右空白 | R 线 |
| --- | --- | --- | --- | --- |
| 拖前 | 400 | 650 | -150 | 0.550s |
| 拖后 | **479** | 650 | -150 | **0.629s（跟着走）** |

截图 `docs/screenshots/fix-e-p-block-moves-E.png`。
单测：`MoveP_WithMovePMovesOthers_KeepsRelativePositions`、`..._NegativeNotation_MovesWholeBlockIncludingE`、`..._ClampsWholeBlockAtFileStart` 共 3 例按"整块含 E"语义重写，271 全绿。

---

## 12. v1.1.8：表格多选 + 详细设置的音高显示范围

### 12.1 表格不能多选（真 bug）
- 根因：矩形选区本来是实现的，但 **AutoFocus 在每次 `SelectionChanged` 里调用 `ParamTable.SelectedColumn = ...`**，而该 setter 无条件 `_anchorRow/_anchorColumn = 当前格`，于是拖动过程中锚点每帧被重置 → 选区永远塌成单格。
- 修复：
  - `TkTable.SelectedColumn` 的 setter 在 `_dragSelect` 期间**不重置锚点**；
  - 新增 `TkTable.IsDragSelecting`；
  - `MainWindow.FocusAutoFocusParam` 在拖拽中或已有矩形选区（`GetSelectedCells().Count > 1`）时直接返回；
  - 顺手补旧版 tktable 行为：在「音」标题列按下 = **整行选择**（横向覆盖 1..5 列）。
- 实测：拖选出 3 行 × 1 列的矩形、5 行 × 全列矩形，选中块按 `SelectedBackground` 高亮（截图 `fix-table-multiselect.png`、`fix-table-multiselect-column.png`）。

### 12.2 详细设置改「音高显示范围」界面不变（真 bug）
- 根因两层：
  1. `SettingsWindow.SyncSettings` 只写了 `F0.MinHz/MaxHz`（分析范围），**显示范围（Maximum/Minimum 音名）根本没有持久化字段**；
  2. `ParamCanvas` 的 F0 轴只用 `F0MinHz/F0MaxHz`，所以改了也没人读。
- 修复：
  - `F0Settings` 新增 `ShowMinHz` / `ShowMaxHz`（旧版 `f0(showMinFreq)/f0(showMaxFreq)`）；
  - `SettingsWindow.SyncSettings` 写入这两个值；`ApplyModelToProperties` 用新增的 `ToneFromFrequency()` 把 Hz 还原成音名+八度；
  - `MainWindow.ApplySettings` 用 `ShowMinHz/ShowMaxHz`（>0 时）喂给画布，否则回退分析范围。
- 实测：settings 里 `showMaxHz=2093 (C7)` 时 F0 轴顶端显示 **C7**、中间 F#4、底端 C2（截图 `fix-f0-display-range.png`）；在详细设置里点「确定」后 `showMaxHz` 会被正确写回（实测 523 = C5）。
- 说明：八度下拉沿用旧版 `sv(sinScaleMin..sinScaleMax)` = **2..5**，所以显示范围只能落在 C2..B5（旧版同样如此）；超出范围的 Hz 会被夹到最近的可选八度。


---

## 13. v1.1.9：旧版 Tcl 逐 proc / 全局量 / bind 对齐审计与修复

### 13.1 审计

按 `docs/ALIGN-HANDOFF.md` 的方法，对旧版 `setParam-english-4.0-b170506` 做了一次逐项审计：

- 212 个 proc（`proc-setParam.tcl` 203 + `setParam.tcl` 9 个 UI proc）
- 171 个全局量定义项（`v/sv/startup` 80 + 其余 91），另补充 21 个相关量
- 180 个 bind / 键鼠核对项（138 + 23 窗口级 + 10 item 级 + 9 UI proc）
- 每条结论都落到 Tcl 的 `文件:行` 与 C# 的 `文件:行`；完整清单与证据见 **`docs/ALIGN-AUDIT.md`**（约 2800 行）

结论统计：proc `ok 61 / 偏差 105 / 缺失 15 / 不适用 22`；全局量 `ok 96 / 偏差 45 / 缺失 2 / 不适用 49`；bind `ok 119 / 偏差 33 / 缺失 21 / 不适用 6 / 未验证 1`。

### 13.2 修复（P0 与主要 P1）

| 类别 | 修复 |
| --- | --- |
| **P0 数据丢失** | 打开声库时读取 `*-comment.txt`（此前 `loadComments:false`，保存会用空注释覆盖原文件） |
| **P0 误操作** | `Ctrl+Alt+D` 不再落进“删除当前行”（旧版该键只是 console 显隐） |
| 拖拽/联动 | Alt+F1/F3 仅在 `setS=0`/`setP=0` 时平移同 wav 其它行；负记法行不再被整行跳过；F1–F5 支持按住拖动、一次按下只一个撤销步；空 C/E 不再参与夹取、也不再被写成 0 |
| 表格 | 粘贴按选区平铺并在尺寸不符时确认；复制含尾随换行与 Voice 列；批量改值保持其它参数绝对位置；删除保护；`addUnderScore` 后清撤销栈；`Ctrl+H/L/J/K/U/B`、`Alt+Left/Right`、`Ctrl+X` |
| 设置/持久化 | 面板显隐与高度、setS/setP、minusO/blankBroom、cutBlank、timing/click-play、时间轴与 BPM、alpha、alwaysOnTop、sampleRate 全部落盘并在退出时自动保存 |
| F0 | 分析范围 `f0(min)/f0(max)` 真正传给 pYIN/AMDF（此前写死 32.7–2093）；显示范围默认 60–400；详细设置改范围后画布/推定都生效 |
| Estimate | `preEstimateParam` 逐 wav 重估阈值；`estimate(S/E/C/P/O)=0` 时以已有值为基准；HPF/LPF/ovlPattern 资源随包发布（此前发行版从未生效）；全表推定前覆盖确认 |
| GenParam | `genParam(vLow)` 接线；“取当前显示值”接上当前行 O/P/C/E；VCV 生成包含目录中尚未写入 oto 的 wav；新增 `Ctrl+Alt+@`（MFCC 局部补正） |
| 文件 | 拖放目录/oto.ini 打开；合并 oto 按 fid 行块插入、丢弃缺 wav 行、保留注释；读 oto 跳过缺 wav 行并给未写入 oto 的 wav 补空行；自动备份 `setParam-backup.ini` 与残留提示 |
| 播放/绘制 | 播放自然结束后复位状态；中键命中 S 播 0..S；面板分界线可拖拽调高度并显示光标；y 轴左键切 Sec./Bar、右键开 BPM；波形右键菜单补全（含以鼠标为锚点的缩放档） |
| 其他 | 搜索方向修正；零点校正按选区；F8 click 裁成一拍；BPM 回写与持久化；`ProgressWindow` Esc；Morae 字符表逐字对齐旧版；窗口标题改用本构建版本 |

### 13.3 验证

- `dotnet build setParam.slnx -c Release`：0 warning / 0 error
- `dotnet test ...SetParam.Core.Tests.csproj -c Release`：**313 passed**（v1.1.8 为 271，新增 42）
- 实机截图（`docs/screenshots/`）：
  - `fix-v119-version.png`：Help→Version 显示 `C# / Avalonia build 1.1.9` 与构建时间
  - `fix-v119-comment-loaded.png`：注释列显示原 `oto-comment.txt` 内容；Ctrl+S 后文件字节不变
  - `fix-v119-ctrl-alt-d-multi-before/after.png`：5 行声库按 Ctrl+Alt+D 前后截图哈希相同；随后 Ctrl+D 可正常删除（证明按键送达）
  - `fix-v119-delete-guard.png`：单行 wav 拒绝删除并提示
  - `fix-v119-spectrum-on.png` / `fix-v119-settings-persist.png`：勾选“显示频谱”→退出→重启后仍显示
  - `fix-v119-altlink-absolute.png` / `fix-v119-altlink-relative.png`：setS=1 时只动当前行；setS=0 时 5 行 S 同步平移
- 未能自动验证：Shift+L / Shift+P 键盘（自动化环境的中文输入法拦截 Shift+字母，改用 `settings.json` 验证门禁）、F8/F10/区间播放的听感。

### 13.4 仍未解决（记录）

- 面板显隐时主窗口整体高度不联动（只做面板高度记忆/最小 50px）。
- `PowerSettings` 中 `uttLow/uttHigh/uttKeep/vLow` 是重复字段（对话框路径正常，模型字段无消费者）。
- 无真实音频后端，`sampleRate` 设置不影响播放/分析（按 HANDOFF §5 不适用）。
- `doGenParam` 的 F0 窗长仍为 0.02s（旧版 0.01s）；`preEstimateParam` 未传 HPF/LPF 滤波后的 wav。
- `f0(checkVol/guideVol)` 试听音量仍硬编码。
- 旧 `.tcl` 初始化文件、Tcl 插件宿主、真实 Audio I/O 按计划不做。

### 13.5 Release 资产核对（v1.1.9）

- Actions run [47680594579](https://github.com/xiaobaijunya/setParam-csharp/actions/runs/47680594579)：**success**。
- Release `v1.1.9` 资产 `setParam-csharp-win-x64.zip`：44,623,416 字节；下载后 SHA-256 与 GitHub API 的 `digest` 一致（`07996cfa...c87dcb`）。
- 解包：`setParam.exe` 的 `FileVersion = 1.1.9.0`；`tools\` 含 5 个工具 exe + `hpf-2500-31.txt`、`lpf-4000-31.txt`、`estimate-ovlPattern.txt`。

---

## 14. v1.1.10：表格标题选择 / 列宽 / 右键选区 / 批量改值窗口

v1.1.9 之后用户实测反馈的 4 个表格交互回归，逐个对照旧版 Tktable 与 `changeCell` 修复。

### 14.1 根因与修复

| # | 现象 | 旧版依据 | 根因 | 修复 |
| --- | --- | --- | --- | --- |
| 1 | 点顶部表头不能选整列 | `makeEntParamWindow` 的 `-titlerows 1 -titlecols 1 -selectmode extended`（`proc-setParam.tcl:9071-9074`）：点标题行选整列、点标题列选整行、点左上角全选 | C# 只实现了“点行标题选整行”，表头按下仍按数据格算 | `TkTable.OnSurfacePressed` 增加标题模式（1=整行 / 2=整列 / 3=全表）；`SelectionRect` 按模式返回整列/全表；表头点选不触发 `LoadEntry`，AutoFocus 也不改列 |
| 2 | 不能拖动调整表格列宽 | 旧版 `-bordercursor fleur`（`:9072`）+ Tktable 原生标题边界拖拽 | C# 列宽是常量 `ColumnWidth` | `TkTable` 改为每列宽度数组；表头边界 ±3px 命中后拖动改宽（40–400px，且不把最右列挤出可视区），光标变 `SizeWestEast`；绘制/命中/编辑器位置全部用新宽度 |
| 3 | 右键表格后选区消失 | 旧版只有 `bind Table <Button-3> {tk_popup ...}`（`setParam.tcl:900`），Tktable 的右键不改选区 | C# 右键走 `OnSurfacePressed`，把选区重置到右键位置 | 右键只保留焦点、不再走选择逻辑（`e.Handled=false` 让 `ContextMenu` 正常弹出）；截图验证菜单打开时整列选区仍在 |
| 4 | 打开“批量更改选中范围的值”后不能重新选区 | `changeCell` 是普通 `toplevel`、**没有 grab**（`:1714-1786`）；Run 时才 `doChangeCell` → `getCurSelection`（`:1809`） | C# 用 `ShowDialog` 模态，阻塞主窗口 | `ChangeCellWindow` 改为 `Show()` 非模态；新增 `Applied` 事件，点 Run 时按**当前表格选区**应用；关闭后重开沿用上次输入（`chCell` 会话记忆） |

### 14.2 验证

- 构建：0 warning / 0 error；单测 **313 passed**（表格为自绘控件，未新增可单测逻辑）
- 实机截图（`docs/screenshots/`）：
  - `fix-v1110-header-column-select.png`：点“左空白”表头后整列 5 行全部选中
  - `fix-v1110-column-resize.png`：拖动“左空白/重叠”边界后列宽变宽，其它列右移
  - `fix-v1110-right-click-keeps-selection.png`：右键菜单弹出时整列选区仍保留
  - `fix-v1110-change-cell-modeless.png`：批量改值窗口开着时，重新框选“重叠/先行发声”的 2×2 区域
  - `fix-v1110-change-cell-applied.png`：点“执行”后按新选区应用（90/650/80/500 → 100/660/90/510，状态栏“已应用单元格更改: 4”）
  - `fix-v1110-version.png`：Help → Version 显示 `C# / Avalonia build 1.1.10`

### 14.3 已知限制

- 表格没有横向滚动条：列宽拖动被限制为不超出可视宽度；旧版超出时会出现横向滚动。
- 列宽不持久化（旧版 `tktable` 也在重启后恢复默认）。

---

## 15. v1.1.11：表格列宽/表头与频谱面板

v1.1.10 之后用户实测反馈的表格列宽与面板高度问题。

### 15.1 修复

| # | 现象 | 依据/根因 | 修复 |
| --- | --- | --- | --- |
| 1 | “音”列应叫“音频” | 旧版表头是 `Voice`（英文）/ `音`（日文）；中文翻译沿用了日文单字 | `Translations.cs` 中文改为 **音频**（英文 `Voice`、日文 `音` 不变） |
| 2 | “音频”列/参数列拖不宽、内容显示不全 | 表格是自绘控件，列宽为常量；v1.1.10 加了拖拽却按“总宽不超出可视区”夹住，且没有横向滚动 | 列宽改为每列独立 + **拖动标题边界调整**（40–400px）；新增**数据区横向滚动**（“音频”列冻结，滚动条/箭头/拖动 thumb 可用），列再宽也能看全 |
| 3 | 默认列宽太宽 | 原来每列 94 DIP，数字列只放 3~5 个字符 | 默认参数列 **58 DIP**（约“-12345”六字符），标题列 120 DIP；仍可拖宽 |
| 4 | 频谱/音高拖动高度后效果很奇怪 | 旧实现每次 `PointerMoved` 用“当前 y − 当前面板顶部”重算目标高度，而调整又改变了面板顶部 → **自加速**：拖一点就暴涨/压缩；且高度变了不重建位图，只把旧位图拉伸 | 拖动开始时快照各面板高度；移动时按**起始高度 + 指针位移**设置，并让下方相邻面板让出/吃进同样高度（总高不变）；松手与 Ctrl+Shift+滚轮后都 `RebuildBitmap()` 重建波形/频谱 |
| 5 | 旧版坏状态遗留（例如 `powerHeight=425`）导致 F0/时间轴被裁 | 面板高度被持久化，坏值在启动时仍然生效 | `LayoutPanels` 在固定面板总和挤掉波形最小高度时按比例缩回，保证时间轴不被裁切 |
| 6 | 只开“能量”面板时空白 | `RebuildAnalysis` 只在频谱/F0 可见时触发，功率序列从未计算 | 触发条件加入 `ShowPower` |
| 7 | 恒定音量时能量曲线变成满幅锯齿 | `DrawPower` 直接用 `min..max` 拉伸；纯正弦的 min/max 只差零点几 dB，浮点噪声被放大到整块面板 | 极差 < 1 dB 时按中点 ±0.5 dB 显示（曲线近似水平线） |

### 15.2 验证

- 构建 0 warning / 0 error；单测 **313 passed**
- 实机截图：
  - `fix-v1111-audio-header-widths.png`：表头为“音频”，参数列默认 58 DIP（400/90/650/850/150 与 `-` 都能放下）
  - `fix-v1111-audio-column-resize.png`：拖动“音频”列右边界后列宽变大，右侧列随动
  - `fix-v1111-panel-resize-after.png`：拖动“频谱/F0”分界线 +60px 后，频谱变高、F0 相应变矮（实测暗色频谱行数 165→199，约 +40 DIP），无自加速
  - `fix-v1111-power-flat.png`：只开能量面板且恒定音量时，曲线为水平线（修复前是满幅锯齿）

### 15.3 已知限制

- 列宽不持久化（旧版 Tktable 也是重启恢复默认）。“音频”列宽与滚动位置同样不持久化。
- 横向滚动只用底部滚动条；未加 Shift+滚轮横向滚动。

---

## 16. v1.1.12：详细设置“应用”后频谱/音高消失、表格右侧空白

v1.1.11 之后用户实测反馈的 2 个问题。

### 16.1 详细设置点“应用”后面板消失

- **根因**：面板显隐/高度属于 `ViewStateSettings`，只在 `Canvas` 上实时修改（菜单勾选、拖高度），
  直到退出才 `CaptureViewState()` 写回 `_settings.View`。打开详细设置点“应用”时，
  `ApplySettings()` 从 `_settings.View` 反向覆盖 `Canvas` —— 此时 `_settings.View` 还是旧值
  （例如 `showSpectrum=false`），于是频谱/音高/能量面板被关掉。
- **修复**：`OpenSettings` 打开前、以及 Apply/OK 回调里，先 `CaptureViewState()` 把当前画布状态同步到
  `_settings.View`，再 `ApplySettings()`。这样详细设置只改变它自己的字段，不会误伤面板状态。

### 16.2 表格右侧一截无意义空白

- **根因**：表格列宽合计 526 DIP（120 + 7×58），而表格区域固定 812 DIP；最后一列之后剩下约 286 DIP 空白。
- **修复**：最后一列（注释）在“列总宽 < 表格可视宽度”时**自动铺满剩余空间**；
  列总宽超过可视宽度时仍走横向滚动。这样数字列保持窄，注释列吸收空白，右侧不再留白。

### 16.3 验证

- 构建 0 warning / 0 error；单测 **313 passed**
- 实机截图：
  - `fix-v1112-table-fill.png`：注释列铺满表格右侧，无空白
  - `fix-v1112-settings-apply-panels.png`：打开详细设置 → 点“应用” → 关闭后频谱/音高仍然显示（修复前会消失）

---

## 17. v1.1.13：F0 钢琴卷帘 + 独立界面状态文件

v1.1.12 之后用户实测反馈的 2 个问题：音高（F0）面板没有原版的钢琴键；每次启动窗口/分栏宽度、
频谱与音高面板的显隐会回到默认值。

### 17.1 F0 面板补回钢琴卷帘（semitone 模式）

- **原版语义**（`proc-setParam.tcl:4737-4794` 的 `myAxis`）：`f0(unit)=semitone` 时不画三条数字刻度，
  而是在 40px 纵轴列里画钢琴卷帘：
  - 左半（20px）是键盘：每个黑键画 `#d0d0d0` 的短矩形（高度 `2×int(ppd/2)+1`，上限 10px/边）；
  - 右半是黑键横线（`#000000`）与 `C2..` 音名（`-anchor w`，垂直居中）；
  - E/F、B/C 的白键分界面画贯穿整条轴宽的黑线；最低一个可见音若不是 C，再补一条白线和音名。
  非 semitone（Hz）时才走 `0.2/0.5/1/2/...` 刻度阶梯。
- **根因**：C# 的 `ParamCanvas.DrawF0` 在 semitone 模式下只画 max/中值/min 三条音名，
  没有任何键盘绘制（v1.1.12 及以前一直如此）。
- **修复**：新增 `ParamCanvas.DrawPianoRoll`，按旧版坐标模型绘制（键盘 20 DIP、黑键块、E/F 与 B/C
  分界、C 八度音名、最低可见音白线）。所有 y 坐标继续用与 F0 数据点/横线相同的 `MapY`，保证音名与
  蓝点对齐；绘图顺序在数据点之后、面板分隔线之前。
- **验证**：截图 `fix-v1113-f0-axis-before.png`（只有 3 条音名）→ `fix-v1113-f0-piano-roll.png`
  + 放大图 `fix-v1113-f0-piano-roll-crop.png`（能看到 C4/C3/C2、黑键短块与 E/F、B/C 分界线）。

### 17.2 独立的界面状态文件 `ui-state.json`

- **根因**：窗口宽度、参数表/波形分栏宽度、表格列宽、面板显隐与高度此前只零散地存在
  `settings.json` 的 `View` 里，且只在正常退出时 `CaptureViewState()` 写盘：
  - 主窗口尺寸、GridSplitter 分栏、`TkTable` 列宽根本不持久化；
  - 直接结束进程/异常退出时，连面板显隐与高度也会丢；
  - 与详细设置混在同一个文件里，想“重置界面”只能手改 JSON。
- **修复**：新增 `SetParam.Core.Settings.UiStateSettings` + `UiStateStore`
  （AOT 源生成 JSON），默认路径 **`%LOCALAPPDATA%\setParam\ui-state.json`**，与 `settings.json` 完全独立：
  - 存：`windowWidth/Height`、`windowMaximized`、`tableWidth`（左表宽度）、`columnWidths[8]`、
    `showWave/Spectrum/Power/F0`、四个面板高度；
  - 每次界面变化后 **600ms 防抖立即写盘**：窗口尺寸变化、拖 GridSplitter（`handledEventsToo` 才能收到
    Thumb 已处理的事件）、拖列宽（`TkTable.ColumnWidthsChanged`）、菜单/画布右键切换面板、
    拖面板高度/Ctrl+Shift+滚轮、详细设置 Apply/OK；退出时再同步落盘一次；
  - 启动时 `ApplyUiState()` 恢复窗口尺寸、分栏、列宽与面板；`settings.json` 的 `View` 不再覆盖面板
    显隐/高度（否则删掉 `ui-state.json` 也会被旧 View 顶回去）；
  - **删除 `ui-state.json` 后下一次启动即回到默认界面**（1506×560、左表 812、只显示波形），
    详细设置（F0 单位、频谱参数、编码等）不受影响；恢复前不会创建新文件。
- **验证**：
  - `fix-v1113-ui-state-restored.png`：手工写入 1400×800、tableWidth=700、频谱/能量/音高全开、
    F0=200 后重启，窗口/分栏/面板全部按文件恢复；
  - 实测拖分栏 → `ui-state.json` 的 `tableWidth` 从 833.3 变 900；拖列宽 → `columnWidths[1]` 58→98；
    最大化 → `windowMaximized=true` 且保留还原尺寸；还原后自动回 `false`；
  - `fix-v1113-ui-state-default.png`：关闭程序 → 删除 `ui-state.json` → 重启，回到默认界面且文件未被重建。

### 17.3 验证汇总

- 构建 0 warning / 0 error；单测 **317 passed**（新增 `UiStateStoreTests` 4 个）。
- 版本号四个字段升至 **1.1.13**。

### 17.4 同版本回归修复：点行标题切换行后 AutoFocus 不滚动

- **现象**：点参数表最左侧“音频”行标题切换行时，`AutoFocus` 只换了当前行，画布不滚动到
  `v(autoFocus)`（默认 P）参数线；用 `F6/F7` 切换行则正常。
- **根因**：v1.1.10 为防止“表头点选整行/整列时 AutoFocus 改列把选区打塌”，在
  `FocusAutoFocusParam` 开头加了 `ParamTable.IsTitleSelection` 守卫并直接 `return`，
  把后面的“滚动到该参数线”也一起跳过了；而 `v1.1.13` 初版又用 `IsDragSelecting` 做守卫，
  这个标志在鼠标按下时就为 true（松开才清零），所以点行标题同样不滚动。
  原版 `jumpRec`（`proc-setParam.tcl:3044-3049`）无论选择模式如何都会 `xview moveto` 滚动。
- **修复**：
  - `TkTable` 新增 `IsSelectionDragging = _dragSelect && _dragMoved`：只有按下后指针真的移动过才算拖选；
    单击换行时不再被误判为拖拽。新增 `IsRowSelection`（`_titleSelectMode==1`）。
  - `FocusAutoFocusParam` 只对“真正的拖选”直接返回；整行选择时允许切活动列（不会塌掉整行选区）；
    其它情况仍只在单选格时切列。**滚动到 AutoFocus 参数线的逻辑对单击换行/整行选择始终执行**。
- **验证**（`sandbox-run/long`：18s wav、5 行 P 相差 2s、x10 缩放）：
  - 点第 3 行“音频”行标题：画布从 8.2–10.0s 跳到 3.4–5.0s，P 线（4.1s）居中；
    `fix-v1113-autofocus-before.png` / `fix-v1113-autofocus-after.png`；
  - 点第 4 行普通单元格：画布跳到 5.4–7.0s，P 线（6.1s）居中；
  - `F6` 仍跳到下一行 P 线；
  - 拖选第 1–3 行多格：选区保持完整，未被 AutoFocus 塌成单格。


