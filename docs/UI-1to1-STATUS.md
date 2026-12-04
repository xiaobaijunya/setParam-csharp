# UI 1:1 转译状态（T13）

> 事实来源：旧版 Tcl/Tk 源码 + 旧版实机截图 + `docs/ui-spec/*.md`。
> 原则：控件、文案、顺序、颜色照旧版；不新增“现代设计”。保留两项已有优化：
> 1) 多音阶 oto.ini 一起加载、菜单切换；2) 参数表与波形合并为一个窗口（左表 / 右波形）。

## 已完成

### 主窗口（`MainWindow.axaml` / `.cs`）

- 菜单栏：**File / Undo / Show / Options / Tools / Help**，项目顺序和英文文案照 `setMenu()` 与
  `setParam-text.tcl` / `proc-text.tcl`。
- 收音信息条：Arial 32（旧版 24pt）的 `recLab + typeLab + (alias)`，白底标签 + 灰底别名。
- 右侧画布：合并了旧版 `.fig.c` 与 `.fig.cYaxis`，包含
  - 40px 纵轴、波形、频谱、功率、F0、20px 时间轴；
  - 旧版参数线/色块：S `#A0FFA0`、E `#FFFFA0`、C `#8080FF`、S 线 `#600060`、O 线 `#00CF00`、
    P 红线、E 线 `#000060`；标签 `L / Ovl / Pre / Con / R`（14pt→18.7px）；
  - `setS/setP=0` 时的 S/P 三角标记；
  - 时间轴刻度、`Sec.` 标签、旧版 x 滚动条。
- 保存目录行：`Recording Folder: ` + 路径按钮 + 选择按钮。
- 消息栏：`n / total`，菜单操作也会写这里。
- 多音阶：`File → Voicebank Scale` 单选列表，来自 `VoicebankLayout.LoadAll`。

### 参数表（`Ui/TkTable.cs`，自绘 Tktable）

- 尺寸来自旧版截图实测：标题列 **133px**、其它列 **94px**、表头 **30px**、行高 **25px**。
- 标题列 / 表头 `#6D6D6D` 白字；数据格 `#F0F0F0` 黑字；选中格 `#A0A0A0` + 白边。
- 8 列顺序：Voice / Left Blank / Overlap / Pre-utterance / Consonant / Right Blank / Alias / Comment。
- 单元格选中、双击/直接键入编辑、Enter/Tab/方向键、纵向滚动、编辑校验（`cut3`、空值、`-`）。
- 旧版右键菜单：Copy / Paste / Copy & Paste / Duplicate / Delete / Find / Find Again /
  Find Previous / Change The Values / Change Aliases / Estimation / Zero-cross / Preferences。
- 表格快捷键 Ctrl+C/V/I/D/F/M；S 改动按 `v(setS)` 联动。
- 矩形选区：鼠标拖拽/Shift 扩展；复制按矩形导出 CSV/空格分隔，粘贴从左上角填充；
  Change Cell / Change Aliases 会作用到整个选区。
- 截图：`docs/screenshots/T13-table-range-selection.png`。

### 对话框（`src/SetParam.App/Views/`）

全部按 `docs/ui-spec` 逐控件重建，使用 `TkGroupBox` 还原 `labelframe`：

| 旧版 proc | 新窗口 |
| --- | --- |
| `settings` | `SettingsWindow`（替换旧 TabControl，两列 labelframe） |
| `changeCell` | `ChangeCellWindow` |
| `changeAlias` | `ChangeAliasWindow` |
| `cutWav` | `CutWavWindow` |
| `zeroCross` | `ZeroCrossWindow` |
| `autoFocusSettings` | `AutoFocusWindow` |
| `synTestWindow` | `SynTestWindow` |
| `setBPMWindow` | `BpmWindow` |
| `uttTimingSettings` | `UttTimingWindow` |
| `genParam` | `GenParamWindow` |
| `searchParam` | `SearchWindow` |
| `changeZoomX` | `ChangeZoomWindow` |
| `setPlayRange` | `PlayRangeWindow` |
| `ioSettings` | `IoWindow` |
| `setAlphaWindow` | `AlphaWindow` |
| `estimateParam` | `EstimateParamWindow` |
| `readUstFile` | `ReadUstWindow` |
| progress 窗口 | `ProgressWindow` |
| `tk_messageBox` | `TkMessageBox` |
| `mergeParamFile` | `MergeParamFileDialog`（旧版无自建窗口） |

截图：`docs/screenshots/T13-main-1to1.png`、`T13-settings-1to1.png`、
`T13-search-1to1.png`、`T13-estimate-1to1.png`、`T13-change-alias-1to1.png`、
`T13-genparam-1to1.png`、`T13-io-settings-1to1.png`。
已实际打开验证：Advanced Settings、Find、CV Estimation、Change Aliases、
Generate oto.ini for VCV、Audio I/O Settings、Time Axis Settings
（均与 Tcl 布局一致，无崩溃）。

旧版实机 `Region Play Settings` 截图存 `docs/reference-old-ui/region-play.png`：
- 3+2 组 `<Ctrl+F1>…<Ctrl+F5>` labelframe、每组 Play Start/End 两个 optionMenu，
  与新版 `PlayRangeWindow` 一致；旧版 975×282
- 旧版下拉项仍显示 Shift-JIS 日文标签，新版按规格保留数字 value

旧版实机 `Change Aliases` 截图存 `docs/reference-old-ui/change-alias.png`：
- 与新版 `T13-change-alias-1to1.png` 对照：11 行网格、四个输入框、Run for All/Selected/Cancel
  按钮位置、`%m/%s/%a/%f/%r` 说明与 Example 1 完全一致
- 旧版 851×442，新版 806×413（字体度量差异）

旧版实机 `Generate oto.ini for VCV` 截图存 `docs/reference-old-ui/genparam.png`：
- 与新版 `T13-genparam-1to1.png` 对照：分组、字段顺序、`VV VV` 占位、Suffix、
  重复别名单选、优先表 Select/Reset、Auto Correction 1/2、underscore 三选项一致
- 旧版 1286×654，新版 1225×634（字体度量差异）

旧版实机 Advanced Settings 截图存 `docs/reference-old-ui/settings.png`：
- 同为两列 `<Waveform>/<Spectrum>/<Power>` + `<F0 (Pitch)>`
- 字段顺序、英文文案、labelframe 标题、右下 OK/Apply/Cancel 一致
- 旧版窗口 963×758、新版 907×702（字体度量/DPI 差异）
- 旧版默认 Max F0 800 / Min 60，已同步到 `F0Settings` 默认值。

## 已接线（菜单能打开、部分能执行）

- 设置、搜索（Ctrl+F，含 Find Forward/Backward、Whole/Partial）、Change Zoom、透明度、
  自动聚焦、合成试听设置、UttTiming 设置、Region Play 设置、Audio I/O 设置。
- Advanced Settings 的 WaveColour/Power Colour/F0 Colour/Tone Line/Target 颜色已写回
  `settings.json` 并实时驱动波形、功率、F0 绘制；颜色按钮打开 `TkColorDialog`
  （标准色块 + 十六进制输入 + 预览），已实测把波形改红并重启保持。
  截图：`docs/screenshots/T13-color-dialog.png`、`T13-wave-color-red.png`。
- Advanced Settings 的 Power Sampling Unit / Pre-emphasis / Window Width / Window Type
  已写回并驱动功率分析；回归截图 `docs/screenshots/T13-main-regression.png`。
- 非颜色字段 UI 级回归：`Max Value of Vertical Axis` 改为 12345 → OK →
  `settings.json` 立即写为 `"scale": 12345`；已恢复默认 32768。
- Advanced Settings 的 F0 Sampling Frequency / Window Width 已写回，F0 面板改用
  `EstimateF0Series` 按帧时间绘制蓝点。
- Options → Mouse and Key Settings 的 `Overlap value can be negative.` 与
  `Unconstrained editing of right and left blank` 已接入拖动约束。
- `Partial play by click` 已接入：点击波形空白处，播放左右最近参数之间的区间。
- F8 先行发声检查：`UttTimingMixer` 生成“预拍 click + S..E 片段”，按 P 对齐到最后一拍；
  click 音用 1 kHz 衰减短音代替旧版 `guideBGM/click.wav`（文件未随新版分发）。
- CV 参数自动推定窗口、VCV 参数生成窗口、Read UST、Merge Another oto.ini。
- 排序（KANA / WAV 文件名）、打开保存目录、官方网页/下载页、Version。
- 撤销/重做、保存/另存、打开目录/oto、整数毫秒、时间缩放、播放/区间播放、
  Ctrl+F1–F5 按 S/O/P/C/E 位置分区间播放。
- Show → Time Axis → Musical Bar：按 BPM/offset 画小节/拍/8分/16分线与编号，
  左下角标签在 `Sec.` / `Bar` 之间切换。
- 菜单弹出层改为 Tk 方角灰底：`MenuFlyoutPresenter` 自定义模板（1px #808080、
  #F0F0F0、无圆角/阴影）。截图：`docs/screenshots/T13-file-menu-square.png`。

## 未完成 / 已知偏差

1. **业务过程**：`changeCell`、`changeAlias`、`cutWav`、`removeDCall`、`convertMonoAll`、
   `readUstFile`、`addUnderScore`、`aliasComplement`、`woComplement`、`zeroCross` 已执行；
   `estimateParam` 已执行 **S/E/C/P/O**（PowerAnalyzer + PitchRenderer 自相关 F0 +
   ParamEstimator）；`genParam` 已执行 **VCV 基础生成**（mora 拆分、别名、拍间隔、S 自动
   修正、重复别名编号、`sortRecList` 别名优先表），并随程序分发旧版
   `tools/modifyPre.exe` + `tools/mfcc.exe` 实现 `autoAdjustRen2`（GPLv2 工具，构建时复制到输出）。
2. **参数表 S 联动**：已实现 `v(setS)=1`（其它参数绝对位置不变，重算数值）与
   `v(setS)=0`（数值不变）；Shift+L 和 Options 菜单会同步切换。
3. **频谱 / 功率 / F0 面板**：F0 已改成旧版画法（#F0F0F0 底、蓝色 3×3 点、半音横线、
   目标红线、音名轴）；功率改为蓝色 RMS(dB) 折线；频谱改用旧版 `sv(color1)` /
   `sv(color2)` 完整调色板（33 色 / 19 色），并补 4 档频率刻度。三个面板的纵轴都补了
   顶/中/底刻度标签。默认只显示波形，和旧版默认一致。
   截图：`docs/screenshots/T13-spectrum-color2.png`。
   `zeroCross` 的窗口/F0 逻辑照旧版，但 F0 用本项目的自相关估计，不是 Snack ESPS，
   极端音高下 ±window 可能与旧版差 1–2 帧。
   `estimateParam` 的 O 判定用“文件名/别名首字符为辅音”代替旧版
   `estimate-ovlPattern.txt` 的完整假名表，O 值可能有差异；S/E/C/P 的阈值与搜索顺序
   按旧版。
   `genParam` 的 mora 拆分按假名/罗马字规则实现；`isMora` 用“小写假名/长音不单独成
   mora”近似旧版表。`autoAdjustRen` 用 F0 序列静音→有声跳变实现，不再调用外部 sox/MFCC；
   `autoAdjustRen2` 调用随程序分发的 `tools/modifyPre.exe`，参数、工作目录、S/P 反推按旧版。
4. **滚动条**：参数表与主窗口时间轴已换成自绘 `TkScrollBar`（16px、灰底、两端箭头、
   3D 凹凸滑块），不再是 Avalonia 平面滚动条。
5. **窗口缩放**：合并窗口高度大于旧版单窗口；波形高度按可用空间伸展（旧版可拖动
   waveh，语义一致，但默认值不同）。
6. **File 菜单**：Open Recent Folder / Open Parent of Recent Folder 已接
   `RecentFolders` / `RecentParentFolders`（最多 30 条）；Generate Voice List 从目录 wav
   生成并保存、Load Voice List 按清单重排表格、Save Voice List 输出当前清单；
   `Load Specified Initialisation File...` 读取 JSON 设置并立即应用；lib-an 外部工具缺失时
   给出明确提示；DC 去除、立体声转单声道、Trim wav 已接入 `AudioTools`
   （支持 PCM 8/16/24/32、float 写回）；插入下划线、别名补全、wo→o 已接入。
7. **多音阶**：用 `File → Voicebank Scale` 菜单，而不是新增常驻下拉框，避免改动旧版
   主窗口控件。

## 下一轮建议顺序

1. 把 `changeParam` 的 S 联动 + 单元格编辑完整接到 `TkTable`。
2. 依次实现 `removeDCall`、`cutWav`、`zeroCross`、`changeAlias`、`aliasComplement`、
   `woComplement`（都有确定算法，适合单测）。
3. 用旧版 F0/功率/频谱画法重写面板（蓝点、坐标轴、配色）。
4. `estimateParam` / `genParam`（工作量最大，需对照 Tcl 逐步移植）。
5. 逐个旧版截图对比对话框像素（目前只核对了布局与文案）。

---

## v1.1.1 全功能测试与修复（2026-12-04）

完整报告见仓库根目录 `TEST-REPORT.md`（22 项测试矩阵 + 38 条 bug + 修复与回归）。

**已修（与本文件上面列为“待办”的条目重叠）**

- `changeParam` 的 S 联动 / 单元格编辑 → 已在 `TkTable` + `ParamConstraints` 接线，并补了 `setP=0`（`MovePMovesOthers`）分支与 `blankBroom` 推挤规则。
- `removeDCall` / `cutWav` / `zeroCross` / `changeAlias` / `aliasComplement` / `woComplement` → 均已实现；本轮修了 cutWav 的长度校验、加下划线失败回滚、`Morae` 罗马字/休止 mora/长音的解析错误。
- F0/功率/频谱面板 → 已按旧版画法实现（蓝点、坐标轴、配色）；本轮补了 `F0FixRange` 自适应、`ToneLineColor` 消费者、F0 算法（ESPS/AMDF）真实分派。
- `estimateParam` → 参数窗已 1:1，本轮修正了默认窗长（0.02 → 0.01）与 `modifyPre` 输入点单位。
- 设置项接线 → `SampleRate` 仍不可用（窗口内已提示），`TableFontSize/TableRowHeight`、`F0.FixRange`、`ToneLineColor`、`F0Method` 已接入。

**仍然待办（见 TEST-REPORT.md §3）**

1. Audio I/O 全链路（需要真实音频后端，`AudioPlayback` 仍是 winmm `PlaySound`）。
2. 插件系统（`plugins/*.tcl`）与 `lib-an` 外部工具。
3. VLabeler 的 `encoding` 字段与二次启动管道转发。
4. 旧版 `.tcl` 初始化文件读取；`Save Current Configurations` 弹保存框。
5. Estimate 的 HPF/LPF FIR 滤波（`tools\hpf-*.txt` / `lpf-*.txt`）。
6. F8 多行混音、`Ctrl+Alt+@` 手动 MFCC、`Alt+F6/F7` next/prev wav。
