# setParam C# 版：旧版 Tcl 逐项对齐审计（ALIGN-AUDIT）

> 审计对象：`G:\Coding\newsetparam`（C# / Avalonia，审计基线 `HEAD=794aa0d` / v1.1.8）
> 唯一事实来源：`ref-b170506\setParam-english-4.0-b170506`（旧版 4.0-b170506，2017）
> 审计日期：2026-12-07
> 方法：逐 proc、逐全局量、逐 bind 对照；每条结论都落到 Tcl 的 `文件:行` 与 C# 的 `文件:行`。

---

## 0. 执行摘要

### 0.1 审计规模

| 维度 | 数量 | 说明 |
| --- | --- | --- |
| Tcl proc | **212** | `proc-setParam.tcl` 203 个 + `setParam.tcl` 里 9 个 UI proc（bindCellLeft/Right、bindDown/Up/Left/Right、changeMouseCursor、windowPlacement、changeWindowBorder） |
| 全局量定义项 | **171** | `globalVar.tcl` 中 `set X(...)` 去重后 171 个（`v/sv/startup` 80 + 其余 91）；另补充审计 21 个相关量（`uttTimingMSec`、`plugin`、`paramS_bk` 等） |
| bind | **180** | `setParam.tcl` 138 + 窗口级 Escape/Return 23 + item 级 10 + 9 个 UI proc |
| 合计结论 | **575** | 203 + 192 + 180 |

> 注：`ALIGN-HANDOFF.md` 写的“180 条 bind”“241 个全局量”与实际文件不符；实际 `^\s*bind ` 为 161 条，加上 item 级 bind 与窗口级 bind 共 180 个核对项；`globalVar.tcl` 的 `v()/f0()/sv()/power()/estimate()/uttTiming()/gen*` 去重后为 171 个定义项。本报告以实际行号为准。

### 0.2 结论统计

| 区域 | 核对项 | ok | 偏差 | 缺失 | 不适用 | 未验证 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| A. proc（启动/文件/菜单/备份） | 38 | 11 | 15 | 6 | 6 | 0 |
| A. proc（表格/撤销/别名/批量） | 45 | 14 | 20 | 4 | 7 | 0 |
| A. proc（拖拽/约束/绘制） | 40 | 19 | 15 | 0 | 6 | 0 |
| A. proc（播放/面板/设置/IO） | 30 | 7 | 20 | 0 | 3 | 0 |
| A. proc（Estimate） | 14 | 4 | 7 | 3 | 0 | 0 |
| A. proc（GenParam/Morae） | 17 | 4 | 11 | 2 | 0 | 0 |
| A. proc（工具窗/搜索/UST） | 19 | 2 | 17 | 0 | 0 | 0 |
| **proc 小计** | **203** | **61** | **105** | **15** | **22** | **0** |
| B. 全局量（v/sv/startup） | 80 | 26 | 26 | 0 | 28 | 0 |
| B. 全局量（f0/power/estimate/genParam/uttTiming/pZeroCross/chCell/chAlias/ctWav） | 112 | 70 | 19 | 2 | 21 | 0 |
| C. bind + UI proc | 180 | 119 | 33 | 21 | 6 | 1 |

### 0.3 五个根因（比单个 bug 更重要）

1. **旧版交互藏在 `bind` 与全局量的隐式联动里，C# 只翻译了 proc 的主体。**
   缺失 21 条 bind：`Ctrl+Alt+@`（MFCC 局部补正）、`Ctrl+Alt+D`、`F1–F5` 的按住拖拽与松开合并撤销、`Ctrl+H/L/J/K/U/B`、`Alt+Left/Right`、`Ctrl+X`、`Table <Return>`、中键、`$cYaxis` 点击等。
2. **设置项“有 UI、有字段、没人读”。**
   `power(uttLow/uttHigh/uttKeep/vLow)`、`sampleRate`、`f0(min)/f0(max)`（分析范围）、`genParam(vLow)`、`estimate(preEstimateParam)` 都属于这一类；另有一批运行时状态（面板显隐/高度、setS/setP、alpha、alwaysOnTop、BPM）**不持久化**，退出即回默认。
3. **破坏性操作缺前置校验 / 撤销语义与磁盘不一致。**
   `addUnderScore` 在旧版会 `clearUndo`（文件名已改，不可撤销），C# 反而压入撤销帧；`deleteEntp` 旧版只允许删同 wav 的重复行；`Ctrl+Alt+D` 在 C# 落进“删除当前行”分支。
4. **发行包缺资源文件。**
   `EstimateResources.Load(AppContext.BaseDirectory)` 找 `hpf-*.txt`/`lpf-*.txt`/`estimate-ovlPattern.txt`，但 `src\SetParam.App\tools\` 只有 5 个 exe，csproj 也只复制 exe → **HPF/LPF 与重叠推定表在发行版中从未生效**（单元测试是从 ref 目录读的，所以测试没暴露）。
5. **注释文件读写不对称（P0，数据丢失）。**
   `VoicebankLayout.LoadAll` 调 `OtoFile.Load(..., loadComments: false)`，但保存走 `OtoFile.Save(..., writeComments: true)`；打开一份带 `oto-comment.txt` 的声库并保存，注释会被空行覆盖。

### 0.4 P0 / 最高优先 P1（本次修复目标）

| # | 级别 | 问题 | 原版证据 | C# 现状 |
| --- | --- | --- | --- | --- |
| 1 | **P0** | 保存时清空 `*-comment.txt` | `readParamFile` 读注释 `proc-setParam.tcl:7105`；`saveCommentFile` 先判“有注释或文件已存在” `:7316-7350` | `VoicebankLayout.cs:76` `loadComments:false` + `OtoFile.cs:227-230,269-290` |
| 2 | **P0** | `Ctrl+Alt+D` 误删当前行 | 旧版是 console 显隐 `setParam.tcl:581-589`；C# 无 console，应忽略 | `MainWindow.axaml.cs:4506` `case Key.D: DeleteCurrentRow()`（Ctrl 分支无 Alt 判断） |
| 3 | P1 | Alt+F1/F3 联动无条件改同 wav 其它行 | `_changeOtherS` 只在 `setS==0` `:8438-8440` 与 `setP==0` `:8496` 分支调用 | `MainWindow.axaml.cs:1057-1132` 无 SetS/SetP 门禁 |
| 4 | P1 | 负记法行被 Alt 联动整行跳过 | 旧版只对 E 补偿判 `E>=0` `:8651-8675`，S/P 照移 | `MainWindow.axaml.cs:1101-1105` `if (other.E.Value < 0) continue;` |
| 5 | P1 | 按住 F1–F5 不能拖、长按产生多个撤销步 | `KeyPressF`/`KeyReleaseF` `:10433-10464` + `<Motion>` `setParam.tcl:541` | `MainWindow.axaml.cs:4443-4460` 仅 KeyDown 一次 |
| 6 | P1 | `addUnderScore` 后 Ctrl+Z 让表内文件名与磁盘不一致 | 旧版 `clearUndo` `:1483` | `MainWindow.axaml.cs:3708` `PushUndoSnapshot(snapshot)` |
| 7 | P1 | 可删除某 wav 的唯一 oto 行 | `deleteEntp` 仅同 wav 有重复行才可删 `:9401-9421` | `MainWindow.axaml.cs:954-968` 只判 `Count<=1` |
| 8 | P1 | 批量改值会连带重算 O/P/C/E（应保持绝对位置） | `doChangeCell` `:1830-1837` 只 `paramU2paramS` | `TkTable.cs:618-628` `KeepOtherParamsAbsolute` |
| 9 | P1 | 粘贴越出选区、1×1 只写 1 格、尾随换行多写一行 | `pasteCell` `:9516-9613` 选区平铺 + 尺寸不符确认 + 强制 `setS=0` | `TkTable.cs:421-451` + `MainWindow.axaml.cs:920` |
| 10 | P1 | F0 分析范围/算法/窗长没传给提取器 | `-maxpitch $f0(max) -minpitch $f0(min)` `:7952-7954`，`f0(method)` `:7583` | `PitchRenderer.cs:135-136` 写死 32.7/2093；`ParamCanvas` 只传 frame/window |
| 11 | P1 | `genParam(vLow)`、`CurrentSettingProvider` 未接线 | `:3430`、`:3322-3335` | `MainWindow.axaml.cs:2901-2917`、`GenParamWindow.axaml.cs:80/291` |
| 12 | P1 | Estimate 的 HPF/LPF/ovlPattern 资源未随包发布 | `estimateParam` 读 `tools/hpf-*.txt` 等 | `SetParam.App.csproj:48-54` 只复制 exe |
| 13 | P1 | 播放自然结束后状态不复位 | `snd play -command` 清 `v(playStatus)` `:4474-4477` | `AudioPlayback.cs:22-75` 只在 Stop 清 |
| 14 | P1 | 面板显隐/高度、setS/setP、alpha、BPM 等不持久化 | `saveSettings` 存 `v f0 power startup` `:4990-5040`；`Exit` 自动保存 `:8722` | `SetParamSettings` 缺字段；`OnClosing` 不保存 |
| 15 | P1 | 波形右键菜单缺 13 项（含以鼠标为锚点的缩放） | `PopUpMenu` `:8776-8828` | `ParamCanvas.cs:1557-1626` |
| 16 | P1 | 搜索方向反了 | `v(sdirection)=0` → Prev `:4140-4145` + `setParam.tcl:142` | `MainWindow.axaml.cs:2638/2672` |
| 17 | P1 | 零点校正 `sel` 只处理当前行 | `getCurSelection` 遍历 `:2396-2401` | `MainWindow.axaml.cs:2317-2319` |
| 18 | P1 | F8 click 未裁成一拍 | `crop 0 beatLength-1` `:2896-2906` | `UttTimingMixer.cs:61-62,75,108-112` |
| 19 | P1 | BPM 每次重置 120、时间轴单位不读回 | `setBPMWindow` `:2720-2800` | `MainWindow.axaml.cs:2564/2577` |
| 20 | P1 | 生成 VCV 只遍历 oto 现有行，漏掉新录音 | `v(recList)` `:3601-3603` + `:7059-7085` | `MainWindow.axaml.cs:2871` |
| 21 | P1 | 打开无 oto 的录音目录不列 wav、不提示读 oto | `makeRecListFromDir` `:504-547` | `LoadVoicebank` `MainWindow.axaml.cs:1279-1294` |
| 22 | P1 | 拖放声库/oto.ini 无反应 | `procDnd` `:863-894` + `setParam.tcl:898` | 全仓无 `DragDrop` |
| 23 | P1 | 自动备份缺失（`setParam-backup.ini`、残留恢复提示） | `startAutoBackup`/`doAutoBackup` `:7183-7230` | 无 |
| 24 | P1 | 合并 oto 未按 fid 分组插入、不丢弃缺 wav 行 | `mergeParamFile` `:6756/6762-6766/6705-6709` | `MainWindow.axaml.cs:3151-3156` |
| 25 | P1 | 读 oto 不跳过缺 wav 行、不补空行、脏标记残留 | `readParamFile` `:6980/7060-7101/7125` | `VoicebankLayout.cs:76` 等 |
| 26 | P1 | `estimate(S/E/C/P/O)` 开关只门控写回，不门控计算基准 | `:6189/6252/6272/6301` | `ParamEstimator.cs:176/188/209/241` |
| 27 | P1 | `preEstimateParam` 缺失 | `:5561-5670` | 无 |
| 28 | P1 | 覆盖确认缺失（全表推定时） | `:6026-6030` | 无 |
| 29 | P1 | `Ctrl+Alt+@`（`autoAdjustRen2sel`）缺失 | `:429/886` + `:3711-3743` | 无 |

> 表中 1–2 为 P0；3–29 为 P1。完整证据与逐条修复建议见各分区 D 节（编号 `P1-DEV-*` … `C-DEV-*`）。

### 0.5 对 `ALIGN-HANDOFF.md` §4 十条已知结论的复核

| # | 结论 | 复核结果 |
| --- | --- | --- |
| 1 | E 在 wav 里是绝对位置，记法只影响写回符号 | **成立**。`ParamConstraints.MoveWholeS`/`MoveE` 与 `RightBlankNotation` 一致；`setParam` 里 E 只参与绝对比较（`:8422-8427/8486-8488`） |
| 2 | `setP=0` 整块平移（含 E） | **成立**。`:8443-8496` 中 S/O/P/C/E 全部 `diff` 平移 |
| 3 | `setS=1` 其它参数绝对位置不变 | **成立**。`:8504-8515` 只重算数值、`blankBroom` 才推挤 |
| 4 | `blankBroom` 勾选=推挤、未勾=被挡 | **成立**。`:8509-8540` 两支 |
| 5 | AutoFocus 换行后“选列 + 滚动居中” | **部分成立**：Tcl `jumpRec:3044-3050` **只滚动不改列**（列由调用方 `$v(listC)` 传入）。C# `FocusAutoFocusParam:4770` 额外选列。按用户实测确认保留 C# 行为，此处仅记录原版差异 |
| 6 | 表格拖选=矩形、「音」列=整行、Shift 扩展 | **成立**：`Tktable` 原生矩形 + `setCellSelection:9644-9659` |
| 7 | 频谱/能量/F0 跟随 `_scrollSeconds` + pps；上限 48000px | **成立**（v1.1.4 已修）；剩余差异见 `P3-DEV-13`（频谱固定 2000px 位图放大后糊） |
| 8 | F0 显示范围独立于分析范围，八度 2..5 | **成立**：`f0(showMin)=60/showMax=400` 与 `f0(min)=60/max=800` 分离；但 C# 默认 `ShowMaxHz=0` 回退到 800，默认纵轴与旧版 400 不同（B2 记录） |
| 9 | F10 的 `WorkingDirectory` 必须是声库目录，S/C/E 传毫秒 | **成立**（v1.1.4 已修） |
| 10 | F8 优先 `guideBGM/click.wav`，最多 20 行 | **基本成立**；新增发现：click 未按一拍裁剪（见 #18） |

### 0.6 明确不做（不进入修复清单）

- Tcl 插件宿主（`readPlugin`/`runPlugin`/`readPluginResult`、`plugins/*.tcl`、`lib-an`）——HANDOFF §5。
- 旧 `.tcl` 初始化文件导入/导出（`readSettings`/`doReadInitFile`）——HANDOFF §5。
- 真实音频后端与 Audio I/O 设备枚举（`audioSettings`/`setIODevice` 的设备部分）——winmm `PlaySound` 不变。
- 独立参数表窗口 `.entpwindow`（已改为单窗内嵌）。
- Tk 专有的 `tk_popup` 坐标、`grab` 焦点、`windowPlacement`/`changeWindowBorder`。
- 缓存文件 `*.setParam-Scache`（C# 内存缓存替代，无用户可见语义）。
- OREMO 专用分支 `doGenParamForOREMO`。

---

## 1. 审计方法与可复核性

1. 旧版源码为 Shift-JIS；审计时统一转成 UTF-8 副本放在 `.audit/tcl-utf8/`，**行号与原文件逐行一致**，报告中的 Tcl 行号均指向该副本。
2. 每个 proc 至少读两处：Tcl 的完整 proc 体 + C# 对应方法体；只“名字对得上”不算 ok。
3. 全局量按四问核对：C# 字段 / 写 / 读 / 持久化；读取方必须是真正使用它的绘制或计算代码。
4. bind 逐条落到 C# 的按键/指针处理代码；缺失要写出 grep 关键词与 0 命中。
5. 每条 D 节结论都带“原版语义（Tcl 行 + 原文）→ C# 现状（文件:行）→ 差异 → 影响 → 修复建议 → 验证方式”。
6. 每个分区都有“自证区”，抄录关键 Tcl/C# 原文行，主智能体已抽查其中 20 余条（含注释丢失、Alt 联动、`jumpRec`、`CurrentSettingProvider`、`vLow`、`EstimateResources`、`addUnderScore`、`Ctrl+Alt+D`）。

---

## 2. 分区明细

以下各节保留各审计员的原始编号（`P1-DEV-xx`、`B2-DEV-xx`、`C-DEV-xx` 等），便于与修复提交互相引用。


---

## 2.1 proc：启动 / 文件 I/O / 菜单 / 备份 / 插件 / 初始化（38）

### P1 启动 / 文件 I/O / 菜单 / 备份 / 插件 / 初始化 审计

> 审计员：aud-p1　时间：2026-12-07
> 覆盖：38 个 proc（`.audit\scope-P1.txt` 全部条目）
> 事实来源：`.audit\tcl-utf8\proc-setParam.tcl`、`.audit\tcl-utf8\setParam.tcl`、`.audit\tcl-utf8\proc-text.tcl`、`.audit\tcl-utf8\globalVar.tcl`
> 只读：未修改 `src/`、`docs/` 任何文件。

#### 结论统计
- ok: 11　偏差: 15　缺失: 6　不适用: 6　未验证: 0

#### A. 明细表

| # | proc / 全局量 / bind | Tcl 行 | 职责（一句话） | C# 对应（文件:方法） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `resetDisplay` | 480-503 | 把当前行设为第 1 行、重载 wav、重绘、刷标题 | `MainWindow.ShowSet` (MainWindow.axaml.cs:1296) | ok |
| 2 | `makeRecListFromDir` | 504-547 | 停/启自动备份、读同目录 db 初始化文件、扫 `$saveDir/*.wav` 重建列表、可选提示读 oto.ini | `MainWindow.LoadVoicebank` (MainWindow.axaml.cs:1279) | 偏差 |
| 3 | `readSettings` | 650-660 | 选 `.tcl` 初始化文件并 `doReadInitFile` | `MainWindow.LoadInitialisationFile` (MainWindow.axaml.cs:1667) | 不适用 |
| 4 | `doReadInitFile` | 665-716 | 读 `set x(y) {...}` 白名单语法、source、替换 `_SETPARAM_TOPDIR_` | `SettingsStore.Load` (SettingsStore.cs:18) + `LoadInitialisationFile` (:1667) | 不适用 |
| 5 | `saveRecList` | 721-742 | 弹保存框把 `v(recList)` 逐行写成 txt | `MainWindow.SaveVoiceList` (MainWindow.axaml.cs:3209) | 偏差 |
| 6 | `readRecList` | 747-781 | 弹打开框读音名列表、清空重建 `paramU`、刷新显示 | `MainWindow.LoadVoiceList` (MainWindow.axaml.cs:3241) | 偏差 |
| 7 | `readOvlPattern` | 786-810 | 读重叠推定前缀表（空白分隔 token） | `EstimateResources.Load` (EstimateResources.cs:44) → `OverlapPatternMatcher.Load` (OverlapPatternMatcher.cs:36) | ok |
| 8 | `fontSetting` | 815-836 | 按 `v(bigFontSize/fontSize/smallFontSize)` 建 3 个字体 | `TkTheme.axaml:22-23` + `MainWindow.ApplySettings` (:1744) | 偏差 |
| 9 | `execExternal` | 841-858 | `cmd /c start` 打开 URL/文件 | `MainWindow.OpenExternal` (MainWindow.axaml.cs:3733) | ok |
| 10 | `procDnd` | 863-894 | 拖放目录/oto.ini/wav 到窗口切换声库 | **无**（`grep DragDrop`/`AllowDrop` 全 `src` 0 命中） | 缺失 |
| 11 | `choosesaveDir` | 900-945 | 未保存确认、选目录、更新历史、可选读 oto.ini | `MainWindow.ChooseFolder` (MainWindow.axaml.cs:1394) | 偏差 |
| 12 | `readWavFile` | 950-973 | 读当前行 wav、非单声道转 mono、按 `showWhole`/48000px 上限调缩放 | `MainWindow.LoadEntry` (:978) + `ParamCanvas.LoadWav` (ParamCanvas.cs:233) | ok |
| 13 | `setSinScale` | 978-988 | 生成 2..5 八度、12 半音的频率/音名表（27.5·2^n） | `SettingsWindow.ToneFrequency` (SettingsWindow.axaml.cs:708) | ok |
| 14 | `waitWindow` | 995-1012 | F0 计算期间 grab 锁键鼠的等待窗 | `ProgressWindow.Show` (ProgressWindow.axaml.cs:49) + 异步 `RebuildAnalysis` (ParamCanvas.cs:1044) | 不适用 |
| 15 | `saveSysIniFile` | 9698-9720 | 存 autoSaveInitFile / waveFileExt / openStartDialog / undoLimit / 两组最近目录 | `SettingsStore.TrySave` (SettingsStore.cs:57)；字段见 `SetParamSettings.cs:26-29` | 偏差 |
| 16 | `readSysIniFile` | 9725-9752 | 读回上述字段（缺项保留默认） | `SettingsStore.Load` (SettingsStore.cs:18) | 偏差 |
| 17 | `openRecentDir` | 9758-9771 | 最近目录菜单动作（父目录项=以父目录为起点再弹选择框） | `MainWindow.RebuildRecentMenus` (:630) | 偏差 |
| 18 | `renewMenu` | 9776-9788 | 清空并重建两个"最近目录"子菜单 | `MainWindow.RebuildRecentMenus` (:630) | ok |
| 19 | `setMenu` | 9793-9962 | 构建 File/Undo/Show/Options/Tools/Help 全部菜单、勾选与命令 | `MainWindow.BuildMenu` (MainWindow.axaml.cs:253) | 偏差 |
| 20 | `usage` | 9967-9970 | 打印 `usage: argv0 [-d saveDir|-f initScript]` | `AppCommandLine.Parse` (AppCommandLine.cs:10) | 偏差 |
| 21 | `Exit` | 8682-8727 | 未保存确认（含"另存为并退出"）→ 存 ini → 停备份 → 存初始化文件 → 退出 | `MainWindow.OnClosing` (:3856) / `ConfirmExitAsync` (:3876) | 偏差 |
| 22 | `Version` | 8882-8886 | 弹版本框 `appname version version` | `MainWindow.ShowVersion` (MainWindow.axaml.cs:3784) | ok |
| 23 | `startAutoBackup` | 7183-7204 | 发现残留 backup.ini 时警告并二选一；按 `v(autoBackup)` 分启动定时器 | **无**（`grep AutoBackup` 0 命中；仅 `OtoBackup.BackupBeforeSave` OtoBackup.cs:9） | 缺失 |
| 24 | `stopAutoBackup` | 7209-7217 | 取消 `after` 定时器并删备份文件 | **无** | 缺失 |
| 25 | `doAutoBackup` | 7222-7230 | 每 `v(autoBackup)` 分钟写 `setParam-backup.ini` 并续订 | **无** | 缺失 |
| 26 | `saveCacheFile` | 7357-7386 | 把 paramS 以 5×double 二进制写 `*.setParam-Scache` | **无**（`grep Scache`/`SaveCache` 0 命中） | 缺失 |
| 27 | `readCacheFile` | 7391-7417 | 读回 paramS 缓存 | **无** | 缺失 |
| 28 | `readCommentFile` | 7138-7163 | 读 `*-comment.txt` 按行填注释列、行数不符时警告 | `OtoFile.LoadComments` (OtoFile.cs:247)（**主流程从未调用**） | 偏差 |
| 29 | `saveCommentFile` | 7316-7350 | 有注释或文件已存在时写 `*-comment.txt` | `OtoFile.SaveComments` (OtoFile.cs:269)，由 `OtoFile.Save` (:227) 调用 | 偏差 |
| 30 | `readParamFile` | 6907-7133 | 读 oto.ini：跳过 wav 缺失行并警告、无记录 wav 补空行、读缓存/注释、按首行定 E 记法、清脏 | `MainWindow.OpenOtoFile` (:1418) + `VoicebankLayout.LoadAll` (VoicebankLayout.cs:48) + `OtoFile.Load` (OtoFile.cs:65) | 偏差 |
| 31 | `saveParamFile` | 7240-7310 | 写 oto.ini（记录已开文件、清脏、带注释文件；"另存为"分支）；缓存见 DEV-16 | `SaveCurrentSet` (:1597) / `SaveCurrentSetAs` (:1620) + `OtoFile.Save` (OtoFile.cs:212) | ok |
| 32 | `mergeParamFile` | 6636-6831 | 按 fid+alias 覆盖 S/O/P/C/E；未命中的按 fid 分组插入，wav 不存在的丢弃 | `MainWindow.MergeOto` (MainWindow.axaml.cs:3119) | 偏差 |
| 33 | `readPlugin` | 5279-5359 | 扫 `plugins/*/plugin.txt`，按 all/region/single 排序注册 | **无** | 不适用 |
| 34 | `runPlugin` | 5364-5449 | 生成 inParam、可选 F0/power、执行插件、回读结果 | **无** | 不适用 |
| 35 | `readPluginResult` | 6834-6901 | 把插件输出按行号写回指定区间 | **无** | 不适用 |
| 36 | `runExplorer` | 7168-7178 | 资源管理器打开保存目录 | `MainWindow.OpenSaveFolder` (MainWindow.axaml.cs:1468) | ok |
| 37 | `_updateDirHistory` | 9660-9680 | 最近目录去重、置顶、按 `v(dirHistoryMax)` 截断 | `MainWindow.RememberRecent` (:676) | ok |
| 38 | `updateDirHistory` | 9685-9693 | 同时更新父目录历史并 `renewMenu` | `MainWindow.RememberRecent` (:676) | ok |

#### B. 不适用 / 未验证说明

- **#3 `readSettings` / #4 `doReadInitFile`**：原版是 Tcl 脚本白名单执行（`set x(y){...}` + `source`，665-716）。HANDOFF §5「明确不做」列出「旧 `.tcl` 初始化文件导入」，C# 用 `settings.json` + `SettingsStore.Load(path)`（SettingsStore.cs:18，`MainWindow.axaml.cs:1689`）替代，格式与语义均不同 → 标 `不适用`。但**保存侧**行为仍有偏差，见 DEV-12（#21 `Exit`）。
- **#14 `waitWindow`**：原版用 `grab set` 阻止 F0 计算期间键鼠输入（995-1012，注释说明"入力すると落ちることがある"）。C# F0/频谱是后台异步 `RebuildAnalysis`（ParamCanvas.cs:1044，`_analysisVersion` 作废旧结果），主线程不会在执行中崩，等待窗的"防崩溃"目的不成立 → `不适用`；进度反馈由 `ProgressWindow` 提供。
- **#33-35 插件三件套**：HANDOFF §5「明确不做：Tcl 插件宿主（`plugins/*.tcl`）」。全 `src` 递归 grep `readPlugin`/`runPlugin`/`ReadPluginResult` 均 0 命中，`BuildMenu` 中也没有插件级联菜单（对比 `proc-setParam.tcl:9947-9956`）。`IntegrationLog.cs:11` 只写 VLabeler 协议日志（`plugin.log`），不是插件宿主 → `不适用`。
- 无 `未验证` 条目。唯一未逐项实测的子行为是 #31「另存为时覆盖同名文件是否二次确认」：C# 交给系统保存对话框（`SaveCurrentSetAs` MainWindow.axaml.cs:1627 `SaveFilePickerAsync`），而原版是显式 `tk_dialog` 确认（7240-7258 的 `saveParamFile,confm` 分支）；不单列偏差，但实机验证时应确认系统对话框是否带覆盖提示。

#### D. 偏差详情

##### P1-DEV-01　`makeRecListFromDir`　[P1]
- **原版语义**：`proc-setParam.tcl:507-515` 先 `stopAutoBackup`、把备份路径设为 `$v(saveDir)/setParam-backup.ini`、`startAutoBackup`，再读同目录的 `$startup(initFile)` 尾巴文件：
  ```
  507:   ;# 自動バックアップの停止と開始
  512:   set dbInitFile [format "%s/%s" $v(saveDir) [file tail $startup(initFile)]]
  513:   if [file exists $dbInitFile] { doReadInitFile $dbInitFile }
  ```
  只扫 `$saveDir/*.$v(ext)`（`518`，非递归），把"去掉扩展名的文件名"当 recList，`initParamU 0 $recList`（`530`）重建整张表；`533-545` 若 `readParam != 0` 弹「Load voice configuration file?」，三个选项：读 oto.ini / 不读 / `genParamWizard`（自动推定）。
- **C# 现状**：`MainWindow.LoadVoicebank`（MainWindow.axaml.cs:1279-1294）调用 `VoicebankLayout.LoadAll(root)`（VoicebankLayout.cs:48-94），递归枚举**所有** `oto.ini`，直接选中第一个有数据的 set，`SaveDirButton.Content=root`，`RememberRecent(root)`。没有备份起停、没有同目录初始化文件、没有 recList、没有"是否读 oto.ini/自动推定"提问。
- **差异**：(1) 备份链路整段缺失（见 DEV-13/14/15）；(2) 不读"声库级初始化文件"；(3) 目录扫描改为递归找 oto.ini 而非扫 wav 生成空表；(4) 缺 `makeRecListFromDir,q` 三选一提示与 `genParamWizard`。
- **影响**：打开一个"有 wav、还没 oto.ini"的新录音目录时，表格是空的（原版会列出所有 wav 名，可逐行填参数）；也不会被提示自动推定。
- **修复建议**：`MainWindow.LoadVoicebank` 增加"ota 为空时用目录内 `*.wav` 生成占位行（alias 空、S/O/P/C/E=0）"的分支，并在选择目录后按原版提供"读 oto.ini / 不读"询问（`ChooseFolder` 侧）。备份与声库级初始化文件分别见 DEV-13/DEV-12。
- **验证方式**：新建空目录放 2 个 wav（无 oto.ini）→ 打开；期望表格出现 2 行空参数（对齐 `initParamU` 9016-9026）。

##### P1-DEV-02　`saveRecList`　[P2]
- **原版语义**：`721-742` 弹保存框（默认 `$v(recListFile)`），把 `v(recList)` 每行 `puts` 一次；失败分别报 `saveRecList,errMsg/errMsg2`，成功设 `v(msg)=doneMsg`。
- **C# 现状**：`MainWindow.SaveVoiceList`（3216-3220）取 `_currentSet.File.Entries` 的 `Morae.FileId` 去重后交 `SaveVoiceListLines`（3223-3239），`File.WriteAllLinesAsync` 直接写盘，无 try/catch（IO 异常会冒到 async void 的未处理路径）。
- **差异**：数据源不同（`v(recList)` 是"目录里的 wav 名全集"，C# 只有 oto.ini 里已有的行）；无写失败提示、无默认文件名记忆。
- **影响**：导出的 reclist 会漏掉尚未写进 oto.ini 的 wav；磁盘错误时静默/崩溃而不是提示。
- **修复建议**：`SaveVoiceListLines` 包 `try/catch (IOException/UnauthorizedAccessException)` 并 `SetStatus` 报错；数据源改为"目录 wav 全集"（与 DEV-01 的补空行逻辑共用）。
- **验证方式**：单测/实机：目录含 3 wav、oto.ini 只有 1 行 → 保存列表应为 3 行。

##### P1-DEV-03　`readRecList`　[P2]
- **原版语义**：`768-780` 把整份文本按任意空白切成单词、清空后写回 `v(recList)`，`initParamU` 按新列表**重建 `paramU`**（8997-9031：先 `array unset paramU`，只有 fid 和 `R`，没有旧参数值），再 `clearUndo`。
- **C# 现状**：`MainWindow.LoadVoiceList`（3241-3303）只把现有 `Entries` 按列表顺序**重排**（`sorted.AddRange`），列表外的行追加在末尾；不新建行、不清 undo 之外的东西（实际 `PushUndo` 是保留历史）。
- **差异**：原版=用列表重建行（会丢未列出的参数），C#=仅排序；`readRecList` 的"以列表为准"语义没有实现。
- **影响**：导入的音名列表里若有 oto.ini 中没有的名字，不会出现对应行；行为比原版"温和"，但与原版不一致（若用户依赖它清空多余行则失效）。
- **修复建议**：`LoadVoiceList` 里对 order 中每个 id：有对应行则移动，无对应行则按 `initParamU` 语义补空行（`FileName=id+".wav"`、alias 空、数值 0、注释空）。
- **验证方式**：单测（Core 层抽出"按 reclist 重排/补行"函数）+ 实机导入 3 名列表到 1 行 oto。

##### P1-DEV-04　`fontSetting`　[P2]
- **原版语义**：`828-833` 用 `$t(fontName)` 与 `v(bigFontSize)=24 / v(fontSize)=18 / v(smallFontSize)=14`（globalVar.tcl:66-68）创建 `bigkfont/kfont/smallkfont` 三种命名字体，全局控件引用。
- **C# 现状**：字体是主题常量：`TkTheme.axaml:22-23`（`TkUiFont=Tahoma`、`TkBigFont=Arial`）、`TkTheme.axaml:52-53`（Tahoma 12）；大标签 `MainWindow.axaml:21,25,28` 直接 `Arial 32`；表格字号/行高来自设置（`MainWindow.axaml.cs:1744-1745`）。
- **差异**：三种字号没有对应设置项（只有表格字号）；小字体（smallkfont）无独立值；字体族不可配。
- **影响**：纯外观差异，无功能影响；但原版可通过初始化文件改 `v(fontSize)` 调整整体字号，C# 只能改表格。
- **修复建议**：把 `TkBigFont/TkUiFont` 的字号纳入 `AppearanceSettings`（已在设置窗有表格字号，可并列），至少让三处常量来自同一设置对象。
- **验证方式**：实机改表格字号观察表格/大标签；对照 globalVar 默认值 24/18/14。

##### P1-DEV-05　`procDnd`　[P1]（缺失）
- **原版语义**：绑定在 `setParam.tcl:898`：`dnd bindtarget . text/uri-list <Drop> {procDnd %D}`；`863-894` 先做未保存确认，再按拖入对象分派：目录→`v(saveDir)=obj; makeRecListFromDir; resetDisplay`；`*.ini`→`saveDir=dirname; makeRecListFromDir 0; readParamFile $obj`；普通文件→用其所在目录。
- **C# 现状**：无。`grep -r "DragDrop|AllowDrop|DragEventArgs" src` 0 命中；`MainWindow.axaml` 也没有 `DragDrop.AllowDrop`。启动参数只认 `--wav/--voicebank`（AppCommandLine.cs:10-23）。
- **差异**：整条拖放入口缺失。
- **影响**：用户把声库文件夹/oto.ini 拖到窗口上没有任何反应（原版是主要打开方式之一）。
- **修复建议**：`MainWindow` 设 `DragDrop.SetAllowDrop(this, true)` 并处理 `DragDrop.DropEvent`：目录→`LoadVoicebank`；`*.ini`→ 以父目录 `LoadVoicebank` 后定位到该 oto；统一先走 `ConfirmDiscardEdits()`。
- **验证方式**：实机把 `sandbox-run\neg` 拖进窗口 → 应加载该声库；拖 `oto.ini` → 应定位到该文件对应 set。

##### P1-DEV-06　`choosesaveDir`　[P2]
- **原版语义**：`900-945`：未保存确认 → `tk_chooseDirectory -mustexist 1`（先在 `v(saveDir)` 里 `cd` 规避日文路径 bug，913-920）→ 目录不存在报错返回 0 → `v(saveDir)=dir; updateDirHistory; v(msg)=doneMsg`；`933-938` 若 `readParam!=0` 再问「Load voice configuration parameter file as well?」并读 `$v(saveDir)/oto.ini`；返回 1/0。
- **C# 现状**：`MainWindow.ChooseFolder`（1394-1416）先 `ConfirmDiscardEdits()`，再用 `OpenFolderPickerAsync`，"选中即 `LoadVoicebank(path)`"，状态栏 `loaded N scale(s)`；不询问是否读 oto.ini。
- **差异**：缺"选目录后再问是否读 oto.ini"这一步；返回 1/0 语义被 `async Task` 取代（调用方不再分支）；`v(msg)` 文案不同。
- **影响**：选到一个还没有 oto.ini 的目录时直接"加载 0 个"，不会问要不要读/自动推定（见 DEV-01）。
- **修复建议**：`ChooseFolder` 在 picker 返回后按原版加一次二选一提示（读 oto.ini / 仅建列表），再决定 `LoadVoicebank` 还是 DEV-01 的空表路径。
- **验证方式**：实机选一个只有 wav 的目录，观察提示。

##### P1-DEV-07　`saveSysIniFile`　[P2]
- **原版语义**：`9698-9720` 写 `setParam-setting.ini`，恰好 6 类字段：`autoSaveInitFile`、`waveFileExt`（`v(ext)`）、`openStartDialog`（`startup(choosesaveDir)`）、`undoLimit`、`recentDir<i>`（全量 `v(dirHistory)`）、`recentPDir<i>`。
- **C# 现状**：`SettingsStore.TrySave`（SettingsStore.cs:57-86）写 `settings.json`；`SetParamSettings.cs:25-29` 只有 `RecentFolders`/`RecentParentFolders`（全量、无 `recentDirN` 键名）；`autoSaveInitFile`/`waveFileExt`/`openStartDialog`/`undoLimit` **均无字段**（`SetParamSettings.cs:6-30` 全文已读）。
- **差异**：6 类字段只保留 2 类；`v(ext)` 在 C# 被硬编码为 `*.wav`/`.wav`（`MainWindow.axaml.cs:3200,3402`、`OtoEntry.cs:66`），不能再配置。
- **影响**：无法把波形扩展名改成别的（原版改 init 文件即可）；撤销上限/退出自动存初始化文件/启动是否弹框都无对应设置（部分由其它设置项替代，但无 1:1 映射）。
- **修复建议**：若要保留可配置性，在 `SetParamSettings` 增加 `WaveFileExtension`、`UndoLimitMb`、`AutoSaveInitFile`、`ShowFolderDialogOnStartup` 并把硬编码 `*.wav` 改为读取该字段。
- **验证方式**：单测（设置往返）+ 实机改扩展名后"生成音名列表/移除 DC"是否扫到新扩展名（当前必然只扫 wav）。

##### P1-DEV-08　`readSysIniFile`　[P2]
- **原版语义**：`9725-9752` 先把两组历史清空，再逐行正则：`recentDirN`/`recentPDirN` 按序号 `linsert`；`openStartDialog` 同时写 `startup(makeRecListFromDir)` 与 `startup(choosesaveDir)`；`waveFileExt` 写 `v(ext)`；`undoLimit` 写 `v(undoLimit)` 并按 `undoLimitWeight` 换算 `v(undoLimitStrLen)`；缺项保留 globalVar 默认。
- **C# 现状**：`SettingsStore.Load`（SettingsStore.cs:18-47）整体反序列化，缺失段用属性初始值（`SetParamSettings.cs:9-29`）；没有 `openStartDialog`/`waveFileExt`/`undoLimit` 概念，也没有"撤销上限按 MB 换算"（撤销是 100 条快照，`MainWindow.axaml.cs:1498-1501`）。
- **差异**：字段集合不一致（见 DEV-07）；撤销上限语义不同（条数 vs MB）。
- **影响**：原版 `undoLimit=0`（禁用撤销）无法表达；最近的启动行为"是否弹目录框"无法持久化（见 DEV-06/DEV-12）。
- **修复建议**：同 DEV-07；撤销若要贴近，可给 `EditingSettings` 加 `UndoLimitMb` 并在 `PushUndoSnapshot` 里按估算内存裁剪（当前 100 条硬编码）。
- **验证方式**：单测：`undoLimit` 语义（0=禁用）需新增行为测试；其余按 DEV-07。

##### P1-DEV-09　`openRecentDir`　[P2]
- **原版语义**：`9758-9771` 两个模式：`mode=1` → `choosesaveDir 0 $dir`（把 `$dir` 当已选目录，走 DEV-06 的"是否读 oto.ini"流程）失败即返回；`mode=0`（父目录菜单项）→ 先 `v(saveDir)=$dir` 再 `choosesaveDir`（**弹目录选择框、以父目录为起点**）；成功后 `makeRecListFromDir 1; resetDisplay; updateDirHistory`。
- **C# 现状**：`RebuildRecentMenus`（630-674）两个菜单都用同一动作：`ConfirmDiscardEdits()` → `LoadVoicebank(path)`（646、665）。
- **差异**：父目录菜单项原版是"以此为起点再选子文件夹"，C# 直接把父目录当声库加载。
- **影响**：点"Open The Parent of Recent Folder..."会加载整个父目录（递归扫描所有 oto.ini），而不是让用户挑一个子目录；在大声库里可能加载出几十个 set。
- **修复建议**：父目录菜单项改为"先 `OpenFolderPickerAsync`（`SuggestedStartLocation`=该父目录）→ 选中后 `LoadVoicebank`"；或改成调用 DEV-06 的流程。
- **验证方式**：实机点父目录菜单项应出目录选择框。

##### P1-DEV-10　`setMenu`　[P2]
- **原版语义**：`9793-9962` 的菜单树：
  - File：`choosesaveDir`→dirHistory→pDirHistory→sep→`readParamFile/saveParamFile/saveParamFileAs/readUstFile/mergeParamFile`→sep→`readSettings/saveSettings`→**`file,test` 子菜单**（`makeRecList / readRecList / saveRecList`，9830-9836）→sep→`Exit`；
  - Show：Time Zoom（`zoom0/zoom100/zoom1000/zoom5000/zoom10000/zoomMax/changeZoomX` 共 7 项，9819-9825）、Time Axis、4 个面板 check（`v(showWave/showSpec/showpow/showf0)`）、alwaysOnTop check、setAlpha；
  - Options/Tools/Help 见 9891-9961（Tools 无 `lib-an` 项，`autoParamEstimation` 被注释掉 9927）。
- **C# 现状**：`BuildMenu`（253-456）。File 多出 `Voicebank Scale` 子菜单（280-281）与 `Normally Unused Features` 分组（274-278）；Show 的缩放菜单多 3 项（`x1000/x5000/x10000`，309-311，原版只有到 `x100`：proc-text.tcl:378-383 与 `zoomX` 4355-4373 的 `wavepps=cWidth/len*zoom/100` 对应）；Options 多 `Language` 子菜单（392-412）；Tools 多 `CV (2) (by External Tool 'lib-an')`（419）；无插件级联（原版 9947-9956）。
- **差异**：菜单项集合与勾选默认值不同；且面板显隐勾选不持久化（构造函数 115-142 写死 `ShowSpectrum/Power/F0=false`，`ApplySettings` 1703-1747 不读它们；原版这些是 `v(show*)` 全局量，随 `setParam-init.tcl` 保存）。
- **影响**：重启后面板显隐回到默认（用户上次开着的 F0/能量面板消失）；多出的菜单项与原版不对应（x1000/x5000/x10000 实际是"整幅的 1000/5000/10000 倍"，远超原版最大 x100，容易误解）。
- **修复建议**：删掉多余的 `x1000/x5000/x10000`（或改成与原版 `zoomRate` 语义一致的档位），把 `ShowWave/ShowSpectrum/ShowPower/ShowF0` 落到 `PanelSettings` 并在 `ApplySettings` 回填。
- **验证方式**：实机对比菜单截图；改面板显隐→重启检查是否保留。

##### P1-DEV-11　`usage`　[P2]
- **原版语义**：`9967-9970`：`puts "usage: $argv0 \[-d saveDir|-f initScript\]"`；由 `setParam.tcl:207-210` 在参数非法时调用（`-saveDir` / `-script` 是合法开关，183-190）。
- **C# 现状**：`AppCommandLine.Parse`（AppCommandLine.cs:10-23）只识别 `--wav`、`--voicebank`，循环 `i < args.Length-1`（最后一个孤立参数直接忽略），没有 `usage` 输出，也没有非法参数提示；`Program.Main`（Program.cs:22）解析后照常启动 GUI。
- **差异**：开关名不同（`-saveDir` vs `--voicebank`）；无 `-f/-script` 对应（初始化文件由 GUI 加载）；无 "invalid option + usage" 分支。
- **影响**：沿用旧版命令行/快捷方式的用户不会得到任何提示，程序只是"装作没看见"地打开上次声库。
- **修复建议**：`Parse` 遇到未知参数时 `StartupProbe`/stderr 打印 `usage: ... [-d saveDir|-f initScript]` 兼容别名（`-d`/`-saveDir`、`-f`/`-script`），至少不要静默。
- **验证方式**：`setParam.exe -saveDir X` 应显示用法或生效（当前必然无效）。

##### P1-DEV-12　`Exit`　[P2]
- **原版语义**：`8682-8727`：`v(paramChanged)` 时确认（普通模式 4 选项：`Exit,a1` 保存退出 / `Exit,a1b` 另存为退出 / `Exit,a2` 不保存 / `Exit,a3` 取消），保存失败则中止退出；随后 **`saveSysIniFile`（8720）**、**`stopAutoBackup`（8721）**、若 `v(autoSaveInitFile)` 则 **`saveSettings $startup(initFile)`（8722-8724）**，最后 `destroy .; exit`。
- **C# 现状**：`OnClosing`（3856-3874）仅在 `_dirty` 时异步 `ConfirmExitAsync`（3876-3900）：`AskUnsavedChangesAsync(..., allowSaveAs:true)`（3920-3985，按钮 Save / Save As / Don't Save / Cancel），`SaveCurrentSet()/SaveCurrentSetAs()` 失败即中止。**没有**退出时 `SettingsStore.TrySave`、也没有"自动保存初始化文件"与备份清理（C# 无备份）。
- **差异**：(1) 确认框的按钮集合与语义基本对齐（含"另存为并退出"）；(2) 退出时的设置落盘与初始化文件生成缺失；(3) `CloseReason==ApplicationShutdown/OSShutdown` 时**跳过**确认（3859），原版 `Alt+F4` 走同一 `Exit` 一定会问。
- **影响**：关机/系统注销时未保存的修改会静默丢失（原版会拦下来问）；"退出时自动存配置"的行为不存在（设置项改动即时保存，影响较小）。
- **修复建议**：`ConfirmExitAsync` 成功后补 `SettingsStore.TrySave(_settings)`；若实现 `AutoSaveInitFile`（DEV-07）则在退出时写出。`OSShutdown` 分支至少保留一次同步保存（不做确认也应保存可自动保存的部分）。
- **验证方式**：实机改参数→任务管理器结束进程对照；正常退出后检查 settings.json mtime。

##### P1-DEV-13　`startAutoBackup`　[P1]（缺失）
- **原版语义**：`7183-7204`：`v(backupParamFile)` 空则返回；若备份文件已存在则弹 `autoBackup,q`（proc-text.tcl:492"上次可能异常结束"）二选一：`a1`=打开其所在文件夹并 `exit`，`a2`=删掉备份继续；之后 `if {$v(autoBackup) > 0} { after [expr $v(autoBackup) * 60000] doAutoBackup }`（默认 `v(autoBackup) 5` 分钟，globalVar.tcl:164）。
- **C# 现状**：无。全 `src` grep `AutoBackup` 0 命中；只有保存前的一次性备份 `OtoBackup.BackupBeforeSave`（OtoBackup.cs:9，`MainWindow.SaveCurrentSet` 1607 调用），不是"周期性+崩溃恢复"机制。
- **差异**：没有"上次异常退出"检测与恢复引导，也没有周期备份。
- **影响**：程序崩溃/断电后，最多丢失上次手动保存之后的全部改动（原版最多丢 5 分钟）。
- **修复建议**：新增 `AutoBackupService`：保存目录变更时设 `backupPath=$saveDir/setParam-backup.ini`，启动时检测残留并按 `autoBackup,q` 文案二选一，`DispatcherTimer` 每 `AutoBackupMinutes`（建议默认 5）调 `saveParamFile(backupPath, autoBackup:1)`。
- **验证方式**：单测（定时器逻辑/文件名）+ 实机杀掉进程后重启看提示。

##### P1-DEV-14　`doAutoBackup`　[P1]（缺失）
- **原版语义**：`7222-7230`：`v(backupParamFile)` 空或 `v(autoBackup)<=0` 则返回；暂存 `v(paramFile)` → `saveParamFile $v(backupParamFile) 1`（`autoBackup=1`：不写缓存、不弹消息，7240 注释 7236-7238）→ 还原 `v(paramFile)` → 再 `after` 续订。
- **C# 现状**：无对应方法（grep `Backup` 只命中 `OtoBackup`，OtoBackup.cs:9 是 `oto.ini.bak` 两代轮转，用于"保存前自保"）。
- **差异**：无周期写备份、无"备份保存不污染当前文件名/不写缓存"的语义。
- **影响**：同 DEV-13。
- **修复建议**：抽 `SaveTo(path, isAutoBackup)`：自动备份路径不更新 `OtoFile.SourcePath`、不 `SetDirty(false)`、不写注释/缓存、不弹状态。
- **验证方式**：单测：自动备份后 `_currentSet.File.SourcePath` 不变、`_dirty` 不变。

##### P1-DEV-15　`stopAutoBackup`　[P2]（缺失）
- **原版语义**：`7209-7217`：`after cancel doAutoBackup`，若 `v(backupParamFile)` 非空且存在则 `file delete`，最后清空 `v(backupParamFile)`；由 `makeRecListFromDir`（508）、`Exit`（8721）调用。
- **C# 现状**：无（无定时器可取消，无备份文件可删）。
- **差异/影响/修复**：随 DEV-13/14 一起实现（换目录、正常退出时取消定时器并删备份）。
- **验证方式**：正常退出后 `$saveDir` 下不应残留备份文件。

##### P1-DEV-16　`saveCacheFile`　[P2]（缺失）
- **原版语义**：`7357-7386`：仅当 `sv(appname)=="setParam"`；文件名 `"%s.%s-Scache" [file rootname $fn] $sv(appname)`（即 `oto.setParam-Scache`），二进制写 `paramUsize-1` 行 × 5 个 `double`（S,C,E,P,O 的内部秒值）；`saveParamFile` 里"必须早于 oto.ini 保存"（7298）。
- **C# 现状**：无（grep `Scache`/`SaveCache` 0 命中）。`paramS` 概念也不存在（参数直接在 `OtoEntry` 上）。
- **差异**：缓存整个缺失。
- **影响**：仅性能：每次读 oto.ini 都要重新解码 wav 计算 `SoundLength`（`ParamCanvas.LoadWav` 233 / `TkTable.SoundLengthSeconds`）。功能不受影响。
- **修复建议**：可不做；若做，按"oto 路径 + mtime"命名的 JSON/二进制旁路缓存，并在 `OpenOtoFile` 前读、`SaveCurrentSet` 后写。
- **验证方式**：性能对比（大音量声库打开耗时）。

##### P1-DEV-17　`readCacheFile`　[P2]（缺失）
- **原版语义**：`7391-7417`；`readParamFile` 在 `file mtime(cache) >= mtime(oto.ini)` 时才用（6953-6959、7033），逐行 `binary scan ... d1 paramS($r,$kind)`。
- **C# 现状**：无。
- **差异/影响/修复**：同 DEV-16（含"缓存比 oto.ini 新才用"的判定）。
- **验证方式**：单测 mtime 判定。

##### P1-DEV-18　`readCommentFile`　[P0]
- **原版语义**：`7138-7163`：`readParamFile` 末尾以 `readCommentFile [format "%s-comment.txt" [file rootname $fn]]`（7105）读取同名注释文件，逐行写入 `paramU($commNum+1,7)`；行数与 `paramUsize` 不符时弹 `readCommentFile,err` 警告（7156-7160）。
- **C# 现状**：`OtoFile.LoadComments`（OtoFile.cs:247-263）实现是对的，但**打开声库的链路没有调用**：`VoicebankLayout.LoadAll` 显式传 `loadComments: false`（VoicebankLayout.cs:76）；`LoadComments` 方法本身只在 `OtoFile.Load` 内被调用（OtoFile.cs:83-86）。全仓 `OtoFile.Load` 里传默认值（=加载注释）的只有 `MergeOto`（MainWindow.axaml.cs:3140）与 `AliasComplement`（:3482）——即只有"被合并/被补全的另一个文件"会加载注释，当前声库永远不加载。
- **差异**：打开声库后注释列恒为空；行数不符的警告也没有。
- **影响**：**用户已有注释在界面上全部消失**；随后任意保存会把空注释写回（见 DEV-19），即"打开即毁注释"。属于会损坏用户数据的问题。
- **修复建议**：把 `VoicebankLayout.cs:76` 改为 `loadComments: true`（`OtoFile.Load` 默认即 true，可去掉该实参）；`LoadComments` 里补"行数与条目数不符"的警告通道（`Warnings` 已有，可由 `MainWindow` 提示一次）。
- **验证方式**：单测：目录放 `oto.ini`+`oto-comment.txt`（2 行）→ `LoadAll` 后 `Entries[0].Comment` 非空；实机打开含注释声库看注释列。

##### P1-DEV-19　`saveCommentFile`　[P0]
- **原版语义**：`7316-7350`：先扫描是否存在任何 `paramU(i,7)` 非空；`if {$existComment || [file exists $fn]}` 才写（7333），每行一条注释、空注释写空行；由 `saveParamFile` 末尾调用（7307）。
- **C# 现状**：`OtoFile.SaveComments`（OtoFile.cs:269-291）语义一致（`hasComment` 判定 272、条件 273、逐行 279-282），由 `OtoFile.Save(path, writeComments:true)`（227-230）调用，而 `SaveCurrentSet` 传 `writeComments: true`（MainWindow.axaml.cs:1608）。
- **差异**：写出逻辑正确，但因为 DEV-18 读入恒为空，`Entries[i].Comment` 全是 `""`，只要 `-comment.txt` **已存在**（273 的第二个条件）就会写出一份全空行文件。
- **影响**：与 DEV-18 组合即 P0 数据丢失：打开→Ctrl+S 后注释文件被清空。
- **修复建议**：先修 DEV-18；另外建议在"本次会话从未加载注释"时拒绝覆盖已有注释文件（`OtoFile` 增加 `CommentsLoaded` 标志，`SaveComments` 在 !CommentsLoaded 且文件存在时跳过写并记 warning）。
- **验证方式**：单测：`Load(loadComments:false)`→`Save` 不得改写已有 `-comment.txt`；实机：打开含注释声库→保存→文件内容不变。

##### P1-DEV-20　`readParamFile`　[P1]
- **原版语义**：`6907-7133`，关键分支：
  ```
  6979:       ;# もしwavが存在しないエントリであれば登録しない
  6980:       if {[file exists "$v(saveDir)/$fname"] == 0} {
  6981:         lappend notExistWav $fid
  6982:         continue
  6983:       }
  ```
  ```
  7059:   ;# v(recList)にエントリが残った場合
  7060:   if {$addEntry && [llength $rlV] > 0} {
  ...
  7072:     foreach fid $rlV {     ;# 无 oto 行的 wav → 追加空参数行
  ```
  另外：`6953-6959` 缓存新鲜度、`7033 readCacheFile`、`7105 readCommentFile`、`7108-7116` 按**首行** E 符号设 `v(_setE)/v(setE)`、`7125 set v(paramChanged) 0`。
- **C# 现状**：`OpenOtoFile`（MainWindow.axaml.cs:1418-1466）→ `VoicebankLayout.LoadAll(dir)`（VoicebankLayout.cs:48）→ `OtoFile.Load(path, enc, loadComments:false)`（76，`skipMissingWav` 默认 false，OtoFile.cs:69）。`ShowSet` 末尾 `SetDirty(_dirty)`（1332）。
- **差异**：(1) 不跳过 wav 缺失的条目，也不弹 `readParamFile,errMsg`（对比 6980-6983、7053-7058）；(2) 不为"目录里有 wav 但 oto.ini 无行"补空行、不弹 `errMsg2`（对比 7060-7101）；(3) 无缓存；(4) 注释由 DEV-18 缺失；(5) E 记法推断用"全部同号"（`SyncENotationFromEntries` 1339-1355 + `RightBlankNotation.Detect`）而非"首行符号"；(6) 加载后 `SetDirty(_dirty)` 保留旧脏标记——若用户选过"Don't Save"，新加载的库仍带 `*`。
- **影响**：(1) wav 被删/改名的行会留在表里，保存时把幽灵行写回 oto.ini；(2) 新录音目录里的 wav 不会自动补行（同 DEV-01）；(6) 标题星号与实际状态不符，退出时多问一次。
- **修复建议**：`VoicebankLayout.LoadAll` 改传 `skipMissingWav: true`（与旧版一致，并把 `Warnings` 汇总提示）；`MainWindow` 在 `LoadVoicebank/OpenOtoFile` 成功后 `SetDirty(false)`；在 DEV-01 里实现"补空行"；E 记法改为读首行（`Entries[0].E`）。
- **验证方式**：Core 单测已存在 `Load_SkipMissingWav_DropsRowsLikeLegacyReadParamFile`（OtoFileTests.cs:173），需把 App 调用方也切过去；实机：删掉某 wav 后打开应提示并少一行；选"Don't Save"再开另一个库，标题不应带 `*`。

##### P1-DEV-21　`mergeParamFile`　[P1]
- **原版语义**：`6636-6831`：按行切 `"=,"`，恰好 7 段才处理（6686）；用 `fid`（去掉 `".$v(ext)"` 的文件名，6689）与 `alias` **精确字符串**比较覆盖（`6695: if {$paramU($r,0) == $fid && $paramU($r,6) == $alias}`），只覆盖 S/C/E/P/O（6705-6709，**不动注释**）；未命中的行收集到 `appendParam`（6726-6728），随后：
  ```
  6755:         ;# もしwavが存在しないエントリであれば登録しない
  6756:         if {[file exists "$v(saveDir)/$fname"] == 0} { ... continue }
  6762:         for {set ins 2} {$ins < $paramUsize} {incr ins} {
  6763:           if {$paramU([expr $ins -1],0) == $fid && $paramU($ins,0) != $fid } { break }
  ```
  即"插到同 fid 组的末尾/下一组开头"，并把后续行整体下移（6769-6790）。
- **C# 现状**：`MergeOto`（MainWindow.axaml.cs:3119-3185）：`OtoFile.Load(file, detection.Encoding)`（3140，默认 `loadComments:true`）；匹配用 `string.Equals(e.FileName, entry.FileName, OrdinalIgnoreCase) && string.Equals(e.Alias, entry.Alias, OrdinalIgnoreCase)`（3148-3150）；未命中直接 `Entries.Add(Clone(entry))`（3151-3156）；覆盖时**连 `Comment` 一起覆盖**（3163）。
- **差异**：(1) 未命中行**追加到表尾**而不是按 fid 分组插入；(2) 不检查 wav 是否存在（原版会丢弃并计入 `notExistWav`）；(3) 匹配忽略大小写、且比的是全名而非 fid；(4) 会把被合并文件的注释覆盖过来（原版不动注释，且原版根本不读注释）；(5) 多一次 `ConfirmDiscardEdits` 提示（原版该提示被注释掉，6639-6643）。
- **影响**：合并后行序与 UTAU/原版不一致（同 wav 的行被拆散到表尾，别名排序/同 wav 联动 Alt+F1 的假设被破坏）；被合并文件里若含"幽灵 wav 行"会一并写入当前 oto.ini；注释列被外来内容污染（叠加 DEV-18/19 会写坏注释文件）。
- **修复建议**：`MergeOto` 改为：按 `FileId`（`OtoEntry.FileId`）+ `Alias` 精确匹配；未命中行先 `File.Exists(Path.Combine(_currentSet.Directory, entry.FileName))` 过滤，再按"同 fid 组末尾"插入；覆盖时保留 `target.Comment`；`OtoFile.Load(file, enc, loadComments:false)`。
- **验证方式**：Core 单测（把合并算法抽到 Core，覆盖"插到 fid 组内/组尾""缺 wav 丢弃""注释不动"三种）；实机用 `sandbox-run\multi` 与另一份 oto 合并看行序。

#### E. 自证区

1. 结论：C# 打开声库的链路从不加载 `-comment.txt`，但保存时会覆写它 → 打开+保存即清空用户注释（P0）。
   - Tcl 原文：`proc-setParam.tcl:7105` `readCommentFile [format "%s-comment.txt" [file rootname $fn]]`
   - C# 原文：`VoicebankLayout.cs:76` `var oto = OtoFile.Load(path, encoding.Encoding, loadComments: false);`
   - 为什么这能证明：`VoicebankLayout.LoadAll` 是 `LoadVoicebank`(1279)、`OpenOtoFile`(1449)、`HandleOpenRequest`(1368) 的唯一加载入口；传 `false` 使 `OtoFile.Load` 跳过 `LoadComments`（OtoFile.cs:83-86），而 `OtoFile.Save`→`SaveComments`（OtoFile.cs:227-230、269-291）仍按 `Entries[i].Comment` 逐行写，条件里 `File.Exists(commentPath)` 会放行覆盖。

2. 结论：周期自动备份（默认 5 分钟）+ 异常退出恢复提示在 C# 完全缺失。
   - Tcl 原文：`proc-setParam.tcl:7201-7202` `if {$v(autoBackup) > 0} { after [expr $v(autoBackup) * 60000] doAutoBackup }`；`7189-7191` 有残留备份时 `tk_dialog ... $t(autoBackup,q) ...`；`globalVar.tcl:164` `set v(autoBackup) 5`
   - C# 原文：全 `src` 递归 `Select-String -Pattern 'AutoBackup' -SimpleMatch` → 0 命中；`OtoBackup.cs:9` `public static void BackupBeforeSave(string otoPath)`（仅保存前轮转）
   - 为什么这能证明：唯一相关代码是"保存前两代备份"，没有任何 `Timer`/`after` 等价物，也没有启动时的备份检测分支。

3. 结论：拖放打开声库的入口整条缺失。
   - Tcl 原文：`setParam.tcl:898` `dnd bindtarget . text/uri-list <Drop> {procDnd %D}`；`proc-setParam.tcl:875-878` `if [file isdirectory $obj] { set v(saveDir) $obj ... makeRecListFromDir; resetDisplay }`
   - C# 原文：`grep -r "DragDrop|AllowDrop" src` → 0 命中；`MainWindow.axaml` 无 `AllowDrop`；`AppCommandLine.cs:10-23` 只解析 `--wav/--voicebank`
   - 为什么这能证明：既没有注册拖放目标，也没有任何接收 `DragEventArgs` 的处理函数，用户拖放不可能触发 `LoadVoicebank`。

4. 结论：`mergeParamFile` 的"按 fid 分组插入 + 丢弃缺 wav 行 + 不动注释"三条规则在 `MergeOto` 里都没保留。
   - Tcl 原文：`proc-setParam.tcl:6756` `if {[file exists "$v(saveDir)/$fname"] == 0} { ... continue }`；`6762-6766` 求同 fid 组插入点；`6705-6709` 只写 `paramU($r,1/4/5/3/2)`（S/C/E/P/O，无 `,7` 注释）
   - C# 原文：`MainWindow.axaml.cs:3151-3156` `if (target is null) { _currentSet.File.Entries.Add(Clone(entry)); added++; continue; }`；`3163` `target.Comment = entry.Comment;`
   - 为什么这能证明：`Add` 无位置参数即追加表尾，且分支内没有 `File.Exists` 检查；覆盖块显式多写了一行 `Comment`，与 Tcl 的五个字段一一对比即知。

5. 结论：`readParamFile` 的"补空行 + 跳过缺 wav + 加载后清脏"在 C# 未实现。
   - Tcl 原文：`proc-setParam.tcl:6980` `if {[file exists "$v(saveDir)/$fname"] == 0} { lappend notExistWav $fid; continue }`；`7060-7072` `if {$addEntry && [llength $rlV] > 0} { ... foreach fid $rlV { set paramU($paramUsize,0) $fid ... }`；`7125` `set v(paramChanged) 0`
   - C# 原文：`VoicebankLayout.cs:76`（`OtoFile.Load` 未传 `skipMissingWav`，默认 false，见 `OtoFile.cs:69`）；`MainWindow.axaml.cs:1461-1465`（`ShowSet` 后只设状态栏，无补行）；`1332` `SetDirty(_dirty);`
   - 为什么这能证明：`skipMissingWav` 的默认值与旧版相反，`OpenOtoFile` 里没有任何"遍历目录 wav 与 oto 行做差集"的代码，`ShowSet` 保留调用前 `_dirty`（`ConfirmDiscardEdits` 的 Discard 分支 3903-3917 不重置它），所以三者都能逐条对上。

---

## 2.2 proc：表格编辑 / 选区 / 撤销 / 排序 / 批量改值 / 别名（45）

### 表格编辑 / 选区 / 撤销 / 排序 / 批量改值 / 别名转换（P2）审计

> 审计员：aud-p2b　时间：2026-12-07
> 覆盖：45 个 proc（scope-P2.txt 全量）

#### 结论统计
- ok: 14　偏差: 20　缺失: 4　不适用: 7　未验证: 0

#### A. 明细表

| # | proc / 全局量 / bind | Tcl 行 | 职责（一句话） | C# 对应（文件:方法） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `sortByVowel` | 1017-1077 | 按“别名后半段+前段+序号”做选择排序 | `MainWindow.SortEntries(byKana:true)`（MainWindow.axaml.cs:3305）/ `KanaSortKey`（:3342） | 偏差 |
| 2 | `sortByFID` | 1078-1143 | 按 fid 排序，同 fid 按 S 升序 | `MainWindow.SortEntries(byKana:false)`（MainWindow.axaml.cs:3320） | 偏差 |
| 3 | `swapRow` | 1144-1180 | 交换两行的全部列与 paramS | 内联为 List 元素重排（MainWindow.axaml.cs:3321-3322） | ok |
| 4 | `changeE` | 1181-1277 | 切换右空白正负记法（0=换算保位置/1=只反号/2=不改） | `MainWindow.ChangeENotation`（MainWindow.axaml.cs:501）+ `ChangeEDialog`（ChangeEDialog.cs:92-116） | 偏差 |
| 5 | `aliasComplement` | 1278-1361 | 用单音行批量生成“母音+空格+fid”别名 | `MainWindow.AliasComplement`（MainWindow.axaml.cs:3451） | 偏差 |
| 6 | `woComplement` | 1362-1375 | お→を / じ→ぢ / ず→づ 三次补全 | `MainWindow.WoComplement`（MainWindow.axaml.cs:3543） | ok |
| 7 | `_woComplement` | 1380-1422 | 单个 src→dst 的补全主体 | `MainWindow.ComplementOne`（MainWindow.axaml.cs:3572） | ok |
| 8 | `addUnderScore` | 1423-1495 | 给 wav（可含其它文件）与 fid 前加 `_` | `MainWindow.AddUnderScore`（MainWindow.axaml.cs:3632） | 偏差 |
| 9 | `convertMonoAll` | 1496-1537 | 目录内所有 wav 转单声道 | `MainWindow.ConvertMonoAll`（MainWindow.axaml.cs:3382）+ `ProcessWavFiles`（:3400） | 偏差 |
| 10 | `removeDCall` | 1538-1582 | 目录内所有 wav 去 DC | `MainWindow.RemoveDcAll`（MainWindow.axaml.cs:3360）+ `AudioTools.RemoveDc`（AudioTools.cs:12） | ok |
| 11 | `getCurSelection` | 1699-1713 | 取当前选区；选空则重选 active 并 see | `TkTable.SelectionRect`/`GetSelectedCells`（TkTable.cs:370/387）+ `EnsureRowVisible`（:241） | ok |
| 12 | `changeCell` | 1714-1786 | 批量改值对话框（ccMode/restrictMode） | `MainWindow.OpenChangeCell`（MainWindow.axaml.cs:1770）+ `ChangeCellWindow`（ChangeCellWindow.axaml.cs:33-76） | 偏差 |
| 13 | `doChangeCell` | 1791-1847 | 对选区逐格 set/±/取整并重算 paramS | `MainWindow.OpenChangeCell`（MainWindow.axaml.cs:1796-1849）+ `TkTable.ApplyCellText`（TkTable.cs:588） | 偏差 |
| 14 | `changeAlias` | 1848-1938 | 别名批量转换窗口 | `MainWindow.OpenChangeAlias`（MainWindow.axaml.cs:1852）+ `ChangeAliasWindow`（ChangeAliasWindow.axaml.cs:40-74） | 偏差 |
| 15 | `parseOtomei` | 1939-1975 | 把“a あ2_A3”拆成音名+后缀 | `AliasTools.ParseOtomei`（AliasTools.cs:22） | ok |
| 16 | `doTransAlias` | 1980-2131 | %m/%s/%f/%a/%r 规则批量改别名，%r 超限删行 | `MainWindow.OpenChangeAlias`（MainWindow.axaml.cs:1865-1944）+ `AliasTools.ApplyRule`/`TryResolveSerial`（AliasTools.cs:89/134） | 偏差 |
| 17 | `changeParam` | 9096-9208 | 单元格提交（数值校验/空栏/`-`/S 联动/光标） | `TkTable.CommitEdit`/`TryApply`/`ApplyParsedValue`（TkTable.cs:567/654/604）+ `MainWindow.OnTableCellCommitted`（:1254） | 偏差 |
| 18 | `setLabAlias` | 9297-9311 | 波形区显示当前行别名 `(alias)` | `MainWindow.UpdateRecInfo`→`AliasLabel`（MainWindow.axaml.cs:1004-1031） | ok |
| 19 | `duplicateEntp` | 9312-9371 | 复制当前行到下一行 | `MainWindow.DuplicateCurrentRow`（MainWindow.axaml.cs:930） | 偏差 |
| 20 | `deleteEntp` | 9378-9473 | 删除行（仅限同 wav 有重复行时） | `MainWindow.DeleteCurrentRow`（MainWindow.axaml.cs:954） | 偏差 |
| 21 | `copyCell` | 9479-9509 | 按矩形选区拼 `,`/空格分隔文本入剪贴板 | `MainWindow.CopyCellText`（MainWindow.axaml.cs:885）+ `TkTable.GetSelectionText`（TkTable.cs:402） | 偏差 |
| 22 | `pasteCell` | 9516-9613 | 把剪贴板平铺进当前选区（模运算），1x1 复制铺满选区 | `MainWindow.PasteCellText`（MainWindow.axaml.cs:906）+ `TkTable.PasteSelection`（TkTable.cs:421） | 偏差 |
| 23 | `leftInCell` | 9618-9626 | 单元格内左移，到行首跳到左列 | 无实现（`TkTable.OnEditorKeyDown` TkTable.cs:535-565 只处理 Esc/Enter/Tab） | 缺失 |
| 24 | `rightInCell` | 9631-9639 | 单元格内右移，到行尾跳到右列 | 无实现（同上） | 缺失 |
| 25 | `setCellSelection` | 9644-9655 | 设单元格选择与 v(listSeq)/v(listC)，更新别名标签 | `TkTable.SelectedRow`/`SelectedColumn`（TkTable.cs:146/166） | ok |
| 26 | `jumpList` | 9277-9291 | 鼠标点击定位到行列并跳转 | `TkTable.OnSurfacePressed`（TkTable.cs:300）+ `OnSurfaceKey`（:453） | ok |
| 27 | `makeListC` | 9975-9984 | 返回列索引表 0..n + R | 无对应（列数固定 `TkTable.ColumnCount=8`，撤销改存对象快照 TkTable.cs:24） | 不适用 |
| 28 | `clearUndo` | 10016-10037 | 清空撤销栈（可确认），并更新菜单 | 无用户可调用入口；仅 `ShowSet`/载入时 `_undo.Clear()`（MainWindow.axaml.cs:1301-1302、2084、2278） | 缺失 |
| 29 | `cancelUndo` | 10042-10054 | 取消刚才压入的一步撤销 | 内联 `_undo.RemoveAt(_undo.Count-1)`（MainWindow.axaml.cs:3529、3558） | ok |
| 30 | `__myArrayGet` | 10057-10071 | 序列化单个数组元素（含 `{}`/`_UNSET_`） | 无对应（对象快照） | 不适用 |
| 31 | `_myArraySet` | 10074-10086 | 反序列化并还原 unset 语义 | 无对应（对象快照） | 不适用 |
| 32 | `_myArrayGet` | 10089-10101 | 按行区间+列名表序列化 | 无对应（对象快照） | 不适用 |
| 33 | `_myArrayGet2` | 10104-10114 | 按行区间+单列序列化 | 无对应（对象快照） | 不适用 |
| 34 | `pushUndo` | 10121-10213 | 按 whl/all/row/col/rct/cel 保存撤销帧（前后成对） | `MainWindow.PushUndo`/`PushUndoSnapshot`/`Snapshot`（MainWindow.axaml.cs:1485/1495/1508） | 偏差 |
| 35 | `checkUndoLimit` | 10219-10236 | 按字符长度上限淘汰最旧撤销帧 | `PushUndoSnapshot` 计数上限 100（MainWindow.axaml.cs:1498-1501） | 偏差 |
| 36 | `undo` | 10241-10254 | 回退一个操作（跳 2 帧） | `MainWindow.Undo`（MainWindow.axaml.cs:1527） | 偏差 |
| 37 | `redo` | 10259-10272 | 重做一个操作 | `MainWindow.Redo`（MainWindow.axaml.cs:1549） | 偏差 |
| 38 | `changeState` | 10277-10366 | 按帧类型还原 paramU/paramS/v/行列并刷菜单 | `MainWindow.Restore`（MainWindow.axaml.cs:1571） | 偏差 |
| 39 | `getRctOpt` | 10372-10377 | 由选区首末格生成 rct 撤销范围 | 无对应（`Snapshot()` 全量，MainWindow.axaml.cs:1508） | 不适用 |
| 40 | `changeParamChangedInUndo` | 10383-10404 | 保存 oto.ini 后修正撤销帧的 paramChanged | 无实现（`SaveCurrentSet` 只 `SetDirty(false)`，MainWindow.axaml.cs:1597-1611） | 缺失 |
| 41 | `changeStateAutoAdjustRen` | 3254-3263 | 勾选后启用 vLow/sRange 输入框 | `GenParamWindow.OnAutoAdjustRenClick`（GenParamWindow.axaml.cs:300） | ok |
| 42 | `changeStateAutoAdjustRen2` | 3268-3277 | 勾选后启用 opt/pattern 输入框 | `GenParamWindow.SyncAutoAdjustRen2State`（GenParamWindow.axaml.cs:397，调用点 :193） | ok |
| 43 | `selectAliasRecList` | 3282-3298 | 选“重复别名优先顺序列表”文件 | `GenParamWindow.OnSelectAliasRecList`（GenParamWindow.axaml.cs:314） | ok |
| 44 | `isExistInRecList` | 3556-3562 | 判断 wav 名是否在当前收录音列表内 | 内联 `GenParamGenerator.Generate`（GenParamGenerator.cs:65-82）+ `OpenGenParam` 解析（MainWindow.axaml.cs:2874-2893） | ok |
| 45 | `isExist` | 5045-5053 | 窗口已存在则 raise+focus 并返回 1（防二重启动） | 各窗口均为模态 `ShowDialog`（MainWindow.axaml.cs:1780、1860、1770…） | 不适用 |

#### D. 偏差详情（只写 偏差/缺失/未验证 的条目）

##### P2-DEV-01　`sortByVowel`　[P2]
- **原版语义**：`proc-setParam.tcl:1027-1049` 关键字 `now+pre+seq`（`now`=别名空格后段、`pre`=前段、`seq`=末尾序号），`param-setParam.tcl:1053-1066` 用选择排序 + `swapRow`；别名空时退回 `paramU($r,0)`；仅排序后 `resetDisplay`。
- **C# 现状**：`MainWindow.SortEntries`（MainWindow.axaml.cs:3315-3320）用 `OrderBy(KanaSortKey, StringComparer.Ordinal).ThenBy(FileName, OrdinalIgnoreCase)`；`KanaSortKey`（:3342-3358）键构造正确。
- **差异**：① `ThenBy(FileName)` 是 Tcl 没有的次级键；② LINQ `OrderBy` 稳定，Tcl 选择排序不稳定，`key` 相等时（同音名多行）行序不同；③ Tcl 前 20% 进度条与 `pushUndo agn` 无对应。
- **影响**：同音名重音（如多行 `a あ`）排序后顺序与旧版不同；用户可能以为别名/参数错位。
- **修复建议**：`SortEntries` 去掉 `ThenBy`，改用与 Tcl 等价的不稳定选择排序（或明确以原行号为二次键并记录该差异）。
- **验证方式**：可单测（构造 3 行同 key 的 List，比较新旧顺序）。

##### P2-DEV-02　`sortByFID`　[P2]
- **原版语义**：`proc-setParam.tcl:1088-1095` 键=`paramU($r,0)`；`:1103-1122` `string compare`（序数比较）相同 fid 时比较 `paramS($r,S)` 小者优先。
- **C# 现状**：`MainWindow.axaml.cs:3320` `OrderBy(e => e.FileName, StringComparer.OrdinalIgnoreCase)`。
- **差异**：① `OrdinalIgnoreCase` ≠ Tcl `string compare`（区分大小写、按码位）；② 完全没有“同 fid 按 S 升序”的次级键；③ 键用带 `.wav` 的 FileName 而非 FileId（绝大多数情况序相同）。
- **影响**：同一 wav 的多行（连音/重音）排序次序与旧版不同，跨大小写文件名顺序不同。
- **修复建议**：`SortEntries(byKana:false)` 改 `OrderBy(e=>e.FileId, StringComparer.Ordinal)` 并补 `.ThenBy(e=>e.S.Value)`，且用稳定排序保持同值相对次序（或按原行号）。
- **验证方式**：可单测。

##### P2-DEV-03　`changeE`　[P2]
- **原版语义**：`proc-setParam.tcl:1214-1219` 三按钮 act 0=换算保位置/1=只反号/2=取消；`:1243-1263` act==0 时仅“正向→换算”分支读 wav（`sWork read` 失败则 newE=0），负向分支只用 S/E 计算，**不读 wav**；`:1201-1205` 负记法时 E=0 属“应转换”的值。
- **C# 现状**：`MainWindow.ChangeENotation`（MainWindow.axaml.cs:536-561）：choice==1 反号；否则一律 `WavLengthFor`，`length is null` 就 `skipped++` 跳过（:542-547）；targets 判定为 `positive ? E<0 : E>0`（:511-513），E=0 不入选。
- **差异**：① 负向换算（→负记法）本不需要 wav，C# 仍因读不到 wav 跳过整行；② Tcl 读 wav 失败时把 E 置 0，C# 是“跳过不改”；③ Tcl 把 E=0 当作需转换（负记法下 0 不等于“到 S 结束”），C# 排除 E=0；④ 缺少 `setEPWTitle`/`Redraw` 之外的 `pushUndo agn` 成对语义（见 DEV-19）。
- **影响**：wav 缺失/损坏的 bank 上切负记法时，本应改写的右空白全部原地不动；E=0 的行不会被改成负值，UTAU 里发音结束点不同。
- **修复建议**：`ChangeENotation` 内把 choice==0 的负向分支改为只依赖 `entry.S/entry.E`；wav 读不到时按 0 写入并计入 skipped 提示；targets 判定改为 `E.Raw` 非空且（positive ? E.Value<0 || E.Value==0 : E.Value>=0）。
- **验证方式**：需实机（缺 wav 的 bank 上切记法）+ 可单测（换算函数）。

##### P2-DEV-04　`aliasComplement`　[P2]
- **原版语义**：`proc-setParam.tcl:1283-1286` 三按钮：Yes=另选 oto.ini、No=不并用、Cancel=中止；`:1305-1311` 只接受 `llength==7` 且别名非空的行；`:1350` 结束提示后按 addNum 决定 `cancelUndo`。
- **C# 现状**：`MainWindow.AliasComplement`（MainWindow.axaml.cs:3467-3497）只有 Yes/No（`TkMessageBox.ShowAsync`），无 Cancel；外部文件用 `OtoFile.Load` 取全部别名（:3482-3489）。
- **差异**：① 无法在“是否并用另一个 oto.ini”这一步取消；② 外部文件解析宽容度不同（旧版丢弃字段数≠7 的行）。
- **影响**：误点该命令只能选一个文件或走完流程；异常 oto.ini 可能引入额外别名导致少生成行。
- **修复建议**：改用三按钮提示（或确认框 + Cancel 语义）；外部读取仍走 `OtoFile.Load` 但只取 `Alias` 非空项并提示解析失败行数。
- **验证方式**：可单测（别名集合构造）+ 实机点击。

##### P2-DEV-05　`addUnderScore`　[P1]
- **原版语义**：`proc-setParam.tcl:1451-1460` 逐个 `file rename`；`:1462-1473` 同步 `v(recList)` 与**所有**行 `paramU($i,0)`（无论 rename 成败）；`:1483` 有改名成功时 **`clearUndo`**（撤销栈整体清空）；`:1490` `resetDisplay`。
- **C# 现状**：`MainWindow.AddUnderScore`（MainWindow.axaml.cs:3664-3708）：先 `Snapshot()`，改名成功才 `entry.FileName = newName`（3700-3706），然后 `PushUndoSnapshot(snapshot)`（3708）——**保留可撤销**。
- **差异**：① 旧版清空撤销栈，C# 压入“改名前的 FileName 快照”；② 旧版把失败/已存在情况的 fid 也加 `_`（原版缺陷），C# 只改成功项；③ 旧版 glob `%s.*`+`%s_wav.*`，C# 用 `Directory.GetFiles(root+".*")` 等价但会额外包含目录中同名 `.tmp` 等（取决于残留文件）。
- **影响**：**改名后按 Ctrl+Z 会把 oto 表里的文件名恢复成旧名，但磁盘文件已是 `_xxx`，保存后生成指向不存在文件的 oto.ini（数据损坏）**。
- **修复建议**：`AddUnderScore` 成功后调用 `_undo.Clear()`/`_redo.Clear()`（等价 `clearUndo`），或让快照同时记录 rename 映射并禁止撤销文件级改名。
- **验证方式**：需实机（改名前压一步撤销 → 执行 → Ctrl+Z → 保存 → 检查 oto.ini 与目录）。

##### P2-DEV-06　`convertMonoAll`　[P2]
- **原版语义**：`proc-setParam.tcl:1511-1518` 只对 `sWork cget -channels > 1` 的文件执行 `convert`+`write`；读失败静默忽略；错误不汇总。
- **C# 现状**：`MainWindow.ConvertMonoAll`（MainWindow.axaml.cs:3397）→ `ProcessWavFiles`（:3401-3448）对所有 `*.wav` 调用 `ConvertToMono` 并无条件 `WavWriter.Write`（`AudioTools.ConvertToMono` 单声道时返回原对象，AudioTools.cs:39-42）。
- **差异**：① 单声道文件也被重写（mtime 变化、重新量化，Float/Lin8 等按同编码重写但字节可能不同）；② 读失败/写失败会汇总弹窗（旧版静默）；③ 写临时文件再 `File.Move`（旧版直接覆盖，更安全）。
- **影响**：本无需求的单声道 wav 被无谓改写，若原始文件带未知 chunk/RF64 会丢信息；与原版“无变化”不符。
- **修复建议**：`ProcessWavFiles` 增加 `bool writeAlways` 参数，`ConvertMonoAll` 传 false：`ReferenceEquals(result, wav)` 时跳过写入。
- **验证方式**：可单测（对单声道 wav 断言未写盘，比较 mtime/字节）。

##### P2-DEV-07　`changeCell`　[P2]
- **原版语义**：`proc-setParam.tcl:1725-1728` ccMode 单选值 1/-1/0/2；`:1751-1754` restrictMode 1..4；`chCell(ccVal)`/`chCell(rVal)` 是**跨次调用保留的全局值**（初始 0），不预填当前单元格。
- **C# 现状**：`MainWindow.OpenChangeCell`（MainWindow.axaml.cs:1778-1779）每次 `new ChangeCellWindow(1, 当前单元格文本, 1, "0")`；`ChangeCellWindow` 各模式/数值属性见 ChangeCellWindow.axaml.cs:55-76。
- **差异**：① Value 框预填“当前选中格的值”，旧版保留上次输入；② 进入时固定 ccMode=1、restrictMode=1、rVal=0，旧版沿用上次选择；③ 无持久化（旧版至少在同一会话内保留）。
- **影响**：连续对不同行做“加同一值”时，每次都要重新输入数值（因为被当前值覆盖），且上次的模式选择丢失。
- **修复建议**：主窗口用字段缓存 ccMode/ccVal/restrictMode/rVal（会话内持久），`new ChangeCellWindow(_ccMode, _ccVal, ...)`，关闭后写回。
- **验证方式**：需实机（连续两次 Change Cell 观察预填值）。

##### P2-DEV-08　`doChangeCell`　[P1]
- **原版语义**：`proc-setParam.tcl:1794-1796` `val=="-"`→0、`rVal=="-"`→0、`val==""` 且 mode∉{0,2} 时直接 return；`:1814` 仅当 `c>=6 && mode!=0` 才跳过（**mode=0 可写别名/注释列，列 0 也可写**）；`:1822-1824` 限制比较用 Tcl 字符串比较 `!=`/`<`/`>`；`:1837` 改完调用 `paramU2paramS $r`（**不**按 v(setS) 保绝对位置）。
- **C# 现状**：`MainWindow.OpenChangeCell`（MainWindow.axaml.cs:1796-1840）：解析失败→0 继续；列过滤 `column < 1 || column > 5` continue（:1805）；限制比较为 double（:1817-1822）；写值走 `ParamTable.ApplyCellText`→`ApplyParsedValue`（TkTable.cs:604-645），列 1 时按 `KeepOtherParamsAbsolute` 保 O/P/C/E 绝对位置（:618-628）。
- **差异**：① **改 S 列时 C# 保持其它参数绝对位置（会改 O/P/C/E 数值），旧版只改 S 的数值、位置随动**；② 空 Value 在 mode=±1 时旧版中止、C# 当 0 处理（仍会重写文本）；③ 列 0/6/7 旧版 mode=0 可写，C# 一律跳过；④ 限制值比较数值化，旧版是字符串比较（`"1.0"` vs `"1"`、空串等边界不同）。
- **影响**：批量改左空白（最常用）时，旧版把整行往右/左平移，C# 会改 O/P/C/E 的数值来锁位置——连音长度/重叠被改写；正好是用户最容易出错的数据改动。
- **修复建议**：`OpenChangeCell` 改列 1 时临时置 `ParamTable.KeepOtherParamsAbsolute=false`（包装 try/finally 恢复），或给 `ApplyCellText` 增加 `preserveAbsolute` 参数；空 Value + mode±1 时提前返回；mode==0 放开列 6/7（文本）。
- **验证方式**：可单测（ApplyCellText 列 1 后断言 O/P/C 数值不变）+ 实机对比。

##### P2-DEV-09　`changeAlias`　[P2]
- **原版语义**：`proc-setParam.tcl:1860-1883` 四个输入框（transRule/delPreNum/delPostNum/aliasMax）为持久全局 `chAlias(...)`；`:1887-1894` Run All→`doTransAlias ... col`、Run Selected→`... sel`；`:1880` aliasMax 只做 `isDouble` 校验。
- **C# 现状**：`MainWindow.OpenChangeAlias`（MainWindow.axaml.cs:1859）每次 `new ChangeAliasWindow("", "0", "0", "0")`；`Scope` 见 ChangeAliasWindow.axaml.cs:9/96-108。
- **差异**：输入内容不跨次保留（每次重置为 ""/0/0/0）。
- **影响**：反复执行同一规则要重输；与旧版操作手感不同。
- **修复建议**：主窗口缓存 `chAlias` 四值并在关闭后写回。
- **验证方式**：需实机。

##### P2-DEV-10　`doTransAlias`　[P1]
- **原版语义**：`proc-setParam.tcl:1983` `if {$transRule == ""} return`；`:2001-2012` 有 `%r` 且 aliasMax>0 时整表撤销，否则按列/矩形；`:2015-2032` `%m/%s`：有别名→`parseOtomei(alias,"A")`，无别名→`parseOtomei(paramU(r,0),"F")`；`:2046-2060` `%a` 先删前后 N 字符；`:2074-2122` `%r`：以“别名（无则 fid）”为键计数，第 1 个删 `%r`、第 2 个起写序号，超 aliasMax 的行 `deleteEntp`（**该 proc 只允许删重复行**），删不掉的再清 `%r`。
- **C# 现状**：`MainWindow.OpenChangeAlias`（MainWindow.axaml.cs:1865-1930）：`rule=="" || rule=="%a"` 直接 return（:1866）；`AliasTools.ApplyRule`（AliasTools.cs:89-128）实现 %m/%s/%f/%a；`%r` 走 `TryResolveSerial`（:134-160），false 时无条件 `Entries.Remove(entry)`（:1921-1924），之后统一 `Replace("%r","")`（:1926-1929）。
- **差异**：① **规则恰为 `%a`（只想删前后缀）时旧版会执行，C# 直接返回** —— 删除前后缀功能不可用；② 超 aliasMax 的行 C# 无条件删除，旧版受 `deleteEntp`“仅重复行可删”限制（必要时保留行并清 `%r`）；③ Tcl 只在第一行别名含 `%r` 时进入序号处理，C# 用 `Any()`；④ 撤销粒度（整表 vs 列/矩形）。
- **影响**：想用 `%a` + 前后删除做“别名裁剪”时完全无效；aliasMax 超限时会**多删行**（旧版会保留该 wav 的唯一行）。
- **修复建议**：① 允许 `rule=="%a"`；② 删除前加“同 FileId 计数>1”判定，否则只清 `%r` 保留行（与 `deleteEntp` 语义一致）。
- **验证方式**：可单测（`ApplyRule("%a",...)` + 超限分支）。

##### P2-DEV-11　`changeParam`　[P2]
- **原版语义**：`proc-setParam.tcl:9100-9114` 记录并恢复 `icursor`；`:9129-9136` 非数值或含空格则回滚；`:9163-9166` |值|>1000000 回滚；`:9170-9172` 去掉前导 0；`:9174-9176` cut3；`c>=6` 时只写文本并 `setLabAlias`；`:9182-9201` 改 S 时按 `v(setS)` 或保位置或保数值，并重算 2..5 列。
- **C# 现状**：`TkTable.TryApply`（TkTable.cs:654-688）判空/`-`/double/|v|>1e6/cut3；`ApplyParsedValue`（:604-645）列 1 按 `KeepOtherParamsAbsolute` 处理，列 6/7 写文本；`MainWindow.OnTableCellCommitted`（MainWindow.axaml.cs:1254-1266）刷波形/状态。
- **差异**：① 编辑后不恢复光标（`BeginEdit` 时 select-all/末端，提交后无 `icursor` 语义）；② `" 5"`/`"5 "` 被 `double.TryParse` 接受，旧版见空格即回滚；③ 前导 0 由 `OtoValue.FromValue` 规范化（结果相近）；④ 旧版非法输入会回写旧值到 paramU（表格立即回显），C# 非法时 `ApplyCellText` 返回 false，编辑器已关闭但单元格保持原值——用户输入被静默丢弃且无提示；⑤ 改 S 的“保数值”分支在 C# 不做事（等价）但列 6 编辑不会更新别名标签之外的 `setLabAlias` 语义（依赖 `UpdateRecInfo`，实际一致）。
- **影响**：输错数字无任何反馈（旧版是回显旧值）；带空格的粘贴值会被接受（旧版拒绝）。
- **修复建议**：`TryApply` 先 `text.Contains(' ')` 拒绝；`ApplyParsedValue` 返回是否真正写入，提交失败时在状态栏提示；编辑器关闭后按原光标位置恢复 `CaretIndex`。
- **验证方式**：可单测（TryApply 空格/超限）+ 实机。

##### P2-DEV-12　`duplicateEntp`　[P2]
- **原版语义**：`proc-setParam.tcl:9315-9332` 未指定行时取选区最后一格；**选区跨多行则弹错并返回**；`:9339-9358` 从表尾向下搬移并复制整行（含 paramS）；`:9366-9367` 更新 `paramU(size_1)`/`v(msg)`。
- **C# 现状**：`MainWindow.DuplicateCurrentRow`（MainWindow.axaml.cs:930-952）取 `_currentEntry`，无多行选区检查，`Entries.Insert(index+1, Clone(...))`。
- **差异**：① 多行选区时旧版拒绝、C# 静默复制当前行；② 旧版复制“选区最后一行”，C# 复制 `SelectedRow`（多选时 anchor 与 selected 可能不同，见 `TkTable.SelectionRect` TkTable.cs:370-384）。
- **影响**：用户拉选多行后按“Duplicate”期望报错，实际插入一行重复数据。
- **修复建议**：`DuplicateCurrentRow` 先取 `GetSelectedCells()`，若跨行则提示并返回；克隆行取选区末行。
- **验证方式**：可单测/实机。

##### P2-DEV-13　`deleteEntp`　[P1]
- **原版语义**：`proc-setParam.tcl:9401-9421` **只有当同一 wav（paramU(R) 相同）存在其它行时才允许删除**，否则 `return`（不删）；`:9384-9394` 多格选区弹错返回；`:9454-9462` 删除后修正 `v(listSeq)`，越界时 `prevList`；`:9465-9469` `setLabAlias`/`RedrawParam`。
- **C# 现状**：`MainWindow.DeleteCurrentRow`（MainWindow.axaml.cs:954-976）仅判 `Entries.Count <= 1`，`RemoveAt(index)` 后夹取新行号。
- **差异**：① 没有“仅重复行可删”的判定；② 无多格选区拦截；③ 删除后不重算当前 wav/别名标签（依赖 `LoadEntry`）。
- **影响**：**旧版语义下“删除行”只能删复制出来的重复行；C# 允许删掉某 wav 的唯一 oto 条目，保存后该 wav 在 oto.ini 中消失（数据丢失）**。
- **修复建议**：删除前统计同 `FileName`（区分大小写按旧版 fid）行数，`<=1` 时提示“该行是唯一记录，不能删除”并返回；跨行选区先提示。
- **验证方式**：可单测（同 FileName 计数）+ 实机。

##### P2-DEV-14　`copyCell`　[P1]
- **原版语义**：`proc-setParam.tcl:9486-9507` 以选区首末格求 `cL/cR`，逐格拼 `separator` 与值，**每行末尾（`c>=cR`）都追加 `\n`，包括最后一行**；值取 `paramU($pos)`，包含列 0（fid）。空/未设置单元输出空串。
- **C# 现状**：`TkTable.GetSelectionText`（TkTable.cs:402-418）逐行 `string.Join(delimiter, fields)` 再用 `'\n'` 连接，**无尾随换行**；列范围 `Math.Max(c1,1)`（:409）——列 0 永不复制；`_rowSelect` 时选区固定从列 1 开始（:374-377）。
- **差异**：① 缺最后的 `\n`；② 不含 Voice 列（旧版整行复制含文件名）；③ 行选择（点 Voice 列）时列范围不同。
- **影响**：与 `pasteCell` 组合时，粘贴从外部（含尾随换行，如旧版复制/Excel）来的文本会多出一行并被写入空值（见 DEV-15）；跨版本复制整行会少一列，粘贴时整体左移一列。
- **修复建议**：`GetSelectionText` 改为含列 0（当锚点在列 0 或整行选择时），并在末尾补 `\n`（与 Tcl 一致），由 `PasteSelection` 负责 trim。
- **验证方式**：可单测（选区 2x2 的文本断言）。

##### P2-DEV-15　`pasteCell`　[P1]
- **原版语义**：`proc-setParam.tcl:9519-9544` 读剪贴板并 `regsub "\n$"` 去掉尾随换行后按分隔符切成二维表，求 `cH/cW`；`:9546-9566` 求选区 `pr/pc/pH/pW`，**当复制块尺寸≠选区尺寸（且非 1x1）时先询问**；`:9580-9606` **只在选区内**逐格用 `(r-pr)%cH`、`(c-pc)%cW` 取源值（1x1 复制会铺满整个选区），并强制 `v(setS)=0` 后调 `changeParam ... skip`；`:9608` 结束后把最后粘贴的格设为 active。
- **C# 现状**：`TkTable.PasteSelection`（TkTable.cs:421-451）从选区左上角 `r1/c1` 起按行偏移扩展写入，**可写出选区之外**（行到 `_entries.Count`、列到 `ColumnCount-1`），不取模、不铺满、不询问；`MainWindow.PasteCellText`（MainWindow.axaml.cs:913-921）直接 `Split('\n')`（尾随换行 → 多一空行），`PushUndo()` 后写入，不移动选区；S 列写入走 `ApplyParsedValue` 的 `KeepOtherParamsAbsolute`（TkTable.cs:618）。
- **差异**：① 越界写入（覆盖未选中的行/列）；② 1x1 源不铺满选区，只写 1 格；③ 无尺寸不符确认；④ 尾随换行导致多写一行（列 1 被清空）；⑤ S 列粘贴按全局 setS 决定“保位置/保数值”，旧版固定 `v(setS)=0`（保数值、位置随动）；⑥ 不激活最后粘贴格。
- **影响**：**粘贴会改到用户没选中的数据；从旧版/Excel 复制的文本会多清掉一格；对 S 列粘贴时 O/P/C/E 被改写（与旧版相反）**。
- **修复建议**：`PasteSelection` 改为“只在 `SelectionRect` 内、按 `%cH/%cW` 取模平铺”，1x1 时铺满选区；`PasteCellText` 先 `TrimEnd('\r','\n')`；尺寸不符时弹确认；列 1 写入时临时 `KeepOtherParamsAbsolute=false`；结束后 `SelectedRow/Column` 定位到选区末格。
- **验证方式**：可单测（2x2 选区粘贴 1x1、3x3 文本、尾随换行）+ 实机。

##### P2-DEV-16　`pushUndo`　[P2]
- **原版语义**：`proc-setParam.tcl:10121-10213`：`whl/all/row/col/rct/cel` 六种粒度；前后**成对**入栈（操作前 push，操作后 `pushUndo agn`）；同时保存 `v(listSeq)/v(listC)/v(paramChanged)`，`whl` 还存整个 `v`；`u(i,undoSize)` 按字符长度计量；菜单标签带 comment。
- **C# 现状**：`MainWindow.PushUndo`（MainWindow.axaml.cs:1485-1493）→`PushUndoSnapshot(Snapshot())`（:1495-1506）：每个操作仅 1 帧、整表深拷贝 `List<OtoEntry>`（`Snapshot` :1508-1510）；无 comment；`SetDirty(true)`。
- **差异**：① 粒度：整表 vs 字段级（内存与性能差异，语义上“一步=一帧”等价）；② 不保存 `v`（SetS/SetE/BlankBroom 等标志）、不保存 paramS 缓存（C# 无该缓存）；③ 不保存行/列选择（`Restore` 保留当前行号）；④ 无 comment 显示；⑤ `EditStarted` 在**开始编辑时**就压栈（MainWindow.axaml.cs:145），按 Esc 取消也会留下一个空帧；F1–F5 每次 keydown 都压一帧（`SetParamAtPointer` :1175），长按/自动重复会产生多步撤销（旧版 `pressedKey` 守卫 + KeyReleaseF 只压一次，proc-setParam.tcl:10435-10448/10454-10459）。
- **影响**：撤销菜单无操作描述；取消编辑/按键自动重复会多出“看不出变化”的撤销步，按一次 Ctrl+Z 好像没反应。
- **修复建议**：`EditStarted` 改为在真正写入时才压栈（或提交时比较快照并丢弃空帧）；F 键路径按“按下/松开”合并（沿用 `_pressedKey` 思路）；菜单标签记录动作名。
- **验证方式**：可单测（空编辑后撤销栈长度）+ 实机。

##### P2-DEV-17　`checkUndoLimit`　[P2]
- **原版语义**：`proc-setParam.tcl:10223-10234` 以 `v(undoLimit)`（字符长度上限，-1=无限制）比较 `u(undoSize)`，超限则**成对**淘汰最旧帧并累计扣减。
- **C# 现状**：`PushUndoSnapshot`（MainWindow.axaml.cs:1497-1501）固定 `_undo.Count > 100` 时 `RemoveAt(0)`。
- **差异**：计量单位不同（字符长度 vs 帧数）；旧版上限来自设置项 `undoLimit`，C# 不读该设置。
- **影响**：大 bank（上万行）每帧深拷贝数千 Entry，100 帧可能占用大量内存；设置项 `undoLimit` 无效。
- **修复建议**：接入设置项（按估算字节数或帧数上限），或对快照做增量/结构共享。
- **验证方式**：需实机（大 bank 内存）+ 设置项审计。

##### P2-DEV-18　`undo` / `redo`　[P2]
- **原版语义**：`proc-setParam.tcl:10244-10252` 偶/奇帧成对，`undo` 跳 2 帧；`$u(i) <= $u(iMin)` 时不动作；`:10262-10270` redo 对称；`:10347-10365` 更新带 comment 的菜单标签。
- **C# 现状**：`MainWindow.Undo`/`Redo`（MainWindow.axaml.cs:1527-1569）：栈顶弹/压单帧，`_redo` 反向；`UpdateUndoMenu`（:767-778）只显示 “Undo/Redo”。
- **差异**：帧模型不同（成对 vs 单帧）但“一操作一步”的净效果一致；菜单无 comment；`Restore` 后 `SetDirty(true)` 恒定。
- **影响**：仅菜单文案/空操作步（见 DEV-16）差异。
- **修复建议**：见 DEV-16/19；菜单加动作名。
- **验证方式**：可单测。

##### P2-DEV-19　`changeState`　[P2]
- **原版语义**：`proc-setParam.tcl:10280-10334` 按帧类型还原 `paramU/paramS/paramUsize/paramUsizeC`（`whl` 连 `v` 一起还原）；`:10336-10343` 更新表格行数、`v(listSeq)/v(listC)/v(paramChanged)`、`jumpRec`、`setEPWTitle`。
- **C# 现状**：`MainWindow.Restore`（MainWindow.axaml.cs:1571-1595）重建 `Entries`、夹取当前行、`LoadEntry`、`SetDirty(true)`。
- **差异**：不还原 `Canvas.SetS/SetE/BlankBroom` 等 `v` 项、不还原选择列、不还原 dirty 标志（旧版 `whl` 全量还原；`all` 也还原 paramChanged）。
- **影响**：撤销一次“改 S 保位置”后，若用户此前切换过 Shift+L 模式，参数换算基准与旧版不同；撤销到已保存状态仍显示“已修改”。
- **修复建议**：快照增加 `SetS/SetE/SetP/dirty` 等字段并在 `Restore` 写回；`changeParamChangedInUndo`（DEV-20）一并实现。
- **验证方式**：可单测（撤销后 dirty/标志）+ 实机。

##### P2-DEV-20　`changeParamChangedInUndo`　[P2]（缺失）
- **原版语义**：`proc-setParam.tcl:10383-10404` 保存 oto.ini 后遍历撤销栈：当前帧 `paramChanged` 置为 `v(paramChanged)`（=0），其余帧置 1。
- **C# 现状**：`SaveCurrentSet`（MainWindow.axaml.cs:1597-1611）只 `SetDirty(false)`；`_undo` 中无 dirty 信息，`Restore` 固定 `SetDirty(true)`（:1594）。
- **差异**：撤销/重做永远把文档标脏。
- **影响**：撤销回“刚保存的状态”仍提示未保存，容易重复保存或误以为有改动。
- **修复建议**：`UndoSnapshot` 增加 `Dirty` 字段，保存时按 Tcl 规则重写当前帧/其它帧，`Restore` 写回。
- **验证方式**：可单测。

##### P2-DEV-21　`leftInCell` / `rightInCell`　[P2]（缺失）
- **原版语义**：`proc-setParam.tcl:9618-9626` 光标在行首再左移 → 跳左列并把光标放行尾；`:9631-9639` 到行尾再右移 → 跳右列并把光标放行首（`setCellSelection` 负责夹取范围）。
- **C# 现状**：`TkTable.OnEditorKeyDown`（TkTable.cs:535-565）只处理 Esc/Enter/Tab；编辑框内的 ←/→ 由 Avalonia 默认处理，到边界即停。
- **差异**：缺少“跨列回绕”。
- **影响**：在单元格内连续按 ←/→ 无法像旧版那样顺次跳到相邻格。
- **修复建议**：在 `OnEditorKeyDown` 处理 Key.Left/Right（仅当 `CaretIndex==0` / `==Text.Length` 时提交并按 `setCellSelection` 语义跳列）。
- **验证方式**：需实机。

##### P2-DEV-22　`clearUndo`　[P2]（缺失）
- **原版语义**：`proc-setParam.tcl:10016-10037` 可带确认地清空撤销栈（`array unset u`、`u(i)/u(iMin)/u(iMax)/undoSize=0`）并立即把菜单的 Undo/Redo 标签改为 “--”；`setParam.tcl:959` 启动时也调用一次。
- **C# 现状**：无对应方法，也没有菜单项/快捷键；只在切换 voicebank 时被动清栈（`MainWindow.axaml.cs:1301-1302`、`2084`、`2278`）。
- **差异**：用户不能在任意时刻丢弃撤销历史（旧版清空后内存立即释放、且不会误撤销到旧 bank 状态）。
- **影响**：大 bank 长期编辑后无法主动回收撤销内存；跨文件操作只能靠 `SnapshotMatchesCurrentSet` 拒绝（:1512-1522）。
- **修复建议**：在 Undo 菜单末尾加 “Clear Undo History”，调 `_undo.Clear(); _redo.Clear(); UpdateUndoMenu();`（如需确认，复用 `TkMessageBox`）。
- **验证方式**：需实机（菜单项存在且清空后 Undo 变灰）。

> 注：#11 `getCurSelection` 判 ok 的理由——C# 无“选区为空”状态，`GetSelectedCells`（TkTable.cs:387-400）在 `_entries` 非空时恒返回至少 1 格，`see` 由 `EnsureRowVisible`（TkTable.cs:241）承担，故 `:1701-1706` 的补救分支不需要。

#### E. 自证区

1. 结论：`pasteCell` 在旧版只在选区内按模平铺，C# 会写出选区之外。
   - Tcl 原文：`proc-setParam.tcl:9592-9595` `set cr [expr ($r - $pr) % $cH]` / `set cc [expr ($c - $pc) % $cW]` / `if {$cr < 0 || $cr >= $cH || $cc < 0 || $cc >= $cW} continue` / `set newValue [lindex [lindex $clip $cr] $cc]`
   - C# 原文：`TkTable.cs:426-447` `for (var rowOffset = 0; rowOffset < lines.Length; rowOffset++) { var row = r1 + rowOffset; ... }`（`r1/c1` 只作起点，无 `SelectionRect` 上限）
   - 为什么这能证明：Tcl 的坐标来自 `foreach pos $pasteRegion`（选区枚举），C# 的坐标来自“起点 + 文本偏移”，后者天然越出选区。

2. 结论：`deleteEntp` 旧版拒绝删除“某个 wav 的最后一行”，C# 直接删。
   - Tcl 原文：`proc-setParam.tcl:9404-9421` `set del 0` … 前后相邻行 `paramU($r,R)` 相同才 `set del 1` … `if {$del == 0} return  ;# 削除不可なら何もしない`
   - C# 原文：`MainWindow.axaml.cs:956-968` `if (... || _currentSet.File.Entries.Count <= 1) return;` … `_currentSet.File.Entries.RemoveAt(index);`
   - 为什么这能证明：C# 唯一的守卫是“全局只剩一行”，没有同 wav 重复行判定。

3. 结论：批量改左空白（S）时旧版不保绝对位置，C# 保绝对位置。
   - Tcl 原文：`proc-setParam.tcl:1830-1837` `0 { set paramU($pos) [cut3 $val] }` … `paramU2paramS $r`（`paramU2paramS` 见 `:8354-8359` 只是由 paramU 重算 paramS）
   - C# 原文：`TkTable.cs:618-628` `if (KeepOtherParamsAbsolute) { var newS = entry.S.Value; entry.O = OtoValue.FromValue(oAbs - newS); ... }`
   - 为什么这能证明：C# 在列 1 分支显式改写 O/P/C/E 数值，旧版 `doChangeCell` 没有任何等价分支。

4. 结论：`copyCell` 旧版每行（含最后一行）都补 `\n`，C# 不补。
   - Tcl 原文：`proc-setParam.tcl:9503-9506` `if {$c >= $cR} { set str "$str\n" }` / `set buf "$buf$str"`
   - C# 原文：`TkTable.cs:414-417` `lines.Add(string.Join(delimiter, fields));` … `return string.Join('\n', lines);`
   - 为什么这能证明：`string.Join` 只在元素之间插入分隔符，末尾无分隔符；Tcl 是无条件追加。

5. 结论：`doTransAlias` 允许规则恰为 `%a`（配合删前后缀），C# 直接返回。
   - Tcl 原文：`proc-setParam.tcl:1983` `if {$transRule == ""} return`（`%a` 非空故继续）；`:2044-2060` `%a` 分支按 `delPreNum/delPostNum` 截断后 `string map`
   - C# 原文：`MainWindow.axaml.cs:1866-1869` `if (string.IsNullOrEmpty(rule) || rule == "%a") { return; }`
   - 为什么这能证明：C# 在进入 `AliasTools.ApplyRule` 之前就把 `%a` 过滤掉，该规则永远不可达。

---

## 2.3 proc：拖拽 / 参数约束 / 绘制 / 坐标换算（40）

### 参数线拖拽 / 约束 / 坐标换算 / 绘制 / 刻度 审计（P3）

> 审计员：aud-p3　时间：2026-12-07
> 覆盖：40 个 proc（`scope-P3.txt`），另附 `setParam.tcl` 的 ButtonPress-1 / B1-Motion / ButtonRelease-1 / F1–F5 绑定对照
> 事实来源：`.audit/tcl-utf8/proc-setParam.tcl`、`.audit/tcl-utf8/setParam.tcl`、`.audit/tcl-utf8/globalVar.tcl`、`.audit/tcl-utf8/proc-text.tcl`

#### 结论统计

- ok: 19　偏差: 15　缺失: 0　不适用: 6　未验证: 0

#### A. 明细表

| # | proc / 全局量 / bind | Tcl 行 | 职责（一句话） | C# 对应（文件:方法） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `Redraw` | 7775-8131 | 整幅重绘：波形→频谱→功率→F0→时间轴→参数线 | `ParamCanvas.Render`（ParamCanvas.cs:457-552）+ `DrawPower/DrawF0/DrawTimeAxis/DrawBarAxis`（647/729/845/876） | 偏差（P2，见 DEV-07~13） |
| 2 | `setParamNameY` | 8136-8146 | 由 `v(fontSize)` 算 S/O/P/C/E 名称的 y | `ParamCanvas.DrawParams`（ParamCanvas.cs:600-606） | 偏差（P2，DEV-09） |
| 3 | `initDrawParam` | 8151-8185 | 一次性建 S/E/O/P/C 的 rect/line/tri/text 图元与配色 | `ParamCanvas.DrawParams`（ParamCanvas.cs:554-645，立即模式重绘） | ok |
| 4 | `RedrawParam` | 8190-8272 | 按 paramS 摆位：S 左绿块、E 右黄块、O/P/C 线、三角、名称 | `ParamCanvas.DrawParams`（ParamCanvas.cs:554-645） | ok |
| 5 | `point2micro` | 8277-8283 | px→μs（基于 `v(cWidth)`） | 无（grep 全 `.audit/tcl-utf8`：仅定义行 8277，无任何调用点） | 不适用（旧版死代码） |
| 6 | `point2sec` | 8288-8295 | px（画布内坐标）→绝对秒（含滚动偏移 `[$wscrl get]`+pps） | `ParamCanvas.SecondsAt`（ParamCanvas.cs:1470-1478）；重复实现 `MainWindow.OnCanvasPointerMoved`（MainWindow.axaml.cs:1155-1157） | ok |
| 7 | `cut6` | 8300-8302 | 截断到 1e-6 秒 | 无（C# 全程 double，不截断；输出端 `OtoMath.Cut3` 已到 0.001ms=1e-6s，误差≤1e-6s） | ok（差 1µs，不可见） |
| 8 | `cut3` | 8307-8309 | `int(v*1000)/1000`（向 0 截断） | `OtoMath.Cut3`（OtoMath.cs:11）；经 `OtoValue.FromValue`（OtoValue.cs:43-65） | ok |
| 9 | `kind2c` | 8314-8327 | S/O/P/C/E→列号 1..5 | `ParamKind` 枚举（ParamConstraints.cs:4-11）+ `TkTable.Headers` 列序（TkTable.cs:32-36） | ok |
| 10 | `c2kind` | 8332-8345 | 列号→S/O/P/C/E | 同上（`ParamKind` 反查；`MainWindow.FocusAutoFocusParam` 4748-4758 显式映射 s→1…e→5） | ok |
| 11 | `paramU2paramS` | 8351-8360 | 该行的 U(ms)→S(秒)（只转存在的 kind） | 内联于 `ParamCanvas.ReadValues`（ParamCanvas.cs:1151-1165）、`MainWindow.ReadEntryValues`（1193-1203） | 偏差（P2，DEV-06） |
| 12 | `paramS2paramU` | 8365-8375 | 该行的 S(秒)→U(ms)（只写存在的 kind） | 内联于 `ParamCanvas.WriteValues`（ParamCanvas.cs:1167-1188）、`MainWindow.WriteEntryValues`（1205-1229） | 偏差（P2，DEV-05） |
| 13 | `setParam` | 8386-8618 | 9 种组合下的 S/O/P/C/E 夹取、推挤、整块平移、写回 | `ParamConstraints.Apply`（ParamConstraints.cs:71-119）+ `MoveWholeS/MoveE/MoveO/MoveP/MoveC`（162/228/250/275/323）+ `ParamCanvas.OnPointerMoved`（1277-1297） | 偏差（P2：DEV-04；条件分支本身已逐条对齐） |
| 14 | `changeRangeForAltF` | 8623-8636 | 返回同 wav 的**连续**行区间 [ls1,ls2] | `MainWindow.ShiftOtherRowsOfSameFile` 内联（MainWindow.axaml.cs:1093-1099，按 FileId 全表匹配） | 偏差（P2，DEV-18） |
| 15 | `_changeOtherS` | 8643-8677 | Alt-F1/F3：同 wav 其它行的 S/P 平移、E 反向补偿 | `MainWindow.ShiftOtherRowsOfSameFile`（1084-1132）+ `ApplyAltLinkDelta`（1057-1079） | 偏差（P1，DEV-02；触发条件见 DEV-01） |
| 16 | `myAxis` | 4737-4850 | 纵轴：Hz/dB 自适应刻度阶梯 + semitone 钢琴卷帘 | `ParamCanvas.DrawPower`（698-701）、`DrawF0`（754-771、820-830） | 偏差（P2，DEV-08） |
| 17 | `beat2pixel` | 7766-7770 | 拍→px：`beat*pps/(bpm/60)+bpmOffset*pps` | `ParamCanvas.DrawBarAxis`（ParamCanvas.cs:876-895，内联，公式等价） | ok |
| 18 | `calcTone` | 7743-7761 | 音名±n 半音（跨八度） | `SettingsWindow.CalcTone`（SettingsWindow.axaml.cs:736-758） | ok |
| 19 | `autoF0Settings` | 7709-7738 | 按目标音自动定 F0 max/min/show 范围 | `SettingsWindow.OnGo`（SettingsWindow.axaml.cs:222-253） | ok |
| 20 | `val2samp` | 4408-4422 | msec/sec→samples | 无（grep 全 tcl-utf8：仅定义 + 变更日志注释 463，无调用点） | 不适用（旧版死代码） |
| 21 | `changeWidth` | 4282-4318 | Ctrl+滚轮缩放 ×1.5/÷1.5，夹最小/48000px，锚点保持在鼠标处 | `ParamCanvas.Zoom`（295-313）+ `ZoomTo`（315-331）+ `ZoomLimits`（375-389）；`MainWindow.ZoomAtPointer`（3773-3782） | 偏差（P2，DEV-12） |
| 22 | `changeZoomX` | 4323-4349 | 缩放率输入窗（100..10000，Enter=Change，Esc=取消） | `Views/ChangeZoomWindow.axaml.cs`（80-98、102-116） | 偏差（P2，DEV-14：只涉及调用方锚点） |
| 23 | `zoomX` | 4355-4389 | 按百分比/整幅/最大缩放，并以 x 为锚点 | `ParamCanvas.ZoomTo`/`ZoomToFactor`/`ZoomMaximum`（315-354、3763） | 偏差（P2，同 DEV-12） |
| 24 | `changeRecListWidth` | 4395-4403 | Ctrl+滚轮调音名列表框宽度 ±1 字符 | 无（grep 全 tcl-utf8：仅定义，无调用点；C# 无音名 ListBox，用 `TkTable` 行） | 不适用 |
| 25 | `showPlayMark` | 4427-4458 | 播放位置橙线（30ms 定时刷新） | 无（HANDOFF §5 明确"播放游标"不做） | 不适用 |
| 26 | `packEntryPower` | 4899-4905 | 功率设置项（frame/preemph/windowLength） | `SettingsWindow` PowerFrameLengthBox/PowerPreEmphBox/PowerWinLengthBox（SettingsWindow.axaml.cs:414-416→639-642 落盘） | ok |
| 27 | `packEntryF0` | 4910-4916 | F0 设置项（frame/window/max/min） | `SettingsWindow` F0FrameLengthBox/F0WinLengthBox/F0MaxBox/F0MinBox（418-420→626-629） | ok |
| 28 | `packToneList` | 4921-4942 | 音名+八度下拉、Play 试听、Hz 标签 | `SettingsWindow` 三组 tone/octave Combo + `WireTonePreviewButtons`（261-284）+ `PlayToneTest`（287-309）+ `UpdateToneFrequencyLabels`（783-797） | ok（`playSin` 参数为近似，见备注） |
| 29 | `tone2freq` | 4867-4873 | 音名+八度→Hz（查 `sv(sinScale)`） | `SettingsWindow.ToneFrequency`（708-717，公式与 `setSinScale` 一致：`27.5*2^(oct+(i-9)/12)+0.5`） | ok |
| 30 | `hz2semitone` | 4892-4894 | `12*log2(hz)` | `ParamCanvas.HzToSemitone`（833-834，MIDI 制 `69+12*log2(hz/440)`） | ok（单位常数不同但自洽：只用于相对位置与 `%12`，音名输出正确） |
| 31 | `chooseColor` | 4855-4862 | 调色板选色并写回 `v(key)` | `Views/TkColorDialog.cs` + `SettingsWindow.OnChooseToneLineColor/OnChooseTgtF0Color`（203-219） | ok |
| 32 | `setColor` | 4878-4887 | 一行"标签+色块+选色按钮" | `SettingsWindow` 各 `*ColorSwatch/*ColorText` + `SetColorBox`（447、703-704） | ok |
| 33 | `KeyPressF` | 10433-10449 | F1–F5 按下：互斥守卫、选区、undo、`setParam(kind, x-yaxisw-6)` | `MainWindow.OnKeyDown` F1–F5 分支（4417-4460）→ `SetParamAtPointer`（1165-1191） | 偏差（P1，DEV-03） |
| 34 | `KeyReleaseF` | 10454-10460 | 松开 F 键：`pushUndo agn` 合并本次拖动为一步 | `MainWindow.OnKeyUp`（4687-4696，只处理 Alt 联动退出） | 偏差（P1，DEV-03） |
| 35 | `KeyPressAltF` | 10465-10484 | Alt+F1/F3：矩形 undo + `setParam(...,changeOtherS/P=1)` | `MainWindow.OnKeyDown`（4435-4440）+ `StartAltLink`（1134-1138）+ `ApplyAltLinkDelta`（1057-1079） | 偏差（P1，DEV-01） |
| 36 | `initParamS` | 8988-8992 | `array unset paramS` | 无（C# 无 paramS 缓存，O/P/C/E 以相对 ms 直接存在 `OtoEntry` 上） | 不适用 |
| 37 | `initParamU` | 8997-9032 | 重建 paramU（表头行 0、fid/R 映射、行数） | `OtoFile.Entries`（OtoFile.cs:32）+ 解析/重载（OtoFile.cs:92-113、150） | 不适用 |
| 38 | `sec2samp` | 8901-8910 | 秒/帧长→帧数（`int` 截断；空→0，非数→-1） | `EstimateParamWindow.Sec2Samp`（727-746） | ok |
| 39 | `sec2u` | 8915-8953 | 秒→U(ms)：S=`cut3(v*1000)`；C/P/O=`cut3((v-S)*1000)`；E 按 `v(setE)` 正/负 | `ParamCanvas.WriteValues`（1167-1188）+ `RightBlankNotation.EncodeWrite`（59-90）+ `OtoValue.FromValue`（43-65） | 偏差（P2：DEV-05/DEV-15；数值主体一致） |
| 40 | `u2sec` | 8959-8983 | U(ms)→秒：S=`u/1000`；C/P/O=`u/1000+S`；E 正=`len-u/1000`、负=`u/-1000+S` | `ParamCanvas.ReadValues`（1151-1165）+ `EffectivePositiveE`（105-114） | ok |

#### B. §4 结论复核（逐条：C# 目前是否仍满足）

##### §4.1 「E 在 wav 里永远是绝对位置；正负只是写回表示；拖 S/拖 P 时右边界不动（除非越界被推/挡）；写回符号取该条目当前值」
**仍满足。**
- 拖 S（默认 setS=1）：`ParamCanvas.ReadValues`（ParamCanvas.cs:1163）把 E 解成绝对秒，`ParamConstraints.MoveWholeS` 的 setS=1 分支（ParamConstraints.cs:192-225）只在 `target > e` 时把 E 推到 S，否则 `e` 原样返回；写回 `RightBlankNotation.EncodeWrite`（RightBlankNotation.cs:82-89）正记法 = `wavMs-eMs`、负记法 = `sMs-eMs`（≤0），即"E 绝对值不变时正记法数值不变、负记法数值随 S 变化"——与 Tcl `paramS2paramU`→`sec2u`（proc-setParam.tcl:8943-8948）一致。
- 拖 P（默认 setP=1）：`MoveP` 非整体分支（ParamConstraints.cs:301-320）不动 E，仅在 `p > v.E` 时夹到 E。
- 记法锁定：`OnPointerPressed` 采 `_writePositiveE = EffectivePositiveE`（ParamCanvas.cs:1271），`ReadValues` 在拖动期间用锁定值（1162）。
- 与 Tcl 的唯一差异是"符号来源"：Tcl 用全局 `v(setE)`（setParam.tcl:138、sec2u 8943），C# 用条目自身符号（`RightBlankNotation.ShouldWritePositive`:16-17）。这是 HANDOFF/`TEST-REPORT.md` §10 明确要求的**有意偏差**，不推翻。

##### §4.2 「setP=0：整块平移，包含 E」
**仍满足。** `MoveP` 的 `MovePMovesOthers` 分支（ParamConstraints.cs:277-299）对 S/O/P/C/E 全部 `+diff`，并按 `[0,length]`（O 另有 `-length` 下界）夹整块；`diff` 被夹在 `[minDiff,maxDiff]` 以保证整块不出界。对应 Tcl 8443-8496（`paramU(S)=oldS+diff`、正 E `paramU(E)=oldE-diff`、越界时 `sec = sndLength + paramS(S) - paramS(E)`、`paramU(E)=0`）。

##### §4.3 「setS=1（默认）：其它参数绝对位置不变，只有数值重算」
**仍满足。** `MoveWholeS` 的 setS=1 分支不改 O/P/C/E 的绝对秒，只把 S 定到目标（ParamConstraints.cs:192-225）；写回侧 `WriteValues` 用新 S 重算 O/P/C 的相对 ms（ParamCanvas.cs:1176-1181），等价于 Tcl `paramS2paramU`（8372→8942/8951）。`BuildConstraintOptions.MoveSMovesOthers = SetS == false`（ParamCanvas.cs:1488）与 Tcl `v(setS)==0` 分支（8398）方向正确。

##### §4.4 「blankBroom：勾选=推挤，未勾=被挡；两种记法一致」
**仍满足。** `MoveWholeS`：`PushOthers` 时把 O(仅 !minusO)/P/C/E 顶到 S（200-211），否则 `limit=min(target,O,P,C,E)` 挡住 S（214-223）；`MoveE`：`PushOthers` 时把 S/C/P/O 拉到 E（232-238），否则 E 被 `max(E,S,C,P,O)` 挡住（240-245）。E 的两条路径都不看 `EIsRelativeToS`，与 Tcl 8509-8529 / 8539-8546 一致。UI 默认 `BlankBroom=true`（ParamCanvas.cs:122）＝ `v(blankBroom) 1`（setParam.tcl:158）。

##### §4.5 「AutoFocus：换行/换 set 后选列并滚到视口居中；拖拽多选期间不得改列」
**仍满足（本范围外，仅复核）。** `MainWindow.FocusAutoFocusParam`（MainWindow.axaml.cs:4748-4790）先判 `ParamTable.IsDragSelecting || GetSelectedCells().Count > 1` 直接 return（4764-4768），再 `ParamTable.SelectedColumn = column`（4770），然后按 `seconds - view/2` 把该参数线居中（4790-4799）；调用点 833/1322/4707/4738。

##### §4.6 「表格：拖选=矩形；「音」标题列=整行；Shift 扩展」
**仍满足（本范围外，仅复核）。** `TkTable.SelectedColumn` setter 拖拽期不重置锚点（TkTable.cs:29-30 区段的注释与 728 起绘制）、`IsDragSelecting`、`GetSelectedCells()` 均在 `MainWindow.FocusAutoFocusParam` 之外由 TkTable 提供；本次未逐行复核 TkTable 内部，交 TkTable 审计员（HANDOFF §4.6 未被反证）。

##### §4.7 「缩放：频谱/能量/F0 都必须跟随 `_scrollSeconds` + pps；切换 wav 时可见长度≥新 wav→自适应，否则保持；上限 48000px」
**仍满足。** 频谱：`Render` 用 `ViewSeconds/_scrollSeconds` 换算源矩形（ParamCanvas.cs:497-514）；能量：`x = plotLeft + ((i*frameSeconds) - viewStart)*pps`（686）；F0：`time` 与 `viewStart` 过滤 + `plotLeft + ((time-viewStart)/viewLength*plotWidth)`（792-816，`ViewSeconds=PlotWidth/pps`，213）；切 wav：`LoadWav` 242-258；上限：`ZoomLimits` 385（`48000/duration`）。**但**频谱的分辨率实现不同（见 DEV-13），不影响"跟随"，只影响放大后的清晰度。

##### §4.8 「F0 显示范围 `ShowMinHz/ShowMaxHz` 独立于分析范围 `MinHz/MaxHz`；八度 2..5」
**仍满足。** `MainWindow.ApplySettings`：`Canvas.F0MinHz = ShowMinHz>0 ? ShowMinHz : MinHz`（1710 区段 1727-1728）；`SettingsWindow.SyncSettings` 写 `ShowMinHz/ShowMaxHz`（631-632），`OnGo` 用 `SinScaleMin=2/SinScaleMax=5` 夹（78-79、232-243）；`ParamCanvas.DrawF0` 用 `F0Display.ComputeRange`（F0Display.cs:15-54）。§4.8 的"八度只能 C2..B5"约束仍在（SettingsWindow:78-79）。

##### §4.9 「F10 合成：WorkingDirectory 必须是声库目录；S/C/E 传毫秒」
**仍满足。** `MainWindow.PlaySyn`：`WorkingDirectory = _currentSet.Directory`（4066，含 0xC0000005 注释），参数 `entry.S.Value / entry.C.Value / entry.E.Value` 直接以 `"0.###"` 毫秒传（4076-4079，注释明确"不能除以 1000"）。

##### §4.10 「F8：click 音优先 `guideBGM/click.wav`，读不到才合成；最多 20 行」
**代码路径存在（未推翻），但有一处需 F8 负责人复核。** 20 行上限：`MainWindow` 4241-4245；click 优先：4253-4255（空/不存在→`null`→`UttTimingMixer` 合成），默认路径 `UttTimingWindow.DefaultClickWav()`（UttTimingWindow.axaml.cs:325-326）= `guideBGM/click.wav`。**疑似缺口**：`_uttClickWav` 初值为空串（MainWindow.axaml.cs:55），`PlayUttTiming` 直接用该字段（4253），而只有打开过「发声时机」窗口并点确定才会被回填（2552-2555）——首次直接按 F8 不会尝试 `guideBGM/click.wav`。标 `[反证候选]`，交 F8 审计员裁决（不在本 40 proc 范围）。

#### C. 绑定层对照（`setParam.tcl` 483-793，非 40 proc，但与上表 13/33/34/35 强相关）

| Tcl bind | Tcl 行 | 行为 | C# | 结论 |
| --- | --- | --- | --- | --- |
| `Sl/Ol/Pl/Cl/El <ButtonPress-1>` | 467-539 | 命中参数线→`pressedKey=f1..f5`，`pushUndo row/cel`，`setParam(kind, %x-2)` | `ParamCanvas.OnPointerPressed`（1190-1275）→`HitTestParam`（1659-1694，5px 最近） | ok（undo 粒度一致：`Canvas.EditStarted`→`PushUndo`，MainWindow:149） |
| `$c <Motion>`（**不按键**也生效） | 541-553 | `pressedKey` 非空时持续 `setParam` —— 按住 F 键移动鼠标＝拖拽 | 无对应（见 DEV-03） | 偏差 |
| `$c <B1-Motion>` | 709-738 | 面板边界 ±5px→拖拽改面板高度；否则按 `pressedKey` 拖参数 | `PanelAt`/`AdjustPanelHeight`（1355-1467）+ `OnPointerMoved`（1277-1297） | ok |
| `bind . <ButtonRelease-1>` | 740-783 | 面板高度提交 + `pushUndo agn` 合并 | `OnPointerReleased`（1299-1308，仅清 `_dragKind`）；面板高度为滚轮增量式（1323-1327） | 偏差（合并点见 DEV-03） |
| `. <F1>..<F5>` / `<Alt-F1>`/`<Alt-F3>` | 460-466 | 见 33/35 行 | 见 33/35 行 | 偏差 |
| `<KeyRelease-F1..F5>` | 455-459 | `KeyReleaseF` | 无 | 偏差 |
| `$c bind *l <ButtonPress-2>` | 786-790 | 中键：S→`playRange "" S`（**文件头→S**）；其它→`playRange S X` | `PlayFromSTo`（1518-1546）：S→**S..E** | 偏差（P2，DEV-19） |
| `<Control-MouseWheel>` | 640-648 | `changeWidth 1/0`（×1.5） | `OnPointerWheelChanged`→`Zoom`（1.25/0.8） | 偏差（P2，DEV-12） |
| `<Control-Shift-MouseWheel>` | 653-689 | 按 y 分面板 ±20px，下限 50 | `AdjustPanelHeight`（±20，下限 20；MainWindow 用 `LayoutPanels` 收口） | 偏差（P2：最小高度 20 vs `*hmin=50`） |
| `<F11>/<F12>` | 649-650 | `changeWidth 0/1` | `ZoomAtPointer(1/1.5 / 1.5)`（4654-4661） | ok（步长一致，锚点见 DEV-12） |
| `cYaxis <ButtonRelease-1>` | 554-563 | 点纵轴底部切 Sec./Bar | `TimeAxisBars` + 菜单（ParamCanvas.cs:165；`DrawBarAxis` 876） | 未逐行核对入口（不在本 40 proc；`TimeAxisBars` 有字段与绘制） |

#### D. 偏差详情

##### P3-DEV-01　`setParam` / `KeyPressAltF` / `_changeOtherS`（Alt 联动无条件生效）　[P1]
- **原版语义**：`changeOtherS` 只在 `kind=="S" && v(setS)==0` 分支里被使用（`proc-setParam.tcl:8398-8441`，调用 `_changeOtherS` 在 8438-8440）；`changeOtherP` 只在 `kind=="P" && v(setP)==0` 分支（8443-8496，调用在 8496）。`KeyPressAltF` 只是把这两个标志传进去（10478-10482）。即：**默认 `setS=1 / setP=1` 时，Alt+F1 / Alt+F3 与 F1 / F3 完全等价，不动其它行。**
- **C# 现状**：`OnKeyDown` 见 `alt && Key.F1/F3` 就 `StartAltLink`（MainWindow.axaml.cs:4435-4440）；`OnCanvasValuesChanged` 每次值变化都 `ApplyAltLinkDelta()`（1045-1051），后者无条件 `ShiftOtherRowsOfSameFile`（1057-1079）。`Canvas.SetS/SetP` 完全没有参与判定。
- **差异**：C# 在任何 setS/setP 组合下都平移同 FileId 的其它行；Tcl 只在 setS=0（或 setP=0）时才会。
- **影响**：默认设置下按住 Alt 拖先行发声/左空白，会把同一个 wav 的其它音的行一起改掉（旧版不会），且这些改动难以察觉（表格非当前行）。属数据损坏级。
- **修复建议**：`ApplyAltLinkDelta`/`StartAltLink` 增加门禁：`kind==S` 需 `!Canvas.SetS`、`kind==P` 需 `!Canvas.SetP`，否则不写其它行；`OnKeyDown` 的 Alt 分支可保留（仅用于撤销分区）。
- **验证方式**：可单测（`ParamConstraints`/MainWindow 提取门禁为纯函数）+ 实机：默认设置下 Alt+F1 拖动，检查同 wav 其它行 S 不变；切到 setS=0 后再试，其它行跟随。

##### P3-DEV-02　`_changeOtherS`（跳过 E<0 的行）　[P1]
- **原版语义**（`proc-setParam.tcl:8651-8675`）：
  ```
  for {set i $ls1} {$i <= $ls2} {incr i} {
    if {$i == $ls} continue
    if {[array names paramU "$i,$c"] != ""} {          ;# 只要该行有这个参数就平移
      ... paramU($i,$c) = cut3(paramU($i,$c)+$diff) ...
      if {[array names paramU "$i,$cE"] != "" && $paramU($i,$cE) >= 0} { ... }  ;# 只有 E 的补偿看符号
  ```
  即"E<0 只影响 E 的补偿，不影响 S/P 的平移"。
- **C# 现状**：`ShiftOtherRowsOfSameFile` 在循环体最前面就 `if (other.E.Value < 0) continue;`（MainWindow.axaml.cs:1101-1105），把整行跳过。
- **差异**：负记法（E<0）的行在 C# 里完全不参与 Alt 联动；Tcl 里它们照样平移 S/P，只是不改 E 数值。
- **影响**：打开负记法 oto 时 Alt+F1/F3 对其它行"没反应"，用户会以为联动坏了；同一份 oto 正负记法混合时行为不一致。
- **修复建议**：删掉该 `continue`，改为只把 `if (!other.E.IsEmpty && other.E.Value >= 0)` 条件留给 E 的写回（1126-1130 已经是对的）。
- **验证方式**：单测造两行（E=-150 与 E=90），Alt 联动后两行的 S 都应变化、只有后者 E 变化。

##### P3-DEV-03　`KeyPressF` / `KeyReleaseF`（按住 F 键拖拽、撤销合并、位置守卫）　[P1]
- **原版语义**：
  - `KeyPressF`（10433-10449）：`pressedKey==""` 才处理（**吃掉键盘自动重复**）；且要求鼠标在画布纵向范围内（`$y > [winfo height $recinfo] && $y <= ... + $v(cHeight)`）；`setCellSelection` 选中对应列；`pushUndo row/cel`；`set pressedKey $keyName`；`setParam $paramName [expr $x - $v(yaxisw) - 6]`。
  - `<Motion>`（setParam.tcl:541-553）：`pressedKey` 非空时**每次鼠标移动**都再次 `setParam` —— 这才是"按住 F1 拖动左空白"的机制。
  - `KeyReleaseF`（10454-10460）：`pushUndo agn` 把整段拖动合并成**一个**撤销步，然后清 `pressedKey`。
  - 焦点丢失也合并（setParam.tcl:567-572），`pressedKey` 非空时左键点击不会触发 clickPlayRange（495）。
- **C# 现状**：`OnKeyDown` 的 F1–F5 分支只调一次 `SetParamAtPointer`（MainWindow.axaml.cs:4443-4460），该方法每次 `PushUndo()`（1175）；`OnKeyUp`（4687-4696）只处理 Alt 联动退出；`OnCanvasPointerMoved`（1146-1158）只记 `_canvasPointerSeconds`；无 `IsRepeat` 守卫（全工程 grep `IsRepeat` 无匹配）。
- **差异**：(a) 无"按住键 + 移动鼠标"的连续拖拽，只能按一次定一个点；(b) 长按 F1 会因键盘重复不断 `PushUndo`，一次"操作"产生多个撤销步；(c) 无鼠标位置守卫，鼠标停在表格/窗口外时按 F1 也会把 S 设到"最后一次画布指针位置"（没有则视口中心，1172）；(d) 不 `setCellSelection`，表格当前列不跟随；(e) 偏移 `x - yaxisw - 6` vs C# `x - YAxisWidth - 1`，约 5px（≈5/pps 秒）系统偏差。
- **影响**：用户按旧版习惯"按住 F1 拖"会失败/只走一步；撤销栈被重复键污染；误按时静默改当前行数据。
- **修复建议**：MainWindow 加 `_pressedKey`（或 `ParamKind? _keyDragKind`）：`KeyDown` 首次（`!e.IsRepeat && _pressedKey is null`）置位并 `PushUndo` 一次，之后 `PointerMoved` 里若 `_pressedKey is not null` 走 `Canvas.SetParamAt` 的"不压撤销点"版本；`KeyUp` 清位（不额外压栈）；`KeyDown` 增加"指针在画布内"判定（可用 `Canvas.IsPointerOver` 或 `_canvasPointerSeconds` 是否来自画布移动）；偏移统一为 `YAxisWidth + 1`。
- **验证方式**：实机：按住 F1 横向移动→S 连续跟随；松手后 Ctrl+Z 一次即回到拖动前；鼠标在表格上按 F1 无动作。

##### P3-DEV-04　`setParam` 的 O 下界（minusO 模式下无法拖到 0 之前）　[P2]
- **原版语义**：入口只对非 O 夹下界（`proc-setParam.tcl:8395-8397`），O 允许 `sec<0`；`MoveO` 分支在 `minusO==1` 时不再抬到 S（8551-8552），于是 O 可以是负的绝对时间。
- **C# 现状**：`OnPointerMoved` 与 `SetParamAtPointer` 都把秒夹到 `[0, duration]`（ParamCanvas.cs:1290、MainWindow.axaml.cs:1173），因此 `ParamConstraints.MoveO` 里 `AllowNegativeO ? -length : 0`（252、272）的下界分支在画布路径上**永不可达**。
- **差异**：O 只能在 `[0, length]` 内；负绝对值不可达。
- **影响**：勾选「Overlap 可为负」后，仍无法把 O 线拖到文件头左侧（旧版可以）；该选项只剩"O<S"的相对负值可用。数值上影响很小，但分支成死代码，易被后续改动误判为已支持。
- **修复建议**：把"下界夹取"统一交给 `ParamConstraints`：画布/指针路径仅夹 `sec <= length`，O 的 `[0,length]` 由 `MoveO` 处理（与 Tcl 8392-8397 一致）。
- **验证方式**：单测 `MoveO_AllowNegativeO_CanGoBeforeZero`（当前会被调用方夹掉，测试须直接调 `Apply`）+ 实机拖 O 到 y 轴左侧。

##### P3-DEV-05　`paramS2paramU` / `sec2u`（空字段被写成 0）　[P2]
- **原版语义**：`paramS2paramU` 只在 `[array names paramS "$r,$kind"] != ""` 时写 U（`proc-setParam.tcl:8369-8374`）；没值的参数保持"不存在"，保存时字段为空。
- **C# 现状**：`ParamCanvas.WriteValues`（1167-1188）无条件写 `S/O/P/C`（`entry.O = FromValue(ToMs(values.O) - sMs)` 等，1176-1181），`MainWindow.WriteEntryValues`（1217-1221）同样；只有 E 有"原本为空就不造值"的保护（1182-1187 / 1223-1228）。
- **差异**：任意拖动一次，原本空的 Overlap/Pre/Consonant 会被写成 `0`（`OtoValue.Zero`）。
- **影响**：oto.ini 文本发生变化（`a.wav,0,0,0,,90` → `a.wav,0,0,0,0,90`）；对某些依赖"空字段"的工具/比较脚本是可见差异；与 HANDOFF §8.4 的"未编辑值原样写回"精神不一致。
- **修复建议**：`WriteValues`/`WriteEntryValues` 对 `IsEmpty` 的 O/P/C 保持 `OtoValue.Empty`（仅当该参数是被拖动对象或被推挤改动时才写值）；`S` 永远写。
- **验证方式**：单测：空 O/P/C 的条目只拖 S，断言 O/P/C 仍为 `IsEmpty`。

##### P3-DEV-06　`paramU2paramS`（空 C/E 被当成 0 秒参与夹取）　[P2]
- **原版语义**：`setParam` 里每处都用 `[array get paramS "$ls,$ktmp"] != ""` 守卫（如 P 分支 8570-8578、O 分支 8551-8558、C 分支 8586-8599），不存在的参数**不参与**夹取。
- **C# 现状**：`ReadValues` 把空字段折算成 0 偏移（ParamCanvas.cs:1156-1163）：`C` 空 → `v.C == v.S`；E 空且负记法 → `v.E == v.S`。随后 `MoveP` 无条件 `else if (p > v.C) p = v.C`（307-310）、`MoveO` `else if (o > v.C) o = v.C`（259-266）。
- **差异**：C 为空（或 `C=0`，二者都使 `v.C==v.S`）时，P 被夹到 S；Tcl 在 C 为空时允许 P 到 E。E 为空且菜单选了负记法时，C/P 被夹到 S。
- **影响**：字段残缺的 oto（`...,0,0,0,,`）里先行発声拖不动；报错不明显，用户只觉得"线拽不走"。
- **修复建议**：给 `ParamValues` 增加"存在的 kind"集合（或 `bool HasC/HasE`），`MoveP/MoveO/MoveC` 只在存在时夹取；`ReadValues` 传入 `!entry.X.IsEmpty`。
- **验证方式**：单测：C 空 + 拖 P 到 S 右侧，应停到 E/length 而非 S。

##### P3-DEV-07　`Redraw`（F0 半音横线颜色）　[P2]
- **原版语义**（`proc-setParam.tcl:8015-8021`）：黑键 `#50c0f0 -stipple gray50`，白键 `#f0c0a0` —— **硬编码**，`v(toneLineColor)` 只出现在被注释掉的 8015。
- **C# 现状**：`DrawF0` 用 `ToneLineColor`（设置项，默认 `#fffff0`）+ 黑键 alpha 0x80/白键 0xFF（ParamCanvas.cs:754-771；F0Display.cs:60-61）。
- **差异**：默认配色下 C# 画的是近白线（`#fffff0` 在白底/频谱上几乎不可见），Tcl 是桃色/浅蓝。
- **影响**：默认设置下 F0 面板的键盘参考线基本看不见（旧版清晰可见）。
- **修复建议**：`DrawF0` 的默认/回退配色改为 Tcl 的 `#50c0f0`/`#f0c0a0`；若坚持用设置项，把默认值改成 Tcl 观察等效色。
- **验证方式**：实机截图对比 `f0(showToneLine)=1` 的 F0 面板。

##### P3-DEV-08　`myAxis`（刻度阶梯与 semitone 钢琴卷帘缺失）　[P2]
- **原版语义**（`proc-setParam.tcl:4796-4849`）：非 semitone 用 `{0.2 0.5 1 2 5 10 20 50 100 200 500}` 选"大于行高的最小步长"，循环画**每条**刻度的短横线 + 右对齐数字（`x+width-8`，`yc-2`），左上角写单位（Hz/dB/st）；semitone 时画钢琴卷帘（黑键 `#d0d0d0` 块、白键分界线、每个 C 标注 `C2..`，4761-4791）。
- **C# 现状**：`DrawPower`/`DrawF0` 只画 max / 中值 / min **三个**标签（ParamCanvas.cs:698-701、820-830），无刻度短横线、无单位文字；semitone 模式无键块与八度标注（只有 F0 数据区的半音线，754-771）。`NiceStep` 只用于时间轴（938-951）。
- **差异**：纵轴信息密度与旧版差距明显（旧版可读出中间刻度，C# 只能估读三点）。
- **影响**：读 F0/功率数值要靠估读；与旧版截图对照时"轴不一样"。
- **修复建议**：在 `ParamCanvas` 抽 `DrawValueAxis(unit, min, max, height, heightOfText)`，移植 myAxis 的 ticklist 选步 + 每刻度画线/写字；semitone 分支移植键块与 C 标签。
- **验证方式**：实机截图对比功率/F0 纵轴；semitone 模式下应看到 C2/C3/C4… 与黑键块。

##### P3-DEV-09　`setParamNameY`（参数名 y 与字号硬编码）　[P2]
- **原版语义**（8136-8146）：`mid=waveh/2`；`kankaku=(mid-v(fontSize))/3`；`pSy=fontSize; pOy=fontSize+kankaku; pPy=fontSize+2*kankaku; pCy=mid; pEy=fontSize`，`v(fontSize)` 默认 **18**（globalVar.tcl:67）。
- **C# 现状**：`DrawParams`（ParamCanvas.cs:600-606）硬编码 `24` 与 `gap=(mid-24)/3`，且 `v(fontSize)` 没有对应设置/字段（全工程 grep `FontSize` 只有 `Appearance.TableFontSize`）。
- **差异**：waveh=100 时 Tcl 的 L/R 名在 y≈18，C# 在 y≈24；Kankaku 也不同（10.67 vs 8.67），O/P 名位置偏移约 5–7px；无法像旧版那样调字号。
- **影响**：纯视觉；波形面板较矮时（waveh<50）名称会挤到中线附近。
- **修复建议**：抽 `ParamFontSize`（默认 18）+ 按 Tcl 公式算五个 y；或至少在设置里暴露。
- **验证方式**：实机截图叠加对比（waveh=100）。

##### P3-DEV-10　`Redraw`（`waveScale<=0` 时不画 max/min 标签）　[P2]
- **原版语义**（7802-7814）：`v(waveScale)>0` 时顶部写 scale、中间写 max/min；**否则**（≤0）顶部写 `max`、底部写 `min`。
- **C# 现状**：`Render` 无条件写 `WaveScale` 文本（ParamCanvas.cs:484），`max/min` 只在 `WaveScale > 0` 时写（485-491）。
- **差异**：`waveScale<=0`（自动定标）时 C# 顶部显示 "0"，且完全没有振幅数值。
- **影响**：用户把波形缩放设为 0（旧版合法值）后丢失振幅参考。
- **修复建议**：`else` 分支补 `max` at 4 / `min` at `WaveHeight`（ne/se 对齐）。
- **验证方式**：设置 `Waveform.Scale=0` 后看纵轴。

##### P3-DEV-11　`Redraw`（Bar 时间轴拍线不贯穿全画布）　[P2]
- **原版语义**（8094-8101）：`$c create line $bp 0 $bp $vlbtm` —— 拍/小节线从**画布顶端 y=0** 画到 `ytop+timeh/2`，即贯穿波形/频谱/功率/F0 全部面板；小节线 `#909090` + 小节号居中，普通拍 `#b0b0b0`；8/16 分线 `blue` / `#a000a0` 只到 `timeh/4`（8102-8111）。
- **C# 现状**：`DrawBarAxis`（ParamCanvas.cs:893-932）所有线都画在时间轴面板内（`top..bottom`），不进入上方面板。
- **差异**：旧版能靠贯穿的节拍线判断每个参数落在第几拍；C# 只有时间轴一小条。
- **影响**：按 BPM 对齐参数时缺少参考线（功能可用性下降，非数据错误）。
- **修复建议**：主拍/小节线改为 `new Point(x, 0)` → `new Point(x, bottom)`（在 `DrawTimeAxis` 之前画即可，参数线仍画在最上层）。
- **验证方式**：切 Bar 模式实机截图对比。

##### P3-DEV-12　`changeWidth` / `zoomX`（缩放锚点被居中）　[P2]
- **原版语义**（4290-4308、4359-4388）：`sec = point2sec(x)` 记录鼠标处时间，改 `wavepps` 后 `$c xview moveto (sec - x/wavepps)/sndLength` —— **鼠标下的那一秒仍停在鼠标下**。Ctrl+滚轮步长 ×1.5 / ÷1.5（4294-4296）。
- **C# 现状**：`ParamCanvas.Zoom`/`ZoomTo` 把锚点**居中**：`_scrollSeconds = anchor - view/2`（ParamCanvas.cs:309、327）；Ctrl+滚轮用 1.25/0.8（305、`OnPointerWheelChanged`→`Zoom` 1330）。
- **差异**：缩放时内容会跳到视口中央（旧版不跳）；滚轮每档缩放比例 1.25 vs 1.5。
- **影响**：连续缩放后定位目标参数线需要额外拖动滚动条；体验与旧版明显不同。
- **修复建议**：`Zoom(zoomIn, anchorSeconds, anchorX)` 保留锚点的**像素**位置：算 `newScroll = anchor - (anchorX - YAxisWidth - 1)/newPps`。
- **验证方式**：实机：把鼠标停在某条线上 Ctrl+滚轮放大，该线应原地不动。

##### P3-DEV-13　`Redraw`（频谱位图分辨率）　[P2]
- **原版语义**（7828-7851）：按 `cWholeWidth = int(sndLength*wavepps)` 生成频谱（<30000px 一次生成；更宽则按不超过 30000px 分块），即**当前缩放下的分辨率**。
- **C# 现状**：`RebuildAnalysis` 生成"整段 wav、宽 `clamp(duration*100, 400, 2000)`"的位图（ParamCanvas.cs:1062-1073），`Render` 再按 `ViewSeconds/_scrollSeconds` 裁剪源矩形放大（497-514）。
- **差异**：最大缩放（48000px 宽）时，2000px 的位图被放大约 24 倍 → 频谱严重模糊/块状；旧版锐利。
- **影响**：放大后看不到泛音细节（频谱面板的主要用途）。
- **修复建议**：`RebuildAnalysis` 的 `fullWidth` 改为按 `PlotWidth/(_scrollSeconds 可见比)` 或按 30000px 上限分段重建；至少在 `_fixedPps` 变化时重建。
- **验证方式**：实机：Zoom x100 后截图对比旧版。

##### P3-DEV-14　`changeZoomX`（调用方忽略 x=0 锚点）　[P2]
- **原版语义**：`zoomX $v(zoomRate) 0`（4336/4342）→ 锚点 `point2sec(0)` = **当前视口左边缘**，缩放后左边缘不动。
- **C# 现状**：`MainWindow` 2619-2623 调 `Canvas.ZoomTo(width/duration*(rate/100))`，未传 anchor → `ZoomTo` 用 `_scrollSeconds + ViewSeconds/2`（ParamCanvas.cs:322）。
- **差异**：确定缩放率后视口以中心为锚，内容左右偏移；旧版保持左边缘。
- **影响**：按比例放大后要找原位置。
- **修复建议**：传 `anchorSeconds: Canvas.ScrollSeconds`。
- **验证方式**：实机：定位到某段后「Change Zoom」设 400%，左边缘时间应不变。

##### P3-DEV-15　`sec2u` / 整数毫秒设置（无 UI）　[P2]
- **原版语义**：`sec2u` 只用 `cut3`（0.001ms），无"整数毫秒"概念（8942-8951）。
- **C# 现状**：`EditingSettings.IntegerMilliseconds`（EditingSettings.cs:12）→ `Canvas.IntegerMilliseconds`（MainWindow.axaml.cs:1710）→ `ParamConstraints.Apply` 统一 `RoundMilliseconds`（ParamConstraints.cs:100-109）+ `WriteValues.ToMs`（1172-1174）。但 `SettingsWindow` 只做 `to.Editing.IntegerMilliseconds = from...`（1004）的拷贝，**没有任何控件/axaml 读写它**（grep `*.axaml` 无 `Millisecond`）。
- **差异**：该设置项"有字段、有读、有持久化、无 UI"——按 HANDOFF §5 的判据属未完成设置项；且默认 false 时行为与旧版一致（好）。
- **影响**：目前不可达，无用户可见影响；若将来接 UI，会与旧版精度语义分叉（旧版从不量化到 1ms）。
- **修复建议**：二选一：接到设置界面并标注"非旧版功能"，或删除字段与相关分支（保留 `OtoValue` 的 cut3 语义）。
- **验证方式**：代码审查 + `SettingsWindow` 全控件清单。

##### P3-DEV-16　`setParam`（C# 侧存在两份实现 + 不可达分支）　[P2]
- **原版语义**：`setParam(kind,x,changeOtherS,changeOtherP)` 是**唯一**入口，鼠标拖动、F1–F5、Alt+F1/F3、timingAdj 点击全走它（8386；调用点 setParam.tcl:472/480/492/504/519/528/537/544-550/729-735、10447/10479/10481）。
- **C# 现状**：`ParamCanvas.SetParamAt`（ParamCanvas.cs:1501-1515）**无任何调用点**（全工程 grep `SetParamAt(` 只命中定义）；实际走 `MainWindow.SetParamAtPointer`（1165-1191，自带一份 `ReadEntryValues/WriteEntryValues` 1193-1229，与 ParamCanvas 的同名逻辑重复），其注释仍写"本副本的 ParamCanvas 尚无 PointerSeconds / SetParamAt"（1160-1163）——已过期。另有 `FollowKind`（ParamCanvas.cs:116）永远为 null（无写入点），使 `LinkAllParams`（1485-1493、1185）恒 false，`ParamConstraints.LinkAll`（125-160）不可达；`WaveformView.cs` 整文件未被实例化（grep 只命中自身）。
- **差异**：同一约束逻辑存在两份读/写映射（ParamCanvas vs MainWindow），未来只改一处就会漂移；`LinkAll`/`FollowKind`/`WaveformView` 是死代码。
- **影响**：当前行为正确（两处映射一致），但维护风险高；`LinkAll` 的"任意线联动"特性实际不存在（用户若被告知有此功能会找不到）。
- **修复建议**：`SetParamAtPointer` 改为调用 `Canvas.SetParamAt`（补齐它的 undo/选区职责），删除 MainWindow 的重复 Read/Write；删除 `FollowKind`/`LinkAll` 或补 UI；删除 `WaveformView.cs`。
- **验证方式**：`dotnet build` 后 grep 死符号；跑 `ParamConstraintsTests` 全绿。

##### P3-DEV-17　`bind . <ButtonPress-1>`（timingAdj 与 clickPlayRange 的互斥副作用）　[P2]
- **原版语义**（setParam.tcl:483-498）：左键按下先看 `v(timingAdjMode)`，成立则设 P；**否则**才看 `v(clickPlayRangeMode)` 决定是否 `clickPlayRange`。两个开关彼此独立，由用户各自设置。
- **C# 现状**：菜单勾选「Utterance Timing Adjustment Mode」时**顺带**把 `Canvas.ClickPlayRangeMode` 置 false（MainWindow.axaml.cs:364-374），取消勾选时不恢复（368-372 只写了开启方向）。
- **差异**：用一次 timingAdj 之后，"点击空白播放最近参数区间"被永久关掉（菜单里能看到未勾选，但用户不会把它和 timingAdj 关联）。
- **影响**：旧版用户习惯的点击试听莫名失效。
- **修复建议**：去掉 370 行的副作用（`ParamCanvas.OnPointerPressed` 里 1222 的 `if/else` 已经保证互斥优先级）。
- **验证方式**：实机：勾选 timingAdj 三次点击后取消勾选，点空白仍应播放区间。

##### P3-DEV-18　`changeRangeForAltF`（区间定义：连续块 vs 同 FileId 全表）　[P2]
- **原版语义**（8623-8636）：从 `ls` 向上/向下扫描，**只要 `paramU($r,0) == $fname` 就并入**，得到连续行区间 `[ls1,ls2]`；遇到第一个不同 fid 即停。
- **C# 现状**：`ShiftOtherRowsOfSameFile` 用 `string.Equals(other.FileId, source.FileId)` 遍历**整张表**（MainWindow.axaml.cs:1093-1099）。
- **差异**：同一 FileId 在表中不连续（重复行/乱序 oto）时，Tcl 只动相邻块，C# 动全部同名行。
- **影响**：边界情况；对重复 FileId 的 oto 会多改几行。
- **修复建议**：按 `Entries` 顺序求连续区间后再遍历。
- **验证方式**：单测：两段 `a.wav` 行中间夹一行 `b.wav`，Alt 联动只应影响相邻那段。

##### P3-DEV-19　`$c bind <ButtonPress-2>`（中键在 S 线上的播放区间）　[P2]
- **原版语义**（setParam.tcl:786-790）：`Sl`→`playRange "" S`，`playRange` 对 `sKind=""` 取 `start=0`（4547-4556）→ 播放 **文件头→S**。其它线 `playRange S X`。
- **C# 现状**：`PlayFromSTo`（ParamCanvas.cs:1518-1546）对 `ParamKind.S` 取 `left=values.S; right=values.E` → 播放 **S→E**。
- **差异**：中键点 S 线，旧版试听"进入这个音之前"的部分，C# 试听整段音。
- **影响**：试听用途不同（旧版用于确认左空白前的残留/呼吸声）。
- **修复建议**：`kind == ParamKind.S` 时 `left = 0`。
- **验证方式**：实机中键点 S 线，听播放起点是否为文件头。

#### E. 自证区（5+1 条，供主智能体抽查）

1. **结论：默认 setS=1 时拖 S 不改变右边界 E 的绝对位置（正记法数值不变，负记法数值随 S 变化）。**
   - Tcl 原文：`proc-setParam.tcl:8498-8530` `set paramS($ls,$kind) $sec` … `foreach ktmp {C E P} {...}`（只推/挡，不重设 E）；`:8612` `paramS2paramU $ls`；`:8943-8948` `E { if {$v(setE) < 0 } { return [cut3 [expr - ($newVal - $S) * 1000.0]] } else { return [cut3 expr $v(sndLength)*1000.0 - $newVal*1000.0] } }` —— 正记法下 E 的 U 值只取决于 E 的绝对秒，S 变化不影响它。
   - C# 原文：`ParamConstraints.cs:192-225` `var e = Math.Clamp(v.E, 0, length); ... if (target > e) e = target; ... return v with { S = target, O = o, P = p, C = c, E = e };`；`RightBlankNotation.cs:82-84` `if (positiveNotation) { return wavMs - eMs; }`
   - 为什么能证明：E 的绝对秒未被 setS=1 分支改写 → 正记法写回值 = `wavMs - eMs` 恒定；负记法写回值 = `sMs - eMs` 随 S 变化。与 Tcl 逐式对应。

2. **结论：setP=0 是整块平移（含 E），越界时整块被夹住。**
   - Tcl 原文：`proc-setParam.tcl:8463-8490`：`set c [kind2c S]` … `if {[expr $oldS + $diff] >= 0} { set paramU($ls,$c) [cut3 [expr $oldS + $diff]]; ... set paramU($ls,$cE) [cut3 [expr $oldE - $diff]] }` … `else { set paramU($ls,$c) 0; ... set paramU($ls,$cE) [cut3 [expr $oldE + $oldS]] }`；越界分支 `set sec [expr $v(sndLength) + $paramS($ls,S) - $paramS($ls,E)]`（8472）。
   - C# 原文：`ParamConstraints.cs:282-298` `var diff = newP - v.P; ... diff = Math.Clamp(diff, minDiff, maxDiff); return new ParamValues(Math.Clamp(v.S + diff, 0, length), ..., Math.Clamp(v.E + diff, 0, length), v.EIsRelativeToS);`
   - 为什么能证明：C# 对 S/O/P/C/E 同加一个被夹住的 `diff`，与 Tcl "S+=diff、正 E-=diff（=绝对位置 +diff）、越界时把整块压回边界"等价；`E` 的绝对量参与平移说明"包含 E"。

3. **结论：blankBroom 勾选=推挤、未勾=被挡，S 与 E 两侧对称实现。**
   - Tcl 原文：`8510-8528`（S 分支）`if {$v(blankBroom)} { foreach ktmp {C E P} { if {... $paramS($ls,S) > $paramS($ls,$ktmp)} { set paramS($ls,$ktmp) $paramS($ls,S) } } ... } else { foreach ktmp {C E P} { if {...} { set paramS($ls,S) $paramS($ls,$ktmp) } } ... }`；`8539-8546`（E 分支）`if {$v(blankBroom)} { ... set paramS($ls,$ktmp) $paramS($ls,E) } else { set paramS($ls,E) $paramS($ls,$ktmp) }`
   - C# 原文：`ParamConstraints.cs:200-223`（S：`if (target > o) o = target; ...` / `limit = Math.Min(limit, ...); target = Math.Clamp(limit, 0, length);`）、`232-245`（E：`if (v.S > e) v = v with { S = e }; ...` / `e = Math.Max(e, v.S); ...`）
   - 为什么能证明：两个分支的"谁被赋值"正好对应 Tcl 的两个方向；`PushOthers` 直接由 `BlankBroom` 传入（`ParamCanvas.cs:1487`）。

4. **结论：Alt+F1/F3 的同 wav 联动在旧版只在 setS=0 / setP=0 时发生。**
   - Tcl 原文：`proc-setParam.tcl:8438-8441` `if $changeOtherS { set diff [expr $paramU($ls,$c) - $old]; _changeOtherS $ls $c $diff }` —— 位于 8398 的 `if {$kind == "S" && $v(setS) == 0}` 块内；`8496` `if $changeOtherP { _changeOtherS $ls $c $diff }` —— 位于 8443 的 `elseif {$kind == "P" && $v(setP) == 0}` 块内；`8497` 起的 else 分支（setS≠0 且非 setP=0 路径）没有任何 `_changeOtherS` 调用。
   - C# 原文：`MainWindow.axaml.cs:4435-4440` `if (alt && !ctrl && e.Key is Key.F1 or Key.F3) { StartAltLink(...); }`；`1057-1079` `private void ApplyAltLinkDelta() { ... var delta = current - snapshot.Value; if (Math.Abs(delta) > 1e-9) { ShiftOtherRowsOfSameFile(_currentEntry, kind, delta); } ... }`（无 SetS/SetP 判定）
   - 为什么能证明：Tcl 的两个调用点被包在 setS=0/setP=0 分支里，C# 的调用无条件 → 默认配置下行为不同。

5. **结论：`_changeOtherS` 对 E<0 的行仍然平移 S/P，只跳过 E 的数值补偿。**
   - Tcl 原文：`proc-setParam.tcl:8651-8675` `for {...} { if {$i == $ls} continue; if {[array names paramU "$i,$c"] != ""} { if {[expr $paramU($i,$c) + $diff] >= 0} { set paramU($i,$c) [cut3 ...] ; if {[array names paramU "$i,$cE"] != ""} { if {$paramU($i,$cE) >= 0} { ... } } } ... }` —— 符号判断在内层，只管 E。
   - C# 原文：`MainWindow.axaml.cs:1101-1105` `// 旧版 _changeOtherS 只动 E >= 0 的行；E 为空按 0（非负）处理。 if (other.E.Value < 0) { continue; }`（在写 S/P 之前）
   - 为什么能证明：C# 的 `continue` 位置比 Tcl 的 E 符号判断"外一层"，因此整行被跳过，与 Tcl 语义相反。

6. **结论：旧版写回 oto 时不会把"本来为空"的 O/P/C 变成 0。**
   - Tcl 原文：`proc-setParam.tcl:8369-8374` `for {set c 1} {$c < 6} {incr c} { set kind [c2kind $c]; if {[array names paramS "$r,$kind"] != ""} { set paramU($r,$c) [sec2u $r $kind $paramS($r,$kind)] } }`
   - C# 原文：`ParamCanvas.cs:1176-1181` `var sMs = ToMs(values.S); entry.S = OtoValue.FromValue(sMs); entry.O = OtoValue.FromValue(ToMs(values.O) - sMs); entry.P = ...; entry.C = ...;`（无 `IsEmpty` 判断；对比 E 的 1182-1187 有 `if (!entry.E.IsEmpty)`）
   - 为什么能证明：Tcl 的写入被 `array names` 守卫，C# 无条件写 → 空字段被 `OtoValue.Zero`（"0"）填充。

---

## 2.4 proc：播放 / 显示开关 / 右键菜单 / 设置窗口 / IO（30）

### 播放 / 显示开关 / 右键菜单 / 设置窗口 / IO 设置 / 窗口跳转 审计（P4）

> 审计员：aud-p4　时间：2026-12-07
> 覆盖：30 个 proc（scope-P4.txt）+ 它们直接依赖的全局量与 bind（`v(showWave/waveh/wavehbackup/wavehmin)`、`v(setPlayRange,*)`、`v(alpha)`、`v(sampleRate)`、`v(clickPlayRangeMode/timingAdjMode)`、`<MouseWheel>`/`<Alt-MouseWheel>`/`<Shift-MouseWheel>`/`<Control-MouseWheel>`/`<Control-Shift-MouseWheel>`/`<ButtonPress-3>`/`<Control-F1..F5>`/`<Control-space>`/`<Control-Alt-p>`/`<Alt-F6/F7>`/`<F6/F7>`/`<Down/Up/j/k/s/w>`）

#### 结论统计
- ok: 7　偏差: 20　缺失: 0　不适用: 3　未验证: 0（合计 30）
- 其中 2 条"旧版有、C# 无"的功能（`setRclickMenuA` 插件菜单、`audioSettings`）按 `ALIGN-HANDOFF.md` §5「明确不做」记为**不适用**，不记为缺失。
- D 节共 24 个条目：DEV-11 / DEV-15 / DEV-20 是那 3 条**不适用**项的登记说明（无修复任务）；其余 21 条是偏差说明。条目数多于"偏差 20"的表格行数，是因为 `settings`（#21）、`toggleWave/Spec/Pow/F0`（#8-11）、`ioSettings`+`setIODevice`（#18/#20）、`clickPlayRange`（#3）各自有多条独立偏差，按"一个根因一条"拆开写。

#### A. 明细表

| # | proc / 全局量 / bind | Tcl 行 | 职责（一句话） | C# 对应（文件:方法） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `togglePlay` | 4463-4482 | 播放/停止切换（space / Ctrl+p / "5"）；播放结束由 `-command` 回调把 `v(playStatus)` 清 0 | `MainWindow.TogglePlay` (MainWindow.axaml.cs:3987)、`AudioPlayback.Toggle` (AudioPlayback.cs:22) | 偏差（DEV-01：播放自然结束后 `IsPlaying` 不复位） |
| 2 | `playFromStoE` | 4487-4499 | 播 S..E（Ctrl+space、Ctrl+Alt+p） | `MainWindow.PlayRange` (MainWindow.axaml.cs:3997) + `OnKeyDown` case Key.Space/Key.P when alt (:4547,:4551) | ok |
| 3 | `clickPlayRange` | 4505-4527 | 点击处左右最近参数之间播放（只在 `clickPlayRangeMode=1` 时） | `ParamCanvas.OnPointerPressed` (ParamCanvas.cs:1242-1265) | 偏差（DEV-24：未跳过空参数） |
| 4 | `playRange` | 4534-4569 | 区间播放；数字=Ctrl+F1..F5 的 0..6 编码，或 `playRange sKind eKind` | `MainWindow.PlayNamedRange` (MainWindow.axaml.cs:4353) + `PlayRange` (:3997) | ok |
| 5 | `setPlayRange` | 4574-4612 | 区域播放设置窗（5 组 start/end optionMenu，选择即写 `v(setPlayRange,*)`） | `PlayRangeWindow` (Views/PlayRangeWindow.axaml.cs:38)、`MainWindow.OpenPlayRange` (:2582) | 偏差（DEV-13：不持久化） |
| 6 | `timingAdjMode` | 4617-4630 | 发声时机补正模式开关 + 说明弹窗 + 强制关掉 `clickPlayRangeMode` | `MainWindow.BuildMenu` CheckItem (MainWindow.axaml.cs:364-372) | 偏差（DEV-14） |
| 7 | `clickPlayRangeMode` | 4636-4644 | 画面点击区间播放开关；`timingAdjMode=1` 时拒绝开启并弹窗 | `MainWindow.BuildMenu` CheckItem (MainWindow.axaml.cs:373-374) | 偏差（DEV-14） |
| 8 | `toggleWave` | 4649-4666 | 波形显隐：与 `waveh/wavehbackup/wavehmin` 互换、改窗高与 minsize、`Redraw wave` | `ParamCanvas.BuildContextMenu` (ParamCanvas.cs:1583-1589) + `MainWindow` (:115-121) | 偏差（DEV-08：无备份/最小高度语义） |
| 9 | `toggleSpec` | 4671-4688 | 频谱显隐（`spech/spechbackup/spechmin`，窗高 ±spech） | `ParamCanvas.BuildContextMenu` (:1590-1597) + `MainWindow` (:122-128) | 偏差（DEV-08） |
| 10 | `togglePow` | 4693-4710 | 能量显隐（`powh/powhbackup/powhmin`） | `ParamCanvas.BuildContextMenu` (:1598-1605) + `MainWindow` (:129-135) | 偏差（DEV-08） |
| 11 | `toggleF0` | 4715-4732 | F0 显隐（`f0h/f0hbackup/f0hmin`） | `ParamCanvas.BuildContextMenu` (:1606-1613) + `MainWindow` (:136-142) | 偏差（DEV-08） |
| 12 | `setRclickMenuA` | 8735-8751 | 右键"插件"子菜单（按 plugin($i,edit) 分组） | 无（`grep "rclickMenuA\|plugin(\|runPlugin" src/` **0 命中**；HANDOFF §5 插件宿主明确不做） | 不适用 |
| 13 | `setRclickMenuS` | 8756-8761 | 右键 S 无线电菜单（v(setS) 0/1） | 仅 `MainWindow.BuildMenu` setS 单选 (MainWindow.axaml.cs:342-349)；画布右键菜单无 S 级联 | 偏差（DEV-10） |
| 14 | `setRclickMenuP` | 8766-8771 | 右键 P 无线电菜单（v(setP) 0/1） | `MainWindow.BuildMenu` setP 单选 (:350-357) | 偏差（DEV-10） |
| 15 | `PopUpMenu` | 8776-8828 | 波形右键菜单：缩放 7 项 + S/P 级联 + 4 个面板勾选 + AlwaysOnTop + 透明度 + estimate/zeroCross/settings + 插件 | `ParamCanvas.BuildContextMenu` (ParamCanvas.cs:1557-1626)、`SyncContextMenu` (:1629) | 偏差（DEV-09） |
| 16 | `setPopUpMenuTable` | 8833-8877 | 参数表右键菜单：复制/粘贴/空格分隔/复制行/删除行/查找×3/改值/改别名/推定/零交叉/插件 | `TkTable.BuildContextMenu` (Ui/TkTable.cs:194-231) | 偏差（DEV-12） |
| 17 | `audioSettings` | 4947-4958 | 启动时抓取 Snack 设备名/gain/latency/buffer 到 `dev()` | 无（无音频后端；IoWindow 直接显示空列表） | 不适用 |
| 18 | `setIODevice` | 4963-4985 | 把 `dev()` 写回 Snack 设备/gain/latency/buffer | `IoWindow.OnOk/OnApply` (Views/IoWindow.axaml.cs:128,131)、`MainWindow.OpenIo` (:2600) | 偏差（DEV-19：后端部分不适用，但连持久化也没做） |
| 19 | `saveSettings` | 4990-5040 | 把 v/f0/power/startup/dev/uttTiming/genParam/estimate/pZeroCross 写成 setParam-init.tcl（含 topdir 替换、排除键、`tk_getSaveFile`） | `MainWindow.SaveSettings` (:1695)、`SettingsStore.TrySave` (Core/Settings/SettingsStore.cs:57) | 偏差（DEV-18：字段差异 + 无另存为 + 无退出自动保存） |
| 20 | `ioSettings` | 5058-5176 | Audio I/O 设置窗（每次打开刷新 `dev()`、OK/Apply/Cancel + 4 行红字说明） | `IoWindow` (Views/IoWindow.axaml:1-121 + .cs) | 偏差（DEV-19） |
| 21 | `settings` | 7423-7704 | 详细设置窗（波形/频谱/能量/F0 34 个字段 + OK/Apply/Cancel + Go） | `SettingsWindow` (SettingsWindow.axaml + .axaml.cs:95-1141) | 偏差（DEV-02..07，逐字段见 B 节） |
| 22 | `setAlphaWindow` | 10409-10424 | 透明度窗（0.1..1 scale，居中于主窗，topmost+toolwindow） | `AlphaWindow` (Views/AlphaWindow.axaml.cs:29)、`MainWindow.OpenAlpha` (:2606) | 偏差（DEV-21：`v(alpha)` 不持久化） |
| 23 | `_changeAlpha` | 10425-10428 | scale 回调：同时设主窗与 `.entpwindow` 的 `-alpha` | `OpenAlpha` 里的 `dialog.AlphaChanged` → `Opacity = value` (MainWindow.axaml.cs:2609-2613) | ok（C# 单窗，"同时对两个窗"不适用） |
| 24 | `makeEntParamWindow` | 9060-9090 | 创建独立的 `.entpwindow` tktable（rows/cols、colwidth 10、height 11、titlerows/titlecols、`-selectmode extended`） | 内嵌 `ParamTable`（MainWindow.axaml + Ui/TkTable.cs），无独立窗口 | 不适用（架构改为单窗内嵌） |
| 25 | `setEPWTitle` | 9037-9055 | 同时更新表窗与主窗标题；路径 >50 字符时截成 `...尾部`；脏标记 `(*)` 出现在路径两侧 | `MainWindow.SetDirty` (MainWindow.axaml.cs:3840-3846)（单窗，仅主窗标题） | 偏差（DEV-16：无 50 字符截断、脏标记位置不同） |
| 26 | `listboxScroll` | 8892-8896 | 列表滚轮：`yview scroll [expr -$d / 120] units`（1 格 = 1 行） | `TkTable.OnWheel` (Ui/TkTable.cs:289-298) | 偏差（DEV-17：3 行/格；Shift 直接 return） |
| 27 | `nextWav` | 9213-9227 | 跳到下一个 FileId 不同的行 | `MainWindow.MoveToAdjacentFileId(+1)` (:4714) | ok |
| 28 | `prevWav` | 9232-9245 | 跳到上一个 FileId 不同的行 | `MainWindow.MoveToAdjacentFileId(-1)` (:4714) | ok |
| 29 | `nextList` | 9250-9258 | 下一行（`jumpRec r $v(listC)`：列不变，只在 sndLength>0 时把 autoFocus 参数滚到视口中央） | `MainWindow.MoveRow(+1)` (:4698) → `FocusAutoFocusParam` (:4748) | ok（C# 额外把选中列改成 autoFocus 列，与 HANDOFF §4.5 一致；若严格照 `setParam` 3035 行应保持原列 —— 留给主智能体裁决） |
| 30 | `prevList` | 9263-9271 | 上一行 | `MainWindow.MoveRow(-1)` (:4698) | ok |

#### B. `settings` proc 字段 ↔ 控件 ↔ SetParamSettings ↔ 消费者 矩阵

Tcl 端逐字段来源：`proc-setParam.tcl:7444-7703`（左列波形/频谱/能量 7444-7561，右列 F0 7571-7625，OK/Apply 7666-7702）。
C# 端：控件见 `SettingsWindow.axaml`，界面→属性 `CaptureFromUi`(SettingsWindow.axaml.cs:459)，属性→模型 `SyncSettings`(:611)，模型→画布 `MainWindow.ApplySettings`(:1703)。

"读"列给出**真正的使用点**。凡"✗"即"改了没反应"。

| Tcl 字段（行） | 设置窗控件 | 写入模型 | 读取/生效点 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- |
| `v(wavColor)` 7450 | WavColorButton/Swatch (axaml:70-79) | `Appearance.WaveColor` :644 | `Canvas.WaveColor` :1734 → ParamCanvas.cs:1027 | ✔ | ok |
| `v(waveScale)` 7456 | WaveScaleBox (axaml:81) | `Waveform.Scale` :613 | `Canvas.WaveScale` :1711 → Renderer `Limit` ParamCanvas.cs:1025（0=autoscale） | ✔ | ok |
| `v(sampleRate)` 7466 | SampleRateBox (axaml:85) | **无字段** | 仅 `TryValidate` :548 与 slider 上限 :395 | ✗ | **偏差 DEV-02** |
| `v(cmap)` 7482 | CmapCombo (axaml:95) | `Spectrum.Colormap` :623 | `SpectrumOptions` :1721 → SpectrogramRenderer.cs:103/128 | ✔ | ok |
| `v(topfr)` 7488-7491 | TopFreqBox + TopFreqSlider | `Spectrum.TopFrequency` :619 | :1717 → renderer :29（clamp 100..sr/2） | ✔ | ok |
| `v(brightness)` 7496 | BrightnessBox + Slider | `Spectrum.Brightness` :621 | :1719 → renderer :89 | ✔ | ok |
| `v(contrast)` 7502 | ContrastBox + Slider | `Spectrum.Contrast` :622 | :1720 → renderer :88 | ✔ | ok |
| `v(fftlen)` 7512 | FftLenCombo (8..4096, axaml:124) | `Spectrum.FftLength` :615 | :1714 → `NormalizePowerOfTwo(…,256,4096)` :27 | ✔ | **偏差 DEV-06**（<256 被静默提到 256） |
| `v(winlen)` 7518-7521 | WinLenBox + Slider | `Spectrum.WindowLength` :616 | :1715 → :28 clamp 8..fftSize | ✔ | ok |
| `v(preemph)` 7526 | PreEmphBox (axaml:146) | `Spectrum.PreEmphasis` :620 | :1718 → renderer :30/:68 | ✔ | ok |
| `v(window)` 7532 | WindowCombo (axaml:150) | `Spectrum.Window` :618 | :1716 → `BuildWindow` :174（Hanning/Blackman/Bartlett/Rectangle/默认 Hamming 全在） | ✔ | ok |
| `v(powcolor)` 7544 | PowColorButton | `Appearance.PowerColor` :645 | `Canvas.PowerColor` :1735 | ✔ | ok |
| `power(frameLength)` 7548 | PowerFrameLengthBox | `Power.FrameSeconds` :639 | `Canvas.PowerFrameSeconds` :1738 → PowerAnalyzer.cs:39 | ✔ | ok |
| `power(preemphasis)` 7551 | PowerPreEmphBox | `Power.PreEmphasis` :641 | :1740 → PowerAnalyzer.cs:54 | ✔ | ok |
| `power(windowLength)` 7554 | PowerWinLengthBox | `Power.WindowSeconds` :640 | :1739 → PowerAnalyzer.cs:40 | ✔ | ok |
| `power(window)` 7559 | PowerWindowCombo | `Power.Window` :642 | `Canvas.PowerWindowType` :1741 → PowerAnalyzer.cs:88 | ✔ | ok |
| `v(f0color)` 7577 | F0ColorButton | `Appearance.F0Color` :646 | `Canvas.F0Color` :1736 → ParamCanvas.cs:791 | ✔ | ok |
| `f0(method)` 7583 | F0MethodCombo (ESPS/AMDF) | `F0.Method` :625 | `Canvas.F0Method` :1743 → PitchRenderer.cs:105（非 AMDF 走相关法） | ✔ | ok（模型默认值写 `pYIN` 而非 `ESPS`，仅命名差异） |
| `f0(frameLength)` 7587 | F0FrameLengthBox | `F0.FrameSeconds` :626 | :1723 → PitchRenderer.cs:102 | ✔ | ok |
| `f0(windowLength)` 7588 | F0WinLengthBox | `F0.WindowSeconds` :627 | :1724 → PitchRenderer.cs:103 | ✔ | ok |
| `f0(max)` 7589 | F0MaxBox | `F0.MaxHz` :629 | **只有 ShowMaxHz=0 时当显示回退** :1728；提取不受限 | ✔ | **偏差 DEV-03**（分析范围无消费者） |
| `f0(min)` 7590 | F0MinBox | `F0.MinHz` :628 | 同上 :1727（ShowMinHz 一旦写过就永远不再用） | ✔ | **偏差 DEV-03** |
| `f0(unit)` 7595 | F0UnitCombo (Hz/semitone) | `F0.Unit` :637 | `Canvas.F0UseSemitone` :1730 → ParamCanvas.cs:738/808/820 | ✔ | ok |
| `f0(fixShowRange)` 7599 | F0FixRangeCheck | `F0.FixRange` :633 | `Canvas.F0FixRange` :1729 → F0Display.ComputeRange | ✔ | ok |
| `f0(showMaxTone/Octave)` 7603 | F0ShowMaxTone/OctaveCombo (2..5) | 只写 `F0.ShowMaxHz` :632，**音名/八度本身不存** | 由 Hz 反推 `ToneFromFrequency` :672-675 | 部分 | **偏差 DEV-04** |
| `f0(showMinTone/Octave)` 7605 | F0ShowMinTone/OctaveCombo (2..5) | 只写 `F0.ShowMinHz` :631 | `ToneFromFrequency` :677-680 | 部分 | **偏差 DEV-04** |
| `f0(showToneLine)` 7609 | F0ShowToneLineCheck | `F0.ShowToneLines` :634 | `Canvas.F0ShowToneLines` :1731 → ParamCanvas.cs:754 | ✔ | ok |
| `v(toneLineColor)` 7613 | ToneLineColorButton (axaml:317-323) | `Appearance.ToneLineColor` :647 | `Canvas.ToneLineColor` :1742 → ParamCanvas.cs:756 | ✔ | ok |
| `f0(showTgtLine)` 7616 | F0ShowTgtLineCheck | `F0.ShowTargetLine` :635 | :1732 → ParamCanvas.cs:774 | ✔ | ok |
| `f0(tgtTone/Octave)` 7620 | F0TgtTone/OctaveCombo | 只写 `F0.TargetHz` :636，音名不存 | `FindNearestTone` 反推 :687-689；`Canvas.F0TargetHz` :1733 | 部分 | **偏差 DEV-04** |
| `v(tgtf0color)` 7622 | TgtF0ColorButton | `Appearance.TargetF0Color` :648 | `Canvas.TargetF0Color` :1737 | ✔ | ok |
| `autoSetting`(=Go) 7624 | Button "Go" (axaml:375) | `OnGo` :222-253（改属性，仍要 OK/Apply 才落库，与 Tcl `f0(*Tmp)` 语义一致） | 同上 | ✔ | ok（文案 `Run`→`Go`，P2 级） |
| `f0(checkVol)` 7603/7606 | **无控件** | — | `PlayToneTest` 硬编码 volume 0.25 :305 | ✗ | **偏差 DEV-07**（P2） |

补充：C# 独有、Tcl `settings` 里没有的字段 —— `Appearance.Theme`（全局无消费者）、`Appearance.TableFontSize/TableRowHeight`（有消费者 MainWindow.axaml.cs:1744-1745，但没有 UI）。属于 C# 自造字段，非本 proc 的偏差，仅登记。

#### C. 编码 / 状态机 / 滚轮优先级对照

##### C-1 `setPlayRange` 的 0..6 编码
- Tcl：start 菜单只有 `0..5`（0=文件头,S,O,P,C,E），end 菜单只有 `1..6`（…,6=文件末尾）。`playRange` 用 `string range … 0 0` 取**首字符**再 `c2kind`（1=S,2=O,3=P,4=C,5=E；`proc-setParam.tcl:4549-4567`、`8332-8345`）。默认值是带日文后缀的整串（`globalVar.tcl:254-263`）。
- C#：`PlayRangeWindow` 的 `StartValues=["0".."5"]`、`EndValues=["1".."6"]`（Views/PlayRangeWindow.axaml.cs:15-16），`PlayNamedRange` 的 `Point()` 把 `"0"→0、"1"→S…"6"→duration`（MainWindow.axaml.cs:4362-4372），并兼容旧默认串的首字符（PlayRangeWindow.axaml.cs:189-198）。
- 差异：Tcl 在 start 取到 `0/6`、end 取到 `0/6` 时把 kind 留空 → `start=0 / end=-1(=文件尾)`；C# 用 `"0"/"6"` 直接映射，等价。**编码一致 ✔**。

##### C-2 播放中状态 / 停止逻辑
- Tcl：`v(playStatus)` 由 `togglePlay` 置 1、由 `snd play -command` 回调在**播放自然结束**时置 0（`proc-setParam.tcl:4474-4477`）。
- C#：`AudioPlayback.IsPlaying` 只在 `Stop()` 里置 false（AudioPlayback.cs:71-75），`PlaySound` 异步结束后没有任何回调/轮询 → 状态永久为 true。见 DEV-01。

##### C-3 滚轮五种语义（Tcl `setParam.tcl:603-689` ↔ C# `ParamCanvas.OnPointerWheelChanged` :1310-1349）
| 语义 | Tcl 行 | C# 分支 | 结论 |
| --- | --- | --- | --- |
| 普通：指针在波形参数区 → prev/nextList，否则横向滚 1 unit | 603-619 | :1343-1348 → `RowStepRequested`（**任何位置**都是换行） | 偏差 DEV-22（画布外/时间轴区的横滚行为缺失） |
| Alt：prev/nextWav | 620-627 | :1333-1337 → `FileStepRequested` | ok |
| Shift：横向滚 ±1 unit | 630-636 | :1338-1342 `ScrollBy(-delta*ViewSeconds/10)`（unit≈1/10 视宽，等价） | ok |
| Ctrl：以指针为锚缩放（仅当指针在绘图区右方） | 640-648 | :1328-1332 `Zoom(up, SecondsAt(x))`（无坐标守卫） | 偏差 DEV-22（次要） |
| Ctrl+Shift：按指针所在面板改高度 ±20，且不小于 `*hmin=50` | 653-689 | :1322-1327 → `AdjustPanelHeight` :1355（最小 **20**，且从波形高度里扣） | 偏差 DEV-08 |
| 优先级 | Tk 按修饰键精确匹配（Ctrl+Shift 最具体） | Ctrl+Shift > Ctrl > Alt > Shift > 普通 | ok |

#### D. 偏差详情

##### P4-DEV-01　`togglePlay`　[P1]
- **原版语义**：播放结束由 Snack 的完成回调复位状态并改提示语。
  `proc-setParam.tcl:4474-4477` `snd play -start $start -end $end -command { set v(playStatus) 0 ; set v(msg) $t(togglePlay,stopMsg) }`；`togglePlay` 开头 `if $v(playStatus) { snd stop; set v(playStatus) 0 }`（4466-4469）。
- **C# 现状**：`AudioPlayback.Toggle`（AudioPlayback.cs:22-40）在 `PlaySound(..., SndAsync|SndNoDefault)` 返回 true 后置 `IsPlaying = true`，此后**只有 `Stop()`（:71-75）会把它置 false**；`MainWindow.TogglePlay`（MainWindow.axaml.cs:3987-3995）与状态栏文案（:3994）都读这个值。
- **差异**：`PlaySound` 是"发出去就不管"的异步播放，没有结束通知，也没有定时器/`waveOutGetPosition` 轮询。整段播完后 `IsPlaying` 仍为 true。
- **影响**：整段播完后按 space/Ctrl+P：第一次只执行 `Stop()`（无声、状态栏"stopped"），要按第二下才真正重新播放；状态栏在播完后一直显示 "playing..."。
- **修复建议**：给 `AudioPlayback` 加播放完成检测（`SndSync` 放到后台线程后回调 / 用 `waveOut` 设备查询 / 或者按 WavData 时长起一个 `DispatcherTimer` 在 `duration` 后自动 `IsPlaying=false`），并在 `TogglePlay` 里订阅该事件刷新状态栏。区间播放（`PlayRange`）同样处理。
- **验证方式**：需实机 —— 播放整段 wav（约 1s 的 sandbox-run 声库），等它自然结束，只按一次空格，观察是否立即开始播放、状态栏是否从 "playing..." 变 "stopped"。

##### P4-DEV-02　`settings` / `v(sampleRate)`　[P2]
- **原版语义**：采样率可编辑，OK/Apply 时真的下发：`proc-setParam.tcl:7466-7470`（entry 绑定 `v(sampleRate)`，validate `%P<0` 拒绝）；`7666-7690` / `7686-7690` `if {$v(sampleRate) != $v_bk(sampleRate)} { snd configure -rate $v(sampleRate) }`。并且它被 `playFromStoE`/`playRange` 用来把秒换成帧（4493-4497、4555-4566），也被 `Redraw` 的频谱分段用（7841-7842）。
- **C# 现状**：`SettingsWindow.SampleRate`（SettingsWindow.axaml.cs:22）有控件 `SampleRateBox`（.axaml:85）与输入回调（:340），但 `SyncSettings`（:611-649）里**没有任何 SampleRate 赋值**，`SetParamSettings`（Core/Settings/SetParamSettings.cs:6-30）也没有对应字段；`ApplySettings`（MainWindow.axaml.cs:1703-1747）不读它。全部播放/换算都用 `wav.SampleRate`（ParamCanvas.cs:1015、MainWindow.axaml.cs:4397）。
- **差异**：该值只影响 `TryValidate` 的 `topFrequencyLimit = SampleRate/2`（:548）和 TopFreq 滑块上限（:395），其余全部丢弃，重启后回到 44100（因为不落库）。
- **影响**：用户改采样率 → 什么都不变，且下次打开设置又变回 44100；同时"改采样率后最高频率上限"会跟着变，是个隐藏副作用。
- **修复建议**：二选一——(a) 明确不支持：把 `SampleRateBox` 设为只读/禁用并显示实际 wav 采样率；(b) 真支持：加 `SetParamSettings.Waveform.SampleRate`，在 `ApplySettings` 里通知画布改播放速率（需要重采样，工作量大）。按 HANDOFF §5，建议先做 (a) 并在控件旁标注不可用。
- **验证方式**：需实机 —— 改采样率为 22050 → OK → 重开设置看是否保留；再看 `%LOCALAPPDATA%\setParam\settings.json` 里有无该字段。

##### P4-DEV-03　`settings` / `f0(min)`、`f0(max)`（分析范围）　[P1]
- **原版语义**：`f0(min)/f0(max)` 是**提取范围**（送 Snack `-pitch … -fmin/-fmax`），与 `f0(showMin)/f0(showMax)` **显示范围**是两个独立量：
  `proc-setParam.tcl:7589-7590`（Max/Min F0 编辑 `f0(max)`/`f0(min)`）、`7603-7606`（显示范围编音名）、`7674-7677`/`7694-7697`（OK/Apply 只在 `f0(fixShowRange)` 时把音名换算成 `f0(showMin)/f0(showMax)`）。
- **C# 现状**：`SyncSettings` 把两者都存了（`F0.MinHz/MaxHz` :628-629；`F0.ShowMinHz/ShowMaxHz` :631-632）；但 `ApplySettings` 只把 **Show** 传给画布（MainWindow.axaml.cs:1727-1728，且 `ShowMinHz>0` 恒成立，因为 `SyncSettings` 每次都写）：`Canvas.F0MinHz = ShowMinHz`。画布把 `F0MinHz/F0MaxHz` 只用于 `F0Display.ComputeRange` 绘制（ParamCanvas.cs:737）。提取端 `PitchRenderer.EstimateF0Series(wav, frame, window, method)`（PitchRenderer.cs:94-113）**根本不接受 min/max 参数**，pYIN 路径更是写死 `config.fmin=32.70; config.fmax=2093.0`（PitchRenderer.cs:135-136）。
- **差异**：`f0(min)/f0(max)` 有 UI、有落库、**无消费者**；`Canvas.F0MinHz/MaxHz` 实质等于显示范围，两者在 C# 里"看起来分开、实际只有显示范围生效"。
- **影响**：用户把"Maximum F0"从 800 改成 400（例如只分析女声/男声），F0 曲线与显示范围都不变 —— 典型"改了没反应"。
- **修复建议**：给 `PitchRenderer.EstimateF0Series` / `EstimateF0` 增加 `minHz/maxHz` 参数（AMDF/自相关的搜索区间、pYIN 的 `config.fmin/fmax`），`ParamCanvas` 增加 `F0AnalysisMinHz/MaxHz` 两个字段，由 `ApplySettings` 从 `F0.MinHz/MaxHz` 赋值，并把它们纳入 `RebuildAnalysis` 的缓存 key（现有 key 只看 frame/window/method，ParamCanvas.cs:1093-1096）。
- **验证方式**：可单测（Core.Tests：给 200Hz 正弦 + `maxHz=150` 时应返回 0/无基频）+ 需实机看曲线。

##### P4-DEV-04　`settings` / `f0(showMax/Min Tone|Octave)`、`f0(tgtTone/tgtOctave)`　[P2]
- **原版语义**：音名+八度是**独立持久化的量**（`globalVar.tcl:150-153` `f0(showMinTone)…f0(showMaxOctave)`、`129-130` `f0(tgtTone/tgtOctave)`），且八度被钳在 `sv(sinScaleMin..sinScaleMax)=2..5`。
- **C# 现状**：`SyncSettings` 只写 `F0.ShowMinHz/ShowMaxHz/TargetHz`（SettingsWindow.axaml.cs:631-636），音名/八度不落库；重开窗口由 `ToneFromFrequency`（:720-734）反推音名/八度，`TargetHz` 由 `FindNearestTone`（:760-781，这里才用 2..5 钳位）。
- **差异**：① 反推是"最近音"，`ShowMaxHz=988` 会反推成 B5 ✔，但用户若手改 Hz（如 1000）音名会漂移一格；② `ToneFromFrequency` 不做 2..5 钳位，反推结果可能 <2 或 >5，而 `SelectCombo` 在列表里找不到就保持原值（:1074-1090）→ 界面显示与真实值不一致；③ 目标音八度同样反推。
- **影响**：改音名/八度后重开设置可能"跳一个音"；跨 2..5 边界时界面不显示当前实际值。
- **修复建议**：在 `F0Settings` 增加 `ShowMinTone/ShowMinOctave/ShowMaxTone/ShowMaxOctave/TargetTone/TargetOctave` 六个字段（或改存 `"B5"` 字符串），`SyncSettings`/`ApplyModelToProperties` 直接读写；反推只在旧 JSON 缺字段时作为兼容路径，并加 2..5 钳位。
- **验证方式**：可单测（`ToneFromFrequency(1000)`、`ToneFromFrequency(30)` 的边界）；实机改音名后重开窗口核对。

##### P4-DEV-05　`settings` 的 Cancel/回滚　[P2]
- **原版语义**：Cancel 用 `v_bk/power_bk/f0_bk` 全量恢复并 `Redraw all`：`proc-setParam.tcl:7657-7665`；Apply 后刷新备份 `7682-7684`。
- **C# 现状**：`CopySettings`（SettingsWindow.axaml.cs:994-1049）逐字段复制，用于备份/回滚，但**漏了 `F0.ShowMinHz` / `F0.ShowMaxHz`**（对照 `ApplyModelToProperties` :651-705 与模型 PanelSettings.cs:32-34）。
- **差异**：`CancelAndClose`（:168-173）执行 `CopySettings(_settingsBackup, Settings)` 时不会把这两个字段回滚。
- **影响**：改 F0 显示范围（最大/最小音）→ Apply → 再改一次 → Cancel：显示范围留在"上一次 Apply"的值而不是进入窗口时的值（其它字段都回滚了，只有它不对）。
- **修复建议**：在 `CopySettings` 里补 `to.F0.ShowMinHz = from.F0.ShowMinHz; to.F0.ShowMaxHz = from.F0.ShowMaxHz;`，并给这个方法加一条"模型新增字段必须同步"的单测（可用反射对比 `SetParamSettings` 的属性列表 vs `CopySettings` 覆盖集合）。
- **验证方式**：可单测（反射比较字段覆盖率）+ 实机复现步骤如上。

##### P4-DEV-06　`settings` / `v(fftlen)`　[P2]
- **原版语义**：FFT 长度选项 `8 16 32 64 128 256 512 1024 2048 4096`（`proc-setParam.tcl:7512`），Snack 按给定值工作。
- **C# 现状**：`FftLenCombo` 选项同样是 8..4096（SettingsWindow.axaml:124 起），但 `SpectrogramRenderer.Render` 用 `NormalizePowerOfTwo(options.FftLength, 256, 4096)`（SpectrogramRenderer.cs:27）。
- **差异**：设置 8/16/32/64/128 会被静默提升到 256（不是报错，也不是拒绝）。
- **影响**：想要"低延迟/宽频带模糊"效果的用户选 128 无效；显示不变。
- **修复建议**：要么把渲染下限放到 8（FFT 实现支持即可），要么把 ComboBox 选项裁到 256..4096 并在界面注明。
- **验证方式**：可单测（`NormalizePowerOfTwo(8,256,4096)==256`）。

##### P4-DEV-07　`settings` / `f0(checkVol)` 与试听音量　[P2]
- **原版语义**：`packToneList … checkVol`（`proc-setParam.tcl:7603-7606、7620-7621`）在三个音名列表旁渲染试听按钮与振幅，初值 `f0(checkVol) 4000`（`globalVar.tcl:127`）。
- **C# 现状**：`PlayToneTest`（SettingsWindow.axaml.cs:287-311）硬编码 `const double volume = 0.25;`（≈8192），没有 `f0(checkVol)` 字段/控件。
- **差异**：试听音量固定为旧版初值的 2 倍左右，且不可调、不持久化。
- **影响**：试听明显偏响；与旧版初始听感不同。
- **修复建议**：`SetParamSettings.F0` 加 `CheckVolume`（默认 4000），`PlayToneTest` 用 `volume = CheckVolume / 32768.0`；若不加 UI 至少用初值 4000。
- **验证方式**：需实机听感（或单测音量峰值）。

##### P4-DEV-08　`toggleWave` / `toggleSpec` / `togglePow` / `toggleF0`（面板显隐与高度记忆）　[P1]
- **原版语义**（四段同构，`proc-setParam.tcl:4649-4732`）：
  `if $v(showWave) { set v(waveh) $v(wavehbackup) ; set h [expr $v(winHeight)+$v(waveh)] ; set v(winHeightMin) [expr $v(winHeightMin)+$v(wavehmin)] } else { set h [expr $v(winHeight)-$v(waveh)] ; set v(winHeightMin) [expr $v(winHeightMin)-$v(wavehmin)] ; set v(wavehbackup) $v(waveh) ; set v(waveh) 0 }` 然后 `wm geometry . "$v(winWidth)x$h"` + `wm minsize` + `Redraw wave`。
  默认值与最小高度：`globalVar.tcl:44-46`（waveh 100 / wavehbackup 100 / wavehmin 50）、`77-79`（spech 0 / spechbackup 140 / spechmin 50）、`90-92`（powhmin 50 / powhbackup 100）、`140-142`（f0hmin 50 / f0hbackup 100）。
  另外 Ctrl+Shift+滚轮（`setParam.tcl:653-689`）也是"改高度并夹到 `*hmin`"，面板高度被拖拽时同样夹到 `*hmin`（`setParam.tcl:742-769`）。
- **C# 现状**：两处入口——菜单 `MainWindow.cs:115-142` 与右键 `ParamCanvas.cs:1583-1613`：
  `_menuShowSpectrum` 打开时 `SpectrumHeight = value ? DefaultSpecHeight : 0;`（ParamCanvas.cs:1593，常量 `DefaultSpecHeight=140`、`DefaultPowHeight=100`、`DefaultF0Height=100`，:24-26），关掉直接置 0，**没有 *hbackup**；`MainWindow.cs:125` 同理。波形高度不是独立量：`LayoutPanels`（MainWindow.axaml.cs:797-815）把它当"剩余高度" = `available - fixedHeight`。
  `AdjustPanelHeight`（ParamCanvas.cs:1355-1425）最小高度写死 `20`（:1382、:1400），且变高时从 `WaveHeight` 里扣（:1390-1406）。
- **差异**：① 无 `*hbackup` —— 关掉再打开，用户之前拖出来的高度丢失（回到 140/100）；② 最小高度 20 ≠ 旧版 50（`MinWaveHeight=50` 只在 `LayoutPanels` 用，其它面板没有最小值）；③ 旧版是"改窗口高度"（`wm geometry`），C# 是"压缩波形以满足固定窗口"，所以打开频谱不会让窗口变高而是波形变矮；④ 旧版 `Redraw` 里 `cHeight = waveh+spech+powh+f0h+timeh` 是画布高度 ≥ 窗口（可滚动），C# 是画布恰好等于窗口。
- **影响**：面板显隐后版面尺寸不保留、面板无法调到足够小（20px 会把图例挤坏）、打开频谱时波形被压扁而窗口不长大（与旧版观感不同）。
- **修复建议**：给 `ParamCanvas` 加 `WaveHeightBackup/SpectrumHeightBackup/PowerHeightBackup/F0HeightBackup` 四个字段（或在 `PanelSettings` 里持久化），toggle 时按旧版互换；`AdjustPanelHeight` 的下限改用 `*hmin=50`；如果要复刻"窗口变高"，在 toggle 时同步调整主窗 `Height`（`MainWindow` 里做），否则在报告/UI 里说明该差异是刻意的。
- **验证方式**：需实机 —— 右键菜单关掉频谱 → 用 Ctrl+Shift+滚轮把能量面板拉到 200px → 再打开频谱 → 看能量面板是否还是 200px（旧版是）。可加单测：`SetPanelShown` 相关的 backup 恢复逻辑。

##### P4-DEV-09　`PopUpMenu`（波形右键菜单）　[P1]
- **原版语义**（`proc-setParam.tcl:8776-8828`，菜单项按此顺序）：
  1. `Zoom` 级联：`zoom0 / zoom100 / zoom1000 / zoom5000 / zoom10000 / zoomMax / changeZoomX`（8819-8825，全部带 `$x` 锚点，`zoomX 0  $x` … `zoomX -1 $x`）；
  2. `S` 级联（`v(setS)` 0/1 无线电，8760）、`P` 级联（8769-8770）；
  3. 分隔线 + 4 个面板勾选 `showWave/showSpec/showpow/showf0`（8784-8791）；
  4. 分隔线 + `alwaysOnTop` 勾选（8793-8801，同时设 `.` 与 `.entpwindow` 的 `-topmost`）+ `setAlpha`（8802）；
  5. 分隔线 + `estimateParam`（8809，仅非插件模式）、`zeroCross`（8811）、`settings`（8812）；
  6. 非插件模式：分隔线 + `plugin` 级联（8815）。
  全部标签走 `$t()`（可本地化）。
- **C# 现状**：`ParamCanvas.BuildContextMenu`（ParamCanvas.cs:1557-1626）只有 4 个面板勾选 + 4 个缩放项（"Show Whole Waveform" / "Zoom x10/x50/x100"，`ZoomTo(0)` / `ZoomToFactor()` 且**不带锚点**）+ "Play S-E"；标签是硬编码英文常量（注释 :1556 明确说明不本地化）。
- **差异**：缺 13 项（`S` 级联、`P` 级联、Always On Top、Set Transparency、estimateParam、zeroCross、settings、plugin、zoom 1000 / 5000 / 10000 / Max / ChangeZoomX）；多出旧版右键菜单里没有的 `x10/x50/x100` 三档（旧版那是 100/1000/5000/10000）；缩放语义不同（旧版以右键位置 `$x` 为锚，C# 以视口起始为锚）。
- **影响**：右键菜单里最常用的"设置/推定/零交叉/始终置顶/透明度/放大到最大"全部要绕回主菜单；在波形中部右键放大后会跳到波形开头区域，定位丢失。
- **修复建议**：`ParamCanvas` 需要 `MainWindow` 的命令出口（已有 `CommandRequested`/`ClickPlayRangeRequested` 式事件的先例）——新增 `ContextCommandRequested(string)`，把"设置/推定/零交叉/透明度/始终置顶/ChangeZoom"转给主窗口；缩放项改成 `ZoomToFactor(f, anchorSeconds: SecondsAt(右键x))`（`Zoom` 已支持 anchor 参数，ParamCanvas.cs:295/315）；锚点用 `ContextMenu` 打开时的指针位置（`OnPointerPressed` 里记 `_contextAnchorSeconds`）。
- **验证方式**：需实机 —— 在 wav 中间某处右键 → "Zoom x1000"，看该处是否仍在指针下（旧版是）。

##### P4-DEV-10　`setRclickMenuS` / `setRclickMenuP`　[P2]
- **原版语义**：画布右键菜单里直接有 `S`/`P` 两个级联无线电（`proc-setParam.tcl:8781-8782` + `8759-8770`），改完 `RedrawParam`。
- **C# 现状**：`ParamCanvas.BuildContextMenu` 没有 S/P（ParamCanvas.cs:1557-1626）；同样的选项只存在于 `MainWindow.BuildMenu` 的 Options 分支（MainWindow.axaml.cs:342-357），切换时也只改 `Canvas.SetS/SetP`（:344、:351-353），画布勾选状态没有同步（`SyncContextMenu` 只同步 4 个 Show*，:1629-1635）。
- **差异**：右键菜单缺 S/P；且从菜单改 setS/setP 后 `_setSRelativeItem/_setSAbsoluteItem` 的勾选不会更新（`SyncSetSPChecks` 只在 Shift+L/P 路径调用，:4576-4591）。
- **影响**：右键改不了"移动 S 时其它参数跟随"这类高频开关；用快捷键改后菜单勾选与实际状态可能不一致。
- **修复建议**：把 S/P 两个 RadioMenuFlyout 加进画布右键菜单（或先加"复制到右键"的入口），并在 `SyncContextMenu` 里加 S/P 勾选同步。
- **验证方式**：需实机点击核对勾选。

##### P4-DEV-11　`setRclickMenuA`（插件菜单）　[不适用]
- 原版 `proc-setParam.tcl:8735-8751` 遍历 `plugin($i,…)` 生成 `"$seq: $name"` 菜单项。C# 无插件宿主（HANDOFF §5 明确不做）。登记为不适用，不派修复。

##### P4-DEV-12　`setPopUpMenuTable`（参数表右键菜单）　[P2]
- **原版语义**（`proc-setParam.tcl:8833-8877`）：Copy / Paste / `copyWithSpace` 级联 / sep / duplicateEntp / deleteEntp / sep / searchParam / doSearchParam 1 / doSearchParam 0 / sep / changeCell / changeAlias / estimateParam（非插件模式）/ zeroCross / sep / plugin 级联（非插件模式）。
- **C# 现状**：`TkTable.BuildContextMenu`（Ui/TkTable.cs:194-231）：Copy / Paste / `Copy & Paste` 级联 / sep / Duplicate / Delete / sep / Find / Find Again / Find Previous / sep / Change Cell / Change Aliases / Estimate / Zero-cross / sep / **Preferences**。
- **差异**：顺序与分组一致 ✔；多出 `Preferences`（旧版表右键没有 settings）；缺插件级联（不适用）；标签附带快捷键提示（旧版无），且 `T(header)` 走本地化（旧版也走 `$t()`）✔。
- **影响**：轻微（多一个入口）；无功能损失。
- **修复建议**：可保留 Preferences（提升可用性），在报告里记为"刻意增加"；若要严格对齐则移除。
- **验证方式**：需实机一项一项点。

##### P4-DEV-13　`setPlayRange`（区域播放设置）　[P2]
- **原版语义**：optionMenu 直接绑 `v(setPlayRange,$i,start/end)`（`proc-setParam.tcl:4590-4596`），选完立即生效；这两个变量在 `startup(arrayForInitFile)` 的 `v` 里（`globalVar.tcl:228`，未列入 `exclusionKeysForInitFile,v`，见 241-249）→ 随 init 文件持久化。
- **C# 现状**：`PlayRangeWindow` 只在关闭时返回 `bool changed`（Views/PlayRangeWindow.axaml.cs:141-177），`MainWindow.OpenPlayRange` 在 `ShowDialog` 为 true 时写回五个字段（MainWindow.axaml.cs:2586-2597）；`_playRangeStart/_playRangeEnd` 是 MainWindow 私有字段（:84-85），**不进 `SetParamSettings`**，`OpenPlayRange` 也不调用 `SaveSettings`。
- **差异**：不持久化（重启回默认 0/1/1/1/1 与 1/2/3/4/5）；ESC/直接关闭且未改动时虽然值没变，但"未改动"判定只比较字符串，若用户改完又改回原值则不会写回（无害）。
- **影响**：用户配置的 5 组区间在重启后全部丢失。
- **修复建议**：把 10 个值放进 `SetParamSettings`（`Editing` 或新 `PlayRange` 节），`OpenPlayRange` 后 `SettingsStore.TrySave` + 主窗口 `_settings` 回填；注意旧值形如 `"0 ファイル先頭"`，需继续按首字符兼容（`PlayRangeWindow.SelectByFirstCharacter` 已处理）。
- **验证方式**：实机改两组 → 重启 → 再打开窗口核对。

##### P4-DEV-14　`timingAdjMode` / `clickPlayRangeMode`（互斥与提示）　[P2]
- **原版语义**：`proc-setParam.tcl:4617-4630` 开启时机校正模式：弹 `$t(timingAdjMode,startMsg)` 说明、置 `v(msg)`、**并强制 `set v(clickPlayRangeMode) 0`**；关闭时弹 `doneMsg`。`4636-4644`：当 `timingAdjMode=1` 时，试图打开 `clickPlayRangeMode` 会被强制置 0 并弹 `errMsg`。
- **C# 现状**：`MainWindow.BuildMenu` 两个 CheckItem 直接改字段（:364-372、:373-374）；开 timingAdj 时会 `Canvas.ClickPlayRangeMode = false`（:370）✔，但**反向守卫没有**：先开 timingAdj 再勾 "Partial play by click" 会把两者同时置 true（:373-374 无判断），且两者都没有任何说明弹窗。
- **差异**：① 缺 `clickPlayRangeMode` 的拒绝逻辑与错误提示；② 缺两个模式的说明弹窗（旧版用它们告诉用户"点哪、干什么"）；③ 两开关同时为真时 `ParamCanvas.OnPointerPressed` 里 timingAdj 分支先 return（ParamCanvas.cs:1222-1240），点击部分播放永远不会触发 —— 表现为"勾了 Partial play by click 但点了不播"。
- **影响**：用户按旧版习惯先开校正模式再勾"点击播放"，得到的是静默失效。
- **修复建议**：在 :373-374 的 CheckItem 回调里加 `if (value && Canvas.TimingAdjustMode) { value=false; 弹 errMsg; }`，并在两个开关上补说明弹窗（文案在 `proc-text.tcl` 里可取）。
- **验证方式**：可单测（把两开关的互斥逻辑抽成方法）+ 实机。

##### P4-DEV-15　`makeEntParamWindow`　[不适用]
- 原版是独立 `.entpwindow`（`proc-setParam.tcl:9060-9090`，`wm protocol … WM_DELETE_WINDOW Exit`、`-selectmode extended`、`-titlerows 1 -titlecols 1`、`0 列宽 14`、active 单元格底色 `#A0A0A0`）。C# 改为单窗口内嵌 `TkTable`。架构性差异，登记不适用（表格行为由 TkTable 审计员覆盖）。

##### P4-DEV-16　`setEPWTitle`（标题格式）　[P2]
- **原版语义**：`proc-setParam.tcl:9037-9055`：`maxlen 50`，超过就取尾部 50 字符并加 `...`（9045-9052）；**同时**设两个标题 —— 表窗 `wm title .entpwindow "$t(setEPWTitle) - $edit $fname $edit"`（9053，`t(setEPWTitle)` = "Voice Configuration Paramer List"，`proc-text.tcl:402`）、主窗 `wm title . "$sv(appname) $sv(version) - $edit $fname $edit"`（9054，即 `setParam 4.0-b170506 - (*) 路径 (*)`），`$edit` 是 `"(*)"` 或 `""`（脏标记两侧各出现一次）。
- **C# 现状**：`SetDirty`（MainWindow.axaml.cs:3840-3846）：`$"setParam 4.0-b170506 - {path}{(dirty?" *":"")}"`。主窗前缀与旧版一致 ✔；表窗标题无对应（单窗架构，`makeEntParamWindow` 已不适用）。
- **差异**：① 无 50 字符截断（超长路径会撑爆标题/被系统省略，看不到文件名尾部）；② 脏标记是尾部 ` *` 而不是两侧 `(*)`。
- **影响**：长路径时标题不可读；脏标记位置与旧版不同（用户习惯"两侧星号"）。
- **修复建议**：`SetDirty` 里加截断（保留尾部 50 字符 + 前导 `...`），脏标记改成 `(*)` 复制到两侧。
- **验证方式**：可单测（截断函数）+ 实机改一个超长路径声库。

##### P4-DEV-17　`listboxScroll`（表格滚轮）　[P2]
- **原版语义**：`proc-setParam.tcl:8892-8896` `$w yview scroll [expr -$d / 120] units` —— Windows 一格 `%D=±120`，即 **1 行/格**（向上滚为负→上移）。绑定见 `setParam.tcl:858 bind Table <MouseWheel> {+listboxScroll $entpwindow.t %D}`。
- **C# 现状**：`TkTable.OnWheel`（Ui/TkTable.cs:289-298）：`SetFirstRow(_firstRow - (int)Math.Round(e.Delta.Y * 3))` → **3 行/格**；并且 `if ((mod & Shift) != 0) return;` 直接放弃（旧版 Shift 时 Table 的 MouseWheel 仍会执行一次，见下）。
- **差异**：滚动速度 3 倍；Shift+滚轮在表格上**完全不滚**。旧版 `setParam.tcl:858` 只绑了 `Table <MouseWheel>`、`630-636` 另绑了 `. <Shift-MouseWheel>`，Tk 在 widget 绑定命中后仍会继续走 toplevel 绑定，因此 Shift+滚轮很可能既滚 1 行又被横滚一次 —— **这一点我未逐条验证 Tk 的 bindtags 解析顺序，标为未验证**；但"3 行/格"与"Shift 直接 return"是可确证的确定差异。
- **影响**：多行声库上翻页过快、易跳行；Shift+滚轮意外失效。
- **修复建议**：`e.Delta.Y * 1`；Shift 分支不要 return（或在 Shift 时横滚列，更贴近"表格横滚"的直觉，但需另开条目）。
- **验证方式**：需实机（5 行/50 行两套用例）。

##### P4-DEV-18　`saveSettings`（持久化模型差异）　[P1]
- **原版语义**：`proc-setParam.tcl:4990-5040` 把 `startup(arrayForInitFile) = {v f0 power startup dev uttTiming genParam estimate pZeroCross}`（`globalVar.tcl:228`）整份写成 Tcl 脚本；仅排除少数键（`globalVar.tcl:241-251`：`paramChanged msg ext sndLength recList …`、`power(fid)`、`f0(fid)`、`extractedMin/Max`）。行为要点：① 无参调用时弹 `tk_getSaveFile`（4995-4997，`Save Current Configurations to Initialisation File`）；② `topdir` 前缀替换成 `_SETPARAM_TOPDIR_` 便于搬机器（5015-5017）；③ 特殊跳过 `v(plugin,…)/rec/tempo/tempoMSec/playMetroStatus/clickWav`（5020-5030）；④ `Exit` 时若 `v(autoSaveInitFile)` 则自动保存（`8720-8724`）。
- **C# 现状**：`SettingsStore.TrySave`（Core/Settings/SettingsStore.cs:57-86）把 `SetParamSettings`（SetParamSettings.cs:6-30）序列化成 `%LOCALAPPDATA%\setParam\settings.json`；`MainWindow.SaveSettings`（:1695-1701）**直接覆盖默认路径、不弹文件选择框**；只有 `LoadInitialisationFile`（:1667）能读任意 JSON；`OnClosing`（:3856-3874）保存的只是 oto，不保存 settings。
- **差异（settings.json 缺的旧版 `v()` 项）**：`sampleRate`、`alpha`、`showWave/showSpec/showpow/showf0`、`waveh/spech/powh/f0h`(+backup/min)、`setS`、`setP`、`minusO`、`blankBroom`、`cutBlank`、`timingAdjMode`、`clickPlayRangeMode`、`alwaysOnTop`、`setPlayRange,*,*`、`timeUnit`、`bpm`、`bpmOffset`、`autoSaveInitFile`、`wavepps/zoom 档`；已有的对应项：`dirHistory/pDirHistory`→`RecentFolders/RecentParentFolders` ✔、`autoFocus`→独立 `autoFocus.txt`（MainWindow.axaml.cs:2441-2460）✔。另有 `topdir` 占位语义、`tk_getSaveFile` 另存、退出自动保存三项机制差异。
- **影响**：重启后"面板显隐与高度、S/P 模式、区域播放、透明度、窗口置顶、BPM、点击播放模式"全部回默认；`File → Save Current Configurations to Initialisation File` 实际是"静默覆盖 settings.json"，与菜单文案不符（HANDOFF §3.2 已记为已知偏差，本报告补充字段清单）。
- **修复建议**：按优先级补字段（P1：`Editing.SetS/SetP/BlankBroom/AllowNegativeO/IntegerMilliseconds`、`Appearance.Alpha/AlwaysOnTop`、`Panel.Show*/Heights`、`PlayRange.*`、`Appearance.TimeUnit/Bpm/BpmOffset`），并在 `Exit`/`OnClosing` 里自动 `TrySave`（对应 `v(autoSaveInitFile)=1` 的默认行为）；"另存为"另开工单。
- **验证方式**：可单测（`SettingsStoreTests` 已有 round-trip 用例，扩展字段后加断言）+ 实机重启核对。

##### P4-DEV-19　`ioSettings` / `setIODevice`（Audio I/O）　[P2]
- **原版语义**：`proc-setParam.tcl:5067-5071` 每次打开都刷新 `dev()` 的 ingain/outgain/latency/sndBuffer/bgmBuffer；OK/Apply → `setIODevice`（4963-4985）真正 `selectInput/selectOutput/record_gain/play_gain/playLatency/configure -buffersize`；Cancel 恢复 `dev_bk` 后再 `setIODevice`；`dev` 在 init 文件里（`globalVar.tcl:228`）→ 设备与增益持久化。
- **C# 现状**：`MainWindow.OpenIo`（:2600-2604）`new IoWindow()` **无参**（views/IoWindow.axaml.cs:23-26 走默认构造 → 设备列表为空数组、增益默认 "0"），`ShowDialog` 返回值被丢弃；`IoWindow.axaml:110-117` 已明确标注 `* No audio device list is available in this build (audio backend not implemented).`（这是好的做法）。
- **差异**：对话框可编辑但值既不下发（无后端，不适用）也不持久化（`dev()` 在旧版是存盘的）；关窗后输入全部丢失。
- **影响**：用户可能会以为设置被记住了（下次打开回到 0 / 空设备）。
- **修复建议**：把 `dev(...)` 7 个值放进 `SetParamSettings`（新 `AudioIo` 节）并让 OK/Apply 至少落库（渲染为"仅记录，不生效"），或者在窗口标题/OK 按钮旁直接写"Not applied in this build"；`OpenIo` 传入已存的值。
- **验证方式**：需实机（改值→OK→重开）。

##### P4-DEV-20　`audioSettings`　[不适用]
- 原版启动时抓 Snack 设备（`proc-setParam.tcl:4947-4958`，`setParam.tcl:216` 调用）。C# 无音频后端（HANDOFF §5），登记不适用。

##### P4-DEV-21　`setAlphaWindow` / `v(alpha)`　[P2]
- **原版语义**：`proc-setParam.tcl:10409-10428`：scale 直接绑 `v(alpha)`，`_changeAlpha` 实时改两个窗的 `-alpha`；`v(alpha)` 在 init 文件里（`globalVar.tcl:51` + 228）。
- **C# 现状**：`AlphaWindow`（Views/AlphaWindow.axaml.cs:29-137）返回值语义与位置公式都对（:82-101 复刻 `(w+x)/2,(h+y)/2`），`MainWindow.OpenAlpha`（:2606-2615）把 `_alpha` 写回 `Opacity`；但 `_alpha` 是私有字段（:86），不进 `SetParamSettings`。
- **差异**：透明度不持久化（重启回 1.0）；返回值 `changed` 也没被使用（:2614 忽略返回值）。
- **影响**：每次启动都要重设透明度。
- **修复建议**：`AppearanceSettings` 加 `Alpha`（默认 1.0），启动 `ApplySettings` 里赋 `Opacity`，`OpenAlpha` 里 `TrySave`。
- **验证方式**：实机重启核对。

##### P4-DEV-22　滚轮细节（普通/Ctrl）　[P2]
- **原版语义**：`setParam.tcl:603-619`：指针 Y 在参数区（`recinfo` 高度 < y < recinfo+cHeight-timeh）→ prev/nextList；**否则横向滚 1 unit**。`640-648`：Ctrl+滚轮只在 `%x > 波形右边界` 时缩放。
- **C# 现状**：`ParamCanvas.OnPointerWheelChanged`（ParamCanvas.cs:1343-1348）任何位置都 `RowStepRequested`；:1328-1332 Ctrl 分支无坐标守卫。
- **差异**：时间轴/面板标题区滚轮不再横滚（只能用 Shift）；Ctrl 在左侧 Y 轴区也会缩放。
- **影响**：习惯"在时间轴上滚滚轮横移"的用户操作失效（不致命，Shift 仍可）。
- **修复建议**：在 :1343 分支里判断 `position.Y` 是否落在 `TotalHeight` 的绘制区内（已有 `PanelAt`），否则 `ScrollBy`。
- **验证方式**：需实机。

##### P4-DEV-23　BPM / 时间轴（`v(timeUnit)` / `v(bpm)` / `v(bpmOffset)`）　[P2]
- **原版语义**：时间轴单位与 BPM 是持久量 —— `globalVar.tcl:183-187` `set v(timeUnit) "Sec."` / `set v(bpm) 120` / `set v(bpmTmp)` / `set v(bpmOffset) 0` / `set v(bpmOffsetTmp)`，且都不在 `exclusionKeysForInitFile,v`（241-249）里 → 随 init 文件保存（`saveSettings` 只额外跳过 `v(tempo)/v(tempoMSec)`，那是节拍器/试听速度，不是 `v(bpm)`，见 `proc-setParam.tcl:5020-5030`）。
- **C# 现状**：`MainWindow.OpenBpm`（:2562-2580）**每次都 `new BpmWindow("Sec.","120","0","120","0")`**（写死默认），确认后只写 `Canvas.Bpm/BpmOffsetSeconds/TimeAxisBars`；`Canvas.Bpm=120`、`TimeAxisBars=false` 是属性默认值（ParamCanvas.cs:165-167），都不落库；`Show → Time Axis` 的 `RadioItem("Second", true, …)`（:316）也是写死选中 Second，与 `Canvas.TimeAxisBars` 不同步。
- **差异**：① 打开 BPM 窗看不到当前 BPM（永远 120/偏移 0）；② 关闭重开程序 BPM 与时间轴模式丢失；③ 用菜单切到 `Musical Bar` 后再打开 BPM 窗、再取消，`Second` 单选不会回弹（勾选状态与实际 `TimeAxisBars` 可能不一致）。
- **影响**：改 BPM 后重启失效；BPM 窗显示值与实际不符。
- **修复建议**：`AppearanceSettings` 加 `TimeUnit`、`Bpm`、`BpmOffsetSeconds`；`OpenBpm` 用当前值构造并在确认后 `TrySave`；`Time Axis` 两个 RadioItem 用当前值初始化，切换时回写。
- **验证方式**：可单测（round-trip）+ 实机。

##### P4-DEV-24　`clickPlayRange`（空参数处理）　[P2]
- **原版语义**：`proc-setParam.tcl:4514-4525` 只用 `[array names paramS "$v(listSeq),$kind"]` 存在的参数参与"左右最近"计算。
- **C# 现状**：`ParamCanvas.OnPointerPressed`（:1244-1258）对 `values.S/O/P/C/E` 全部参与，而 `ReadValues`（:1151-1165）对空字段（`OtoValue.IsEmpty`）返回 `o = s` 之类的推导值，不跳过。
- **差异**：当某参数为空（如新行没有 O/P）时，候选集里多出与 S 重合的点，可能把"左边界"选成 S 之外的错误点（多数情况无害，因为重合点距离相同）。
- **影响**：极少数 oto 行上点击播放的区间与旧版不同（偏短）。
- **修复建议**：`ReadValues` 或调用处按 `entry.X.IsEmpty` 过滤（`HitTestParam` 已经这么做了，:1687-1692，可复用同样的 present 判定）。
- **验证方式**：可单测（构造 O/P 为空的条目，比较选出的区间）。

#### E. 自证区

1. **结论：播放自然结束后 C# 的播放状态不复位（DEV-01）**
   - Tcl 原文：`proc-setParam.tcl:4474-4477`
     `snd play -start $start -end $end -command {` / `set v(playStatus) 0       ;# 再生終了したときの処理` / `set v(msg) $t(togglePlay,stopMsg)`
   - C# 原文：`AudioPlayback.cs:22-39`
     `if (IsPlaying) { Stop(); return; }` … `if (PlaySound(path, IntPtr.Zero, SndFilename | SndAsync | SndNoDefault)) { _currentPath = path; IsPlaying = true; }`；全文只有 `Stop()` 里 `IsPlaying = false`（:74），`grep IsPlaying src/SetParam.App` 共 8 处，无任何结束回调/定时器。
   - 为什么这能证明：旧版把"结束"这个事件显式转成状态复位；C# 用一次性异步 API 后没有再产生"结束"信号，`IsPlaying` 因此只能由用户手动 Stop 清除 —— `TogglePlay` 的第一下必然走 Stop 分支。

2. **结论：`v(sampleRate)` 在 C# 是"有 UI、有校验、无字段、无消费者"（DEV-02）**
   - Tcl 原文：`proc-setParam.tcl:7668-7670`
     `if {$v(sampleRate) != $v_bk(sampleRate)} {` / `snd configure -rate $v(sampleRate)`
   - C# 原文：`SettingsWindow.axaml.cs:340` `AttachNumber(SampleRateBox, integer: true, min: 0, max: null, v => SampleRate = (int)v);`；`SettingsWindow.axaml.cs:611-649`（`SyncSettings` 全体）与 `Core/Settings/SetParamSettings.cs:6-30`（模型全体）中都不出现 `SampleRate`；`MainWindow.axaml.cs:1703-1747`（`ApplySettings`）也不读它。
   - 为什么这能证明：模型里没有承载字段 + 提交函数不写 + 应用函数不读，三者缺一即"改了没反应"；这里三者全缺，只剩 `TryValidate`(:548) 的副作用。

3. **结论：F0 分析范围（`f0(min)/f0(max)`）与显示范围在 C# 里字段分开、但只有显示范围有消费者（DEV-03）**
   - Tcl 原文：`proc-setParam.tcl:7589-7590` 编辑 `f0(max)`/`f0(min)`；`7694-7697` `if $f0(fixShowRange) { set f0(showMin) [tone2freq …] ; set f0(showMax) [tone2freq …] }` —— 两个量分别赋值，用途不同。
   - C# 原文：`MainWindow.axaml.cs:1727-1728`
     `Canvas.F0MinHz = _settings.F0.ShowMinHz > 0 ? _settings.F0.ShowMinHz : _settings.F0.MinHz;` / `Canvas.F0MaxHz = _settings.F0.ShowMaxHz > 0 ? … : _settings.F0.MaxHz;`
     而 `PitchRenderer.cs:94-98` 的签名 `EstimateF0Series(WavData wav, double frameSeconds, double windowSeconds, string method)` 不含频率范围；`PitchRenderer.cs:135-136` pYIN 分支写死 `config.fmin = 32.70; config.fmax = 2093.0;`。
   - 为什么这能证明：`SyncSettings` 每次都写 `ShowMinHz/ShowMaxHz`（SettingsWindow.axaml.cs:631-632），所以 1727-1728 的三元永远走第一个分支，`F0.MinHz/MaxHz` 永不到达画布；提取函数连参数都没有 —— 分析范围不可能生效。

4. **结论：面板显隐不记忆高度（`*hbackup`/`*hmin` 无对应）（DEV-08）**
   - Tcl 原文：`proc-setParam.tcl:4701-4705`（togglePow 分支）
     `set h [expr $v(winHeight) - $v(powh)]` / `set v(powhbackup) $v(powh)` / `set v(powh) 0`，配合 `globalVar.tcl:91-92` `set v(powhmin) 50` / `set v(powhbackup) 100`。
   - C# 原文：`ParamCanvas.cs:1598-1605`
     `_menuShowPower = AddToggle("Show Power", ShowPower, value => { ShowPower = value; PowerHeight = value ? DefaultPowHeight : 0; … });`（`DefaultPowHeight = 100`，ParamCanvas.cs:25）；`ParamCanvas.cs:1382` `var next = Math.Max(20, current + delta);`
   - 为什么这能证明：C# 只有"默认值"和"0"两个状态，没有备份字段；`grep "Backup" src/SetParam.App/Ui/ParamCanvas.cs` 无命中 → 关掉再打开必然回 100/140，用户拖出的高度丢失；最小高度 20 也与 `*hmin=50` 不符。

5. **结论：`saveSettings` 的持久化面远小于旧版（DEV-18）**
   - Tcl 原文：`globalVar.tcl:228` `set startup(arrayForInitFile) {v f0 power startup dev uttTiming genParam estimate pZeroCross}`，且 `241-249` 的 `exclusionKeysForInitFile,v` 只排除了 `paramChanged msg ext sndLength recList recLab recSeq typeList typeLab typeSeq listSeq listC dirHistory pDirHistory labAlias recStatus playStatus …` —— `showWave/waveh*/setS/setP/alpha/sampleRate/setPlayRange,*/clickPlayRangeMode/timingAdjMode/alwaysOnTop` **都在保存范围内**。
   - C# 原文：`SetParamSettings.cs:11-29` 只有 `Encoding/Editing/Appearance/Waveform/Spectrum/F0/Power + 两个 RecentFolders`；`AppearanceSettings.cs:15-40`、`EditingSettings.cs:6-13`、`PanelSettings.cs:4-41` 全字段清单里没有上面列的任何一项；`MainWindow.axaml.cs:3856-3874`（`OnClosing`）与 `ConfirmExitAsync`(:3876) 不调用 `SettingsStore.TrySave`。
   - 为什么这能证明：字段清单逐项比对即可（B 节表格与 DEV-18 清单就是从这两份清单交叉得出的），且"退出时不保存"由 `OnClosing` 全文可证 —— 因此这些状态在重启后必然回默认值。

#### F. 附：范围内引用到的其它 proc（不计入 30 条）

| proc | Tcl 行 | 职责 | C# 对应 | 结论 |
| --- | --- | --- | --- | --- |
| `Exit` | 8682-8727 | 脏数据确认（普通模式 4 选项、插件模式 3 选项）→ `saveSysIniFile` → `stopAutoBackup` → `if $v(autoSaveInitFile) saveSettings $startup(initFile)` → `destroy .; exit` | `MainWindow.OnClosing` (:3856)、`ConfirmExitAsync` (:3876)、`AskUnsavedChangesAsync` (:3920) | 偏差 P2：选项语义（保存/另存/不保存/取消）已对齐 ✔，但缺 `autoSaveInitFile` 的自动保存与 `stopAutoBackup`（备份文件清理） |
| `Version` | 8882-8886 | `tk_messageBox` 显示 `"$sv(appname) version $sv(version)"` | `MainWindow.ShowVersion` (:3784-3816) | ok（多显示 C# 构建号与构建时间，属刻意增强） |
| `isExist` | 5045-5053 | 防二重启动（存在则 raise+focus） | 各 Window 用 `ShowDialog`（模态，天然单实例）；`OpenSettings`(:1749)、`OpenIo`(:2600)、`OpenAlpha`(:2606)、`OpenBpm`(:2562)、`OpenPlayRange`(:2582) 均为模态 | ok |

---

## 2.5 proc：Estimate 参数自动推定（14）

### 算法区（Estimate 参数自动推定 / F0·功率导出 / 进度窗 / 试听）审计

> 审计员：aud-p5　时间：2026-12-07
> 覆盖：14 个 proc（`scope-P5.txt` + `saveF0File` 1583-1644、`savePowerFile` 1645-1698、`playSin` 3011-3029）
> 事实来源：`.audit\tcl-utf8\proc-setParam.tcl`（行号与原文一致）、`src\SetParam.App\**`、`src\SetParam.Core\**`、`src\SetParam.Core.Tests\**`

#### 结论统计
- ok: 4　偏差: 7　缺失: 3　不适用: 0　未验证: 0（另有 1 条前提性 `未验证` 见 DEV-11）

补充说明（不算偏差，但影响判读）：
- **BUG-37 复核：`sec2samp` 返回的是“帧数”不是“采样数”**（`proc-setParam.tcl:8901-8910`：`int(double($sec) / $length)`，`$length` 传的是 `estimate(frameLength)`），UI 上 `(sample)` 的单位标签是旧版原文如此，**不是新 bug**。C# 侧 `EstimateParamWindow.axaml.cs:727-747 Sec2Samp` 与 `ParamEstimator.cs:82-83` 同样按“帧”解释，一致。
- `isDouble` 的边角：Tcl `string is double` 还接受 `0x1F` 这类整数前缀写法，C# 用 `double.TryParse(NumberStyles.Float)` 不接受；`Inf`/`NaN` 两边接受的拼写也不同。estimate 窗口的 14 个 entry 里只可能出现普通十进制数，故仍判 ok，仅记录。

#### A. 明细表

| # | proc / 全局量 / bind | Tcl 行 | 职责（一句话） | C# 对应（文件:方法） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `defaultEstimateParam` | 5454-5485 | Reset 按钮：把 estimate/power 的 18 个默认值写回全局 | `EstimateParamWindow.OnResetDefault` (EstimateParamWindow.axaml.cs:392-417) | ok |
| 2 | `preEstimateParam` | 5490-5683 | 逐 wav 预推定：中央 F0 → 窗长；功率统计 → uttHigh/uttKeep/uttLow/vLow | **无对应实现**（见 DEV-01） | 缺失 |
| 3 | `toggleEstimateParam` | 5684-5698 | 按 preEstimateParam 灰化 5 个固定值 entry | `EstimateParamWindow.UpdateTargetEntryState` (EstimateParamWindow.axaml.cs:595-603) | ok |
| 4 | `isDouble` | 5701-5711 | “是实数且不含空格” | `EstimateParamWindow.IsDoubleText` (EstimateParamWindow.axaml.cs:750-758) | ok |
| 5 | `estimateParam` | 5712-6018 | 推定设置窗（21 行 grid + 4 按钮） | `EstimateParamWindow` (EstimateParamWindow.axaml:1-191 + .axaml.cs:137-622)、`MainWindow.OpenEstimateParam` (MainWindow.axaml.cs:2687-2731) | 偏差 |
| 6 | `_estimateParamAll` | 6023-6050 | Apply All：覆盖确认 → 关窗 → 全表推定 → 存 oto.ini | `MainWindow.OpenEstimateParam` (MainWindow.axaml.cs:2728-2831，合并进同一方法) | 偏差 |
| 7 | `_estimateParamSel` | 6055-6071 | Apply Selected：关窗 → 仅选中行推定 → 重画 | `MainWindow.OpenEstimateParam` (MainWindow.axaml.cs:2741-2748、2824-2831) | 偏差 |
| 8 | `doEstimateParam` | 6076-6386 | 推定主体：功率→S/E→F0→C/P→O→写 paramU | `ParamEstimator.Estimate` (ParamEstimator.cs:69-264) + 调用循环 (MainWindow.axaml.cs:2780-2822) | 偏差 |
| 9 | `initProgressWindow` | 6391-6424 | 建/显示进度窗（顶层+ grab + Escape） | `ProgressWindow.Show` (ProgressWindow.axaml.cs:49-71) | 偏差 |
| 10 | `updateProgressWindow` | 6429-6439 | 更新进度 0..100 并强制刷新 | `ProgressWindow.Update` (ProgressWindow.axaml.cs:75-89) | 偏差 |
| 11 | `deleteProgressWindow` | 6444-6450 | 释放 grab 并销毁进度窗 | `ProgressWindow.Hide` (ProgressWindow.axaml.cs:92-101) | ok |
| 12 | `saveF0File` | 1583-1639 | 为目录内每个 wav 导出 `<base>.<app>-f0`（Hz 或 semitone） | **无对应实现**（见 DEV-12） | 缺失 |
| 13 | `savePowerFile` | 1645-1694 | 为目录内每个 wav 导出 `<base>.<app>-power` | **无对应实现**（见 DEV-12） | 缺失 |
| 14 | `playSin` | 3011-3025 | 详细设置里 3 个 Play：合成三角波+4 共振峰试听 | `SettingsWindow.PlayToneTest` (SettingsWindow.axaml.cs:261-311) + `AudioPlayback` (AudioPlayback.cs:58-89) | 偏差 |

判 ok 的 C# 位置说明（规则 §4 要求）：
- #1 逐个字段核对：`5457/5458/5459/5460/5463/5465/5468-5469/5471-5474/5476-5477/5478/5479/5480-5484` ↔ `EstimateParamWindow.axaml.cs:394-414`，含 `UttLengthSamples=Sec2Samp(0.05,0.002)=25`、`SilLengthSamples=Sec2Samp(0.01,0.002)=5`；且**故意不重置 `estimate(preEstimateParam)`**（Tcl 5454-5485 也没有），C# 同样不动 `PreEstimateParam`（`:392-417` 内无该字段）。
- #3 集合完全一致：Tcl `5695 foreach w2 {ewlSec ehi ekp elw emvSec}` ↔ C# `:598-602`（WindowLength/UttHigh/UttKeep/UttLow/VLow），方向也一致（`mode=1` → disabled；C# `enabled = PreEstimateParam == 0`）。
- #4 关键点：Tcl 用 `regexp { } $str` 排除空格，C# 用 `text.Trim().Length != text.Length` 达到同一目的（`NumberStyles.Float` 默认允许首尾空白，若不加这条会把 `" 1"` 放进来）。
- #11 Tcl `grab release` + `destroy` ↔ C# `Current=null; window.Close()`（`ProgressWindow.axaml.cs:94-100`），且 `Update/Show` 都以 `Current` 的存在为前置判断，等价于 `isExist $prgWindow`。

#### D. 偏差详情

##### A-proc-P5-DEV-01　`preEstimateParam`　[P1]　缺失
- **原版语义**：`doEstimateParam` 在每行功率抽取前，若 `estimate(preEstimateParam)` 为 1 就调用它，用“本 wav 自身”的统计量改写 5 个全局阈值并改写功率/F0 窗长：
  - 中央 F0（`5520-5544`）→ `power(windowLength) = f0(windowLength) = cut3(2.5 / f0cnt)`，`f0cnt<=0` 时两者都取 0.02（`5561-5567`）；
  - 中央平均/最大/最小功率（`5582-5601`）→ `power(uttHigh) = cut3((pwCnt + pwLeft)/2)`（`5619-5621`，仅当 `pwCnt > pwLeft`）、`power(uttKeep) = cut3((pwCntMax - pwCntMin) * 4)`（`5624-5626`）；
  - 左端平均功率 → `power(uttLow) = cut3(0.9*pwLeft + 0.1*power(uttHigh))`（`5629`，无任何前置条件，**每次覆盖**）；
  - `power(vLow) = cut3(pwCnt * 4/5)`（`5632-5636`；若给了滤波后的 wav 则改用 `5637-5670` 那条路径，并以 `pwNow < 20` 提前截断）。
- **C# 现状**：全库没有任何 pre-estimate 实现。`grep -i "preestimate"` 只命中 UI（`EstimateParamWindow.axaml:50-54`、`EstimateParamWindow.axaml.cs:108/179/242/327/342-359/597/808`）。`MainWindow.OpenEstimateParam` 直接把这些值当成用户常量喂给推定器：`ParamEstimateOptions` 里 `UttHighDb/UttLowDb/UttKeepDb/VLowDb/WindowSeconds` 全部来自对话框字符串（`MainWindow.axaml.cs:2755-2775`），推定循环里没有任何按 wav 重算（`:2780-2822`）；`ParamEstimator` 也不持有“可被改写”的阈值状态（`ParamEstimator.cs:69-264` 全为 `init`-only options）。
- **差异**：勾选 “Automatically Set Each Parameters”（默认就是打开，`EstimateParamWindow.axaml.cs:109`）在 C# 里**完全没有效果**；UI 上它只做了一件事——把 5 个 entry 变灰（`:595-603`）。旧版是“默认打开 → 每个 wav 自己算阈值”。
- **影响**：对音量/音高差异大的声库，旧版能自动贴住每行的发声段，C# 用固定 28/28/5/40 dB + 0.01 s 窗。实际现象：录得偏轻的行 S 被推到很后面、E 偏左、C/P 全落在同一个位置；录得偏响的行整行被当成发声（S≈0）。这是“推定结果看起来不对”的第一嫌疑。
- **修复建议**：在 `SetParam.Core\Dsp` 新增 `ParamPreEstimator`（对应 5490-5683 两段功率统计 + F0 中央值），`ParamEstimator.Estimate` 在算功率**之前**按 `options.PreEstimate` 改写 `uttHigh/uttLow/uttKeep/vLow/windowLength`（内部改成可变量，不要动公开 init-only 契约，可加一个内部 `ResolvedThresholds` 结构）；`MainWindow` 把 `dialog.PreEstimateParam` 传进 options。注意 HPF/LPF 命中时旧版用**滤波后**的 wav 求 `vLow`（`5632-5670`），这条分支必须一起做，否则 vLow 与 P 的口径不一致。
- **验证方式**：可单测——构造“轻声段 200Hz + 响母音段 2kHz”的 wav，断言 `PreEstimate` 打开时 `UttHigh` 落在两段功率之间且 `VLow` 高于轻声段；实机——同一 CV 声库开/关该复选框，S/E/C 应有明显变化（旧版截图对照 `docs/screenshots/`）。

##### A-proc-P5-DEV-02　`doEstimateParam`　[P1]　`estimate(S/E/C/P/O)` 开关只门控“写回”，不门控“计算基准”
- **原版语义**：5 个开关不只决定 `paramU` 要不要写（`6365-6370`），还决定后续推导**拿哪个 S/P 当基准**：
  - S 关闭时 `paramS($i,S)` 保持 oto 里的旧值，且 `6189` 的 `if $estimate(S)` 让搜索整段跳过；
  - E 的赋值被 `if {$paramS($i,S) < $tm}` 夹住（`6252-6256`），比的是**旧 S**；
  - C/P/O 的起点都取自 `paramS($i,S)`、`paramS($i,P)`：`6271-6272`（votInit）、`6284`、`6292-6295`、`6301`、`6336-6339`、`6353`、`6357`。
- **C# 现状**：`ParamEstimator.Estimate` 无条件把 S 从头算到底（`ParamEstimator.cs:92-121`），E/C/P/O 也全部基于这个“新算出来的 s”（`:176` `e = s < candidate ? candidate : s`、`:188` `startFrame = Round(s/frame)`、`:209` `consonant = Math.Max(cTime, s+minC)`、`:241` `preUtterance = pTime <= consonant ? …`、`:251`/`:258` O 也用新 s）。开关只在 `MainWindow.axaml.cs:2796-2819` 决定要不要写 `entry.S/E/C/P/O`。
- **差异**：`estimate(S)=0`（“Left Blank 不推定”，是很常用的组合）时，C# 用**重算的 S** 去定位 vot、算 C、算 P 的偏移量，最后写回的是 `P_new - S_old`；旧版是 `P_found_from_S_old - S_old`。同理 `estimate(P)=0 & estimate(O)=1` 时旧版 O 用 oto 里的旧 P（`6354` 的 `[array names paramS "$i,P"]`），C# 用新算的 P（`ParamEstimator.cs:251`）。
- **影响**：用户只勾“Consonant”（或去掉 Left Blank）时，C/P/O 的数值整体偏移，偏移量正好是“旧 S”和“新 S”之差；对静音前导长的 wav 可能有几十毫秒。
- **修复建议**：给 `ParamEstimator.Estimate` 的入参加“已有参数（S/P 秒值）+ 各开关”，把 `6174-6349` 的每个 `if $estimate(X)` 显式搬进 C#（包括 S 关闭时 `s` 取传入值、E 比较用该值）；`MainWindow` 传 `entry.S.Value/1000`、`entry.P.Value/1000`。
- **验证方式**：可单测——同一 wav 用 `EstimateS=0` 且传入不同“旧 S”，断言 P/C 随旧 S 平移（旧版公式）；实机——取消 Left Blank 后对比旧版数值。

##### A-proc-P5-DEV-03　`doEstimateParam`（HPF/LPF + ovlPattern 表）　[P1]　资源根本没加载 → HPF/LPF 永不生效，O 落入“无 Tcl 对应”的启发式
- **原版语义**：
  - `6083` `set ovlPattern [readOvlPattern "$topdir/estimate-ovlPattern.txt"]`；`6125-6132` 命中 LPF 用 `./tools/lpf-4000-31.txt`、命中 HPF 用 `./tools/hpf-2500-31.txt`，`6144` 用 `sox … fir <coef>` 生成 `estimate(tmpWav)`；`6304-6316` 读回滤波 wav 重算功率用于 P。
  - `6352-6363`：`O = S`；只有 fid **前缀**命中 ovlPattern 表时才 `O = (P-S)*estimate(ovl) + S`。
- **C# 现状**：
  - 代码层面已实现（`EstimateResources`/`FirFilter`/`EstimatePowerFilters`/`OverlapPatternMatcher`，`MainWindow.axaml.cs:2754/2769-2774`，`ParamEstimator.cs:213-232/249-252`），**但数据永远加载不到**：`EstimateResources.Load(AppContext.BaseDirectory)`（`MainWindow.axaml.cs:2754`）在**程序根目录**顶层找 `hpf-*.txt`/`lpf-*.txt`（`EstimateResources.cs:51-52`、`:84 SearchOption.TopDirectoryOnly`）和 `estimate-ovlPattern.txt`（`:54-56`），而这三个文件只存在于旧版目录：实测 `G:\Coding\newsetparam\ref-b170506\setParam-english-4.0-b170506\tools\hpf-2500-31.txt`（729B）、`…\tools\lpf-4000-31.txt`（725B）、`…\estimate-ovlPattern.txt`（687B）；`SetParam.App.csproj:48-54` 只复制 5 个 exe，`src\**\bin` 下无任何 `.txt` 资源。
  - 于是 `coefficients` 恒为 `[]` → `ParamEstimator.cs:222` 的条件不成立 → 滤波分支死；`OverlapPatterns` 恒为 `null` → 走 `:253-260` 的兜底。
  - 兜底 `IsConsonantStart`（`ParamEstimator.cs:278-297`）**在 Tcl 里没有对应物**：它以“文件名首字母不是 a/i/u/e/o/n 且是子音”就套用 `ovl` 比例。
- **差异**（两层）：
  1. HPF/LPF 在发行版里永不生效 → `estimate(hpfPattern)/estimate(lpfPattern)` 两个 entry 是死设置（和 `TEST-REPORT.md:203` §3「已知限制」第 6 条、`docs\UI-1to1-STATUS.md:185` 记录一致，但 §8.6 表格已把该功能记成“已实现”，实际只差资源）。
  2. O 的判定口径不同。旧版表（CP932，687B）内容是 `いぇ うぃ うぇ うぉ / さ行 / す ず せ ぜ そ ぞ / な行 / は行 / ふ へ ほ / ま行 / や ゆ よ / ら行 / わ を / ヴ…`——**根本没有 か行・が行・た行・だ行・ぱ行**。所以旧版对 `か`/`が`/`た` 等条目一律 `O = S`；C# 兜底却会给它们 `O = S + 40%*(P-S)`。
- **影响**：CV 声库里 か/が/た/だ 行的 O 值会被写成非 S 的值（旧版为 0 重叠），而 しゃ/りゃ/など本应命中表中的行，因表未加载而靠“首字母像子音”蒙对；`Edit` 按钮（`MainWindow.axaml.cs:2712-2727`）也恒弹 “estimate-ovlPattern.txt was not found”。
- **修复建议**：① 把三个资源文件纳入 `SetParam.App.csproj`（`Content` + `CopyToOutputDirectory/PublishDirectory`），并放进发布包的 `tools\` 与根目录，与旧版布局一致；② `EstimateResources.Load` 改为先找 `<base>\tools\`、再找 `<base>\`（旧版是 `./tools/*.txt` 与 `$topdir/estimate-ovlPattern.txt`）；③ 删除 `ParamEstimator.cs:253-260` 的 `IsConsonantStart` 兜底，改为“表为空/未命中 → `O = S`”，与 `6352-6363` 完全一致（否则表一旦缺失就静默走另一套算法，正是 §1 里点名的“按命名猜语义”类事故）。
- **验证方式**：可单测——① 断言 `EstimateResources.Load(<有 tools 子目录的目录>)` 能读到 31 个系数；② `O`：模式表为空时断言 `O == S`（新单测，现有 `ParamEstimatorTests.Estimate_OverlapPatterns_TableDrivenPrefixMatch` 只测了“给了表”的路径）；实机——发布目录里确认三个文件存在，对 `か.wav` 断言 O=0。

##### A-proc-P5-DEV-04　`_estimateParamAll`　[P1]　覆盖确认缺失
- **原版语义**：`6026-6030`：`if $v(paramChanged)` 就弹 `tk_dialog .confm`（标题 `Confirmed`、正文 `Current Parameters are Overwritten.  OK?`、按钮 OK/Cancel、**默认 Cancel**），选 Cancel 直接 `return`（什么都不做）；注意这个确认只在 All 路径上，Sel 路径没有（`6055-6071`）。
- **C# 现状**：`MainWindow.OpenEstimateParam` 从 `2728` 起就直接开工，`PushUndo()`（`2777`）→ 逐行覆盖（`2795-2819`）；全库 `grep "Overwritten|overWrite"` 只命中 `EstimateParamWindow.axaml.cs:898` 的一句注释（“由调用方在自己这边弹”），调用方并没有弹。
- **差异**：C# 有 undo 兜底，但旧版是“未修改过参数时也先问一句”（`v(paramChanged)` 为假时旧版不问——这点要注意，修复时也应只在已修改时问）。
- **影响**：误点 “Apply to All WAV Files” 会直接覆盖整表参数；虽可 Ctrl+Z 撤销，但与旧版交互契约不同，且撤销栈会被后续操作截断。
- **修复建议**：`MainWindow.OpenEstimateParam` 在 `Action == ApplyAll` 分支里、`PushUndo()` 之前，加 `if (IsDirty)` 的 `TkMessageBox` 确认（正文逐字 `Current Parameters are Overwritten.  OK?`，默认按钮 Cancel，Cancel → return）。
- **验证方式**：实机——改一个参数后点 Apply All，应弹窗；点 Cancel 后表格值不变且无 undo 入栈。

##### A-proc-P5-DEV-05　`doEstimateParam`（F0 参数来源）　[P1]　F0 算法/范围/窗长不读设置
- **原版语义**：`6262-6265` `sWork pitch -method $f0(method) -framelength $estimate(frameLength) -windowlength $f0(windowLength) -maxpitch $f0(max) -minpitch $f0(min)`；`5513-5515` 同参数。默认 `f0(method)=ESPS`、`f0(max)=800`、`f0(min)=60`、`f0(windowLength)=0.01`（`globalVar.tcl:143-147`），且 `f0(windowLength)` 会被 `preEstimateParam` 与 `power(windowLength)` 同步（`5565-5566`）。
- **C# 现状**：`ParamEstimator.cs:187` `PitchRenderer.EstimateF0Series(wav, frame, options.WindowSeconds)` —— 第三个参数传的是**功率窗长**（`power(windowLength)`），`method` 用默认值 `"pYIN"`（`PitchRenderer.cs:94-98`），`EstimateF0` 里 `fmin=80, fmax=2000` 是**硬编码常量**（`PitchRenderer.cs:344-345`），`ParamEstimateOptions` 没有任何 F0 字段（`ParamEstimator.cs:5-57`）。
- **差异**：① `method`（ESPS/pYIN/AMDF 三选一，设置里有 UI + 持久化）对推定无效；② 分析范围 80–2000Hz vs 旧版 60–800Hz：低男声基频 <80Hz 旧版判有声、C# 判 0（→ vot 找不到 → C 落到 `center`/`votPw` 边界）；高音 >800Hz 反过来；③ 窗长用的是功率窗，用户单独把 `F0.WindowSeconds` 改大时推定不跟随（默认两者都是 0.01，只有改过才暴露）。**注意**：`TEST-REPORT` BUG-19 只修了“设置里 F0 方法选项是假选项”的预览路径，推定路径仍没接线。
- **影响**：换 F0 算法/改 F0 范围后，推定结果不变；极端音域的声库 C/P 判定与旧版不同。
- **修复建议**：`ParamEstimateOptions` 增加 `F0Method/F0MinHz/F0MaxHz/F0WindowSeconds`，`MainWindow` 从 `SetParamSettings.F0` 填入；`EstimateF0Series`/`EstimateF0` 的 `fmin/fmax` 参数化；窗长缺省取 `F0.WindowSeconds`。
- **验证方式**：可单测——同一 wav、`F0MaxHz=300` 时对 440Hz 纯音断言 C 位置下移（找不到有声帧）；实机——设置里把 F0 最大改成 300 再推定。

##### A-proc-P5-DEV-06　`doEstimateParam`（公式细节）　[P2]　若干数值级差异
逐条列出（都读过两边代码）：
1. **vot 起点取整**：旧 `6272` `int($paramS($i,S)/$estimate(frameLength))`（截断）↔ C# `ParamEstimator.cs:188` `(int)Math.Round(s/frame)`。S 由浮点乘法得出时 `s/frame` 可能是 `87.999…`，截断得 87、四舍得 88 → vot/C 整体差 1 帧（0.002s）。
2. **aveP 首段的边界**：旧 `6225` 从 `center+1` 起且不夹取；C# `:137` 写成 `Math.Min(center + 1, power.Length - 1)`。当 `center == power.Length-1` 时 C# 会把 `center` 这一帧**多算一次**（随后 `:143` 的 `for (i = center; …)` 又加一次），aveP 偏高。
3. **E 上界**：旧 `6251-6256` 只与 S 比较，不夹 wav 长度；C# `:177` 多一句 `e = Math.Min(e, wav.DurationSeconds)`（可当修正，但严格说行为不同：旧版可能给出 `E < 0` 的 paramU）。
4. **P 的夹取基准**：旧 `6336-6340` 在 `tm > C` 时优先取 `paramS($i,C)`，**没有 C 才**退回 `paramS($i,S)`；C# `:241` 只有一句 `preUtterance = pTime <= consonant ? pTime : consonant`，永远落到 `consonant`（丢掉了“C 未定义时退回 S”的分支）。
5. **P 的搜索上界**：旧 `6326-6330` 只以 `j*frame < C` 为界，数组越界会靠 Tcl 的 `lindex` 空值/报错体现；C# `:235` 加了 `pFrame < filteredPower.Length`，到数组末尾就停（可能给出 `< C` 的 P）。
6. **O 的前置条件**：旧 `6357` 的公式无 `P > S` 约束；C# `OverlapPatternMatcher.ComputeOverlap`（`:117`）多了 `preUtterance > s`。P<S 时旧版给出 `O < S`，C# 给 `S`。
7. **空功率时的行为**：旧版 `pw` 为空（`{ }`，见 `6160-6162` 的 catch）时 `6174` 的整块跳过 → 只有 S=0/minC/E=duration 被写，P/O 保持原值；C# 的 `PowerAnalyzer.Compute` 至少返回 1 帧（`PowerAnalyzer.cs:51` `Math.Max(…,1)`），`power.Length > 0` 恒真（`ParamEstimator.cs:185`），于是 P/O 也会被写成新值。读不出来的 wav 现在被跳过（`MainWindow.axaml.cs:2786-2789`），所以只在“能读但功率全 -200dB”时才有差别。
8. **`paramS($i,S)` 的初始化**：旧 `6165-6168` 在 `estimate(S)` 为假且该行 S 未定义时仍写 `S=0`、`paramU(S)=0`；C# 无对应（`MainWindow.axaml.cs:2796-2799` 只在开关打开时写）。
- **修复建议**：逐条对齐 `ParamEstimator.cs`（1/2/4 改判断与取整、5 保留数组界但把“未找到”区分为 `C`、6 去掉 `>` 条件改由调用方判断 `paramS(P)` 是否存在、7 在 `power.Length==0` 分支单独处理）。
- **验证方式**：可单测——(1) 构造 `S=0.087999…` 的用例断言 vot 帧号；(2) 造 `center==len-1` 的功率序列断言 aveP；(4) 造“P 搜索越界”用例断言 P==C 而不是 P==S。这些都需要把 `ParamEstimator` 的内部步骤暴露成 `internal` 静态方法才好测。

##### A-proc-P5-DEV-07　`playSin`　[P2]　音色/时长/音量/打断语义都不同
- **原版语义**（`3011-3025` + 调用点 `4935-4936`）：
  - `if [snack::audio active] return`（**正在播就不播**，不打断）；
  - `if {$freq > 10 && $vol > 0}`（>10Hz 才播）；
  - `snack::filter generator $freq $vol 0.01 triangle $length` —— **三角波**，`$length` 传的是 `$v(sampleRate)`（调用点 `4936`），即**正好 1 秒**；
  - 串 4 个 formant（500/50、1500/75、2500/100、3500/150）再 `compose` → 听感是“啊”元音，不是纯正弦；
  - 音量 = `f0($vol)`，三处调用都传 `checkVol`，默认 4000（`globalVar.tcl:127`，≈0.122 满幅）；
  - 播完 `-command "$f destroy"` 释放滤波器。
- **C# 现状**：`SettingsWindow.PlayToneTest`（`SettingsWindow.axaml.cs:287-311`）：`Math.Sin` 纯正弦、`seconds = 0.4`、`volume = 0.25`、两端 10ms 线性淡入淡出；`AudioPlayback.Play` **先 `Stop()`**（`AudioPlayback.cs:58-69`）再播临时 wav（`PlaySound` + `SndPurge`）。
- **差异**：波形（三角+共振峰 vs 正弦）、时长（1.0s vs 0.4s）、音量（4000/32768≈0.12 vs 0.25，且旧版还受 `snack::audio play_gain` 影响）、以及“正在播别的 wav 时”的行为（旧版静默返回，C# 会掐断正在预览的 wav）。此外 `freq <= 0` 才拦（C#）vs `freq <= 10` 才拦（旧版）。
- **影响**：用户拿这个 Play 对音叉定高音时，C# 是短促的纯正弦、旧版是 1 秒的元音色；两者音量差一倍。对“听到音高对不对”这个用途影响不大，但对“照着唱”影响明显。
- **修复建议**：`PlayToneTest` 改成三角波 1.0s、默认振幅取 `F0.CheckVolume`（设置项，缺就去 `4000/32768`）+ 4 个 2 阶 formant 串联（可用 biquad 直接实现 500/1500/2500/3500 的共振峰），并在播放前判断 `AudioPlayback.IsPlaying` 直接 return（与 `if [snack::audio active] return` 等价）。
- **验证方式**：可单测——生成的样本长度 = `sampleRate`、首半周期波形斜率恒定（三角波）、非纯音（FFT 峰不在基频单独一枝）；实机——点 Play 与旧版对比听感/时长。

##### A-proc-P5-DEV-08　`estimateParam`（窗口行为）　[P2]
- **原版语义**：`5715` `if [isExist $epwindow] return`（防二重启动）；`5716-5719` `toplevel` + 标题 + `wm resizable 0 0` + `bind <Escape> "destroy"`；**没有 `grab`**，即窗口是**非模态**的，主窗口（含表格选区）在此期间仍可操作，`Apply to Selected` 在 `doEstimateParam` 里才去 `getCurSelection`（`6094-6099`）；`Cancel` 按钮（`6012`）也只是 `destroy`，而 entry 是 `-textvar` 直连全局，**不还原**。
- **C# 现状**：`MainWindow.axaml.cs:2728` 用 `dialog.ShowDialog<bool>(this)`（**模态**）；`EstimateParamWindow.OnKeyDown`（`:198-209`）与 `OnClosing`（`:211-246`）/`CancelAndClose`（`:426-436`）都会先 `RestoreState(snapshot)` 再关——即 Escape / Cancel / 标题栏 X 都会**回滚**本次编辑（`:903` 注释承认这是刻意偏离）；`OpenEstimateParam` 没有 `isExist` 等价防重（靠模态挡住）；`estimateParam 0`（`undo=0`）这个入口在 C# 不存在（唯一的 `new EstimateParamWindow(1)`，`:2694`），因此 `:6007-6008` 的“undo==0 时 Apply Selected 变灰”分支只有代码没有调用方；旧版该入口来自 `genParamWizard` 的 “a0” 按钮（`proc-setParam.tcl:579-582`），C# 没有该向导。
- **差异/影响**：① 模态 → 无法“先开窗、再改选区、再 Apply Selected”；② Cancel 语义从“保留编辑”变成“丢弃编辑”（用户按过一次 Cancel 后重开发现输入被还原）；③ 少一个入口（缺陷面小，但 `undo==0` 相关分支成了死代码）。
- **修复建议**：与 UI 的 1:1 约定冲突时，至少在 `docs/ALIGN-AUDIT.md` 里明确“Cancel 回滚是有意为之”；若要对齐旧版，把 Cancel/Escape 改成“不回滚”，并让窗口非模态（`Show(owner)` + 结果回调）。
- **验证方式**：实机——① 开窗后能否点主窗口表格（模态判据）；② 改 Frame Length → Cancel → 重开，值是否还是旧的。

##### A-proc-P5-DEV-09　`initProgressWindow` / `updateProgressWindow`　[P2]　无模态、无 Escape、同线程更新不重绘
- **原版语义**：`6404-6424`：`toplevel` + `-toolwindow 1 -topmost 1` + `bind <Escape> "destroy $prgWindow"` + 手工定位到主窗口中心（`6411-6414`）+ `ttk::progressbar -length 200 -mode determinate` + `raise/focus/grab set` + **`update`**；`6429-6438` 每次更新都 `set v(progress)` + `raise/focus/grab set` + **`update`**（即强制重绘，且 `update` 期间用户按 Escape 能真正销毁窗口，后续 `updateProgressWindow` 因 `isExist` 直接返回，`deleteProgressWindow` 变 no-op——**取消 = 关掉进度条，不中止推定**）。
- **C# 现状**：`ProgressWindow.Show`（`ProgressWindow.axaml.cs:49-71`）`Owner=…; window.Show(); window.Activate();`，**没有 grab/模态**（`ProgressWindow.axaml` 只有 `Topmost=True`，`:11-12`）；`ProgressWindow` 没有 `OnKeyDown`，Escape 不生效、也无关闭按钮（`:1-23`）；`Update`（`:75-89`）设 `Bar.Value` + `Activate()`。
- **差异**：① 没有输入 grab → 推定进行中用户还能点主窗口菜单（旧版被 grab 挡住），可能并发触发第二个长任务；② Escape 不能关闭进度窗；③ 关键：`OpenEstimateParam` 的 2760-2821 循环**全在 UI 线程同步执行且无 `await`/`Dispatcher` 让出**，Avalonia 不会重绘，`Bar.Value` 的更新用户看不到（进度条停在 0，结束直接消失）；④ 每次 `Update` 调 `Activate()` 会抢焦点。
- **修复建议**：推定循环改 `await Task.Run(...)` + `Dispatcher.UIThread.Post(Update)`（或 `ProgressWindow.Update` 内部 `Dispatcher.UIThread.Invoke` + 小让出），并给 `ProgressWindow` 加 Escape = `Hide()`（对齐 6410；注意它**不中止**任务，与旧版一致），`Update` 里去掉 `Activate()`（改用 `Topmost` 保序）。
- **验证方式**：实机——对 200 行声库跑 Apply All，观察进度条是否从 0 连续走到 100；按 Escape 是否关窗且推定继续。

##### A-proc-P5-DEV-10　`_estimateParamSel` / `doEstimateParam`（状态与记账）　[P2]
- **原版语义**：
  - `_estimateParamSel`（`6055-6071`）目标行来自 `getCurSelection()`，`6094-6099` **只与列表末项比较**去重、保持选区顺序（同一个行号可能出现多次并被重复推定）；
  - `doEstimateParam` 每行 `6371-6372` 更新 `v(msg) = "Estimating Parameters... ($i / $paramUsize)"`；`initProgressWindow` 用的是**默认标题 `"now processing..."`**（`6102` 无参），不是 “Estimating…”；
  - `6103-6109` `pushUndo`：目标只有 1 行时 `pushUndo row`，否则 `pushUndo all`；
  - `6039` OREMO 时先 `makeRecListFromDir 0`，`6043-6046` 结束后写 `oto.ini`；`6047-6049` 非 OREMO 时 `resetDisplay`。
- **C# 现状**：`MainWindow.axaml.cs:2741-2748` 用 `GetSelectedCells().Select(Row).Distinct()`（全局去重，与旧版“只比末项”不同，但更合理）；状态只用一条结束文案 `SetStatus(T("estimated S/E/C: {0} rows", …))`（`:2831`），**没有 `$i / N` 的逐行状态**；进度窗标题固定 `"Automatic Voice Parameter Estimation"`（`:2778`），旧版是 `"now processing..."`；`PushUndo()` 只有整表快照（`:2777`，`PushUndo` 见 `:1485-1493`），没有单行粒度；OREMO 的 `makeRecListFromDir`/`oto.ini` 落盘、`resetDisplay` 都没有（`IsOremo` 只用于隐藏按钮，`EstimateParamWindow.axaml.cs:611-622`）。
- **差异/影响**：OREMO 模式下推定结果**不会写回 oto.ini**（旧版会自动写），这是功能缺口；其它为体验/粒度差异。
- **修复建议**：`OpenEstimateParam` 循环里加逐行 `SetStatus($"Estimating Parameters... ({i} / {count})")`；`ProgressWindow.Show` 传 `"now processing..."`（与 `6102` 一致，标题里的功能名可放到别的文案）；OREMO 分支补齐 `makeRecListFromDir` + 保存 `oto.ini`；如需撤销粒度一致，给 `PushUndo` 增单行重载。
- **验证方式**：实机——OREMO 模式（`AppName = "OREMO"`）跑 Apply All，检查 oto.ini 是否自动更新；状态栏在过程中应显示 `(i / N)`。

##### A-proc-P5-DEV-11　`PowerAnalyzer`（`doEstimateParam` 的前提，非 scope proc）　[未验证]
- **要证的事**：`ParamEstimator` 用 `PowerAnalyzer.Compute`（`PowerAnalyzer.cs:31-86`：`10*log10(meanSquare)`，hop=`round(frameSeconds*rate)`，`frames = ceil(N/hop)`）替代 Snack `snd power -framelength … -windowtype … -preemphasisfactor … -windowlength … -start 0 -end -1`（`6157-6162`）。旧版所有阈值（28/28/5/40 dB）和 `j*frameLength` 的帧号语义都建立在这个序列上。
- **缺哪一条证据**：Snack 的 C 源码不在仓库内（`ref-b170506` 只有 Tcl + tools），无法证明 ① 它的 dB 参考（是否就是原始 16bit 幅度域，全幅 ≈ 87–90dB）；② 帧数是否也是 `ceil` 还是 `floor((N-win)/hop)+1`；③ 端点是否补零。C# 注释（`PowerAnalyzer.cs:20-22`）自述为原始幅度域，与阈值量级自洽（28dB ≈ 幅度 58 counts，正是安静录音的底噪），但这是推断不是证据。
- **影响（若不等价）**：所有 `j*frameLength` 的帧号会整体错位（末尾帧数不同影响 E 搜索的 `pw.length-1` 起点），进而 S/E/C/P 全偏。
- **怎么补**：用旧版 exe 对同一 wav 跑一次 `savePowerFile`，把导出的 power 序列与 `PowerAnalyzer.Compute` 的输出逐帧比对（这正是 `savePowerFile` 的用途，值得先实现导出再做对拍）。在此之前本报告不给 `doEstimateParam` 的“帧级一致”背书。

##### A-proc-P5-DEV-12　`saveF0File` / `savePowerFile`　[P2]　缺失
- **原版语义**：
  - `saveF0File {unit Hz}`（`1583-1639`）：`glob $v(saveDir)/*.$v(ext)` 按名排序 → 输出名 `[file rootname $filename].$sv(appname)-f0`（`1596`）→ 若已存在且 `mtime >= wav` 则跳过（`1599-1601`）→ `snd pitch`（`f0(method)/f0(frameLength)/f0(windowLength)/f0(max)/f0(min)`，**且多一个 `-progress waitWindow`**，`1611-1614`）→ 每帧一行：无声输出 `0`，`unit == "semitone"` 且有声音时输出 `log(hz)/log(2)*12`（`1622-1628`）。
  - `savePowerFile`（`1645-1694`）：同名规则、后缀 `.$sv(appname)-power`（`1658`），`snd power` 参数用 **`power(frameLength)/power(window)/power(preemphasis)/power(windowLength)`**（`1673-1676`，注意这里用的是 `power(frameLength)=0.02`，与估定用的 `estimate(frameLength)` 不同），每帧一行原值。
  - 两者共用 `initProgressWindow "F0 extraction"/"Power extraction"` + `updateProgressWindow 100*i/N` + `deleteProgressWindow`。
- **C# 现状**：**没有实现，也没有菜单入口**。`grep "F0 file|Power file|f0File|powerFile|SaveF0|SavePower|F0 extraction"` 在 `src\` 下 0 命中；`ParamCanvas`/`MainWindow` 里没有对应 Command。
- **调用点说明**：这两个 proc 在旧版里**只被 `runPlugin` 调用**（`proc-setParam.tcl:5413-5422`，`plugin($seq,needF0)/needPower` 为真时先导出再执行插件）。而 HANDOFF §5「明确不做」第 1 条就是 Tcl 插件宿主，因此对纯 C# 版它们**不可达**。
- **依据订正（重要）**：任务书说“HANDOFF §8.7 已列为未实现”，实测 `docs\ALIGN-HANDOFF.md` 的 §8 只有 6 条交付物、**没有 §8.7**；真正记录这条的是 `TEST-REPORT.md:382-385`「### 8.7 仍未实现（记录在案）」里的「F0/功率导出文件」。
- **修复建议**：若要补，写成 `SetParam.Core` 的两个导出器（`F0Exporter.SaveF0(dir, appName, unit, f0Options)` / `PowerExporter.SavePower(...)`），文件名规则与 mtime 跳过逐字照抄 `1596/1599-1601/1658/1661-1663`；并给主窗口加菜单项。若维持“插件宿主不做”，至少把这条写进 ALIGN-AUDIT 的“不适用/不做”。
- **验证方式**：可单测——用 `TEST-REPORT` 提到的 `savePowerFile` 对拍（见 DEV-11）；实机——导出后文件名应为 `a.setParam-f0` / `a.setParam-power`。

#### E. 自证区

1. **结论：`preEstimateParam` 在 C# 中完全缺失，`estimate(preEstimateParam)` 勾选只影响灰化。**
   - Tcl 原文：`proc-setParam.tcl:5619-5629`　`if {$pwCnt > $pwLeft} { set power(uttHigh) [cut3 [expr ($pwCnt + $pwLeft) / 2.0]] }` … `set power(uttLow) [cut3 [expr 0.9 * $pwLeft + 0.1 * $power(uttHigh)]]`
   - C# 原文：`MainWindow.axaml.cs:2755-2768`　`var options = new ParamEstimateOptions { … UttHighDb = ParseDouble(dialog.UttHigh, 28), UttLowDb = ParseDouble(dialog.UttLow, 28), … }`（无任何按 wav 重算）
   - 为什么这能证明结论：旧版阈值是每行 wav 的统计量；C# 直接取对话框字符串，且 `grep -i preestimate src\` 只命中 UI 层 20 处，`ParamEstimateOptions` 里没有开关字段。推定循环 `2780-2822` 每行只调一次 `ParamEstimator.Estimate`，没有前置预推定。

2. **结论：`estimate(S)` 关闭时，旧版用 oto 里的旧 S 当基准，C# 用新算的 S。**
   - Tcl 原文：`proc-setParam.tcl:6189`　`if $estimate(S) {` … `proc-setParam.tcl:6272`　`set votInit [expr int($paramS($i,S) / $estimate(frameLength))]` … `6252`　`if {$paramS($i,S) < $tm} { set paramS($i,E) $tm }`
   - C# 原文：`ParamEstimator.cs:188`　`var startFrame = (int)Math.Round(s / frame);`；`ParamEstimator.cs:176`　`e = s < candidate ? candidate : s;`（`s` 恒为新算值）；开关只在 `MainWindow.axaml.cs:2796-2819` 决定写不写 `entry.*`
   - 为什么这能证明结论：C# 的 `ParamEstimateOptions`（`ParamEstimator.cs:5-57`）没有任何 S/E/C/P/O 开关，也没有“已有 S”入参，因此推定器不可能知道旧 S；而旧版 4 处比较/起点全用 `paramS($i,S)`。

3. **结论：HPF/LPF 与 ovlPattern 表在发行版里永远加载不到。**
   - Tcl 原文：`proc-setParam.tcl:6128`　`set pwFilterCoef "./tools/lpf-4000-31.txt"`；`6132`　`"./tools/hpf-2500-31.txt"`；`6083`　`set ovlPattern [readOvlPattern "$topdir/estimate-ovlPattern.txt"]`
   - C# 原文：`MainWindow.axaml.cs:2754`　`var estimateResources = EstimateResources.Load(AppContext.BaseDirectory);`；`EstimateResources.cs:51`　`var highPass = LoadCoefficientsByPattern(toolsDirectory, "hpf-*.txt");`（`:84` 为 `SearchOption.TopDirectoryOnly`）
   - 为什么这能证明结论：`SetParam.App.csproj:48-54` 的 `Content` 只含 5 个 exe；`Get-ChildItem src\SetParam.App\bin -Recurse -Include *.txt` 无输出；三个资源文件只存在于 `ref-b170506\…\tools\`（729B/725B）与 `ref-b170506\…\estimate-ovlPattern.txt`（687B）。故 `HighPassCoefficients`/`LowPassCoefficients` 为空、`OverlapPatterns` 为 null。

4. **结论：O 的兜底算法在旧版没有对应物，会给 か/が/た 行写出非 S 的 O。**
   - Tcl 原文：`proc-setParam.tcl:6353-6358`　`set paramS($i,O) $paramS($i,S)` … `foreach ovl $ovlPattern { if {[string first $ovl $paramU($i,0)] == 0} { set newO [expr ($paramS($i,P) - $paramS($i,S)) * $estimate(ovl) + $paramS($i,S)] …`
   - C# 原文：`ParamEstimator.cs:249-260`　`if (options.OverlapPatterns is { Count: > 0 } patterns) { overlap = … } else { overlap = s; if (IsConsonantStart(fileName) && preUtterance > s) { overlap = ((preUtterance - s) * options.OvlRatio) + s; } }`
   - 为什么这能证明结论：旧版唯一判据是 `string first == 0`（前缀命中表项）；参考表（CP932 687B）内容实测为 `いぇ うぃ …/さ行/…/ヴぁ`，**不含 か行/が行/た行/だ行/ぱ行**，所以这些行旧版 O=S。C# 在表为 null（发行版必然如此）时用“首字符是子音”就套比例，属于另创算法。

5. **结论：`playSin` 是 1 秒三角波 + 4 共振峰，C# 是 0.4 秒纯正弦，且会打断正在播的 wav。**
   - Tcl 原文：`proc-setParam.tcl:3013`　`if [snack::audio active] return`；`3017`　`set g [snack::filter generator $freq $vol 0.01 triangle $length]`；`4936`　`"playSin \[tone2freq …\] \$f0($vol) \$v(sampleRate)"`（length = 采样率）
   - C# 原文：`SettingsWindow.axaml.cs:296-309`　`const int rate = 44100; const double seconds = 0.4; const double volume = 0.25; … samples[i] = (float)(Math.Sin(2 * Math.PI * frequency * i / rate) * 32767 * volume * envelope); … AudioPlayback.Play(wav);`（`AudioPlayback.cs:58-60` 首行 `Stop();`）
   - 为什么这能证明结论：三个维度的参数在两侧都是字面常量，长度来源（`$v(sampleRate)` vs `0.4`）、波形（`triangle`+`compose formant` vs `Math.Sin`）、音量（`f0(checkVol)=4000`→0.122 vs `0.25`）都可直接对照；`AudioPlayback.Play` 的 `Stop()` 与旧版 `if [snack::audio active] return` 正好相反。

---

## 2.6 proc：GenParam / モーラ / 自动调整（17）

### GenParam / モーラ 区 审计

> 审计员：aud-p6　时间：2026-12-07
> 覆盖：17 个 proc（genParamWizard / genParam / initGenParam / initGenParam2 / autoAdjustRen / setSto0 / sortRecList / doGenParam / autoAdjustRen2sel / autoAdjustRen2 / getRenAlias / getMorae / getMoraeRoman / getVowel / isKana / isMora / jumpRec）

#### 结论统计
- ok: 4　偏差: 11　缺失: 2　不适用: 0　未验证: 0

#### A. 明细表

| # | proc | Tcl 行 | 职责（一句话） | C# 对应（文件:方法） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `genParamWizard` | 552-609 | 建文件夹时的三选一向导（读 oto.ini / 推定参数 / 生成 VCV），含插件菜单 | 无独立实现：两个分支已各自成为菜单命令 `MainWindow.OpenEstimateParam`（MainWindow.axaml.cs:2687）、`MainWindow.OpenGenParam`（:2837），见 MainWindow.axaml.cs:418-420 | 缺失 |
| 2 | `genParam` | 3058-3249 | 「Generate oto.ini for VCV」设置窗（bpm/S+单位/O/P/C/E/两个自动校正/别名/suffix/aliasMax/aliasRecList/下划线三态） | `GenParamWindow`（Views\\GenParamWindow.axaml 全 223 行；GenParamWindow.axaml.cs:85-151 构造、154-194 回填、212-233 关窗持久化） | 偏差 |
| 3 | `initGenParam` | 3303-3314 | 由 BPM 算 O=mspb/6、P=mspb/2、C=mspb*3/4、E=-(mspb+O)、sRange=P | `GenParamWindow.OnInitialise`（GenParamWindow.axaml.cs:268-287） | ok |
| 4 | `initGenParam2` | 3319-3337 | 把主表当前选中行的 O/P/C/E 读进设置窗（sRange=P） | `GenParamWindow.OnGetCurrentSetting`（GenParamWindow.axaml.cs:289-298）+ `CurrentSettingProvider`（:80）——**主窗口从未赋值** | 偏差 |
| 5 | `autoAdjustRen` | 3344-3473 | 功率+F0 推定首个 mora 的先行发声，返回 P 的修正量（秒） | `GenParamGenerator.AutoAdjustRen`（Dsp\\GenParamGenerator.cs:190-256）、`FindPowerDip`（:263-289） | 偏差 |
| 6 | `setSto0` | 3480-3498 | S<0 时把 S 归 0，同时 E/C/P/O 反向补偿以保持绝对位置（只改 paramU） | `GenParamGenerator.ClampStartToZero`（GenParamGenerator.cs:167-183，调用点 :148-151） | ok |
| 7 | `sortRecList` | 3503-3551 | 按 aliasRecList（.ini 或 reclist txt）重排 recList，未列出的追加到末尾 | `MainWindow.OpenGenParam` 内联读文件（MainWindow.axaml.cs:2874-2899）+ `GenParamOptions.FileOrder`（GenParamGenerator.cs:33-34 / 62-82） | 偏差 |
| 8 | `doGenParam` | 3567-3706 | 逐 wav、逐 mora 写行：S 累加 mspb、别名+后缀+重号、autoAdjustRen、setSto0、MFCC 补正、进度/undo | `MainWindow.OpenGenParam`（MainWindow.axaml.cs:2837-2980）+ `GenParamGenerator.Generate`（GenParamGenerator.cs:44-159） | 偏差 |
| 9 | `autoAdjustRen2sel` | 3711-3743 | 对表格选区内各行按 wav 分组跑 MFCC 补正（Ctrl+Alt+@） | 无（grep `autoAdjustRen2sel` / `Correction based on MFCC` / `GetSelectedCells`+`MFCC` 均无对应命令；MainWindow.axaml.cs:4462-4700 的 Ctrl 分支无 Ctrl+Alt+@） | 缺失 |
| 10 | `autoAdjustRen2` | 3748-3810 | 调 tools/modifyPre.exe（MFCC）重估每个 mora 的母音起点，反推 S（必要时改 P） | `GenParamAutoAdjust2.Apply`（Dsp\\GenParamAutoAdjust2.cs:37-136）、`BuildPoints`（:143-159）、`BuildArguments`（:162-189） | 偏差 |
| 11 | `getRenAlias` | 3815-3825 | 返回「前母音 + 空格 + 本 mora」，首个 mora 前母音为 `-` | `Morae.RenAlias`（Oto\\Morae.cs:130-134） | ok |
| 12 | `getMorae` | 3830-3859 | 按下划线三态拆 mora；纯罗马字走 getMoraeRoman；小字并入前一 mora | `Morae.Parse`（Morae.cs:25-61） | 偏差 |
| 13 | `getMoraeRoman` | 3864-3882 | 罗马字按 `[aiueoN]`（只大写 N）切 mora | `Morae.ParseRoman`（Morae.cs:63-85） | ok |
| 14 | `getVowel` | 3887-3911 | 取一 mora 末字的母音 a/i/u/e/o/n/`-` | `Morae.Vowel`（Morae.cs:93-127） | 偏差 |
| 15 | `isKana` | 3916-3934 | 显式假名表（含 ー ・ _ ゛゜°）判定 | `Morae.IsKana`（Morae.cs:88-89，Unicode 区段判定） | 偏差 |
| 16 | `isMora` | 3939-3947 | notMora 小字表（ぁぃ…ゃゅょっゎ 及片假名/゛゜°）判定 | `Morae.IsMora`（Morae.cs:15-19、91） | 偏差 |
| 17 | `jumpRec` | 3030-3051 | 跳行：设选区、切 wav、刷状态栏；autoFocus 时把该参数线滚到视口中央 | `MainWindow.LoadEntry`（MainWindow.axaml.cs:978-1002）、`MoveRow`（:4698-4708）、`MoveToAdjacentFileId`（:4714-4741）、`FocusAutoFocusParam`（:4748-4800）、`UpdateMessage`（:1034-1043） | 偏差 |

补充说明（不单独计行）：

- **`genParam` 的单位**：Tcl 这个版本只有 `genParam(SU)`（`proc-setParam.tcl:3079`，`tk_optionMenu ... msec $t(genParam,haku)`）是可切单位；O/P/C/E 四个输入框的单位标签是写死的 `$t(genParam,msec)`（`:3109/3113/3117/3121`）。`globalVar.tcl:303/307/309/311/313` 的 `genParam(bpmU/OU/PU/CU/EU)` 是**死变量**：grep `.audit\\tcl-utf8` 全部 4 个文件，除 globalVar 的定义外无任何控件绑定、无任何 proc 读取。`doGenParam` 也只用 `genParam(SU)`（`:3588-3593`）。所以 C# 只有 `StartUnit`（GenParamWindow.axaml.cs:32、axaml:63-67）与旧版**一致**，bpmU/OU/PU/CU/EU 属「旧版本就没接线」，不需要移植。
- 拍长换算两段一致：`mspb = 60000.0/bpm`（Tcl :3585、:3306；C# GenParamGenerator.cs:50、GenParamWindow.axaml.cs:276）。Tcl 的 S 若单位是拍则 `Sstart = S*mspb`（:3592），C# `options.Start * beatMs`（GenParamGenerator.cs:51-53）。
- C# 的字段映射顺序正确：`paramU(,4)=C / (,5)=E / (,3)=P / (,2)=O`（Tcl :3645-3648）对应 `new OtoEntry(fileName, alias, S, C, E, P, O)`（GenParamGenerator.cs:139-144；OtoEntry 构造签名 OtoEntry.cs:14-32）。

#### D. 偏差详情

##### P6-DEV-01　`doGenParam`（输入集合）　[P1]
- **原版语义**：`doGenParam` 遍历的是 **v(recList)**，即「录音文件夹里所有 wav 的 fid」，不是 oto.ini 的行。
  `proc-setParam.tcl:3601-3603`：
  ```
  set recListMax [llength $v(recList)]
  for {set recListSeq 0} {$recListSeq < $recListMax} {incr recListSeq} {
    set fid [lindex $v(recList) $recListSeq]
  ```
  而 `v(recList)` 由 `makeRecListFromDir` 用 `glob "$saveDir/*.$v(ext)"` 铺满（`:517-524`），`readParamFile` 之后还会把「recList 里有、oto.ini 里没有」的 wav 作为空行补进 paramU（`:7059-7085`，并弹「oto.ini にない wav があります」警告）。因此旧版对**尚未写进 oto.ini 的新录音也会生成 VCV 行**。
- **C# 现状**：`MainWindow.axaml.cs:2871` `var source = set.File.Entries.ToList();`，`GenParamGenerator.cs:55-60` 再按 `Morae.FileId(entry.FileName)` 建字典（同一 wav 只取第一条）。没有 oto 行的 wav 完全不参与。
- **差异**：生成集合 = 「oto.ini 现有行」而非「录音文件夹里的 wav」。另外同一 wav 的多余 oto 行会被静默折叠成一条（旧版是 recList 唯一，效果相近）。
- **影响**：用户新录了 wav 但还没写进 oto.ini 时，点「VCV (Continuous Utterances)」只会重排老行，新音缺失——必须先用「Generate Voice List from wav Files in Recording Folder」手动补行。旧版不需要这一步。
- **修复建议**：`MainWindow.OpenGenParam` 组装 source 时，把 `_currentSet.Directory` 下未出现在 oto 里的 `*.wav`（按文件名排序）追加成空 `OtoEntry`，或在文档/UI 上明确「请先生成音声列表」。二者取一并在 `docs/ALIGN-AUDIT.md` 记录。
- **验证方式**：单测（给 Generate 一份只含 2 个 wav 的 source，跑完断言行数）不足以覆盖；需实机：文件夹里放 3 个 wav、oto.ini 只写 1 条，跑 VCV 生成，看是否 3 条都有行。

##### P6-DEV-02　`autoAdjustRen`（vLow 未接线 + 搜索窗/F0 用法）　[P1]
- **原版语义**：阈值 = 平均功率 − **`genParam(vLow)`**（UI 上「Power Hollow before Pre-Utterance」，默认 5dB，`globalVar.tcl:315`）：
  `proc-setParam.tcl:3430` `set vLow [expr $aveP - $genParam(vLow)]`；`vLow` 的输入框见 `:3142`。
- **C# 现状**：`GenParamOptions.AutoAdjustRenVLowDb` 默认 5（GenParamGenerator.cs:27-28），但 `MainWindow.axaml.cs:2901-2917` 构造 options 时**没有赋这个字段**，`dialog.VLow` 只被存回 `_genVLow`（:2854），没有任何读取点（grep `AutoAdjustRenVLowDb` 只有声明与 GenParamGenerator.cs:134 一处使用）。
- **差异**：UI 上改「Power Hollow」对生成结果完全无效，永远按 5dB 算。
- **影响**：用户按说明书把 vLow 调大/调小以适配噪声或小音量录音时毫无反应，autoAdjustRen 给出错误的 P（表格里 S 会被推到错误位置），且没有任何提示。
- **修复建议**：`MainWindow.OpenGenParam` 的 options 增加 `AutoAdjustRenVLowDb = ParseDouble(dialog.VLow, 5)`。
- **验证方式**：单测（options 传递链：构造 GenParamOptions 的辅助方法）+ 实机：同一 wav 分别以 vLow=5 / vLow=40 生成，比较 S 列。
- **附带的 P2 差异（同一 proc）**：
  - 搜索起点：Tcl 用 `Lsec = Pnew` 直接作为功率窗起点（`:3390-3392`）；C# 加了 `searchStart = Math.Min(pNew + f0Frame, high)`（GenParamGenerator.cs:222），即系统性 +10ms。代码注释说明是为「F0 窗 20ms 命中偏早」做补偿，但 Tcl 用同样的 pitch 起点、并未补偿 → C# 的 P 比旧版晚约 10ms。
  - F0 参数：Tcl 用设置里的 `f0(method)/frameLength/windowLength/max/min`（`:3370-3373`；默认 ESPS、0.01/0.01、800/60，见 globalVar.tcl:143-147）；C# 固定 `EstimateF0Series(wav, 0.01, 0.02)`（GenParamGenerator.cs:201-202）——窗长取 0.02（旧版 0.01）、忽略 method/上下限。`PowerOptions` 的 0.02/0.01 与 `power(frameLength)=0.02 / windowLength=0.01`（globalVar.tcl:93-96）一致，这部分没问题。
  - Tcl 里 `avePstart/avePend`（`:3402-3403`）算完从未使用；`genParam(avePPrev)`（`:3469`）只写不读（唯一读它的代码被注释掉，`:3448-3458`）——C# 不移植这两处是**正确**的。
  - Tcl 的 `end` 不夹到 wav 末尾（`:3369`），C# 用 `Math.Min(pSeconds+range, wav.DurationSeconds)`（:195）；贴尾时行为不同，影响极小。

##### P6-DEV-03　`initGenParam2`（`CurrentSettingProvider` 从未赋值）　[P1]
- **原版语义**：读主表当前行（`v(listSeq)`）的 paramU(,2..5) 覆盖 O/P/C/E：
  `proc-setParam.tcl:3322-3335`（`set O $paramU($v(listSeq),2)` … `set genParam(sRange) $genParam(P)`）。
- **C# 现状**：`GenParamWindow.CurrentSettingProvider` 声明于 GenParamWindow.axaml.cs:80，读取于 `OnGetCurrentSetting`（:289-298）；全仓 grep `CurrentSettingProvider` 只有这两处 —— **`MainWindow.OpenGenParam`（:2839-2843）没有赋值**。于是 `CurrentSettingProvider?.Invoke() ?? (O:0,P:0,C:0,E:0)`，按钮把四个框**写成 0**。
- **差异**：旧版「取当前显示值」，新版「清零」。
- **影响**：用户先手动调好一行、想看效果再点「Get the currently displayed setting」，O/P/C/E/sRange 全被清成 0，随后生成出一堆 0 参数行。属于会误导用户的数据错误（可撤销）。
- **修复建议**：`OpenGenParam` 里 `dialog.CurrentSettingProvider = () => { var e = ParamTable.SelectedRow 行; return (e.O.Value, e.P.Value, e.C.Value, e.E.Value); };`（当前条目 `_currentEntry` 即可）。
- **验证方式**：实机：选中一行 O=50/P=100/C=150/E=-200，打开窗口点该按钮，四框应显示这些值。

##### P6-DEV-04　`autoAdjustRen2sel`　[P1]
- **原版语义**：`Ctrl+Alt+@`（`setParam.tcl:429`、`:886`）对表格选区的行按 wav 分组调用 MFCC 补正，并 `pushUndo rct` 记录：
  `proc-setParam.tcl:3711-3743`（`foreach pos [getCurSelection]`… `autoAdjustRen2 $start [expr $r - 1]` … `pushUndo rct $undoOpt "Correction based on MFCC"`）。
- **C# 现状**：grep `autoAdjustRen2sel` / `Correction based on MFCC`（Translations.cs 无此 key）→ 无；`MainWindow.OnKeyDown` 的 Ctrl 分支（:4462-4700）没有 Ctrl+Alt+@；`GenParamAutoAdjust2.Apply` 只在 `OpenGenParam` 生成流程里被调用一次（:2961-2963）。
- **差异**：功能整体缺失（既没有快捷键也没有菜单）。
- **影响**：手工改过 S 之后想「再按 MFCC 修一遍」做不到，只能重跑整库生成（会覆盖手工修改）。旧版这是唯一的部分重算入口。
- **修复建议**：新增 `MainWindow.AutoAdjustRen2Selection()`：取 `ParamTable.GetSelectedCells()` 的行 → 按 FileName 连续分组 → 调 `GenParamAutoAdjust2.Apply`（传入当前 `AutoAdjustRen2Opt/Pattern`，从设置或上次 GenParam 记住的值）→ `PushUndo()` + `RefreshEntry`；绑定 Ctrl+Alt+@（Key.Oem…/D0 + Alt）。
- **验证方式**：实机：生成一批行 → 手改几行 S → 选中 3 行按 Ctrl+Alt+@，看 S 被 MFCC 重算且可 Undo。工具缺失时应给出比 `SetStatus` 更明确的提示。

##### P6-DEV-05　`genParamWizard`　[P2]
- **原版语义**：`makeRecListFromDir` 的三选一对话框里选「自动生成」时调用（`proc-setParam.tcl:543`），窗口本体 `:552-609`：标题 + 问题 + 插件菜单（只列 `plugin($i,edit)=="all"`）+ 三个按钮 `estimateParam 0` / `genParam 0` / 关闭，`grab` 模态、Escape 关窗、topmost。
- **C# 现状**：全仓 grep `(?i)wizard|makeRecListFromDir` → **0 命中**。两个分支作为独立菜单命令存在：`auto.Items.Add(CommandItem("CV  (Isolated Utterances) (1)", OpenEstimateParam))`（MainWindow.axaml.cs:418）、`"VCV (Continuous Utterances)"→OpenGenParam`（:420）。
- **差异**：向导窗与「打开录音文件夹→是否读 oto.ini/自动生成」的入口流程都没了；插件菜单按 HANDOFF §5「明确不做」不适用。
- **影响**：功能可达（菜单能到），但少了「刚打开文件夹就提示生成」的引导；且向导入口的 `undo=0` 语义丢失（C# 恒 `new GenParamWindow(1, …)`，MainWindow.axaml.cs:2839）。
- **修复建议**：至少把「打开无 oto.ini 的录音文件夹」时的提示/向导补上（可复用 TkMessageBox 三按钮）；插件菜单按「不做」记录。
- **验证方式**：实机：选一个只有 wav 没有 oto.ini 的文件夹，看是否给三选一。

##### P6-DEV-06　`getMorae`（小字打头 & 假名集合）　[P2]
- **原版语义**：小字且 morae 为空时，`lreplace` 作用在空 list 上等于**丢弃该字符**：
  `proc-setParam.tcl:3845-3857`
  ```
  set last [expr [llength $morae] -1]
  set mora "[lindex $morae $last]$char"
  set morae [lreplace $morae $last $last $mora]
  ```
- **C# 现状**：`Morae.cs:49` `if (IsMora(c) || morae.Count == 0) morae.Add(c.ToString());` —— 首个字符即使是小字也**新建一个 mora**。
- **差异**：文件名以拗音/促音小字开头时（如 `ゃん.wav`），Tcl 得 `["ん"]`，C# 得 `["ゃ","ん"]`。
- **影响**：多出一行别名 `- ゃ` 且后续 S 全部错开一拍。实际录音几乎不会以小字开头，故定为 P2。
- **修复建议**：`Morae.Parse` 中当 `morae.Count == 0` 且 `!IsMora(c)` 时直接丢弃该字符（`continue`）。
- **验证方式**：单测 `Parse("ゃん") == ["ん"]`。

##### P6-DEV-07　`getVowel`（小写 `n`）　[P2]
- **原版语义**：`set vN {N ん ン}`（`proc-setParam.tcl:3901`）——**只有大写 N**；小写 `n` 不匹配任何列表，函数无 return，返回空串。
- **C# 现状**：`Morae.cs:123` `'N' or 'n' or 'ん' or 'ン' => "n"`。
- **差异**：罗马字文件名以 `n` 结尾（如 `kan.wav` → morae `["ka","n"]`）时，Tcl 的「n mora」前母音是空串（下一个别名形如 ` ん`→ 实际为 `" <mora>"`），C# 给出 `n`。
- **影响**：仅影响「罗马字命名 reclist 里以 n 结尾的音」的后一个别名首字母（`" n"` vs `"n n"`），不影响行数/S。BUG-11 修的是**拆分**（`getMoraeRoman` 只把大写 N 当元音，Morae.cs:78），这一点已经对齐；本行是 `getVowel` 的字母表差异，属新发现。
- **修复建议**：若要与旧版逐字节对齐，把 `'n'` 从 Vowel 的 vN 分支移除；若认为旧版是笔误（更合理），保留并在 `docs/ALIGN-AUDIT.md` 明确记为「有意修正」。**需要主智能体裁决**。
- **验证方式**：单测 `Morae.Vowel("n")`，与 `Morae.RenAlias(["ka","n"],1)` 的期望值一起钉住。

##### P6-DEV-08　`isKana` / `isMora`（字符表 vs Unicode 区段）　[P2]
- **原版语义**：
  - `isKana` 是**显式枚举表**（`proc-setParam.tcl:3917-3928`），末尾额外含 `ん ン ゛ ゜ ° ー ・ _`；不含 `ゔ`、`ゕゖ`、`ゝゞ`、`ヵヶ`。
  - `isMora` 用 `notMora`（`:3940-3941`）：`ぁ ぃ ぅ ぇ ぉ ゃ ゅ ょ ゎ っ` + 片假名 + `゛ ゜ °`；对**任何**字符（非假名也算）返回 1。
- **C# 现状**：
  - `Morae.IsKana`：`c is '_' or '・' or >= '\u3040' and <= '\u309F' or >= '\u30A0' and <= '\u30FF'`（Morae.cs:88-89）→ 多收 `ゔゕゖゝゞゟ`、`ヽヾヵヶヿ`，少收 `°`（U+00B0）。
  - `Morae.SmallKana`（Morae.cs:15-19）多了 `ゕゖヵヶ`，少了 `゛゜°`；`IsMora` 还额外要求 `IsKana`（:91），非假名返回 false（Tcl 返回 1）。
- **差异**：`ゔぁ.wav` 旧版 **生成 0 行**（'ゔ' 不是 kana → 跳过；'ぁ' 无前接 mora → 丢弃），C# 生成 `["ゔぁ"]`；`あ゛` 旧版并入前 mora（`あ゛`），C# 拆成 `["あ","゛"]`；`ヵ`/`ヶ` 旧版丢弃、C# 并入前 mora。
- **影响**：含 `ゔ`（外来语 v 音，实际会出现在录音文件名里）或浊点残留的文件名会多/少行，S 时间轴整体错位。
- **修复建议**：把 `IsKana` 改成照抄 Tcl 的显式表（或「区段 + 排除 ゔゕゖゝゞゟヽヾヵヶ + 补 °」），`SmallKana` 补 `゛゜°`、去掉 `ゕゖヵヶ`；`IsMora` 对非假名保持 Tcl 语义（或至少在 `Parse` 内联判断，避免影响外部调用）。
- **验证方式**：单测覆盖 `ゔぁ` / `あ゛` / `ヵ` / `°` 四个样本（对照 Tcl 逐字推演结果）。

##### P6-DEV-09　`autoAdjustRen2`（分组、预检、返回行数严格性）　[P2]
- **原版语义**：
  1. 先用 pattern 做**整组预检**，组内没有任何目标 mora 就整组跳过、不启动 exe（`proc-setParam.tcl:3751-3762`）。
  2. 组边界按 `paramU($f,0) == paramU($i,0)`（同一 fid 连续行，`:3770`）。
  3. 只要 `ret != -1` 就逐行套用 `newP`（`:3776-3806`），行数不匹配时按 `llength $newP` 截断。
- **C# 现状**：`GenParamAutoAdjust2.Apply`（:37-136）：分组按 `entries[end].FileName == entries[start].FileName`（:57-64）；**没有** pattern 预检（`pattern` 只在逐行套用阶段 :110-115 使用）；`newPoints.Count != points.Count` 直接跳过整组（:87-91）。
- **差异**：① 对不含目标 mora 的 wav 仍会启动 modifyPre（慢，且失败时更容易把整组当异常）；② exe 少/多返回一行时旧版仍会写一半，C# 整组放弃。
- **影响**：结果数值一致（被跳过的行不写），差别是耗时与「工具返回行数异常」时的容错方向（C# 更安全）。P2。
- **修复建议**：把 pattern 预检前移到分组之后、启动 exe 之前；行数严格性保持现状并在注释里写明与旧版不同。
- **验证方式**：单测（CapturingRunner 断言「pattern 无命中时 runner 未被调用」）。

##### P6-DEV-10　`sortRecList`（去重范围）　[P2]
- **原版语义**：只与**上一个**读到的名字比较（`proc-setParam.tcl:3521/3530` `if {$wav != "" && $wav != $wavOld && [isExistInRecList $wav]}`），非相邻的重复项会**原样保留**在 recListNew 里，于是 doGenParam 会对同一 wav 生成两遍行。末段再把 v(recList) 里没被列到的追加到尾部（`:3540-3550`）。
- **C# 现状**：`MainWindow.axaml.cs:2883-2892` 用 `!fileOrder.Contains(token, Ordinal)` **全局去重**；`GenParamGenerator.cs:65-82` 只取存在的 id，剩下按字典插入序追加。
- **差异**：重复列表项在 C# 被折叠（旧版会产生重复行）。追加尾部、`.ini` 取 `.` 前段、非 ini 按空白切分、`isExistInRecList` 过滤这四点一致。
- **影响**：只有在 aliasRecList 里重复写同一个名字时才可观察（旧版会生成重复别名行）。C# 行为更合理，但属有意差异，应记录。
- **修复建议**：保持现状，在 `GenParamOptions.FileOrder` 注释里写明「全局去重（旧版仅去相邻重复）」。
- **验证方式**：单测：FileOrder = ["ka","a","ka"] 时结果只有 2 行。

##### P6-DEV-11　`doGenParam` / `genParam` 的次要差异　[P2]
- **原版语义与 C# 现状逐条**：
  1. **进度窗**：Tcl `initProgressWindow` / `updateProgressWindow 100*seq/max "(n / max) (remain: … sec)"` / `deleteProgressWindow`（`:3576/3689-3690/3693`）；C# 无进度窗，`await Task.Run(...)` 期间界面无反馈（MainWindow.axaml.cs:2920-2943）。生成大库时像卡死。
  2. **undo 标签**：Tcl `pushUndo all "" $t(tool,auto,genParam)`（`:3577-3579`）后 `pushUndo agn`（`:3704`）；C# 只 `PushUndo()`（:2968）无标签，Undo 菜单显示通用文案。
  3. **参数值精度**：Tcl 直接把 `genParam(C/E/P/O)` 的**原始字符串**写进 paramU（`:3645-3648`）→ oto.ini 原样保留用户输入；C# 走 `OtoValue.FromValue(...)`（GenParamGenerator.cs:141-144）→ `OtoMath.Cut3` 截到 3 位小数（OtoValue.cs:43-64）。输入 `3.14159` 时旧版写 `3.14159`，C# 写 `3.141`。
  4. **bpm 边界**：Tcl `60000.0/$genParam(bpm)`（`:3585`）在 bpm=0 时抛 Tcl 错误；C# `Math.Max(options.Bpm, 1)`（GenParamGenerator.cs:50）静默当 1bpm（一拍 60 秒）。同理 `initGenParam` 的 bpm=0 在 C# 直接 return（GenParamWindow.axaml.cs:270-274），旧版报错。
  5. **完成后的收尾**：Tcl 还做 `resetDisplay`、`.entpwindow.t configure -rows`、`setCellSelection`、`v(paramChanged)=1`、`paramU(size_1)`、完成消息（`:3693-3702`）；C# 用 `ParamTable.Entries=…` + `SelectedRow=0` + `LoadEntry` + `SetDirty(true)` + 状态栏（:2968-2978），语义等价（行号栏由 `UpdateMessage` 重算，:1034-1043）。
  6. **OREMO 分支**：`genParam` 在执行按钮上按 `sv(appname)=="OREMO"` 改调 `doGenParamForOREMO` + 保存 oto.ini（`:3220-3229`）；C# 无 OREMO 概念 → **不适用**。
  7. **wav 重复读取**：Tcl 只在 `fname != fnameOld` 时重读 wav（而且 :3662 把 `fname` 赋成 `fnameOld`，明显是笔误，导致每行都可能重读），C# 用 `wavProvider` + 缓存（MainWindow.axaml.cs:2919-2943）等价且更快。
  8. **零 mora 行**：两边都为「文件名无假名」补一条空参数行（Tcl `:3671-3682`，C# GenParamGenerator.cs:89-94），一致。
- **影响**：皆为体验/边界级，不改变主流程数值（除第 3 条的写回文本精度）。
- **修复建议**：优先级顺序 1 > 2 > 3；bpm 上下限建议在 UI 校验（`isDouble` 之外加 >0）。
- **验证方式**：实机看长任务是否卡顿；单测断言 C/P/O 传入 `3.14159` 时的写回文本。

##### P6-DEV-12　`jumpRec`（AutoFocus 是否改选中列）　[P2] `[反证]`
- **原版语义**：`jumpRec` 只做三件事：`setCellSelection $row $col $mode`（$col 是**调用方传进来的当前列**）、切 wav/重绘、然后 autoFocus 时**只滚视口、不改选中列**：
  `proc-setParam.tcl:3044-3050`
  ```
  if {$v(sndLength) > 0 && $v(autoFocus) != "none"} {
    if {[array get paramS "$row,$v(autoFocus)"] != "" && …
      $c xview moveto [expr ($paramS($row,$v(autoFocus)) - $v(cWidth)/2.0/$v(wavepps) ) / $v(sndLength)]
  ```
  调用方 `nextList/prevList/nextWav`（`:9225/9243/9256/9269`）传的都是 `$v(listC)`（保持当前列）；`jumpList`（`:9277-9291`）传鼠标点中的列。
- **C# 现状**：`FocusAutoFocusParam` 在滚动之前先 `ParamTable.SelectedColumn = column;`（MainWindow.axaml.cs:4770），把选中列改成 autoFocus 指定的那一列；`MoveRow`（:4707）、`MoveToAdjacentFileId`（:4738）、`OnTableSelectionChanged`（:833）、`ShowSet`（:1322）都会调用它。列映射 1..5 = S/O/P/C/E 与 `kind2c`（`proc-setParam.tcl:8314-8327`）一致；`ScrollSeconds` 的居中与夹取（:4790-4798）与 `xview moveto` 等价。
- **差异**：旧版「换行后选中格仍在用户原来的列，只是波形视图滚到 autoFocus 参数位置」；新版「选中格也被切到 autoFocus 参数列」。
- **影响**：用户按 F6/F7 或点别的行后，光标/选中格跳到另一列（默认 `v(autoFocus)="P"`），接着按 Ctrl+C 复制到的是 P 而不是用户原来的列；纯视觉+操作目标差异，不改数据。
- **与已知结论的关系**：`docs/ALIGN-HANDOFF.md` §4.5 写的是「换行/换 set 后**选列**并把该参数线滚到视口居中」。Tcl 代码（3044-3050）里没有任何改列的语句，改列只发生在 F1–F5 的 `KeyPressF`（`:10440`）和 Alt+F1/F3（`:10472`）。按审计规范 §2.5 在此标 `[反证]`，请主智能体裁决是「保留 C# 现状并修订 HANDOFF 措辞」还是「C# 只滚不选列」。
- **修复建议**：若按代码对齐，删掉 `FocusAutoFocusParam` 里的 `ParamTable.SelectedColumn = column;`（多选保护逻辑保留）；若确认用户要的是「选列」，则把 HANDOFF §4.5 写成「旧版只滚动，新版额外选列」的已知差异。
- **验证方式**：实机：选中 C 列 → 按 F6 换行 → 看选中格是否仍停在 C 列、视图是否居中到 P。

#### E. 自证区

1. 结论：`initGenParam2` 在 C# 里数据源从未接上，按钮把 O/P/C/E 清零（P6-DEV-03）。
   - Tcl 原文：`proc-setParam.tcl:3322-3335` `set O 0 / if {[array names paramU "$v(listSeq),2"] != ""} { set O $paramU($v(listSeq),2) } … set genParam(O) $O`
   - C# 原文：`GenParamWindow.axaml.cs:291` `var current = CurrentSettingProvider?.Invoke() ?? (O: 0d, P: 0d, C: 0d, E: 0d);`；`MainWindow.axaml.cs:2839-2843` 构造 dialog 后只赋 `SaveDir`，全文无 `CurrentSettingProvider =`。
   - 为什么能证明：`CurrentSettingProvider` 是 `Func<…>?`，全仓仅声明（:80）与这一处调用，没有赋值点 → 恒为 null → 恒走 0 分支，且 `SetCalculatedValue` 会把这些 0 写进控件和属性。

2. 结论：UI 的 `genParam(vLow)` 没有进入生成流程（P6-DEV-02）。
   - Tcl 原文：`proc-setParam.tcl:3430` `set vLow [expr $aveP - $genParam(vLow)]`；输入框 `:3142` `entry $f($r).ev -textvar genParam(vLow)`
   - C# 原文：`MainWindow.axaml.cs:2901-2917` 的 `new GenParamOptions { Bpm = …, SearchRangeSeconds = … }` 里没有 VLow；`GenParamGenerator.cs:28` `public double AutoAdjustRenVLowDb { get; init; } = 5;`，使用点 `:248` `var threshold = (sum / count) - Math.Max(vLowDb, 0);`
   - 为什么能证明：唯一读 `dialog.VLow` 的地方是回写字段 `_genVLow`（:2854），而 `AutoAdjustRenVLowDb` 只有默认值 5 → 无论用户输入多少都按 5dB。

3. 结论：C# 的 VCV 生成只覆盖 oto.ini 现有行，旧版覆盖录音文件夹里所有 wav（P6-DEV-01）。
   - Tcl 原文：`proc-setParam.tcl:3601-3603` `set recListMax [llength $v(recList)] … set fid [lindex $v(recList) $recListSeq]`；`v(recList)` 由 `:518-524` `lsort [glob … "$v(saveDir)/*.$v(ext)"]` 铺满。
   - C# 原文：`MainWindow.axaml.cs:2871` `var source = set.File.Entries.ToList();`；`GenParamGenerator.cs:55-58` `foreach (var entry in source) { var id = Morae.FileId(entry.FileName); byFileId.TryAdd(id, entry); }`
   - 为什么能证明：`Generate` 的输出只可能来自 `source`（oto 行），文件系统里未被 oto 引用的 wav 不会进入 `byFileId`。

4. 结论：`getMorae` 对「小字打头」的处理与旧版相反（P6-DEV-06）。
   - Tcl 原文：`proc-setParam.tcl:3850-3855` `set last [expr [llength $morae] -1] / set mora "[lindex $morae $last]$char" / set morae [lreplace $morae $last $last $mora]` —— 空 list 时 `last=-1`，`lreplace` 结果为空 list，字符被丢弃。
   - C# 原文：`Morae.cs:49` `if (IsMora(c) || morae.Count == 0) { morae.Add(c.ToString()); }`
   - 为什么能证明：`|| morae.Count == 0` 专门在「空 list + 小字」时走 add 分支，旧版这里是丢弃分支。

5. 结论：`jumpRec` 的 AutoFocus 在旧版只滚视口、不改选中列（P6-DEV-12，`[反证]`）。
   - Tcl 原文：`proc-setParam.tcl:3035` `setCellSelection $row $col $mode`；`:3045-3048` 只有 `$c xview moveto …`，函数体内无第二次 `setCellSelection`。
   - C# 原文：`MainWindow.axaml.cs:4770` `ParamTable.SelectedColumn = column;`（随后才在 :4790-4798 设 `Canvas.ScrollSeconds`）。
   - 为什么能证明：Tcl 的列只来自参数 `$col`（调用方传 `$v(listC)` 或鼠标列），autoFocus 只参与 `paramS(...)` 取值 → 不可能改列；而 C# 显式赋值 SelectedColumn。

---

## 2.7 proc：裁 WAV / 零点 / F9 / F8 / BPM / 搜索 / UST（19）

### P7（裁剪 / 清零 / 合成试听 / BPM / 先行发声 / 检索 / ust 导入）审计

> 审计员：aud-p7b　时间：2026-12-07
> 覆盖：19 个 proc（`scope-P7.txt`），Tcl 行号取自 `.audit\tcl-utf8\proc-setParam.tcl`（UTF-8 副本，与原文逐行一致）
> 说明：本轮只读；所有 C# 行号均来自实际读到的 `src\SetParam.App\**`、`src\SetParam.Core\**`。

#### 结论统计
- ok: 2　偏差: 17　缺失: 0　不适用: 0　未验证: 0

#### A. 明细表

| # | proc | Tcl 行 | 职责（一句话） | C# 对应（文件:方法） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `cutWav` | 2136-2176 | 两侧裁剪秒数输入窗（L/R/adjSE） | `CutWavWindow`（CutWavWindow.axaml.cs:30-135）+ `MainWindow.OpenCutWav`（MainWindow.axaml.cs:2154-2166） | 偏差 |
| 2 | `doCutWav` | 2181-2262 | 逐个 wav 两端裁掉 L/R 秒并按 adjSE 修 S/E | `MainWindow.OpenCutWav`（MainWindow.axaml.cs:2167-2295）+ `AudioTools.Trim`（AudioTools.cs:61-76）+ `WavWriter.Write`（WavWriter.cs:12-46） | 偏差 |
| 3 | `zeroCross` | 2267-2343 | 5 项校正目标 + 全文件/选区两个执行按钮 | `ZeroCrossWindow`（ZeroCrossWindow.axaml.cs:35-126）+ `MainWindow.OpenZeroCross`（MainWindow.axaml.cs:2298-2319） | 偏差 |
| 4 | `autoFocusSettings` | 2348-2370 | 换行后自动聚焦的参数种类（含 none） | `AutoFocusWindow`（AutoFocusWindow.axaml.cs:25-113）+ `MainWindow.OpenAutoFocus/LoadAutoFocus`（MainWindow.axaml.cs:2422-2490） | ok |
| 5 | `doZeroCross` | 2376-2485 | 把 S/C/E/P/O 移到右上穿零点 | `MainWindow.ApplyZeroCross`（MainWindow.axaml.cs:2358-2420）+ `AudioTools.FindUpwardZeroCrossing`（AudioTools.cs:83-114） | 偏差 |
| 6 | `cutBlankConfirm` | 2490-2501 | 打开 F9 功能时的确认框（拒绝则关闭功能） | `MainWindow.ToggleCutBlank`（MainWindow.axaml.cs:1953-1968） | ok |
| 7 | `cutBlank` | 2506-2576 | F9：裁掉每行 S..E 之外的部分并把 S 归 0 | `MainWindow.CutBlank`（MainWindow.axaml.cs:1971-2121） | ok |
| 8 | `playSyn` | 2581-2634 | 调 resampler 合成当前行并播放/停止 | `MainWindow.PlaySyn`（MainWindow.axaml.cs:4010-4187） | 偏差 |
| 9 | `synTestWindow` | 2639-2715 | 合成测试参数窗（引擎/音高/CSpeed/长度/音量/flag/mod） | `SynTestWindow`（SynTestWindow.axaml.cs:63-333）+ `MainWindow.OpenSynTest`（MainWindow.axaml.cs:2492-2548） | 偏差 |
| 10 | `setBPMWindow` | 2720-2796 | 时间轴单位（Sec./Bar）+ BPM + offset 设置与校验 | `BpmWindow`（BpmWindow.axaml.cs:45-240）+ `MainWindow.OpenBpm`（MainWindow.axaml.cs:2562-2580） | 偏差 |
| 11 | `uttTimingSettings` | 2801-2871 | 先行发声检查设置窗（click/tempo/preCount/mix） | `UttTimingWindow`（UttTimingWindow.axaml.cs:64-303）+ `MainWindow.OpenUttTiming`（MainWindow.axaml.cs:2550-2560） | 偏差 |
| 12 | `doUttTimingSettings` | 2876-2908 | 校验 preCount 并把 click 裁成一拍后拼成节拍串 | 内联进 `UttTimingWindow.ValidateAndNotifyAsync`（UttTimingWindow.axaml.cs:267-295）+ `UttTimingMixer.LoadClickSamples/BuildMulti`（UttTimingMixer.cs:47-162） | 偏差 |
| 13 | `playUttTiming` | 2913-3006 | F8：click 预拍 + 各行 S..E 对齐混音播放 | `MainWindow.PlayUttTiming`（MainWindow.axaml.cs:4216-4318）+ `CollectUttTimingRows`（4321-4338）+ `UttTimingMixer.BuildMulti`（UttTimingMixer.cs:47-124） | 偏差 |
| 14 | `searchParam` | 4099-4135 | 检索窗（关键字/方向/匹配方式） | `SearchWindow`（SearchWindow.axaml.cs:29-121）+ `MainWindow.OpenSearch`（MainWindow.axaml.cs:2627-2639） | 偏差 |
| 15 | `doSearchParam` | 4140-4146 | 方向分发：0→Prev，1→Next | `MainWindow.OpenSearch`（MainWindow.axaml.cs:2638）→ `DoSearch`（2641-2685） | 偏差 |
| 16 | `doSearchParamPrev` | 4151-4206 | 向上（行号递减）检索 + 环绕 + 未命中提示 | `MainWindow.DoSearch`（MainWindow.axaml.cs:2641-2685，`forward=false` 调用点 4515/4519 与 865） | 偏差 |
| 17 | `doSearchParamNext` | 4211-4266 | 向下（行号递增）检索 + 环绕 + 未命中提示 | `MainWindow.DoSearch`（MainWindow.axaml.cs:2641-2685，`forward=true` 调用点 862/4515/4519） | 偏差 |
| 18 | `readUstFile` | 6455-6481 | ust 导入窗（模式按钮 + limit + comment） | `ReadUstWindow`（ReadUstWindow.axaml.cs:44-146）+ `MainWindow.OpenReadUst`（MainWindow.axaml.cs:2989） | 偏差 |
| 19 | `doReadUstFile` | 6486-6631 | 解析 ust 的 Lyric，按 limit 截断，写注释或删行 | `MainWindow.OpenReadUst`（MainWindow.axaml.cs:2982-3117）+ `AliasTools.MatchesLyric`（AliasTools.cs:77-86） | 偏差 |

#### D. 偏差详情

##### P7-DEV-01　`cutWav`　[P2]
- **原版语义**：`ctWav(L)/ctWav(R)/ctWav(adjSE)` 是全局量，只在 `globalVar.tcl` 初始化一次（`globalVar.tcl:285-289`：L=0、R=0、adjSE=1），窗口每次都绑定到同一组变量（`proc-setParam.tcl:2146`、`2154`、`2161`），所以**重开窗口沿用上次输入**。
- **C# 现状**：`OpenCutWav` 每次 `new CutWavWindow("0", "0", true)`（MainWindow.axaml.cs:2161），窗口内 `_snapshot*` 也只服务本次 Cancel（CutWavWindow.axaml.cs:30-43）。
- **差异**：上次输入的 L/R/adjust 勾选在关窗后丢失，重开回到 0/0/勾选。
- **影响**：连续给多个声库裁剪同样秒数时每次都要重输。
- **修复建议**：`MainWindow` 加 `_cutWavL/_cutWavR/_cutWavAdjSE` 三个字段，打开时传入、返回 true 时回填（与 `_syn*` 同法）。
- **验证方式**：可单测（构造 → 改值 → 关闭 → 重开断言属性）；或实机连续两次打开窗口看输入是否保留。

##### P7-DEV-02　`doCutWav`　[P2]
- **原版语义**：只校验 `L/R` 是数字且 ≥0（`proc-setParam.tcl:2187`），`L==R==0` 直接返回（2192）；随后 `set cutS [expr int($L * $v(sampleRate))]`（2202）、`set cutE [expr $len - int($R * $v(sampleRate))]`（2219）后 `sWork crop`（2220）——**没有 L+R < 时长 的保护，也没有取整方式之外的钳制**。
- **C# 现状**：`OpenCutWav` 增加 `if (left + right >= wav.DurationSeconds)` 就跳过该文件并计入 `skipped`（MainWindow.axaml.cs:2206-2209），并用 `Math.Round` 换算样本（2211-2212）、`AudioTools.Trim` 内部再 `Math.Clamp`（AudioTools.cs:69-70）。
- **差异**：① 旧版对"裁过头"没有任何拦截（`crop` 会抛错，整个循环中断、已裁的文件无法回滚）；C# 逐文件跳过并汇总提示。② 取整 `int()`（截断）vs `Math.Round`（四舍五入），边界差 1 帧。
- **影响**：正常输入下听感无差；裁过头时旧版是"部分文件被改 + 报错"，新版是"全部跳过 + 列清单"。
- **修复建议**：保留现状（旧行为属缺陷），但把 skip 文案写清"未裁"；若要逐帧对齐可把 `Math.Round` 改成 `(int)(left * rate)`。
- **验证方式**：可单测（L+R == duration 时文件名进 skipped 且文件未被改）；实机比对 1 帧级波形起点。

##### P7-DEV-03　`zeroCross`　[P2]
- **原版语义**：5 个 checkbutton 直接绑 `pZeroCross(S/C/E/P/O)`（`proc-setParam.tcl:2284`、`2293`、`2301`、`2309`、`2317`），默认全 1（`globalVar.tcl:347-352`，且 `pZeroCross` 在 `startup(arrayForInitFile)` 里 = 跨会话保留）；"Apply selected region" 执行后**不关窗**（2337 `#destroy $zcwindow` 被注释）。
- **C# 现状**：`OpenZeroCross` 每次 `new ZeroCrossWindow(true, true, true, true, true)`（MainWindow.axaml.cs:2305）；两个按钮都 `Close(true)`（ZeroCrossWindow.axaml.cs:72-84）。
- **差异**：① 勾选状态不保留（会话内 + 重启都丢）。② "Apply selected region" 执行后窗口关闭，无法连点。
- **影响**：反复校正不同参数时要重新勾选；选区模式下要多开几次窗口。
- **修复建议**：`MainWindow` 保存 `_pZeroCross[5]` 并在构造时传入/回填；选区模式执行后不 `Close`（改为事件通知调用方，与 `BpmWindow.RedrawScaleRequested` 同法）。
- **验证方式**：可单测（构造→改勾选→关闭→重开断言）；实机点选区按钮确认窗口仍开着。

##### P7-DEV-04　`doZeroCross` 的 `sel` 范围　[P1]
- **原版语义**：`sel` 模式取**当前矩形选区的所有行**：
  `foreach pos [getCurSelection] { set r [lindex [split $pos ","] 0]; ... lappend targetList $r }`（`proc-setParam.tcl:2396-2401`），随后 `foreach r $targetList { ... }`（2414）逐行校正；undo 也按 `rct` 记 `%d,1,%d,5`（2408-2410）。
- **C# 现状**：`dialog.Scope == ZeroCrossScope.SelectedRegion && _currentEntry is not null ? new List<OtoEntry> { _currentEntry } : _currentSet.File.Entries.ToList()`（MainWindow.axaml.cs:2317-2319）。
- **差异**：选区模式只处理**当前行**，多行/跨行矩形选区里其它行被忽略；`PushUndo()`（2325）仍是整表快照，语义与旧版的"仅 S..E 列"也不同。
- **影响**：选中 10 行点"Apply selected region"，只有光标所在行被校正，用户会以为其余 9 行已处理。
- **修复建议**：`OpenZeroCross` 里按 `ParamTable.GetSelectedCells()` 取行去重（与 `CutBlank`/`CollectUttTimingRows` 同法）映射成 `OtoEntry` 列表；行数为 0 时退回当前行。
- **验证方式**：可单测（伪造 3 行选区，断言 3 行 S 都被改）；实机框选多行后执行。

##### P7-DEV-05　`doZeroCross` 的 F0 估计起点　[P2]
- **原版语义**：先用固定半区间构造搜索窗 `set halfRange [expr int(0.06 * $v(sampleRate) / 2)]`、`set st [expr $val - $halfRange]`（`proc-setParam.tcl:2428-2431`），**从 `st` 开始**做 `sWork pitch -method ESPS -start $st -end $en -framelength 0.01 -windowlength 0.01 -maxpitch 800`（2434-2435），取第一帧 `f0now`；若 >0 才用 `1.5/f0now` 重设半区间（2444）。
- **C# 现状**：`var f0 = PitchRenderer.EstimateF0At(wav, Math.Max(sample - (half / 2), 0));`（MainWindow.axaml.cs:2384），`half = 0.03*rate`，即分析起点是 `sample - 0.015*rate`，而旧版是 `sample - 0.03*rate`。
- **差异**：F0 分析窗整体后移半个窗宽（约 15 ms）；`EstimateF0At` 内部是归一化自相关（PitchRenderer.cs:80-87），与 Snack 的 ESPS 是否等价本轮**未能验证**（缺一条实测对照）。
- **影响**：辅音/静音边界处 `f0now` 可能不同 → 半区间不同 → 选到的上穿零点不同（最多偏移一个基音周期）。
- **修复建议**：把调用点改成 `EstimateF0At(wav, Math.Max(sample - half, 0))`，与 Tcl 的 `-start $st` 对齐；ESPS 等价性另开单测（同一 wav、同一 st，比对 f0 相对误差 < 2%）。
- **验证方式**：可单测（构造已知周期信号，断言两处起点得到的 f0 差）；实机挑一段清音 + 一段弱辅音对比校正结果。

##### P7-DEV-06　`playSyn`　[P2]
- **原版语义**：只有在"合成音正在播放"（`if $v(playSynStatus)`，`proc-setParam.tcl:2592`）时才停并返回；引擎缺失时弹 `t(playSyn,errMsg)` = "Synthesis Engine is not selected"（2585-2588）；合成期间开进度窗（2620-2625）。
- **C# 现状**：`if (AudioPlayback.IsPlaying)` 就停（MainWindow.axaml.cs:4012-4019）——`IsPlaying` 是**全局**播放标志（AudioPlayback.cs:20），F8 序列播放、区间试听、整段播放都会置位；没有进度窗（4057-4177 直接跑进程）；引擎缺失文案为 "Synthesis engine is not configured."（4032）。
- **差异**：① 播放 S-E / F8 过程中按 F10 会**停掉那个播放**并提示 "stopped"，而旧版会继续合成播放（`playSynStatus` 只跟踪合成音）。② 无进度反馈，resampler 慢时界面只有状态栏。③ 文案细节不同。
- **影响**：误停用户正在听的试听；长合成时以为程序卡住。
- **修复建议**：加 `_synPlaybackActive` 标志（合成播放专用）替代 `AudioPlayback.IsPlaying` 判定；合成期间复用 `ProgressWindow.Show/Hide`。
- **验证方式**：可单测（模拟 IsPlaying=true 且 _synPlaybackActive=false 时不应走 stop 分支，需先抽方法）；实机先 Ctrl+F1 播区间再按 F10。

##### P7-DEV-07　`synTestWindow`　[P2]
- **原版语义**：CSpeed（`proc-setParam.tcl:2685`）、音量（2698）、mod（2711）三个 entry **没有 `-validate`**，任意文本原样进 `v(...)`；只有长度有 `-validate all -validatecommand {isDouble %P}`（2692）。引擎默认值只在 `globalVar.tcl:195-199` 探测 `Program Files (x86)/UTAU`、`Program Files/UTAU`，都没有则 `指定なし`。
- **C# 现状**：四个输入都走 `AttachDoubleText`（SynTestWindow.axaml.cs:175-179、209-244），非数字/空串会被回退；`DefaultSynEngine` 额外探测 `E:\UTAU\resampler.exe`（253-273）。
- **差异**：① 旧版允许 CSpeed/音量/mod 填非数字（由 resampler 自己报错），C# 在输入阶段就拒绝——顺手输入 `-` 或清空会被弹回。② 默认引擎多了一个开发机路径 `E:\UTAU`，在别的机器上无副作用，但属于环境相关硬编码。
- **影响**：细节体验差异；不会写坏数据。
- **修复建议**：把 CSpeed/Volume/Mod 改成自由文本（照抄旧版无 validate），合法性留给 `PlaySyn` 的 `SynNumber` 兜底（MainWindow.axaml.cs:4193-4197 已具备）；删除 `E:\UTAU` 候选。
- **验证方式**：可单测（窗口内输入 "abc" 断言属性为 "abc"）；实机试。

##### P7-DEV-08　`setBPMWindow`　[P1]
- **原版语义**：`v(timeUnit)` 绑在两个 radio 上（`proc-setParam.tcl:2735-2736`，取值 `Sec.`/`Bar`），点 OK/Apply 后 `Redraw scale`（2767、2785）立即按所选单位重画；`v(bpm)/v(bpmTmp)/v(bpmOffset)/v(bpmOffsetTmp)` 都是全局量（`globalVar.tcl:184-187`），重开窗口时 tmp 仍等于已提交值；Cancel 只把 tmp 拉回 `v(bpm)/v(bpmOffset)`（2787-2790）。
- **C# 现状**：`OpenBpm` 每次 `new BpmWindow("Sec.", "120", "0", "120", "0")`（MainWindow.axaml.cs:2564），返回 true 后无条件 `Canvas.TimeAxisBars = true;`（2577），**从不读 `dialog.TimeUnit`**；`Canvas.Bpm/BpmOffsetSeconds` 只在 OK 分支写入（2567-2575），`RedrawScaleRequested` 无人订阅（BpmWindow.axaml.cs:34、153；grep 全仓仅此两处）。
- **差异**：① 在 BPM 窗里选 "Second"（TimeUnit="Sec."）点 OK，时间轴仍然是 Bar。② 上次设的 BPM/offset 不保留：重开窗口显示 120/0，再点 OK 会把用户的 90 改回 120。③ Apply 按钮提交后没有重画请求（事件没接线）。④ `Canvas.Bpm/BpmOffsetSeconds/TimeAxisBars` 不落 `settings.json`（grep `Bpm` 只命中 ParamCanvas 字段与 GenParam），重启丢。
- **影响**：时间轴单位切不回来、BPM 被静默重置、Apply 点了没反应、重启回到 120。
- **修复建议**：`MainWindow` 保存 `_timeUnit/_bpm/_bpmOffset/_bpmTmp/_bpmOffsetTmp` 并在打开时传入、返回后回填；按 `dialog.TimeUnit` 设 `Canvas.TimeAxisBars`；订阅 `RedrawScaleRequested` 调 `Canvas.InvalidateVisual()`；把三项写进 `SetParamSettings` 持久化。
- **验证方式**：可单测（BpmWindow 属性 ↔ Commit 行为）；实机：设 90 → 重开窗口看是否 90 → 选 Second 点 OK 看轴刻度。

##### P7-DEV-09　`uttTimingSettings`　[P2]
- **原版语义**：所有控件 `-textvar` 直接绑 `uttTiming(...)`（`proc-setParam.tcl:2821`、`2832`、`2839`、`2811`），改字即改全局量；Cancel 用打开时备份整体还原（`array set uttTiming [array get uttTiming_bk]`，2848）；Apply 调 `doUttTimingSettings` 真正生效（2851）；Escape 只 destroy（2806）。
- **C# 现状**：`UttTimingWindow` 把值放在窗口属性里，`MainWindow.OpenUttTiming` 只在 `ShowDialog<bool>()` 为 true（点 OK）时才回填 `_uttTempo/_uttPreCount/_uttMix/_uttClickWav`（MainWindow.axaml.cs:2550-2559）；`ApplyRequested` 无人订阅（UttTimingWindow.axaml.cs:43、189）；关闭时无条件写 `utttiming.json`（106-116）。
- **差异**：① 改完值直接按 Escape/关闭 → 旧版立即生效（因为绑定是活的），C# 要等下次打开窗口再从 json 读回来，本次会话 F8 仍用旧值。② Apply 校验后只抛事件，没有任何方接收 → 点了等于没点。③ 多了一个旧版没有的持久化文件（可接受）。
- **影响**：改 tempo 后按 Escape 再按 F8，听到的还是旧速度；Apply 按钮形同虚设。
- **修复建议**：`OpenUttTiming` 订阅 `ApplyRequested`，在处理里立刻把窗口属性回填到 `_uttTempo/_uttPreCount/_uttMix` 并保存 click 路径；或直接改成"关闭即回填"（照抄旧版活绑定语义）。
- **验证方式**：可单测（Apply 后断言 MainWindow 字段变化，需把字段访问开 internal）；实机改 tempo → Apply → 直接 F8。

##### P7-DEV-10　`doUttTimingSettings` 的 click 裁剪与拼接　[P1]
- **原版语义**：
  `set beatLength [expr int($v(sampleRate) * 60.0 / $uttTiming(tempo))]`（`proc-setParam.tcl:2896`）；随后 `oneClick crop 0 [expr $beatLength -1]`（2897）、`uttTiming(clickSnd) read ...` + 单声道化 + `crop 0 [beatLength-1]`（2899-2903），再 `for {set i 0} {$i < $preCount} {incr i} { uttTiming(clickSnd) concatenate oneClick }`（2904-2906）——**click 被裁成恰好一拍，再拼成 preCount+1 拍**。
- **C# 现状**：`UttTimingMixer.LoadClickSamples` 只做单声道 + 重采样，**没有按拍裁剪**（UttTimingMixer.cs:131-162）；`BuildMulti` 用 `click.Length` 当预卷长度、并把整段 click 在每个 `beatIndex*beat` 处叠加（60-62、75、106-113）。
- **差异**：`click.wav` 实测是 **2.000 s 单声道 44.1 kHz**（`ref-b170506\...\guideBGM\click.wav`，读 RIFF 头得到 data=176400 帧）。tempo=100 时一拍 0.6 s：旧版 click 串长 = 4×0.6 = 2.4 s 且每拍只有 0.6 s 的 click；C# 每拍都叠一段 2 s 的 click（互相重叠），且 `mixStart = pre*beat - sandP + clickLength` 用的是 2.0 s 而不是 2.4 s。
- **影响**：F8 的节拍器变成连续重叠的长音，人声起点比旧版早约 0.4 s，先行发声检查的判据整体失真（越靠后的行偏差越明显）。
- **修复建议**：`BuildMulti` 里先按 `beat = round(rate*60/tempo)` 把 click 截成 `[0, beat)`（并至少 1 帧），预卷长度改用 `(pre+1)*beat`；若 click 比一拍短，按旧版行为仍是"拼接"（concat）而不是留空。
- **验证方式**：可单测（构造 20 ms click + tempo 100，断言输出中每拍起点振幅相等、且人声第一个样本出现在 `(pre+1)*beat - (P-S)`）；实机 F8 听节拍是否"哒-哒-哒"而不是糊成一片。

##### P7-DEV-11　`playUttTiming`　[P2]
- **原版语义**：超过 20 行时弹 `t(playUttTiming,msg)` = "Only 20 voices or less can be played at a time.  First 20 voices are played." 并截断（`proc-setParam.tcl:2937-2942`）；若 `uttTiming(clickSnd)` 为空会**自动调 `doUttTimingSettings`**，返回 1（preCount 越界）则直接返回（2951-2954）；播放中再按 F8 显示 `t(playUttTiming,stopMsg)`（2919-2925）；单行时 `showPlayMark 1`（3002-3004）。
- **C# 现状**：超 20 行提示文案是 "Up to 20 rows can be checked at once."（MainWindow.axaml.cs:4244）+ `rows.RemoveRange`（4241-4245）；click 读不到直接由 `UttTimingMixer` 合成短音（MainWindow.axaml.cs:4253-4255、UttTimingMixer.cs:61），**不会**去校验 preCount；停止提示统一 "stopped"（4224）；无 play mark。
- **差异**：① 文案不同。② preCount 越界在 F8 路径上不再被拦截（旧版会因为 `doUttTimingSettings` 返回 1 而中止播放）；`BuildMulti` 里 `Math.Clamp(preCount,0,MaxRows)`（UttTimingMixer.cs:63）静默夹住。③ 播放标记未实现——`ALIGN-HANDOFF.md:188` 已把"播放游标"列入"明确不做"，此处记 **不适用**，不算偏差。
- **影响**：用户在设置窗填了 25 拍后按 F8，旧版会弹错中止，新版直接按 20 拍播。
- **修复建议**：`PlayUttTiming` 开头对 `_uttPreCount` 做 `0..20` 校验并弹 `T("Please set the click counts to 20 or less.")` 后返回；超 20 行文案改成旧版原句。
- **验证方式**：可单测（preCount="25" 时不应产生播放调用）；实机看提示框文本。

##### P7-DEV-12　`doSearchParam` 的方向映射反了　[P1]
- **原版语义**：`proc doSearchParam {{direction 1}} { if $direction { doSearchParamNext } else { doSearchParamPrev } }`（`proc-setParam.tcl:4140-4146`）。窗口里 `rup`（文字 "Find Forward"）的 value 是 **0**、`rdown`（"Find Backward"）是 **1**（4117-4120），Find 按钮与 Return 都传 `$v(sdirection)`（4114、4132）。而 `v(sdirection)` 的注释是 `1=下。0=上。`（`setParam.tcl:142`），即 **选 "Find Forward" → 行号递减（往表头方向）**。快捷键侧同样：Ctrl+G/N → `doSearchParam 1`（Next，行号递增），Ctrl+Shift+G/N → `doSearchParam 0`（Prev）（`setParam.tcl:417-420`、`871-874`）。
- **C# 现状**：`DoSearch(keyword, forward: _searchDirection == 0, ...)`（MainWindow.axaml.cs:2638），而 `DoSearch` 内 `var step = forward ? 1 : -1;`（2672）→ `_searchDirection == 0` 时行号**递增**（Next）。快捷菜单侧却是反的写法：`find-again → forward: true`、`find-prev → forward: false`（862-866），Ctrl+G 用 `forward: !shift`（4515/4519）。
- **差异**：同一个 `v(sdirection)=0`，从检索窗按 Find 走 Next（向下），从 Ctrl+Shift+G 走 Prev（向上）——窗口路径与 Tcl 相反，且与 C# 自己的 `SearchWindow` 注释矛盾（SearchWindow.axaml.cs:129-130 写的是 "SDirection != 0 → doSearchParamNext"）。
- **影响**：在检索窗选 "Find Forward" 找下一个匹配，实际跳到**下方**的结果（旧版是上方）；选择 "Find Backward" 则相反。
- **修复建议**：`OpenSearch` 改成 `DoSearch(_keyword, forward: _searchDirection != 0, _searchMatch == "sub")`（与 862/4519 的语义统一）。
- **验证方式**：可单测（把 `DoSearch` 的选行结果抽成纯函数，给定 sdirection=0 断言选中行 < 当前行）；实机：第 5 行开检索，选 Find Forward，命中行应为 1..4。

##### P7-DEV-13　`doSearchParamPrev` / `doSearchParamNext`　[P2]
- **原版语义**：检索范围是 **paramU 的 0..paramUsizeC-1 全部 8 列**（`paramUsizeC=8`，`setParam.tcl:156`；循环 `for {set c ...} {$c < $paramUsizeC}`，`proc-setParam.tcl:4170`、`4230`），即文件名、S/C/E/P/O 的**数值文本**、别名、注释都会命中；匹配用 `$v(keyword) == $paramU($r,$c)`（full）或 `[string first $v(keyword) $paramU($r,$c)] >= 0`（sub）（4172-4173），**区分大小写**；命中后 `jumpList .entpwindow.t 0 0 0 $r $c` 定位到**具体单元格**（4176、4236）。
- **C# 现状**：`Match` 只看 `e.FileId / e.Alias / e.Comment`（MainWindow.axaml.cs:2655-2670），数值列（S/O/P/C/E）不参与；比较用 `StringComparison.OrdinalIgnoreCase`（2665-2666）；命中只设 `ParamTable.SelectedRow` + `EnsureRowVisible`（2678-2679），不定位列。
- **差异**：① 输入 "100" 找 S=100 的行，旧版命中，C# 找不到。② 区分大小写 → C# 更宽松（"KA" 能命中 "ka"）。③ 定位粒度：行 vs 单元格（旧版会跳到命中那一列）。
- **影响**：按数值检索失效；大小写敏感的用户查到旧版查不到的行。
- **修复建议**：`Match` 增加 5 个参数列的 `ToString()` 文本比较；比较改成 `StringComparison.Ordinal`；命中后把列也带出来（`ParamTable` 若有选择单元格 API 就设列，否则至少保证行内选中项一致）。
- **验证方式**：可单测（keyword="100" 命中 S=100 的行；"ka" 不命中 "KA"）；实机对照。

##### P7-DEV-14　`searchParam` 窗口形态　[P2]
- **原版语义**：非模态 toplevel（`proc-setParam.tcl:4108`，无 grab），Find/Return 后窗口**保持打开**可连续搜；已打开时 `raise`+`focus` 输入框（4103-4107）；未命中弹 messagebox（`t(searchParam,doneTitle)`="Finished"、`t(searchParam,doneMsg)`="Not Found."，4199-4200）。
- **C# 现状**：`ShowDialog<bool>` 模态，Find/Return 即 `Close(true)`（SearchWindow.axaml.cs:62、98-102），`OpenSearch` 关窗后才执行一次 `DoSearch`（MainWindow.axaml.cs:2630-2638）；未命中只 `SetStatus(T("Not Found."))`（2684），不弹框。
- **差异**：① 每次检索都要重开窗口（旧版窗口常驻、可反复 Return）。② 未命中提示从模态框降级为状态栏。
- **影响**：连续"找下一个"的操作路径变长；状态栏提示容易被忽略。
- **修复建议**：把检索窗改成非模态 `Show()` + 在窗口内直接调用 `DoSearch`（或调用方订阅事件），未命中按旧版弹 `TkMessageBox.ShowAsync(..., "Not Found.", "Finished", "OK")`。
- **验证方式**：实机（开窗 → Find 未命中 → 看是否弹框且窗口仍在）。

##### P7-DEV-15　`readUstFile`　[P2]
- **原版语义**：`v(readUstFileLimit)`/`v(readUstFileComment)` 是全局量（`globalVar.tcl:343-344`），entry 直接 `-textvar`（`proc-setParam.tcl:6470`、`6472`），重开窗口沿用；`grab $ruWindow` 模态（6463）；文件对话框只给 `.ust` 与 All Files 两种过滤（6498-6499）。
- **C# 现状**：`OpenReadUst` 每次 `new ReadUstWindow("0", "")`（MainWindow.axaml.cs:2989）；文件过滤多了 `"*.tmp"`（3001）。
- **差异**：① limit/comment 上一次输入不保留。② `.ust` 过滤器额外接受 `*.tmp`（更宽松，不阻断正确用法）。
- **影响**：反复导入同一 ust 时要重填 limit/注释。
- **修复建议**：`MainWindow` 存 `_readUstLimit/_readUstComment` 并传入/回填；去掉 `*.tmp` 模式。
- **验证方式**：可单测（构造→改值→关闭→重开）；实机看文件过滤器。

##### P7-DEV-16　`doReadUstFile`　[P2]
- **原版语义**：`Lyric` 去重后逐行匹配（`proc-setParam.tcl:6517-6524`、6533-6560）；limit 判定 `if {$v(readUstFileLimit) > 0 && $v(readUstFileLimit) < $chofuku} break`（6553）；mode 1 时若重建后 `paramUsizeNew <= 1` 弹 `t(readUstFile,errMsg)` 并 `cancelUndo`（6605-6610）；mode 1 成功后 `set v(paramChanged) 0`（6625）；文件里没有 Lyric 时不报错（mode 0 只是什么都不改，mode 1 走上面的"构造失败"分支）。
- **C# 现状**：`lyrics.Count == 0` 直接弹 "No Lyric lines were found in the ust file." 返回（MainWindow.axaml.cs:3021-3025）；limit 用 `int.TryParse`，失败当 0（3027-3030）；`targetCount == 0` 才报错（3066-3071），只匹配到 1 行时会成功把它留下；成功一律 `SetDirty(true)`（3115）。
- **差异**：① 无 Lyric 时多了一次旧版没有的报错（旧版 mode 0 静默）。② 恰好剩 1 行：旧版判"列构建失败"且**不改动**，C# 会删成 1 行。③ limit 填非数字：旧版 `> 0` 比较会抛 Tcl 错误中止，C# 当 0=不限。④ `v(paramChanged)`：旧版置 0（不提示保存），C# 置 dirty（提示保存）——按 `globalVar.tcl:181` 的定义（1=未保存），C# 更安全，旧版更像 bug。
- **影响**：极端输入下提示/落盘行为不同；正常 ust 无影响。
- **修复建议**：删除 "No Lyric lines" 的早退（改为 `lyrics.Count==0` 时 mode 0 直接返回、mode 1 走 `targetCount==0` 分支）；`targetCount` 判定改成"保留行数 <= 1 即报错并不改"；limit 非数字按旧版抛错或统一按 0（需主智能体定调）。
- **验证方式**：可单测（构造 ust 只含 1 个已存在 Lyric，断言不修改列表并报错）；实机试 0 Lyric 的 ust。

#### E. 自证区

1. **结论：检索窗的方向映射与旧版相反（P7-DEV-12）**
   - Tcl 原文：`proc-setParam.tcl:4140-4145` `proc doSearchParam {{direction 1}} { if $direction { doSearchParamNext } else { doSearchParamPrev } }`；`proc-setParam.tcl:4117-4120` `radiobutton $f2.rup -variable v(sdirection) -value 0 -text $t(searchParam,rup)`、`radiobutton $f2.rdown ... -value 1`；`setParam.tcl:142` `set v(sdirection) 1 ;# 検索する方向。1=下。0=上。`
   - C# 原文：`MainWindow.axaml.cs:2638` `DoSearch(_keyword, _searchDirection == 0, _searchMatch == "sub");`；`MainWindow.axaml.cs:2672-2675` `var step = forward ? 1 : -1; ... index = ((ParamTable.SelectedRow + (i * step)) % count + count) % count;`
   - 为什么能证明：`v(sdirection)=0` 在 Tcl 走 `doSearchParamPrev`（`incr r -1`，行号递减，见 4169），在 C# 走 `step=+1`（行号递增）；同一 radiobutton 语义产生相反的行移动，且 C# 的 `find-prev`（862-866）用的是相反布尔，证明这是调用点笔误而非另一种约定。
2. **结论："Apply selected region" 在 C# 只处理当前行（P7-DEV-04）**
   - Tcl 原文：`proc-setParam.tcl:2396-2401` `foreach pos [getCurSelection] { set r [lindex [split $pos ","] 0] ... lappend targetList $r }`；`2414` `foreach r $targetList {`
   - C# 原文：`MainWindow.axaml.cs:2317-2319` `var targets = dialog.Scope == ZeroCrossScope.SelectedRegion && _currentEntry is not null ? new List<OtoEntry> { _currentEntry } : _currentSet.File.Entries.ToList();`
   - 为什么能证明：旧版 `targetList` 来自整个 `getCurSelection`（多行），C# 选区分支硬编码单元素列表，二者处理行数不同；`PushUndo()`（2325）也无法区分列范围。
3. **结论：F8 的 click 未按拍裁剪，且对齐偏移用错长度（P7-DEV-10）**
   - Tcl 原文：`proc-setParam.tcl:2896-2897` `set beatLength [expr int($v(sampleRate) * 60.0 / $uttTiming(tempo))]` / `oneClick crop 0 [expr $beatLength -1]`；`2903-2906` `uttTiming(clickSnd) crop 0 [expr $beatLength -1]` + `for {set i 0} {$i < $uttTiming(preCount)} {incr i} { uttTiming(clickSnd) concatenate oneClick }`；`2968` `set mixStart [expr $uttTiming(preCount) * $beatLength - $SandP + [sndUtt length]]`
   - C# 原文：`UttTimingMixer.cs:61-62` `var click = clickSamples is { Length: > 0 } ? clickSamples : BuildClick(rate); var clickLength = click.Length;`；`75` `var mixStart = (pre * beat) - sandP + clickLength;`；`108-112` 每个 `beatIndex*beat` 都把整段 click 叠上去
   - 为什么能证明：旧版的 click 串长恒为 `(preCount+1)*beatLength`，C# 用原始 click 长度作偏移并整段叠加；仓库内 `guideBGM\click.wav` 实测 2.000 s（44.1 kHz/16 bit/data=176400），tempo=100 时一拍 0.6 s，两者不可能等价。
4. **结论：BPM 窗的 `v(timeUnit)` 回写被丢弃（P7-DEV-08）**
   - Tcl 原文：`proc-setParam.tcl:2735-2736` `radiobutton $fr.rsec ... -variable v(timeUnit) -value "Sec."` / `-value "Bar"`；`2767`、`2785` 两处 `Redraw scale`
   - C# 原文：`MainWindow.axaml.cs:2564` `var dialog = new BpmWindow("Sec.", "120", "0", "120", "0");`；`2577` `Canvas.TimeAxisBars = true;`（全函数无 `dialog.TimeUnit` 读取）
   - 为什么能证明：`TimeUnit` 属性只在 `BpmWindow` 内部被 radio 写入（BpmWindow.axaml.cs:109-110），调用方从不读取；OK 分支无条件置 Bar，因此选 "Second" 无效果。
5. **结论：`ctWav` 的上次输入不延续（P7-DEV-01）**
   - Tcl 原文：`globalVar.tcl:285-289` `array unset ctWav` / `set ctWav(w) .cutWindow` / `set ctWav(L) 0` / `set ctWav(R) 0` / `set ctWav(adjSE) 1`；`proc-setParam.tcl:2146` `entry ... -textvar ctWav(L)`；`2161` `checkbutton ... -variable ctWav(adjSE)`
   - C# 原文：`MainWindow.axaml.cs:2161` `var dialog = new CutWavWindow("0", "0", true);`；`CutWavWindow.axaml.cs:40-42` `_snapshotL = left; _snapshotR = right; _snapshotAdjustSE = adjustSE;`
   - 为什么能证明：Tcl 的输入直接落在全局量上（窗口销毁不影响其值），C# 每次都传常量字面量，快照只覆盖单次 Cancel，没有跨窗口状态。

---

## 2.8 全局量矩阵（一）：v() / sv() / startup()（80）

### B1：`v(...)` / `sv(...)` / `startup(...)` 全局量审计

> 审计员：aud-b1　时间：2026-12-07
> 覆盖：`scope-B1.txt` 84 行，按同名合并后 **80 个唯一全局量**（`v(saveDir)` 3 处、`v(synEngine)` 3 处各并为 1 行）。
> 另附 6 个任务点名/相邻量（`v(waveScale)`、`v(msg)`、`v(pmPlayStart)`、`v(showWave)`、`v(typeListFile)`、`v(f0hmin)`）。
> 事实来源：`.audit/tcl-utf8/globalVar.tcl`（行号即该文件行号）、`src/SetParam.Core/Settings/**`、`MainWindow.axaml(.cs)`、`Ui/ParamCanvas.cs`、`SettingsWindow.axaml.cs`、各 `Views/*`。

#### 结论统计

- ok: 26　偏差: 26　缺失: 0　不适用: 28　未验证: 0（统计仅含 80 个唯一量；补充表 6 项另计）
- 数值口径：`写/读/持久化` 的“有”必须能落到具体赋值点/消费点；“不适用”表示旧版语义在 C# 被明确不做或不再需要（附依据）。

#### A. 明细表

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `sv(appname)` | globalVar.tcl:22 | 常量 `"setParam"`（MainWindow.axaml:8；MainWindow.axaml.cs:3812） | 无（编译期常量） | 有（标题、Version 框） | 不适用 | ok |
| `sv(version)` | globalVar.tcl:23 | 程序集版本（SetParam.App.csproj:25；MainWindow.axaml.cs:3788） | 无（编译期） | 有（MainWindow.axaml.cs:3812） | 不适用 | ok |
| `v(recListFile)` | globalVar.tcl:29 | 无；录音未接线（docs/ALIGN-HANDOFF.md:187） | 无 | 无 | 不适用 | 不适用 |
| `v(saveDir)` | globalVar.tcl:33/35/37 | 无独立字段；当前声库目录 `SaveDirButton.Content`（MainWindow.axaml.cs:1290、1462） | 有（MainWindow.axaml.cs:1290） | 有（MainWindow.axaml.cs:214） | 有（`RecentFolders`，SetParamSettings.cs:26） | 不适用 |
| `v(ext)` | globalVar.tcl:39 | 无；扩展名固定 `*.wav`（MainWindow.axaml.cs:3200、3402） | 无 | 无 | 不适用 | 不适用 |
| `v(autoSaveInitFile)` | globalVar.tcl:40 | 无 | 无 | 无 | 无（退出不保存，MainWindow.axaml.cs:3856） | 偏差 |
| `v(wavehbackup)` | globalVar.tcl:45 | 无；重显写死 100（MainWindow.axaml.cs:118；ParamCanvas.cs:1586） | 无 | 无 | 无 | 偏差 |
| `v(showWhole)` | globalVar.tcl:49 | `_fixedPps`（ParamCanvas.cs:49） | 有（ParamCanvas.cs:307、325） | 有（ParamCanvas.cs:209） | 无 | 偏差 |
| `v(alwaysOnTop)` | globalVar.tcl:50 | `Topmost`（MainWindow.axaml.cs:334） | 有（MainWindow.axaml.cs:334） | 有（窗口系统） | 无 | 偏差 |
| `v(alpha)` | globalVar.tcl:51 | `_alpha`（MainWindow.axaml.cs:86） | 有（MainWindow.axaml.cs:2611） | 有（MainWindow.axaml.cs:2612） | 无 | 偏差 |
| `v(zoomRate)` | globalVar.tcl:52 | `ChangeZoomWindow.ZoomRate`（ChangeZoomWindow.axaml.cs:40） | 有（ChangeZoomWindow.axaml.cs:58） | 有（MainWindow.axaml.cs:2623） | 无（每次以 100 打开，MainWindow.axaml.cs:2619） | 偏差 |
| `v(bg)` | globalVar.tcl:54 | 无；硬编码 `#F0F0F0`（TkTheme.axaml:10；ParamCanvas.cs:28） | 无 | 有（窗体/画布背景） | 无 | 不适用 |
| `v(fg)` | globalVar.tcl:55 | 无；硬编码黑（TkTheme.axaml:13；ParamCanvas.cs:29） | 无 | 有（轴/文字） | 无 | 不适用 |
| `v(wavColor)` | globalVar.tcl:56 | `AppearanceSettings.WaveColor`（AppearanceSettings.cs:28） | 有（SettingsWindow.axaml.cs:644） | 有（MainWindow.axaml.cs:1734；ParamCanvas.cs:1027） | 有（settings.json） | ok |
| `v(recStatus)` | globalVar.tcl:57 | 无（录音未接线，HANDOFF.md:187） | 无 | 无 | 不适用 | 不适用 |
| `v(playStatus)` | globalVar.tcl:58 | 无（播放状态由 `AudioPlayback.IsPlaying` 表达，MainWindow.axaml.cs:4012） | 不适用 | 不适用 | 不适用 | 不适用 |
| `v(recList)` | globalVar.tcl:60 | 无 | 无 | 无 | 不适用 | 不适用 |
| `v(typeList)` | globalVar.tcl:63 | 无 | 无 | 无 | 不适用 | 不适用 |
| `v(typeLab)` | globalVar.tcl:64 | 无（TypeLabel 显示的是 set 名，MainWindow.axaml.cs:1028） | 无 | 无 | 不适用 | 不适用 |
| `v(sndLength)` | globalVar.tcl:70 | `TkTable.SoundLengthSeconds`（TkTable.cs:55）、`Canvas.Wav.DurationSeconds` | 有（MainWindow.axaml.cs:996） | 有（TkTable.cs:614） | 无（派生值） | ok |
| `v(dirHistory)` | globalVar.tcl:71 | `RecentFolders`（SetParamSettings.cs:26） | 有（MainWindow.axaml.cs:689） | 有（MainWindow.axaml.cs:214、638） | 有（MainWindow.axaml.cs:696） | ok |
| `v(pDirHistory)` | globalVar.tcl:72 | `RecentParentFolders`（SetParamSettings.cs:29） | 有（MainWindow.axaml.cs:693） | 有（MainWindow.axaml.cs:657） | 有（MainWindow.axaml.cs:696） | ok |
| `v(dirHistoryMax)` | globalVar.tcl:73 | 无；字面量 30（MainWindow.axaml.cs:683） | 无 | 有（MainWindow.axaml.cs:683） | 无 | 偏差 |
| `v(autoFocus)` | globalVar.tcl:74 | `_autoFocus`（MainWindow.axaml.cs:37） | 有（MainWindow.axaml.cs:2429） | 有（MainWindow.axaml.cs:4750） | 有（autofocus.txt：Load 2441 / Save 2460） | ok |
| `v(showSpec)` | globalVar.tcl:76 | `Canvas.ShowSpectrum`（ParamCanvas.cs:80） | 有（MainWindow.axaml.cs:124；ParamCanvas.cs:1592） | 有（ParamCanvas.cs:497、1059） | 无 | 偏差 |
| `v(spechbackup)` | globalVar.tcl:78 | 无；重显用常量 140（ParamCanvas.cs:24） | 无 | 无 | 无 | 偏差 |
| `v(spechmin)` | globalVar.tcl:79 | 无；缩放下限写死 20（ParamCanvas.cs:1382） | 无 | 无 | 无 | 偏差 |
| `v(topfr)` | globalVar.tcl:80 | `SpectrumSettings.TopFrequency`（PanelSettings.cs:15） | 有（SettingsWindow.axaml.cs:619） | 有（MainWindow.axaml.cs:1717；SpectrogramRenderer.cs:29） | 有（settings.json） | ok |
| `v(cmap)` | globalVar.tcl:81 | `SpectrumSettings.Colormap`（PanelSettings.cs:19） | 有（SettingsWindow.axaml.cs:623） | 有（MainWindow.axaml.cs:1721；SpectrogramRenderer.cs:103、128） | 有（settings.json） | ok |
| `v(brightness)` | globalVar.tcl:83 | `SpectrumSettings.Brightness`（PanelSettings.cs:17） | 有（SettingsWindow.axaml.cs:621） | 有（MainWindow.axaml.cs:1719；SpectrogramRenderer.cs:89） | 有（settings.json） | ok |
| `v(window)` | globalVar.tcl:86 | `SpectrumSettings.Window`（PanelSettings.cs:14） | 有（SettingsWindow.axaml.cs:618） | 有（MainWindow.axaml.cs:1716；SpectrogramRenderer.cs:31） | 有（settings.json） | ok |
| `v(preemph)` | globalVar.tcl:87 | `SpectrumSettings.PreEmphasis`（PanelSettings.cs:16） | 有（SettingsWindow.axaml.cs:620） | 有（MainWindow.axaml.cs:1718；SpectrogramRenderer.cs:30） | 有（settings.json） | ok |
| `v(showpow)` | globalVar.tcl:89 | `Canvas.ShowPower`（ParamCanvas.cs:82） | 有（MainWindow.axaml.cs:132；ParamCanvas.cs:1600） | 有（ParamCanvas.cs:527、1078） | 无 | 偏差 |
| `v(powhmin)` | globalVar.tcl:91 | 无；缩放下限写死 20（ParamCanvas.cs:1382） | 无 | 无 | 无 | 偏差 |
| `v(powhbackup)` | globalVar.tcl:92 | 无；重显用常量 100（ParamCanvas.cs:25） | 无 | 无 | 无 | 偏差 |
| `sv(toneList)` | globalVar.tcl:122 | `SettingsWindow.ToneNames`（SettingsWindow.axaml.cs:75）；`SynTestWindow.ToneList`（SynTestWindow.axaml.cs:23） | 无（常量） | 有（SettingsWindow.axaml.cs:710、766） | 不适用（固定列表） | ok |
| `sv(sinScaleMax)` | globalVar.tcl:124 | `SinScaleMax`（SettingsWindow.axaml.cs:79） | 无（常量） | 有（SettingsWindow.axaml.cs:766） | 不适用（固定范围） | ok |
| `sv(sinScale)` | globalVar.tcl:125 | 无；频率由 `ToneFrequency` 现算（SettingsWindow.axaml.cs:708） | 无 | 有（现算，非字段） | 不适用（派生缓存） | 不适用 |
| `sv(sinNote)` | globalVar.tcl:126 | 无；音名用 `ToneNames`（SettingsWindow.axaml.cs:75） | 无 | 有（现算） | 不适用（派生缓存） | 不适用 |
| `v(showf0)` | globalVar.tcl:139 | `Canvas.ShowF0`（ParamCanvas.cs:84） | 有（MainWindow.axaml.cs:136；ParamCanvas.cs:1608） | 有（ParamCanvas.cs:534、1091） | 无 | 偏差 |
| `v(f0hbackup)` | globalVar.tcl:142 | 无；重显用常量 100（ParamCanvas.cs:26） | 无 | 无 | 无 | 偏差 |
| `v(f0color)` | globalVar.tcl:158 | `AppearanceSettings.F0Color`（AppearanceSettings.cs:34） | 有（SettingsWindow.axaml.cs:646） | 有（MainWindow.axaml.cs:1736；ParamCanvas.cs:731 起） | 有（settings.json） | ok |
| `v(tgtf0color)` | globalVar.tcl:159 | `AppearanceSettings.TargetF0Color`（AppearanceSettings.cs:40） | 有（SettingsWindow.axaml.cs:648） | 有（MainWindow.axaml.cs:1737；ParamCanvas.cs:782） | 有（settings.json） | ok |
| `v(backupParamFile)` | globalVar.tcl:165 | 无；固定文件名（OtoBackup.cs:9、18-19） | 无 | 无 | 不适用 | 不适用 |
| `v(cWidth)` | globalVar.tcl:167 | `ParamCanvas.PlotWidth`（ParamCanvas.cs:231） | 有（由 Bounds 派生） | 有（ParamCanvas.cs:1007、1477） | 无（派生） | ok |
| `v(cWidthMin)` | globalVar.tcl:168 | 无（窗口 `MinWidth=900`，MainWindow.axaml:10） | 无 | 无 | 不适用 | 不适用 |
| `v(winWidth)` | globalVar.tcl:171 | 无；常量 1506（MainWindow.axaml:9） | 无 | 无 | 不适用（HANDOFF.md:188） | 不适用 |
| `v(winWidthMin)` | globalVar.tcl:172 | 无；常量 900（MainWindow.axaml:10） | 无 | 无 | 不适用 | 不适用 |
| `v(winHeightMin)` | globalVar.tcl:173 | 无；常量 360（MainWindow.axaml:10） | 无 | 无 | 不适用 | 不适用 |
| `v(winWidthMax)` | globalVar.tcl:174 | 无 | 无 | 无 | 不适用 | 不适用 |
| `v(winHeight)` | globalVar.tcl:175 | 无；常量 560（MainWindow.axaml:9） | 无 | 无 | 不适用（HANDOFF.md:188） | 不适用 |
| `v(sampleRate)` | globalVar.tcl:180 | `SettingsWindow.SampleRate`（SettingsWindow.axaml.cs:22） | 有（SettingsWindow.axaml.cs:462） | 有（仅校验/滑杆上限：395、548） | 无 | 偏差 |
| `v(paramChanged)` | globalVar.tcl:181 | `_dirty`（MainWindow.axaml.cs:33） | 有（SetDirty，3840） | 有（3843、3858） | 不适用（旧版排除持久化） | ok |
| `v(keyword)` | globalVar.tcl:182 | `_keyword`（MainWindow.axaml.cs:44） | 有（MainWindow.axaml.cs:2635） | 有（4515、4519） | 无 | 偏差 |
| `v(bpm)` | globalVar.tcl:184 | `Canvas.Bpm`（ParamCanvas.cs:167） | 有（MainWindow.axaml.cs:2569） | 有（ParamCanvas.cs:879） | 无 | 偏差 |
| `v(bpmTmp)` | globalVar.tcl:185 | `BpmWindow.BpmTmp`（BpmWindow.axaml.cs:28） | 有（BpmWindow.axaml.cs:112） | 无（主窗不保留，MainWindow.axaml.cs:2564 每次给 "120"） | 无 | 偏差 |
| `v(bpmOffset)` | globalVar.tcl:186 | `Canvas.BpmOffsetSeconds`（ParamCanvas.cs:169） | 有（MainWindow.axaml.cs:2574） | 有（ParamCanvas.cs:885） | 无 | 偏差 |
| `v(bpmOffsetTmp)` | globalVar.tcl:187 | `BpmWindow.BpmOffsetTmp`（BpmWindow.axaml.cs:31） | 有（BpmWindow.axaml.cs:113） | 无（主窗不保留，MainWindow.axaml.cs:2564 每次给 "0"） | 无 | 偏差 |
| `v(pmStartDelay)` | globalVar.tcl:188 | 无（播放游标明确不做，HANDOFF.md:188） | 无 | 无 | 不适用 | 不适用 |
| `v(playSynStatus)` | globalVar.tcl:193 | 无独立字段；`AudioPlayback.IsPlaying`（MainWindow.axaml.cs:4012） | 有（播放开始/停止） | 有（MainWindow.axaml.cs:4012） | 不适用 | ok |
| `v(synEngine)` | globalVar.tcl:195/197/199 | `_synEngine`（MainWindow.axaml.cs:47） | 有（2499、2520） | 有（4030、4058） | 有（syntest.json：SynTestWindow.axaml.cs:368） | ok |
| `v(synLength)` | globalVar.tcl:201 | `_synLength`（MainWindow.axaml.cs:51） | 有（2503） | 有（4046） | 有（syntest.json） | ok |
| `v(synFlag)` | globalVar.tcl:202 | `_synFlag`（MainWindow.axaml.cs:53） | 有（2505） | 有（4074） | 有（syntest.json） | ok |
| `v(synMod)` | globalVar.tcl:204 | `_synMod`（MainWindow.axaml.cs:54） | 有（2506） | 有（4048、4081） | 有（syntest.json） | ok |
| `v(synCSpeed)` | globalVar.tcl:205 | `_synCSpeed`（MainWindow.axaml.cs:50） | 有（2502） | 有（4045） | 有（syntest.json） | ok |
| `v(undoLimit)` | globalVar.tcl:210 | 无；硬上限 100 个快照（MainWindow.axaml.cs:1498） | 无 | 有（1498） | 无 | 偏差 |
| `v(undoLimitWeight)` | globalVar.tcl:211 | 无 | 无 | 无 | 无 | 偏差 |
| `sv(color1)` | globalVar.tcl:216 | `SpectrogramRenderer.Color1`（SpectrogramRenderer.cs:112） | 无（常量） | 有（131/133） | 不适用（固定调色板） | ok |
| `sv(color2)` | globalVar.tcl:221 | `SpectrogramRenderer.Color2`（SpectrogramRenderer.cs:121） | 无（常量） | 有（136） | 不适用（固定调色板） | ok |
| `startup(readRecList)` | globalVar.tcl:224 | 无 | 无 | 无 | 不适用（录音遗留，HANDOFF.md:187） | 不适用 |
| `startup(readTypeList)` | globalVar.tcl:225 | 无 | 无 | 无 | 不适用（录音遗留） | 不适用 |
| `startup(exclusionKeysForInitFile,aName)` | globalVar.tcl:230 | 无；旧 .tcl 初始化文件机制不做（HANDOFF.md:188） | 无 | 无 | 不适用 | 不适用 |
| `startup(exclusionKeysForInitFile,startup)` | globalVar.tcl:231 | 无（同上） | 无 | 无 | 不适用 | 不适用 |
| `startup(exclusionKeysForInitFile,v)` | globalVar.tcl:241 | 无（同上） | 无 | 无 | 不适用 | 不适用 |
| `startup(exclusionKeysForInitFile,power)` | globalVar.tcl:250 | 无（同上） | 无 | 无 | 不适用 | 不适用 |
| `startup(exclusionKeysForInitFile,f0)` | globalVar.tcl:251 | 无（同上） | 无 | 无 | 不适用 | 不适用 |
| `startup(exclusionKeysForInitFile,estimate)` | globalVar.tcl:252 | 无（同上） | 无 | 无 | 不适用 | 不适用 |
| `v(setPlayRange,1,start)` | globalVar.tcl:254 | `_playRangeStart[0]`（MainWindow.axaml.cs:84） | 有（2587） | 有（4375） | 无 | 偏差 |
| `v(readUstFileComment)` | globalVar.tcl:343 | `ReadUstWindow.Comment`（ReadUstWindow.axaml.cs:26） | 有（ReadUstWindow.axaml.cs:143） | 有（MainWindow.axaml.cs:3099） | 无（每次以 "" 打开，MainWindow.axaml.cs:2989） | 偏差 |
| `v(readUstFileLimit)` | globalVar.tcl:344 | `ReadUstWindow.Limit`（ReadUstWindow.axaml.cs:23） | 有（ReadUstWindow.axaml.cs:135） | 有（MainWindow.axaml.cs:3027） | 无（每次以 "0" 打开，MainWindow.axaml.cs:2989） | 偏差 |

##### 补充（范围外但任务点名）

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `v(waveScale)` | globalVar.tcl:48 | `WaveformSettings.Scale`（PanelSettings.cs:6） | 有（SettingsWindow.axaml.cs:613） | 有（MainWindow.axaml.cs:1711；ParamCanvas.cs:1025） | 有（settings.json） | ok |
| `v(msg)` | globalVar.tcl:69 | `_statusText`（MainWindow.axaml.cs:40） | 有（SetStatus，3826） | 有（RefreshStatusBar，3835） | 无（旧版明确排除，globalVar.tcl:242） | ok |
| `v(pmPlayStart)` | globalVar.tcl:189 | 无（播放游标不做，HANDOFF.md:188） | 无 | 无 | 不适用 | 不适用 |
| `v(showWave)` | globalVar.tcl:43 | `Canvas.ShowWave`（ParamCanvas.cs:78） | 有（MainWindow.axaml.cs:117；ParamCanvas.cs:1585） | 有（ParamCanvas.cs:475） | 无 | 偏差 |
| `v(typeListFile)` | globalVar.tcl:30 | 无（录音遗留，HANDOFF.md:187） | 无 | 无 | 不适用 | 不适用 |
| `v(f0hmin)` | globalVar.tcl:141 | 无；缩放下限写死 20（ParamCanvas.cs:1382） | 无 | 无 | 无 | 偏差 |

#### B. 有写无读

> 定义：C# 有赋值点/输入框，但该值没有被真正消费，或只被“写进一个马上丢掉的临时对象”。

1. **`v(sampleRate)`（P2，最严重的一条）**：`SettingsWindow.SampleRate` 有输入框与写回（SettingsWindow.axaml.cs:22、339-340、462），但 `SyncSettings()`（611-649）**根本没有写进 `SetParamSettings`**，读取方只有 TopFreq 上限校验（395、548）；实际音频分析全部用 `wav.SampleRate`（ParamCanvas.cs:1015、SpectrogramRenderer.cs:29、PitchRenderer.cs:102）。结论：改采样率对任何计算/播放都不生效。
2. **`v(bpmTmp)` / `v(bpmOffsetTmp)`（P2）**：只在 `BpmWindow` 内部被 TextChanged 写入（BpmWindow.axaml.cs:112-113），主窗口每次都以硬编码 `"120"/"0"` 构造（MainWindow.axaml.cs:2564），既不在 `SetParamSettings` 里，也没有跨窗口状态字段；提交后 tmp 值没有任何消费者。
3. **`v(zoomRate)`（P2）**：`ChangeZoomWindow.ZoomRate` 写回后只用于一次 `ZoomTo`（MainWindow.axaml.cs:2623），主窗口不保存；下次 `new ChangeZoomWindow(100)`（2619）又回到 100，等于是“写一次就丢”。
4. **`v(dirHistoryMax)`（P2）**：代码只读字面量 30（MainWindow.axaml.cs:683），没有任何写点（无字段、无 UI、无持久化）。

#### C. 有读无写

> 定义：C# 有明确的消费者，但值完全写死在代码/XAML 里，没有任何可写入的字段或 UI；旧版可通过 `setParam-init.tcl` 手工覆盖。

1. **`v(bg)` / `v(fg)`（P2）**：`TkTheme.axaml:10/13/51/54`、`ParamCanvas.cs:28-29` 只读硬编码 `#F0F0F0`/黑；全仓库没有 `Background`/`Foreground` 的设置项写点，`AppearanceSettings.Theme`（AppearanceSettings.cs:19）也无 UI、无消费者（SettingsWindow 只在 CopySettings:1007 复制）。
2. **`v(showWhole)`（P2）**：没有名为 showWhole 的字段；缩放态只由私有 `_fixedPps` 表示（ParamCanvas.cs:49，写 307/325，读 209），既不持久化，也没有“固定缩放/始终整幅”的用户开关。旧版该状态随 `wavepps` 一起写入 init 文件。
3. **`v(cWidthMin)` / `v(winWidth)` / `v(winWidthMin)` / `v(winHeightMin)` / `v(winWidthMax)`（P2）**：C# 只有 XAML 常量（MainWindow.axaml:9-10）和派生 `PlotWidth`（ParamCanvas.cs:231），没有运行时写入点；旧版这些值由窗口尺寸/面板最小高度动态计算并参与 `wm minsize`（setParam.tcl:964-969）。

#### D. 未持久化

> 旧版统一由 `v(autoSaveInitFile)` 在退出时把 `v` 数组写进 `setParam-init.tcl`（proc-setParam.tcl:8722；写文件逻辑 9705 起）；C# 没有这个兜底，`OnClosing`（MainWindow.axaml.cs:3856-3874）不调用 `SettingsStore.Save`，只在 `SaveSettings()`（1695-1701）和设置窗 Apply（SettingsWindow.axaml.cs:152）落盘。

1. **面板显隐与高度（P1，最严重）**：`showSpec`/`showpow`/`showf0` 只有菜单/右键写点（MainWindow.axaml.cs:122-142；ParamCanvas.cs:1590-1610），`SetParamSettings`（SetParamSettings.cs:6-30）没有对应属性；重启后回到“只显示波形”。`showWave` 同样不保存。备份高度 `wavehbackup/spechbackup/powhbackup/f0hbackup` 与最小高度 `spechmin/powhmin/f0hmin` 也没有字段（重显用常量 100/140/100、缩放下限写死 20，ParamCanvas.cs:24-26、1382），旧版会恢复用户调过的高度并夹到 50（proc-setParam.tcl:4653-4726）。
2. **BPM 时间轴（P1）**：`bpm`/`bpmOffset` 写在 `Canvas`（MainWindow.axaml.cs:2569、2574），画轴读取（ParamCanvas.cs:879、885），但 `SetParamSettings` 无字段；`timeUnit` 连“打开对话框时回填”都没有——`OpenBpm` 固定传 `"Sec."/"120"/"0"`（MainWindow.axaml.cs:2564）。重启后小节刻度丢失，再打开设置框也看不到当前值。
3. **窗口/缩放态（P2）**：`alwaysOnTop`（MainWindow.axaml.cs:334）、`alpha`（2611）、`showWhole`/缩放（ParamCanvas.cs:307/325）、`zoomRate`（2619）全部只活在会话内；旧版 `alwaysOnTop` 在启动时按变量恢复（setParam.tcl:970-976），`alpha` 在启动时应用（setParam.tcl:349）。
4. **工具窗输入（P2）**：`setPlayRange`（MainWindow.axaml.cs:2587-2596）、`keyword`（2635）、`readUstFileComment`/`readUstFileLimit`（每次硬编码 `"0"/""`，2989）都只存在内存；`dirHistoryMax` 固定 30。
5. **`autoSaveInitFile` 本身（P2）**：C# 无字段、无退出保存；旧版默认 1，退出时自动保存（proc-setParam.tcl:8722）。这条是上面 1-4 的共同根因，修持久化时应一并决定“退出自动保存 settings.json”。

#### E. 自证区

1. **showSpec 只写不存**
   - Tcl 原文：`globalVar.tcl:76` `set v(showSpec) 0`；`proc-setParam.tcl:4675` `if $v(showSpec) {`
   - C# 原文：`ParamCanvas.cs:80` `public bool ShowSpectrum { get; set; }`；`MainWindow.axaml.cs:124` `Canvas.ShowSpectrum = value;`；`SetParamSettings.cs:6-30` 无任何面板显隐属性
   - 证明：有字段、有写点、有绘制消费者，但持久化模型没有承载，重启必丢。

2. **BPM 有 Canvas 字段但设置框不回填、不落盘**
   - Tcl 原文：`globalVar.tcl:184-187` `v(bpm) 120` / `v(bpmOffset) 0` / `v(bpmTmp)` / `v(bpmOffsetTmp)`
   - C# 原文：`MainWindow.axaml.cs:2564` `new BpmWindow("Sec.", "120", "0", "120", "0")`；`MainWindow.axaml.cs:2569` `Canvas.Bpm = bpm;`；`ParamCanvas.cs:879` `pps * 60d / Math.Max(Bpm, 1)`
   - 证明：绘制确实用了 Bpm，但打开设置框永远显示默认值，且无 settings.json 字段。

3. **sampleRate 改了不生效**
   - Tcl 原文：`globalVar.tcl:180` `set v(sampleRate) 44100`；`proc-setParam.tcl:7669` `snd configure -rate $v(sampleRate)`
   - C# 原文：`SettingsWindow.axaml.cs:462` `SampleRate = ParseInt(...)`；同文件 `611-649` 的 `SyncSettings()` 没有 `SampleRate`；`ParamCanvas.cs:1015` 用 `_wav.SampleRate`
   - 证明：写入了局部属性，但既不持久化也不驱动音频/分析。

4. **autoFocus 是 ok 的完整链路**
   - Tcl 原文：`globalVar.tcl:74` `set v(autoFocus) "P"`；`proc-setParam.tcl:3045-3048` 读 `v(autoFocus)` 做 `xview moveto`
   - C# 原文：`MainWindow.axaml.cs:37` 字段；`2429-2430` 写并 `SaveAutoFocus`；`4750` 读列映射；`4798` 改 `Canvas.ScrollSeconds`
   - 证明：字段 + 写 + 读 + 独立持久化（autofocus.txt）齐全，故判 ok 而不是仅凭命名。

5. **autoSaveInitFile 的退出保存缺失**
   - Tcl 原文：`proc-setParam.tcl:8722` `if {$v(autoSaveInitFile)} {`（Exit 路径保存 init 文件）
   - C# 原文：`MainWindow.axaml.cs:3856-3874` `OnClosing` 只处理未保存的 oto，没有 `SettingsStore.Save`；保存只在 1695-1701 和 SettingsWindow.axaml.cs:152
   - 证明：退出路径不存在设置落盘，面板/BPM/窗口态等未持久化项无法靠关闭程序补存。

---

## 2.9 全局量矩阵（二）：f0 / power / estimate / genParam / uttTiming / pZeroCross / chCell / chAlias / ctWav（91）

### B2 全局量审计（power / f0 / genParam / estimate / uttTiming / pZeroCross / chCell / chAlias / ctWav / sv / plugin / paramS_bk）

> 审计员：aud-b2　时间：2026-12-07
> 覆盖：`.audit\scope-B2.txt` 的 91 项（含 5 项派生量），另补查同族但未列入的
> `f0(guideTone/guideOctave/guideFreqTmp/guideVol)`、`f0(f0)`、`estimate(lpfPattern/preEstimateParam)`、`power(powerMin)`
> 共 112 行结论。旧版原文一律引自 `.audit\tcl-utf8\globalVar.tcl` 与 `proc-setParam.tcl`。
> 四问约定：C# 字段 / 写 / 读 / 持久化；"读"栏只承认**真的被绘制或计算消费**的位置（画布、算法、导出），
> 仅被复制/仅被回填控件不算"读"。

#### 结论统计
- ok: 70　偏差: 19　缺失: 2　不适用: 21　未验证: 0（合计 112 行）

关键前提（旧版存储语义）：`globalVar.tcl:228` `startup(arrayForInitFile) = {v f0 power startup dev uttTiming genParam estimate pZeroCross}`，
且 `:250` 只排除 `power fid`、`:251` 只排除 `f0 extractedMin extractedMax fid`、`:252` 只排除 `estimate tmpWav`。
即 **uttTiming / genParam / estimate / pZeroCross / f0 / power 都写进 setParam-init.tcl**；而 **chCell / chAlias / ctWav / sv / paramS_bk / paramU_bk 不在列表里，旧版也不持久化**。
C# 侧四套落盘：`settings.json`（`Core\Settings\SettingsStore.cs:12`）、`estimateparam.json`（`Views\EstimateParamWindow.axaml.cs:822`）、`genparam.json`（`Views\GenParamWindow.axaml.cs:576`）、`utttiming.json`（`Views\UttTimingWindow.axaml.cs:403`）。

#### A. 明细表

##### A1. power(...)

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `power(frameLength)` | globalVar.tcl:93 | `PowerSettings.FrameSeconds` (PowerSettings.cs:6) → `ParamCanvas.PowerFrameSeconds` (ParamCanvas.cs:149) | 有 SettingsWindow.axaml.cs:639 | 有 MainWindow.axaml.cs:1738 → ParamCanvas.cs:668/708 | 有 settings.json | ok |
| `power(window)` | globalVar.tcl:94 | `PowerSettings.Window` (PowerSettings.cs:12) | 有 SettingsWindow.axaml.cs:642 | 有 MainWindow.axaml.cs:1741 → ParamCanvas.cs:711 | 有 | ok |
| `power(preemphasis)` | globalVar.tcl:95 | `PowerSettings.PreEmphasis` (PowerSettings.cs:10) | 有 SettingsWindow.axaml.cs:641 | 有 MainWindow.axaml.cs:1740 → ParamCanvas.cs:710 | 有 | ok |
| `power(power)` | globalVar.tcl:97 | `ParamCanvas._powerValues` (ParamCanvas.cs:1086) | 有 ParamCanvas.cs:1086 | 有 绘制 DrawPower (ParamCanvas.cs:685) | 不适用（派生缓存，旧版 :250 之外也未进 init 的排除项） | ok |
| `power(powerMax)` | globalVar.tcl:98 | `ParamCanvas._powerMax` (ParamCanvas.cs:1088) | 有 ParamCanvas.cs:1088 | 有 ParamCanvas.cs:656/698 | 不适用（派生） | ok |
| `plugin(N)` | globalVar.tcl:103 | 无 | 无 | 无 | 无 | 缺失 |
| `power(uttLow)` | globalVar.tcl:112 | `PowerSettings.UttLow` (PowerSettings.cs:16) | 有，但仅 `CopySettings` 自拷贝 (SettingsWindow.axaml.cs:1043) | 无（grep `Power.UttLow` 只有 SettingsWindow:1043/PowerSettings.cs:16） | 有 settings.json（无消费者） | 偏差 |
| `power(uttHigh)` | globalVar.tcl:113 | `PowerSettings.UttHigh` (PowerSettings.cs:18) | 有，仅 SettingsWindow.axaml.cs:1044 | 无 | 有（无消费者） | 偏差 |
| `power(uttKeep)` | globalVar.tcl:114 | `PowerSettings.UttKeep` (PowerSettings.cs:20) | 有，仅 SettingsWindow.axaml.cs:1045 | 无 | 有（无消费者） | 偏差 |
| `power(vLow)` | globalVar.tcl:115 | `PowerSettings.VLow` (PowerSettings.cs:14) | 有，仅 SettingsWindow.axaml.cs:1042 | 无 | 有（无消费者） | 偏差 |
| `power(uttLengthSec)` | globalVar.tcl:116 | `EstimateParamWindow.UttLengthSec` (EstimateParamWindow.axaml.cs:71) | 有 EstimateParamWindow.axaml.cs:466 起的事件 | 有 MainWindow.axaml.cs:2762 | 有 estimateparam.json | ok |
| `power(uttLength)` | globalVar.tcl:117 | `EstimateParamWindow.UttLengthSamples` (:74) | 有（秒数反算，EstimateParamWindow.axaml.cs:401） | 有（只作 "(sec)=N (sample)" 显示） | 不适用（派生量，旧版也是 sec2samp 派生） | ok |
| `power(silLengthSec)` | globalVar.tcl:118 | `EstimateParamWindow.SilLengthSec` (:86) | 有 | 有 MainWindow.axaml.cs:2763 | 有 | ok |
| `power(silLength)` | globalVar.tcl:119 | `EstimateParamWindow.SilLengthSamples` (:89) | 有 | 有（显示） | 不适用（派生） | ok |
| `power(fid)` | globalVar.tcl:120 | 无 | 无 | 无 | 不适用（旧版 :250 明确排除） | 不适用 |

##### A2. f0(...)

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `f0(checkVol)` | globalVar.tcl:127 | 无（`SettingsWindow.PlayToneTest` 固定音量 0.25，SettingsWindow.axaml.cs:286-300） | 无 | 无 | 无 | 偏差 |
| `f0(guideVol)` | globalVar.tcl:128 | 无 | 无 | 无 | 不适用（旧版也只有定义，grep `guideVol` 无第二处） | 不适用 |
| `f0(tgtTone)` | globalVar.tcl:129 | `SettingsWindow.F0TgtTone` (SettingsWindow.axaml.cs:61) | 有 :487 | 有 :606 → TargetHz | 有（折算成 Hz 存，ToneFromFrequency 可逆 :720-734） | ok |
| `f0(tgtOctave)` | globalVar.tcl:130 | `SettingsWindow.F0TgtOctave` (:62) | 有 :488 | 有 :606 | 有（同上） | ok |
| `f0(tgtFreq)` | globalVar.tcl:131 | `F0Settings.TargetHz` (PanelSettings.cs:39) | 有 SettingsWindow.axaml.cs:636 | 有 MainWindow.axaml.cs:1733 → ParamCanvas.cs:776/785 | 有 | ok |
| `f0(showToneLine)` | globalVar.tcl:132 | `F0Settings.ShowToneLines` (PanelSettings.cs:37) | 有 SettingsWindow.axaml.cs:634 | 有 MainWindow.axaml.cs:1731 → ParamCanvas.cs:754 | 有 | ok |
| `f0(showTgtLine)` | globalVar.tcl:134 | `F0Settings.ShowTargetLine` (PanelSettings.cs:38) | 有 :635 | 有 MainWindow.axaml.cs:1732 → ParamCanvas.cs:774 | 有 | ok |
| `f0(fid)` | globalVar.tcl:135 | 无 | 无 | 无 | 不适用（旧版 :251 排除） | 不适用 |
| `f0(extractedMin)` | globalVar.tcl:136 | 无（每次重算 `F0Display.ComputeRange` F0Display.cs:15-54） | 无 | 无 | 不适用（旧版 :251 排除） | 不适用 |
| `f0(frameLength)` | globalVar.tcl:144 | `F0Settings.FrameSeconds` (PanelSettings.cs:26) | 有 SettingsWindow.axaml.cs:626 | 有 MainWindow.axaml.cs:1723 → ParamCanvas.cs:1099/1102 | 有 | ok |
| `f0(windowLength)` | globalVar.tcl:145 | `F0Settings.WindowSeconds` (PanelSettings.cs:27) | 有 :627 | 有 MainWindow.axaml.cs:1724 → ParamCanvas.cs:1100/1102 | 有 | ok |
| `f0(max)` | globalVar.tcl:146 | `F0Settings.MaxHz` (PanelSettings.cs:29) | 有 SettingsWindow.axaml.cs:628 | 无（唯一读取是 MainWindow.axaml.cs:1728 的"显示范围回退"，提取器不读；PitchRenderer.cs:135-136 写死 2093） | 有 | 偏差 |
| `f0(min)` | globalVar.tcl:147 | `F0Settings.MinHz` (PanelSettings.cs:28) | 有 :629 | 无（同上，PitchRenderer.cs:135 写死 32.70） | 有 | 偏差 |
| `f0(showMax)` | globalVar.tcl:148 | `F0Settings.ShowMaxHz` (PanelSettings.cs:34) | 有 SettingsWindow.axaml.cs:631 | 有 MainWindow.axaml.cs:1728 → ParamCanvas.cs:737 | 有 | 偏差 |
| `f0(showMin)` | globalVar.tcl:149 | `F0Settings.ShowMinHz` (PanelSettings.cs:32) | 有 :632 | 有 MainWindow.axaml.cs:1727 → ParamCanvas.cs:737 | 有 | ok |
| `f0(showMinTone)` | globalVar.tcl:150 | `SettingsWindow.F0ShowMinTone` (:53) | 有 :485 | 有 :608 → ShowMinHz | 有（折算 Hz） | ok |
| `f0(showMinOctave)` | globalVar.tcl:151 | `SettingsWindow.F0ShowMinOctave` (:54) | 有 :486 | 有 :608 | 有（折算 Hz） | ok |
| `f0(showMaxTone)` | globalVar.tcl:152 | `SettingsWindow.F0ShowMaxTone` (:49) | 有 :483 | 有 :607 | 有（折算 Hz） | ok |
| `f0(showMaxOctave)` | globalVar.tcl:153 | `SettingsWindow.F0ShowMaxOctave` (:50) | 有 :484 | 有 :607 | 有（折算 Hz） | ok |
| `f0(f0)` | globalVar.tcl:157 | `ParamCanvas._pitchValues` (ParamCanvas.cs:1108) | 有 ParamCanvas.cs:1108 | 有 绘制 ParamCanvas.cs:794 | 不适用（派生） | ok |
| `f0(fixShowRange)` | globalVar.tcl:160 | `F0Settings.FixRange` (PanelSettings.cs:36) | 有 SettingsWindow.axaml.cs:633 | 有 MainWindow.axaml.cs:1729 → F0Display.cs:24 | 有 | ok |
| `f0(unit)` | globalVar.tcl:161 | `F0Settings.Unit` (PanelSettings.cs:40) | 有 SettingsWindow.axaml.cs:637 | 有 MainWindow.axaml.cs:1730 → ParamCanvas.cs:738/776/808 | 有 | ok |
| `f0(synTone)` | globalVar.tcl:206 | `SynTestWindow.SynTone` (SynTestWindow.axaml.cs:33) | 有 :162 | 有（合成命令行） | 无（该窗口无任何 Store，grep json 无匹配） | 偏差 |
| `f0(synOctave)` | globalVar.tcl:207 | `SynTestWindow.SynOctave` (:36) | 有 :172 | 有（合成命令行） | 无 | 偏差 |
| `f0(guideTone)` | globalVar.tcl:154 | 无 | 无 | 无（旧版仅 setParam.tcl:955 用它算 guideFreqTmp） | 不适用 | 不适用 |
| `f0(guideOctave)` | globalVar.tcl:155 | 无 | 无 | 无（同上） | 不适用 | 不适用 |
| `f0(guideFreqTmp)` | globalVar.tcl:156 | 无 | 无 | 无（旧版算出后无任何读取） | 不适用 | 不适用 |

##### A3. chCell（批量改值窗口）

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `chCell(w)` | globalVar.tcl:268 | 不适用（无 Toplevel 复用需求） | 不适用 | 不适用 | 不适用 | 不适用 |
| `chCell(ccMode)` | globalVar.tcl:269 | `ChangeCellWindow.CcMode` (ChangeCellWindow.axaml.cs:55-61) | 有（4 个 RadioButton） | 有 MainWindow.axaml.cs:1824-1831 | 不适用（旧版 :228 未含 chCell） | ok |
| `chCell(ccVal)` | globalVar.tcl:270 | `ChangeCellWindow.CcVal` (:64) | 有 | 有 MainWindow.axaml.cs:1785 | 不适用 | ok |
| `chCell(restrictMode)` | globalVar.tcl:271 | `ChangeCellWindow.RestrictMode` (:67-73) | 有 | 有 MainWindow.axaml.cs:1796/1817-1822 | 不适用 | ok |
| `chCell(rVal)` | globalVar.tcl:272 | `ChangeCellWindow.RVal` (:76) | 有 | 有 MainWindow.axaml.cs:1797 | 不适用 | ok |
| `chCell(undoOpt)` | globalVar.tcl:273 | 无 | 无 | 无（旧版 grep `chCell(` 的 1717-1785 无 undoOpt） | 不适用 | 不适用 |
| `chCell(target)` | globalVar.tcl:274 | 无（由 ParamTable.GetSelectedCells 直接取，MainWindow.axaml.cs:1790） | 无 | 无 | 不适用 | 不适用 |

##### A4. chAlias（别名批量转换）

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `chAlias(traWindow)` | globalVar.tcl:278 | 不适用 | 不适用 | 不适用 | 不适用 | 不适用 |
| `chAlias(transRule)` | globalVar.tcl:279 | `ChangeAliasWindow.TransRule` (ChangeAliasWindow.axaml.cs:62) | 有 | 有 MainWindow.axaml.cs:1865 | 不适用 | ok |
| `chAlias(delPreNum)` | globalVar.tcl:280 | `ChangeAliasWindow.DelPreNum` (:65) | 有 | 有 MainWindow.axaml.cs:1871 | 不适用 | ok |
| `chAlias(delPostNum)` | globalVar.tcl:281 | `ChangeAliasWindow.DelPostNum` (:68) | 有 | 有 MainWindow.axaml.cs:1872 | 不适用 | ok |
| `chAlias(aliasMax)` | globalVar.tcl:282 | `ChangeAliasWindow.AliasMax` (:71) | 有 | 有 MainWindow.axaml.cs:1873 | 不适用 | ok |

##### A5. ctWav（两端裁剪）

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `ctWav(w)` | globalVar.tcl:286 | 不适用 | 不适用 | 不适用 | 不适用 | 不适用 |
| `ctWav(L)` | globalVar.tcl:287 | `CutWavWindow.L` (CutWavWindow.axaml.cs:46) | 有 | 有 MainWindow.axaml.cs:2167 | 不适用 | ok |
| `ctWav(R)` | globalVar.tcl:288 | `CutWavWindow.R` (:49) | 有 | 有 MainWindow.axaml.cs:2168 | 不适用 | ok |
| `ctWav(adjSE)` | globalVar.tcl:289 | `CutWavWindow.AdjustSE` (:52) | 有（CheckBox） | 有 MainWindow.axaml.cs:2244 | 不适用 | ok |

##### A6. uttTiming

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `uttTiming(clickWav)` | globalVar.tcl:293 | `UttTimingWindow.ClickWav` (UttTimingWindow.axaml.cs:28) | 有 | 有 MainWindow.axaml.cs:4253-4255 | 无（`UttTimingState`(UttTimingWindow.axaml.cs:360-380) 无该字段，Save 只写 Tempo/PreCount/Mix :109-114） | 偏差 |
| `uttTiming(tempo)` | globalVar.tcl:294 | `UttTimingWindow.Tempo` (:31) | 有 | 有 MainWindow.axaml.cs:4250 | 有 utttiming.json | ok |
| `uttTimingMSec(tempo)` | globalVar.tcl:295 | `UttTimingWindow.TempoMSec` (:34) | 有 (:240 `60000.0/tempo`) | 有（红字标签 TempoMSecText） | 不适用（派生） | ok |
| `uttTiming(preCount)` | globalVar.tcl:296 | `UttTimingWindow.PreCount` (:37) | 有 | 有 MainWindow.axaml.cs:4251/4300 | 有 | ok |
| `uttTiming(mix)` | globalVar.tcl:297 | `UttTimingWindow.Mix` (:40) | 有 | 有 MainWindow.axaml.cs:4300 | 有 | ok |

##### A7. genParam

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `genParam(bpm)` | globalVar.tcl:302 | `GenParamWindow.Bpm` (GenParamWindow.axaml.cs:26) | 有 | 有 MainWindow.axaml.cs:2903 | 有 | ok |
| `genParam(bpmU)` | globalVar.tcl:303 | 无（固定标签 "Unit: bpm"，GenParamWindow.axaml:56） | 无 | 无（旧版 grep `bpmU` 只有定义） | 不适用 | 不适用 |
| `genParam(S)` | globalVar.tcl:304 | `GenParamWindow.UtteranceStart` (:29) | 有 | 有 MainWindow.axaml.cs:2904 | 有 | ok |
| `genParam(SU)` | globalVar.tcl:305 | `GenParamWindow.StartUnit` (:32) | 有 | 有 MainWindow.axaml.cs:2905 | 有 | ok |
| `genParam(O)` | globalVar.tcl:306 | `GenParamWindow.Overlap` (:35) | 有 | 有 MainWindow.axaml.cs:2906 | 有 | ok |
| `genParam(OU)` | globalVar.tcl:307 | 无（固定 "Unit: msec"，GenParamWindow.axaml:99） | 无 | 无（旧版 grep `genParam(OU)` 无读取） | 不适用 | 不适用 |
| `genParam(P)` | globalVar.tcl:308 | `GenParamWindow.PreUtterance` (:38) | 有 | 有 MainWindow.axaml.cs:2907 | 有 | ok |
| `genParam(PU)` | globalVar.tcl:309 | 无 | 无 | 无 | 不适用 | 不适用 |
| `genParam(C)` | globalVar.tcl:310 | `GenParamWindow.Consonant` (:41) | 有 | 有 MainWindow.axaml.cs:2908 | 有 | ok |
| `genParam(CU)` | globalVar.tcl:311 | 无 | 无 | 无 | 不适用 | 不适用 |
| `genParam(E)` | globalVar.tcl:312 | `GenParamWindow.RightBlank` (:44) | 有 | 有 MainWindow.axaml.cs:2909 | 有 | ok |
| `genParam(EU)` | globalVar.tcl:313 | 无 | 无 | 无 | 不适用 | 不适用 |
| `genParam(autoAdjustRen)` | globalVar.tcl:314 | `GenParamWindow.AutoAdjustRen` (:47) | 有 | 有 MainWindow.axaml.cs:2914 → GenParamGenerator.cs:128/133 | 有 | ok |
| `genParam(vLow)` | globalVar.tcl:315 | `GenParamWindow.VLow` (:50) | 有 | 无！MainWindow.axaml.cs:2901-2917 未赋 `GenParamOptions.AutoAdjustRenVLowDb`（GenParamGenerator.cs:28，永远用默认 5） | 有 | 偏差 |
| `genParam(sRange)` | globalVar.tcl:316 | `GenParamWindow.SRange` (:53) | 有 | 有 MainWindow.axaml.cs:2915 → GenParamGenerator.cs:133-134 | 有 | ok |
| `genParam(avePPrev)` | globalVar.tcl:317 | 无 | 无 | 无 | 无（旧版写 :3469/清 :3606，唯一读取 :3448 被注释） | 缺失 |
| `genParam(autoAdjustRen2)` | globalVar.tcl:318 | `GenParamWindow.AutoAdjustRen2` (:56) | 有 | 有 MainWindow.axaml.cs:2951/2961 | 有 | ok |
| `genParam(autoAdjustRen2Opt)` | globalVar.tcl:319 | `GenParamWindow.AutoAdjustRen2Opt` (:59) | 有 | 有 MainWindow.axaml.cs:2962 | 有 | ok |
| `genParam(autoAdjustRen2Pattern)` | globalVar.tcl:320 | `GenParamWindow.AutoAdjustRen2Pattern` (:62) | 有 | 有 MainWindow.axaml.cs:2963 → GenParamAutoAdjust2 | 有 | ok |
| `genParam(suffix)` | globalVar.tcl:321 | `GenParamWindow.Suffix` (:65) | 有 | 有 MainWindow.axaml.cs:2910 → GenParamGenerator.cs:106-108 | 有 | ok |
| `genParam(useAliasMax)` | globalVar.tcl:322 | `GenParamWindow.UseAliasMax` (:68) | 有 | 有 MainWindow.axaml.cs:2911 → GenParamGenerator.cs:111 | 有 | ok |
| `genParam(aliasMax)` | globalVar.tcl:323 | `GenParamWindow.AliasMax` (:71) | 有 | 有 MainWindow.axaml.cs:2912 → GenParamGenerator.cs:115 | 有 | ok |
| `genParam(aliasRecList)` | globalVar.tcl:324 | `GenParamWindow.AliasRecList` (:74) | 有 | 有 MainWindow.axaml.cs:2874-2899 → GenParamGenerator FileOrder | 无（`GenParamState`(GenParamWindow.axaml.cs:528-563) 无该字段；:526 注释明确"按 B4 约定不落盘"） | 偏差 |
| `genParam(underScoreMode)` | globalVar.tcl:325 | `GenParamWindow.UnderScoreMode` (:77) | 有 | 有 MainWindow.axaml.cs:2913/2963 → GenParamGenerator.cs:88 | 有 | ok |

##### A8. estimate

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `estimate(S)` | globalVar.tcl:329 | `EstimateParamWindow.EstimateS` (EstimateParamWindow.axaml.cs:98) | 有 | 有 MainWindow.axaml.cs:2796 | 有 | ok |
| `estimate(E)` | globalVar.tcl:330 | `EstimateE` (:100) | 有 | 有 MainWindow.axaml.cs:2801 | 有 | ok |
| `estimate(C)` | globalVar.tcl:331 | `EstimateC` (:102) | 有 | 有 MainWindow.axaml.cs:2806 | 有 | ok |
| `estimate(P)` | globalVar.tcl:332 | `EstimateP` (:104) | 有 | 有 MainWindow.axaml.cs:2811 | 有 | ok |
| `estimate(O)` | globalVar.tcl:333 | `EstimateO` (:106) | 有 | 有 MainWindow.axaml.cs:2816 | 有 | ok |
| `estimate(minC)` | globalVar.tcl:334 | `EstimateParamWindow.MinConsonant` (:92) | 有 | 有 MainWindow.axaml.cs:2758 → ParamEstimator.cs:180/209 | 有 | ok |
| `estimate(ovl)` | globalVar.tcl:335 | `EstimateParamWindow.OvlRatio` (:95) | 有 | 有 MainWindow.axaml.cs:2768 → ParamEstimator.cs:251/258 | 有 | ok |
| `estimate(frameLength)` | globalVar.tcl:336 | `EstimateParamWindow.FrameLength` (:50) | 有 | 有 MainWindow.axaml.cs:2757 → ParamEstimator.cs:73 | 有 | ok |
| `estimate(hpfPattern)` | globalVar.tcl:338 | `EstimateParamWindow.HpfPattern` (:62) | 有 | 有 MainWindow.axaml.cs:2770 → ParamEstimator.cs:214 | 有 | ok |
| `estimate(lpfPattern)`（补查） | globalVar.tcl:339 | `EstimateParamWindow.LpfPattern` (:65) | 有 | 有 MainWindow.axaml.cs:2771 → ParamEstimator.cs:214 | 有 | ok |
| `estimate(preEstimateParam)`（补查） | globalVar.tcl:337 | `EstimateParamWindow.PreEstimateParam` (:109) | 有（勾选框 :349-357） | 无（仅本文件内做灰化 :597；MainWindow 从不读它，旧版 :6148 的"每 wav 自动推定"语义未实现） | 有 | 偏差 |

##### A9. pZeroCross

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `pZeroCross(S)` | globalVar.tcl:348 | `ZeroCrossWindow.CorrectLeftBlank` (ZeroCrossWindow.axaml.cs:57) | 有（CheckBox） | 有 MainWindow.axaml.cs:2415 | 无（窗口构造永远全 true，MainWindow.axaml.cs:2305） | 偏差 |
| `pZeroCross(C)` | globalVar.tcl:349 | `CorrectConsonant` (:60) | 有 | 有 :2416 | 无 | 偏差 |
| `pZeroCross(E)` | globalVar.tcl:350 | `CorrectRightBlank` (:63) | 有 | 有 :2417 | 无 | 偏差 |
| `pZeroCross(P)` | globalVar.tcl:351 | `CorrectPreUtterance` (:66) | 有 | 有 :2418 | 无 | 偏差 |
| `pZeroCross(O)` | globalVar.tcl:352 | `CorrectOverlap` (:69) | 有 | 有 :2419 | 无 | 偏差 |

##### A10. paramS_bk / paramU_bk / sv

| 全局量 | 定义行 | C# 字段（文件:行） | 写 | 读 | 持久化 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| `paramS_bk(N)` | globalVar.tcl:357 | 无 | 无 | 无 | 不适用 | 不适用 |
| `paramU_bk(N)` | globalVar.tcl:358 | 无 | 无 | 无 | 不适用 | 不适用 |
| `paramS_bk(i)` | globalVar.tcl:359 | 无 | 无 | 无 | 不适用 | 不适用 |
| `paramU_bk(i)` | globalVar.tcl:360 | 无 | 无 | 无 | 不适用 | 不适用 |
| `sv(toneList)` | globalVar.tcl:122 | `SettingsWindow.ToneNames` (SettingsWindow.axaml.cs:75-76)；`SynTestWindow` 同名常量 | 常量 | 有 SettingsWindow.axaml.cs:710/732/738 | 不适用（常量） | ok |
| `sv(sinScaleMin)` | globalVar.tcl:123 | `SettingsWindow.SinScaleMin` (:78) = 2 | 常量 | 有 :232/239/766 | 不适用 | ok |
| `sv(sinScaleMax)` | globalVar.tcl:124 | `SettingsWindow.SinScaleMax` (:79) = 5 | 常量 | 有 :232/766 | 不适用 | ok |
| `sv(sinScale)` | globalVar.tcl:125 | 无表；钢琴键/横线按 MIDI 现算（PitchRenderer.cs:205-231、ParamCanvas.cs:757-770） | 不适用 | 有（等价绘制） | 不适用 | ok |
| `sv(sinNote)` | globalVar.tcl:126 | 无表；`ToneNames`+octave 拼名（ParamCanvas.cs:836-843） | 不适用 | 有 | 不适用 | ok |

#### B. 汇总一：有写无读

1. **`power(vLow)/power(uttLow)/power(uttHigh)/power(uttKeep)` → `PowerSettings` 四个死字段**（PowerSettings.cs:14/16/18/20）。
   唯一写入点是 `CopySettings` 自拷贝（SettingsWindow.axaml.cs:1042-1045），全仓无读取；Settings 窗口的 `<Power>` 组
   （SettingsWindow.axaml:161-190）也没有这四个输入框。旧版它们是 estimate 窗口的全局量（proc-setParam.tcl:5810/5857/5847/5866），
   并被推定算法直接消费（:6178/:6192/:6238/:6329）。C# 的实际消费者改成 `EstimateParamWindow` + `estimateparam.json`
   （EstimateParamWindow.axaml.cs:68-83 → MainWindow.axaml.cs:2759-2767），于是 settings.json 里留下四个永远不会生效的键。
2. **`estimate(preEstimateParam)`**（EstimateParamWindow.axaml.cs:109）：写+落盘齐全，但只在窗口内做灰化（:597），
   MainWindow 的推定循环（MainWindow.axaml.cs:2780-2822）从不读它 → 旧版 :6148 "每个 wav 自动重估" 的开关没有行为。
3. **`f0(min)/f0(max)` 的分析范围**：有 UI（SettingsWindow.axaml:234-238）、有写（SettingsWindow.axaml.cs:628-629）、
   也"有读"，但唯一读取（MainWindow.axaml.cs:1727-1728）只是**显示范围的回退值**，提取器拿不到 → 实质等于有写无读（详见 `f0(min)/f0(max)` 偏差条）。

#### C. 汇总二：有读无写

1. **`PitchRenderer.EstimateF0Series` 的 fmin/fmax**：`config.fmin = 32.70; config.fmax = 2093.0`（PitchRenderer.cs:135-136）
   被真正用于分析，但没有任何代码把 `F0Settings.MinHz/MaxHz` 传进来；`ParamCanvas.cs:1102` 调用只传 frame/window/method。
2. **`GenParamOptions.AutoAdjustRenVLowDb`**（GenParamGenerator.cs:28 定义，:134 消费）：全仓没有赋值点，
   MainWindow.axaml.cs:2901-2917 构造 options 时漏了它，所以 `genParam(vLow)` 的对话框值读不进算法。
3. **`EstimateParamWindow.AppName`**（EstimateParamWindow.axaml.cs:112，默认 "setParam"）：被 `IsOremo`（:121）读取决定是否隐藏
   "Apply to Selected"，但没有任何调用方赋值 → 旧版 `sv(appname)=="OREMO"` 分支（:6003 注释所述）在 C# 里恒不成立。

#### D. 汇总三：未持久化

1. **`pZeroCross(S/C/E/P/O)`**：旧版在 init 文件里（globalVar.tcl:228 含 pZeroCross，且无排除项）；
   C# `ZeroCrossWindow` 没有 Store，`MainWindow.axaml.cs:2305` 每次 `new ZeroCrossWindow(true,true,true,true,true)` 全勾选 → 用户上次的勾选丢失。
2. **`genParam(aliasRecList)`**：旧版随 genParam 数组落盘（globalVar.tcl:228，排除项里没有它）；
   C# `GenParamState`（GenParamWindow.axaml.cs:528-563）无该字段，注释 :526 明确不落盘 → 每次重开窗口都要重选列表。
3. **`uttTiming(clickWav)`**：旧版随 uttTiming 落盘；C# `UttTimingState`（UttTimingWindow.axaml.cs:360-380）只有 Tempo/PreCount/Mix → 自定义节拍器 wav 不保留。
4. 附：`f0(synTone)/f0(synOctave)`（SynTestWindow 无任何 Store）同样未持久化；`chCell/chAlias/ctWav` 旧版本就不落盘，不算偏差。

#### E. 偏差详情

##### B2-DEV-01　`f0(min)/f0(max)` 分析范围未传给 F0 提取器　[P1]
- **原版语义**：F0 提取时把 `f0(min)/f0(max)` 当作 pitch 搜索上下限：
  `proc-setParam.tcl:7950-7954` `sndF0 pitch -method $f0(method) -framelength $f0(frameLength) -windowlength $f0(windowLength) -maxpitch $f0(max) -minpitch $f0(min)`；
  推定路径同样（`:6262-6264`、`:5513-5515`）。默认 `f0(max)=800`、`f0(min)=60`（globalVar.tcl:146-147）。
- **C# 现状**：`ParamCanvas.cs:1102` `PitchRenderer.EstimateF0Series(wav, frame, window, method)`，只有 3 个参数；
  `PitchRenderer.cs:135-136` pYIN 配置写死 `fmin = 32.70 / fmax = 2093.0`；`EstimateF0`/`EstimateF0Amdf` 内部又写死 `fmin=80 / fmax=2000`（:344-345、:405-406）。
  `ParamEstimator.cs:187` 同样只传 frame/window。
- **差异**：真正的分析范围有两个写死值（32.7–2093 / 80–2000），与设置里的 60–800 均不一致；用户改 F0 上下限对曲线与 C/P 推定零影响。
- **影响**：低音（<80Hz，如男声低音/长音）永远测不出；>2000Hz 的假峰可能被当基频；Settings 窗口的 Min/Max 是无效旋钮。
- **修复建议**：给 `EstimateF0Series`/`EstimateF0At`/`Detect`/`Render*` 增加 minHz/maxHz 参数，由 `ParamCanvas.F0MinHz/F0MaxHz`… 注意必须新加"分析范围"通道（`F0Settings.MinHz/MaxHz`），
  不要把显示用的 `ShowMinHz/ShowMaxHz` 混进去；`GetPreciseTrack` 的 `PyinConfig` 也用同一对值。
- **验证方式**：单测：合成 50Hz 正弦 + 400Hz 正弦，断言 MinHz=40 时能出 50Hz、MinHz=100 时出无声；实机：把 Min 改成 40 看低音行曲线是否出现。

##### B2-DEV-02　`f0(showMax)` 默认值与回退链错误　[P2]
- **原版语义**：`f0(showMax)=400`、`f0(showMin)=60`（globalVar.tcl:148-149），且这**不是**分析范围；`fixShowRange` 为 0 时才用数据自适应（:7984-7990）。
- **C# 现状**：`F0Settings.ShowMaxHz` 默认 0（PanelSettings.cs:34），`MainWindow.axaml.cs:1728` 在 `ShowMaxHz<=0` 时回退到**分析上限** `MaxHz=800`；
  Settings 窗口的初始显示值是 `B5=988`（SettingsWindow.axaml.cs:49-51），用户一按 OK 就把 988 写进 `ShowMaxHz`。
- **差异**：默认显示范围是 60–800（或 60–988），不是 60–400；"没设置过"与"分析范围"被混为一谈。
- **影响**：默认 F0 面板纵向压缩一半以上，3×3 点更贴底，键盘区标签过密。
- **修复建议**：`ShowMinHz/ShowMaxHz` 给 60/400 的真实默认值（或可空 int?），去掉 MainWindow 里回退到 MinHz/MaxHz 的分支；
  SettingsWindow 的 ShowMaxTone/Octave 初值用 400Hz 反推（G4）。
- **验证方式**：单测 `F0Settings` 默认值 → `F0Display.ComputeRange` 返回 (60,400)；实机新建配置打开 F0 面板看纵轴。

##### B2-DEV-03　`genParam(vLow)` 与 `estimate` 的 power 参数被拆成两套存储　[P1]
- **原版语义**：`power(uttLow/uttHigh/uttKeep/vLow/windowLength/preemphasis/window)` 是**同一个全局数组**，
  estimate 窗口的 entry 直接 `-textvar power(...)`（:5767/5774/5783/5810/5857/5866），因此改 estimate 窗口会立刻改变主窗口功率曲线；
  推定算法读同一份值（:6158-6159、:6178、:6192、:6238、:6329）。
- **C# 现状**：settings.json 的 `PowerSettings`（PowerSettings.cs）与 estimateparam.json 的 `EstimateParamWindow`（axaml.cs:50-89）是两套互不同步的数据；
  `MainWindow.axaml.cs:2755-2775` 的推定只吃对话框值，`MainWindow.axaml.cs:1738-1741` 的画布只吃 Settings 值。
- **差异**：在 Estimate 窗口改 Window Length / Pre-emphasis / Window 不再影响功率面板；反之 Settings 里改也不影响推定默认值。
  且 `PowerSettings.UttLow/UttHigh/UttKeep/VLow` 彻底失去 UI（见 §B.1）。
- **影响**：用户按旧习惯调一个地方期望两处生效，实际只有一处；四个阈值只能从 estimate 窗口进。
- **修复建议**：让 EstimateParamWindow 的 power(...) 组直接读写 `PowerSettings`（或让 `ParamEstimateOptions` 的默认值取自 `PowerSettings`），
  删掉 `PowerSettings.VLow/UttLow/UttHigh/UttKeep` 与 estimateparam.json 中的重复字段之一。
- **验证方式**：单测：改 Settings.Power.WindowSeconds 后新建估算 options 的 WindowSeconds 应跟随；实机：改 estimate 窗口 Window Length 后功率曲线形态变化。

##### B2-DEV-04　`genParam(vLow)` 未接入生成器　[P1]
- **原版语义**：`:3430` `set vLow [expr $aveP - $genParam(vLow)]`（autoAdjustRen 的功率凹陷阈值）。
- **C# 现状**：`GenParamOptions.AutoAdjustRenVLowDb` 默认 5（GenParamGenerator.cs:28），`:134` 使用；`MainWindow.axaml.cs:2901-2917` 没赋值。
- **差异**：对话框里改 vLow 无效，永远按 5 dB。
- **影响**：先行发声自动修正对"功率凹陷"的判定与旧版不一致，弱气声/浊音行偏移。
- **修复建议**：`AutoAdjustRenVLowDb = ParseDouble(dialog.VLow, 5)` 加进 options 初始化。
- **验证方式**：单测：把 VLow 设成 20 与 0，`AutoAdjustRen` 结果应不同。

##### B2-DEV-05　`f0(checkVol)` 无对应：试听音量写死　[P2]
- **原版语义**：`packToneList(... $f0($vol))`（:4936）把 `f0(checkVol)=4000`（globalVar.tcl:127）传给 `playSin`，三处入口用 checkVol（:7604/7606/7621）。
- **C# 现状**：`SettingsWindow.PlayToneTest` 固定音量 0.25（SettingsWindow.axaml.cs:286-300），没有配置项。
- **影响**：试听响度与旧版（4000/32768≈0.12）不一致；无 UI 可调（旧版也没有独立 UI，但值可被 init 文件改）。
- **修复建议**：新增 `F0Settings.CheckVolume`（默认 4000）并按其换算振幅；或在注释里声明该值故意固定。
- **验证方式**：实机点三次 Play 对比响度。

##### B2-DEV-06　`plugin(N)` 插件机制整体缺失　[P2]
- **原版语义**：`plugin(N)` 为插件数（globalVar.tcl:103-110 注释定义了 name/execute/argv/needF0/F0unit/needPower 六元组），`plugin.log` 也可佐证存在外部命令调用。
- **C# 现状**：全仓 grep `plugin`/`Plugin`，只有 `IntegrationLog.cs:9` 的日志文件名、`MainWindow.axaml.cs:3822` 的 lib-an 提示文案与翻译文本；没有任何插件枚举/执行/参数拼装代码。
- **差异**：插件功能未移植。
- **影响**：依赖 plugins/ 的外部处理（旧版可挂任意命令行）无法使用；只有内置的 lib-an 占位提示。
- **修复建议**：确认是否规划内；若不做，在 ALIGN-HANDOFF 里登记为"明确不做"，并让菜单不出现相关入口。
- **验证方式**：需产品确认（无自动化可测）。

##### B2-DEV-07　`pZeroCross` 五项不持久化　[P2]
- **原版语义**：pZeroCross 属于 init 文件数组（globalVar.tcl:228），默认全 1（:348-352）。
- **C# 现状**：`MainWindow.axaml.cs:2305` `new ZeroCrossWindow(true,true,true,true,true)`；窗口无 store。
- **差异**：无法记住上次勾选；因默认恰好都是 1，只有用户主动取消某项后才可感知。
- **修复建议**：把五项并入 settings.json（例如 `ZeroCrossSettings` 或 EditingSettings 子项），MainWindow 传当前值。
- **验证方式**：实机取消 Overlap → 关窗 → 重开，应仍为未勾选。

##### B2-DEV-08　`genParam(aliasRecList)` / `uttTiming(clickWav)` / `f0(synTone,synOctave)` 未持久化　[P2]
- **原版语义**：三者都在 init 文件数组内（globalVar.tcl:228，排除项 :231-252 未包含它们）。
- **C# 现状**：`GenParamState` 无 AliasRecList（GenParamWindow.axaml.cs:526 注释"按 B4 约定不落盘"）；
  `UttTimingState` 无 ClickWav（UttTimingWindow.axaml.cs:360-380）；SynTestWindow 完全没有 Store。
- **影响**：每次重开自动生成/发声时机/测试合成窗口都要重新选文件与音高。
- **修复建议**：三个 State 各补字段（路径为绝对路径，落盘前做存在性校验即可）；若坚持"路径不落盘"，需在 ALIGN-HANDOFF 记为有意偏差。
- **验证方式**：实机三窗口各改一次 → 重启 → 值应保留。

##### B2-DEV-09　`estimate(preEstimateParam)` 语义未实现　[P2]
- **原版语义**：:6148 `if {$estimate(preEstimateParam)}` 决定"每个 wav 重新自动推定各参数" vs 复用已有 S/C/P/O 值（:6165/6189/6236/6300/6352 的 `if $estimate(X)` 分支与之配合）。
- **C# 现状**：EstimateParamWindow.PreEstimateParam 只控制 5 个固定值 entry 的灰化（:597），MainWindow.axaml.cs:2796-2819 只看 `dialog.EstimateS/E/C/P/O`。
- **差异**：旧版"有 S 就不重估 S、有 C 就不重估 C"的逐项保留逻辑在 C# 里靠 5 个勾选框实现（近似），但 `preEstimateParam` 的"整行自动/整行固定"模式缺失。
- **影响**：批量推定可能覆盖用户已手工调好的行（取决于勾选），与旧版默认路径不完全一致。
- **修复建议**：在 MainWindow 推定循环里读 `dialog.PreEstimateParam`：为 1 时按勾选项重估，为 0 时只填空值（旧版 `[array names paramS ...] == ""` 语义）。
- **验证方式**：单测/实机：预先填好某行 S 与 C，分别用两种模式推定，观察是否被覆盖。

##### B2-DEV-10　`genParam(avePPrev)` 缺失　[P2]
- **原版语义**：`set genParam(avePPrev) $aveP`（:3469）保存上一行平均功率，供下一行比较；复位 `:3606`；真正的读取 `:3448` 被注释掉。
- **C# 现状**：无对应字段；`GenParamGenerator` 是无状态纯函数（GenParamGenerator.cs:44-160）。
- **差异**：旧版这条链路本身已半废弃，属"形式缺失"。
- **修复建议**：无（若确认 :3448 一直注释，可标为不适用并在文档记录）。
- **验证方式**：人工确认 Tcl 注释块。

#### F. 自证区（供抽查）

1. **结论：`f0(min)/f0(max)` 不进提取器。**
   - Tcl：`proc-setParam.tcl:7952-7954` `-maxpitch $f0(max) -minpitch $f0(min)`（推定处 `:6263-6264` 同）。
   - C#：`PitchRenderer.cs:135-136` `config.fmin = 32.70; config.fmax = 2093.0;`；`ParamCanvas.cs:1102`
     `PitchRenderer.EstimateF0Series(wav, frame, window, method)`（形参只有 frame/window/method，PitchRenderer.cs:94-98）。
   - 证明：调用点没有范围入参，提取器内部是写死常量，故设置里的 Min/Max 不参与分析。

2. **结论：`PowerSettings.UttLow/UttHigh/UttKeep/VLow` 无读取者。**
   - 定义：`PowerSettings.cs:14-20`；唯一写入：`SettingsWindow.axaml.cs:1042-1045`（`to.Power.X = from.Power.X`，纯复制）。
   - 反证 grep：`Power\.(VLow|UttLow|UttHigh|UttKeep)` 全仓仅上述两处（另 `SettingsWindow.axaml` 的 `<Power>` 组 161-190 只有颜色/帧长/窗/预加重/窗长，无阈值输入框）。
   - 证明：settings.json 里这四个键没有任何消费者。

3. **结论：`genParam(vLow)` 断链。**
   - Tcl：`proc-setParam.tcl:3430` `set vLow [expr $aveP - $genParam(vLow)]`。
   - C#：`GenParamGenerator.cs:28` `AutoAdjustRenVLowDb { get; init; } = 5`，`:134` 使用；
     `MainWindow.axaml.cs:2901-2917` 的 options 初始化里没有该字段（只有 Bpm/Start/.../SearchRangeSeconds/FileOrder）。
   - 证明：`ParseDouble(dialog.SRange,300)/1000d` 有赋值，紧邻的 `dialog.VLow` 没有，故永远 5。

4. **结论：`f0(showMax)` 默认 400 丢失。**
   - Tcl：`globalVar.tcl:148` `set f0(showMax) 400`。
   - C#：`PanelSettings.cs:34` `public double ShowMaxHz { get; set; }`（无初始值 = 0）；`MainWindow.axaml.cs:1728`
     `Canvas.F0MaxHz = _settings.F0.ShowMaxHz > 0 ? _settings.F0.ShowMaxHz : _settings.F0.MaxHz;`，而 `MaxHz=800`（PanelSettings.cs:29）。
   - 证明：默认路径给出的显示上限是 800，不是 400；Settings 窗口另一处默认 988（SettingsWindow.axaml.cs:51）。

5. **结论：`pZeroCross` 不持久化。**
   - Tcl：`globalVar.tcl:228` `arrayForInitFile {v f0 power startup dev uttTiming genParam estimate pZeroCross}`，排除表 :231-252 未排除 pZeroCross。
   - C#：`MainWindow.axaml.cs:2305` `new ZeroCrossWindow(true, true, true, true, true)`，`ZeroCrossWindow.axaml.cs` 全文无 `Json`/`Store` 字样。
   - 证明：每次打开都回到全勾选，与旧版"恢复上次状态"不同。

#### G. 需要主智能体裁决的两点
1. `Settings.F0.Method` 默认 `pYIN`（PanelSettings.cs:25）vs 旧版 `f0(method)=ESPS`（globalVar.tcl:143）与 SettingsWindow 界面默认 `ESPS`（SettingsWindow.axaml.cs:41）——三处不一致，不在本任务 91 行范围内，但影响 F0 提取路径。
2. `chCell(ccMode/ccVal/restrictMode/rVal)`：旧版是会话级记忆（用户上次选择保留），C# 每次 `new ChangeCellWindow(1, cell, 1, "0")`（MainWindow.axaml.cs:1779）重置。我按"旧版不落盘 + 默认值相同"判 ok，若认为会话记忆也算行为，应降级为 P2 偏差。

---

## 2.10 bind 与键鼠：180 个核对项

### C. bind 表 / 键鼠 / 窗口级 Esc・Return / UI proc 审计

> 审计员：aud-c1　时间：2026-12-07
> 覆盖：`.audit\binds.txt` 138 条 bind + 窗口级 `<Escape>/<Return>` 23 条 + `setParam.tcl` 里 9 个 UI proc = **170 条**；
> 另加任务点名要求核对、但 `binds.txt` 未收录的 **10 条 canvas item 级 bind**（中键 5 + 参数线 ButtonPress-1 5），见 A-4。
> 事实来源：`.audit\tcl-utf8\setParam.tcl`、`.audit\tcl-utf8\proc-setParam.tcl`（行号即原 `setParam.tcl` 行号，已用 Read 工具与 Select-String 双向核对）。
> C#：`src\SetParam.App\MainWindow.axaml.cs`（MW）、`Ui\ParamCanvas.cs`（PC）、`Ui\TkTable.cs`（TT）、`Views\*.axaml.cs`（VW）。
> **注意**：本机 PowerShell 5.1 的 `Get-Content` 会把 `proc-setParam.tcl` 读成 9721 行（真实 10484 行，纯 LF），
> 用它取行号会错位 ~700 行；本报告所有 Tcl 行号来自 Read 工具 / `Select-String`（两者一致）。

#### 结论统计

- ok: **119**　偏差: **33**　缺失: **21**　不适用: **6**　未验证: **1**（合计 180 行核对项）
- 主表 170 条（138 + 23 + 9）：ok 110 / 偏差 32 / 缺失 21 / 不适用 6 / 未验证 1
- 补充 A-4 共 10 条：ok 9 / 偏差 1

---

#### A. 明细表

##### A-1. `.audit\binds.txt` 138 条（Tcl 行 = `setParam.tcl` 原行号）

| # | Tcl 行 | 绑定 | 原版动作（proc + 定义行） | C# 处理（文件:行） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | 318 | `.saveDir.dir <FocusIn>` | `focus .`：把焦点踢回主窗，防 Tab 聚焦后 `$c` 的 F1–F5 失效（`setParam.tcl:318`） | `MainWindow.axaml:48` 是普通 Button，无 FocusIn/焦点拦截；MW 只在隧道阶段截 F10（MW:4406） | 偏差 |
| 2 | 319 | `.saveDir.sel <FocusIn>` | 同上（`setParam.tcl:319`） | `MainWindow.axaml:50`，同 #1 | 偏差 |
| 3 | 355 | `. <Down>` | `nextList`（`proc-setParam.tcl:9250`） | MW:4619-4623 `MoveRow(1)` | ok |
| 4 | 356 | `. <KeyPress-2>` | `nextList`（9250） | MW:4620 只认 `Key.NumPad2`，无 `Key.D2` | 偏差 |
| 5 | 357 | `. <KeyPress-j>` | `nextList`（9250） | MW:4621 `Key.J` | ok |
| 6 | 358 | `. <KeyPress-s>` | `nextList`（9250） | MW:4622 `Key.S`（`!ctrl` 守卫） | ok |
| 7 | 359 | `. <Alt-Down>` | `nextWav`（9213） | MW:4594-4598 `MoveToAdjacentFileId(1)` | ok |
| 8 | 360 | `. <Up>` | `prevList`（9263） | MW:4625-4629 `MoveRow(-1)` | ok |
| 9 | 361 | `. <KeyPress-8>` | `prevList`（9263） | MW:4626 只认 `Key.NumPad8` | 偏差 |
| 10 | 362 | `. <KeyPress-k>` | `prevList`（9263） | MW:4627 | ok |
| 11 | 363 | `. <KeyPress-w>` | `prevList`（9263） | MW:4628 | ok |
| 12 | 364 | `. <Alt-Up>` | `prevWav`（9232） | MW:4594-4598 | ok |
| 13 | 365 | `. <Right>` | `$c xview scroll 1 unit` | MW:4631-4636 `Canvas.ScrollBy(ViewSeconds/10)` | ok |
| 14 | 366 | `. <KeyPress-6>` | 同上 | MW:4632 只认 `Key.NumPad6` | 偏差 |
| 15 | 367 | `. <KeyPress-l>` | 同上 | MW:4633 `Key.L` | ok |
| 16 | 368 | `. <KeyPress-d>` | 同上 | MW:4634 `Key.D` | ok |
| 17 | 369 | `. <Left>` | `$c xview scroll -1 unit` | MW:4638-4643 | ok |
| 18 | 370 | `. <KeyPress-4>` | 同上 | MW:4639 只认 `Key.NumPad4` | 偏差 |
| 19 | 371 | `. <KeyPress-a>` | 同上 | MW:4640 | ok |
| 20 | 372 | `. <KeyPress-h>` | 同上 | MW:4641 | ok |
| 21 | 373 | `. <KeyPress-q>` | `$c xview moveto 0` | MW:4645-4647 `ScrollToStart()` | ok |
| 22 | 382 | `. <Control-space>` | `playFromStoE`（4487）→ `togglePlay`（4463） | MW:4547-4549 `PlayRange()`（MW:3997 播 S..E） | ok |
| 23 | 383 | `. <Control-Alt-p>` | `playFromStoE`（4487） | MW:4551-4553 `case Key.P when alt` → `PlayRange()` | ok |
| 24 | 384 | `. <Control-F1>` | `playRange 1`（4534，读 `v(setPlayRange,1,*)`） | MW:4466-4469 `PlayNamedRange(1)`（MW:4353） | ok |
| 25 | 385 | `. <Control-F2>` | `playRange 2`（4534） | MW:4470-4472 | ok |
| 26 | 386 | `. <Control-F3>` | `playRange 3`（4534） | MW:4474-4476 | ok |
| 27 | 387 | `. <Control-F4>` | `playRange 4`（4534） | MW:4478-4480 | ok |
| 28 | 388 | `. <Control-F5>` | `playRange 5`（4534） | MW:4482-4484 | ok |
| 29 | 389 | `. <space>` | `togglePlay`（4463，正段/整段） | MW:4649-4652 `TogglePlay()`（MW:3987） | ok |
| 30 | 390 | `. <Control-p>` | `togglePlay`（4463） | MW:4555-4557 | ok |
| 31 | 391 | `. <KeyPress-5>` | `togglePlay`（4463） | MW:4650 只认 `Key.NumPad5`，无 `Key.D5` | 偏差 |
| 32 | 392 | `. <KeyPress-c>` | 清 `power(fid)/f0(fid)`，`readWavFile`，`Redraw all`（`setParam.tcl:392-397`） | MW:4602-4606 `ReloadCurrentWav()`（MW:1231，保留缩放） | ok |
| 33 | 398 | `. <KeyPress-F8>` | `playUttTiming` | MW:4662-4664 `PlayUttTiming()`（MW:4216） | ok |
| 34 | 399 | `. <KeyPress-F9>` | `cutBlank` | MW:4666-4668 `CutBlank()`（MW:1971） | ok |
| 35 | 400 | `. <KeyPress-F10>` | `playSyn` | MW:4406（隧道）+ MW:4670-4672 `PlaySyn()` | ok |
| 36 | 402 | `. <KeyPress-F6>` | `nextList`（9250） | MW:4674-4676 | ok |
| 37 | 403 | `. <KeyPress-F7>` | `prevList`（9263） | MW:4678-4680 | ok |
| 38 | 404 | `. <Control-F6>` | `nextList`（9250） | MW:4486-4488 `MoveRow(1)` | ok |
| 39 | 405 | `. <Control-F7>` | `prevList`（9263） | MW:4490-4492 | ok |
| 40 | 406 | `. <Alt-F6>` | `nextWav`（9213） | MW:4610-4614 | ok |
| 41 | 407 | `. <Alt-F7>` | `prevWav`（9232） | MW:4610-4614 | ok |
| 42 | 411 | `. <Control-s>` | `saveParamFile $v(paramFile)`（存到当前 oto，无对话框） | MW:4530-4533 `SaveCurrentSet()`（MW:1597） | ok |
| 43 | 412 | `. <Control-Shift-s>` | `saveParamFile`（无参=另存为） | MW:4526-4529 `SaveCurrentSetAs()` | ok |
| 44 | 413 | `. <Control-o>` | `readParamFile; resetDisplay` | MW:4534-4537 `OpenOtoFile()`（MW:1418，用文件选择器） | ok |
| 45 | 415 | `. <Alt-F4>` | `Exit`（8682，脏数据时 Save/SaveAs/Discard/Cancel） | 系统 Alt+F4 → MW:3856 `OnClosing` + MW:3876 `ConfirmExitAsync` | ok |
| 46 | 416 | `. <Control-f>` | `searchParam`（4099） | MW:4510-4513 `OpenSearch()`（MW:2627） | ok |
| 47 | 417 | `. <Control-g>` | `doSearchParam 1`（4140） | MW:4514-4516 `DoSearch(forward:!shift)` | ok |
| 48 | 418 | `. <Control-n>` | `doSearchParam 1`（4140） | MW:4518-4520 | ok |
| 49 | 419 | `. <Control-G>` | `doSearchParam 0`（向上） | MW:4515 `forward: !shift` | ok |
| 50 | 420 | `. <Control-N>` | `doSearchParam 0` | MW:4519 | ok |
| 51 | 426 | `. <Control-z>` | `undo`（10241） | MW:4543-4546 `Undo()`（MW:1527） | ok |
| 52 | 427 | `. <Control-y>` | `redo`（10259） | MW:4538-4542 | ok |
| 53 | 428 | `. <Control-Z>` | `redo`（10259） | MW:4538 `case Key.Z when shift` | ok |
| 54 | 429 | `. <Control-Alt-@>` | `autoAdjustRen2sel`（3711）→ 按选区按 wav 分段调 `autoAdjustRen2`（3748，调 `tools/modifyPre.exe`），`pushUndo rct` | **无任何处理器**：MW:4462-4573 的 ctrl 分支无 `@`/Oem 键；全仓 `grep AutoAdjust` 只有 GenParam 批处理路径（MW:2951-2964），无"对选区做 MFCC 补正"入口 | 缺失 |
| 55 | 430 | `. <KeyPress-P>`（Shift+P） | toggle `v(setP)` + `RedrawParam`（`setParam.tcl:430-437`） | MW:4585-4591 `Canvas.SetP = !Canvas.SetP` + `SyncSetSPChecks` | ok |
| 56 | 438 | `. <KeyPress-L>`（Shift+L） | toggle `v(setS)` + `RedrawParam`（`setParam.tcl:438-445`） | MW:4576-4583（并同步 `ParamTable.KeepOtherParamsAbsolute`） | ok |
| 57 | 450 | `. <KeyRelease-n>` | `tk_popup $rclickMenuA`（插件菜单，`setRclickMenuA` 8735） | 无；插件宿主明确不做（ALIGN-HANDOFF §5） | 不适用 |
| 58 | 455 | `. <KeyRelease-F1>` | `KeyReleaseF`（10454）：`pushUndo agn`、清 `pressedKey` | MW:4687-4696 `OnKeyUp` 只处理 alt-link，无按键弹起收尾 | 缺失 |
| 59 | 456 | `. <KeyRelease-F2>` | 同上 | 同上 | 缺失 |
| 60 | 457 | `. <KeyRelease-F3>` | 同上 | 同上 | 缺失 |
| 61 | 458 | `. <KeyRelease-F4>` | 同上 | 同上 | 缺失 |
| 62 | 459 | `. <KeyRelease-F5>` | 同上 | 同上 | 缺失 |
| 63 | 460 | `. <F1>` | `KeyPressF … S`（10433）：按下即 `setParam S`，**并置 pressedKey**，此后 `<Motion>`（541）继续跟随鼠标 | MW:4443-4459 只调一次 `SetParamAtPointer(S)`（MW:1165），无 pressedKey/无跟随；`OnKeyUp` 无对应 | 偏差 |
| 64 | 461 | `. <F2>` | `KeyPressF … O` + 按 `"$v(listSeq),2"` 记撤销 | MW:4448 `SetParamAtPointer(O)`，同样一次性 | 偏差 |
| 65 | 462 | `. <F3>` | `KeyPressF … P` | MW:4449，同上 | 偏差 |
| 66 | 463 | `. <F4>` | `KeyPressF … C` | MW:4450，同上 | 偏差 |
| 67 | 464 | `. <F5>` | `KeyPressF … E` | MW:4451，同上 | 偏差 |
| 68 | 465 | `. <Alt-F1>` | `KeyPressAltF`（10465）：`changeRangeForAltF`（8623）算同 wav 行区间 → `pushUndo rct` → **立刻** `setParam S x 1`（联动全 wav） | MW:4435-4440 只 `StartAltLink(S)`（MW:1134）**arm**，不移动 S；要等用户再拖鼠标/改值才由 MW:1045-1079 `ApplyAltLinkDelta` 联动 | 偏差 |
| 69 | 466 | `. <Alt-F3>` | `KeyPressAltF … P`（同上，`setParam P x 0 1`） | MW:4437 `StartAltLink(P)`，同样只 arm | 偏差 |
| 70 | 483 | `$c <ButtonPress-1>` | 补正模式 → `setParam P`；否则 `clickPlayRange`（4505）；item 级 Sl/Ol/Pl/Cl/El（467-539）负责起拖 `setParam` | PC:1190-1275：命中参数线 → `_dragKind` + `EditStarted`（1270-1274）；补正模式 1222-1240；`ClickPlayRangeMode` 1242-1265 | ok |
| 71 | 508 | `$c <Alt-Button-1>` | 补正模式下 Alt+左键：`changeRangeForAltF` 取同 wav 行区间 → `setParam P x 0 1`（全 wav 联动） | PC:1190-1275 无 Alt 分支（未读 `e.KeyModifiers`），Ctrl/Alt 一律走普通左键路径 | 缺失 |
| 72 | 541 | `$c <Motion>` | 有 pressedKey → 继续 `setParam`；否则 `changeMouseCursor`（694，贴近面板边界时 `sb_v_double_arrow`） | PC:1277-1297 只有拖动分支；全仓无 `Cursor` 赋值（`grep Cursor` 在 Ui/*.cs 无匹配） | 偏差 |
| 73 | 554 | `$cYaxis <ButtonRelease-1>` | 点时间轴：`v(timeUnit)` 在 `Bar/Sec.` 间切换 + `Redraw scale` | 无：PC 无 y 轴命中测试（`YAxisWidth` 只用于绘图 PC:21/231/549），MW 只有菜单 Show→Time Axis（MW:315-327） | 缺失 |
| 74 | 564 | `$cYaxis <ButtonRelease-3>` | 右键 y 轴：`setBPMWindow`（2727 窗口） | 无：`OpenBpm()` 只从菜单进入（MW:325 / MW:2562） | 缺失 |
| 75 | 567 | `. <FocusOut>` | 按键拖动中失焦：`pushUndo agn` + 清 pressedKey（`setParam.tcl:567-572`） | C# 无"按键按住"状态；alt-link 由 `OnKeyUp`（MW:4687）+ 点击兜底（MW:1268-1274）清除 | 不适用 |
| 76 | 581 | `. <Control-Alt-d>` | 显示/隐藏 Tcl console（`conState`） | 无 console；且 MW:4506 `case Key.D` 未判 alt → **Ctrl+Alt+D 在 C# 里删除当前行** | 偏差 |
| 77 | 603 | `. <MouseWheel>` | 鼠标在波形区（y 在 recinfo 与时间轴之间）→ 上=prevList/下=nextList；否则横向滚动 `xview scroll ∓1 unit` | PC:1343-1348 一律 `RowStepRequested`，无"时间轴/轴区 → 横向滚动"分支 | 偏差 |
| 78 | 620 | `. <Alt-MouseWheel>` | 上=prevWav / 下=nextWav | PC:1333-1337 `FileStepRequested(up?-1:1)` | ok |
| 79 | 630 | `. <Shift-MouseWheel>` | 横向滚动 | PC:1338-1342 `ScrollBy(-delta*ViewSeconds/10)` | ok |
| 80 | 640 | `. <Control-MouseWheel>` | 以鼠标 x 为锚横向缩放（仅当 x 在画布内） | PC:1328-1332 `Zoom(up, SecondsAt(x))` | ok |
| 81 | 649 | `. <F11>` | `changeWidth 0`（4282，以鼠标 x 为锚缩小） | MW:4654-4657 `ZoomAtPointer(1/1.5)`（MW:3773） | ok |
| 82 | 650 | `. <F12>` | `changeWidth 1`（放大） | MW:4658-4661 `ZoomAtPointer(1.5)` | ok |
| 83 | 653 | `. <Control-Shift-MouseWheel>` | 按鼠标所在面板改 `v(waveh/spech/powh/f0h)` ±20 + `Redraw scale` | PC:1323-1327 `AdjustPanelHeight(y, ±20)`（PC:1355） | ok |
| 84 | 709 | `$c <B1-Motion>` | 贴近面板边界（±5px）开始 `resizingAxis` 拖动改高度 | 无：PC 拖动只处理参数线（PC:1277-1297），无 resizingAxis | 缺失 |
| 85 | 740 | `. <ButtonRelease-1>` | 松手提交面板高度（改窗口高度 + `Redraw scale`）并清 pressedKey | 无（同上；`OnPointerReleased` PC:1299 只清 `_dragKind`） | 缺失 |
| 86 | 793 | `$c <ButtonPress-3>` | `PopUpMenu`（8776）：缩放档位子菜单、S/P 行为子菜单、四面板显隐、AlwaysOnTop、透明度、推定/零交叉/设置/插件 | PC:60 + PC:1557-1626 只有：四面板显隐、整幅、x10/x50/x100、Play S-E | 偏差 |
| 87 | 804 | `Table <Alt-Left>` | `bindCellLeft`（798）：`v(listC)-1` 并移动选区锚点 | 无 → 落到 MW:4638 `Key.Left`（画布横向滚动） | 缺失 |
| 88 | 805 | `Table <Shift-Tab>` | `bindCellLeft`（798） | TT:475-480 Shift+Tab 列左移（在 0 列时回绕到末列/上一行） | ok |
| 89 | 814 | `Table <Tab>` | `bindCellRight`（807）：`v(listC)+1`（`setCellSelection` 会夹在 1..paramUsize） | TT:481-485 Tab 列右移，末列**回绕到 0 列（标题列）+ 下一行**（Tk 的 `v(listC)` 不会变成 0 列标题） | 偏差 |
| 90 | 815 | `Table <Alt-Right>` | `bindCellRight`（807） | 无 → MW:4631 `Key.Right` 画布横向滚动 | 缺失 |
| 91 | 822 | `Table <Down>` | `bindDown`（817）：`nextList` + `selection anchor active` | TT:463-465 `SelectedRow++` | ok |
| 92 | 823 | `Table <Return>` | `bindDown`（817） | TT:487-489 `Key.Enter` → `SelectedRow++` | ok |
| 93 | 824 | `Table <Control-j>` | `bindDown`（817） | 无：MW:4621 `Key.J` 有 `!ctrl` 守卫，ctrl 分支无 J | 缺失 |
| 94 | 826 | `Table <F6>` | `bindDown`（817） | MW:4674-4676 `MoveRow(1)` | ok |
| 95 | 827 | `Table <Alt-Down>` | `nextWav`（9213） | MW:4594-4598 | ok |
| 96 | 834 | `Table <Up>` | `bindUp`（829）：`prevList` + 锚点 | TT:466-468 | ok |
| 97 | 835 | `Table <Control-k>` | `bindUp`（829） | 无（`Key.K` 有 `!ctrl` 守卫） | 缺失 |
| 98 | 836 | `Table <Control-u>` | `bindUp`（829） | 无（无 `Key.U` 分支） | 缺失 |
| 99 | 837 | `Table <F7>` | `bindUp`（829） | MW:4678-4680 | ok |
| 100 | 838 | `Table <Alt-Up>` | `prevWav`（9232） | MW:4594-4598 | ok |
| 101 | 839 | `Table <KeyPress-F8>` | `playUttTiming` | MW:4662-4664（窗口级，表格焦点也能收到） | ok |
| 102 | 846 | `Table <Left>` | `bindLeft`（841）：`leftInCell` 单元格内左移 + 锚点 | TT:469-471 `SelectedColumn--` | ok |
| 103 | 847 | `Table <Control-h>` | `bindLeft`（841） | 无 ctrl 分支 → MW:4638-4643 把 Ctrl+H 当 `h`，**横向滚动** | 偏差 |
| 104 | 848 | `Table <Control-b>` | `bindLeft`（841） | 无（无 `Key.B` 分支） | 缺失 |
| 105 | 855 | `Table <Right>` | `bindRight`（850） | TT:472-474 | ok |
| 106 | 856 | `Table <Control-l>` | `bindRight`（850） | 无 ctrl 分支 → MW:4631-4636 **横向滚动** | 偏差 |
| 107 | 858 | `Table <MouseWheel>` | `listboxScroll`（8892）：`yview scroll -%D/120 units`（=1 行/格） | TT:289-298 `SetFirstRow(_firstRow - round(delta*3))`（3 行/格），且 Shift 时直接 return | 偏差 |
| 108 | 859 | `Table <Control-c>` | `copyCell %W ","`（9479） | MW:4494-4497 `CopyCellText(",")`（MW:885） | ok |
| 109 | 860 | `Table <Control-x>` | `copyCell` + `doChangeCell 0 "" 1 ""`（复制后清空） | 无 `Key.X` 分支；右键菜单也无 Cut（TT:206-230 / MW:836-883） | 缺失 |
| 110 | 861 | `Table <Control-v>` | `pasteCell %W ","`（9516） | MW:4498-4500 `PasteCellText(",")`（MW:906） | ok |
| 111 | 862 | `Table <Control-i>` | `duplicateEntp %W 1`（9312） | MW:4502-4504 `DuplicateCurrentRow()`（MW:930） | ok |
| 112 | 863 | `Table <Control-d>` | `deleteEntp %W 1`（9378） | MW:4506-4508 `DeleteCurrentRow()`（MW:954） | ok |
| 113 | 866 | `Table <Control-s>` | `saveParamFile $v(paramFile)` | MW:4530 `SaveCurrentSet()` | ok |
| 114 | 867 | `Table <Control-Shift-s>` | `saveParamFile`（另存） | MW:4526 | ok |
| 115 | 868 | `Table <Control-o>` | `readParamFile; resetDisplay` | MW:4534 `OpenOtoFile()` | ok |
| 116 | 870 | `Table <Control-f>` | `searchParam`（4099） | MW:4510 | ok |
| 117 | 871 | `Table <Control-g>` | `doSearchParam 1` | MW:4514 | ok |
| 118 | 872 | `Table <Control-n>` | `doSearchParam 1` | MW:4518 | ok |
| 119 | 873 | `Table <Control-G>` | `doSearchParam 0` | MW:4515 | ok |
| 120 | 874 | `Table <Control-N>` | `doSearchParam 0` | MW:4519 | ok |
| 121 | 875 | `Table <Control-m>` | `changeCell`（1714） | MW:4522-4524 `OpenChangeCell()`（MW:1770） | ok |
| 122 | 876 | `Table <Control-p>` | `togglePlay`（4463） | MW:4555 `TogglePlay()` | ok |
| 123 | 877 | `Table <Shift-space>` | `togglePlay`（4463） | MW:4649-4652（`case Key.Space` 无 shift 判定 → 同样 TogglePlay） | ok |
| 124 | 878 | `Table <Control-space>` | `playFromStoE`（4487） | MW:4547 `PlayRange()` | ok |
| 125 | 879 | `Table <Control-Alt-p>` | `playFromStoE`（4487） | MW:4551 | ok |
| 126 | 880 | `Table <Control-F1>` | `playRange 1`（4534） | MW:4466 | ok |
| 127 | 881 | `Table <Control-F2>` | `playRange 2` | MW:4470 | ok |
| 128 | 882 | `Table <Control-F3>` | `playRange 3` | MW:4474 | ok |
| 129 | 883 | `Table <Control-F4>` | `playRange 4` | MW:4478 | ok |
| 130 | 884 | `Table <Control-F5>` | `playRange 5` | MW:4482 | ok |
| 131 | 885 | `Table <ButtonRelease-1>` | `+jumpList %W %x %y`（9277）：松手时定行/列并 `LoadEntry`（换 wav） | TT:300-339 在**按下**即定行、TT:341-362 拖动中每格都抛 `SelectionChanged` → MW:817-834 每次都 `LoadEntry`（`Canvas.LoadWav`） | 偏差 |
| 132 | 886 | `Table <Control-Alt-@>` | `autoAdjustRen2sel`（3711） | 无（同 #54） | 缺失 |
| 133 | 887 | `Table <Control-Alt-d>` | console 显隐 | 无；且 Ctrl+Alt+D → MW:4506 删除行 | 偏差 |
| 134 | 896 | `Table <Alt-F4>` | `Exit`（8682） | 系统 Alt+F4 → MW:3856 `OnClosing` | ok |
| 135 | 900 | `Table <Button-3>` | `tk_popup $rclickMenuTable`（`setPopUpMenuTable` 8833） | TT:116 `ContextMenu = BuildContextMenu()`（TT:194-231，条目基本齐；无 plugin 子菜单） | 未验证 |
| 136 | 906 | `Table <Control-z>` | `undo`（10241） | MW:4543 | ok |
| 137 | 907 | `Table <Control-y>` | `redo`（10259） | MW:4538-4542 | ok |
| 138 | 908 | `Table <Control-Z>` | `redo`（10259） | MW:4538 | ok |

##### A-2. 窗口级 `<Escape>` / `<Return>`（23 条，`proc-setParam.tcl`）

> 说明：`grep 'bind .*<Escape>|<Return>'` 命中 24 行 = 21 条生效 + 3 条被注释（632 是通用帮助行、5189 `$aepwindow`、9069 `.entpwindow`）。
> 下面 23 行 = 21 条生效 + 2 条注释项（注释项单列，便于与任务给的"23 条"对齐）。

| # | Tcl 行 | 绑定 | 原版动作 | C# 处理（文件:行） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 139 | 558 | `$gpWindow <Escape>` | `destroy`（genParamWizard，552） | 无该窗口：插件向导（`runPlugin`）属明确不做项 | 不适用 |
| 140 | 1720 | `$chCell(w) <Escape>` | `destroy`（changeCell 1714） | `ChangeCellWindow.axaml.cs:110-120`（含 Cancel 回滚） | ok |
| 141 | 1854 | `$chAlias(traWindow) <Escape>` | `destroy`（changeAlias 1848） | `ChangeAliasWindow.axaml.cs:112-122` | ok |
| 142 | 2142 | `$ctWav(w) <Escape>` | `destroy`（cutWav） | `CutWavWindow.axaml.cs:86-96` | ok |
| 143 | 2274 | `$zcwindow <Escape>` | `destroy`（2267） | `ZeroCrossWindow.axaml.cs:88-98` | ok |
| 144 | 2355 | `$afwindow <Escape>` | `destroy` | `AutoFocusWindow.axaml.cs:68-79` | ok |
| 145 | 2646 | `$synWindow <Escape>` | `destroy` | `SynTestWindow.axaml.cs:108-121` | ok |
| 146 | 2727 | `$bpmWindow <Escape>` | `destroy` | `BpmWindow.axaml.cs:79-90` | ok |
| 147 | 2806 | `.uts <Escape>` | `destroy` | `UttTimingWindow.axaml.cs:93-104` | ok |
| 148 | 3064 | `$genWindow <Escape>` | `destroy` | `GenParamWindow.axaml.cs:196-207` | ok |
| 149 | 4110 | `$searchWindow <Escape>` | `destroy`（searchParam 4099） | `SearchWindow.axaml.cs:77-82`（恢复进入值） | ok |
| 150 | 4132 | `$searchWindow <Return>` | `doSearchParam $v(sdirection)`：**只搜索，窗口不关**（非模态，可连按） | `SearchWindow.axaml.cs:66-74` `AcceptAndClose()` → 关窗后由 MW:2631 侧执行一次搜索 | 偏差 |
| 151 | 4329 | `$changeZoomWindow <Escape>` | `destroy`（不钳制、不写回） | `ChangeZoomWindow.axaml.cs:111-116` `Close(false)` | ok |
| 152 | 4339 | `$changeZoomWindow <Return>` | 钳制 100..10000 → `zoomX` → `destroy` | `ChangeZoomWindow.axaml.cs:100-108` `OnChange`（钳制+`Close(true)`，缩放由调用方 MW:2617 应用） | ok |
| 153 | 4580 | `$playRangeWindow <Escape>` | `destroy`（setPlayRange 4574） | `PlayRangeWindow.axaml.cs:128-136` | ok |
| 154 | 5064 | `$ioswindow <Escape>` | `destroy` | `IoWindow.axaml.cs:145-156` | ok |
| 155 | 5719 | `$epwindow <Escape>` | `destroy`（estimateParam 5712） | `EstimateParamWindow.axaml.cs:198-209` | ok |
| 156 | 6410 | `$prgWindow <Escape>` | `destroy`（中断进度窗；initProgressWindow 6391） | `ProgressWindow.axaml.cs`（全文件 108 行）无 `OnKeyDown`/无 Esc | 缺失 |
| 157 | 6461 | `$ruWindow <Escape>` | `destroy` | `ReadUstWindow.axaml.cs:75-86` | ok |
| 158 | 7432 | `$swindow <Escape>` | `destroy`（settings 7423；**不回滚**已写入的 v()） | `SettingsWindow.axaml.cs:119-131` Esc→`CancelAndClose()`（刻意回滚） | ok |
| 159 | 10416 | `$alphaWindow <Escape>` | `destroy`（透明度不回滚） | `AlphaWindow.axaml.cs:103-114` `CloseWithChangedResult` | ok |
| 160 | 5189 | `$aepwindow <Escape>`（**已注释**） | 原版即停用（lib-an 集成不做） | 无 aepwindow；`ShowLibAnUnavailable`（MW:3818） | 不适用 |
| 161 | 9069 | `.entpwindow <Escape>`（**已注释**） | 原版即停用（表格不能 Esc 关闭） | 表格已内嵌主窗口（`MainWindow.axaml:35`），无独立 toplevel | 不适用 |

##### A-3. `setParam.tcl` 的 9 个 UI proc

| # | Tcl 行 | proc | 原版动作 | C# 处理（文件:行） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 162 | 694 | `changeMouseCursor` | 光标距任一相邻面板边界 <5px（或正在 drag-resize）→ `sb_v_double_arrow`，否则 `arrow` | 无：`Ui\*.cs` 全文无 `Cursor` 赋值；PC:1277-1297 无边界检测 | 缺失 |
| 163 | 798 | `bindCellLeft` | `paramUsize<=0` 直接 return；否则 `v(listC)-1` + `selection anchor active` | 部分：Shift-Tab 由 TT:475-480 实现（但 0 列时回绕到末列）；Alt-Left 缺失（MW:4638 当滚动） | 偏差 |
| 164 | 807 | `bindCellRight` | `v(listC)+1` + `icursor 0` + 锚点 | 部分：Tab 由 TT:481-485 实现（末列回绕到 0 列标题+下一行）；Alt-Right 缺失 | 偏差 |
| 165 | 817 | `bindDown` | `nextList` + 锚点 | 部分：Down/Return/F6 ok（TT:463/487、MW:4674）；Ctrl+J 缺失 | 偏差 |
| 166 | 829 | `bindUp` | `prevList` + 锚点 | 部分：Up/F7 ok；Ctrl+K、Ctrl+U 缺失 | 偏差 |
| 167 | 841 | `bindLeft` | `leftInCell` 单元格内左移 + 锚点 | 部分：Left ok（TT:469）；Ctrl+H 走了画布滚动（MW:4641）；Ctrl+B 缺失 | 偏差 |
| 168 | 850 | `bindRight` | `rightInCell` 单元格内右移 + 锚点 | 部分：Right ok（TT:472）；Ctrl+L 走了画布滚动（MW:4633） | 偏差 |
| 169 | 978 | `windowPlacement` | 把 `.entpwindow` 竖排到主窗下方；越屏则上移/主窗贴顶 | 不适用：表格与画布同窗（`MainWindow.axaml:35/39` + `GridSplitter`），无第二 toplevel 需要排列 | 不适用 |
| 170 | 1017 | `changeWindowBorder` | `<Configure>`：重算 `v(cWidth)`；`showWhole` 时重算 `wavepps`（`$c scale regions`）；按 diff 分配面板高度（优先 f0h→powh→spech→waveh）；`Redraw scale` | 宽度/pps 等价（`PixelsPerSecond` 由 `PlotWidth` 现算，PC:199-213）；高度分配不同：MW:797-815 把余量**一律**加到 `WaveHeight` | 偏差 |

##### A-4. 补充：canvas item 级 bind（任务点名，`binds.txt` 未收录）

| # | Tcl 行 | 绑定 | 原版动作（proc + 定义行） | C# 处理（文件:行） | 结论 |
| --- | --- | --- | --- | --- | --- |
| 171 | 786 | `$c bind Sl <ButtonPress-2>` | `playRange "" S`：`sKind=""` 命中不到 `paramS` → start=0，end=S ⇒ **播 0..S** | PC:1201-1210 命中 S → `PlayFromSTo(S)`（PC:1518-1527）⇒ 播 **S..E** | 偏差 |
| 172 | 787 | `$c bind Ol <ButtonPress-2>` | `playRange S O` ⇒ S..O | PC:1530-1539 target=O、左右取 min/max(S,O) | ok |
| 173 | 788 | `$c bind Pl <ButtonPress-2>` | `playRange S P` | 同上 P | ok |
| 174 | 789 | `$c bind Cl <ButtonPress-2>` | `playRange S C` | 同上 C | ok |
| 175 | 790 | `$c bind El <ButtonPress-2>` | `playRange S E` | 同上 E | ok |
| 176 | 467 | `$c bind Sl <ButtonPress-1>` | `setCellSelection` + `pushUndo row` + `setParam S` | PC:1218-1274（命中→`_dragKind=S`，`EditStarted` 拍撤销） | ok |
| 177 | 475 | `$c bind Ol <ButtonPress-1>` | 同上 O | 同上 | ok |
| 178 | 499 | `$c bind Pl <ButtonPress-1>` | 同上 P | 同上 | ok |
| 179 | 523 | `$c bind Cl <ButtonPress-1>` | 同上 C | 同上 | ok |
| 180 | 532 | `$c bind El <ButtonPress-1>` | 同上 E | 同上 | ok |

---

#### B. 修饰键判定顺序专项（MW:4424-4684）

判定顺序：`ctrl` 分支（4462-4574）→ `shift && L/P`（4576-4591）→ `alt && ↑/↓`（4594）→ 无修饰 `c`（4602）→ `alt F6/F7`（4610）→ 无修饰 switch（4617-4682）。
ctrl 分支里**不判 alt/shift**（除显式 `when`），因此下列冲突成立：

| 组合 | Tcl | C# 实际行为 | 结论 |
| --- | --- | --- | --- |
| Ctrl+S / Ctrl+Shift+S | 411 / 412 | `case Key.S when shift`(4526) 写在 `case Key.S`(4530) 前 ⇒ 正确分流 | ok |
| S / Ctrl+S | 358 / 411 | 末 switch 有 `!ctrl` 守卫（4623），ctrl 分支先 return | ok |
| Ctrl+Z / Ctrl+Shift+Z | 426 / 428 | `case Key.Z when shift` + `case Key.Y` 共享 redo（4538-4542），`case Key.Z`(4543) 兜底 | ok |
| **Ctrl+Alt+D** | 581/887（console） | 落到 `case Key.D`(4506) → **删除当前行**（Tk 该组合不删行） | 偏差 P1 |
| Ctrl+Alt+S / C / V / I / O / M / F / G / N / Z / Y | 无绑定 | 与 Ctrl+X 同路径执行（alt 被忽略） | 偏差 P2 |
| **Ctrl+Alt+@** | 429/886 | 无任何匹配（ctrl 分支无 `@`） | 缺失 |
| Ctrl+Shift+P / Ctrl+Shift+L | 无绑定 | ctrl 分支无 L/P 的 shift 分支 → 落到 `shift && Key.P/L`（4576/4585）**切换 setS/setP** | 偏差 P2 |
| **Ctrl+H / Ctrl+L** | 847（单元格左）/856（单元格右） | 落到末 switch `Key.H`(4641)/`Key.L`(4633) → **画布横向滚动** | 偏差 P2 |
| **Ctrl+J / K / U / B** | 824 / 835 / 836 / 848 | `Key.J`(4621)/`Key.K`(4627) 带 `!ctrl` 守卫 → 什么都不做；U/B 无分支 | 缺失 |
| **Alt+Left / Alt+Right** | 804 / 815（单元格移动） | 无 alt 拦截 → 落到 `Key.Left/Right`（4631/4638）**滚动** | 缺失 |
| Shift+S / Shift+D / Shift+W … | 无绑定（Tk 只认小写） | 末 switch 按物理键匹配、不判 shift ⇒ 大写字母也触发移动/滚动 | 偏差 P2 |
| F10 | 400 | 隧道处理器要求 `KeyModifiers == None`（4408），Ctrl+F10 不触发；F10 自身 Handled 后不会再进 4670 分支 | ok |
| Ctrl+Space / Space / Shift+Space | 382/389/877 | ctrl 分支先命中（4547）→ `PlayRange`；无 ctrl 时 `Key.Space`(4649) → `TogglePlay` | ok |

---

#### D. 偏差 / 缺失 / 未验证 详情

##### D-1. P1（行为明显不符或会破坏数据）

#### C-DEV-01　F1–F5 只"点一下"，没有"按住跟随"　[P1]
- **原版语义**：`bind . <F1>` → `KeyPressF`（`proc-setParam.tcl:10433-10448`）：`set pressedKey f1`，立刻 `setParam S (x-yaxisw-6)`；
  之后 `bind $c <Motion>`（`setParam.tcl:541-553`）在 `pressedKey != ""` 时持续 `setParam S $x`；松开由 `KeyReleaseF`（10454-10460）收尾 `pushUndo agn`。
- **C# 现状**：MW:4443-4459 一次性 `SetParamAtPointer(kind)`（MW:1165-1191，每次 `PushUndo` + 写值）；MW:4687-4696 的 `OnKeyUp` 只处理 alt-link；`_canvasPointerSeconds` 只在鼠标移动时更新（MW:1146-1158）。
- **差异**：单次触发 vs 按住期间连续跟随；撤销粒度从"一次拖动=1 步"变成"一次按键=1 步"（仍可用）。
- **影响**：旧版最常用的"按住 F1 左右滑动定 S"手法失效；用户必须反复点按，且无法微调。
- **修复建议**：在 MW 增加 `_pressedKey` 状态（KeyDown 置位、KeyUp/失焦清除），KeyDown 时 `PushUndo` 一次，`Canvas.PointerMoved` 时按 `_pressedKey` 调 `Canvas.SetParamAt`（把 MW:1165 的实现搬进 ParamCanvas 并跳过 `EditStarted`）；`OnKeyUp` 里清状态。`OnTunnelKeyDown` 需放行 F1–F5（菜单栏不吃这些键，可留在 OnKeyDown）。
- **验证方式**：实机——按住 F1 并水平拖动，S 线应连续跟随；松手后 Ctrl+Z 一次应回到按 F1 之前。

#### C-DEV-02　`<KeyRelease-F1..F5>` 完全缺失　[P1]
- 同 C-DEV-01 的收尾半边：`KeyReleaseF`（10454）负责 `pushUndo agn` 与清状态。C# 无任何 KeyUp 参数键处理（MW:4687-4696）。
- 影响/修复：与 C-DEV-01 一并修。

#### C-DEV-03　Alt+F1 / Alt+F3 只"武装"不执行　[P1]
- **原版语义**：`KeyPressAltF`（10465-10484）：`changeRangeForAltF`（8623）取同 wav 行区间 → `pushUndo rct` → **立刻** `setParam S $x 1`（或 `P $x 0 1`），此后按住期间 `<Motion>` 继续联动。
- **C# 现状**：MW:4435-4440 只 `StartAltLink`（MW:1134-1138）记录基准；真正的平移在 MW:1045-1079 `ApplyAltLinkDelta`，触发条件是"当前行的 S/P 发生变化"（MW:1047）。
- **差异**：按 Alt+F1 本身不移动 S，也不移动其它行；必须先按住 Alt 再拖参数线才生效。
- **影响**：旧版"Alt+F1 一按全 wav 右空白/左空白对齐到鼠标"完全不可用（每次都得先猜要拖一下）。
- **修复建议**：`StartAltLink` 之后立即调用 `Canvas.SetParamAt(pointerSeconds, kind)`（并让它走 `LinkAllParams`），或直接在 MW 复用 `SetParamAtPointer` 再 `ApplyAltLinkDelta`。
- **验证**：`multi` 声库（同行多 wav）上按 Alt+F1，鼠标位置应为 S，且同 FileId 的其它行随之平移。

#### C-DEV-04　`Ctrl+Alt+@`（选区 MFCC 补正）不存在　[P1]
- **原版**：`bind . <Control-Alt-@>`（`setParam.tcl:429`）与 `bind Table <Control-Alt-@>`（886）→ `autoAdjustRen2sel`（3711-3743）：按选区行分组 → `pushUndo rct "r1,1,r2,5" "Correction based on MFCC"` → 逐 wav 调 `autoAdjustRen2`（3748，`exec ./tools/modifyPre.exe`）→ `RedrawParam`。
- **C#**：`grep 'AutoAdjust'` 只命中 GenParam 批量路径（MW:2951-2964、`GenParamAutoAdjust2.cs`），无菜单项、无快捷键、无"对当前选区执行"的入口。
- **影响**：功能整块缺失（`tools/modifyPre.exe` 已随包分发）。
- **修复**：加 `Ctrl+Alt+@`（`Key.Oem...`/`Key.D0`+Ctrl+Alt+Shift 组合需实机确认键值）与菜单项，复用 `GenParamAutoAdjust2`，按 `ParamTable.GetSelectedCells()` 的行分组、按 FileId 分组，`PushUndo` 一次。

#### C-DEV-05　`Ctrl+Alt+D` 变成"删除行"（且 console 缺失）　[P1]
- **原版**：`setParam.tcl:581-589` / `886-895` 切换 Tcl console 显隐。
- **C#**：MW:4506-4508 `case Key.D:` 未判 alt → 直接 `DeleteCurrentRow()`；全仓无 console。
- **影响**：误按 Ctrl+Alt+D 会删掉当前参数行（有 undo，但仍是数据破坏路径）。
- **修复**：ctrl 分支加 `when !alt`（或把 Key.D 的删除改成 `when !alt`），至少让 Ctrl+Alt+D 无操作。

#### C-DEV-06　`Alt+左键`（补正模式全 wav 联动）缺失　[P1]
- 原版 `setParam.tcl:508-521`；C# `PC:1190-1275` 完全不看 `KeyModifiers`。
- 影响：补正模式下无法"一次点击把同 wav 所有行的 P 对齐"。
- 修复：在 `ParamCanvas.OnPointerPressed` 读 `e.KeyModifiers.HasFlag(Alt)` + `TimingAdjustMode`，走与 Alt+F3 相同的联动路径。

#### C-DEV-07　中键在 S 线上范围错（应播 0..S，实际播 S..E）　[P1]
- 原版 `setParam.tcl:786`：`playRange "" S` ⇒ start 落回 0（`proc-setParam.tcl:4546-4556`：`paramS($ls,"")` 不存在）。
- C#：`PC:1201-1211` → `PlayFromSTo(S)` → `PC:1523-1527` 返回 S..E。
- 修复：`PlayFromSTo` 里 `kind == S` 时改为 `0..S`（或把 E 的情况拆成独立调用）。

#### C-DEV-08　`Ctrl+X`（剪切）缺失　[P1]
- 原版 `setParam.tcl:860`：`copyCell` + `doChangeCell 0 "" 1 ""`（复制后清空选区）。
- C#：MW:4462-4573 无 `Key.X`；表格右键菜单（TT:206-231）也无 Cut。
- 修复：ctrl 分支加 `case Key.X`：`CopyCellText(",")` 后对 `GetSelectedCells()` 逐个 `ApplyCellText(row,col,"")` + `PushUndo`。

#### C-DEV-09　`Alt+Left/Right`（表格列移动）缺失　[P1]
- 原版 804/815 → `bindCellLeft/Right`（798/807）；C# 落到画布滚动（MW:4638/4631）。
- 修复：ctrl 分支之前加 `if (alt && !ctrl && (Key.Left|Key.Right))` → `ParamTable.SelectedColumn += ±1`（并 `PushUndo`？原版没有撤销，只移动选择）。

#### C-DEV-10　面板高度不能用鼠标拖动（含光标提示）　[P1]
- 原版 `setParam.tcl:694`（`changeMouseCursor`）+ `709-738`（`B1-Motion` 起 resizingAxis）+ `740-776`（松手改高度、改窗口高度）。
- C#：只有 Ctrl+Shift+滚轮（PC:1323/1355），无 `_resizingAxis`、无 `Cursor` 赋值。
- 影响：旧版"拖面板边界"这一主交互缺失，只能用滚轮（且旧版用户不知道）。
- 修复：`ParamCanvas` 加 hit test（距边界 <5px）→ 设 `Cursor = SizeNorthSouth`；`OnPointerPressed` 起 `_resizePanel`；`OnPointerMoved` 改高度；`OnPointerReleased` 触发 `HeightRequested`。

##### D-2. P2 偏差（逐条，简式）

- **C-DEV-11　`s`/`2`/`8`/`4`/`6`/`5` 数字键**：原版 `bind . <KeyPress-2/4/5/6/8>` = 上下左右/播放；C# MW:4619-4652 只认 `NumPad2/4/5/6/8`，主键盘数字无效。修复：补 `Key.D2/D4/D5/D6/D8`。
- **C-DEV-12　`.saveDir.*` FocusIn**：原版强制 `focus .`（318/319）防 Tab 聚焦后功能键失效；C# `MainWindow.axaml:48/50` 是可聚焦 Button，Tab 到它后 Space 会按下按钮而不是 `togglePlay`。修复：设 `Focusable="False"`（或 `IsTabStop="False"`）。
- **C-DEV-13　`$cYaxis` 左/右键**：原版点 y 轴切 `Sec./Bar`（554）、右键开 BPM 窗（564）；C# 无轴命中测试（PC 只有绘图用 `YAxisWidth`）。修复：`OnPointerPressed` 里 `x < YAxisWidth && y > TotalHeight-TimeHeight` 时切 `TimeAxisBars`/打开 `OpenBpm`（需新增 `BpmRequested` 事件）。
- **C-DEV-14　滚轮无修饰键**：原版按 y 分区（`setParam.tcl:603-619`）：波形区=换行，其它（时间轴/轴区）=横向滚动；C# PC:1343-1348 一律换行。
- **C-DEV-15　波形右键菜单项缺失**：原版 `PopUpMenu`（8776-8828）含缩放子菜单（含 x5000/x10000/最大/ChangeZoom）、S/P 行为、AlwaysOnTop、透明度、推定/零交叉/设置、插件；C# PC:1557-1626 只有 4 项显隐 + 整幅/x10/x50/x100 + Play S-E。
- **C-DEV-16　`Table <Tab>` 回绕到 0 列**：TT:481-485 末列 → `SelectedColumn = 0`（标题列）+ `SelectedRow++`；原版 `bindCellRight`（807）只 `v(listC)+1`（夹在 1..paramUsize）。修复：末列时停留在末列（或按原版 `setCellSelection` 的夹取语义）。
- **C-DEV-17　`Ctrl+H` / `Ctrl+L`**：原版 847/856 = 单元格左/右移；C# MW:4641/4633 当普通 h/l → 画布横向滚动。
- **C-DEV-18　`Table <MouseWheel>` 步长与 Shift**：原版 `listboxScroll`（8892）= `%D/120` 行（1 行/格）且 Shift 照滚；C# TT:289-298 = 3 行/格、Shift 直接 return。
- **C-DEV-19　`jumpList` 时机**：原版松手才 `jumpList`（9277，换 wav）；C# TT:300-339 按下即 `SelectionChanged`、TT:341-362 拖动每格都发 → MW:817-834 反复 `LoadEntry`/`LoadWav`（大量无谓 IO，拖选会卡）。
- **C-DEV-20　`changeWindowBorder` 高度分配**：原版 `proc-setParam.tcl:1037-1073` 变高时优先加给 f0h→powh→spech→waveh；C# MW:797-815 一律加给波形。（宽度/pps 等价：PC:199-213 现算。）
- **C-DEV-21　Search 窗 `<Return>` 语义**：原版 4132 只搜索、窗口不关（可连按）；C# `SearchWindow.axaml.cs:66-74` 关窗后只搜一次。
- **C-DEV-22　Shift+大写字母**：Tk 只绑小写（`<KeyPress-s>` 等）；C# 末 switch 不判 shift，Shift+S/Shift+D/Shift+W 也会换行/滚动。
- **C-DEV-23　`Ctrl+Shift+L/P`**：Tk 无绑定；C# 落到 MW:4576/4585 切换 setS/setP。
- **C-DEV-24　Ctrl+Alt+其它字母**：Tk 只绑 `@`/`D`/`P`/`F1..F5`；C# 因 ctrl 分支不判 alt，Ctrl+Alt+S/C/V/I/O/M/F/G/N/Z/Y 全部按 Ctrl+ 单独执行（`Ctrl+Alt+Z`=undo 等）。

##### D-3. 缺失清单（其余）

- **C-MIS-25　`Table <Control-j>` / `<Control-k>` / `<Control-u>` / `<Control-b>`**（824/835/836/848）：`bindDown/Up/Left` 的 vi 风格键。C# 无（`Key.J/K` 带 `!ctrl` 守卫）。修复：ctrl 分支加 J/K/U/B → `MoveRow(±1)` / `SelectedColumn--`。
- **C-MIS-26　`ProgressWindow` 无 `<Escape>`**（6410）：`ProgressWindow.axaml.cs` 108 行全无按键处理。修复：加 `OnKeyDown`（Esc→`Hide()`）。
- **C-MIS-27　`changeMouseCursor`（694）**：见 C-DEV-10。
- **C-MIS-28　`bind $c <B1-Motion>` / `bind . <ButtonRelease-1>`（709/740）**：见 C-DEV-10。
- **C-MIS-29　`bind Table <Alt-Left>` / `<Alt-Right>`（804/815）**：见 C-DEV-09（表内按缺失记，因为可选键位整条没有）。

##### D-4. 未验证

- **C-UNV-30　`Table <Button-3>`（900）右键菜单能否弹出**：TT:116 给 `TkTable` 设了 `ContextMenu`，但 `TkTableSurface.OnPointerPressed`（TT:832-846）在右键时也走 `OnSurfacePressed` 并 `e.Handled = true`，
  Avalonia 是否仍会派发 `ContextRequested`（以及 `ContextMenu` 是否对子控件 `_surface` 生效）需要实机确认。
- **验证步骤**：表格内右键 → 应弹出 TT:194-231 那份菜单；若无反应，改为在 TT:832 里对右键显式 `ContextMenu.Open(this)` 并跳过 `e.Handled`。

---

#### E. 自证区（5 条最关键结论）

1. **`Ctrl+Alt+@` 确实缺失**
   - Tcl 原文：`setParam.tcl:429` `bind . <Control-Alt-@>    autoAdjustRen2sel  ;# 手動でMFCC補正ツールを実行`；`proc-setParam.tcl:3711` `proc autoAdjustRen2sel {} {`
   - C# 原文：`MainWindow.axaml.cs:4462` `if (ctrl) { switch (e.Key) { case Key.F1: …` —— 该 switch 内无 `@`/`Oem` 键；`grep AutoAdjust` 仅 MW:2951 `GenParamAutoAdjust2.Apply`（VCV 批处理）
   - 证明：两处入口（窗口/表格）都只指向同一个 proc，而 C# 键处理表与菜单均无该命令。

2. **F1–F5 缺"按住跟随"，且 KeyReleaseF 缺失**
   - Tcl：`proc-setParam.tcl:10446` `set pressedKey $keyName` + `10447` `setParam $paramName …`；`setParam.tcl:541-553` `<Motion>` 继续 `setParam`；`10454` `proc KeyReleaseF`
   - C#：`MainWindow.axaml.cs:4454-4458` `if (kind is { } target) { SetParamAtPointer(target); e.Handled = true; return; }`，`4687` `OnKeyUp` 里只有 alt-link
   - 证明：C# 没有保存"哪个参数键被按住"的字段（`grep pressedKey` 无结果），也没有 KeyUp 分支，故不可能持续跟随。

3. **中键在 S 线上范围错误**
   - Tcl：`setParam.tcl:786` `$c bind Sl <ButtonPress-2> { playRange "" S}`；`proc-setParam.tcl:4554` `if {[array get paramS "$ls,$sKind"] != ""}`（`$sKind` 为空 → start 保持 0）
   - C#：`ParamCanvas.cs:1523-1527` `if (kind == ParamKind.S) { left = values.S; right = values.E; }`
   - 证明：原版只在 `sKind` 命中时才把 start 设为该参数，空串永不命中 → 0；C# 对 S 特判成 S..E。

4. **`Ctrl+Alt+D` 会删行**
   - Tcl：`setParam.tcl:581` `bind . <Control-Alt-d> { if {$conState} {console hide…`
   - C#：`MainWindow.axaml.cs:4506-4508` `case Key.D: DeleteCurrentRow(); e.Handled = true; return;`（无 `when !alt`）
   - 证明：C# 的 ctrl 分支先于任何 alt 判断执行，`case Key.D` 无修饰键条件。

5. **窗口级 Escape：21 条生效里 20 条已实现，`ProgressWindow` 漏了**
   - Tcl：`proc-setParam.tcl:6410` `bind $prgWindow <Escape> "destroy $prgWindow"`
   - C#：`Views\ProgressWindow.axaml.cs`（全 108 行）无 `OnKeyDown`；对照 `Views\BpmWindow.axaml.cs:79-90` 有完整 Escape 处理
   - 证明：`grep 'protected override void OnKeyDown'` 命中 18 个 View 文件 + MainWindow，唯独不含 `ProgressWindow.axaml.cs`。

---

## 3. 修复与验证记录（v1.1.9）

> 版本：`1.1.9`（tag `v1.1.9`）。基线 `v1.1.8` = `165d24d`。
> 原则：每条修复都对应上面 D 节的原版证据；不做“按命名猜测”的改动。

### 3.1 修复清单

| # | 级别 | 问题（原版证据） | 修复（文件:方法） |
| --- | --- | --- | --- |
| 1 | **P0** | 保存时清空 `*-comment.txt`（`readParamFile:7105`、`saveCommentFile:7316-7350`） | `VoicebankLayout.LoadAll` 改为 `loadComments:true`；新增 `VoicebankLayoutTests.LoadAll_LoadsCommentFile_AndSaveKeepsItUnchanged` |
| 2 | **P0** | `Ctrl+Alt+D` 误删当前行（旧版只是 console 显隐 `setParam.tcl:581-589`） | `MainWindow.OnKeyDown`：`ctrl && alt` 先门禁，只放行 `Ctrl+Alt+P` 与 `Ctrl+Alt+@` |
| 3 | P1 | Alt+F1/F3 联动无条件生效（`_changeOtherS` 只在 `setS==0`/`setP==0` 分支 `:8438-8440/8496`） | 新增 `AltLinkEnabled`；`ApplyAltLinkDelta` 门禁 |
| 4 | P1 | 负记法行被联动整行跳过（原版只对 E 补偿判 `E>=0` `:8651-8675`） | `ShiftOtherRowsOfSameFile` 删掉 `E<0` 的 `continue`，只跳过 E 补偿 |
| 5 | P1 | 按住 F1–F5 不能拖、长按多个撤销步（`:10433-10464` + `<Motion>`） | `_pressedParamKind` + `OnCanvasPointerMoved` 持续 setParam；首次按下只压一次栈；KeyUp 清状态 |
| 6 | P1 | `addUnderScore` 后 Ctrl+Z 让表内文件名与磁盘不一致（旧版 `clearUndo` `:1483`） | 改名成功后清空撤销/重做栈 |
| 7 | P1 | 可删除某 wav 的唯一 oto 行（`deleteEntp:9401-9421`） | `DeleteCurrentRow` 检查同 `FileId` 是否还有其它行；无则提示并拒绝 |
| 8 | P1 | 粘贴越出选区 / 1×1 只写 1 格 / 尾随换行多写一行（`pasteCell:9516-9613`） | `TkTable.PasteSelection` 按选区平铺、`apply:false` 预检、`MainWindow` 先确认再压栈 |
| 9 | P1 | 复制缺少尾随 `\n` 与 Voice 列（`copyCell:9479-9515`） | `TkTable.GetSelectionText` 每行含 `\n`；整行复制含列 0 |
| 10 | P1 | 批量改值连带重算 O/P/C/E（`doChangeCell:1830-1837` 只 `paramU2paramS`） | `ApplyCellText(..., keepOtherParamsAbsolute:false)`；批量路径不保绝对位置 |
| 11 | P1 | 空 C/E 参与夹取、空字段被写成 0（`:8570-8598`、`paramS2paramU:8369-8374`） | `ReadValues`/`ReadEntryValues` 空 C=`+∞`、空 E=文件末尾；写回只写存在或本次拖动的字段 |
| 12 | P1 | `changeAlias` 对 `%a` 提前 return、aliasMax 超限删唯一行（`doTransAlias:1983/2114-2122`） | 只对空规则 return；超限时按 `deleteEntp` 规则仅删有重复的行，否则清 `%r`；新增单测 |
| 13 | P1 | F0 分析范围/算法未传给提取器（`:7952-7954`、`:6262-6265`） | `PitchRenderer.EstimateF0Series(..., minHz, maxHz)`；`ParamCanvas.F0AnalysisMinHz/MaxHz`；`MainWindow.ApplySettings` 传入 `F0.MinHz/MaxHz`；Estimate/GenParam 同步 |
| 14 | P1 | 发行包缺 HPF/LPF/ovlPattern 资源（`estimateParam` 读 tools） | 三个 txt 加入 `src\SetParam.App\tools` + csproj Content/Publish；`EstimateResources.Load` 探测 `tools` 子目录 |
| 15 | P1 | F0 显示范围默认值丢失（`globalVar.tcl:148-149` 60/400） | `F0Settings.ShowMinHz=60/ShowMaxHz=400` |
| 16 | P1 | `genParam(vLow)`、`CurrentSettingProvider` 未接线（`:3430`、`:3322-3335`） | `OpenGenParam` 传 `AutoAdjustRenVLowDb`；`CurrentSettingProvider` 返回当前行 O/P/C/E |
| 17 | P1 | 生成 VCV 只遍历 oto 现有行（`v(recList)` `:3601-3603`） | 把目录中未出现在 oto 的 `*.wav` 补成占位行再生成 |
| 18 | P1 | `preEstimateParam` 缺失（`:5490-5683`） | `ParamEstimator.PreEstimate/PreEstimateDetailed`（窗长 + 四个阈值）；`OpenEstimateParam` 逐 wav 调用 |
| 19 | P1 | `estimate(S/E/C/P/O)=0` 时仍以新值为基准（`:6189/6252/6272/6301`） | `ParamEstimateOptions.UseExisting*` + `Estimate(..., existing)` |
| 20 | P1 | 全表推定无覆盖确认（`:6026-6030`，默认 Cancel） | 在 `PushUndo` 前询问；取消零撤销帧 |
| 21 | P1 | 读 oto 不跳过缺 wav 行、不补空行（`:6980/7059-7101`） | `VoicebankLayout.LoadAll(skipMissingWav:true)`；`OtoFile.AddMissingWavEntries`；`LoadVoicebank` 补行并提示 |
| 22 | P1 | 合并 oto 追加表尾、不丢缺 wav 行、覆写注释（`:6755-6766/6705-6709`） | `MergeOto` 按 fid 行块插入、缺 wav 丢弃、只覆盖 S/C/E/P/O |
| 23 | P1 | 拖放声库/oto.ini 无反应（`procDnd:863-894`） | 主窗 `DragDrop` + `HandleDroppedPath/LoadOtoInDirectory` |
| 24 | P1 | 自动备份缺失（`:7183-7230`） | `StartAutoBackupAsync/StopAutoBackup/DoAutoBackup`；残留备份提示（Exit / Delete and Continue） |
| 25 | P1 | `Ctrl+Alt+@`（`autoAdjustRen2sel:3711-3743`）缺失 | `AutoAdjustRen2Selection`：按 FileName 分组跑 `GenParamAutoAdjust2` |
| 26 | P1 | 表格 `Ctrl+H/L/J/K/U/B`、`Alt+Left/Right`、`Ctrl+X` 缺失 | `OnKeyDown` 新增单元格移动/复制清除；`Ctrl+D` 仍是删除行 |
| 27 | P1 | 中键播 S..E（旧版 `playRange "" S` = 0..S） | `ParamCanvas.PlayFromSTo` 命中 S 时播 0..S |
| 28 | P1 | 面板不能鼠标拖高度、y 轴不能切 Sec./Bar、右键菜单缺 13 项（`PopUpMenu:8776-8828`） | `ParamCanvas`：分界线拖拽 + 光标、y 轴左键切换/右键 BPM、右键菜单补全并暴露事件 |
| 29 | P1 | `ProgressWindow` 无 Escape（`:6410`） | 加 `OnKeyDown` → `Close()` |
| 30 | P1 | 搜索方向反了（`v(sdirection)=0`→Prev `:4140-4145`） | `forward: _searchDirection != 0` |
| 31 | P1 | 零点校正 `sel` 只处理当前行（`getCurSelection:2396-2401`） | 用 `ParamTable.GetSelectedCells()` 去重逐行 |
| 32 | P1 | F8 click 未裁一拍（`:2896-2906`） | `UttTimingMixer.LoadClickSamples/Build(..., beatSeconds)`；`PlayUttTiming` 传 `60/tempo` |
| 33 | P1 | BPM 每次重置、时间轴单位不读回（`setBPMWindow:2720-2800`） | `OpenBpm` 用 `View` 当前值构造并回写/落盘 |
| 34 | P1 | 面板显隐/高度、setS/setP、alpha、alwaysOnTop、BPM 不持久化（`saveSettings:4990-5040`、`Exit:8722`） | 新增 `ViewStateSettings`；`ApplySettings`/`CaptureViewState`；退出保存 |
| 35 | P1 | 播放自然结束状态不复位（`snd play -command:4474-4477`） | `AudioPlayback` 按时长定时复位 + `PlaybackEnded` 事件 |
| 36 | P2 | 面板高度记忆/最小 50px、滚轮 1 行/格 | `ParamCanvas` 的 `*hbackup/*hmin` 语义、`TkTable.OnWheel` |
| 37 | P2 | Morae 字符表与旧版不一致（`:3830-3938`） | `Morae` 显式 `kanaList/notMora`；小字打头丢弃；单测覆盖 `ゃん/ゔぁ/あ゛/ヵ/°` |
| 38 | P2 | 标题仍显示旧版号 `4.0-b170506` | 标题改用本构建版本（`1.1.9`）；Help→Version 仍保留后端版本对照 |

### 3.2 构建与测试

- `dotnet build setParam.slnx -c Release`：**0 warning / 0 error**
- `dotnet test src\SetParam.Core.Tests\... -c Release`：**313 passed / 0 failed**（基线 271，新增 42 个用例）
- 新增/扩充测试：`VoicebankLayoutTests`（注释往返、缺 wav/补行）、`EstimateResourcesTests`（随包资源）、`F0SeriesTests`（提取范围）、`F0SettingsTests`（默认 60/400）、`MoraeTests`（Tcl 字符表）、`ViewStateSettingsTests`（默认值/往返/兼容）、`ParamEstimatorTests`（PreEstimate、UseExisting*）、`UttTimingMixerTests`（click 裁一拍）、`AliasToolsTests`（`%a` 规则）

### 3.3 实机验证（截图见 `docs/screenshots/fix-v119-*.png`）

| 项 | 证据 | 结论 |
| --- | --- | --- |
| 版本可见 | `fix-v119-version.png`：`setParam version 4.0-b170506` / `C# / Avalonia build 1.1.9` / `built: 2026-12-07 01:30` | 通过 |
| P0 注释 | `fix-v119-comment-loaded.png`：两行注释显示在「注释」列；按 Ctrl+S 保存后 `oto-comment.txt` 字节不变（2 行原文） | 通过 |
| P0 Ctrl+Alt+D | `fix-v119-ctrl-alt-d-multi-before/after.png`（5 行声库，哈希完全相同）；随后按 Ctrl+D 正常删除一行，证明按键确实送达 | 通过 |
| 删除保护 | `fix-v119-delete-guard.png`：单行 wav 按 Ctrl+D 提示 `The only row of this wav file cannot be deleted.` | 通过 |
| 设置持久化 | `fix-v119-spectrum-on.png`（勾选显示频谱）→ 退出 → 重启后 `fix-v119-settings-persist.png` 仍显示频谱、恢复上次声库 | 通过 |
| Alt 联动（绝对模式，setS=1） | `fix-v119-altlink-absolute.png`：Alt+F1 后仅当前行 S 400→275（O/P/C 数值随绝对位置重算），其余 4 行不变 | 通过 |
| Alt 联动（相对模式，setS=0） | `fix-v119-altlink-relative.png`：Alt+F1 后 5 行 S 全部平移 −125ms（275/75/175/0/25），O/P/C 数值不变 | 通过 |
| Shift+L / Shift+P 键盘 | 自动化环境的中文输入法拦截 Shift+字母，未能通过发送按键验证；改用 `settings.json` 的 `view.setS=false` 验证了门禁行为 | **未能自动验证**（代码路径与菜单项均存在，建议实机键盘复核） |
| 听感相关（F8/F10/区间播放） | — | **未能自动验证** |

### 3.4 未修复 / 降级项（附原因）

| 项 | 原因 / 处理 |
| --- | --- |
| 面板显隐时“主窗口高度跟着变”（旧版 `wm geometry`） | 现在只做面板高度记忆、最小 50px 与持久化；窗口整体高度不联动，记为 P2 |
| `power(uttLow/uttHigh/uttKeep/vLow)` 在 `PowerSettings` 里的字段无人读取 | 旧版这些值由 Estimate 对话框读写（对应 `ParamEstimateOptions`），C# 对话框路径工作正常；`PowerSettings` 里的是重复字段，无功能影响，记为 P2 |
| `v(sampleRate)` 改设置无效 | 无真实音频后端（winmm `PlaySound` 按文件采样率播放），分析使用 `wav.SampleRate`；按 HANDOFF §5 记为不适用，但保留持久化 |
| `doGenParam` 的 F0 窗长仍固定 0.02s（旧版 `f0(windowLength)=0.01`） | 已把 F0 范围接上；窗长属 P2 数值差异，未改 |
| `preEstimateParam` 未传 HPF/LPF 滤波后的 wav | 主流程尚未把滤波 wav 交给 PreEstimate；统计量对未滤波 wav 计算，记为剩余 P2 |
| `f0(checkVol)`、`f0(guideVol)` 无独立设置 | 试听音量仍硬编码，P2 |
| 旧 `.tcl` 初始化文件、Tcl 插件宿主、真实 Audio I/O | HANDOFF §5 明确不做 |
| `*.setParam-Scache` 缓存文件 | C# 用内存缓存，无用户可见语义，不适用 |

### 3.5 与 `ALIGN-HANDOFF.md` §4 的关系

- §4.1–§4.4、§4.6–§4.10 的语义**未被推翻**；本次只补实现。
- §4.5 的“换行后选列 + 滚动”与 Tcl `jumpRec`（只滚动、列由调用方传入）有出入：按用户此前实测确认，**保留 C# 的“选列”行为**，本报告只记录原版差异，不修改。

### 3.6 发布资产核对（已实测）

- 仓库：`https://github.com/xiaobaijunya/setParam-csharp`
- 工作流：`.github/workflows/build-release.yml` → **success**（run [47680594579](https://github.com/xiaobaijunya/setParam-csharp/actions/runs/47680594579)，Build / Test / Publish / Package / Create Release 全绿）
- Release：`v1.1.9`，tag 指向 `c34d201`
- 资产：`setParam-csharp-win-x64.zip`，**44,623,416** 字节
- 下载后 **SHA-256 = `07996cfaeefacee5231bb0c0c6b5f6c66e4cb51be84e22c9f9b411bb09c87dcb`**，与 GitHub Release API 的 `digest` **完全一致**
- 解包核对：
  - `setParam.exe` → `FileVersion = 1.1.9.0`、`ProductVersion = 1.1.9`
  - `tools\` 含 5 个 exe（modifyPre / mfcc / frame / wavdump / window）+ 3 个 Estimate 资源（`hpf-2500-31.txt`、`lpf-4000-31.txt`、`estimate-ovlPattern.txt`）
  - 根目录另有 `estimate-ovlPattern.txt`（csproj Content 的副产物）

## 4. 后续修复（v1.1.10）：表格交互回归

v1.1.9 发布后用户实测反馈 4 个表格问题，均已在 v1.1.10 修复（详见 `TEST-REPORT.md` §14）：

1. **点顶部表头选整列**：旧版 Tktable `-titlerows 1 -titlecols 1 -selectmode extended`（`proc-setParam.tcl:9071-9074`）点标题行选整列、标题列选整行、左上角全选；C# 原先只有整行。已补整列/全表选择模式，且表头点选不触发 AutoFocus 改列。
2. **拖动调整列宽**：旧版 `-bordercursor fleur`（`:9072`）+ Tktable 原生标题边界拖拽；C# 原为固定常量。已改为每列宽度数组 + 表头边界拖拽（40–400px）。
3. **右键不再丢失选区**：旧版右键只 `tk_popup`（`setParam.tcl:900`），不改 Tktable 选区；C# 原先把右键当左键选格。已改为右键不改变选区。
4. **批量改值窗口非模态**：旧版 `changeCell` 是无 grab 的 `toplevel`（`:1714-1786`），Run 时读取当前选区（`:1809`）；C# 原为 `ShowDialog` 模态。已改为 `Show()` + `Applied` 事件，按点 Run 那一刻的选区应用。

### 4.1 v1.1.11：表格列宽与面板高度

- **表头**：中文“音”改为“音频”（英文 `Voice` / 日文 `音` 不变）。
- **列宽**：默认参数列 58 DIP（约 `-12345`），标题列 120 DIP；标题边界可拖拽（40–400px）；数据区新增横向滚动（标题列冻结），解决“列拖宽后显示不全”。
- **面板高度**：拖动改为“起始高度 + 指针位移”，并由下方相邻面板让出同等高度，消除旧实现的**自加速**；松手/滚轮后重建波形与频谱位图，不再只是拉伸。
- **坏状态清理**：启动时若固定面板总高挤掉波形最小高度，按比例缩回，避免 F0/时间轴被裁。
- **能量面板**：只开能量时也会计算功率序列；极小 dB 范围不再放大成满幅锯齿。

### 4.2 v1.1.12：设置应用与表格填充

- **详细设置点“应用”后频谱/音高消失**：`ViewStateSettings` 只在退出时回写，`ApplySettings` 却无条件用 `_settings.View` 覆盖画布。现在打开设置前与 Apply/OK 时先 `CaptureViewState()`，详细设置不再误关面板。
- **表格右侧空白**：最后一列（注释）在列总宽不足表格宽度时自动铺满；超出时仍横向滚动。
