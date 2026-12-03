# Automatic Voice Parameter Estimation (estimateParam) / .progress / .ruWindow / mergeParamFile / Version

> 事实来源（只读，未做任何修改）：
> - `source_proc-setParam.tcl`（`docs/reference-utf8/source_proc-setParam.tcl`）
> - `source_globalVar.tcl`（`docs/reference-utf8/source_globalVar.tcl`）
> - `source_setParam.tcl`（`docs/reference-utf8/source_setParam.tcl`）
> - 英文文案表 `proc-text.tcl` / `setParam-text.tcl`（`setParam-english-4.0-b170506/message/`）
> - 旧版 UI 截图 `docs/reference-old-ui/main-window.png`、`param-table.png`
>
> 本文只描述源码写了的东西。源码没写的一律标 **未指定**。凡涉及 Tk 库默认值/库过程内部行为，均单独标注为“Tk 库行为”，并注明不是本程序源码指定。文中的 `file:line` 均指上述事实来源文件。
>
> **本次覆盖范围**：`estimateParam()` 5712-6018、`_estimateParamAll()` 6023-6050、`_estimateParamSel()` 6055-6071、`doEstimateParam()` 6076-6386、progress 窗口 6391-6450、`readUstFile()` 6455-6481、`doReadUstFile()` 6486-6631、`mergeParamFile()` 6636-6831、`Version()` 8882-8886（任务给的 8882-9036 区间内其余非 UI 过程见文末附录）、以及被它们共用的 `toggleEstimateParam()` 5684-5698、`defaultEstimateParam()` 5454-5485。

---

## 0. 像素级说明（先说清楚能做到什么程度）

- 这 4 个窗口**没有任何一处** `wm geometry`（`.progress` 除外，且是计算式而非固定像素，见 §3）、没有 `-width`/`-height`/`-padx`/`-pady`（唯一例外：`readUstFile` 的第 0 行 `-pady 5`）、没有显式字体、没有显式颜色。
- 因此**任何像素坐标、控件像素宽高在源码中均为“未指定”**：实际尺寸 = Tk 按 `TkDefaultFont` 计算的控件请求尺寸（reqwidth/reqheight）之和，属 **Tk 库行为 / 平台默认**，不是本程序指定。
- `docs/reference-old-ui/main-window.png` 只拍到主窗口（642×359），`param-table.png` 只拍到参数表（820×362）；**这两张图都没有拍到 `.epwindow` / `.ruWindow` / `.progress`**，所以这三个对话框的像素观感**无法用现有截图核对**。
- 给 Avalonia 重写的正确姿势：按本文的 **grid 行列矩阵 + sticky + padx/pady** 复刻，让布局引擎自己算像素；**不要**照搬任何“看起来像”的数值。

---

## 1. Automatic Voice Parameter Estimation (estimateParam)

### 1.1 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc estimateParam {{undo 1}}` | `source_proc-setParam.tcl:5712` |
| toplevel 变量 | `epwindow`（全局） | `:5713` |
| toplevel 实际路径 | `.epwindow` | `source_setParam.tcl:329`（`set epwindow .epwindow`） |
| WM 标题 | `$t(estimateParam,title)` = **"Automatic Voice Parameter Estimation (CV diphones)"** | `:5717`；`proc-text.tcl:243` |
| 中文含义 | 原音参数自动推定（CV 单音） | — |
| `wm resizable` | `0 0` → 宽、高**都不可调整**（固定尺寸） | `:5718` |
| `wm geometry` | **未指定**（无 geometry/minsize/maxsize）；尺寸由 grid 请求尺寸决定 | 全 proc 无相应调用 |
| 模态 | **非模态**：无 `grab`、无 `wm transient`、无 `wm attributes -topmost` | 全 proc 无相应调用 |
| 父子关系 | Tk 上是 `.` 的子 toplevel，但既无 grab 也无 transient → 在 WM 层是**独立顶层窗口** | 同上 |
| `wm protocol` | **未指定**（未设 `WM_DELETE_WINDOW`）。Tk 对被管理 toplevel 的默认行为是直接 `destroy`，即点 X 关窗、**不执行任何推定** | 全 proc 无 `wm protocol` |
| Escape 绑定 | `bind $epwindow <Escape> "destroy $epwindow"` → 只销毁窗口，**不还原、不执行**（等价 Cancel） | `:5719` |
| 重入保护 | `if [isExist $epwindow] return` —— 已存在则**什么都不做直接返回**（不 raise、不 focus、不重建） | `:5715`；`isExist` 见 `:5045-5053` |
| 初次显示 | 无 `raise` / `focus` / `wm deiconify` / `update idletasks` → 新窗口是否抢焦点由 WM 决定 = **未指定** | 全 proc 无相应调用 |
| 入口 | 菜单 `$t(edit,estimateParam)` = "Parameter Automatic Estimation (for CV Diphones)"（`setParam-text.tcl:32`）；具体菜单挂载行不在本次范围 |
| 参数 `undo` | 默认 `1`；`0` 表示“启动时自动执行”模式，会禁用“对选中项执行”按钮（见 §1.5） | `:5712`、`:6007-6009` |

全局声明：`global topdir epwindow power estimate v sv t`（`:5713`）。`topdir` 只用于拼接 `estimate-ovlPattern.txt` 路径（`:5918`）。

### 1.2 控件树与布局

整体只有 **pack 一层 + grid 矩阵一层**，没有 listbox / text / canvas / table / scrollbar / scale / radiobutton / labelframe / optionMenu 之外的复杂控件。

```
.epwindow                                        toplevel  wm title "Automatic Voice Parameter Estimation (CV diphones)"  [5716-5719]
└─ .epwindow.al                                  frame     pack（无任何选项）                               [5721-5722]
   └─ (grid 行 0..20，列 0..4)
```

`pack $w`（`:5722`）**无 side/fill/expand/anchor/padx/pady** → Tk 默认：`-side top -fill none -expand 0 -anchor center -padx 0 -pady 0`。即 `.al` 不随窗口缩放，窗口中居中（此处窗口尺寸=请求尺寸，视觉上等价铺满）。

**行列矩阵（`row` 计数器从 0 起，共 21 行；列 0-4）**

| row | 控件（Tk 路径，省略 `.epwindow.al` 前缀） | 类型 | grid 参数 | 依据 |
|---|---|---|---|---|
| 0 | `.f0` | frame | `-sticky w -row 0 -column 0 -columnspan 3` | `:5726`、`:5739` |
| 0 | `.f0.b` | checkbutton | `pack -side left`（父 `.f0`） | `:5727`、`:5738` |
| 0 | `.f0.t` | button（flat） | `pack -side left` | `:5730`、`:5738` |
| 1 | `.lfl` | label | `-sticky w -row 1 -column 0` | `:5743`、`:5759` |
| 1 | `.efl` | entry | `-sticky w -row 1 -column 1` | `:5744`、`:5760` |
| 1 | `.lflu` | label | `-sticky w -row 1 -column 2 -columnspan 2` | `:5758`、`:5761` |
| 2 | `.lem` | label | `-sticky w -row 2 -column 0` | `:5766`、`:5768` |
| 2 | `.eem` | entry | `-sticky w -row 2 -column 1 -columnspan 3` | `:5767`、`:5769` |
| 3 | `.lwl` | label | `-sticky w -row 3 -column 0` | `:5773`、`:5776` |
| 3 | `.ewlSec` | entry | `-sticky w -row 3 -column 1` | `:5774`、`:5777` |
| 3 | `.lwlSec` | label | `-sticky w -row 3 -column 2 -columnspan 2` | `:5775`、`:5778` |
| 4 | `.lwn` | label | `-sticky w -row 4 -column 0` | `:5782`、`:5785` |
| 4 | `.mwn` | menubutton（`tk_optionMenu`）+ 子菜单 `.mwn.menu` | `-sticky w -row 4 -column 1 -columnspan 3` | `:5783`、`:5786` |
| 5 | `.lhp` | label | `-sticky w -row 5 -column 0` | `:5790`、`:5793` |
| 5 | `.ehp` | entry | `-sticky w -row 5 -column 1` | `:5791`、`:5794` |
| 5 | `.chp` | label | `-sticky w -row 5 -column 2 -columnspan 3` | `:5792`、`:5795` |
| 6 | `.llp` | label | `-sticky w -row 6 -column 0` | `:5799`、`:5802` |
| 6 | `.elp` | entry | `-sticky w -row 6 -column 1` | `:5800`、`:5803` |
| 6 | `.clp` | label | `-sticky w -row 6 -column 2 -columnspan 3` | `:5801`、`:5804` |
| 7 | `.lhi` | label | `-sticky w -row 7 -column 0` | `:5809`、`:5812` |
| 7 | `.ehi` | entry | `-sticky w -row 7 -column 1` | `:5810`、`:5813` |
| 7 | `.lhiu` | label | `-sticky w -row 7 -column 2 -columnspan 2` | `:5811`、`:5814` |
| 8 | `.lul` | label | `-sticky w -row 8 -column 0` | `:5819`、`:5837` |
| 8 | `.eulSec` | entry | `-sticky w -row 8 -column 1` | `:5820`、`:5838` |
| 8 | `.lulSec` | label | `-sticky w -row 8 -column 2` | `:5834`、`:5839` |
| 8 | `.lulSamp` | label（textvar） | `-sticky w -row 8 -column 3` | `:5835`、`:5840` |
| 8 | `.lulSampu` | label | `-sticky w -row 8 -column 4` | `:5836`、`:5841` |
| 9 | `.lkp` | label | `-sticky w -row 9 -column 0` | `:5846`、`:5849` |
| 9 | `.ekp` | entry | `-sticky w -row 9 -column 1` | `:5847`、`:5850` |
| 9 | `.lkpu` | label | `-sticky w -row 9 -column 2 -columnspan 2` | `:5848`、`:5851` |
| 10 | `.llw` | label | `-sticky w -row 10 -column 0` | `:5856`、`:5859` |
| 10 | `.elw` | entry | `-sticky w -row 10 -column 1` | `:5857`、`:5860` |
| 10 | `.llwu` | label | `-sticky w -row 10 -column 2 -columnspan 2` | `:5858`、`:5861` |
| 11 | `.lmv` | label | `-sticky w -row 11 -column 0` | `:5865`、`:5868` |
| 11 | `.emvSec` | entry | `-sticky w -row 11 -column 1` | `:5866`、`:5869` |
| 11 | `.lmvSec` | label | `-sticky w -row 11 -column 2` | `:5867`、`:5870` |
| 12 | `.lsl` | label | `-sticky w -row 12 -column 0` | `:5875`、`:5893` |
| 12 | `.eslSec` | entry | `-sticky w -row 12 -column 1` | `:5876`、`:5894` |
| 12 | `.lslSec` | label | `-sticky w -row 12 -column 2` | `:5890`、`:5895` |
| 12 | `.lslSamp` | label（textvar） | `-sticky w -row 12 -column 3` | `:5891`、`:5896` |
| 12 | `.lslSampu` | label | `-sticky w -row 12 -column 4` | `:5892`、`:5897` |
| 13 | `.lmc` | label | `-sticky w -row 13 -column 0` | `:5901`、`:5904` |
| 13 | `.emcSec` | entry | `-sticky w -row 13 -column 1` | `:5902`、`:5905` |
| 13 | `.lmcSec` | label | `-sticky w -row 13 -column 2` | `:5903`、`:5906` |
| 14 | `.lol` | label | `-sticky w -row 14 -column 0` | `:5910`、`:5912` |
| 14 | `.eol` | entry | `-sticky w -row 14 -column 1` | `:5911`、`:5913` |
| 15 | `.lop` | label | `-sticky w -row 15 -column 0` | `:5917`、`:5919` |
| 15 | `.bop` | button | `-sticky w -row 15 -column 1` | `:5918`、`:5920` |
| 16 | `.lf0` | label | `-sticky w -row 16 -column 0 -columnspan 3` | `:5924`、`:5925` |
| 17 | `.l17` | label | `-sticky w -row 17 -column 0` | `:5929`、`:5940` |
| 17 | `.fs17` | frame | `-sticky w -row 17 -column 1` | `:5930`、`:5941` |
| 17 | `.fs17.b` | checkbutton | `pack -side left` | `:5931`、`:5939` |
| 17 | `.fs17.t` | button（flat） | `pack -side left` | `:5932`、`:5939` |
| 17 | `.fo17` | frame | `-sticky w -row 17 -column 2 -columnspan 3` | `:5943`、`:5953` |
| 17 | `.fo17.b` | checkbutton | `pack -side left` | `:5944`、`:5952` |
| 17 | `.fo17.t` | button（flat） | `pack -side left` | `:5945`、`:5952` |
| 18 | `.fp18` | frame | `-sticky w -row 18 -column 1` | `:5958`、`:5968` |
| 18 | `.fp18.b` | checkbutton | `pack -side left` | `:5959`、`:5967` |
| 18 | `.fp18.t` | button（flat） | `pack -side left` | `:5960`、`:5967` |
| 18 | `.fe18` | frame | `-sticky w -row 18 -column 2 -columnspan 3` | `:5970`、`:5980` |
| 18 | `.fe18.b` | checkbutton | `pack -side left` | `:5971`、`:5979` |
| 18 | `.fe18.t` | button（flat） | `pack -side left` | `:5972`、`:5979` |
| 19 | `.fe19` | frame | `-sticky w -row 19 -column 1 -columnspan 3` | `:5985`、`:5995` |
| 19 | `.fe19.b` | checkbutton | `pack -side left` | `:5986`、`:5994` |
| 19 | `.fe19.t` | button（flat） | `pack -side left` | `:5987`、`:5994` |
| 20 | `.f20` | frame | `-sticky we -row 20 -column 0 -columnspan 5` | `:5999`、`:6000` |
| 20 | `.f20.do` | button | `grid -sticky we -row 0 -column 0`（父 `.f20`） | `:6001`、`:6002` |
| 20 | `.f20.do2` | button（**条件创建**） | `grid -sticky we -row 0 -column 1` | `:6004`、`:6005` |
| 20 | `.f20.default` | button | `grid -sticky we -row 0 -column 2` | `:6010`、`:6011` |
| 20 | `.f20.cancel` | button | `grid -sticky we -row 0 -column 3` | `:6012`、`:6013` |

**布局要点（逐条都有源码依据）**

- `.f0`/`.fs17`/`.fo17`/`.fp18`/`.fe18`/`.fe19` 内部的 checkbutton 与 flat button 一律 `pack -side left`，**中间无 pad、无 gap**（`:5738`、`:5939`、`:5952`、`:5967`、`:5979`、`:5994`）。视觉上是“一个方框紧贴一行文字”。
- 第 20 行按钮条 `.f20` 是唯一 `-sticky we`（水平拉伸）的行；4 个按钮同处 **grid row 0**，列 0/1/2/3，全部 `-sticky we` → 4 个按钮**等宽铺满整行**（宽度由 grid 列宽决定，非源码像素）。
- 按钮条 `-columnspan 5` 覆盖 0..4 列（`:6000`）。
- 第 1/3/7/9/10 行的单位标签用 `-columnspan 2` 跨列 2-3；第 5/6 行注释标签 `-columnspan 3` 跨列 2-4（`:5761`、`:5778`、`:5795`、`:5804`、`:5814`、`:5851`、`:5861`）。
- 第 8/12 行的“(sec) = / 数值 / (sample)”三段分别为列 2、3、4（`:5839-5841`、`:5895-5897`）。
- 第 17 行左侧有 `$t(estimateParam,target)` 标签，右侧 S、O；第 18 行只有 P、C（无左侧标签，列 0 空）；第 19 行只有 E（列 0 空，列 1 起）（`:5929-5995`）。
- 第 19 行的 E 用的 frame 名是 `.fe19`，与第 18 行的 C 用的 `.fe18` **不同名**，不冲突（`:5970` vs `:5985`）。
- **本窗口的 grid 里没有任何 `-padx`，也没有任何 `-pady`**（全 proc 5712-6018 检查）→ 行/列间距均为 Tk 默认 0 额外间距，控件彼此紧贴。

**控件属性（全窗口通用）**

- 字体：**未指定**（无 `-font`）。→ Tk 默认 `TkDefaultFont`，Windows 下为 Segoe UI 9（**Tk 库/平台默认，不是源码指定**）。
- 颜色：**未指定**（无 `-fg`/`-bg`/`-background`）。
- entry 宽度：**未指定**（无 `-width`）→ Tk 默认 `-width 20`（字符数，**Tk 库默认**）。
- entry 状态：默认 `normal`，只有 §1.4 列出的 5 个会被 `toggleEstimateParam` 改成 `disabled`。
- checkbutton 文本：**源码未给 `-text`** → 复选框右侧**没有文字**（文字由紧邻的 flat button 承担）。这是刻意的“复选框 + 可点击文字”组合。
- flat button 的 `-relief flat`：只有第 0 行 `.f0.t` 和 S/O/P/C/E 这 5 个文字按钮是 flat；`.bop`、`.f20.*` 全部默认 relief（Tk 默认 `raised`）。
- `.mwn`：`tk_optionMenu` 生成 menubutton + 子菜单，菜单项为 **Hamming / Hanning / Bartlett / Blackman / Rectangle**（`:5783-5784`，顺序即源码顺序，**大小写照抄**）。选项值直接写入 `power(window)`。

### 1.3 默认值与数据

#### 1.3.1 窗口绑定到的全局数组

`estimate(...)`（`source_globalVar.tcl:327-340`，`array unset estimate` 后逐项设默认）：

| key | 默认值 | 单位/取值 | 说明 | 依据 |
|---|---|---|---|---|
| `estimate(S)` | `1` | 0/1 | 1=推定左空白 | `:329` |
| `estimate(E)` | `1` | 0/1 | 1=推定右空白 | `:330` |
| `estimate(C)` | `1` | 0/1 | 1=推定子音部 | `:331` |
| `estimate(P)` | `1` | 0/1 | 1=推定先行发声 | `:332` |
| `estimate(O)` | `1` | 0/1 | 1=推定 overlap | `:333` |
| `estimate(minC)` | `0.001` | 秒 | 子音部长最小值（防 UTAU 报错） | `:334` |
| `estimate(ovl)` | `0.4` | 比率（无单位） | overlap / 先行发声 的比例 | `:335` |
| `estimate(frameLength)` | `0.002` | 秒 | 功率抽取帧周期 | `:336` |
| `estimate(preEstimateParam)` | `1` | 0/1 | 1=对每个 wav 自动推定上表各参数 | `:337` |
| `estimate(hpfPattern)` | `"が ぎ ぐ げ ご な に ぬ ね の ば び ぶ べ ぼ ヴ ま み む め も や ゆ よ ら り る れ ろ g n b v m y r"` | 空格分隔音名列表 | HPF 对象（首一モーラ匹配） | `:338` |
| `estimate(lpfPattern)` | `"ざ じ ず ぜ ぞ だ ぢ づ で ど z j d"` | 同上 | LPF 对象 | `:339` |
| `estimate(tmpWav)` | `"tmpFiltered.wav"` | 文件名 | 滤波后临时 wav（**非本窗口控件**） | `:340` |

`power(...)`（本窗口用到的子集；`source_globalVar.tcl:93-119`）：

| key | 默认值（程序启动） | 有 `-textvar` 绑定到本窗口？ | 单位 | 依据 |
|---|---|---|---|---|
| `power(preemphasis)` | `0.97` | 是（`.eem`） | 无 | `:95`、`:5767` |
| `power(windowLength)` | `0.01` | 是（`.ewlSec`） | 秒 | `:96`、`:5774` |
| `power(window)` | `Hanning` | 是（`.mwn`） | 枚举 5 值 | `:94`、`:5783` |
| `power(uttHigh)` | `28` | 是（`.ehi`） | dB | `:113`、`:5810` |
| `power(uttLow)` | `28` | 是（`.elw`） | dB | `:112`、`:5857` |
| `power(uttKeep)` | `5` | 是（`.ekp`） | dB | `:114`、`:5847` |
| `power(vLow)` | `40` | 是（`.emvSec`） | dB | `:115`、`:5866` |
| `power(uttLengthSec)` | `0.05` | 是（`.eulSec`） | 秒 | `:116`、`:5820` |
| `power(uttLength)` | `[sec2samp 0.05 0.02]` = `2` | **否**，只作为 label textvar 显示 | sample | `:117`、`:5835` |
| `power(silLengthSec)` | `0.0` | 是（`.eslSec`） | 秒 | `:118`、`:5876` |
| `power(silLength)` | `[sec2samp 0.0 0.02]` = `0` | **否**，只显示 | sample | `:119`、`:5891` |
| `power(frameLength)` | `0.02` | 否（本窗口**不用**它，本窗口用 `estimate(frameLength)`） | 秒 | `:93` |

> ⚠ **默认值不一致（必须原样保留，不得“修正”）**：`power(uttLength)`/`power(silLength)` 的启动初始值是用 `power(frameLength)=0.02` 算出来的（`:117`、`:119`），而本窗口里所有换算都用 `estimate(frameLength)=0.002`（`:5748`、`:5825`、`:5881`）。源码没有在打开窗口时重算这两个 sample 值，因此**首次打开时，未触碰 `.eulSec`/`.eslSec` 前，两个 (sample) 显示可能是 2 / 0（基于 0.02），一旦编辑就变成基于 0.002 的值**。

#### 1.3.2 `defaultEstimateParam()` 写入的值（“Reset to Default Setting”按钮）

`source_proc-setParam.tcl:5454-5485`。**与 §1.3.1 的启动默认有三处不同**（源码原样如此）：

| key | `defaultEstimateParam` 值 | 与 `globalVar` 启动值是否相同 | 依据 |
|---|---|---|---|
| `estimate(frameLength)` | `0.002` | 同 | `:5457` |
| `power(preemphasis)` | `0.97` | 同 | `:5458` |
| `power(windowLength)` | `0.01` | 同 | `:5459` |
| `power(window)` | `Hanning` | 同 | `:5460` |
| `estimate(hpfPattern)` | `"が ぎ ぐ げ ご な に ぬ ね の ば び ぶ べ ぼ ヴ ま み む め も や ゆ よ ら り る れ ろ ga gi gu ge go na ni nu ne no ba bi bu be bo vu ma mi mu me mo ya yu yo ra ri ru re ro"` | **不同**：启动值是 `…ろ g n b v m y r` 的单字母缩写列表，这里是全拼 | `:5463` |
| `estimate(lpfPattern)` | `"ざ じ ず ぜ ぞ だ ぢ づ で ど za ji zi zu ze do da di dzu de do"` | **不同**：启动是 `…ど z j d` | `:5465` |
| `power(uttLengthSec)` | `0.05` | 同 | `:5468` |
| `power(uttLength)` | `[sec2samp 0.05 0.002]` = `25` | **不同**（启动 2） | `:5469` |
| `power(uttHigh)` | `28` | 同 | `:5471` |
| `power(uttLow)` | `28` | 同 | `:5472` |
| `power(uttKeep)` | `5` | 同 | `:5473` |
| `power(vLow)` | `40` | 同 | `:5474` |
| `power(silLengthSec)` | `0.01` | **不同**（启动 0.0） | `:5476` |
| `power(silLength)` | `[sec2samp 0.01 0.002]` = `5` | **不同**（启动 0） | `:5477` |
| `estimate(minC)` | `0.001` | 同 | `:5478` |
| `estimate(ovl)` | `0.4` | 同 | `:5479` |
| `estimate(S)` | `1` | 同 | `:5480` |
| `estimate(E)` | `1` | 同 | `:5481` |
| `estimate(C)` | `1` | 同 | `:5482` |
| `estimate(P)` | `1` | 同 | `:5483` |
| `estimate(O)` | `1` | 同 | `:5484` |

`defaultEstimateParam` **不设置** `estimate(preEstimateParam)`、**不重算** `estimate(tmpWav)`、**不刷新** 控件启用状态、**不调用** `toggleEstimateParam`、**不重绘**主画布。由于 entry 用 `-textvar` 绑定，界面文字会自动跟着变（Tk 变量 trace 行为）。

#### 1.3.3 单位换算规则（本窗口所有 (sec)↔(sample) 都走这里）

`sec2samp {sec length}`（`:8901-8910`）：

- 任一参数为空字符串 → 返回 `0`
- 两者都是 double → `int(double(sec) / length)`（**截断取整**，不是四舍五入）
- 否则 → 返回 `-1`

本窗口的调用点：`.efl` 校验（`:5748`，`sec2samp $power(uttLengthSec) %P`，注意**参数顺序被反着用**：以 uttLengthSec 为“秒”、以 frameLength 输入为“帧长”）、`.eulSec` 校验（`:5825`，`sec2samp %P $estimate(frameLength)`）、`.eslSec` 校验（`:5881`）。

#### 1.3.4 取值范围

源码**没有**任何范围钳制（min/max 检查）。只有“必须能解析成 double 且不含空格”这一条。因此：

- 负值、0、极大值**都可通过校验**（`.efl` 例外，要求 `%P > 0`）；
- **无单位下拉之外的离散化**，`estimate(ovl)` 之类的比率不校验 0..1；
- `power(window)` 只能取 5 个枚举值（由 optionMenu 保证）。

### 1.4 校验规则（validatecommand，逐控件）

`isDouble` 定义见 `:5701-5707`：`string is double` 且**不含空格**（`regexp { } %P} == 0`）。注意 Tcl 8.x 的 `string is double` 接受 `1e3`、`+1.0`、`.5`、`Inf`、`NaN` 这类（**Tk/Tcl 库行为**）。

| 控件 | `-validate` | 校验脚本行为 | 返回值/副作用 | 依据 |
|---|---|---|---|---|
| `.efl`（Frame Length） | `all` | 内联复刻 `isDouble`；通过后若 `length > 0 && %P > 0` 则 `set tmp [sec2samp $power(uttLengthSec) %P]`，`tmp >= 0` 时 `set power(uttLength) $tmp`；**该分支恒返回 1** | 空串被拒（返回 0）；`%P<=0` 被拒；编辑 Frame Length 会**反过来改** `power(uttLength)`（用当前的 uttLengthSec 除以新帧长） | `:5744-5757` |
| `.eem`（Pre-emphasis） | `all` | `isDouble %P` | 纯校验，无副作用 | `:5767` |
| `.ewlSec`（Power Sampling Window Width） | `all` | `isDouble %P` | 纯校验；**该控件默认 disabled** | `:5774` |
| `.ehp`（HPF Target） | **无** | — | 可输入任意文本（空格分隔音名表） | `:5791` |
| `.elp`（LPF Target） | **无** | — | 同上 | `:5800` |
| `.ehi`（Minimum Power during Utterance） | `all` | `isDouble %P` | 纯校验；默认 disabled | `:5810` |
| `.eulSec`（Minimum Utterance Duration） | `all` | `isDouble` 失败→0；否则 `set tmp [sec2samp %P $estimate(frameLength)]`，`tmp>=0` 时写 `power(uttLength)` 并返回 1，否则返回 0 | 会实时更新 `.lulSamp` 显示 | `:5820-5833` |
| `.ekp`（Utterance Power Jitter） | `all` | `isDouble %P` | 默认 disabled | `:5847` |
| `.elw`（Maximum Power during Silence） | `all` | `isDouble %P` | 默认 disabled | `:5857` |
| `.emvSec`（Minimum Power of Vowel） | `all` | `isDouble %P` | 默认 disabled | `:5866` |
| `.eslSec`（Minimum Silence Duration） | `all` | 同 `.eulSec`，写 `power(silLength)` | 实时更新 `.lslSamp` | `:5876-5889` |
| `.emcSec`（Minimum Consonant length） | `all` | `isDouble %P` | 纯校验（**默认 normal，不随 preEstimateParam 禁用**） | `:5902` |
| `.eol`（Position Ratio of Overlap） | `all` | `isDouble %P` | 纯校验 | `:5911` |
| `.el`（readUstFile 的 Limit） | **无** | — | 任意文本（见 §4） | `:6470` |
| `.ec`（readUstFile 的 comment） | **无** | — | 任意文本 | `:6472` |

**注意（易错点）**：validatecommand 只在**该 entry 自身被编辑**时触发。`defaultEstimateParam` 直接 `set` 变量，不经过校验，也不重算其他派生值（除它自己显式 `sec2samp` 的两项）。

### 1.5 按钮/回调

| 控件 | 文案（英文原文，逐字） | 中文 | 点击后行为 | 依据 |
|---|---|---|---|---|
| `.f0.b`（checkbutton） | **（无文案）** | — | `-variable estimate(preEstimateParam)`，点击后 `command {toggleEstimateParam $estimate(preEstimateParam)}` → 立即按新值启用/禁用 5 个固定值 entry | `:5727-5729` |
| `.f0.t`（flat button） | `$t(estimateParam,preEstimate)` = **"Automatically Set Each Parameters"** | 按每个 wav 自动设定各参数 | 先翻转 `estimate(preEstimateParam)`（1↔0），再 `toggleEstimateParam $estimate(preEstimateParam)`。**注意：本按钮不自己改动 checkbutton 的勾选显示的那套逻辑**——因为共享同一变量，勾选状态会自动同步 | `:5730-5737` |
| `.bop` | `$t(estimateParam,edit)` = **"Edit"** | 编辑 | `execExternal "$topdir/estimate-ovlPattern.txt"`（用外部程序打开该 txt，proc 本身不在本次范围） | `:5918` |
| `.fs17.t` | `$t(estimateParam,S)` = **"Left Blank"** | 左空白 | 翻转 `estimate(S)`（1↔0），**无其他副作用**（不禁用任何控件） | `:5932-5938` |
| `.fo17.t` | `$t(estimateParam,O)` = **"Overlap"** | 重叠 | 翻转 `estimate(O)` | `:5945-5951` |
| `.fp18.t` | `$t(estimateParam,P)` = **"Pre-Utterance"** | 先行发声 | 翻转 `estimate(P)` | `:5960-5966` |
| `.fe18.t` | `$t(estimateParam,C)` = **"Consonant"** | 子音 | 翻转 `estimate(C)` | `:5972-5978` |
| `.fe19.t` | `$t(estimateParam,E)` = **"Right Blank"** | 右空白 | 翻转 `estimate(E)` | `:5987-5993` |
| `.f20.do` | `$t(estimateParam,runAll)` = **"Apply to All WAV Files"** | 对所有 wav 执行 | `_estimateParamAll $undo`（见下） | `:6001` |
| `.f20.do2` | `$t(estimateParam,runSel)` = **"Apply to Selected WAV Files"** | 对选中 wav 执行 | `_estimateParamSel $undo`（见下） | `:6004` |
| `.f20.default` | `$t(estimateParam,default)` = **"Reset to Default Setting"** | 恢复默认设置 | `defaultEstimateParam`（§1.3.2） | `:6010` |
| `.f20.cancel` | `$t(.confm.c)` = **"Cancel"** | 取消 | `destroy $epwindow`，**不还原任何已被编辑的全局变量**（因为 `-textvar` 是直连，打字时就已经改了） | `:6012`；`proc-text.tcl:21` |

**`.f20.do2` 的条件创建与禁用（两个必须复刻的细节）**

```tcl
if {$sv(appname) != "OREMO"} { ... create .do2 ... }   ;# 6013-6016 区域
if {! $undo} { $w.f$row.do2 configure -state disabled } ;# :6007-6009
```

1. **仅当 `sv(appname) != "OREMO"` 时创建 `.do2`**（`:6003`）。本程序运行在 OREMO 里时，该按钮**根本不存在**，按钮条只有 do/default/cancel 三个（列 0/2/3，列 1 空）。
2. `undo == 0`（启动时自动执行模式）时把 `.do2` 设为 `disabled`。
   ⚠ **源码缺陷，必须原样知道**：当 `sv(appname) == "OREMO"` 且 `undo == 0` 时，`.do2` 未被创建，`:6008` 会对不存在的 widget 执行 `configure` → Tcl 报错 `invalid command name ".epwindow.al.f20.do2"`。重写时**不要**顺手修掉逻辑语义（可改为“不存在就跳过”以等价于源码意图，但行为差异需记录）。
3. 没有“OK”按钮：两个 Apply 都**先销毁窗口再执行**。

**`_estimateParamAll {undo}`（`:6023-6050`）**

1. `if $v(paramChanged)` → `tk_dialog .confm $t(.confm) $t(estimateParam,overWrite) question 1 $t(.confm.ok) $t(.confm.c)`
   - 标题 = **"Confirmed"**（`t(.confm)`，`proc-text.tcl:12`），正文 = **"Current Parameters are Overwritten.  OK?"**（`proc-text.tcl:262`，注意 `OK?` 前是**两个空格**）
   - `default=1`（第 2 个按钮为默认）；返回 `1`（即 Cancel）则 `return`，**窗口不关闭、什么都不做**。
2. `power(silLengthSec)` 为空 → 置 `0`；`power(uttLengthSec)` 为空 → 置 `0`（`:6032-6037`，只改变量，不重算 sample 值）。
3. `sv(appname) == "OREMO"` → `makeRecListFromDir 0`
4. `destroy $epwindow`
5. `doEstimateParam all $undo`（§3.4）
6. Darwin → `deleteProgressWindow`（`:6042`，注释说明 mac 上 `doEstimateParam` 内部删不掉）
7. OREMO → `set v(paramFile) "$v(saveDir)/oto.ini"` 后 `saveParamFile`
8. 非 OREMO → `resetDisplay`

**`_estimateParamSel {undo}`（`:6055-6071`）**

1. 同样把空的 `power(silLengthSec)`/`power(uttLengthSec)` 置 0。
2. `destroy $epwindow`
3. `doEstimateParam sel $undo`
4. `raise .` → `Redraw all` → `focus .`（**没有** OREMO 分支、**没有** overwrite 确认对话框 → 对选中项执行时**不提示覆盖**）。

**`toggleEstimateParam {mode}`（`:5684-5698`）—— 控件启用规则**

- `mode` 非 0 → `disabled`；`mode == 0` → `normal`（`:5688-5692`）。
- 作用于 **`.epwindow.al` 下这 5 个 entry**（`:5695`）：`ewlSec`、`ehi`、`ekp`、`elw`、`emvSec`。
- 源码注释 `:5694` 保留了一行被注释掉的**更长**候选列表 `{efl eem ewlSec mwn ehp elp ehi eulSec ekp elw emvSec eslSec emcSec eol eop}` —— **这不是行为**，只是作者的历史痕迹，重写时**不要**按它禁用。
- 窗口末尾 `toggleEstimateParam $estimate(preEstimateParam)`（`:6017`）→ **因为启动默认 `estimate(preEstimateParam)=1`，所以这 5 个 entry 一打开就是 disabled**。也就是说默认状态下：Power Sampling Window Width / Minimum Power during Utterance / Utterance Power Jitter / Maximum Power during Silence / Minimum Power of Vowel **不可手输**（其值由 `preEstimateParam` 每个 wav 自动算）。

### 1.6 文案表核对（estimateParam 段，`proc-text.tcl:243-273` + 273 之后）

| key | 英文原文（逐字） | 中文 | 用在哪 |
|---|---|---|---|
| `estimateParam,title` | `Automatic Voice Parameter Estimation (CV diphones)` | 原音参数自动推定（CV 单音） | 标题 |
| `estimateParam,frameLength` | `Frame Length` | 帧长 | `.lfl` |
| `estimateParam,preemph` | `Pre-emphasis` | 预加重 | `.lem` |
| `estimateParam,pWinLen` | `Power Sampling Window Width` | 功率采样窗宽 | `.lwl` |
| `estimateParam,pWinkind` | `Window Type` | 窗类型 | `.lwn` |
| `estimateParam,pUttMin` | `Minimum Power during Utterance` | 发声中的最小功率 | `.lhi` |
| `estimateParam,vLow` | `Minimum Power of Vowel` | 母音最小功率 | `.lmv` |
| `estimateParam,pUttMinTime` | `Minimum Utterance Duration` | 最小发声时长 | `.lul` |
| `estimateParam,uttLen` | `Utterance Power Jitter` | 发声功率抖动 | `.lkp` |
| `estimateParam,silMax` | `Maximum Power during Silence` | 静音期最大功率 | `.llw` |
| `estimateParam,silMinTime` | `Minimum Silence Durationn` | 最小静音时长（**原文有拼写错误：Durationn 双 n**） | `.lsl` |
| `estimateParam,minC` | `Minimum Consonant length` | 子音最小长度（`length` 小写 L） | `.lmc` |
| `estimateParam,f0` | `* The F0 extraction parameters are also used.` | F0 抽取参数也会被使用 | `.lf0`（左对齐、跨 3 列，像脚注） |
| `estimateParam,target` | `Estimation Target` | 推定对象 | `.l17` |
| `estimateParam,S` | `Left Blank` | 左空白 | `.fs17.t` |
| `estimateParam,C` | `Consonant` | 子音 | `.fe18.t` |
| `estimateParam,E` | `Right Blank` | 右空白 | `.fe19.t` |
| `estimateParam,P` | `Pre-Utterance` | 先行发声 | `.fp18.t` |
| `estimateParam,O` | `Overlap` | 重叠 | `.fo17.t` |
| `estimateParam,overWrite` | `Current Parameters are Overwritten.  OK?` | 当前参数将被覆盖，确定？（`OK?` 前两个空格） | `_estimateParamAll` 确认框正文 |
| `estimateParam,runAll` | `Apply to All WAV Files` | 对所有 wav 执行 | `.f20.do` |
| `estimateParam,runSel` | `Apply to Selected WAV Files` | 对选中 wav 执行 | `.f20.do2` |
| `estimateParam,default` | `Reset to Default Setting` | 恢复默认设置 | `.f20.default` |
| `estimateParam,ovl` | `Position Ratio of Overlap` | 重叠位置比例 | `.lol` |
| `estimateParam,ovlPattern` | `Overlap Estipation Target` | 重叠推定对象（**原文拼写错误：Estipation，应为 Estimation**） | `.lop` |
| `estimateParam,preEstimate` | `Automatically Set Each Parameters` | 自动设定各参数 | `.f0.t`（注意 `Parameters` 复数） |
| `estimateParam,hpfPattern` | `High-Pass-Filter Target` | 高通滤波对象 | `.lhp` |
| `estimateParam,lpfPattern` | `Low-Pass-Filter Target` | 低通滤波对象 | `.llp` |
| `estimateParam,hpfComment` | `(Forward Match)` | （前缀匹配） | `.chp` |
| `estimateParam,lpfComment` | `(Forward Match)` | （前缀匹配） | `.clp` |
| `estimateParam,edit` | `Edit` | 编辑 | `.bop` |
| `.confm.c` | `Cancel` | 取消 | `.f20.cancel` |
| `.confm` | `Confirmed` | 确认 | 覆盖确认框标题 |
| `.confm.ok` | `OK` | 确定 | 覆盖确认框按钮 |
| `.confm.fioErr` | `File I/O Error` | 文件 I/O 错误 | 见 §4/§5 |
| `.confm.errTitle` | `Error` | 错误 | §4 错误框 |

单位标签（**硬编码字面量，不走 t()**）：`"(sec)"`（`:5758`、`:5775`、`:5903`）、`"(db)"`（`:5811`、`:5848`、`:5858`、`:5867`）、`"(sec) = "`（`:5834`、`:5890`，**等号后有一个空格**）、`"(sample)"`（`:5836`、`:5892`）。
→ 注意 `db` **是全小写**，不是 `dB`；源码里其他位置注释写 `[dB]`，但**界面上就是 `(db)`**。

---

## 2. 主流程 `doEstimateParam {mode all} {undo 1}`（`:6076-6386`，无 UI 窗口，但四个按钮全落到这里）

### 2.1 前置

- 声明全局含 `f0`（`:6077`，注释说明 f0 在别处也用）。
- `set v(msg) $t(doEstimateParam,startMsg)` = **"Estimating Parameters..."**（`proc-text.tcl:276`）。
- `snack::sound sWork`、`snack::sound sWorkFiltered`（`:6081-6082`）。
- 读 `$topdir/estimate-ovlPattern.txt` → `ovlPattern`（`:6083`）。
- `split $estimate(lpfPattern) " "` / `split $estimate(hpfPattern) " "`（`:6084-6085`，**按单个空格切**，多空格会产生空元素）。

### 2.2 目标行列表

- `mode == "all"`：`for {set i 1} {$i < $paramUsize} {incr i}`（`:6090`，**1 基、不含表头第 0 行、不含上界**）。
- 否则：`getCurSelection` 的每一项按 `,` 切开取第一段作为行号，**去重时只跟“当前列表最后一个”比**（`:6096`）→ 非相邻重复会重复加入（源码 bug，非本 UI 文档范围但影响行为）。

### 2.3 Undo

- `initProgressWindow`（无参 → 标题 `now processing...`）（`:6102`）
- `undo` 为真时：目标只有 1 行 → `pushUndo row $v(listSeq) $t(tool,auto,estimateParam)`；否则 `pushUndo all "" ...`（`:6103-6109`）。`t(tool,auto,estimateParam)` = **"CV  (Isolated Utterances) (1)"**（`setParam-text.tcl:78`，注意 `CV` 后**两个空格**）。

### 2.4 每个目标行的处理顺序（严格按源码顺序）

| 步骤 | 行为 | 依据 |
|---|---|---|
| 1 | `set fid $paramU($i,0)`；`filename = "$v(saveDir)/$fid.$v(ext)"`；`sWork read $filename` | `:6113-6115` |
| 2 | 声道数 > 1 → `sWork convert -channels Mono` | `:6116-6118` |
| 3 | OREMO → `set v(sndLength) [sWork length -unit SECONDS]` | `:6119-6121` |
| 4 | `mora0 = 首字符($paramU($i,0))`；若 `estimate(lpfPattern) != ""` 且 `mora0` 在 lpfPattern 中 → `pwFilter="lowpass"`, `pwFilterFreq=4000`, `pwFilterCoef="./tools/lpf-4000-31.txt"`；否则若 hpf 命中 → `"highpass"`, `2500`, `"./tools/hpf-2500-31.txt"`；否则空 | `:6124-6137` |
| 5 | 有滤波 → 删 `$estimate(tmpWav)`（若存在），`exec "./tools/sox/sox.exe" -V1 $filename $estimate(tmpWav) fir $pwFilterCoef`（**相对路径 `./tools`，工作目录决定成败**） | `:6140-6145` |
| 6 | `estimate(preEstimateParam)` 为真 → `preEstimateParam $filename`（tmpWav 不可读时）或 `preEstimateParam $filename $estimate(tmpWav)` | `:6148-6154` |
| 7 | 抽功率：`sWork power -framelength $estimate(frameLength) -windowtype $power(window) -preemphasisfactor $power(preemphasis) -windowlength [expr int($power(windowLength) * $v(sampleRate))] -start 0 -end -1`；**catch 失败则 `pw` 置空表**（不中断） | `:6157-6162` |
| 8 | S 初始化：`estimate(S)` 或 `paramS($i,S)` 不存在 → `paramS($i,S)=0` 并写回 `paramU($i,[kind2c S])` | `:6165-6168` |
| 9 | `estimate(C)` → `paramS($i,C) = $estimate(minC)` | `:6169` |
| 10 | `estimate(E)` → `paramS($i,E) = [sWork length -unit SECONDS]` | `:6170` |
| 11 | `uttS=0`，`uttE=llength(pw)-1` | `:6171-6172` |
| 12 | 仅当 `llength(pw) > 0` 才做 13-20 的搜索 | `:6174` |
| 13 | 从左找“发声确定点”：连续 `pw >= power(uttHigh)` 计数达 `power(uttLength)+1` → `uttS = j`，break | `:6176-6187` |
| 14 | `estimate(S)`：从 `uttS` 左行，`pw <= power(uttLow)` 连续计长 ≥ `power(silLength)` 时 `paramS($i,S) = k * estimate(frameLength)` | `:6189-6204` |
| 15 | 从右找“衰减开始点”：`pw >= power(uttHigh)` 连续达 `power(uttLength)+1` → `uttE = j` | `:6207-6218` |
| 16 | 求中央平均功率 `aveP`：`center=int((uttE+uttS)/2)`，先向右侧取 `Nmax/2=15` 点，再向左侧取到 `N=30`，`aveP = sum/N` | `:6221-6233` |
| 17 | `estimate(E)`：法1 从 center 向右找 `aveP-pw > uttKeep/2` 的 j；法2 从 uttE 向左找 `pw > aveP` 的 j2；取更右者；`paramS($i,E) = j*frameLength`，且若 `< paramS($i,S)` 则强制等于 S | `:6236-6257` |
| 18 | `estimate(C) || estimate(P)` → 用 `f0(method)/f0(windowLength)/f0(max)/f0(min)` + `estimate(frameLength)` 抽 pitch，得 `vot`（首个 `split(...)[0] > 0` 的序号）、`votSec = vot*frameLength` | `:6260-6280` |
| 19 | `estimate(C)`：从 center 左行至 `j > votPw` 且 `j >= uttS`，找 `aveP-pw > uttKeep/2`；`paramS($i,C)=max(j*frameLength, paramS($i,S)+minC)` | `:6283-6297` |
| 20 | `estimate(P)`：初值 `paramS($i,P)=paramS($i,S)`；若有滤波则**重抽一次 pw**（用 sWorkFiltered）；从 vot 向右找 `pw >= power(vLow)` 的第一个 j；`paramS($i,P)=j*frameLength`（若 > C 则回退到 C 或 S） | `:6300-6341` |
| 21 | `estimate(C)` 修正：`E-P > 0.6` 且 `C-P < 0.1` → `paramS($i,C)=P+0.1` | `:6344-6348` |
| 22 | `estimate(O)`：默认 `paramS($i,O)=paramS($i,S)`；若 ovlPattern 首匹配 `$paramU($i,0)` → `O = (P-S)*estimate(ovl) + S` | `:6352-6363` |
| 23 | 对 `{S E C P O}` 逐个：`estimate($kind)` 为真 → `paramU($i,[kind2c $kind]) = [sec2u $i $kind $paramS($i,$kind)]` | `:6366-6370` |
| 24 | `updateProgressWindow [expr 100 * $i / $paramUsize]`；`v(msg) = "Estimating Parameters... ($i / $paramUsize)"` | `:6371-6372` |
| 25 | 删 tmpWav | `:6374-6376` |

### 2.5 结尾

- `deleteProgressWindow`（`:6378`）
- `set v(paramChanged) 1`（`:6380`）→ **推定成功即视为“已修改”**
- `setEPWTitle`（`:6381`）
- `set v(msg) [eval format $t(doEstimateParam,doneMsg)]` = **"Parameters Estimated"**（无占位符，`eval format` 无意义）（`:6382`、`proc-text.tcl:277`）
- `undo` 为真 → `pushUndo agn`（`:6384`）

### 2.6 单位换算写回规则（`sec2u`，`:8915-8953`）

| kind | 写回公式（毫秒，`cut3` = 保留 3 位小数） | 依据 |
|---|---|---|
| S | `newVal * 1000.0` | `:8942` |
| E | `v(setE) < 0` → `-(newVal - S) * 1000`；否则 `v(sndLength)*1000 - newVal*1000`（**两种 E 语义**） | `:8943-8948` |
| C / P / O | `(newVal - S) * 1000` | `:8949-8951` |

`sec2u` 会按需 `snd read` 波形并更新 `v(sndLength)`（`:8926-8935`），声道数非 1 时转单声道。

反向 `u2sec`（`:8959-8983`）：S → `u/1000`；C/P/O → `u/1000 + S`；E → `u>=0` 时 `v(sndLength) - u/1000`，`u<0` 时 `u/-1000 + S`；`cut6` 保留 6 位。

---

## 3. progress 窗口（`now processing...` / `now merging...`）

### 3.1 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| toplevel 变量 | `prgWindow` | `:6392`、`:6430`、`:6445` |
| toplevel 实际路径 | `.progress` | `source_setParam.tcl:335`（`set prgWindow .progress`） |
| 创建者 | `initProgressWindow {{title "now processing..."}}` | `:6391` |
| WM 标题 | 参数 `$title`；**默认字面量 "now processing..."，不走 t()**；`mergeParamFile` 传 `"now merging..."`；`readPluginResult` 传 `"now loading..."` | `:6391`、`:6405`、`:6675`、`:6845` |
| 中文含义 | 正在处理…/正在合并… | — |
| `wm geometry` | **计算式**：`set topg [split [wm geometry .] "x+"]` → `x = [lindex $topg 2] + [lindex $topg 0]/2 - 100`，`y = [lindex $topg 3] + [lindex $topg 1]/2 - 5`，`wm geometry $prgWindow "+$x+$y"` | `:6411-6414` |
| 尺寸 | **未指定**（只有 `-length 200`） | `:6417` |
| `wm resizable` | **未指定** | 无调用 |
| 非 Darwin | `wm attributes $prgWindow -toolwindow 1` + `-topmost 1` | `:6406-6409` |
| Darwin | 不设 toolwindow/topmost；若已存在则 `v(progress)=0` + `wm deiconify` 后 **return**（注释：mac 上二次执行 progressbar 会崩） | `:6394-6399` |
| 非 Darwin 重入 | 已存在则**直接 return**（不重建） | `:6400-6402` |
| Escape | `bind $prgWindow <Escape> "destroy $prgWindow"` | `:6410` |
| 模态 | **是（仅非 Darwin）**：`grab set $prgWindow` | `:6422` |
| 焦点 | `raise` + `focus` + `update` | `:6420-6423` |
| 父关系 | 未设 transient → 独立顶层窗口 | 无调用 |

### 3.2 控件树

```
.progress                                   toplevel  wm title "now processing..."  [6404-6414]
└─ .progress.p                              ttk::progressbar                          [6417]
      -length 200 -variable v(progress) -mode determinate
      pack（无选项）                                                                    [6418]
```

- `ttk::progressbar` 的 `-maximum` **未指定** → Tk 默认 100（Tk 库默认），`v(progress)` 取值 0..100。
- 无 label、无 cancel 按钮、无取消机制（除了 Escape 手动 destroy）。
- 主题外观由 ttk 样式决定 = **未指定**（平台默认）。

### 3.3 相关 proc

**`updateProgressWindow {progress {title ""}}`（`:6429-6439`）**

- 窗口不存在 → **静默返回**（`:6432`）。
- `title` 非空 → 改标题（`:6433`）；本程序调用处都没传 title。
- `set v(progress) $progress`；`raise`；`focus`；非 Darwin `grab set`；`update`。

**`deleteProgressWindow`（`:6444-6450`）**

- 存在则：非 Darwin `grab release`，然后 `destroy`。

**`v(progress)` 初值**：`source_globalVar.tcl` **没有**给它设初值；第一次由 `initProgressWindow` 的 `set v(progress) 0`（`:6416`）创建。

### 3.4 进度语义差异（重写时容易做错）

| 调用者 | 更新公式 | 显示文案 |
|---|---|---|
| `doEstimateParam` | `100 * $i / $paramUsize`（i 是**行号**，不是已完成数） | `"Estimating Parameters... ($i / $paramUsize)"`（`:6371-6372`） |
| `mergeParamFile` 第一段 | `100 * $cnt / $dataMax`（cnt 从 0 起，**首次更新为 0%**，最后一次更新在 cnt 自增前） | `"Merge start ($paramUsize / $dataMax)"` —— **分子写的是 `paramUsize`（总行数）而不是 `cnt`**，源码 bug，重写若“修正”需记录差异（`:6731-6732`） |
| `mergeParamFile` 第二段 | `100 * $i / [llength $appendParam]` | 不改 msg（`:6813`） |

---

## 4. Confirmed（readUstFile 模式选择框）

### 4.1 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc readUstFile {}` | `:6455` |
| toplevel 变量 / 路径 | `ruWindow` / **`.ruWindow`** | `:6456`；`source_setParam.tcl:343` |
| WM 标题 | `$t(.confm)` = **"Confirmed"** | `:6460`；`proc-text.tcl:12` |
| 中文含义 | 确认（**标题与内容不符，是复用通用 key**；重写必须照抄 "Confirmed"） | — |
| `wm resizable` | **未指定** → Tk 默认允许缩放 | 无调用 |
| `wm geometry` | **未指定** | 无调用 |
| `wm attributes` | `-topmost 1`（"常に最前面に表示"，源码注释 `:6462`） | `:6462` |
| 模态 | **是**：`grab $ruWindow`（等价 `grab set`）（`:6463`） | `:6463` |
| 父子关系 | 未设 transient → 独立顶层，但被 grab 住 | 无调用 |
| `wm protocol` | **未指定**（点 X 直接 destroy，不读 ust） | 无调用 |
| Escape | `bind $ruWindow <Escape> "destroy $ruWindow"` | `:6461` |
| 重入保护 | `if [isExist $ruWindow] return`（不 raise） | `:6458` |
| 焦点/raise | **未指定**（无 raise/focus；grab 会把事件收进来） | 无调用 |

### 4.2 控件树与布局（grid，3 列 5 行）

```
.ruWindow                                    toplevel  wm title "Confirmed"  topmost  grab  [6459-6463]
├─ .ruWindow.lq    label    grid row 0 col 0 columnspan 3 sticky news pady 5   [6465,6473]
├─ .ruWindow.ll    label    grid row 1 col 1 sticky nes                        [6469,6474]
├─ .ruWindow.el    entry    grid row 1 col 2 sticky news  -textvar v(readUstFileLimit)   [6470,6475]
├─ .ruWindow.b0    button   grid row 2 col 0 sticky news                        [6466,6476]
├─ .ruWindow.le    label    grid row 2 col 1 sticky nes                        [6471,6477]
├─ .ruWindow.ec    entry    grid row 2 col 2 sticky news  -textvar v(readUstFileComment) [6472,6478]
├─ .ruWindow.b1    button   grid row 3 col 0 sticky news                        [6467,6479]
└─ .ruWindow.bc    button   grid row 4 col 0 sticky news                        [6468,6480]
```

布局要点（必须照抄的“奇怪之处”）：

- **列 0 只放按钮**（b0/b1/bc），**列 1 只放右侧对齐的标签**（`sticky nes` = 东+南），**列 2 只放 entry**（`sticky news`）。第一行 `lq` 却被 `-columnspan 3` 横跨整宽并 `-pady 5`。
- **`b1`（Delete the unnecessary entries）和 `bc`（Cancel）下方没有内容**，它们单独占 row 3、row 4 的**列 0**，右方（列 1/2）为空 → 视觉上两个按钮上下叠在左下角，右侧留白。
- **`b0` 与 “comment:” 标签同一行（row 2）**，所以“Insert comment into the necessary entries”按钮正好在 comment 输入框左边。
- 三个按钮的 **grid 列宽相同**（同一列），`sticky news` 让它们等宽、等高的列宽由最宽者（b0 文案最长）决定。
- **无 `-padx`**；**唯一 `-pady` 是 `.lq` 的 5**。
- 字体/颜色/entry 宽度：**全部未指定**（Tk 默认）。
- label `-anchor`：未指定 → Tk 默认 `center`；`sticky nes` 只影响控件在单元格内的定位，不改变 label 内部文本对齐。

### 4.3 默认值与数据

| 变量 | 默认值 | 说明 | 依据 |
|---|---|---|---|
| `v(readUstFileLimit)` | `0` | 重复数上限；**0 = 不限**。无校验、无单位 | `source_globalVar.tcl:344` |
| `v(readUstFileComment)` | `""` | 追记的注释文本，直接拼到 `paramU(r,7)` | `source_globalVar.tcl:343` |

标签文案（英文原文，`proc-text.tcl:446-453`）：

| key | 英文原文 | 中文 |
|---|---|---|
| `readUstFile,startMsg` | `Specify a ust-file, and make the minimum set of voices for rendering the song.` | 指定 ust 文件，生成渲染该歌曲所需的最小音源集合 |
| `readUstFile,modeComment` | `Insert comment into the necessary entries` | 给必要条目追记注释 |
| `readUstFile,modeDelete` | `Delete the unnecessary entries` | 删除不必要条目 |
| `readUstFile,limit` | `Limit of Duplicate Number(0=Unlimited)` | 重复数上限（0=不限）；**括号前无空格，括号内是半角 `=`** |
| `readUstFile,comment` | `comment:` | 注释： |
| `readUstFile,doneMsg` | `Finished preparing the minimum set.` | 最小集合准备完成 |
| `readUstFile,errMsg` | `Failed to construct the list.  Please run the operation again from loading voice configuration file.` | 列表构建失败，请从读取音源配置文件重新操作（**句号后两个空格**） |
| `readUstFile,undo` | `Load Ust File` | 读取 Ust 文件（undo 标签） |
| `.confm.c` | `Cancel` | 取消 |

### 4.4 按钮/回调

| 控件 | 文案（逐字） | 点击行为 | 依据 |
|---|---|---|---|
| `.b0` | `Insert comment into the necessary entries` | `destroy $ruWindow; doReadUstFile 0` —— **先销毁窗口再弹文件对话框** | `:6466` |
| `.b1` | `Delete the unnecessary entries` | `destroy $ruWindow; doReadUstFile 1` | `:6467` |
| `.bc` | `Cancel` | `destroy $ruWindow`（不做任何事） | `:6468` |

### 4.5 `doReadUstFile {mode}`（`:6486-6631`，无窗口，全是数据操作）

`mode=0` 追记注释；`mode=1` 删除非目标行。

1. **（被注释掉的）修改确认**：`:6489-6494` 有整段 `if $v(paramChanged) { tk_dialog ... $t(.confm.delParam) ... }` 被 `#` 注释 → **本操作不提示覆盖**，重写时不要加回来。
2. 文件对话框：`tk_getOpenFile -title $t(readParamFile,selMsg) -defaultextension "ust" -filetypes { {{UTAU ust file} {.ust}} {{All Files} {*}} }`
   - 标题 = **"Voice Configuration Parameter Selection"**（`proc-text.tcl:298`，**用错了 key：这里是 ust 选择却复用了 readParamFile 的标题**）
   - 取消（返回空串）→ `return`
3. 打开失败 → `tk_messageBox -message "error: can not open $fn" -title $t(.confm.fioErr) -icon warning` 后 return（`:6504-6508`；标题 "File I/O Error"）。
4. **先 `pushUndo all "" $t(readUstFile,undo)`**（`:6510`，undo 标签 "Load Ust File"）。
5. 逐行 `split [gets $fp] "="`，`llength > 1` 时取 `item=lindex 0`、`val=lindex 1`；`item == "Lyric"` 且 `lsearch -exact` 未命中 → 追加到 `lyric`（**去重、保序**）（`:6512-6525`）。注意：**`=` 后的值里若再含 `=` 会被丢掉**（只取 `lindex 1`）。
6. `array unset editTarget`，`editTarget(1..paramUsize-1) = 0`（`:6528-6531`）。
7. 匹配规则（每个 lyric 对每个 r）：`paramU(r,0)` 完全等于 lyric → 命中；否则若 `paramU(r,6)`（alias）存在且 `regexp "^$l" $paramU(r,6)` 前缀命中：`len < strlen(alias)` 时要求 `alias[len]` **不是假名**（`isKana` 为假）才命中，`len >= strlen(alias)` 时直接命中（`:6538-6549`）。
   ⚠ `regexp "^$l"` **未转义** lyric → lyric 含正则元字符（`.`、`(`、`[` 等）会误匹配或报错。源码原样，重写时需注明差异。
8. 重复上限：命中计数 `chofuku`，若 `v(readUstFileLimit) > 0 && v(readUstFileLimit) < chofuku` → `break`（**放弃该 lyric 剩余的行匹配**）（`:6553-6555`）。`v(readUstFileLimit)` 未做数字校验，非数字会让比较变成字符串比较（**Tcl 行为**）。
9. `mode == 0`：对命中行 `paramU(r,7)` 已有值 → `"$旧值 $新注释"`，否则直接赋值；然后 `v(paramChanged) 1`（`:6562-6572`）。**不重新排序、不重置显示**。
10. `mode == 1`：
    - 建新数组：`paramUsizeNew` 从 1 起，逐列 `0..paramUsizeC-1` 拷贝，缺列则 `array unset`；`paramU(new,R) = llength(recListNew)`；`lappend recListNew $paramU(r,0)`；`paramS` 的 `c=1..5` 用 `c2kind` 拷贝（`:6575-6602`）。
    - 若 `paramUsizeNew <= 1`（一个都没匹配）→ `tk_messageBox -message [eval format $t(readUstFile,errMsg)] -title $t(.confm.errTitle) -icon error`，`cancelUndo`，return（`:6605-6610`；标题 "Error"）。
    - 更新 `paramUsize`、`paramU(size_1) = paramUsize-1`、`v(recList)`；`resetDisplay`；若 `.entpwindow` 存在 → `.entpwindow.t configure -rows $paramUsize` + `setCellSelection`；`v(paramChanged) 0`（**这里被清成 0**，与 mode 0 相反）（`:6613-6625`）。
11. 收尾：`setEPWTitle`；`set tmp [expr $paramUsize-1]`（**死代码，未使用**）；`v(msg) = "Finished preparing the minimum set. (num=$targetNum)"`（`targetNum` 是命中的**行数**累计）；`pushUndo agn`（`:6627-6630`）。

### 4.6 数据结构常量（两个 IO proc 共用）

- `paramUsizeC = 8`（`source_setParam.tcl:156`）。
- `paramU(r,c)` 列语义：`0=fid`、`1=S`、`2=O`、`3=P`、`4=C`、`5=E`、`6=alias`、`7=comment`，另有非列的 `paramU(r,R)=recList 索引`，以及 `paramU(0,0..7)` 表头（`initParamU`，`:8997-9032`）。
- 表头文案（`t(initParamU,0..7)`，`proc-text.tcl:392-399`）：`Voice` / `Left Blank` / `Overlap` / `Pre-utterance` / `Consonant` / `Right Blank` / `Alias` / `Comment` —— 与 `param-table.png` 截图中的列顺序一致（Voice, Left Blank, Overlap, Pre-utterance, Consonant, Right Blank, Alias, Comment）。
- `paramS(r,kind)` 内部按秒保存：kind ∈ `{S,C,E,P,O}`，`c2kind` 映射列号 1..5。

---

## 5. Merge Another oto.ini（mergeParamFile）

### 5.1 窗口/对话框

`mergeParamFile` **不创建自己的窗口**；只有：

1. 文件选择框（未传参时）：
   - `tk_getOpenFile -initialfile $v(paramFile) -title $t(mergeParamFile,selMsg) -defaultextension "ini" -filetypes { {{UTAU param file} {.ini}} {{All Files} {*}} }`
   - 标题 = **"Select oto.ini"**（`proc-text.tcl:479`）；取消返回 `""` → return（`:6645-6652`）。
2. 进度窗口：`initProgressWindow "now merging..."`（§3；标题**硬编码字面量，不走 t()**）（`:6675`）。
3. 两个 `tk_messageBox -title $t(.confm.fioErr)`（"File I/O Error"）`-icon warning`，正文 `"error: can not open $fn"`：分别在**计数阶段**和**正式打开阶段**各一次（`:6656-6660`、`:6668-6672`）。
4. 收尾 `deleteProgressWindow`（`:6827`）。

### 5.2 参数

`proc mergeParamFile {args}`：`args` 为空 → 弹文件框；否则 `fn = lindex $args 0`（`:6645-6651`）。

### 5.3 流程

1. **（被注释掉的）修改确认**：`:6639-6643` 整段 `if $v(paramChanged) { tk_dialog ... }` 被注释 → **不提示覆盖**。
2. 先数行数得 `dataMax`（`:6655-6665`）。
3. `initProgressWindow "now merging..."`；`pushUndo whl "" $t(file,mergeParamFile)` —— undo 标签 = **"Merge Another oto.ini"**（`setParam-text.tcl:9`），**`pushUndo` 的 scope 是 `whl`（整体）**（`:6675-6676`）。
4. 逐行：`split $l "=,"`，仅当 `llength == 7` 才处理（`:6686`）。
   - `fname = p[0]`；`fid = 截取到 ".$v(ext)" 之前`（`string first` 找不到时 `-1` → 截取结果异常，源码未防）；`alias = p[1]`。
   - 逐行 r（1..paramUsize-1）找 `paramU(r,0)==fid && paramU(r,6)==alias`（`:6693-6695`）。
   - 命中：把 `p[2..6]` 的空串替换成 `0`（`:6698-6702`）；写 `paramU(r,1)=p2(S)`、`paramU(r,4)=p3(C)`、`paramU(r,5)=p4(E)`、`paramU(r,3)=p5(P)`、`paramU(r,2)=p6(O)`（**列号与下标错位映射，必须照抄**，`:6705-6709`）；`fname` 变化时 `sWork read` 更新 `v(sndLength)`（失败置 0）；`paramU2paramS $r`；break。
   - 未命中（`r >= paramUsize`）→ `lappend appendParam $l`（`:6726-6728`）。
5. 未命中数据处理（第二段，二次开进度窗 `initProgressWindow` 默认标题 `now processing...`，`:6745`）：
   - 再次 `split`，`llength==7` 才处理；
   - **`file exists "$v(saveDir)/$fname" == 0` → 记入 `notExistWav` 并 `continue`（不插入）**；`notExistWav` 之后**从未被使用/报告**（死变量）（`:6747-6759`）。
   - 求插入位置 `ins`：从 2 向上，找 `paramU(ins-1,0)==fid && paramU(ins,0)!=fid` 的位置（`:6762-6766`）。
   - 若 `ins < paramUsize` → 从 `paramUsize`  downto `ins+1` 把 `paramU` 各列与 `paramU(r,R)`、`paramS(r,{S,C,E,P,O})` **整体下移一行**（缺列 `array unset`）（`:6769-6790`）。
   - 写入 `paramU(ins,0)=fid`、`(ins,6)=alias`、`(ins,1)=S`、`(ins,4)=C`、`(ins,5)=E`、`(ins,3)=P`、`(ins,2)=O`、`(ins,R)=llength $v(recList)`；`lappend v(recList) $fid`；`sWork read` → `paramU2paramS $ins`；`incr paramUsize`（`:6793-6816`）。
6. `resetDisplay`；`.entpwindow.t configure -rows $paramUsize` + `setCellSelection`（若窗口存在）；`v(paramChanged) 1`；`setEPWTitle`；`deleteProgressWindow`；`paramU(size_1)=paramUsize-1`；`v(msg) = [eval format $t(mergeParamFile,doneMsg)]` = **"Merge completed"**；`pushUndo agn`（`:6819-6830`）。

### 5.4 文案

| key | 英文原文 | 中文 | 依据 |
|---|---|---|---|
| `mergeParamFile,selMsg` | `Select oto.ini` | 选择 oto.ini | `proc-text.tcl:479` |
| `mergeParamFile,startMsg` | `Merge start` | 开始合并 | `:480` |
| `mergeParamFile,doneMsg` | `Merge completed` | 合并完成 | `:481` |
| `file,mergeParamFile` | `Merge Another oto.ini` | 合并另一个 oto.ini | `setParam-text.tcl:9` |
| `.confm.fioErr` | `File I/O Error` | 文件 I/O 错误 | `proc-text.tcl:15` |

---

## 6. Version

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc Version {}` | `:8882`（**任务给的范围 8882-9036 里，Version 本身只占 8882-8886**，其余见附录） |
| 全局 | `global v sv t` | `:8883` |
| 控件 | `tk_messageBox`（无自建 toplevel） | `:8884-8885` |
| `-title` | `$t(Version,msg)` = **"Version"** | `:8884`；`proc-text.tcl:389` |
| `-message` | `"$sv(appname) version $sv(version)"` —— **字面量拼接，不走 t()**，小写 `version` 前后各一空格 | `:8885` |
| `-icon` | **未指定** → Tk 默认 `info`（Tk 库行为） | 无该选项 |
| `-type` | **未指定** → Tk 默认 `ok`（只有一个按钮） | 无该选项 |
| `-parent` | **未指定** | 无该选项 |
| 模态 | Tk `tk_messageBox` **库行为**：默认是对 `.`（或 -parent）的模态对话框 | Tk 库行为，非本程序指定 |
| 实际显示例（据 `main-window.png` 标题栏） | `setParam 4.0-b170506` → 弹框正文形如 `setParam version 4.0-b170506` | 截图标题栏 + `:8885` 拼接式（`sv(appname)`、`sv(version)` 的赋值行不在本次范围） |

---

## 7. 备注

### 7.1 英文文案表缺失/错用情况

- **本次范围内没有缺失的 key**：`estimateParam,*`（`proc-text.tcl:243-273`）、`readUstFile,*`（`:446-453`）、`mergeParamFile,*`（`:479-481`）、`doEstimateParam,*`（`:276-277`）、`Version,msg`（`:389`）、`initParamU,0..7`（`:392-399`）、`file,mergeParamFile`（`setParam-text.tcl:9`）、`tool,auto,estimateParam`（`setParam-text.tcl:78`）全部命中。
- **key 被错用（照抄，不要改）**：
  - `.ruWindow` 的窗口标题用 `t(.confm)` = "Confirmed"，但内容是“选 ust 并决定处理方式”，语义不符。
  - ust 文件对话框标题用 `t(readParamFile,selMsg)` = "Voice Configuration Parameter Selection"（那是 oto.ini 的标题）。
  - 取消按钮统一复用 `t(.confm.c)`，没有专属 key。
- **原文拼写错误（必须逐字保留）**：`Minimum Silence Durationn`（双 n）、`Overlap Estipation Target`、`Limit of Duplicate Number(0=Unlimited)`（括号前无空格）、`Merge Another oto.ini`（`oto.ini` 小写）。
- **硬编码、不走文案表**：`.progress` 的 `"now processing..."` / `"now merging..."` / `"now loading..."`；`"(sec)"` `"(db)"` `"(sec) = "` `"(sample)"`；错误正文 `"error: can not open $fn"`；Version 的 `"$sv(appname) version $sv(version)"`。
- `setParam-text.tcl:32` 的 `t(edit,estimateParam)` = "Parameter Automatic Estimation (for CV Diphones)"（**`Diphones` 首字母大写 D**）与本窗口标题里的 "CV diphones"（小写 d）**大小写不一致**，属两处不同 key，各自照抄。

### 7.2 平台差异

| 位置 | 差异 | 依据 |
|---|---|---|
| `.progress` 创建 | 非 Darwin：`-toolwindow 1` + `-topmost 1` + `grab set`；Darwin：三者都**不做** | `:6406-6409`、`:6422` |
| `.progress` 重入 | Darwin：已存在则 `v(progress)=0` + `wm deiconify` + return（mac 二次 progressbar 会崩）；非 Darwin：直接 return | `:6394-6402` |
| `.progress` 删除 | 非 Darwin 先 `grab release`，Darwin 直接 destroy | `:6447` |
| 推定完成 | Darwin 额外 `deleteProgressWindow`（"为什么 mac 上在 doEstimateParam 里删不掉"——源码注释） | `:6042` |
| `sv(appname)` 分支 | `OREMO`：跳过 `.do2` 创建、`makeRecListFromDir`、自动 `saveParamFile` 到 `oto.ini`、不 `resetDisplay`；非 OREMO：`resetDisplay` | `:6003`、`:6039-6049` |
| sox | `exec "./tools/sox/sox.exe"`，**硬编码 Windows 路径与 `./tools` 相对 cwd** | `:6144` |
| 滤波系数 | `./tools/lpf-4000-31.txt`、`./tools/hpf-2500-31.txt`，且 `pwFilterFreq` 计算后**未被使用**（死变量） | `:6127-6132` |

### 7.3 可能的 Tk 默认行为（源码未指定，重写时需显式决定）

1. **字体**：全部 `-font` 未指定 → `TkDefaultFont`（Windows: Segoe UI 9）。Avalonia 需自行选定等价字体（**源码无依据**）。
2. **entry 宽度**：未指定 → Tk 默认 20 字符。
3. **label 对齐**：未指定 `-anchor` → `center`；label 无 `-justify`。
4. **grid 默认 padx/pady = 0**，`-sticky` 默认 `""`（本窗口除 `.lq` 外全部显式给了 sticky）。
5. **toplevel 无 `wm protocol`** → 点 X 直接 destroy（Tk 默认）。`.epwindow` 点 X 只是关窗（不执行推定、不还原）。
6. **checkbutton 无 `-text`** → 空文字，只有勾选框。
7. **`tk_optionMenu`** 会创建 `.mwn`（menubutton）与 `.mwn.menu`（menu）两个 widget；menu 不参与布局。
8. **`ttk::progressbar`** `-maximum` 默认 100、`-orient` 默认 horizontal、`-mode determinate`（本处显式）。
9. **`tk_messageBox` / `tk_getOpenFile`** 均为 Tk 原生对话框，外观随平台；`-initialdir` 未指定 → 使用进程当前目录（Tk 库行为）。
10. **`tk_dialog`**（`_estimateParamAll` 的覆盖确认）是 Tk 内置 proc：按钮从索引 0 开始，`default=1` 表示第 1 个按钮（`$t(.confm.c)` = Cancel）为默认按钮；`question` 图标；返回被点按钮索引。
11. **`isExist`**（`:5045-5053`）是“窗口是否已存在”的判定（`winfo exists`），上文的“重入保护”都依赖它，**不是**“窗口是否可见”。

### 7.4 其他必须知道的源码事实/缺陷（不得“优化”）

1. `estimateParam` 的 `.al` 用 `pack $w` **无任何选项**，而内部全用 grid —— pack 与 grid 混用在不同容器里是合法的（`.al` 自己 grid，其父 pack 它）。
2. `.f20.do2` 在 OREMO 下不存在，`undo==0` 时 `configure` 会报错（§1.5）。
3. `estimate(hpfPattern)`/`estimate(lpfPattern)` 的**启动默认**与**Reset 默认**内容不同（`globalVar:338-339` vs `defaultEstimateParam:5463-5465`）。
4. `power(uttLength)`/`power(silLength)` 启动时用 `power(frameLength)=0.02` 计算，窗口内却用 `estimate(frameLength)=0.002`（§1.3.1 的 ⚠）。
5. `.efl` 的 validatecommand 用 `sec2samp $power(uttLengthSec) %P`（**顺序反了**：把“发声时长(秒)”当 sec、把“帧长”当帧长），语义上是在算“新帧长下 (sample) 数”，而入口参数命名容易误读。
6. `.efl` 要求 `%P > 0`，因此**无法清空**该输入框（空串会被 validate 拒绝，Tk 会拒绝这次编辑并响铃 —— Tk 库行为）。
7. `_estimateParamAll` 把空的 `power(silLengthSec)`/`power(uttLengthSec)` 置 0，但**不重算** `power(silLength)`/`power(uttLength)` → 抽样值可能仍是旧值。而正常路径下 entry 已被 validate 禁止清空，所以这段是防御性死代码。
8. `doEstimateParam` 的 `estimate(tmpWav)` = `"tmpFiltered.wav"` 是**相对路径**，落在进程当前目录，不是 `v(saveDir)`。
9. `mergeParamFile` 的 `notExistWav` 收集后**从未使用**（不报告“哪些 wav 缺失”）。
10. `mergeParamFile` 的进度文案分子用 `paramUsize`（总行数）代替 `cnt`（已完成数）。
11. `doReadUstFile` 结尾的 `set tmp [expr $paramUsize -1]` 是死代码。
12. `doReadUstFile` 的 alias 前缀匹配用**未转义的正则** `regexp "^$l"`。
13. `readUstFile` 与 `mergeParamFile` 里**所有**“修改前确认”代码都被注释掉了（`:6489-6494`、`:6639-6643`）→ 这两个操作会**静默覆盖**未保存的修改（虽然都 `pushUndo`，可撤销）。
14. `readUstFile` 用 `grab` 但**没有** `raise`/`focus`，且 `wm attributes -topmost 1` —— 组合效果是“置顶且吃事件”，但初始键盘焦点归属**未指定**。
15. `doEstimateParam` 里 `snack::sound sWork` 每次调用新建两个 sound 对象，循环内**没有**显式释放（依赖 Tcl 变量生命周期）。

---

## 附录：区间 8882-9036 内其余非 UI 过程（与重写的数据层直接相关）

任务把范围划到 9036，其中除 `Version`（8882-8886）外还有 5 个过程。它们没有控件，但是上面所有窗口的**数据契约**，故一并记录，避免遗漏：

| proc | 行号 | 作用 | 关键规则 |
|---|---|---|---|
| `listboxScroll {w d}` | `:8892-8896` | Windows 滚轮适配 | `$w yview scroll [expr -$d / 120] units`；注释：`+/-120` 是 Windows 单格滚轮的 `%D` 值。`d` 已为 0 时无动作 |
| `sec2samp {sec length}` | `:8901-8910` | 秒→sample | 任一为空→`0`；两者均 double→`int(double(sec)/length)`；否则 `-1` |
| `sec2u {r kind newVal}` | `:8915-8953` | 秒→UTAU 原音参数（毫秒，`cut3`） | `r<0` → `r=$v(listSeq)`；`newVal` 空→取 `paramS(r,kind)`；按需 `snd read` 并更新 `v(sndLength)`、非单声道转 Mono；S=`v*1000`；E 依 `v(setE)` 符号二分支；C/P/O=`(v-S)*1000` |
| `u2sec {kind r c}` | `:8959-8983` | UTAU 参数→秒（`cut6`） | S=`u/1000`；C/P/O=`u/1000+S`；E：`u>=0`→`v(sndLength)-u/1000`，`u<0`→`u/-1000+S`；`paramU(r,c)` 空按 0 |
| `initParamS {}` | `:8988-8992` | 清空 `paramS` | 仅 `array unset paramS` |
| `initParamU {{clean 0} {recList {}}}` | `:8997-9032` | 重建 `paramU` | `recList` 空则用 `v(recList)`；写表头 `paramU(0,0..7)` 为 `t(initParamU,*)`；`paramUsize=1`；`paramU(size_1)=0`；`clean` 为真则直接返回；否则逐 fid 写 `paramU(n,0)`、`paramU(n,R)=i`；非 OREMO 且有 `.entpwindow` → `configure -rows`；末尾 `paramU(size_1)=paramUsize-1` |
| `Version {}` | `:8882-8886` | 见 §6 | — |

`cut3 {val}`（`:8307`）与 `cut6 {val}`（`:8300`）在本次区间外，但被 `sec2u`/`u2sec` 调用：`cut3` = 保留 3 位小数、`cut6` = 保留 6 位小数（四舍五入/截断的精确实现对重写 `oto.ini` 数值一致性有影响，建议在对应分册中确认，本文标 **未在本次范围内核实**）。

---

## 控件清单核对（防遗漏）

`.epwindow`：1 frame（`.al`）+ 21 行 + 20 个 frame/控件组，逐个数：

- frame：`.al`、`.f0`、`.fs17`、`.fo17`、`.fp18`、`.fe18`、`.fe19`、`.f20` = **8 个**
- label：`lfl lflu lem lwl lwlSec lwn lhp chp llp clp lhi lhiu lul lulSec lulSamp lulSampu lkp lkpu llw llwu lmv lmvSec lsl lslSec lslSamp lslSampu lmc lmcSec lol lop lf0 l17` = **32 个**
- entry：`efl eem ewlSec ehp elp ehi eulSec ekp elw emvSec eslSec emcSec eol` = **13 个**
- checkbutton：`.f0.b`、`.fs17.b`、`.fo17.b`、`.fp18.b`、`.fe18.b`、`.fe19.b` = **6 个**
- button：`.f0.t`、`.bop`、`.fs17.t`、`.fo17.t`、`.fp18.t`、`.fe18.t`、`.fe19.t`、`.f20.do`、`.f20.do2`(条件)、`.f20.default`、`.f20.cancel` = **10~11 个**
- menubutton（optionMenu）：`.mwn` + 子 menu = **1 组**
- 合计 ≈ **70 个控件**，本文 §1.2 表已逐行覆盖全部（row 0-20）。

`.ruWindow`：3 label + 2 entry + 3 button = **8 个**，§4.2 全覆盖。

`.progress`：1 个 `ttk::progressbar`，§3.2 覆盖。
