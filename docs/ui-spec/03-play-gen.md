# setParam 旧版 Tk UI 规格 03：VCV 生成与试验窗口组

> 本文覆盖 5 个 proc：`synTestWindow`、`setBPMWindow`、`uttTimingSettings`、`genParamWizard`、`genParam`（含其按钮实际调用的 `doGenParam`）。
>
> 事实来源（只读，未修改任何文件）：
>
> - `source_proc-setParam.tcl`（原文件 `setParam-english-4.0-b170506/source/proc-setParam.tcl` 的 UTF-8 副本 `docs/reference-utf8/source_proc-setParam.tcl`，行号一致）
> - 英文文案表 `proc-text.tcl` / `setParam-text.tcl`（`setParam-english-4.0-b170506/message/`，Shift-JIS/cp932；UTF-8 副本为 `docs/reference-utf8/message_proc-text.tcl`、`message_setParam-text.tcl`，行号一致）
> - 旧版截图 `docs/reference-old-ui/main-window.png`、`param-table.png`
> - **补充只读来源**：`source/globalVar.tcl`（UTF-8 副本 `docs/reference-utf8/source_globalVar.tcl`）与 `source/setParam.tcl`。任务给的前 4 个来源里**没有** `v(...)` / `f0(...)` / `genParam(...)` / `uttTiming(...)` 的初值定义，而这些初值只能在这些文件里找到；凡引用它们的地方都单独标注了 `globalVar.tcl:` / `setParam.tcl:`。
>
> 约定：
>
> - 源码没写的属性一律标 **未指定**。Tk 库/平台的默认行为单独标 **Tk 库行为**，不算程序源码指定。
> - `file:line` 均指上述来源。本文用短名：`source_proc-setParam.tcl`、`globalVar.tcl`、`setParam.tcl`、`proc-text.tcl`、`setParam-text.tcl`。
> - 英文文案保留原始大小写、标点与**末尾空格**；同时给中文含义。
> - Tk 的 `-wi` 是 `-width` 的前缀缩写、`-vcmd` 是 `-validatecommand` 的缩写、`-textvar` 是 `-textvariable` 的缩写（Tk 库行为；`-textvar` 本身并非按钮/标签的独立选项名）。源码里大量使用缩写，复刻时按完整选项理解。
> - `-textvar` / `-variable` 都是**双向实时绑定**：打字即写全局变量，没有“确定后统一提交”。这一点直接决定 Cancel/Escape 的语义。
> - 本组 5 个窗口**都不使用** `power(...)` 数组，也不含 canvas / table / listbox / text 控件；窗口里出现的容器只有 frame、labelframe、menu。

目录：

1. [Test Synthesis Settings (synTestWindow)](#test-synthesis-settings-syntestwindow)
2. [Time Axis Settings (setBPMWindow)](#time-axis-settings-setbpmwindow)
3. [Utterance Timing Check Settings (uttTimingSettings)](#utterance-timing-check-settings-utttimingsettings)
4. [Voice Data Type (genParamWizard)](#voice-data-type-genparamwizard)
5. [Generate oto.ini for VCV (genParam)](#generate-otoini-for-vcv-genparam)

---

# Test Synthesis Settings (synTestWindow)

## 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc synTestWindow {}`，无参数 | `source_proc-setParam.tcl:2639-2715` |
| 全局变量 | `global synWindow v sv t` | `source_proc-setParam.tcl:2640` |
| toplevel 变量 | `synWindow`（全局） | `source_proc-setParam.tcl:2640` |
| toplevel 实际路径 | `.synWindow` | `setParam.tcl:340`（`set synWindow .synWindow`） |
| WM 标题 | `$t(synWindow,title)` = **"Test Synthesis Settings"** | `source_proc-setParam.tcl:2644`；`proc-text.tcl:518` |
| 中文含义 | 测试合成设置 | — |
| `wm resizable` | `0 0`（用户不可拉伸） | `source_proc-setParam.tcl:2651` |
| `wm geometry` | **由源码算出**：`x = 主窗口X + 主窗口宽/2 − 100`，`y = 主窗口Y + 主窗口高/2 − 5`，再 `wm geometry $synWindow "+$x+$y"` | `source_proc-setParam.tcl:2647-2650` |
| `wm attributes` | `-topmost 1`（始终最前） | `source_proc-setParam.tcl:2645` |
| `wm protocol` | **未指定**（未设 `WM_DELETE_WINDOW`）。Tk 默认：点标题栏 X 直接 destroy 该 toplevel | 全 proc 无 `wm protocol`（Tk 库行为） |
| Escape 绑定 | `bind $synWindow <Escape> "destroy $synWindow"` | `source_proc-setParam.tcl:2646` |
| 模态 | **非模态**：无 `grab`、无 `wm transient` | 全 proc 无相应调用 |
| 父子关系 | Tk 上是根窗口 `.` 的子 toplevel，但未声明 transient → WM 层是独立顶层窗口 | 同上 |
| 重入保护 | `if [isExist $synWindow] return`：已存在时 `raise` + `focus` 后返回，不重建 | `source_proc-setParam.tcl:2641`；`isExist` 见 `:5045-5053` |
| 初始焦点 | **未指定**：无 `focus` / `raise` / `update idletasks` | 全 proc |
| 打开入口 | Options 菜单 `$t(option,synTestWindow)` = "Test Synthesis Settings (Play=F10)" | `source_proc-setParam.tcl:9912`；`setParam-text.tcl:72` |
| 无按钮 | 本窗口**没有 OK / Cancel / Apply**；所有输入用 `-textvar` 直接写 `v(...)`，关闭即生效 | 全 proc 无 button（除引擎选择按钮 `b0`） |

几何计算的精确写法（`:2647-2650`）：

```tcl
set topg [split [wm geometry .] "x+"]
set x [expr [lindex $topg 2] + [lindex $topg 0] / 2 - 100]
set y [expr [lindex $topg 3] + [lindex $topg 1] / 2 - 5]
wm geometry $synWindow "+$x+$y"
```

- 对 `WxH+X+Y` 形式的几何串，`lindex 0/1/2/3` 分别是 W/H/X/Y。
- 水平方向减 100 px（写死），垂直方向减 5 px（写死）；**与窗口自身尺寸无关**，所以窗口不是严格居中。
- 主窗口几何串若为负坐标（`+-10+-20`），上述按字符 `x` `+` 拆分的算法会失效；源码未处理，**未指定**。

## 控件树与布局

全部使用 **grid**；没有 frame 容器（除 F0 行内 `f1`）、没有 pack/place。字体全部**未指定** → Tk 默认 `TkDefaultFont`（Windows/Tk 8.6 为 Segoe UI 9，**Tk 库/平台默认**）。颜色全部未指定（无 `-bg`/`-fg`）。除引擎按钮 `-relief solid` 外 relief 全部未指定（Tk 默认）。

### 总树

```
.synWindow                                  toplevel
├─ .synWindow.l0                            label       grid row0 col0  -sticky e
├─ .synWindow.b0                            button      grid row0 col1  -sticky w -columnspan 3
├─ .synWindow.l1                            label       grid row1 col0  -sticky e
├─ .synWindow.f1                            frame       grid row1 col1  -sticky w
│  ├─ .synWindow.f1.t                       optionMenu  grid row0 col0  -sticky e   （tk_optionMenu 生成）
│  └─ .synWindow.f1.o                       optionMenu  grid row0 col1  -sticky w   （tk_optionMenu 生成）
├─ .synWindow.rl1                           label       grid row1 col2  -sticky e
├─ .synWindow.re1                           entry       grid row1 col3  -sticky w
├─ .synWindow.l2                            label       grid row2 col0  -sticky e
├─ .synWindow.e2                            entry       grid row2 col1  -sticky w
├─ .synWindow.rl2                           label       grid row2 col2  -sticky e
├─ .synWindow.re2                           entry       grid row2 col3  -sticky w
├─ .synWindow.l3                            label       grid row3 col0  -sticky e
├─ .synWindow.e3                            entry       grid row3 col1  -sticky w
├─ .synWindow.rl3                           label       grid row3 col2  -sticky e
└─ .synWindow.re3                           entry       grid row3 col3  -sticky w
```

网格是 **4 列 × 4 行**（列 0=左标签，1=左输入，2=右标签，3=右输入），无 `grid rowconfigure/columnconfigure` → 所有 weight=0，无额外空白分配。

### 逐控件明细

| Tk 路径 | 类型 | 父 | 布局参数 | 文本 / 变量 | 字体·颜色·relief·state |
|---|---|---|---|---|---|
| `.synWindow.l0` | label | `.synWindow` | grid `-row 0 -column 0 -sticky e`（`:2665`） | `$t(synWindow,syn)` = **"Synthesis Engine: "**（中文：合成引擎：；末尾 1 空格） | 未指定 / 未指定 / Tk 默认 / normal |
| `.synWindow.b0` | button | `.synWindow` | grid `-row 0 -column 1 -sticky w -columnspan 3`（`:2666`） | `-textvar v(synEngine)`：按钮文字就是引擎完整路径 | **`-relief solid`**（`:2657`）；无 `-width`，宽度随路径长度变化；颜色/字体未指定；normal |
| `.synWindow.l1` | label | `.synWindow` | grid `-row 1 -column 0 -sticky e`（`:2678`） | `$t(synWindow,setPitch)` = **"F0: "**（中文：基频(F0)：；末尾 1 空格） | 未指定 |
| `.synWindow.f1` | frame | `.synWindow` | grid `-row 1 -column 1 -sticky w`（`:2679`） | 无文本；内部 2 个 optionMenu 同行 | 未指定 |
| `.synWindow.f1.t` | optionMenu（menubutton+menu） | `.synWindow.f1` | grid `-row 0 -column 0 -sticky e`（`:2680`） | `tk_optionMenu ... f0(synTone) $sv(toneList)`；菜单项 **"C" "C#" "D" "D#" "E" "F" "F#" "G" "G#" "A" "A#" "B"** | 内部样式未在本程序源码指定（Tk 库行为）；normal |
| `.synWindow.f1.o` | optionMenu | `.synWindow.f1` | grid `-row 0 -column 1 -sticky w`（`:2681`） | `tk_optionMenu ... f0(synOctave) $ss`；`ss` = `2 3 4 5`（由 `sv(sinScaleMin)`..`sv(sinScaleMax)` 生成，`:2673-2677`） | 同上 |
| `.synWindow.rl1` | label | `.synWindow` | grid `-row 1 -column 2 -sticky e`（`:2686`） | `$t(synWindow,setCSpeed)` = **"Consonant Speed(default=100)："**（中文：辅音速度（默认=100）：；**末尾是全角冒号 `：`，不是 ASCII `:`**） | 未指定 |
| `.synWindow.re1` | entry | `.synWindow` | grid `-row 1 -column 3 -sticky w`（`:2687`） | `-textvar v(synCSpeed)`；`-wi 10`（= `-width 10` 字符） | 未指定；无 validate；normal |
| `.synWindow.l2` | label | `.synWindow` | grid `-row 2 -column 0 -sticky e`（`:2693`） | `$t(synWindow,setLength)` = **"Duration(msec): "**（中文：时长（毫秒）：；末尾 1 空格） | 未指定 |
| `.synWindow.e2` | entry | `.synWindow` | grid `-row 2 -column 1 -sticky w`（`:2694`） | `-textvar v(synLength)`；`-wi 10`；`-validate all -validatecommand {isDouble %P}`（`:2692`） | 未指定；normal |
| `.synWindow.rl2` | label | `.synWindow` | grid `-row 2 -column 2 -sticky e`（`:2699`） | `$t(synWindow,setVolume)` = **"Volume(default=100)："**（中文：音量（默认=100）：；全角冒号） | 未指定 |
| `.synWindow.re2` | entry | `.synWindow` | grid `-row 2 -column 3 -sticky w`（`:2700`） | `-textvar v(synVolume)`；`-wi 10` | 未指定；无 validate；normal |
| `.synWindow.l3` | label | `.synWindow` | grid `-row 3 -column 0 -sticky e`（`:2706`） | `$t(synWindow,setFlag)` = **"Flags(default=none)："**（中文：参数标志（默认=none）：；全角冒号） | 未指定 |
| `.synWindow.e3` | entry | `.synWindow` | grid `-row 3 -column 1 -sticky w`（`:2707`） | `-textvar v(synFlag)`；`-wi 10` | 未指定；无 validate；normal |
| `.synWindow.rl3` | label | `.synWindow` | grid `-row 3 -column 2 -sticky e`（`:2712`） | `$t(synWindow,setMod)` = **"Modulation(default=0)："**（中文：调制（默认=0）：；全角冒号） | 未指定 |
| `.synWindow.re3` | entry | `.synWindow` | grid `-row 3 -column 3 -sticky w`（`:2713`） | `-textvar v(synMod)`；`-wi 10` | 未指定；无 validate；normal |

### 像素/尺寸要点

- 行 0 的按钮 `-columnspan 3` 跨过列 1–3，因此第 0 行只有两格；列 1–3 的宽度由行 1–3 中该列最宽控件决定（`grid` 算法）。
- 所有 `grid` 都**没有** `padx/pady`、`ipadx/ipady` → 控件间 0 px 间距；行/列边框就是控件自身边框。
- 窗口无 `-width/-height`、无 `wm minsize`；尺寸 = 各控件请求尺寸之和。`wm resizable 0 0` 只禁止用户拖拽，**Tk 仍会因 `-textvar v(synEngine)` 文本变长而自动改窗口大小**（geometry propagation，Tk 库行为）。切引擎路径后窗口会变宽。
- 按钮宽度由完整路径决定（不截断、不省略号）：默认路径 `c:/Program Files (x86)/UTAU/resampler.exe` 或 `c:/Program Files/UTAU/resampler.exe`；未装 UTAU 时默认值是日文 **"指定なし"**（`globalVar.tcl:194-200`，不在英文文案表里）。
- entry 宽 10 字符（按字符平均宽度换算，字体未指定 → 像素宽未指定）。
- **旧版截图（`main-window.png`、`param-table.png`）都是主窗口，没有本对话框**，故无法做像素校准；以上只能给出源码可确定的值。

## 默认值与数据

| 变量 / 数组 | 控件 | 默认值 | 单位 / 范围 | 验证规则 | 依据 |
|---|---|---|---|---|---|
| `v(synEngine)` | `b0` 文字 | 若 `c:/Program Files (x86)/UTAU/resampler.exe` 存在→该路径；否则若 `c:/Program Files/UTAU/resampler.exe` 存在→该路径；否则日文 `"指定なし"` | 路径字符串 | 无（只能通过文件对话框改） | `globalVar.tcl:194-200` |
| `v(synLength)` | `e2` | `1000` | msec；范围**未指定** | `-validate all`：`isDouble %P`（拒绝空串、含空格、非数；`isDouble` 定义见 `source_proc-setParam.tcl:5701-5707`） | `globalVar.tcl:201`；`source_proc-setParam.tcl:2692` |
| `v(synFlag)` | `e3` | `""`（空串，界面显示为空，标签称 default=none） | 字符串；允许值**未指定** | 无 | `globalVar.tcl:202` |
| `v(synVolume)` | `re2` | `100` | 标签称 default=100；范围**未指定** | 无 | `globalVar.tcl:203` |
| `v(synMod)` | `re3` | `0` | 标签称 default=0；范围**未指定** | 无 | `globalVar.tcl:204` |
| `v(synCSpeed)` | `re1` | `100` | 标签称 default=100；范围**未指定** | 无 | `globalVar.tcl:205` |
| `f0(synTone)` | `f1.t` | `C` | 枚举 `sv(toneList)` 的 12 个音名 | 由 optionMenu 限定 | `globalVar.tcl:206`、`:122` |
| `f0(synOctave)` | `f1.o` | `4` | 枚举 `2 3 4 5`（含端点） | 由 optionMenu 限定 | `globalVar.tcl:207`、`:123-124` |
| `sv(toneList)` | `f1.t` 菜单 | `{C C# D D# E F F# G G# A A# B}` | 1 个八度 12 音 | — | `globalVar.tcl:122` |
| `sv(sinScaleMin)` | 八度菜单下界 | `2` | — | — | `globalVar.tcl:123` |
| `sv(sinScaleMax)` | 八度菜单上界 | `5` | — | — | `globalVar.tcl:124` |

- 八度列表是**开窗时现算**的：`for {set i $sv(sinScaleMin)} {$i <= $sv(sinScaleMax)} {incr i}`（`:2674-2676`），若运行期间改了 `sinScaleMin/Max`，已开窗口的菜单不会更新。
- `v(synLength)` 的 `-validate all` 会让“删空输入框”也被拒绝（`isDouble ""` 为 0），即用户无法把该框清空；其余 4 个 entry 可任意输入。
- 本窗口不写任何其它变量，也不调用 `Redraw`。

## 按钮/回调

| 控件 | 文案（英文原文 / 中文） | 点击行为（精确） |
|---|---|---|
| `.synWindow.b0` | 文字 = `v(synEngine)` 当前值（无固定文案） | `tk_getOpenFile -initialfile $v(synEngine) -title $t(synWindow,synSelect) -defaultextension "exe" -filetypes { {{exe file} {.exe}} {{All Files} {*}} }`（`:2658-2660`）。对话框标题 **"Synthesis Engine Selection"**（中文：合成引擎选择；`proc-text.tcl:520`）。返回值 `$fn != ""` 时 `set v(synEngine) $fn`；取消则不改。**无 destroy**。 |
| `.synWindow.f1.t` / `.o` | 菜单项为音名 / 八度 | 选项写入 `f0(synTone)` / `f0(synOctave)`（`tk_optionMenu` 的内部 `-textvariable`，Tk 库行为）。无回调、无 Redraw。 |
| 各 entry | — | 每次编辑直接写对应 `v(...)` / `f0(...)`（`-textvar`），无确认步骤。`e2` 受 `isDouble` 校验。 |
| 标题栏 X / Escape | — | `destroy .synWindow`，**不还原、不保存、不 Redraw**；已输入的 `v(...)` 保持（本来就是实时写入）。 |

关联但不在本窗口内的行为：主窗口 `<KeyPress-F10>` 绑定 `playSyn`（`setParam.tcl:400`），`playSyn` 读取这些值并检查 `v(synEngine)` 文件是否存在，不存在时弹 `$t(playSyn,errMsg)` = "Synthesis Engine is not selected"（`proc-text.tcl:527`）。详见主窗口文档。

## 备注

1. **窗口标题/标签的全角冒号**：`setFlag`、`setVolume`、`setMod`、`setCSpeed` 四条文案结尾是 U+FF1A `：`；`syn`、`setPitch`、`setLength` 是 ASCII `: `。复刻必须逐字保留。
2. 按钮文字是路径 → 旧版窗口宽度完全取决于 `v(synEngine)` 的字符数；这是本窗口最显著的“像素级”特征，源码没有任何截断/省略逻辑。
3. `-relief solid` 是 Tk 的**实线**边框（不是默认按钮的立体 bevel 观感）；`-bd` 未指定 → 取 Tk/平台默认边框宽度（源码未指定具体像素，故**未指定**）。与其它默认 relief 的按钮视觉不同。
4. `.synWindow.l*`/`e*`/`rl*`/`re*` 的数字**不是连续行号**：F0 行用了 `f1`（frame），因此没有 `e1`；右列从 `re1` 开始，没有 `re0`。复刻时若按名字建控件，注意这套编号。
5. 源码无 `wm protocol`、无 `grab`、无 `wm transient`：本窗口可与主窗口同时操作，不是模态。
6. 英文文案表里 `synWindow` 4 个键在 cp932 原文件里显示为 `"Flags(default=none)："` 等，**不是乱码**，是原作者用了全角冒号；UTF-8 副本一致。
7. 本窗口**没有截图**，无法核对 Tk 在 Windows 上的实际字体度量与最终像素宽高 → 像素级尺寸**未指定**。

---

# Time Axis Settings (setBPMWindow)

## 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc setBPMWindow {}`，无参数 | `source_proc-setParam.tcl:2720-2800` |
| 全局变量 | `global bpmWindow v t` | `source_proc-setParam.tcl:2721` |
| toplevel 实际路径 | `.bpmWindow` | `setParam.tcl:339` |
| WM 标题 | `$t(setBPMWindow,title)` = **"Time Axis Settings"** | `source_proc-setParam.tcl:2725`；`proc-text.tcl:502` |
| 中文含义 | 时间轴设置 | — |
| `wm resizable` | `0 0` | `source_proc-setParam.tcl:2732` |
| `wm geometry` | 与 `synTestWindow` **完全相同**的公式：主窗口中心 −100 px / −5 px | `source_proc-setParam.tcl:2728-2731` |
| `wm attributes` | `-topmost 1` | `source_proc-setParam.tcl:2726` |
| `wm protocol` | **未指定**（Tk 默认：X 直接 destroy） | 全 proc 无 |
| Escape | `bind $bpmWindow <Escape> "destroy $bpmWindow"` | `source_proc-setParam.tcl:2727` |
| 模态 | **非模态**：无 grab、无 transient | 全 proc 无 |
| 父 | `.` 的独立 toplevel | 同左 |
| 重入保护 | `if [isExist $bpmWindow] return`（存在则 raise+focus） | `source_proc-setParam.tcl:2722` |
| 初始焦点 | **未指定**（无 focus/raise） | 全 proc |
| 打开入口 | ① Show ▸ Time Axis ▸ "Musical Bar" 菜单：先设 `v(timeUnit) "Bar"` + `Redraw scale`，再 `setBPMWindow`（`:9869`）；② 主画布时间轴区域**右键** `bind $cYaxis <ButtonRelease-3> setBPMWindow`（`:564-566`，此时不改 `v(timeUnit)`） | 同左 |

## 控件树与布局

本窗口是 **pack 顶层 + 两个子容器内 grid/pack 混用**；无 labelframe。字体/颜色/relief 全部未指定（Tk 默认）。

```
.bpmWindow                                  toplevel
├─ .bpmWindow.fr                            frame       pack -side top                       [2793]
│  ├─ .bpmWindow.fr.rsec                    radiobutton pack -side left                      [2735,2737]
│  └─ .bpmWindow.fr.rbpm                    radiobutton pack -side left                      [2736,2737]
├─ .bpmWindow.f                             frame       pack -side top                       [2794]
│  ├─ .bpmWindow.f.lbpm                     label       grid row0 col0 -sticky w             [2740,2746]
│  ├─ .bpmWindow.f.ebpm                     entry       grid row0 col1 -sticky w             [2742,2747]
│  ├─ .bpmWindow.f.lbpm2                    label       grid row0 col2 -sticky w             [2741,2748]
│  ├─ .bpmWindow.f.loff                     label       grid row1 col0 -sticky w             [2743,2749]
│  ├─ .bpmWindow.f.eoff                     entry       grid row1 col1 -sticky w             [2745,2750]
│  └─ .bpmWindow.f.loff2                    label       grid row1 col2 -sticky w             [2744,2751]
├─ .bpmWindow.bok                           button      pack -side right（第 3 个入包）        [2752,2795]
├─ .bpmWindow.bapply                        button      pack -side right（第 2 个入包）        [2770,2795]
└─ .bpmWindow.bcancel                       button      pack -side right（第 1 个入包）        [2787,2795]
```

### 逐控件明细

| Tk 路径 | 类型 | 父 | 布局参数 | 文本 / 变量 | 字体·颜色·relief·state |
|---|---|---|---|---|---|
| `.bpmWindow.fr` | frame | `.bpmWindow` | `pack -side top`（`:2793`） | 容器 | 未指定 |
| `.bpmWindow.fr.rsec` | radiobutton | `.bpmWindow.fr` | `pack -side left`（`:2737`） | `-text $t(show,timeAxisSec)` = **"Second"**（中文：秒）；`-variable v(timeUnit) -value "Sec."` | 未指定；normal |
| `.bpmWindow.fr.rbpm` | radiobutton | `.bpmWindow.fr` | `pack -side left`（`:2737`） | `-text $t(show,timeAxisBar)` = **"Musical Bar"**（中文：小节）；`-variable v(timeUnit) -value "Bar"` | 未指定；normal |
| `.bpmWindow.f` | frame | `.bpmWindow` | `pack -side top`（`:2794`） | 容器 | 未指定 |
| `.bpmWindow.f.lbpm` | label | `.bpmWindow.f` | grid `-row 0 -column 0 -sticky w` | `$t(setBPMWindow,tempo)` = **"Tempo="**（中文：速度=；**无空格**） | 未指定 |
| `.bpmWindow.f.ebpm` | entry | `.bpmWindow.f` | grid `-row 0 -column 1 -sticky w` | `-textvar v(bpmTmp)`；`-wi 10`；`-validate all -validatecommand {isDouble %P}` | 未指定；normal |
| `.bpmWindow.f.lbpm2` | label | `.bpmWindow.f` | grid `-row 0 -column 2 -sticky w` | 字面量 **"(BPM)"**（中文：BPM；源码直接写死，不是 t(...) 键） | 未指定 |
| `.bpmWindow.f.loff` | label | `.bpmWindow.f` | grid `-row 1 -column 0 -sticky w` | `$t(setBPMWindow,offset)` = **"Offset="**（中文：偏移=；无空格） | 未指定 |
| `.bpmWindow.f.eoff` | entry | `.bpmWindow.f` | grid `-row 1 -column 1 -sticky w` | `-textvar v(bpmOffsetTmp)`；`-wi 10`；`-validate all -validatecommand {isDouble %P}` | 未指定；normal |
| `.bpmWindow.f.loff2` | label | `.bpmWindow.f` | grid `-row 1 -column 2 -sticky w` | `$t(setBPMWindow,sec)` = **"(sec)"**（中文：（秒）） | 未指定 |
| `.bpmWindow.bok` | button | `.bpmWindow` | `pack -side right`（`:2795`） | `$t(.confm.ok)` = **"OK"**（中文：确定） | 未指定；normal |
| `.bpmWindow.bapply` | button | `.bpmWindow` | `pack -side right`（`:2795`） | `$t(.confm.apply)` = **"Apply"**（中文：应用） | 未指定；normal |
| `.bpmWindow.bcancel` | button | `.bpmWindow` | `pack -side right`（`:2795`） | `$t(.confm.c)` = **"Cancel"**（中文：取消） | 未指定；normal |

### 像素/尺寸要点

- `pack $bpmWindow.bcancel $bapply $bok -side right` 的入包顺序是 **Cancel → Apply → OK**；Tk 的 `-side right` 会把后入包的放到前一个的左边，所以**视觉从左到右是：OK、Apply、Cancel**（Cancel 最右）。复刻时不要按数组顺序误解。
- 三组 `pack` 都**没有** `padx/pady/fill/expand`：`fr`、`f`、按钮行紧贴，0 px 间距；按钮只占自身请求宽高。
- 两个 frame 均 `-side top`，默认 `anchor center`：frame 在其分配的水平空间内居中。主窗口宽度由 `f` 的 grid 宽度与按钮行宽度中较大者决定。
- entry 宽 10 字符；label 无 `-width`，宽度按文本自然宽度。
- 无窗口截图 → 最终像素尺寸**未指定**。

## 默认值与数据

| 变量 | 控件 | 默认值 | 单位 / 范围 | 验证规则 | 依据 |
|---|---|---|---|---|---|
| `v(timeUnit)` | 两个 radio | `"Sec."` | 枚举：`"Sec."` / `"Bar"`（注意带点、大小写） | 由 radio 的 `-value` 限定 | `globalVar.tcl:183`；`source_proc-setParam.tcl:2735-2736` |
| `v(bpm)`（已提交值） | 不直接绑定控件 | `120` | BPM；**必须 > 0**；上限未指定 | 只在 OK/Apply 里校验 | `globalVar.tcl:184`；`:2753-2755`、`:2771-2773` |
| `v(bpmTmp)`（输入值） | `ebpm` | 打开时 = `v(bpm)`（`globalVar.tcl:185` 初始化；**proc 内不重新同步**） | BPM | `-validate all`：`isDouble %P`（拒绝空串） | `globalVar.tcl:185`；`:2742` |
| `v(bpmOffset)`（已提交值） | 不直接绑定控件 | `0` | 秒；可为任意 double（含负数）；范围未指定 | 只在 OK/Apply 里校验 | `globalVar.tcl:186`；`:2759-2766` |
| `v(bpmOffsetTmp)`（输入值） | `eoff` | 打开时 = `v(bpmOffset)` | 秒 | `-validate all`：`isDouble %P` | `globalVar.tcl:187`；`:2745` |

- **重要**：`bpmTmp` / `bpmOffsetTmp` 只在 `globalVar.tcl` 初始化时同步一次；`setBPMWindow` **没有** `set v(bpmTmp) $v(bpm)`。因此若上次用 Escape/X 关闭（未走 Cancel），本次打开会继续显示上次未提交的 tmp 值。
- BPM 的 `>0` 判断在 OK/Apply 内，不在输入校验里：输入 `0` 或 `-5` 能留在框里，按 OK 时才回退。
- Offset 为空串在 OK/Apply 里被当作 `0`；但 `-validate all` 不允许用户手动清空（`isDouble ""` 为假），所以这段“空串”分支实际只能由变量被外部置空触发。

## 按钮/回调

### OK（`.bpmWindow.bok`，`:2752-2769`）

```tcl
if {[string is double $v(bpmTmp)] && [string length $v(bpmTmp)] > 0 && $v(bpmTmp) > 0} {
  set v(bpm) $v(bpmTmp)
} else {
  set v(bpmTmp) $v(bpm)
}
if {[string length $v(bpmOffsetTmp)] <= 0} { set v(bpmOffsetTmp) 0 }
if {[string is double $v(bpmOffsetTmp)]} {
  set v(bpmOffset) $v(bpmOffsetTmp)
} else {
  set v(bpmOffsetTmp) $v(bpmOffset)
}
Redraw scale
destroy $bpmWindow
```

- 写回：成功时 `v(bpm)`、`v(bpmOffset)`；失败时把 tmp 回退成已提交值。
- 调 `Redraw scale`（重绘主窗口时间刻度）；**destroy 本窗口**。
- offset 的非数字分支不会发生（输入校验已挡住），属于防御代码。

### Apply（`.bpmWindow.bapply`，`:2770-2786`）

与 OK **逐行相同**，唯一差别：**没有 `destroy`**。窗口保持打开，可继续改；再次 Apply 会用当前 tmp 覆盖。

### Cancel（`.bpmWindow.bcancel`，`:2787-2791`）

```tcl
set v(bpmTmp) $v(bpm)
set v(bpmOffsetTmp) $v(bpmOffset)
destroy $bpmWindow
```

- 只回滚两个 **tmp**；**不调用 `Redraw`**。
- **不还原 `v(timeUnit)`**：radio 是实时绑定，点 Cancel 不会把时间轴单位改回去。这是本窗口最容易复刻错的行为。

### Escape / 标题栏 X

- 只 `destroy`，**不回滚 tmp、不 Redraw、不还原 timeUnit**。下次打开继续显示未提交的 tmp（见上）。

### 两个 radio

- 点击即写 `v(timeUnit)`（`"Sec."` 或 `"Bar"`）。
- **窗口内不调用 `Redraw`**：改 radio 后主窗口时间轴不会立即重画，只有按 OK/Apply 才 `Redraw scale`；按 Cancel/Escape 则界面单位变量已变但画面未重画（直到下一次重绘）。

## 备注

1. 文案里 `Tempo=`、`Offset=` **没有空格**；`(BPM)`、`(sec)` 是源码字面量，不走文案表。
2. `t(show,timeAxisSec)` 的值是 **"Second"**（不是 "Sec"），`t(show,timeAxisBar)` 是 **"Musical Bar"**（不是 "Bar"）；而 radio 的 `-value` 才是 `"Sec."` / `"Bar"`。文案与值不同，复刻时不能合并。
3. 窗口无 `wm protocol`、无 `wm transient`、无 `grab` → 非模态，可与主窗口同时操作。
4. OK 与 Apply 的唯一差异是 `destroy`；不存在“Apply 后刷新备份”的逻辑（本窗口没有备份数组）。
5. `-validate all` 对 `ebpm/eoff` 都拒绝空串，导致用户实际上无法清空输入框；若 C# 重写想允许清空，那是**行为变更**。
6. 无截图 → 像素尺寸**未指定**；`Redraw scale` 的实现不在本 proc 内。

---

# Utterance Timing Check Settings (uttTimingSettings)

## 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc uttTimingSettings {}`，无参数 | `source_proc-setParam.tcl:2801-2871` |
| 全局变量 | `global v uttTiming uttTiming_bk t` | `source_proc-setParam.tcl:2802` |
| toplevel 实际路径 | **`.uts`（硬编码字面量，没有 window 变量）** | `source_proc-setParam.tcl:2803-2804` |
| WM 标题 | `$t(uttTimingSettings,title)` = **"Utterance Timing Check Settings"** | `source_proc-setParam.tcl:2805`；`proc-text.tcl:123` |
| 中文含义 | 发声时序检查设置 | — |
| `wm resizable` | **未指定** → Tk 默认 `1 1`（可自由拉伸） | 全 proc 无 `wm resizable` |
| `wm geometry` | **未指定** → 由 WM 决定位置；尺寸=请求尺寸（Tk 默认） | 全 proc 无 `wm geometry` |
| `wm attributes` | **未指定**（无 topmost） | 全 proc 无 |
| `wm protocol` | **未指定**（Tk 默认：X 直接 destroy） | 全 proc 无 |
| Escape | `bind .uts <Escape> "destroy .uts"` —— **不还原备份** | `source_proc-setParam.tcl:2806` |
| 模态 | **非模态**：无 grab、无 transient | 全 proc 无 |
| 父 | `.` 的独立 toplevel | 同左 |
| 重入保护 | `if [isExist .uts] return`（存在则 raise+focus） | `source_proc-setParam.tcl:2803` |
| 初始焦点 | **未指定**（无 focus/raise） | 全 proc |
| 打开入口 | Options 菜单 `$t(option,uttTimingSettings)` = "Utterance Timing Check Settings" | `source_proc-setParam.tcl:9911`；`setParam-text.tcl:68` |
| 打开即备份 | `array set uttTiming_bk [array get uttTiming]`（`:2808`） | 同左 |
| 无 window 变量 | 与其它窗口不同，`.uts` 写死，`isExist` 直接吃 `.uts` | `:2803` |

## 控件树与布局

全部 **grid**（5 列 × 5 行）；`.uts.ctrl` 内部用 **pack -side left**。字体/颜色/relief 全部未指定（Tk 默认），**唯一例外**：`.uts.lbpmSec1` 有 `-fg red`。

```
.uts                                        toplevel
├─ .uts.lwav                               label       grid row0 col0 -sticky e                  [2810,2854]
├─ .uts.bwav                               button      grid row0 col1 -columnspan 4 -sticky nesw [2811,2855]
├─ .uts.l                                  label       grid row1 col0 -sticky e                  [2820,2857]
├─ .uts.ebpm                               entry       grid row1 col1 -sticky nesw               [2821,2858]
├─ .uts.lbpm                               label       grid row1 col2 -sticky w                  [2827,2859]
├─ .uts.lbpmSec1                           label       grid row1 col3 -sticky e                  [2828,2860]
├─ .uts.lbpmSec2                           label       grid row1 col4 -sticky w                  [2829,2861]
├─ .uts.lpc                                label       grid row2 col0 -sticky e                  [2831,2863]
├─ .uts.epc                                entry       grid row2 col1 -sticky nesw               [2832,2864]
├─ .uts.lpcunit                            label       grid row2 col2 -sticky w                  [2836,2865]
├─ .uts.lmix                               label       grid row3 col0 -sticky e                  [2838,2867]
├─ .uts.smix                               scale       grid row3 col1 -sticky nesw               [2839,2868]
└─ .uts.ctrl                               frame       grid row4 col0 -columnspan 5 -sticky es   [2842,2870]
   ├─ .uts.ctrl.ok                          button      pack -side left                           [2843,2852]
   ├─ .uts.ctrl.cancel                      button      pack -side left                           [2847,2852]
   └─ .uts.ctrl.apply                       button      pack -side left                           [2851,2852]
```

### 逐控件明细

| Tk 路径 | 类型 | 父 | 布局参数 | 文本 / 变量 | 字体·颜色·relief·state |
|---|---|---|---|---|---|
| `.uts.lwav` | label | `.uts` | grid `-row 0 -column 0 -sticky e` | `$t(uttTimingSettings,click)` = **"Click: "**（中文：点击音：；末尾 1 空格） | 未指定 |
| `.uts.bwav` | button | `.uts` | grid `-row 0 -column 1 -columnspan 4 -sticky nesw` | `-textvar uttTiming(clickWav)`：显示点击音完整路径 | **`-relief solid`**（`:2811`）；无 width；normal |
| `.uts.l` | label | `.uts` | grid `-row 1 -column 0 -sticky e` | `$t(uttTimingSettings,tempo)` = **"Tempo: "**（中文：速度：；末尾 1 空格） | 未指定 |
| `.uts.ebpm` | entry | `.uts` | grid `-row 1 -column 1 -sticky nesw` | `-textvar uttTiming(tempo)`；**无 `-width`**（Tk entry 默认 20 字符） | 未指定；normal |
| `.uts.lbpm` | label | `.uts` | grid `-row 1 -column 2 -sticky w` | `$t(uttTimingSettings,bpm)` = **"BPM = "**（中文：BPM = ；末尾 1 空格） | 未指定 |
| `.uts.lbpmSec1` | label | `.uts` | grid `-row 1 -column 3 -sticky e` | `-textvar uttTiming(tempoMSec)`（显示每拍毫秒数） | **`-fg red`**（`:2828`）；其余未指定；初始值见“默认值”的坑 |
| `.uts.lbpmSec2` | label | `.uts` | grid `-row 1 -column 4 -sticky w` | `$t(uttTimingSettings,bpmUnit)` = **"msec/beat"**（中文：毫秒/拍） | 未指定 |
| `.uts.lpc` | label | `.uts` | grid `-row 2 -column 0 -sticky e` | `$t(uttTimingSettings,clickNum)` = **"Preceding Click Counts: "**（中文：前置点击次数：；末尾 1 空格） | 未指定 |
| `.uts.epc` | entry | `.uts` | grid `-row 2 -column 1 -sticky nesw` | `-textvar uttTiming(preCount)`；无 width（默认 20 字符） | 未指定；normal |
| `.uts.lpcunit` | label | `.uts` | grid `-row 2 -column 2 -sticky w` | `$t(uttTimingSettings,clickUnit)` = **"times"**（中文：次） | 未指定 |
| `.uts.lmix` | label | `.uts` | grid `-row 3 -column 0 -sticky e` | `$t(uttTimingSettings,mix)` = **"Volume Balance between Voice and Click: "**（中文：语音与点击音的音量平衡：；末尾 1 空格） | 未指定 |
| `.uts.smix` | scale | `.uts` | grid `-row 3 -column 1 -sticky nesw` | `-variable uttTiming(mix) -orient horiz -from 0 -to 1 -resolution .1 -showvalue 1`（`:2839-2840`） | 未指定；长度/宽度/滑块尺寸未指定 → Tk 默认（`-length 100`、`-width 15`、`-sliderlength 30`，Tk 库行为） |
| `.uts.ctrl` | frame | `.uts` | grid `-row 4 -column 0 -columnspan 5 -sticky es` | 容器 | 未指定 |
| `.uts.ctrl.ok` | button | `.uts.ctrl` | `pack -side left` | `$t(.confm.ok)` = **"OK"** | 未指定；normal |
| `.uts.ctrl.cancel` | button | `.uts.ctrl` | `pack -side left` | `$t(.confm.c)` = **"Cancel"**（中文：取消） | 未指定；normal |
| `.uts.ctrl.apply` | button | `.uts.ctrl` | `pack -side left` | `$t(.confm.apply)` = **"Apply"**（中文：应用） | 未指定；normal |

### 像素/尺寸要点

- grid 5 列：col0 标签、col1 输入、col2/3/4 仅第 1 行用到（BPM、红色毫秒、msec/beat）。第 4 行 `.ctrl` 跨 5 列并 `-sticky es`（贴右下）。
- 所有 grid 无 `padx/pady`；行间 0 px。
- `.uts.smix` 只占 col1，**不跨列**：scale 的右端与 col2 标签之间没有拉伸填充，视觉上 scale 停在 col2 之前。
- `-sticky es` 让按钮 frame 靠右、靠下；`pack -side left` 让三个按钮在 frame 内**从左到右：OK、Cancel、Apply**。
- 无窗口截图 → 像素尺寸**未指定**；`ebpm/epc` 无 width，像素宽由 Tk entry 默认 20 字符决定。

## 默认值与数据

| 变量 / 数组 | 控件 | 默认值 | 单位 / 范围 | 验证规则 | 依据 |
|---|---|---|---|---|---|
| `uttTiming(clickWav)` | `bwav` 文字 | `"$topdir/guideBGM/click.wav"` | 文件路径 | 无 | `globalVar.tcl:293` |
| `uttTiming(tempo)` | `ebpm` | `100` | BPM；**必须为正整数**（校验器强制） | 见下 | `globalVar.tcl:294` |
| `uttTiming(tempoMSec)` | `lbpmSec1` | **从未初始化**（详见备注 1） | 毫秒/拍 | 仅由 `ebpm` 的校验器写入 | `source_proc-setParam.tcl:2824,2828` |
| `uttTiming(preCount)` | `epc` | `3` | 次；运行时仅允许 **0..20**（>20、<0 由 `doUttTimingSettings` 拒绝） | 输入时只要求整数，不查范围 | `globalVar.tcl:296`；`:2879-2888` |
| `uttTiming(mix)` | `smix` | `0.5` | 0..1，步进 0.1 | scale 限定 | `globalVar.tcl:297`；`:2839-2840` |
| `uttTiming(clickSnd)` | 无控件 | 窗口外由 `snack::sound uttTiming(clickSnd) -rate $v(sampleRate)` 创建 | 声音对象 | — | `globalVar.tcl:298` |
| `v(sampleRate)` | 无控件 | `44100` | Hz | — | `globalVar.tcl:180` |
| `uttTiming_bk` | 无控件 | 打开时整体复制 `uttTiming` | 备份数组 | — | `source_proc-setParam.tcl:2808` |

### 输入校验（源码原文行为）

**Tempo（`.uts.ebpm`，`:2821-2826`）** —— `-validate key -validatecommand {...}`：

```tcl
if {![isDouble %P] || ![string is integer %P]} {return 0}
if {%P <= 0} {return 0}
set uttTiming(tempoMSec) [expr 60000.0 / double(%P)]
return 1
```

- 只接受**正整数字符串**（`isDouble` 且 `string is integer`，且 >0）。
- 副作用：每敲一个合法键就写 `uttTiming(tempoMSec) = 60000.0 / tempo`，红色标签实时显示（Tcl double 格式，例如 100 → `600.0`）。
- 拒绝空串、负数、小数、含空格。
- 注意：校验器用的是 `%P`（编辑后的完整值），所以删到空也会被拒。

**Preceding Click Counts（`.uts.epc`，`:2832-2835`）** —— `-validate key -vcmd {...}`：

```tcl
if {![isDouble %P] || ![string is integer %P]} {return 0}
return 1
```

- 只要求整数；**不检查范围**，所以能输入 `-5` 或 `999`，直到按 OK/Apply 才由 `doUttTimingSettings` 拒绝。

## 按钮/回调

### `.uts.bwav`（`:2811-2818`）

`tk_getOpenFile -initialfile $uttTiming(clickWav) -title $t(uttTimingSettings,clickTitle) -defaultextension "wav" -filetypes { {{wav file} {.wav}} {{All Files} {*}} }`。
对话框标题 **"Click Sound Setting"**（中文：点击音设置；`proc-text.tcl:125`）。非空则 `set uttTiming(clickWav) $fn`。**不读文件、不试听、不 destroy**。

### `.uts.ctrl.ok`（`:2843-2846`）

```tcl
set ret [doUttTimingSettings]
if {$ret == 0} {destroy .uts}
```

- 调 `doUttTimingSettings`（`:2876-2908`），返回 0 才关窗；返回 1（次数越界）时**窗口保留**，并已弹过 messageBox。
- 不额外备份/回滚。

### `.uts.ctrl.cancel`（`:2847-2850`）

```tcl
array set uttTiming [array get uttTiming_bk]
destroy .uts
```

- **整体还原** `uttTiming`（包括 `clickWav`、`tempo`、`preCount`、`mix`、`clickSnd` 等所有键），再关窗。
- 不调用 `Redraw`、不重算 `tempoMSec`（备份里若没有该键，`array set` 不会删除现有 `uttTiming(tempoMSec)` —— 见备注 1）。

### `.uts.ctrl.apply`（`:2851`）

`doUttTimingSettings`，**不关窗**、不刷新备份。成功后再按 Cancel 会回到**打开窗口时**的备份（Apply 的结果不会成为新基准）。

### Escape / 标题栏 X（`:2806`）

只 `destroy .uts`，**不回滚**：所有实时写入的 `uttTiming(...)` 保持修改后的值（但 `clickSnd` 只有在成功 Apply/OK 时才按新参数重建）。这与 Cancel 行为不同。

### `doUttTimingSettings`（`:2876-2908`，被 OK/Apply 调用）

1. 若 `uttTiming(preCount) > 20`：`tk_messageBox -title $t(.confm.errTitle) -icon warning -message [eval format $t(doUttTimingSettings,errMsg)]`
   - 标题 **"Error"**（`proc-text.tcl:22`）；正文 **"Please set the click counts to 20 or less."**（中文：请把点击次数设为 20 或更少；`proc-text.tcl:134`）；返回 **1**。
2. 若 `uttTiming(preCount) < 0`：同上，正文 **"Please set the click counts to more than zero."**（中文：请把点击次数设为大于 0；`proc-text.tcl:135`）；返回 **1**。
3. `snack::sound oneClick` → `oneClick read $uttTiming(clickWav)` → 若非单声道 `convert -channels Mono`。
4. `beatLength = int($v(sampleRate) * 60.0 / $uttTiming(tempo))`（单位=sample，注释 `:2896`）。
5. `oneClick crop 0 [expr $beatLength - 1]`（把点击音裁成一拍）。
6. `uttTiming(clickSnd) read $uttTiming(clickWav)` → 非单声道则转 Mono → 同样 crop 到一拍。
7. 循环 `for {set i 0} {$i < $uttTiming(preCount)} {incr i}`：`uttTiming(clickSnd) concatenate oneClick`（拼接 preCount 次）。
8. 返回 **0**。

源码没有对 `clickWav` 不存在/读取失败做 catch；错误会走 Tcl 异常（**未指定** UI 表现）。

## 备注

1. **`tempoMSec` 的坑（重要）**：`globalVar.tcl:295` 定义的是 **`uttTimingMSec(tempo)`**（多了一个 `MSec`，是另一个数组），而窗口标签绑定的是 **`uttTiming(tempoMSec)`**。全源码只有 `:2824` 一处写 `uttTiming(tempoMSec)`。所以：
   - 首次打开窗口时红色数字标签**是空的**；
   - 只有用户改动 Tempo 输入框后才会出现数值；
   - 若用户从未改过 tempo，`doUttTimingSettings` 仍直接用 `uttTiming(tempo)` 算 `beatLength`，不受空标签影响。
   C# 重写时必须决定：是复刻“初始空白”，还是修掉这个 bug（属行为变更）。
2. `uttTiming_bk` 用 `array set` 覆盖式备份，**没有先 `unset`**；若上一次备份有本次 `uttTiming` 没有的键，Cancel 会把旧键复活。源码未处理。
3. `tempoMSec` 不在备份里（因为 `uttTiming` 原有键里通常没有），Cancel 只还原 `uttTiming_bk` 里存在的键 —— 若用户先改 tempo（生成了 `uttTiming(tempoMSec)`）再 Cancel，红色标签的数值**不会被清回空**。
4. `.uts` 是硬编码窗口名，非全局变量；复刻时可保留这个名字做重入判断。
5. 本窗口无 `wm resizable` → 与 `synTestWindow`/`setBPMWindow` 不同，**可以拉伸**；拉伸时 grid 无 weight，控件不会跟着变宽，只在右下留白（Tk 默认 anchor nw）。
6. 无 `wm protocol`/`transient`/`grab` → 非模态。
7. 无截图 → 像素尺寸**未指定**；scale 的默认 `-length 100` 是 Tk 库行为。
8. 文案表里 `mix` 一行很长（"Volume Balance between Voice and Click: "），它会成为 col0 的宽度基准，从而把 scale 推到较右的位置。

---

# Voice Data Type (genParamWizard)

## 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc genParamWizard {}`，无参数 | `source_proc-setParam.tcl:552-609` |
| 全局变量 | `global t v plugin gpWindow` | `source_proc-setParam.tcl:553` |
| toplevel 实际路径 | `.gpWindow` | `setParam.tcl:338` |
| WM 标题 | `$t(genParamWizard,title)` = **"Voice Data Type"** | `source_proc-setParam.tcl:557`；`proc-text.tcl:34` |
| 中文含义 | 语音数据类型 | — |
| `wm resizable` | **未指定** → Tk 默认 `1 1` | 全 proc 无 |
| `wm geometry` | **未指定** → WM 决定位置，尺寸=请求尺寸 | 全 proc 无 |
| `wm attributes` | `-topmost 1`（`:559`，注释“常に最前面に表示”） | 同左 |
| `wm protocol` | **未指定**（Tk 默认：X 直接 destroy） | 全 proc 无 |
| Escape | `bind $gpWindow <Escape> "destroy $gpWindow"` | `source_proc-setParam.tcl:558` |
| 模态 | **模态（应用内）**：`grab $gpWindow`（`:560`，等价 `grab set`，local grab）。无 `wm transient` | 同左 |
| 父 | `.` 的独立 toplevel；未声明 transient → 任务栏独立 | — |
| 重入保护 | `if [isExist $gpWindow] return`（存在则 raise+focus） | `source_proc-setParam.tcl:555` |
| 初始焦点 | `focus $f.bc`（Cancel 按钮） | `source_proc-setParam.tcl:594` |
| 打开入口 | 仅在 `makeRecListFromDir` 的 `tk_dialog` 中选第 3 个按钮（索引 2）时调用 | `source_proc-setParam.tcl:533-544` |
| 关闭时 grab | 未显式 `grab release`；窗口 destroy 时 Tk 自动释放 grab（Tk 库行为） | 全 proc 无 `grab release` |

源码上下文（`:533-544`）：打开保存目录且选择读取 `oto.ini` 时，弹 `tk_dialog .confm $t(.confm) $t(makeRecListFromDir,q) question 0 $t(.confm.r) $t(.confm.nr) $t(makeRecListFromDir,a)`；`switch $act` 的 `2` 分支才 `genParamWizard`。即：这是“不读取现有 oto.ini、改为自动生成”的入口。

## 控件树与布局

全部 **grid**，但**大部分 `grid` 调用没有写 `-row/-column`**，依赖 Tk 的相对放置默认规则（Tk 库行为）：

- 单个 `grid win`（该次调用只有它一个窗口）：`-column` 默认 0；`-row` 默认“当前已占最高行的下一行”；容器为空时即 (0,0)。
- 同一次 `grid` 调用里连续多个窗口：第一个之后的窗口放在同一行、前一窗口右侧的下一列。

因此实际落位为：

```
.gpWindow                                   toplevel
├─ .gpWindow.lq                            label   grid（无 row/col → (0,0)）-pady 5          [562,564]
└─ .gpWindow.f                             frame   grid（无 row/col → (1,0)）                   [563,565]
   ├─ .gpWindow.f.m                        menu    （不参与布局；tk_popup 弹出）                 [568]
   ├─ .gpWindow.f.ba0                      button  grid（无 row/col → (0,0)）-sticky nsew         [579,590]
   ├─ .gpWindow.f.ba2                      button  grid（下一次单窗口调用 → (1,0)）-sticky nsew  [583,591]
   ├─ .gpWindow.f.lap                      label   grid（下一次单窗口调用 → (2,0)）-sticky nsew  [576,592]
   └─ .gpWindow.f.bc                       button  grid（下一次单窗口调用 → (3,0)）-sticky nsew  [587,593]
```

注意：四个子控件是**四条独立的 `grid` 命令**（`:590-593`），每条只含一个窗口。按 Tk 8.6 `grid` 的“单窗口调用”默认规则：`-column` 默认 **0**（“just to the right of previous window specified on this call” —— 本次调用没有前一个，故为 0）；`-row` 默认 **“highest occupied row 的下一行”**。所以它们会**竖排**在 frame 的第 0、1、2、3 行、**同一列 0**，而不是横排。这是最容易误读的一处：源码没有写任何 `-row/-column`。

### 逐控件明细

| Tk 路径 | 类型 | 父 | 布局参数 | 文本 / 变量 | 字体·颜色·relief·state |
|---|---|---|---|---|---|
| `.gpWindow.lq` | label | `.gpWindow` | `grid` 无 row/col（→(0,0)），`-pady 5`（`:564`） | `$t(genParamWizard,q)` = **"Select the Type of Target Voice Data."**（中文：选择目标语音数据的类型。） | 未指定 |
| `.gpWindow.f` | frame | `.gpWindow` | `grid` 无 row/col（→(1,0)） | 容器 | 未指定 |
| `.gpWindow.f.m` | menu | `.gpWindow.f` | **不被 grid/pack**；仅由 `tk_popup` 弹出（`:577`） | 动态生成插件命令项（见下） | `-tearoff false`（`:568`） |
| `.gpWindow.f.lap` | label | `.gpWindow.f` | `grid`（→(2,0)）`-sticky nsew` | `$t(genParamWizard,ap)` = **"Auto estimation with plugin"**（中文：使用插件自动估计） | **`-relief raised`**、`-pady 3`（`:576`）；无 `-bd`（Tk 默认）；颜色/字体未指定 |
| `.gpWindow.f.ba0` | button | `.gpWindow.f` | `grid`（→(0,0)）`-sticky nsew` | `$t(genParamWizard,a0)` = **"CV  (Isolated Utterance) 1 (use auto-estimation of setParam)"**（中文：CV（单音发声）1（使用 setParam 的自动估计）；**"CV" 后有两个空格**） | 未指定 |
| `.gpWindow.f.ba2` | button | `.gpWindow.f` | `grid`（→(1,0)）`-sticky nsew` | `$t(genParamWizard,a2)` = **"VCV (Continuous Utterance)"**（中文：VCV（连续发声）） | 未指定 |
| `.gpWindow.f.bc` | button | `.gpWindow.f` | `grid`（→(3,0)）`-sticky nsew` | `$t(.confm.c)` = **"Cancel"**（中文：取消） | 未指定；有键盘焦点 |

`-sticky nsew` 让每个控件填满自己的单元格；四行同属列 0，列宽 = 四行中请求宽度最大者（`ba0` 文案最长），其余控件被拉伸到同宽，行高各自独立。

### 插件菜单 `.gpWindow.f.m`

`menu $f.m -tearoff false`（`:568`）→ `$f.m delete 0 end`（`:569`）→ 遍历 `for {set i 0} {$i < $plugin(N)} {incr i}`（`:570`）：

```tcl
if {$plugin($i,edit) == "all"} {
  set name $plugin($i,name)
  $f.m add command -label "$i: $name" -command "destroy $gpWindow; runPlugin $i 0"
}
```

- 只列 `plugin(i,edit) == "all"` 的插件；`single` / `region` 不列。
- 菜单项标签 = **`"<索引>: <插件名>"`**，索引从 0 开始、十进制。
- 点击 → 先 `destroy .gpWindow`，再 `runPlugin $i 0`（注意第 2 参 `undo=0`；Tools 菜单里同样的插件入口用的是 `runPlugin $i 1`，见 `source_proc-setParam.tcl:9953`）。
- 菜单内容在**打开向导时一次性生成**；之后插件列表变化不会更新已开菜单（窗口本身也通常立刻关闭）。
- 菜单**没有** `-postcommand`；`$f.m delete 0 end` 清空的是新建菜单，实际为空操作。

### 交互

- `bind $f.lap <Button-1> {tk_popup $gpWindow.f.m %X %Y}`（`:577`）：点标签在鼠标屏幕坐标弹出菜单。
- 标签不是 menubutton；只是带 `raised` 边框的 label，用于伪装成可点击按钮。
- 无 `<Return>` 绑定、无默认按钮（按 Enter 不触发任何动作）。

### 像素/尺寸要点

- `lq` 的 `-pady 5` 是唯一的显式间距；frame 内四个控件 **无 padx/pady** → 垂直排列时 0 px 间隙。
- 窗口宽度由 `ba0` 的长文案（约 57 字符）决定；`lq` 文案（37 字符）通常更短，不决定宽度。
- 无 `-width`、无 `wm geometry`、无截图 → 像素尺寸**未指定**。

## 默认值与数据

| 数据 | 控件 | 默认 | 说明 | 依据 |
|---|---|---|---|---|
| `plugin(N)` | 菜单项数量 | `0` | 没有插件时菜单为空，但 `.lap` 仍可点开空菜单 | `globalVar.tcl:103` |
| `plugin(i,name)` | 菜单标签后半 | 由 `readPlugin` 填充 | 未在本 proc 内定义 | `source_proc-setParam.tcl:5279-5350` |
| `plugin(i,edit)` | 过滤条件 | 默认 `"all"` | 只显示 `"all"` | `source_proc-setParam.tcl:5305` |
| 无输入控件 | — | — | 本窗口不绑定任何 `v(...)`/`genParam(...)` 变量，纯选择框 | 全 proc |

## 按钮/回调

| 控件 | 文案（英文 / 中文） | 行为（精确） |
|---|---|---|
| `.gpWindow.f.ba0` | "CV  (Isolated Utterance) 1 (use auto-estimation of setParam)" / CV（单音发声）1（使用 setParam 的自动估计） | `destroy $gpWindow` → `estimateParam 0`（`:579-582`）。不写任何变量；`estimateParam` 的 `undo` 参数被显式置 0。 |
| `.gpWindow.f.ba2` | "VCV (Continuous Utterance)" / VCV（连续发声） | `destroy $gpWindow` → `genParam 0`（`:583-586`）。不写任何变量；打开 VCV 生成窗口并传入 `undo=0`。 |
| `.gpWindow.f.bc` | "Cancel" / 取消 | `destroy $gpWindow`（`:587-589`）。不做任何估算、不改变量。 |
| `.gpWindow.f.lap` | "Auto estimation with plugin" / 使用插件自动估计 | **label 不是 button**：`<Button-1>` → `tk_popup .gpWindow.f.m %X %Y`（`:577`）。选菜单项后 → `destroy .gpWindow` → `runPlugin <i> 0`（`:573`）。 |
| Escape | — | `destroy .gpWindow`，不执行任何动作。 |
| 标题栏 X | — | Tk 默认 destroy，不执行任何动作。 |

- **没有** `grab release`：destroy 后 Tk 自动释放；若插件在 `destroy` 之后、`runPlugin` 之前弹自己的模态窗口，此时 grab 已随 destroy 释放（Tk 库行为）。
- 三个动作按钮都先 destroy 再执行后续 proc；若后续 proc 抛异常，向导已不可见。

## 备注

1. **`grid` 无坐标的落位**是本窗口的复刻难点：按 Tk 8.6 `grid` 手册，单窗口 `grid` 调用 `-column` 默认 0、`-row` 默认“最高已占行的下一行”，因此 `ba0/ba2/lap/bc` 是**竖排四行**，不是横排。源码没有写 `-row`，这一点只能按 Tk 语义还原；若旧版实机截图显示横排，则说明我对 Tk 默认规则的理解需以实测修正（本窗口无截图）。
2. 英文表里还存在 `t(genParamWizard,a1)` = "CV  (Isolated Utterance) 2 (use auto-estimation of 'lib-an')"（`proc-text.tcl:37`），但**只在被注释掉的 `tk_dialog` 代码里引用**（`:596-608`），当前 UI **不使用**。复刻时不应出现该按钮。
3. 被注释的旧实现是 `tk_dialog` 4 按钮（a0 / a1 / a2 / Cancel），可作为“曾经的分支”参考，但不是现行 UI。
4. `wm attributes -topmost 1` + `grab` 但没有 `wm transient`：窗口总在最前，且在应用内模态；任务栏仍会出现独立按钮。
5. 无 `wm resizable` → 可拉伸，但 grid 无 weight，拉大只在右下留白。
6. `focus $f.bc` 把初始焦点给 Cancel，而不是默认动作；按空格会取消。Tab 顺序按创建顺序：`lq`（label 不参与）→ `ba0` → `ba2` → `lap`（label）→ `bc`（Tk 默认遍历规则）。
7. 无截图 → 像素尺寸**未指定**。

---

# Generate oto.ini for VCV (genParam)

## 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc genParam {{undo 1}}`（可选参数 `undo`，默认 1） | `source_proc-setParam.tcl:3058-3249` |
| 全局变量 | `global v sv genWindow genParam t` | `source_proc-setParam.tcl:3059` |
| toplevel 实际路径 | `.genParam` | `setParam.tcl:334` |
| WM 标题 | `$t(genParam,title)` = **"Generate oto.ini for VCV"** | `source_proc-setParam.tcl:3063`；`proc-text.tcl:148` |
| 中文含义 | 为 VCV 生成 oto.ini | — |
| `wm resizable` | **未指定** → Tk 默认 `1 1` | 全 proc 无 |
| `wm geometry` | **未指定** | 全 proc 无 |
| `wm attributes` | **未指定**（无 topmost） | 全 proc 无 |
| `wm protocol` | **未指定**（Tk 默认：X 直接 destroy） | 全 proc 无 |
| Escape | `bind $genWindow <Escape> "destroy $genWindow"` | `source_proc-setParam.tcl:3064` |
| 模态 | **非模态**：无 grab、无 transient | 全 proc 无 |
| 父 | `.` 的独立 toplevel | — |
| 重入保护 | `if [isExist $genWindow] return`（存在则 raise+focus） | `source_proc-setParam.tcl:3061` |
| 初始焦点 | 末尾 `raise $focusWidget` + `focus $focusWidget`，`focusWidget = .genParam.f(7).bc`（Cancel） | `source_proc-setParam.tcl:3234,3247-3248` |
| 打开入口 | ① Tools ▸ Parameter Automatic Estimation ▸ `$t(tool,auto,genParam)` = "VCV (Continuous Utterances)"（`:9928`，`genParam` 无参 → undo=1）；② 向导选 VCV（`genParam 0`，`:585`） | 同左 |
| 备份 | **无**：所有输入实时写 `genParam(...)`，Escape/Cancel 不回滚 | 全 proc 无备份数组 |

`proc` 的 `undo` 参数只影响“点生成后是否压 undo 栈”，不影响窗口布局。

> 范围说明：任务给的 `3058-4098` 中，`3058-3249` 是 `genParam` 窗口本体；`3250-4098` 是 `changeStateAutoAdjustRen`、`selectAliasRecList`、`initGenParam`、`initGenParam2`、`autoAdjustRen`、`doGenParam`、`autoAdjustRen2`、`getMorae` 等辅助 proc。本文只在它们**直接决定窗口控件/按钮行为**时引用，不把算法细节混进 UI 规格。

## 控件树与布局

顶层 **grid 2 列 × 6 行**，由 8 个容器（f(0)..f(7)）构成。所有容器/控件均为 Tk 默认字体、默认颜色；`labelframe` 一律 `-relief groove -padx 5 -pady 5`，两个纯 frame 为 `-padx 5 -pady 0`。

### 顶层放置（`:3237-3245`）

```tcl
set rowNum 5
for {set i 0} {$i < $rowNum} {incr i} {
  grid $f($i) -row $i -column 0 -sticky nsew
}
grid $f(5) -row 0 -column 1 -rowspan 5    -sticky nsew -rowspan 3
grid $f(6) -row 3 -column 1 -rowspan 5    -sticky nsew -rowspan 2
grid $f(7) -row 5 -column 0 -columnspan 2 -sticky nse
```

实际网格：

| 容器 | row | column | rowspan / columnspan | sticky |
|---|---|---|---|---|
| `f(0)` 初始设置 | 0 | 0 | 1 列 | nsew |
| `f(1)` 两个初始化按钮 | 1 | 0 | 1 列 | nsew |
| `f(2)` msec 参数 | 2 | 0 | 1 列 | nsew |
| `f(3)` 自动校正 1 | 3 | 0 | 1 列 | nsew |
| `f(4)` 自动校正 2 | 4 | 0 | 1 列 | nsew |
| `f(5)` 别名设置 | 0 | 1 | **rowspan 3**（源码写了两次，见备注 1） | nsew |
| `f(6)` 下划线设置 | 3 | 1 | **rowspan 2**（同样写了两次） | nsew |
| `f(7)` 生成/Cancel | 5 | 0 | columnspan 2 | nse |

所有列/行 weight 均为 0（无 `grid rowconfigure/columnconfigure`）→ 窗口尺寸=请求尺寸，拉大只在右下留白。

### 总树

```
.genParam                                         toplevel
├─ .genParam.f(0)                                 labelframe  groove, padx5, pady5（无标题）
│  ├─ .f(0).lB      label       grid row0 col0 -sticky nse
│  ├─ .f(0).eB      entry       grid row0 col1 -sticky nse
│  ├─ .f(0).lBU     label       grid row0 col2 -columnspan 2 -sticky nsw
│  ├─ .f(0).lS      label       grid row1 col0 -sticky nse
│  ├─ .f(0).eS      entry       grid row1 col1 -sticky nse
│  ├─ .f(0).lSU     label       grid row1 col2 -sticky nsw
│  └─ .f(0).mSU     optionMenu  grid row1 col3 -sticky nsw
├─ .genParam.f(1)                                 frame  padx5, pady0
│  ├─ .f(1).arrow1  label       grid row0 col0 -sticky nsew
│  ├─ .f(1).bInit   button      grid row1 col0 -sticky nsew
│  ├─ .f(1).bInit2  button      grid row1 col1 -sticky nsew
│  ├─ .f(1).arrow2  label       grid row2 col0 -sticky nsew
│  └─ .f(1).arrow3  label       grid row2 col1 -sticky nsew
├─ .genParam.f(2)                                 labelframe  groove, padx5, pady5（无标题）
│  ├─ .f(2).lO/.eO/.lOU   label/entry/label   grid row0 col0/1/2
│  ├─ .f(2).lP/.eP/.lPU   label/entry/label   grid row1 col0/1/2
│  ├─ .f(2).lC/.eC/.lCU   label/entry/label   grid row2 col0/1/2
│  └─ .f(2).lE/.eE/.lEU   label/entry/label   grid row3 col0/1/2
├─ .genParam.f(3)                                 labelframe  groove, padx5, pady5
│  │  labelwidget = .genParam.lfcb3（checkbutton，见下）
│  ├─ .f(3).lv/.ev/.lvu   label/entry/label   grid row0 col0/1/2
│  ├─ .f(3).ls/.es/.lsu   label/entry/label   grid row1 col0/1/2
│  └─ .f(3).lb            label               grid row2 col0 -columnspan 3
├─ .genParam.f(4)                                 labelframe  groove, padx5, pady5
│  │  labelwidget = .genParam.lfcb4
│  ├─ .f(4).lv/.ev        label/entry         grid row0 col0 / col1-2
│  └─ .f(4).lm/.em        label/entry         grid row1 col0 / col1-2
├─ .genParam.lfcb3        checkbutton（作为 f(3) 的 labelwidget，路径在 .genParam 下）
├─ .genParam.lfcb4        checkbutton（作为 f(4) 的 labelwidget）
├─ .genParam.f(5)                                 labelframe  text=t(genParam,alias)="Alias Setting"
│  ├─ .f(5).ls/.es        label/entry         grid row0 col0/1
│  ├─ .f(5).lt             label               grid row1 col0 -columnspan 2
│  ├─ .f(5).frm            frame               grid row2 col0 -columnspan 2
│  │  ├─ .frm.rm1          radiobutton         grid row0 col0
│  │  └─ .frm.rm2          radiobutton         grid row0 col1
│  ├─ .f(5).ll/.e          label/entry         grid row3 col0/1
│  ├─ .f(5).lr             label               grid row4 col0 -columnspan 2
│  └─ .f(5).f              frame               grid row5 col0 -columnspan 2
│     ├─ .f.el             entry               grid row0 col0 -sticky nsew
│     ├─ .f.bs             button              grid row0 col1 -sticky nse
│     └─ .f.br             button              grid row0 col2 -sticky nse
├─ .genParam.f(6)                                 labelframe  text=t(genParam,uscore)="Setting for the underscore within file name"
│  ├─ .f(6).r0             radiobutton         grid row0 col0 -sticky nsw
│  ├─ .f(6).r1             radiobutton         grid row1 col0 -sticky nsw
│  └─ .f(6).r2             radiobutton         grid row2 col0 -sticky nsw
└─ .genParam.f(7)                                 frame  padx5, pady0
   ├─ .f(7).bs             button              grid row0 col0 -sticky nsew
   └─ .f(7).bc             button              grid row0 col1 -sticky nsew
```

> 树里把 `.genParam.f(0)....` 简写成 `.f(0)....` 仅为缩进可读；实际完整路径都带 `.genParam.` 前缀，且含**圆括号**（Tk 允许窗口名含括号）。

### 逐控件明细

#### f(0)：初始设置 labelframe（`:3070-3088`）

| 路径 | 类型 | 布局 | 文本 / 变量 | 字体/颜色/relief/state |
|---|---|---|---|---|
| `.genParam.f(0)` | labelframe | grid row0 col0 sticky nsew | 无标题文本 | `-relief groove -padx 5 -pady 5`（`:3070`）；bd 未指定（Tk 默认 2） |
| `.f(0).lB` | label | row0 col0 sticky nse | `$t(genParam,tempo)` = **"Recording Tempo: "**（中文：录音速度：；末尾 1 空格） | 未指定 |
| `.f(0).eB` | entry | row0 col1 sticky nse | `-textvar genParam(bpm)`；`-wi 10`；`-validate key -vcmd {isDouble %P}`（`:3073`） | 未指定；normal |
| `.f(0).lBU` | label | row0 col2 **columnspan 2** sticky nsw | `$t(genParam,bpm)` = **"Unit: bpm"**（中文：单位：bpm） | 未指定 |
| `.f(0).lS` | label | row1 col0 sticky nse | `$t(genParam,S)` = **"Utterance Start: "**（中文：发声开始：；末尾 1 空格） | 未指定 |
| `.f(0).eS` | entry | row1 col1 sticky nse | `-textvar genParam(S)`；`-wi 10`；`-validate key -vcmd {isDouble %P}`（`:3077`） | 未指定；normal |
| `.f(0).lSU` | label | row1 col2 sticky nsw | `$t(genParam,unit)` = **"Unit: "**（中文：单位：；末尾 1 空格） | 未指定 |
| `.f(0).mSU` | optionMenu | row1 col3 sticky nsw | `tk_optionMenu ... genParam(SU) msec $t(genParam,haku)`（`:3079`）；菜单项 **"msec"**（字面量，非文案表）和 **"beat"**（`$t(genParam,haku)`） | 内部样式 Tk 默认；normal |

注意 `lBU` 的 `-columnspan 2` 会覆盖 col2–col3，而 `.mSU` 又在 row1 col3；grid 允许跨列与后续列共存。

#### f(1)：初始化按钮 frame（`:3091-3103`）

| 路径 | 类型 | 布局 | 文本 / 变量 | 备注 |
|---|---|---|---|---|
| `.genParam.f(1)` | frame | grid row1 col0 sticky nsew | — | `-padx 5 -pady 0`（`:3091`） |
| `.f(1).arrow1` | label | row0 col0 sticky nsew | `$t(genParam,darrow)` = **"VV VV"**（字面量装饰箭头，中文无实义） | 位于左按钮上方 |
| `.f(1).bInit` | button | row1 col0 sticky nsew | `$t(genParam,bInit)` = **"Initialise according to Recording Tempo"**（中文：按录音速度初始化） | 命令 `initGenParam` |
| `.f(1).bInit2` | button | row1 col1 sticky nsew | `$t(genParam,bInit2)` = **"Get the currently displayed setting"**（中文：获取当前显示的设置） | 命令 `initGenParam2` |
| `.f(1).arrow2` | label | row2 col0 sticky nsew | `$t(genParam,darrow)` = **"VV VV"** | 位于左按钮正下方 |
| `.f(1).arrow3` | label | row2 col1 sticky nsew | `$t(genParam,darrow)` = **"VV VV"** | 位于右按钮正下方 |

布局意图（源码写法）：左列 `arrow1 → bInit → arrow2`，右列只有 `bInit2 → arrow3`，是“从上面的设置指向下面参数”的视觉箭头。

#### f(2)：msec 单位参数 labelframe（`:3106-3135`）

统一结构：每行 `label`（col0，sticky **nse**）+ `entry`（col1，sticky **nse**）+ `label`（col2，sticky **nse**）。四条 entry 均为 `-wi 10 -validate key -vcmd {isDouble %P}`。

| 路径 | 文本 / 变量 | 中文 |
|---|---|---|
| `.f(2).lO` / `.eO` / `.lOU` | `$t(genParam,O)` = **"Overlap: "** / `genParam(O)` / `$t(genParam,msec)` = **"Unit: msec"** | 重叠： / 单位：毫秒 |
| `.f(2).lP` / `.eP` / `.lPU` | `$t(genParam,P)` = **"Pre-utterance: "** / `genParam(P)` / `$t(genParam,msec)` = **"Unit: msec"** | 先行发声： / 单位：毫秒 |
| `.f(2).lC` / `.eC` / `.lCU` | `$t(genParam,C)` = **"Consonant: "** / `genParam(C)` / `$t(genParam,msec)` = **"Unit: msec"** | 辅音： / 单位：毫秒 |
| `.f(2).lE` / `.eE` / `.lEU` | `$t(genParam,E)` = **"Right Blank: "** / `genParam(E)` / `$t(genParam,msec)` = **"Unit: msec"** | 右侧空白： / 单位：毫秒 |

行号：`grid` 在 `:3123-3134`，四行的 `-row` 依次 0..3。

#### f(3)：自动校正 1（基于功率）labelframe（`:3138-3156`）

| 路径 | 类型 | 布局 | 文本 / 变量 | 备注 |
|---|---|---|---|---|
| `.genParam.lfcb3` | checkbutton | **不单独 grid**，作为 f(3) 的 `-labelwidget` | `-variable genParam(autoAdjustRen) -text $t(genParam,autoAdjustRen)` = **"Use Parameter Auto Correction 1 (based on power)"**（中文：使用参数自动校正 1（基于功率）） | `-command "changeStateAutoAdjustRen $f(3)"`（`:3140`）；父是 `.genParam` |
| `.genParam.f(3)` | labelframe | grid row3 col0 sticky nsew | 标题由上面的 checkbutton 充当 | `groove, padx5, pady5, -labelwidget`（`:3139`） |
| `.f(3).lv` | label | row0 col0 sticky nse | `$t(genParam,vLow)` = **"Power Hollow before Pre-Utterance: "**（中文：先行发声前的功率凹陷：；末尾 1 空格） | — |
| `.f(3).ev` | entry | row0 col1 sticky nse | `-textvar genParam(vLow)`；`-wi 10`；`validate key` + `isDouble` | 受 checkbox 控制 state |
| `.f(3).lvu` | label | row0 col2 sticky nsw | `$t(genParam,db)` = **"unit: dB"**（中文：单位：dB；**小写 u**） | — |
| `.f(3).ls` | label | row1 col0 sticky nse | `$t(genParam,sRange)` = **"Search Range for Pre-Utterance: "**（中文：先行发声搜索范围：；末尾 1 空格） | — |
| `.f(3).es` | entry | row1 col1 sticky nse | `-textvar genParam(sRange)`；`-wi 10`；`validate key` + `isDouble` | 受 checkbox 控制 state |
| `.f(3).lsu` | label | row1 col2 sticky nsw | `$t(genParam,msec)` = **"Unit: msec"** | — |
| `.f(3).lb` | label | row2 col0 **columnspan 3** sticky nsw | `$t(genParam,f0pow)` = **"* F0 and other power related parameters are also used."**（中文：* 也会使用 F0 等与功率相关的参数。） | — |

**state 初始化差异**：`changeStateAutoAdjustRen` **没有在创建时调用**（对比 f(4) 的 `changeStateAutoAdjustRen2` 在 `:3166` 被调用）。默认 `genParam(autoAdjustRen)=1`，所以 ev/es 默认 normal；但若打开前被 init 文件改成 0，打开瞬间仍显示 normal，直到用户点一次 checkbox 才变 disabled。

#### f(4)：自动校正 2（基于 MFCC）labelframe（`:3159-3172`）

| 路径 | 类型 | 布局 | 文本 / 变量 | 备注 |
|---|---|---|---|---|
| `.genParam.lfcb4` | checkbutton | 作为 f(4) 的 `-labelwidget` | `-variable genParam(autoAdjustRen2) -text $t(genParam,autoAdjustRen2)` = **"Use Parameter Auto Correction 2 (based on MFCC, takes long time)"**（中文：使用参数自动校正 2（基于 MFCC，耗时较长）） | `-command "changeStateAutoAdjustRen2 $f(4)"`（`:3161`） |
| `.genParam.f(4)` | labelframe | grid row4 col0 sticky nsew | 标题由 checkbutton 充当 | `groove, padx5, pady5, -labelwidget`（`:3160`） |
| `.f(4).lv` | label | row0 col0 sticky nse | `$t(genParam,autoAdjustRen2Opt)` = **"Option"**（中文：选项） | — |
| `.f(4).ev` | entry | row0 col1 **columnspan 2** sticky **nsew** | `-textvar genParam(autoAdjustRen2Opt)`；`-wi 35`；**无 validate** | 初始 disabled（`:3166` 调用 changeState） |
| `.f(4).lm` | label | row1 col0 sticky nse | `$t(genParam,autoAdjustRen2Pattern)` = **"Target Morae"**（中文：目标音拍） | — |
| `.f(4).em` | entry | row1 col1 **columnspan 2** sticky **nsew** | `-textvar genParam(autoAdjustRen2Pattern)`；`-wi 35`；无 validate | 初始 disabled |

#### f(5)：别名设置 labelframe（`:3175-3205`）

标题 `$t(genParam,alias)` = **"Alias Setting"**（中文：别名设置），`groove, padx5, pady5`。

| 路径 | 类型 | 布局 | 文本 / 变量 | 备注 |
|---|---|---|---|---|
| `.f(5).ls` | label | row0 col0 sticky nse | `$t(genParam,suffix)` = **"Suffix:"**（中文：后缀：） | — |
| `.f(5).es` | entry | row0 col1 sticky nse | `-textvar genParam(suffix)`；`-wi 10`；**无 validate** | 自由文本 |
| `.f(5).lt` | label | row1 col0 **columnspan 2** sticky nsw | `$t(genParam,aliasMax)` = **"* Append Serial Numbers to Identify Duplicate Aliases?"**（中文：* 是否追加序号以区分重复别名？） | — |
| `.f(5).frm` | frame | row2 col0 **columnspan 2** sticky nse | 容器 | — |
| `.f(5).frm.rm1` | radiobutton | row0 col0 sticky nse | `-variable genParam(useAliasMax) -value 0 -text $t(genParam,aliasMaxNo)` = **"No (Aliases Remain Duplicate.)"**（中文：否（别名保持重复。）） | — |
| `.f(5).frm.rm2` | radiobutton | row0 col1 sticky nsw | `-value 1 -text $t(genParam,aliasMaxYes)` = **"Yes (Append Serial Numbers.)"**（中文：是（追加序号。）） | — |
| `.f(5).ll` | label | row3 col0 sticky nse | `$t(genParam,aliasMaxNum)` = **"Maximum of Serial Number (0=Unlimited)"**（中文：序号最大值（0=无限）） | — |
| `.f(5).e` | entry | row3 col1 sticky nse | `-textvar genParam(aliasMax)`；`-wi 10`；`validate key` + `isDouble` | — |
| `.f(5).lr` | label | row4 col0 **columnspan 2** sticky nsw | `$t(genParam,aliasRecList)` = **"Repetition Alias Priority List (reclist or oto.ini): "**（中文：重复别名优先级列表（reclist 或 oto.ini）：；末尾 1 空格） | — |
| `.f(5).f` | frame | row5 col0 **columnspan 2** sticky nse | 容器 | — |
| `.f(5).f.el` | entry | row0 col0 sticky nsew | `-textvar genParam(aliasRecList)`；`-wi 28`；无 validate | 显示完整路径 |
| `.f(5).f.bs` | button | row0 col1 sticky nse | `$t(genParam,aliasSelect)` = **"Select"**（中文：选择） | 命令 `selectAliasRecList` |
| `.f(5).f.br` | button | row0 col2 sticky nse | `$t(genParam,aliasReset)` = **"Reset"**（中文：重置） | 命令 `{ set genParam(aliasRecList) "" }` |

#### f(6)：下划线设置 labelframe（`:3208-3215`）

标题 `$t(genParam,uscore)` = **"Setting for the underscore within file name"**（中文：文件名中下划线的处理设置），`groove, padx5, pady5`。

| 路径 | 类型 | 布局 | 文本 / 变量 |
|---|---|---|---|
| `.f(6).r0` | radiobutton | row0 col0 sticky nsw | `-variable genParam(underScoreMode) -value 0 -text $t(genParam,uscoreIgnore)` = **"Ignore"**（中文：忽略） |
| `.f(6).r1` | radiobutton | row1 col0 sticky nsw | `-value 1 -text $t(genParam,uscoreRest)` = **"Consider as Rest"**（中文：视为休止） |
| `.f(6).r2` | radiobutton | row2 col0 sticky nsw | `-value 2 -text $t(genParam,uscoreDelimiter)` = **"Consider as Delimiter"**（中文：视为分隔符） |

#### f(7)：执行按钮 frame（`:3218-3234`）

| 路径 | 类型 | 布局 | 文本 | 命令 |
|---|---|---|---|---|
| `.genParam.f(7)` | frame | grid row5 col0 columnspan2 sticky nse | — | `-padx 5 -pady 0`（`:3218`） |
| `.f(7).bs` | button | row0 col0 sticky nsew | `$t(genParam,do)` = **"Generate Params"**（中文：生成参数） | 见“按钮/回调”；分 `$sv(appname)=="OREMO"` 两支 |
| `.f(7).bc` | button | row0 col1 sticky nsew | `$t(.confm.c)` = **"Cancel"**（中文：取消） | `destroy $genWindow` |

`set focusWidget $f(7).bc`（`:3234`），末尾 `raise` + `focus`。

### 像素/尺寸要点

- 外层 labelframe 都有 5 px 内边距；内部 grid **全部没有 padx/pady** → 单元格 0 间距，`labelframe` 的 5 px 就是唯一留白。
- `f(3)/f(4)` 的 `labelwidget` 是 checkbutton：`labelframe` 的标题区高度由 checkbutton 决定，勾选框位于边框上。
- 右列 `f(5)`（别名）最宽：`lr` 文案约 56 字符 + 28 字符 entry，远宽于左列，故窗口宽度基本由别名框决定。
- `f(0).eB` 等 entry 宽 10 字符；`f(4).ev/em` 宽 35 字符；`f(5).e` 宽 10；`f(5).f.el` 宽 28。
- 窗口无 `wm geometry`、无截图 → 最终像素尺寸**未指定**。

## 默认值与数据

初值来自 `globalVar.tcl:302-325`（数组 `genParam`，`array unset genParam` 后逐项设置）；若保存目录存在 `setParam-init.tcl`，`makeRecListFromDir` 会先 `doReadInitFile` 覆盖（不在本 proc 内）。

| 变量 | 控件 | 默认值 | 单位 / 范围 | 验证 / 说明 | 依据 |
|---|---|---|---|---|---|
| `genParam(bpm)` | `f(0).eB` | `100` | BPM；范围未指定（`initGenParam` 会除以它，0 会出错） | `isDouble`，key 校验 | `globalVar.tcl:302` |
| `genParam(bpmU)` | 无控件 | `bpm` | — | **全源码未被读取**（死变量） | `globalVar.tcl:303` |
| `genParam(S)` | `f(0).eS` | `0` | msec 或 beat（由 SU 决定） | `isDouble` | `globalVar.tcl:304` |
| `genParam(SU)` | `f(0).mSU` | `msec` | 枚举：`msec` / `beat` | 由 optionMenu 限定 | `globalVar.tcl:305` |
| `genParam(O)` | `f(2).eO` | `0` | msec；范围未指定 | `isDouble` | `globalVar.tcl:306` |
| `genParam(OU)` | 无控件 | `msec` | — | **未被读取**（死变量） | `globalVar.tcl:307` |
| `genParam(P)` | `f(2).eP` | `0` | msec | `isDouble` | `globalVar.tcl:308` |
| `genParam(PU)` | 无控件 | `msec` | — | 死变量 | `globalVar.tcl:309` |
| `genParam(C)` | `f(2).eC` | `0` | msec | `isDouble` | `globalVar.tcl:310` |
| `genParam(CU)` | 无控件 | `msec` | — | 死变量 | `globalVar.tcl:311` |
| `genParam(E)` | `f(2).eE` | `0` | msec；通常为负（右侧空白） | `isDouble`；允许负值 | `globalVar.tcl:312` |
| `genParam(EU)` | 无控件 | `msec` | — | 死变量 | `globalVar.tcl:313` |
| `genParam(autoAdjustRen)` | `lfcb3` | `1`（勾选） | 0/1 布尔 | checkbox 变量 | `globalVar.tcl:314` |
| `genParam(vLow)` | `f(3).ev` | `5` | dB；范围未指定 | `isDouble` | `globalVar.tcl:315` |
| `genParam(sRange)` | `f(3).es` | `300` | msec | `isDouble` | `globalVar.tcl:316` |
| `genParam(avePPrev)` | 无控件 | `0` | 运行时中间值 | 运行 doGenParam 时重置 | `globalVar.tcl:317` |
| `genParam(autoAdjustRen2)` | `lfcb4` | `0`（未勾选） | 0/1 | 勾选后 ev/em 才可用 | `globalVar.tcl:318` |
| `genParam(autoAdjustRen2Opt)` | `f(4).ev` | `"-s1 200 -s2 10 -l 2048 -p 128 -m 30 -t 1.0 -d tools"` | 命令行字符串 | 无 validate | `globalVar.tcl:319` |
| `genParam(autoAdjustRen2Pattern)` | `f(4).em` | `"あ い う え お ん"`（日文，空格分隔） | モーラ列表 | 无 validate；**英文表未翻译** | `globalVar.tcl:320` |
| `genParam(suffix)` | `f(5).es` | `""` | 字符串 | 无 validate | `globalVar.tcl:321` |
| `genParam(useAliasMax)` | `frm.rm1/rm2` | `0` | 0=不追加序号，1=追加 | radio | `globalVar.tcl:322` |
| `genParam(aliasMax)` | `f(5).e` | `0` | 0=无限；范围未指定 | `isDouble` 但语义是整数 | `globalVar.tcl:323` |
| `genParam(aliasRecList)` | `f(5).f.el` | `""` | 文件路径 | 无 validate | `globalVar.tcl:324` |
| `genParam(underScoreMode)` | `f(6).r0/r1/r2` | `0` | 0=忽略，1=休止，2=分隔符 | radio | `globalVar.tcl:325` |

补充：
- `isDouble` 拒绝空串与含空格字符串（`:5701-5707`）；因此所有 `-validate key` 的 entry 都**无法被用户清空**。
- 所有数值字段都**没有上下限校验**（除 `autoAdjustRen2` 的 checkbox 状态）；`bpm=0` 只会在点 `Initialise according to Recording Tempo` 或生成时触发除零错误。
- `genParam(bpmU/OU/PU/CU/EU)` 在 `source_proc-setParam.tcl` 中**没有任何读取点**，属于历史遗留变量。

## 按钮/回调

### `.f(1).bInit` → `initGenParam`（`:3303-3314`）

```tcl
set mspb [expr 60000.0 / $genParam(bpm)]   ;# 1拍[msec]
set genParam(O) [cut3 [expr $mspb / 6.0]]
set genParam(P) [cut3 [expr $mspb / 2.0]]
set genParam(C) [cut3 [expr $mspb * 3.0 / 4.0]]
set genParam(E) [cut3 [expr - ($mspb + $genParam(O))]]
set genParam(sRange) $genParam(P)
```

- 写回 `O/P/C/E/sRange`；**不改 bpm、不改 S**。
- `cut3` = 截断到小数点后 3 位（`:8307-8309`，`int(val*1000)/1000.0`）。
- 例：bpm=100 → mspb=600 → O=100、P=300、C=450、E=−700、sRange=300。
- bpm 为 0 或非数 → Tcl 除零/类型错误，源码无保护（**未指定** UI 表现）。

### `.f(1).bInit2` → `initGenParam2`（`:3319-3337`）

- 从**当前选中行** `paramU($v(listSeq),2..5)` 取 O/P/C/E，键不存在则取 0。
- 写回 `genParam(O/P/C/E)`，并 `genParam(sRange) = P`。
- **不改 S、不改 bpm**；不改 `v(listSeq)`。

### `.genParam.lfcb3`（`:3138-3140`）

- 勾选状态写 `genParam(autoAdjustRen)`。
- `-command "changeStateAutoAdjustRen $f(3)"` → `changeStateAutoAdjustRen`（`:3254-3263`）：
  - 真：`$w.ev configure -state normal`、`$w.es configure -state normal`；
  - 假：两者 `-state disabled`。
- 创建时**未调用**该 proc（见备注）。

### `.genParam.lfcb4`（`:3159-3166`）

- 勾选写 `genParam(autoAdjustRen2)`；`-command changeStateAutoAdjustRen2 $f(4)`。
- `changeStateAutoAdjustRen2`（`:3268-3277`）控制 `$w.ev` / `$w.em` 的 normal/disabled。
- **创建时立即调用一次**（`:3166`），所以默认 `0` 时两个 entry 打开即为 disabled。

### `.f(5).f.bs` → `selectAliasRecList`（`:3282-3298`）

```tcl
if {$genParam(aliasRecList) != ""} { set dir [file dirname $genParam(aliasRecList)] }
else { set dir $v(saveDir) }
set fn [tk_getOpenFile -initialfile $genParam(aliasRecList) -initialdir $dir \
  -title $t(genParam,aliasReclistTitle) -defaultextension {ini txt} \
  -filetypes { {{Related file} {.ini .txt}} {{Txt file} {.txt}} {{Ini file} {.ini}} {{All Files} {*}} }]
if {$fn != ""} { set genParam(aliasRecList) $fn }
raise $genWindow
```

- 标题 **"Open the Repetition Alias Priority List"**（中文：打开重复别名优先级列表；`proc-text.tcl:178`）。
- 非空则写回路径；取消不改。
- 末尾 `raise $genWindow`（把生成窗重新提到最前），**无 grab**。
- `-defaultextension {ini txt}` 是一个 Tcl 列表（不是 `.ini` 单值），实际效果由 Tk 处理（Tk 库行为）。

### `.f(5).f.br`（`:3192`）

`set genParam(aliasRecList) ""` —— 只清变量，entry 因 `-textvar` 立即变空；不弹确认、不删文件。

### `.f(7).bs` “Generate Params”（`:3220-3229`）

分两支，**都在点击后先 destroy 窗口**：

```tcl
if {$sv(appname) == "OREMO"} {
  button ... -command {
    destroy $genWindow
    doGenParamForOREMO
    set v(paramFile) "$v(saveDir)/oto.ini"
    saveParamFile
  }
} else {
  button ... -command "destroy $genWindow; doGenParam $undo"
}
```

- 正常 setParam（`sv(appname)="setParam"`，`setParam.tcl:127`）：`destroy .genParam` → `doGenParam $undo`（`undo` 为 proc 参数，菜单入口默认 1、向导入口为 0）。
- OREMO 分支：`destroy` → `doGenParamForOREMO` → 设 `v(paramFile)` → `saveParamFile`。
- **源码事实**：`doGenParamForOREMO` 在本次提供的全部 `.tcl` 源文件中**只有调用、没有定义**（唯一出现处 `source_proc-setParam.tcl:3223`）。在英文版（`sv(appname)=setParam`）此分支不会执行；若在 OREMO 版点它会报 `invalid command name`（**源码缺失，未指定其行为**）。

### `.f(7).bc` / Escape / 标题栏 X

- `.bc`：`destroy $genWindow`（`:3230`）。
- Escape：`destroy $genWindow`（`:3064`）。
- 标题栏 X：Tk 默认 destroy。
- **三者都不回滚 `genParam(...)`**：输入是实时绑定的，已改的值会保留；下次打开继续显示。

### 生成按钮实际调用的 `doGenParam`（`:3567-3706`）

`doGenParam` 不在窗口内，但它是本窗口主按钮的唯一实际工作体，逐点记录如下：

1. `initProgressWindow`（`:3576`）→ 创建 `.progress` toplevel：标题默认 **"now processing..."**、`ttk::progressbar -length 200`、非 Darwin 平台 `wm attributes -toolwindow 1 -topmost 1` + `grab set`（`source_proc-setParam.tcl:6391-6424`）。因此**生成期间会出现一个带 grab 的进度窗**。
2. `if $undo { pushUndo all "" $t(tool,auto,genParam) }`（`:3577-3579`）；undo 标签 = **"VCV (Continuous Utterances)"**（`setParam-text.tcl:80`）。
3. `initParamS`、`initParamU 1`（清空并重建参数数组）；`snack::sound sWork`。
4. `mspb = 60000.0 / genParam(bpm)`；`Sstart`：`SU=="msec"` → `genParam(S)`，否则 `genParam(S)*mspb`（`:3585-3593`）。
5. 若 `genParam(aliasRecList)` 文件存在 → `sortRecList`（按优先级列表重排 `v(recList)`，`:3596-3598`）。
6. 遍历 `v(recList)` 每个 wav：
   - `fid`、`S=Sstart`、`getMorae [string trimleft $fid "_"]`、`genParam(avePPrev)=0`。
   - 每个モーラ：`"_"` 时只 `S += mspb` 并跳过；否则 `getRenAlias` 生成别名，`suffix` 非空则拼接；若 `useAliasMax` 且重复，按 `aliasMax`（0=无限）追加序号，超限则 `S += mspb` 跳过；`autoAdjustRen` 时 `autoAdjustRen $fid $Psec $range` 求校正并加回 S；写入 `paramU(row,0/6/1/4/5/3/2/7/R)`；`setSto0`；`S += mspb`；wav 存在则 `paramU2paramS`。
   - 若文件名不含任何假名（`llength $morae <= 0`）：仍追加一行空别名、S/O/P/C/E=0 的条目（`:3671-3682`）。
   - 若 `autoAdjustRen2` 且有条目：`autoAdjustRen2` 对该 wav 的所有行做 MFCC 校正（`:3684-3687`）。
   - 进度：`updateProgressWindow 100*seq/N "(seq / N) (remain: ... sec)"`（`:3689-3690`）。
7. 结束：`deleteProgressWindow`（释放 grab + destroy）、`resetDisplay`、若 `.entpwindow` 存在则 `configure -rows $paramUsize` + `setCellSelection`、`v(paramChanged)=1`、`paramU(size_1)=paramUsize-1`、`v(msg)=t(doGenParam,doneMsg)`、若 undo 则 `pushUndo agn`（`:3693-3705`）。
8. `t(doGenParam,doneMsg)` = **"Loaded \$v(paramFile)"**（`proc-text.tcl:187`）——原文含一个 `$`，经 `eval format` 后显示的是 `Loaded <v(paramFile) 的值>`（源码用 `eval`，不是标准格式化）。
9. **`doGenParam` 自身不保存 oto.ini**（正常分支）：保存需用户另行执行保存；只有 OREMO 分支在调用后 `saveParamFile`。

## 备注

1. **`-rowspan` 重复指定**：`f(5)` 写作 `-rowspan 5 ... -rowspan 3`，`f(6)` 写作 `-rowspan 5 ... -rowspan 2`（`:3243-3244`）。Tk 的选项解析按出现顺序覆盖，最终生效的是 **3** 和 **2**（Tk 库行为）。复刻按最终值：f(5) 占 row0–2，f(6) 占 row3–4。
2. `.f(5).f` 的路径与数组变量 `$f(5)` 只差一个点：labelframe 是 `.genParam.f(5)`，内部 frame 是 `.genParam.f(5).f`。复刻时命名别混。
3. `f(3)` 的初始 state 与变量不一致：变量默认 1，所以看不出问题；但若 init 文件把 `autoAdjustRen` 设为 0，打开瞬间两个 entry 仍是 normal（未调用 `changeStateAutoAdjustRen`），直到用户点一次勾选框。`f(4)` 无此问题。
4. `raise $focusWidget`（`:3247`）作用对象是 `.genParam.f(7).bc`（frame 内的 button），只是改变同级 stacking，不会把 toplevel 提前；真正的初始焦点来自 `focus`。
5. `tk_optionMenu` 的 `genParam(SU)` 初值 `msec` 必须在菜单列表里，否则 Tk 会把该值追加进菜单（Tk 库行为）。源码默认值 `msec` 与选项一致。
6. `genParam(autoAdjustRen2Pattern)` 的默认值是日文 `"あ い う え お ん"`，英文文案表里**没有对应键**，也没有翻译；界面会直接显示这串日文。
7. 死变量：`genParam(bpmU/OU/PU/CU/EU)` 有初值但无任何控件/读取；不要为它们造 UI。
8. `E` 允许负数（“Right Blank”通常为负），源码/界面均无符号限制；`O/P/C` 也没有非负限制。
9. 所有 `isDouble` 校验都拒绝空串 → 6 个数值框无法被清空；`-validate key` 只在键盘输入时触发，**程序性改变量不触发**。
10. 窗口无 `wm protocol`、无 `transient`、无 `grab` → 非模态；但点生成后 `.progress` 会 `grab set`（非 Darwin），生成期间变为模态。
11. `doGenParamForOREMO` 在本源码包中**未定义**（只有调用），见按钮节。
12. 无本窗口截图 → 像素尺寸**未指定**；字体未指定 → 字符宽度换算不可定。
13. 文案表缺键核查：本文件涉及的 5 个 proc 中，所有被引用的 `t(...)` 键在英文表里**都存在**（逐 key 核对过）。唯一“表里有、界面不用”的是 `t(genParamWizard,a1)`（只在注释代码里）。`synWindow` 的 4 条全角冒号文案不是缺键/乱码。
14. 英文表中 `t(.confm.run)`="Go" 在本组窗口里**未被使用**（本组用的是 OK/Apply/Cancel）。

---

## 附：本组窗口横向对比（复刻时先看这张表）

| 窗口 | 路径 | 标题 | 可拉伸 | topmost | grab/模态 | Escape 是否回滚 | 备份数组 | 初始焦点 |
|---|---|---|---|---|---|---|---|---|
| `synTestWindow` | `.synWindow` | Test Synthesis Settings | 否（0 0） | 是 | 无 / 非模态 | 无（本来就实时写） | 无 | 未指定 |
| `setBPMWindow` | `.bpmWindow` | Time Axis Settings | 否（0 0） | 是 | 无 / 非模态 | 否（只 destroy） | 无（仅 tmp/committed 两套值） | 未指定 |
| `uttTimingSettings` | `.uts` | Utterance Timing Check Settings | 未指定（默认可拉伸） | 否 | 无 / 非模态 | **否**（Cancel 才回滚） | `uttTiming_bk` | 未指定 |
| `genParamWizard` | `.gpWindow` | Voice Data Type | 未指定（默认可拉伸） | 是 | **grab / 应用内模态** | 无变量可回滚 | 无 | `.gpWindow.f.bc`（Cancel） |
| `genParam` | `.genParam` | Generate oto.ini for VCV | 未指定（默认可拉伸） | 否 | 无 / 非模态（生成时进度窗 grab） | 否 | 无 | `.f(7).bc`（Cancel） |

共同点：全部无 `wm protocol`、无 `wm transient`、无 `-font`、无全局调色板（`setParam.tcl:217` 的 `fontSetting` 只创建命名字体，未应用到这些控件）；字体均为 Tk 默认字体（Tk 库/平台行为）。
