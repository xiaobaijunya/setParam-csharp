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
