# UI 逆向记录 04 — 搜索窗 / 缩放窗 / 范围播放窗 / 音频 I/O 窗 / 透明度窗

> 只读逆向记录，供 C#/Avalonia 1:1 重写。**凡源码未写明的，一律标“未指定”**，不做推断性“优化”。
>
> 事实来源与缩写：
> - `SRC` = `docs/reference-utf8/source_proc-setParam.tcl`
> - `PROC` = `setParam-english-4.0-b170506/message/proc-text.tcl`（英文文案表，实际字符串来源）
> - `SMAIN` = `setParam-english-4.0-b170506/message/setParam-text.tcl`（仅菜单项文案）
> - `GV` = `docs/reference-utf8/source_globalVar.tcl`（变量初值；辅助事实来源）
> - `MAIN` = `docs/reference-utf8/source_setParam.tcl`（toplevel 路径变量与初始绑定；辅助事实来源）
> - 截图 `docs/reference-old-ui/main-window.png`、`docs/reference-old-ui/param-table.png` **均未包含本文件涉及的任何对话框**，因此这 5 个窗口的像素尺寸、控件实际间距、字体渲染均无截图依据 → 像素级尺寸除源码显式值外一律“未指定”。

本次覆盖的 proc（含实际行界）：

| proc | 任务给定行界 | 实际内容行界 |
|---|---|---|
| `searchParam` | 4099-4322 | 4099-4135（4140-4266 为其回调） |
| `changeZoomX` | 4323-4326 | **4323-4349**（任务行界 4326 只到 `if [isExist ...]`，实际控件代码在 4327-4349） |
| `setPlayRange` | 4574-4760 | 4574-4612（4617 起为 `timingAdjMode` 等无关 proc） |
| `ioSettings` | 5058-5185 | 5058-5176 |
| `setAlphaWindow` | 10409-10484 | 10409-10428（含 `_changeAlpha`） |

---

# Find (searchParam)

## 窗口

- toplevel 名称：`.search`，来自 `set searchWindow .search`（`MAIN:333`），proc 内通过 `global searchWindow` 使用。
- `wm title`：`$t(searchParam,title)` = **"Find"**（`PROC:190`，调用点 `SRC:4109`）。
- `wm resizable`：**未设置** → Tk 默认允许双向缩放（1 1）。
- `wm geometry` / `wm minsize` / `wm maxsize`：**未设置** → 由窗口管理器按请求尺寸放置（位置未指定）。
- `wm protocol`：**未设置** → 系统关闭按钮走 Tk 默认行为（销毁该 toplevel）。
- Escape 绑定：`bind $searchWindow <Escape> "destroy $searchWindow"`（`SRC:4110`）。
- Return 绑定：`bind $searchWindow <Return> {doSearchParam $v(sdirection)}`（`SRC:4132`，绑定在 toplevel，非 entry）。
- 模态/父子关系：**无 `grab`、无 `transient`、无 `-topmost`** → 非模态、无父子归属（`SRC:4108-4134` 全文无相关命令）。
- 防二重启动：`if [winfo exists $searchWindow] { raise $searchWindow.f.e ; focus $searchWindow.f.e ; return }`（`SRC:4103-4107`）。
  - 注意：这里**不是**调用通用 `isExist`，而是把焦点送回 entry；对本 proc 其余 4 个窗口不同。
- 打开后 `raise $f.e`（`SRC:4133`）：`raise` 作用于非 toplevel 子窗口在 Tk 中无实际堆叠效果 → **无可见效果**（源码写了，但预期行为未指定）。
- 打开后 `focus $f.e`（`SRC:4134`）：键盘焦点落在搜索输入框。
- 入口：右键菜单 `$rclickMenuTable add command -label $t(edit,searchParam) -command searchParam`（`SRC:8856-8857`，文案 `SMAIN:28` = `"Find          (Ctrl+f)"`，中间 10 个空格，需原样保留）；主窗与 Table 的 `<Control-f>` 绑定（`MAIN:416`、`MAIN:870`）。

## 控件树与布局

层级（pack 顺序即创建/打包顺序）：

```
.search                                  toplevel
└─ .search.f                             frame          pack: -anchor nw        (SRC:4129)
   ├─ .search.f.e                        entry          pack: -side left -anchor nw (SRC:4126)
   ├─ .search.f.bs                       button         pack: -side left -anchor nw (SRC:4126)
   └─ .search.f.bc                       button         pack: -side left -anchor nw (SRC:4126)
├─ .search.f2                           labelframe     pack: -anchor nw -side left (SRC:4130)
│  ├─ .search.f2.rup                    radiobutton    pack: -side top -anchor nw (SRC:4127)
│  └─ .search.f2.rdown                  radiobutton    pack: -side top -anchor nw (SRC:4127)
└─ .search.f3                           labelframe     pack: -anchor nw -side left (SRC:4130)
   ├─ .search.f3.rMatch1                radiobutton    pack: -side top -anchor ne (SRC:4128)
   └─ .search.f3.rMatch2                radiobutton    pack: -side top -anchor ne (SRC:4128)
```

逐控件明细：

- `.search` — toplevel
  - 父容器：`.`（主窗）
  - 尺寸：未指定（无 geometry）；标题栏文字见上。
  - 背景色/字体/relief：未指定（Tk 默认）。
  - 布局：三个直接子窗 `f`（默认 side top）、`f2`（side left）、`f3`（side left）依次 pack；`f` 先打包占满首行，`f2`/`f3` 在其下方左侧并排。
  - **注意**：`f2`、`f3` 均以 `-side left` 打包，父容器剩余空间不足时按 Tk pack 规则压缩，无 `-fill`/`-expand` → 不随窗口放大而拉伸。

- `.search.f` — frame
  - 父容器：`.search`
  - pack：`-anchor nw`（`SRC:4129`）；无 `-side`（默认 top）、无 `-fill`/`-expand`/`-padx`/`-pady`。
  - 视觉：Tk frame 默认 `relief flat`、`borderwidth 0`、背景为系统默认 → 无可见边框。

- `.search.f.e` — entry
  - 父容器：`.search.f`
  - pack：`-side left -anchor nw`（`SRC:4126`）
  - 文本变量：`-textvar v(keyword)`
  - 宽度：`-wi 30` → `-width 30`（字符数）
  - 字体/前景/背景/relief/borderwidth/justify/state：未指定（Tk 默认；Windows 下 entry 默认 sunken 边框）
  - 行为：无 `-validate`（不做输入校验）；无 `<Return>` 局部绑定（Return 由 toplevel 绑定捕获）。

- `.search.f.bs` — button
  - 父容器：`.search.f`
  - pack：`-side left -anchor nw`
  - 文本：`$t(searchParam,search)` = **"Find"**（`PROC:191`，`SRC:4114`）
  - command：`doSearchParam $v(sdirection)`（`SRC:4114`，花括号内为延迟求值，点击时取当时值）
  - 尺寸/字体/relief/默认按钮属性（`-default`）：未指定（Tk 默认）。

- `.search.f.bc` — button
  - 父容器：`.search.f`
  - pack：`-side left -anchor nw`
  - 文本：`$t(.confm.c)` = **"Cancel"**（`PROC:21`，`SRC:4115`）
  - command：`destroy $searchWindow`（`SRC:4115`）
  - 其余：未指定。

- `.search.f2` — labelframe
  - 父容器：`.search`
  - pack：`-anchor nw -side left`（`SRC:4130`）
  - `-relief groove`（`SRC:4116`）
  - **无 `-text`** → 无标题文字（labelframe 顶部仅留边框，Tk 默认仍会为 label 预留位置/高度，具体像素未指定）
  - `-labelwidget`/`-font`/`-padx`/`-pady`/`-borderwidth`：未指定。

- `.search.f2.rup` — radiobutton
  - 父容器：`.search.f2`
  - pack：`-side top -anchor nw`（`SRC:4127`）
  - 变量：`-variable v(sdirection)`；值：`-value 0`（`SRC:4117-4118`）
  - 文本：`$t(searchParam,rup)` = **"Find Forward"**（`PROC:192`）
  - indicatoron/relief/字体：未指定（Tk radiobutton 默认 `relief flat`）。

- `.search.f2.rdown` — radiobutton
  - 父容器：`.search.f2`
  - pack：`-side top -anchor nw`
  - 变量：`v(sdirection)`；值：`-value 1`（`SRC:4119-4120`）
  - 文本：`$t(searchParam,rdown)` = **"Find Backward"**（`PROC:193`）

- `.search.f3` — labelframe
  - 父容器：`.search`
  - pack：`-anchor nw -side left`
  - `-relief groove`（`SRC:4121`）
  - **无 `-text`**
  - 其余：未指定。

- `.search.f3.rMatch1` — radiobutton
  - 父容器：`.search.f3`
  - pack：`-side top -anchor ne`（`SRC:4128`）→ 组内**右对齐**（与 f2 的 nw 左对齐不同）
  - 变量：`v(sMatch)`；值：`full`（`SRC:4122-4123`）
  - 文本：`$t(searchParam,rMatch1)` = **"Whole Match"**（`PROC:196`）

- `.search.f3.rMatch2` — radiobutton
  - 父容器：`.search.f3`
  - pack：`-side top -anchor ne`
  - 变量：`v(sMatch)`；值：`sub`（`SRC:4124-4125`）
  - 文本：`$t(searchParam,rMatch2)` = **"Partial Match"**（`PROC:197`）

- 窗口内**没有** label、checkbutton、optionMenu、scale、listbox、text、canvas、table；也没有 `-padx/-pady` 或分隔线 → 各子窗紧贴（间距 0 + 各自默认 borderwidth）。

## 默认值与数据

| 变量 | 默认值 | 取值/范围 | 初值位置 |
|---|---|---|---|
| `v(keyword)` | `""` | 任意字符串（无校验） | `MAIN:144`；另 `GV:182` 同名初值 `""` |
| `v(sdirection)` | `1` | `0`=Find Forward（向上/向文件头），`1`=Find Backward（向下/向文件尾） | `MAIN:142` |
| `v(sMatch)` | `full` | `full` / `sub` | `MAIN:143` |
| `paramUsize` | `0`（运行时为行数） | 整数 | `MAIN:155` |
| `paramUsizeC` | `8` | 整数，列数 | `MAIN:156` |

- 关键字匹配使用的数据源：全局数组 `paramU`（键为 `"$r,$c"`），以及 `paramUsize`（行数）、`paramUsizeC`（列数）。
- 默认方向为 `1`（Find Backward 选中），因此窗口打开后直接回车 = 向文件尾搜索。
- 文案与实际搜索方向的对应关系（源码事实，不做改写）：
  - `value 0` → `doSearchParam 0` → `doSearchParamPrev`（向行号减小方向）；
  - `value 1` → `doSearchParam 1` → `doSearchParamNext`（向行号增大方向）。
- 无单位、无范围校验；空关键字在 `full` 模式下会与空单元格相等（源码未排除空串）。

## 按钮/回调

### Find 按钮（`.search.f.bs`）与 `<Return>`（`SRC:4114`、`SRC:4132`）

两者代码完全相同：`doSearchParam $v(sdirection)`。

`doSearchParam {{direction 1}}`（`SRC:4140-4146`）：

- `direction` 为真（含 Tcl 任意非零/非 "false" 字符串）→ `doSearchParamNext`；为 0 → `doSearchParamPrev`。
- 注意：`direction` 传的是变量值，默认参数 1 仅在无参调用时生效（如 `Ctrl+g`/`Ctrl+n`，`MAIN:417-418`）。

`doSearchParamPrev`（`SRC:4151-4206`）逐字行为：

1. `if {$paramUsize <= 1} return` —— 行数 ≤1 直接返回（无提示）。
2. 取当前活动单元格：`set sel [.entpwindow.t index active]`；`sel == ""` 则返回。
3. 拆成 `rs`（行）、`cs`（列）。
4. 起点回退一格：`$cs > 1` 时 `incr cs -1`；否则 `cs = $paramUsizeC`（注意：设为 8，不是 7 → 第一轮内层循环从列 8 起，越界列 `paramU` 不存在会被 `array get` 跳过），并 `incr rs -1`。
   - 源码注释明确：写成 `$cs > 0` 会导致无法回退（`SRC:4161`）。
5. 第一轮：`for r=$rs; r>0; r--`，内层 `for c=$cs; c>=0; c--`；每行结束 `set cs $paramUsizeC`。命中条件：
   - `$v(sMatch)=="full"` 且 `$v(keyword)==$paramU($r,$c)`，或
   - `$v(sMatch)=="sub"` 且 `[string first $v(keyword) $paramU($r,$c)] >= 0`。
   - 命中后：`if {$c == 0} {incr c}`；`focus .entpwindow.t`；`jumpList .entpwindow.t 0 0 0 $r $c`；`return`。
6. 第二轮（环绕）：`for r=[expr $paramUsize-1]; r>=$rs; r--`，同上命中逻辑。
7. 仍未命中：`tk_messageBox -title $t(searchParam,doneTitle) -icon warning -message [eval format $t(searchParam,doneMsg)]`（`SRC:4199-4200`）→ 标题 **"Finished"**（`PROC:194`）、正文 **"Not Found."**（`PROC:195`）、图标 warning、**无 `-parent`**。
8. 之后：搜索窗仍存在则 `focus $searchWindow.f.e`，否则 `focus .entpwindow.t`（`SRC:4201-4205`）。

`doSearchParamNext`（`SRC:4211-4266`）：

1. 同样 `paramUsize <= 1` 返回、空 active 返回。
2. 起点前进一格：`$cs < $paramUsizeC` 时 `incr cs`；否则 `cs=0` 且 `incr rs`（注意边界：`cs==8` 时不换行，直接变成 9）。
3. 第一轮：`for r=$rs; r<$paramUsize; r++`，内层 `for c=$cs; c<$paramUsizeC; c++`；每行末 `set cs 0`。
4. 第二轮（环绕）：`for r=1; r<=$rs; r++`，同上；每行末 `set cs 0`。
5. 命中处理与未命中提示同上（`SRC:4259-4265`）。

`jumpList`（`SRC:9277-9291`）对搜索结果的最终影响：

- 以 `mode=0`（直接指定）调用，`r`/`c` 由搜索给出；`x`/`y` 传 0 但不参与。
- `paramUsize <= 0` 返回；`mode` 为 0 跳过 index 解析。
- **`if {$r == $v(listSeq) && $c == $v(listC)} return`** —— 命中的正是当前单元格时静默什么都不做（无提示）。
- **`if {$r < 1} return`** —— 第 0 行不跳转。
- 否则 `jumpRec $r $c $mode`（`SRC:3030-3051`）：切换选中单元格、更新 `v(msg)` 为 `"$row / $paramU(size_1)"`、若录音不同则 `readWavFile` + `Redraw all`（否则 `RedrawParam`），并按 `v(autoFocus)` 参数把波形横向滚动到该参数居中。

### Cancel 按钮（`.search.f.bc`）

- 仅 `destroy $searchWindow`（`SRC:4115`）：不恢复任何变量、不清空 `v(keyword)`、不改变 `v(sdirection)`/`v(sMatch)`。

### Escape

- `destroy $searchWindow`（`SRC:4110`），行为同 Cancel。

### 窗口关闭

- 无 `wm protocol` 覆盖 → WM_DELETE_WINDOW 走 Tk 默认销毁（未指定额外清理）。

## 备注

- `f2`、`f3` 两个 labelframe 都没有 `-text`：源码未给分组标题，重写时**不要**自行加 “Direction”/“Match” 之类标题。
- `raise $f.e`（`SRC:4133`）对非 toplevel 窗口在 Tk 中无堆叠效果；源码如此书写，效果标“未指定/无可见效果”。
- 两个 labelframe 内的 radiobutton 对齐 anchor 不同（f2=nw，f3=ne），截图缺失 → 视觉差异只能按 Tk 默认渲染，像素未指定。
- 搜索不扫描第 0 行（两 proc 的循环条件分别为 `r>0` 与 `r=1` 起）。
- `doSearchParamPrev` 中 `set cs $paramUsizeC`（=8）而合法列下标为 0..7，属源码既有行为，重写若“修正”为 7 会改变边界命中结果。
- 空关键字 + `sub` 模式：`[string first "" ...]` 恒为 0 → 命中首个有值单元格；空关键字 + `full` 模式只命中空值单元格。此为 Tcl 语义结果，源码未加防护。
- `tk_messageBox` 未指定 `-parent`/`-default` → 归属与默认按钮由平台决定（未指定）。
- 文案中 “Find Forward” 实际执行的是向文件头方向（Prev）搜索，即**文案与内部命名相反**；按文案原样保留。

---

# Zoom Rate Setting (changeZoomX)

> 任务给定行界 4323-4326 只覆盖到二重启动判断；**实际控件创建在 4327-4349**，本节按 4323-4349 全文记录。

## 窗口

- toplevel 名称：`.changeZoomWindow`（`MAIN:342`，注意赋值行尾有一个空格，变量值本身不含空格）。
- `wm title`：`$t(changeZoomX,title)` = **"Zoom Rate Setting"**（`PROC:312`，调用点 `SRC:4328`）。
- `wm resizable`：**未设置** → Tk 默认双向可缩放。
- `wm geometry` / `minsize`：**未设置** → 位置由 WM 决定（未指定）。
- `wm protocol`：**未设置**。
- Escape 绑定：`bind $changeZoomWindow <Escape> "destroy $changeZoomWindow"`（`SRC:4329`）。
- Return 绑定：`bind $changeZoomWindow <Return> { ... }`（`SRC:4339-4344`），绑定在 toplevel。
- 模态/父子关系：**无 grab / transient / topmost** → 非模态、无父子（`SRC:4326-4349` 无相关命令）。
- 防二重启动：`if [isExist $changeZoomWindow] return`（`SRC:4326`）；`isExist`（`SRC:5045-5053`）在已存在时 `raise` + `focus` 该窗口并返回 1。
- 入口：波形区右键菜单 `$rclickMenuZ add command -label $t(PopUpMenu,changeZoomX) -command {changeZoomX}`（`SRC:8825`）、菜单 `snack::menuCommand $t(show,zoomTitle) $t(PopUpMenu,changeZoomX) {changeZoomX}`（`SRC:9866`）；`t(PopUpMenu,changeZoomX)` = **"Zoom Rate Setting"**（`PROC:384`）。

## 控件树与布局

```
.changeZoomWindow                         toplevel（无容器，直接 grid 子窗）
├─ .changeZoomWindow.erate      entry    grid -row 0 -column 0                (SRC:4346)
├─ .changeZoomWindow.lunit      label    grid -row 0 -column 1                (SRC:4347)
└─ .changeZoomWindow.bchange    button   grid -row 1 -column 0 -sticky nsew   (SRC:4348)
```

- 容器：**无 frame**，三个控件直接挂在 toplevel 上并用 `grid`。无 `-padx/-pady`、无 `rowconfigure/columnconfigure` 权重 → 全部按请求尺寸，窗口尺寸 = 网格自然尺寸（像素值未指定）。
- `.changeZoomWindow.erate` — entry
  - 父容器：`.changeZoomWindow`
  - grid：`-row 0 -column 0`（无 `-sticky` → 居中于单元格）
  - 文本变量：`-textvar v(zoomRate)`
  - 宽度：`-wi 6` → 6 字符
  - 校验：`-validate key -vcmd {isDouble %P}`（`SRC:4331`）→ 每次按键校验“按后”的整串；`isDouble`（`SRC:5701-5707`）= `string is double` 且不含空格；**空串不通过**，因此无法清空输入框。
  - 字体/颜色/relief/justify：未指定。
- `.changeZoomWindow.lunit` — label
  - 父容器：`.changeZoomWindow`
  - grid：`-row 0 -column 1`
  - 文本：`$t(changeZoomX,unit)` = **"(unit=%. 100%=Show Whole Waveform)"**（`PROC:313`，`SRC:4332` 用 `"$t(...)"` 多套一层引号，结果相同）。
  - **原文含拼写问题 `%.`（疑似 `%` 之误）与多余空格，必须原样保留。**
  - 字体/颜色/anchor：未指定。
- `.changeZoomWindow.bchange` — button
  - 父容器：`.changeZoomWindow`
  - grid：`-row 1 -column 0 -sticky nsew`（只跨列 0，不 `-columnspan`）
  - 文本：`$t(changeZoomX,change)` = **"Change"**（`PROC:314`，`SRC:4333`）
  - command：见“按钮/回调”
  - 尺寸/relief/字体：未指定。
- 无 labelframe、checkbutton、scale、listbox、text、canvas、table。

## 默认值与数据

| 变量 | 默认值 | 范围 | 初值位置 |
|---|---|---|---|
| `v(zoomRate)` | `100` | 提交时钳制到 **100..10000**（`SRC:4334-4335`、`SRC:4340-4341`） | `GV:52`（注释：用户指定波形扩大率，单位 %） |
| `v(wavepps)` | `200` | 像素/秒 | `GV:47` |
| `v(showWhole)` | `1` | 1=始终整体显示，0=固定缩放 | `GV:49` |
| `v(cWidth)` | `500` | 波形画布宽度（像素） | `GV:167` |

- 单位：百分比（`100` = 波形全宽）。
- 校验：仅 `isDouble`（可输入小数）；数值边界在“Change/Return”时才钳制，输入过程中不钳制。
- 输入框最大 6 字符（含小数点/负号）；`10000` 恰为 5 字符，可输入。

## 按钮/回调

### Change 按钮（`.changeZoomWindow.bchange`，`SRC:4333-4338`）

1. `if {$v(zoomRate) < 100} {set v(zoomRate) 100}`
2. `if {$v(zoomRate) > 10000} {set v(zoomRate) 10000}`
3. `zoomX $v(zoomRate) 0` —— 以 `x=0`（波形最左端，`point2sec 0` 即视口左边对应时刻）为缩放锚点。
4. `destroy $changeZoomWindow` —— 无“应用/取消”区分，点一次即关闭。

### `<Return>`（`SRC:4339-4344`）

- 与按钮**逐字相同**的四步（源码重复两遍，未提取公共 proc）。
- 无焦点判断 → 只要焦点在本窗口（如 entry 内）按回车即触发。

### Escape

- `destroy`，不写回、不改 `v(zoomRate)`（输入框里已通过 textvar 实时改写了变量 → **“取消”并不真正回滚**；这是源码事实，重写要保留此行为）。

### 被调用的 `zoomX {zoom x}`（`SRC:4355-4389`）

- `v(sndLength) <= 0` → 直接返回（不做任何变更，窗口照旧 destroy）。
- `sec = point2sec $x`（`SRC:8288-8295`：`(wavepps * 滚动左端比例 + x)/wavepps`；本例 x=0）。
- 分支：
  - `zoom < 0` → `wavepps = 48000 / sndLength`（最大放大率），`showWhole=0`；
  - `zoom == 0` → `wavepps = cWidth / sndLength`，`showWhole=1`（始终整体显示）；
  - `zoom <= 100` → `wavepps = cWidth / sndLength`，`showWhole=0`；
  - 否则 `wavepps = cWidth / sndLength * zoom / 100`，`showWhole=0`。
- 回写 `v(zoomRate)`：`zoom<0` → `100*48000/cWidth`；`zoom<100` → `100`；否则 `zoom`（`SRC:4375-4381`）。
- 上限保护：`int(sndLength*wavepps) > 48000` 时把 `wavepps` 钳到 `48000/sndLength`（`SRC:4383-4385`）。
- 最后 `Redraw scale`，并 `$c xview moveto double(sec - x/wavepps)/sndLength`（`SRC:4387-4388`）。
- 由于对话框把 `zoomRate` 钳在 ≥100，`zoom==0` 与 `zoom<0` 分支**无法从本窗口触发**（源码其他入口可传负值）。

## 备注

- `v(zoomRate)` 由 `zoomX` 在其他路径被动改写（例：`zoom<0` 时写成 `100*48000/cWidth`），因此再次打开本窗口时 entry 显示的**不一定是上次输入值**，而是当前 `wavepps` 所对应的等效百分比。
- 任务给定行界 4326 会漏掉全部控件，已按 4349 补全；`zoomX`（4355-4389）虽不在给定行界内，但它是本窗口唯一的实际动作，故一并记录。
- entry 无法置空（`isDouble ""` 为假），删除到空会保留上一个合法字符（Tk 校验语义）。
- grid 无内边距，控件间距 = 各自默认 borderwidth，像素未指定；无截图。

---

# Region Play Settings (setPlayRange)

## 窗口

- toplevel 名称：`.playRangeWindow`（`MAIN:336`）。
- `wm title`：`$t(setPlayRange,title)` = **"Region Play Settings"**（`PROC:484`，`SRC:4579`）；菜单同文案 `t(option,setPlayRange)` = "Region Play Settings"（`SMAIN:71`）。
- `wm resizable`：**未设置** → Tk 默认可缩放。
- `wm geometry` / `minsize`：**未设置**（位置未指定）。
- `wm protocol`：**未设置**。
- Escape 绑定：`bind $playRangeWindow <Escape> "destroy $playRangeWindow"`（`SRC:4580`）。
- Return 绑定：**无**。
- 模态/父子关系：无 grab / transient / topmost → 非模态。
- 防二重启动：`if [isExist $playRangeWindow] return`（`SRC:4577`）→ 已存在则 raise+focus。
- 收尾：`raise $playRangeWindow`（`SRC:4610`）、`focus $playRangeWindow`（`SRC:4611`，焦点给 toplevel 本身，非具体控件）。
- 入口：菜单 `snack::menuCommand $t(option) $t(option,setPlayRange) setPlayRange`（`SRC:9913`）。
- 功能消费者：`Ctrl+F1..F5` → `playRange 1..5`（`MAIN:384-388`、`MAIN:880-884`）。

## 控件树与布局

```
.playRangeWindow                                  toplevel
├─ .playRangeWindow.lf1..lf5                      labelframe ×5
│  ├─ .lfN.ls   label      grid -row 0 -column 0
│  ├─ .lfN.le   label      grid -row 1 -column 0
│  ├─ .lfN.ss   optionMenu grid -row 0 -column 1
│  └─ .lfN.se   optionMenu grid -row 1 -column 1
└─ 外层 grid：lf1 (0,0)  lf2 (0,1)  lf3 (0,2)
              lf4 (1,0)  lf5 (1,1)  （(1,2) 空）
```

外层 grid（`SRC:4604-4608`）：

| 控件 | row | column |
|---|---|---|
| `.playRangeWindow.lf1` | 0 | 0 |
| `.playRangeWindow.lf2` | 0 | 1 |
| `.playRangeWindow.lf3` | 0 | 2 |
| `.playRangeWindow.lf4` | 1 | 0 |
| `.playRangeWindow.lf5` | 1 | 1 |

- 外层与内层 grid 均**无 `-sticky`**（控件居中于单元格）、无 `-padx/-pady`、无 `-columnspan`、无行列权重。
- `(1,2)` 列留空 → 第 2 行右侧出现一块与 lf3 同宽的空白（像素未指定）。

每个 `i`（1..5）循环内创建（`SRC:4583-4602`）：

- `.playRangeWindow.lf$i` — labelframe
  - 父容器：`.playRangeWindow`
  - `-text "Ctrl+F$i"` —— **硬编码字面量，不走 `t()`**，不翻译；实际为 `Ctrl+F1`…`Ctrl+F5`（`SRC:4584-4585`）
  - `-relief groove`
  - `-padx 5 -pady 5` —— labelframe 的**内部**留白（内容与边框之间 5px），不是外部间距
  - `-font`/`-labelanchor`/`-borderwidth`：未指定（Tk 默认 labelanchor nw）
  - 尺寸：未指定
- `.playRangeWindow.lf$i.ls` — label
  - 父容器：`.playRangeWindow.lf$i`；grid `-row 0 -column 0`
  - 文本：`$t(setPlayRange,start)` = **"Play Start Position"**（`PROC:485`，`SRC:4587`）
  - 字体/颜色/anchor：未指定
- `.playRangeWindow.lf$i.le` — label
  - grid `-row 1 -column 0`
  - 文本：`$t(setPlayRange,end)` = **"Play End Position"**（`PROC:486`，`SRC:4588`）
- `.playRangeWindow.lf$i.ss` — optionMenu（`tk_optionMenu` 生产的 menubutton + menu）
  - grid `-row 0 -column 1`
  - 关联变量：`v(setPlayRange,$i,start)`（`SRC:4590`）
  - 条目（value → label），顺序固定，`SRC:4590-4592`：

    | value | label（英文实际串） | 来源 |
    |---|---|---|
    | `0` | **"Head of File"** | `$t(setPlayRange,head)`（`PROC:487`） |
    | `1` | **"Left Blank"** | `$t(initParamU,1)`（`PROC:393`） |
    | `2` | **"Overlap"** | `$t(initParamU,2)`（`PROC:394`） |
    | `3` | **"Pre-utterance"** | `$t(initParamU,3)`（`PROC:395`） |
    | `4` | **"Consonant"** | `$t(initParamU,4)`（`PROC:396`） |
    | `5` | **"Right Blank"** | `$t(initParamU,5)`（`PROC:397`） |

  - 菜单本身：`tk_optionMenu` 默认 `-tearoff 0`；menubutton 宽度/relief/字体未指定。
- `.playRangeWindow.lf$i.se` — optionMenu
  - grid `-row 1 -column 1`
  - 关联变量：`v(setPlayRange,$i,end)`（`SRC:4594`）
  - 条目（`SRC:4594-4596`）：

    | value | label（英文实际串） | 来源 |
    |---|---|---|
    | `1` | **"Left Blank"** | `PROC:393` |
    | `2` | **"Overlap"** | `PROC:394` |
    | `3` | **"Pre-utterance"** | `PROC:395` |
    | `4` | **"Consonant"** | `PROC:396` |
    | `5` | **"Right Blank"** | `PROC:397` |
    | `6` | **"Tail of File"** | `$t(setPlayRange,tail)`（`PROC:488`） |

  - 注意：**开始位置无 `6`，结束位置无 `0`**；两列条数都是 6。
- 无 OK/Apply/Cancel 按钮，无 close 按钮，无说明文字（`t(setPlayRange,guide)` = `"* Ctrl+t...Play"`（`PROC:489`）**定义了但本窗口未使用**）。
- 无 entry/checkbutton/radiobutton/scale/listbox/text/canvas/table。

## 默认值与数据

窗口变量均为字符串，**值只是数字字符**（`"0"`…`"6"`）；消费端用 `string range ... 0 0` 取首字符。

| 变量 | 初值（`GV`） | 语义 |
|---|---|---|
| `v(setPlayRange,1,start)` | `"0 ファイル先頭"`（`GV:254`） | 文件开头 |
| `v(setPlayRange,1,end)` | `"1 左ブランク"`（`GV:255`） | 左 Blank |
| `v(setPlayRange,2,start)` | `"1 左ブランク"`（`GV:256`） | 左 Blank |
| `v(setPlayRange,2,end)` | `"2 overlap"`（`GV:257`） | Overlap |
| `v(setPlayRange,3,start)` | `"1 左ブランク"`（`GV:258`） | 左 Blank |
| `v(setPlayRange,3,end)` | `"3 先行発声"`（`GV:259`） | Pre-utterance |
| `v(setPlayRange,4,start)` | `"1 左ブランク"`（`GV:260`） | 左 Blank |
| `v(setPlayRange,4,end)` | `"4 固定範囲"`（`GV:261`） | Consonant（固定范围） |
| `v(setPlayRange,5,start)` | `"1 左ブランク"`（`GV:262`） | 左 Blank |
| `v(setPlayRange,5,end)` | `"5 右ブランク"`（`GV:263`） | 右 Blank |

- **重要（默认值与菜单项 value 不相等）**：初值是 `"数字 + 空格 + 日文标签"`，而 `tk_optionMenu` 的条目 value 是纯 `"0"`..`"6"`。因此首次打开窗口时变量不匹配任何条目 value；`tk_optionMenu` 在不匹配时如何显示（显示原字符串还是空白）属 Tk 内部实现，**版本相关，标“未指定/需实机验证”**。用户一旦选择任一条目，变量立刻变成纯数字串，之后匹配正常。
- 取值范围：开始 `0..5`；结束 `1..6`。
- 单位：**数字编号，非时间/毫秒**；实际毫秒位置由 `playRange` 换算。
- 验证规则：**无**（optionMenu 只能选，不校验一致性；允许 start=5 而 end=1 这种倒序组合，源码不拦截）。

### 数据消费（`playRange`，`SRC:4534-4569`）

- 参数：`playRange 番号`（Ctrl+F1..F5）或 `playRange sKind eKind`（波形中键，`MAIN:786-790`）。
- `paramUsize <= 0` 返回。
- 取 `sSeq = [string range "$v(setPlayRange,$fnum,start)" 0 0]`；`sSeq != 0 && sSeq != 6` 时 `sKind = c2kind $sSeq`。
- `paramS($ls,$sKind)` 存在 → `start = int(sampleRate * 该值)`；否则 `start = 0`。
- 同理 `eSeq`；`end` 初值 `-1`，存在则 `end = int(sampleRate * 该值)`。
- 最终 `togglePlay $start $end`。
- `c2kind`（`SRC:8332-8345`）：`1→S`、`2→O`、`3→P`、`4→C`、`5→E`、其他→空串（`0`/`6` 在 `playRange` 里被提前排除）。

## 按钮/回调

- **本窗口没有任何按钮**，也没有命令回调；改动通过 optionMenu 直接写入 `v(setPlayRange,$i,start/end)`，即时生效（无“确定/取消”语义）。
- Escape → `destroy $playRangeWindow`，已改的变量不回滚。
- 关闭（WM close）→ Tk 默认销毁。
- 打开/重复打开：`isExist` → raise + focus，不重建、不重置值。
- 与之相关的键盘触发（不在本窗口内）：`Ctrl+F1..F5` 调 `playRange 1..5`（`MAIN:384-388` 主窗、`MAIN:880-884` Table）。

## 备注

- labelframe 标题 `"Ctrl+F1"`…`"Ctrl+F5"` 是**未翻译硬编码**；英文文案表中不存在对应 key（不要去找 `t(setPlayRange,f1..f5)`）。
- `t(setPlayRange,guide)`（`PROC:489`，`"* Ctrl+t...Play"`）在本窗口未被引用 → 文案表“有 key 无控件”。
- `t(initParamU,*)` 与参数表列头共用（对照 `docs/reference-old-ui/param-table.png` 的列头 Voice / Left Blank / Overlap / Pre-utterance / Consonant / Right Blank / Alias / Comment），说明这些 label 与表格同源，重写时应共用一个枚举。
- 5 个分组在 3 列网格中形成 “3+2” 布局，右下角 (1,2) 留空；grid 无 sticky，labelframe 在各单元格内居中，导致第 2 行两个分组相对第 1 行整体居中而非左对齐（像素未指定）。
- 无截图，无法给出实际窗口像素尺寸。
- 源码未对 `fnum` 做范围校验，`playRange 6` 会读到不存在的 `v(setPlayRange,6,start)` 而报 Tcl 错误（重写可保留或明确处理——当前源码未定义行为）。

---

# Audio I/O Settings (ioSettings)

## 窗口

- toplevel 名称：`.iosettings`（`MAIN:332`）。
- `wm title`：`$t(ioSettings,title)` = **"Audio I/O Settings"**（`PROC:220`，`SRC:5063`）；菜单同文案 `t(option,ioSettings)` = "Audio I/O Settings"（`SMAIN:69`）。
- `wm resizable`：**未设置** → Tk 默认可缩放（但内部全为 pack `-anchor w` + 固定 `-width` 字符宽，拉伸只增加右侧空白）。
- `wm geometry` / `minsize`：**未设置**（位置未指定）。
- `wm protocol`：**未设置**。
- Escape 绑定：`bind $ioswindow <Escape> "destroy $ioswindow"`（`SRC:5064`）→ 等价于“放弃”（不写回、不调 `setIODevice`）。
- Return 绑定：**无**。
- 模态/父子关系：无 grab / transient / topmost → 非模态。
- 防二重启动：`if [isExist $ioswindow] return`（`SRC:5061`）→ raise + focus。
- 打开时刷新真实值（`SRC:5066-5071`）：
  - `dev(ingain) = [snack::audio record_gain]`
  - `dev(outgain) = [snack::audio play_gain]`
  - `dev(latency) = [snack::audio playLatency]`
  - `dev(sndBuffer) = [snd cget -buffersize]`
  - `dev(bgmBuffer) = [bgm cget -buffersize]`
- 随后 `array set dev_bk [array get dev]` 整组备份（`SRC:5073`）。
- 收尾：`raise $ioswindow`（`SRC:5174`）、`focus $ioswindow`（`SRC:5175`，焦点给 toplevel）。
- 入口：菜单 `snack::menuCommand $t(option) $t(option,ioSettings) ioSettings`（`SRC:9915`）。

## 控件树与布局

```
.iosettings                                toplevel
├─ .iosettings.f1   frame      pack -anchor w
│  ├─ .iosettings.f1.l    label       pack -side left  -width 12 -anchor w
│  └─ .iosettings.f1.in   optionMenu  pack -side left
├─ .iosettings.f2   frame      pack -anchor w
│  ├─ .iosettings.f2.l    label       pack -side left  -width 12 -anchor w
│  └─ .iosettings.f2.out  optionMenu  pack -side left
├─ .iosettings.f3   frame      pack -anchor w
│  ├─ .iosettings.f3.l    label   pack -side left  -width 28 -anchor w
│  ├─ .iosettings.f3.e    entry   pack -side left  -width 6, isDouble 校验
│  └─ .iosettings.f3.s    scale   pack -side left  -orient horiz 0..100 res 1 showvalue 0
├─ .iosettings.f4   frame      pack -anchor w
│  ├─ .iosettings.f4.l    label   -width 28 -anchor w
│  ├─ .iosettings.f4.e    entry   -width 6
│  └─ .iosettings.f4.s    scale   horiz 0..100 res 1 showvalue 0
├─ .iosettings.f5   frame      pack -anchor w
│  ├─ .iosettings.f5.l    label   -width 28 -anchor w
│  ├─ .iosettings.f5.e    entry   -width 6
│  └─ .iosettings.f5.u    label   "(msec)"
├─ .iosettings.f6   frame      pack -anchor w
│  ├─ .iosettings.f6.l    label   -width 28 -anchor w
│  ├─ .iosettings.f6.e    entry   -width 6
│  └─ .iosettings.f6.u    label   "(sample)"
├─ .iosettings.f7   frame      pack -anchor w
│  ├─ .iosettings.f7.l    label   -width 28 -anchor w
│  ├─ .iosettings.f7.e    entry   -width 6
│  └─ .iosettings.f7.u    label   "(sample)"
├─ .iosettings.fb   frame      pack -anchor w
│  ├─ .iosettings.fb.ok   button   pack -side left -padx 2
│  ├─ .iosettings.fb.ap   button   pack -side left -padx 2
│  └─ .iosettings.fb.cn   button   pack -side left -padx 2
└─ .iosettings.fm   frame      pack -anchor w
   ├─ .iosettings.fm.lm0   label  -fg red   pack -anchor w -side top
   ├─ .iosettings.fm.lm0b  label  -fg red   pack -anchor w -side top
   ├─ .iosettings.fm.lm1   label  -fg red   pack -anchor w -side top
   └─ .iosettings.fm.lm2   label  -fg red   pack -anchor w -side top
```

逐控件明细：

- `.iosettings` — toplevel
  - 所有 7+1+1 个 frame 均 `pack -anchor w`（`SRC:5088/5103/5112/5121/5129/5137/5145/5163/5172`），默认 `-side top` → 自上而下左对齐堆叠；无 `-fill`/`-expand`/`-padx`/`-pady`。
  - 间距仅来自各控件默认 borderwidth → 行距紧贴（像素未指定）。

- `.iosettings.f1` — frame（输入设备行）
  - `.f1.l` — label：`-text $t(ioSettings,inDev)` = **"Input Device: "**（`PROC:221`，**冒号后有 1 个尾随空格，必须保留**）；`-width 12 -anchor w`（`SRC:5085`）
  - `.f1.in` — optionMenu：`eval tk_optionMenu $f1.in dev(in) $devList`（`SRC:5086`）；变量 `dev(in)`；条目 = `[snack::audio inputDevices]` 每个元素经 `encoding convertfrom` 转 UTF-8 后的字符串，**value 与 label 均为同一设备名字符串**（无 value/text 二元组，`SRC:5077-5083`）；顺序 = Snack 返回顺序。
  - 两控件 `pack -side left`（同一命令，`SRC:5087`）。

- `.iosettings.f2` — frame（输出设备行）
  - `.f2.l` — label：**"Output Device: "**（`PROC:222`，含尾随空格）；`-width 12 -anchor w`
  - `.f2.out` — optionMenu：变量 `dev(out)`；条目 = `[snack::audio outputDevices]` 经 `encoding convertfrom`（`SRC:5091-5101`）。
  - `pack -side left`（`SRC:5102`）。

- `.iosettings.f3` — frame（输入增益）
  - `.f3.l` — label：**"Input Gain (device dependent): "**（`PROC:223`，含尾随空格）；`-width 28 -anchor w`（`SRC:5107`）
  - `.f3.e` — entry：`-textvar dev(ingain) -wi 6 -validate key -vcmd {isDouble %P}`（`SRC:5108`）
  - `.f3.s` — scale：`-variable dev(ingain) -orient horiz -from 0 -to 100 -res 1 -showvalue 0`（`SRC:5109-5110`）→ 水平、0..100、步进 1、**不显示数值**；长度/宽度/滑块尺寸未指定（Tk 默认按 `-length` 默认值）。
  - 三者 `pack -side left`（`SRC:5111`）。

- `.iosettings.f4` — frame（输出增益）
  - `.f4.l` — label：**"Output Gain (device dependent): "**（`PROC:224`，含尾随空格）；`-width 28 -anchor w`
  - `.f4.e` — entry `dev(outgain)`，width 6，isDouble（`SRC:5117`）
  - `.f4.s` — scale `dev(outgain)` 0..100 res 1 showvalue 0（`SRC:5118-5119`）

- `.iosettings.f5` — frame（延迟）
  - `.f5.l` — label：**"Latency(IT doesn't work on some devices): "**（`PROC:225`，含尾随空格；**原文大写 "IT" 与左括号紧贴 `Latency(`，不得“修正”**）；`-width 28 -anchor w`
  - `.f5.e` — entry `dev(latency)`，width 6，isDouble（`SRC:5126`）
  - `.f5.u` — label **"(msec)"** —— 硬编码（`SRC:5127`），非 `t()`
  - `pack -side left` 三个（`SRC:5128`）

- `.iosettings.f6` — frame（录音缓冲）
  - `.f6.l` — label：**"Buffer Size for Recording: "**（`PROC:226`，含尾随空格）；`-width 28 -anchor w`
  - `.f6.e` — entry `dev(sndBuffer)`，width 6，isDouble（`SRC:5134`）
  - `.f6.u` — label **"(sample)"**（硬编码，`SRC:5135`）

- `.iosettings.f7` — frame（BGM 缓冲）
  - `.f7.l` — label：**"Buffer Size for Guide-BGM: "**（`PROC:227`，含尾随空格）；`-width 28 -anchor w`
  - `.f7.e` — entry `dev(bgmBuffer)`，width 6，isDouble（`SRC:5142`）
  - `.f7.u` — label **"(sample)"**（`SRC:5143`）

- `.iosettings.fb` — frame（按钮行）
  - `.fb.ok` — button：**"OK"**（`$t(.confm.ok)`，`PROC:18`）
  - `.fb.ap` — button：**"Apply"**（`$t(.confm.apply)`，`PROC:19`）
  - `.fb.cn` — button：**"Cancel"**（`$t(.confm.c)`，`PROC:21`）
  - `pack $fb.ok $fb.ap $fb.cn -side left -padx 2`（`SRC:5162`）→ 同一条 pack 命令，三者都带左右 2px 外部间距。
  - 按钮尺寸/relief/默认按钮：未指定。

- `.iosettings.fm` — frame（说明文字）
  - `.fm.lm0` — label：**"* I recommend you keep default values."**（`PROC:228`），`-fg red`（`SRC:5167`）
  - `.fm.lm0b` — label：**"* Especially, DirectSound is unstable on Snack-lib. of Japanese Windows."**（`PROC:229`），`-fg red`
  - `.fm.lm1` — label：**"* Modifications are not applied untill pressing 'Apply' or 'OK' button."**（`PROC:230`，**原文拼写 `untill` 必须保留**），`-fg red`
  - `.fm.lm2` — label：`$t(ioSettings,comment2)` = **""**（空串，`PROC:231`）→ 仍创建了一个空 label 并占据一行高度（`SRC:5170`）
  - 四个 label 均 `pack -anchor w -side top`（`SRC:5171`，同一条命令）→ 逐行左对齐。
  - 字体/字号/换行（wraplength）：**未指定** → 长行不自动换行（`comment1`/`comment0b` 会撑宽窗口）。

- 无 checkbutton、radiobutton、listbox、text、canvas、table、labelframe。

## 默认值与数据

`dev` 数组（无 `GV` 初值；由 `audioSettings`（`MAIN:216`）在启动时建立，`ioSettings` 每次打开再刷新）：

| 键 | 窗口打开时的数据源 | 单位 | 范围（控件/代码） |
|---|---|---|---|
| `dev(in)` | 启动时 `inputDevices` 第 0 项（`SRC:4950`）；本窗不刷新（保持当前变量值） | — | 设备名字符串 |
| `dev(out)` | 启动时 `outputDevices` 第 0 项（`SRC:4951`）；本窗不刷新 | — | 设备名字符串 |
| `dev(ingain)` | `snack::audio record_gain`（`SRC:5067`） | Snack 定义（无单位标注） | entry 无钳制；scale 0..100，`-res 1` |
| `dev(outgain)` | `snack::audio play_gain`（`SRC:5068`） | 同上 | 同上 |
| `dev(latency)` | `snack::audio playLatency`（`SRC:5069`） | msec（label 明示） | entry 无钳制（可为负/小数） |
| `dev(sndBuffer)` | `[snd cget -buffersize]`（`SRC:5070`） | sample（label 明示） | entry 无钳制 |
| `dev(bgmBuffer)` | `[bgm cget -buffersize]`（`SRC:5071`） | sample（label 明示） | entry 无钳制 |

- `dev_bk` 数组：打开时整组快照（`SRC:5073`）；`array set` 不清理旧键 → 若 `dev` 后续键集合缩小，`dev_bk` 仍保留旧键（源码事实）。
- 校验规则：
  - 所有 entry 均 `-validate key -vcmd {isDouble %P}`（`SRC:5108/5117/5126/5134/5142`）；`isDouble` 拒绝空串、拒绝含空格（`SRC:5701-5707`）。
  - 无 min/max 校验，无整数强制（`dev(sndBuffer)`/`dev(bgmBuffer)`/`dev(latency)` 均可输入小数或负数，实际交给 Snack 时由库决定）。
  - gain 的 entry 与 scale 共享同一变量 → 双向同步由 Tk 自动完成；entry 输入 `55.5` 时 scale 显示受 `-res 1` 约束（Tk 行为，像素级呈现未指定）。
- 设备名编码：显示用 UTF-8（`encoding convertfrom`），写回设备时再与**原始字节串**比较后传 Snack（`SRC:4965-4979`），代码注释说明必须用原始编码（`SRC:4965-4967`）。重写时不要用显示串直接调用 API。

## 按钮/回调

### OK（`.iosettings.fb.ok`，`SRC:5149-5152`）

```
setIODevice
destroy $ioswindow
```

→ 写回设备后关闭，**不更新 `dev_bk`**（下次打开会重新刷新+备份）。

### Apply（`.iosettings.fb.ap`，`SRC:5153-5156`）

```
setIODevice
array set dev_bk [array get dev]   ;# 更新备份基线
```

→ 写回但不关闭。

### Cancel（`.iosettings.fb.cn`，`SRC:5157-5161`）

```
array set dev [array get dev_bk]   ;# 回滚变量
setIODevice                        ;# 把回滚值实际写回设备
destroy $ioswindow
```

→ **注意：Cancel 也会调用 `setIODevice`**（即把“旧值”重新应用到设备），不是纯 UI 关闭。

### `setIODevice`（`SRC:4963-4985`）

1. 遍历 `snack::audio inputDevices`，若 `dev(in) == [encoding convertfrom $dname]` → `snack::audio selectInput $dname` 并 break（不匹配则不改输入设备）。
2. 遍历 `outputDevices` 同理 → `selectOutput`。
3. `snack::audio record_gain $dev(ingain)`
4. `snack::audio play_gain $dev(outgain)`
5. `snack::audio playLatency $dev(latency)`
6. `snd configure -buffersize $dev(sndBuffer)`
7. `bgm configure -buffersize $dev(bgmBuffer)`
- 无 try/catch、无返回值、无成功提示。

### Escape（`SRC:5064`）

- 仅 `destroy $ioswindow`：**不调用 `setIODevice`、不回滚 `dev`** —— 但注意 entry/scale 已通过 textvar 实时改写 `dev(...)`，因此 Escape 后变量里是新值、设备仍是旧值，直到下一次别处调用 `setIODevice`。此不一致为源码既有行为，重写需决定保留（记录为“源码语义”）。

### 窗口关闭（WM close）

- 无 `wm protocol` → Tk 默认销毁，同上，不写回。

## 备注

- 英文文案中 `t(ioSettings,latency)` 的 `"Latency(IT doesn't work on some devices): "` 大小写/括号/尾随空格皆异常但为原文；`comment1` 的 `untill` 亦为原文拼写错误。重写必须逐字符复刻。
- `comment2` 为空串（`PROC:231`），却仍创建 label → 存在一条空行占位；是否需要保留由 1:1 要求决定（源码是保留的）。
- `label -width 12/28` 的单位是**字符数（average char width）**，不是像素；对中日文混排/字体变化敏感，Avalonia 重写需用等宽约束或固定像素换算，否则两列对不齐。
- 若 `[snack::audio inputDevices]` 或 `outputDevices` 返回空列表，`eval tk_optionMenu $f1.in dev(in)` 会因缺少 `firstValue` 参数抛出 Tcl 错误（`tk_optionMenu` 至少需一个条目）→ 源码无空列表保护。
- 所有 frame 与子控件均为 `-anchor w` 的左对齐流式布局，无 grid、无权重、无分隔线、无 group box。
- 无截图 → 窗口像素尺寸、行距、按钮大小均未指定。
- 设备名顺序完全取决于 Snack 返回顺序，源码未排序。

---

# Transparency Setting (setAlphaWindow)

## 窗口

- toplevel 名称：`.alphaWindow`（`MAIN:344`）。
- `wm title`：`$t(setAlphaWindow,title)` = **"Transparency Setting"**（`PROC:533`，`SRC:10414`）。
- `wm attributes`：`-topmost 1 -toolwindow 1`（`SRC:10415`）→ **置顶**且为工具窗口（Windows 下：不占任务栏、标题栏更小，具体外观由平台决定 → 像素未指定）。
- `wm resizable $alphaWindow 0 0`（`SRC:10421`）→ **不可缩放**（宽高均固定）。
- `wm geometry`：显式计算并设置（见下），**不是** `wm geometry` 默认放置。
- Escape 绑定：`bind $alphaWindow <Escape> "destroy $alphaWindow"`（`SRC:10416`）。
- Return 绑定：**无**。
- 模态/父子关系：无 grab、无 transient → 非模态；但 `-topmost 1` 使其始终浮于其他窗口之上。
- 防二重启动：`if [isExist $alphaWindow] return`（`SRC:10411`）→ raise + focus。
- 入口：波形右键菜单 `$rclickMenu add command -label $t(PopUpMenu,setAlpha) -command setAlphaWindow`（`SRC:8802`，文案 `t(PopUpMenu,setAlpha)` = **"Set Transparency Rate"**，`PROC:386`）；菜单 `snack::menuCommand $t(show) $t(PopUpMenu,setAlpha) setAlphaWindow`（`SRC:9888`）。

### 位置计算（逐字，`SRC:10417-10420`）

```tcl
set topg [split [wm geometry .] "x+"]
set x [expr ([lindex $topg 0] + [lindex $topg 2]) / 2]
set y [expr ([lindex $topg 1] + [lindex $topg 3]) / 2]
wm geometry $alphaWindow "+$x+$y"
```

- `[wm geometry .]` 形如 `"642x359+10+20"`，按字符 `x` 与 `+` 切分 → `{642 359 10 20}`。
- `x = (宽 + 左偏移) / 2`，`y = (高 + 上偏移) / 2` —— **不是真正的窗口中心**（真正中心应为 `左 + 宽/2`）；例如 642x359+10+20 → `+326+189`。
- 只设置位置（`+x+y`），不设置尺寸 → 尺寸由 scale 自然尺寸决定。
- 若主窗几何串含负偏移（如 `+-8+-8`），`split ... "x+"` 会切出空元素 → 计算可能出错；源码无防护（未指定/边界未定义）。

## 控件树与布局

```
.alphaWindow                          toplevel（-topmost 1 -toolwindow 1）
└─ .alphaWindow.s   scale   pack（默认 -side top，无 fill/expand/padx/pady）   (SRC:10423)
```

- `.alphaWindow.s` — scale
  - 父容器：`.alphaWindow`
  - pack：`pack $alphaWindow.s`（`SRC:10423`）→ 仅默认值：`-side top`、无 `-fill`/`-expand`/`-anchor`/`-padx`/`-pady`。
  - 方向：`-orient horiz`
  - 变量：`-variable v(alpha)`
  - 范围：`-from 0.1 -to 1`
  - 分辨率/步进：`-res 0.01`
  - 显示数值：`-showvalue 1` → 滑块旁显示当前值（Tk 默认以 `-digits`/格式显示，小数位数未指定）
  - 回调：`-command _changeAlpha`（拖动时持续触发）
  - 长度（`-length`）、宽度（`-width`）、滑块尺寸（`-sliderlength`）、`-tickinterval`、字体/颜色：**全部未指定** → Tk 默认值。
- 窗口内**只有 1 个控件**：无 label、button、frame、labelframe。
- **没有“确定/关闭”按钮**：只能 Escape 或系统关闭。

## 默认值与数据

| 变量 | 默认值 | 范围 | 初值位置 |
|---|---|---|---|
| `v(alpha)` | `1` | scale 约束 **0.1 … 1**，步进 0.01；1=完全不透明，0=完全透明（`GV:51` 注释） | `GV:51` |

- 单位：无（0..1 的无量纲不透明度）。
- 验证规则：仅 scale 的 `-from/-to/-res` 约束；`_changeAlpha` **不做任何钳制**，直接把收到的 `val` 传给 `wm attributes`。
- 启动时主窗透明度应用：`wm attributes . -alpha $v(alpha)`（`MAIN:349`）。
- 注意：scale 下限是 **0.1**，源码无法通过本窗口调到 0（完全透明）；`v(alpha)` 若被外部设为 0，scale 会显示/钳制到 0.1 区间（Tk 行为）。

## 按钮/回调

- 本窗口无按钮。唯一回调为 scale 的 `-command`：

### `_changeAlpha {val}`（`SRC:10425-10428`）

```tcl
wm attributes .           -alpha $val
wm attributes .entpwindow -alpha $val
```

- 同时把主窗 `.` 与参数表窗 `.entpwindow` 设为同一透明度。
- **不写 `v(alpha)`**（变量由 scale 的 `-variable` 自动维护）。
- 不检查 `.entpwindow` 是否存在 —— 若该 toplevel 尚未创建，`wm attributes` 会抛 Tcl 错误（源码无 `winfo exists` 保护）。
- 无持久化：窗口销毁后 `v(alpha)` 保留数值（若被保存机制写入 ini 则下次启动生效；本 proc 内无保存动作）。

### Escape

- `destroy $alphaWindow`：透明度**不回滚**（已实时应用），`v(alpha)` 保持当前滑块值。

### 窗口关闭（WM close）

- 无 `wm protocol` → Tk 默认销毁；同样不回滚。

## 备注

- 这是 5 个窗口里唯一显式设置 `-topmost`、`-toolwindow`、`-resizable 0 0`、显式 `geometry` 的窗口。
- 位置公式是“宽/2 + 左/2”，非居中；重写若要 1:1 必须复刻该公式（而不是用居中 API），否则位置不同。
- 无截图 → scale 实际长度/窗口像素尺寸未指定。
- 文案表里有 `t(PopUpMenu,setAlpha)`（菜单项 "Set Transparency Rate"）与 `t(setAlphaWindow,title)`（窗口标题 "Transparency Setting"）两个不同字符串，勿混用。
- 透明度只作用于两个固定 toplevel，其他对话框（含本文件其余 4 个）未设置 `-alpha` → 不受影响。

---

## 全局备注（跨 5 个 proc）

- **文案 key 完备性**：5 个窗口用到的 key 在 `PROC` 中全部存在，无缺失；`setParam-text.tcl` 只提供菜单项文案（`SMAIN:28/69/71`）。
- **未使用/多余 key**：`t(setPlayRange,guide)`（`PROC:489`）定义了但未在任何窗口使用。
- **硬编码非翻译串**（英文表里没有、也不应翻译）：
  - `"Ctrl+F1"`…`"Ctrl+F5"`（`SRC:4584`）
  - `"(msec)"`、`"(sample)"`（`SRC:5127/5135/5143`）
  - `"$row / $paramU(size_1)"`（`jumpRec` 消息，`SRC:3036`）
- **toplevel 路径来源**：全部在 `MAIN:332-344` 一次性赋值，proc 内只 `global` 引用；重写时这些名字就是窗口标识（用于“已存在则 raise+focus”的判重）。
- **窗口生命周期统一模式**：`isExist` → 已存在则 raise+focus 并 return；不存在则 `toplevel` + `wm title` + `<Escape> destroy`（searchParam 用 `winfo exists` 变体）。
- **平台差异（未在源码中处理的）**：
  - 字体：全部 `-font` 未指定 → Tk 默认字体（Windows 为 `TkDefaultFont`，随 DPI 缩放）；Avalonia 需显式定义等效字体/字号，像素才可复现。
  - `label -width` 为字符单位；`entry -width` 为字符单位；`-padx 2` 为像素。
  - `tk_optionMenu` 在 Tk 8.6 下由 `tk_optionMenu` 过程生成 menubutton+menu，其初始显示逻辑依赖变量是否匹配条目 value（见 `setPlayRange` 备注）。
  - `wm attributes -toolwindow` 为 Windows 专有语义（macOS/X11 忽略或不同）。
- **缺口清单（源码无依据、重写不得臆造）**：
  1. 所有窗口的实际像素宽高、控件间距（除 `-padx 2`/labelframe `-padx 5 -pady 5`/`-width` 字符数外）。
  2. 所有字体、字号、前景色（除 3 处 `-fg red`）、背景色、边框宽度。
  3. `changeZoomX` 的窗口初始位置、`setPlayRange` 的窗口初始位置。
  4. `alphaWindow` 的 scale 长度与窗口尺寸。
  5. `tk_optionMenu` 变量不匹配时的 menubutton 显示文本。
  6. 各窗口在缺少设备列表/缺 `.entpwindow` 时的错误表现（源码未定义）。
