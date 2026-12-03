# 0. 本文档约定（先读）

## 0.1 事实来源与行号

| 代号 | 路径 | 说明 |
|---|---|---|
| **A** | `docs/reference-utf8/source_proc-setParam.tcl` | 旧版 `proc-setParam.tcl` 的 UTF-8 转写，行号与原始文件一致（本任务全部代码引用均指此文件） |
| **P** | `setParam-english-4.0-b170506/message/proc-text.tcl` | 英文文案表（**Shift-JIS/cp932 编码，542 行**）。逐行核对了 `docs/reference-utf8/message_proc-text.tcl`（同内容 UTF-8 副本），**行号完全一致**，故下文 `proc-text.tcl:NNN` 两种写法等价 |
| **S** | `setParam-english-4.0-b170506/message/setParam-text.tcl` | 英文菜单文案表（Shift-JIS/cp932，111 行；UTF-8 副本 `message_setParam-text.tcl` 行号一致） |
| **G** | `docs/reference-utf8/source_globalVar.tcl` | 全局变量/数组初值（`globalVar.tcl`） |
| **M** | `docs/reference-utf8/source_setParam.tcl` | 主程序（窗口名、启动初值、按键绑定、菜单） |

> 注意：`message/proc-text.tcl` 与 `message/setParam-text.tcl` 不是 UTF-8，直接用 UTF-8 读取会失败；本文所有英文串取自同行的 UTF-8 副本，已逐条比对行号。

## 0.2 关于「逐像素」

两个旧版截图 `docs/reference-old-ui/main-window.png`（642×359）与 `param-table.png`（820×362）**只拍到主窗口与参数表，没有拍到本文档的 6 个对话框**，因此这 6 个窗口没有任何像素参照图。本文的几何信息全部来自源码里的 `pack`/`grid` 参数；凡源码没有显式写出的（字体、颜色、边框、精确像素宽高、窗口坐标），一律写 **未指定**，只在「推算」小节里给出由 Tk 布局规则必然推出的结果，并明确标注为推算。

## 0.3 全局「未指定」项（适用于本文所有控件）

以下属性在 6 个 proc 里**一次都没有显式设置**，全部取 Tk 平台默认值。源码中不存在 `tk_setPalette`、`option add *Font`、`ttk::style` 等全局覆盖（已全文件检索确认；`M:114` 的 `ttk::style theme use clam` 是注释行），`proc-setParam.tcl:820-833` 只创建了 `bigkfont/kfont/smallkfont` 三个命名字体，**未用于这些对话框**。因此：

- **字体（family/size/weight）**：未指定 → Tk 系统默认字体（Windows 上为系统 UI 默认字体，源码未指定具体族名与磅值）。
- **前景色 / 背景色**：未指定 → Tk 系统默认。
- **relief / borderwidth / highlightthickness**：未指定 → Tk 控件默认（label/frame/radiobutton/checkbutton 为平面类默认，entry 为凹陷类默认，button 为凸起类默认；具体数值源码未指定）。
- **窗口 icon / 初始几何（geometry、x/y 位置）**：未指定 → 由窗口管理器决定。
- **光标（cursor）**：未指定。

因此每节里的「控件属性表」把字体/颜色/relief 统一记为 `未指定`，不再重复解释。

## 0.4 窗口的打开/关闭语义（影响所有窗口）

- 每个窗口开头都调用 `if [isExist $win] return`（`proc-setParam.tcl:5045-5053`）：若窗口已存在，则 `raise` + `focus` 后**直接返回**，即「单例窗口」，不会开第二个。
- 每个窗口都 `bind $win <Escape> "destroy $win"`。Tk 中子控件的 bindtags 含其 toplevel，所以焦点停在 entry/按钮上时按 Escape **同样**会销毁窗口（不是只对窗口空白处生效）。
- 都**没有** `wm protocol`（关闭按钮走 Tk 默认：销毁该 toplevel）、**没有** `wm transient`、**没有** `grab`（即**非模态**；唯一例外是 `cutBlankConfirm` 用的 `tk_dialog`，其模态/grab 行为由 Tk 库实现，本次未核实）。
- 都**没有** `wm resizable`，除 `zeroCross` 与 `autoFocusSettings` 显式 `wm resizable 0 0`。

## 0.5 参数表列号对照（changeCell / changeAlias 的行为依赖它）

`paramU(r,c)` 的列号（`proc-setParam.tcl:8314-8345` 的 `kind2c`/`c2kind`，以及 `param-table.png` 表头）：

| c | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|---|
| 含义 | Voice(fid, wav 文件名) | Left Blank (S) | Overlap (O) | Pre-utterance (P) | Consonant (C) | Right Blank (E) | Alias | Comment |

- 第 1–5 列的单位是 **msec**（整数），第 6/7 列是**字符串**；`paramS(r,kind)` 是按秒的浮点，`paramU2paramS`/`paramS2paramU`（`proc-setParam.tcl:8351-8375`）在两者之间换算。
- 行号 `r`：第 0 行是表头，数据行从 1 到 `paramUsize-1`。

---

# Change about Selected Cells（变更选中单元格） (changeCell)

主窗口入口：参数表右键菜单 `Change The Values in the Selection (Ctrl+m)`（`S:31`；`proc-setParam.tcl:8863-8864`）与参数表上的按键绑定 `<Control-m>`（`M:875`）。数据行数 `paramUsize` 为 0 时源码未做拦截（**未指定**空表时的行为）。

## 窗口

- **toplevel 名称**：`.chaWindow`，来自 `chCell(w)`（`G:268`）；`toplevel $chCell(w)`（`A:1718`）。
- **wm title**：`$t(changeCell,title)` = `Change about Selected Cells`（`P:465`，中文：变更选中单元格）。`A:1719`。
- **resizable**：未调用 `wm resizable` → Tk 默认**可缩放**（两向均可）。
- **protocol**：未设置 → Tk 默认（关闭按钮销毁窗口，无确认）。
- **Escape 绑定**：`bind $chCell(w) <Escape> "destroy $chCell(w)"`（`A:1720`）。
- **模态/父子关系**：独立 toplevel，父窗口为 `.`（缺省 master）；**无** `wm transient`、**无** `grab` → **非模态**；末尾 `raise $chCell(w)`（`A:1784`）与 `focus $chCell(w)`（`A:1785`）。
- **重入保护**：`if [isExist $chCell(w)] return`（`A:1717`）→ 已开着就 raise+focus 后返回。

## 控件树与布局

创建顺序 = pack 顺序（自顶向下）。`frame` 的 `-padx 5 -pady 5` 是 **frame 的内边距**（内容距 frame 边界 5px），`pack` 本身无 `-padx/-pady`。

```
.chaWindow                         toplevel（.chaWindow）
├─ .chaWindow.f                    frame  pack: 无任何选项（side=top, fill=none, expand=0, anchor=center）；-padx 5 -pady 5
│   ├─ .chaWindow.f.r1             radiobutton  grid row0 col0（无 sticky/padx/pady）  -variable chCell(ccMode) -value  1  -text "Addition"（加算）
│   ├─ .chaWindow.f.r2             radiobutton  grid row0 col1                          -variable chCell(ccMode) -value -1  -text "Subtraction"（减算）
│   ├─ .chaWindow.f.r3             radiobutton  grid row0 col2                          -variable chCell(ccMode) -value  0  -text "Set to"（设为）
│   └─ .chaWindow.f.r4             radiobutton  grid row0 col3                          -variable chCell(ccMode) -value  2  -text "Convert to Integer"（取整）
│        （4 个 radio 由单条 `grid $f.r1 $f.r2 $f.r3 $f.r4` 排成一行 4 列，A:1729）
├─ .chaWindow.f1                   frame  pack: 无选项；-padx 5 -pady 5
│   ├─ .chaWindow.f1.l             label   grid row0 col0（无 sticky）  -text "Value: "（值：；注意结尾有一个空格，P:470）
│   └─ .chaWindow.f1.e             entry   grid row0 col1（无 sticky）  -textvar chCell(ccVal) -validate all -validatecommand {...}（宽度未指定→Tk 默认 20 字符）
├─ .chaWindow.f2                   frame  pack: 无选项；-padx 5 -pady 5
│   └─ .chaWindow.f2.l             label   grid 单控件（row0 col0，无 sticky）  -text "<Scope Restriction>"（作用范围限制；P:471）
├─ .chaWindow.f3                   frame  pack: 无选项；-padx 5 -pady 5
│   ├─ .chaWindow.f3.r1            radiobutton  grid row0 col0  -variable chCell(restrictMode) -value 1  -text "Unrestricted"（无限制）
│   ├─ .chaWindow.f3.r2            radiobutton  grid row0 col1  -variable chCell(restrictMode) -value 2  -text "equal"（相等；英文原文小写 e）
│   ├─ .chaWindow.f3.r3            radiobutton  grid row0 col2  -variable chCell(restrictMode) -value 3  -text "Greater than or Equal"（大于等于）
│   └─ .chaWindow.f3.r4            radiobutton  grid row0 col3  -variable chCell(restrictMode) -value 4  -text "Less than of Equal"（小于等于；英文原文如此，语法错误照抄）
│        （单条 `grid $f3.r1 $f3.r2 $f3.r3 $f3.r4`，A:1755）
├─ .chaWindow.f4                   frame  pack: 无选项；-padx 5 -pady 5
│   ├─ .chaWindow.f4.l             label   grid row0 col0  -text "Restiction Value: "（限制值：；原文拼写 "Restiction" 为错别字，且结尾有空格，P:476）
│   └─ .chaWindow.f4.e             entry   grid row0 col1  -textvar chCell(rVal) -validate all -validatecommand {...}
└─ .chaWindow.f5                   frame  pack: 无选项；-padx 5 -pady 5
    ├─ .chaWindow.f5.r             button  grid row0 col0（无 sticky）  -text "Go"（执行；P:20）
    └─ .chaWindow.f5.cancel        button  grid row0 col1（无 sticky）  -text "Cancel"（取消；P:21）
```

补充像素/布局事实：

- `f`、`f1`…`f5` 五个分组之间的垂直间距 = 5(上一 frame 的 `-pady`) + 5(下一 frame 的 `-pady`) = **10px**；水平方向 frame 各自居中（`pack` 默认 `anchor=center`），所以五行的左边并不对齐，**各 frame 按自身内容宽度独立居中**。
- 组内 `grid` 全部**无 `-padx/-pady`**，即控件紧贴彼此的单元格边界（Tk 网格默认间距 0）；`label` 与 `entry` 之间没有空隙。
- radiobutton 同一行 `grid` 且列宽自适应：4 个 radio 之间的水平间隔为 0。
- `entry` 宽度取 Tk 默认（20 字符宽，源码未显式设 `-width`）。
- 整个窗口没有设 `geometry`，尺寸由内容决定：宽度 ≈ 最宽那个 frame（`f3` 的 4 个 radio 一行 / `f5` 的两个按钮一行）；高度 ≈ 5 组 frame 高度之和。

### 控件属性表

| Tk 路径 | 类型 | 字体 | 颜色 | relief / 边框 | 状态/其他 |
|---|---|---|---|---|---|
| `.chaWindow` | toplevel | 未指定 | 未指定 | 未指定 | 可缩放，非模态 |
| `.chaWindow.f` | frame | 未指定 | 未指定 | 未指定 | `-padx 5 -pady 5` |
| `.chaWindow.f.r1`～`.r4` | radiobutton | 未指定 | 未指定 | 未指定 | 无 `-command`；初值选中项由 `chCell(ccMode)=1` 决定 → `.r1` 选中 |
| `.chaWindow.f1` | frame | 未指定 | 未指定 | 未指定 | `-padx 5 -pady 5` |
| `.chaWindow.f1.l` | label | 未指定 | 未指定 | 未指定 | 静态文本 |
| `.chaWindow.f1.e` | entry | 未指定 | 未指定 | 未指定 | `-validate all`，初始值 `0`；打开时 `focus`（`A:1742`） |
| `.chaWindow.f2` | frame | 未指定 | 未指定 | 未指定 | `-padx 5 -pady 5` |
| `.chaWindow.f2.l` | label | 未指定 | 未指定 | 未指定 | 作小标题用 |
| `.chaWindow.f3` | frame | 未指定 | 未指定 | 未指定 | `-padx 5 -pady 5` |
| `.chaWindow.f3.r1`～`.r4` | radiobutton | 未指定 | 未指定 | 未指定 | 无 `-command`；`restrictMode=1` → `.r1` 选中 |
| `.chaWindow.f4` | frame | 未指定 | 未指定 | 未指定 | `-padx 5 -pady 5` |
| `.chaWindow.f4.l` | label | 未指定 | 未指定 | 未指定 | 静态文本 |
| `.chaWindow.f4.e` | entry | 未指定 | 未指定 | 未指定 | `-validate all`，初始值 `0` |
| `.chaWindow.f5` | frame | 未指定 | 未指定 | 未指定 | `-padx 5 -pady 5` |
| `.chaWindow.f5.r` | button | 未指定 | 未指定 | 未指定 | 无 `-default`（回车不触发） |
| `.chaWindow.f5.cancel` | button | 未指定 | 未指定 | 未指定 | 无 `-default` |

## 默认值与数据

全部来自 `globalVar.tcl:266-274`（`array unset chCell` 后逐项赋初值）：

| 变量 | 初值 | 含义/范围 | 出处 |
|---|---|---|---|
| `chCell(w)` | `.chaWindow` | 窗口路径 | `G:268` |
| `chCell(ccMode)` | `1` | 变更模式：`1`=加算 / `-1`=减算 / `0`=设为 / `2`=取整 | `G:269`（`A:1725-1728` 的 `-value`） |
| `chCell(ccVal)` | `0` | 「Value: 」输入值，单位随目标列（1–5 列为 msec） | `G:270` |
| `chCell(restrictMode)` | `1` | 范围限制模式：`1`=无限制 / `2`=相等 / `3`=以上 / `4`=以下 | `G:271`（`A:1751-1754`） |
| `chCell(rVal)` | `0` | 「Restiction Value: 」限制值 | `G:272` |
| `chCell(undoOpt)` | `""` | **本窗口与 `doChangeCell` 均未使用**（残留） | `G:273` |
| `chCell(target)` | `{}` | **未使用**（残留） | `G:274` |

**输入的验证规则**（`A:1734-1740`、`A:1760-1766`，两个 entry 完全相同）：

```tcl
-validate all -validatecommand {
  if {[isDouble %P] || [regexp {^-$} %P]} { expr {1} } else { expr {0} }
}
```

- 合法：任何 Tcl 的 double 字符串（`12`、`-0.5`、`1e3`、`.5`），或**单独一个 `-`**（为便于输入负数）。
- `isDouble`（`proc-setParam.tcl:5701-5707`）除 `string is double` 外还**禁止含空格**的串 → 带空格一律拒绝。
- **空串被拒绝**：`string is double ""` 返回 0，`{-}` 也不匹配空串，所以 `%P` 变成空串的编辑（把内容全删）会被 validatecommand 否决。→ 源码里 `doChangeCell` 的 `if {$val == ""...}` 分支（`A:1796`、`A:1827`）在纯 UI 操作下**不可达**；只有程序其它地方改写 `chCell(ccVal)` 时才可能出现空值。**但**：`-textvar` 的变量若被外部清空，entry 显示空值不触发 validate。此点属 Tk 校验语义推导（源码未注释）。
- 校验命令里没有任何写回/副作用，仅返回 1/0。
- 两个输入框**没有数字范围限制**（负值、超大值均允许）。

## 按钮/回调

### 「Go」`.chaWindow.f5.r`（`A:1772-1777`）

点击后**严格按此顺序**执行：

1. `doChangeCell $chCell(ccMode) $chCell(ccVal) $chCell(restrictMode) $chCell(rVal)` —— 先干活；
2. `destroy $chCell(w)` —— 再关窗（**成功/失败都关**，`doChangeCell` 内部无返回值判断）；
3. `raise .entpwindow`；
4. `focus .entpwindow.t`（焦点回到参数表）。

### 「Cancel」`.chaWindow.f5.cancel`（`A:1778-1782`）

`destroy $chCell(w)` → `raise .entpwindow` → `focus .entpwindow.t`。**不做任何数据修改，不回滚父窗口任何状态。**

### 被调用的 `doChangeCell`（`A:1791-1843`，非本窗口 UI，但决定点击效果）

参数：`mode`=ccMode，`val`=ccVal，`rMode`=restrictMode，`rVal`=rVal。

1. `if {$val == "-"} {set val 0}`；`if {$rVal == "-"} {set rVal 0}`（`A:1794-1795`）。
2. `if {$val == "" && $mode != 2 && $mode != 0} return`（`A:1796`）→ 空值只在「设为」「取整」模式下继续。
3. 构造 undo 范围（`A:1797-1806`）：
   - `set undoOpt [getRctOpt]`，`getRctOpt` 返回 `"首行,首列,末行,末列"`（`proc-setParam.tcl:10372-10377`，取当前选中单元格的首尾）。
   - `set tmp [split $undoOpt ","]`；**若 `tmp[1] == 1`（选区首列是 Left Blank）**，则把列范围改成 `1, …, max(tmp[3],5)`：`c2 = (tmp[3]>5) ? tmp[3] : 5`，`undoOpt = "%d,1,%d,%d" tmp[0] tmp[2] c2`。源码注释：「もし左ブランクの値を変えるなら」（若改左 blank 值）。
4. `pushUndo rct $undoOpt $t(changeCell,title)` → undo 条目注释文案 = `Change about Selected Cells`（`A:1807`）。
5. `foreach pos [getCurSelection]`（`proc-setParam.tcl:1699-1709`：读 `curselection`，为空则把 active 单元格补选，并 `see active`）：
   - `set u [split $pos ","]; r=u[0]; c=u[1]`；
   - `if {$c >= 6 && $mode != 0} continue`（`A:1814`）→ **除「设为」模式外，Alias(6)/Comment(7) 列一律跳过**；
   - 当前值：`paramU($pos)`，不存在则 `0`（`A:1815-1819`）；
   - 若 `rVal != ""`，按 `rMode` 过滤：`2` 相等才处理（`$curVal != $rVal` 则 continue）、`3` `curVal < rVal` 跳过、`4` `curVal > rVal` 跳过（`A:1820-1826`）。注意：`rVal` 的初值是 `0`，**不为空**，所以「无限制」模式（rMode=1）不受影响，但 rMode=2/3/4 在 `rVal=0` 时也会过滤。
   - 赋值（`A:1827-1836`）：
     - 若 `val=="" && mode==0` → `paramU($pos) = ""`（原始空串，见上文「空串不可达」）；
     - 否则 `mode 0` → `cut3($val)`（**注意：此分支不做数值检查，mode=0 且目标列是 6/7 时也会把字符串列写成数值**）；
     - `mode 1` → `cut3(curVal + val)`；`mode -1` → `cut3(curVal - val)`；`mode 2` → `cut3(int(curVal))`。
     - `cut3`（`proc-setParam.tcl:8307-8309`）= `int(val*1000)/1000.0` → **保留 3 位小数，向零截断**。
   - `paramU2paramS $r`（`A:1837`）：把该行 1–5 列由 msec 换算回 `paramS`（秒）。
6. 结尾：`set v(paramChanged) 1`（标记未保存）、`Redraw all`、`setEPWTitle`（标题加 `*` 之类）、`pushUndo agn`（`A:1839-1842`）。

**写回变量**：`paramU($r,$c)`、`paramS($r,S/O/P/C/E)`、`v(paramChanged)`、undo 栈（`pushUndo`）。**不改动** `chCell(...)` 任何值（窗口关掉后下次打开仍是上次的输入值，因为变量没有重置）。

## 备注

- 文案表 key 全部存在，**无缺失**：`changeCell,title/r1/r2/r3/r4/l/rtitle/rr1/rr2/rr3/rr4/rl`（`P:465-476`）与 `.confm.run`/`.confm.c`（`P:20-21`）。
- 英文原文保留两处缺陷，重写时若要 1:1 必须照抄：`Less than of Equal`（`P:475`，应为 "Less than or Equal"）、`Restiction Value: `（`P:476`，应为 "Restriction"）。`equal` 为小写开头（`P:473`）。
- `Value: `、`Restiction Value: `、`Renaming Rule: ` 等 label 文案**结尾带一个空格**（Tk label 不裁剪），影响像素宽度。
- 窗口无 `wm resizable` → 用户可拉伸，但内部 `pack` 无 `expand`、`grid` 无 `columnconfigure -weight`，**拉伸时控件不会跟随变大**，只会在原地留白。
- `focus $f1.e`（`A:1742`）在窗口构建中途执行，末尾又 `focus $chCell(w)`（`A:1785`）把焦点设到 toplevel 本身；输入焦点最终落在 toplevel 还是 entry 依赖 Tk 的 toplevel focus 记忆语义，**源码未做进一步指定**。重写时建议显式把焦点给 Value entry（但这是「优化」，与源码不一致，需产品确认）。
- 源码注释称本功能对应快捷键 `Ctrl+m`（`S:31`），实际绑定在参数表控件 `Table` 上（`M:875` `bind Table <Control-m> changeCell`），不是整个主窗口。
- 与 `changeAlias` 一样，本窗口**不检查是否有选中单元格**：`getCurSelection` 会补选 active 单元格（`proc-setParam.tcl:1704`）。

---

# Change Aliases（变更别名） (changeAlias)

主窗口入口：参数表右键菜单 `Change Aliases`（`S:87`；`proc-setParam.tcl:8865-8866`）与菜单 Tools → `Change Aliases`（`S:87`；`proc-setParam.tcl:9943`）。

## 窗口

- **toplevel 名称**：`.traWindow`，来自 `chAlias(traWindow)`（`G:278`）；`toplevel $chAlias(traWindow)`（`A:1852`）。
- **wm title**：`$t(changeAlias,title)` = `Change Aliases`（`P:431`，中文：变更别名）。`A:1853`。
- **resizable**：未设置 → Tk 默认**可缩放**。
- **protocol**：未设置 → Tk 默认（关闭即销毁）。
- **Escape 绑定**：`bind $chAlias(traWindow) <Escape> "destroy $chAlias(traWindow)"`（`A:1854`）。
- **模态/父子关系**：独立 toplevel，父为 `.`；**无** transient、**无** grab → **非模态**。
- **重入保护**：`isExist`（`A:1851`）。
- **结尾**：`raise $f.e0`（对 **entry** 调用 raise，`A:1929`，Tk 中仅调整堆叠序，无可见效果）+ `focus $f.e0`（`A:1930`）。

## 控件树与布局

所有控件都直接 grid 在**唯一**的 frame `.traWindow.f` 里（`-padx 5 -pady 5`，pack 无选项）。行号变量 `r` 从 0 开始自增，因此 **Tk 路径里带着行号**，重写时必须保持一致（下表逐条给出）。

```
.traWindow                        toplevel（.traWindow）
└─ .traWindow.f                   frame   pack: 无选项；-padx 5 -pady 5
   ├─ row 0
   │  ├─ .traWindow.f.l0          label   grid row0 col0 -sticky e -pady 2   -text "Renaming Rule: "（重命名规则：；结尾空格，P:432）
   │  └─ .traWindow.f.e0          entry   grid row0 col1 -sticky we -pady 2  -textvar chAlias(transRule)（无 validate；宽度 Tk 默认 20 字符）
   ├─ row 1
   │  ├─ .traWindow.f.l1          label   grid row1 col0 -sticky e -pady 2   -text "Number of Letters to Remove from the Head"（从头部删除的字数，P:433）
   │  └─ .traWindow.f.e1          entry   grid row1 col1 -sticky we -pady 2  -textvar chAlias(delPreNum) -validate all -validatecommand {isDouble %P}
   ├─ row 2
   │  ├─ .traWindow.f.l2          label   grid row2 col0 -sticky e -pady 2   -text "Number of Letters to Remove from the Tail"（从尾部删除的字数，P:434）
   │  └─ .traWindow.f.e2          entry   grid row2 col1 -sticky we -pady 2  -textvar chAlias(delPostNum) -validate all -validatecommand {isDouble %P}
   ├─ row 3   ← 注意：这一行的 label 路径是 .ll3（两个 l），且本行 grid **没有 -pady**
   │  ├─ .traWindow.f.ll3         label   grid row3 col0 -sticky e          -text "Maximum of %r (0=infinity)"（%r 的重复上限，0=无限，P:441）
   │  └─ .traWindow.f.e3          entry   grid row3 col1 -sticky we -width 10（源码写 -wi 10，A:1880）  -textvar chAlias(aliasMax) -validate all -validatecommand {isDouble %P}
   ├─ row 4
   │  └─ .traWindow.f.f4          frame   grid row4 col0 -sticky e -pady 2 -columnspan 3
   │     ├─ .traWindow.f.f4.b4    button  grid row0 col0 -sticky e -pady 2   -text "Run for All Wav Files"（对所有 wav 执行，P:442）
   │     ├─ .traWindow.f.f4.bs4   button  grid row0 col1 -sticky e -pady 2   -text "Run for Selected Wav Files"（对选中的 wav 执行，P:443）
   │     └─ .traWindow.f.f4.bc4   button  grid row0 col2 -sticky w -pady 2   -text "Cancel"（取消，P:21）
   ├─ row 5
   │  └─ .traWindow.f.l5          label   grid row5 col0 -columnspan 2 -sticky w -pady 2  -text "%m = Lyric Name (ex: 'a', 'a ka')"（P:435）
   ├─ row 6
   │  └─ .traWindow.f.l6          label   grid row6 col0 -columnspan 2 -sticky w -pady 2  -text "%s = Suffix (ex: '2' of 'ka2')"（P:436）
   ├─ row 7
   │  └─ .traWindow.f.l7          label   grid row7 col0 -columnspan 2 -sticky w -pady 2  -text "%a = Alias Name"（P:437）
   ├─ row 8
   │  └─ .traWindow.f.l8          label   grid row8 col0 -columnspan 2 -sticky w -pady 2  -text "%f = File Name (w/o File Extention)"（P:438；"Extention" 为原文错拼）
   ├─ row 9
   │  └─ .traWindow.f.l9          label   grid row9 col0 -columnspan 2 -sticky w -pady 2  -text "%r = Serial Number for Duplicate Alias"（P:439）
   └─ row 10
      └─ .traWindow.f.l10         label   grid row10 col0 -columnspan 2 -sticky w -pady 2 -text "(Example 1) When setting alias of 'a.wav' as 'a2', set the rule to '%f2' and leave other boxes blank."（P:440）
```

逐像素/布局事实：

- 行 0–2 与 5–10 的 grid **都带 `-pady 2`**（上下各 2px，相邻行间距 = 2+2 = **4px**）；**行 3（`ll3`/`e3`）没有 `-pady`**（`A:1881-1882`），所以它与上一行/下一行的间距只有 2px + 0 = 2px，视觉上这一行更贴近邻居。这是源码事实，重写若要 1:1 必须保留。
- 行 0–2 的 label 与 entry、行 3 同样用 `col0`（label，`-sticky e` 右对齐）与 `col1`（entry，`-sticky we` 左端铺满）。
- 按钮 frame `f4` 自身 `-columnspan 3`（跨三列）并 `-sticky e` → 整组按钮靠右；内部三个按钮各自 `-pady 2`：`b4`/`bs4` 用 `-sticky e`（各自单元格内**右对齐**）、`bc4` 用 `-sticky w`（第 3 列单元格内**左对齐**）。因此三者视觉上首尾相接、**没有间隙**（Cancel 紧跟在 Run for Selected 之后，而不是贴窗口最右边）。
- grid **没有设置 `-padx`**，label 与 entry 之间水平间距为 0（label 右对齐后文字紧贴 entry 左边框）。
- 只有第 3 行的 entry 显式 `-width 10`（源码 `-wi 10`），其余 entry 用 Tk 默认 20 字符。
- **窗口宽度实际由最长的 tips 标签决定**：`l10`（ex1 文案，约 104 个字符）`-columnspan 2` 且 `-sticky w`，会把两列一起撑宽；因为 entry 是 `-sticky we`，它们会随之拉长到与标签同宽。→ **推算**窗口宽度 ≈ 650–780px（取决于系统默认字体，源码未指定字号，故此值只是推算，不得写死）。
- 窗口高度由 11 行 + 按钮行决定，行距 4px（除行 3）。
- 没有 `geometry`，位置由 WM 决定。

### 控件属性表

| Tk 路径 | 类型 | 字体 | 颜色 | relief / 边框 | 状态/其他 |
|---|---|---|---|---|---|
| `.traWindow` | toplevel | 未指定 | 未指定 | 未指定 | 可缩放，非模态 |
| `.traWindow.f` | frame | 未指定 | 未指定 | 未指定 | `-padx 5 -pady 5` |
| `.traWindow.f.l0` | label | 未指定 | 未指定 | 未指定 | 静态 |
| `.traWindow.f.e0` | entry | 未指定 | 未指定 | 未指定 | **无验证**，任意文本 |
| `.traWindow.f.l1` | label | 未指定 | 未指定 | 未指定 | 静态 |
| `.traWindow.f.e1` | entry | 未指定 | 未指定 | 未指定 | `isDouble` 验证；初值 `0` |
| `.traWindow.f.l2` | label | 未指定 | 未指定 | 未指定 | 静态 |
| `.traWindow.f.e2` | entry | 未指定 | 未指定 | 未指定 | `isDouble` 验证；初值 `0` |
| `.traWindow.f.ll3` | label | 未指定 | 未指定 | 未指定 | 静态 |
| `.traWindow.f.e3` | entry | 未指定 | 未指定 | 未指定 | `-width 10`，`isDouble` 验证；初值 `0` |
| `.traWindow.f.f4` | frame | 未指定 | 未指定 | 未指定 | 按钮容器 |
| `.traWindow.f.f4.b4` | button | 未指定 | 未指定 | 未指定 | 无 `-default` |
| `.traWindow.f.f4.bs4` | button | 未指定 | 未指定 | 未指定 | 无 `-default` |
| `.traWindow.f.f4.bc4` | button | 未指定 | 未指定 | 未指定 | 无 `-default` |
| `.traWindow.f.l5`～`.l10` | label | 未指定 | 未指定 | 未指定 | 静态说明文字，可能被系统字体截断（无 `-wraplength` → **不换行**） |

## 默认值与数据

`globalVar.tcl:276-282`：

| 变量 | 初值 | 含义 / 范围 | 出处 |
|---|---|---|---|
| `chAlias(traWindow)` | `.traWindow` | 窗口路径 | `G:278` |
| `chAlias(transRule)` | `""` | 重命名规则模板，支持 `%m` `%s` `%a` `%f` `%r` | `G:279` |
| `chAlias(delPreNum)` | `0` | 从别名头部删除的字符数（≥0 才生效） | `G:280` |
| `chAlias(delPostNum)` | `0` | 从别名尾部删除的字符数（≥0 才生效） | `G:281` |
| `chAlias(aliasMax)` | `0` | `%r` 上限，`0` = 无限；`>0` 时超出者**删行** | `G:282` |

验证规则：

- `e1`/`e2`/`e3` 用 `-validatecommand {isDouble %P}`（`A:1867,1873,1880`）：只接受无空格的 double 串；**空串被拒**（同 §changeCell 的说明）；**接受小数**（如 `1.5`）——但下游按整数索引使用（见备注）。
- `e0`（transRule）**没有任何验证**，可为空；为空时点执行按钮不会做任何事（`doTransAlias` 第一行 `if {$transRule == ""} return`，`A:1983`）。

## 按钮/回调

三个按钮都属于 `.traWindow.f.f4`，**无论哪个都最终销毁窗口**。

### 「Run for All Wav Files」`.traWindow.f.f4.b4`（`A:1887-1890`）

```
doTransAlias $chAlias(transRule) $chAlias(delPreNum) $chAlias(delPostNum) $chAlias(aliasMax) col
destroy $chAlias(traWindow)
```

→ `mode=col`：对**所有行**（`r=1 … paramUsize-1`）执行。

### 「Run for Selected Wav Files」`.traWindow.f.f4.bs4`（`A:1891-1894`）

```
doTransAlias ... sel
destroy $chAlias(traWindow)
```

→ `mode=sel`：只对当前选中单元格所在的行执行（去重）。

### 「Cancel」`.traWindow.f.f4.bc4`（`A:1895-1897`）

`destroy $chAlias(traWindow)`，**无其它操作**（不 raise/focus 主窗口，见备注）。

### 被调用的 `doTransAlias`（`A:1980-2131`）

签名：`doTransAlias {{transRule ""} {delPreNum 0} {delPostNum 0} {aliasMax 0} {mode col}}`。

1. `if {$transRule == ""} return`（`A:1983`）——**静默返回**，窗口已关。
2. 生成 `targetList`（`A:1985-1998`）：
   - `col`：`for {r=1} {r<paramUsize}` 全部行；
   - 其它（sel）：遍历 `getCurSelection`，取每格 `r`，用 `[lindex $targetList end] != $r` 去重（字符串比较，可能重复入列，属源码缺陷）；
   - `llength targetList <= 0` → 返回。
3. `initProgressWindow`（无参，默认标题 `now processing...`，`proc-setParam.tcl:6391`）。
4. 选 undo 策略（`A:2001-2012`）：
   - 若规则含 `%r` **且** `aliasMax > 0`（可能删行）→ `pushUndo all "" $t(tool,changeAlias)`（全量快照，注释文案 `Change Aliases`，`S:87`）；
   - 否则 `col` → `pushUndo col 6 $t(tool,changeAlias)`；`sel` → 用 `getRctOpt` 拼出 `"%d,6,%d,6"`（首行、末行，列固定 6）→ `pushUndo rct ...`。
5. 逐行替换（`A:2015-2071`），对每行 `r`：
   - `newAlias = transRule`；
   - **%m / %s**（仅当规则里出现 `%m` 或 `%s`，`A:2019`）：若 `paramU(r,6)` 非空 → `parseOtomei` 以「别名」为源；否则以 `paramU(r,0)`（文件名）为源、`kind=F`（会先剥掉目录）。结果 `[otomei, suffix]` 分别替换 `%m`、`%s`。`parseOtomei`（`A:1939-1975`）规则：先 `string trim`、`F` 模式剥 `^.*/`、用 `^([^ ]+ )(.+)$` 取出前置的「音名+空格」段；随后若首字符是假名则连续收假名（遇 `_` 停止）；否则连续收 `[\-'*a-zA-Z]` 字符；剩余部分为 suffix（**ASCII 字母**才走字母分支，汉字不在两个分支的字符集里 → 会得到空 otomei、整串当 suffix）。
   - **%f**（`A:2036-2042`）：`paramU(r,0)` 非空则替换成文件名，否则删掉 `%f`。
   - **%a**（`A:2044-2063`）：`paramU(r,6)` 非空时取当前别名，先按 `delPreNum` 从头部、再按 `delPostNum` 从尾部删字符（`string replace`），结果非空则替换 `%a`，否则删 `%a`；`paramU(r,6)` 为空也直接删 `%a`。
   - 写入 `paramU($r,6) = newAlias`（`A:2065`）；
   - 进度：规则里**仍**含 `%r` → `updateProgressWindow 80*r/paramUsize`，否则 `100*r/paramUsize`（`A:2066-2070`）。
6. **%r 去重编号**（`A:2073-2123`），仅当 `targetList` 首行的 `paramU(r,6)` 仍含 `%r`：
   - `array unset cnum/rseq`；遍历行，`src` = 别名（非空）否则文件名；相同 `src` 计数 `cnum(src)++`，`rseq(r)=cnum(src)`；进度 80+10*r/paramUsize。
   - 再遍历：`rseq(r)<=1` → 把 `%r` 删掉；否则 `seq=rseq(r)`，若 `aliasMax<=0 || seq<=aliasMax` → `%r` 替换成 `seq`（数字），**否则把该行 r 记入 deleteList**；进度 90+10*r/paramUsize。
   - `foreach r [lreverse $deleteList] { deleteEntp dummy 0 $r }` → **删除整行**（`addUndo=0`，不额外压栈）。
   - 最后再扫一遍，仍未替换掉的 `%r` 一律删除。
7. 收尾（`A:2126-2130`）：`deleteProgressWindow`、`set v(paramChanged) 1`、`setLabAlias`、`setEPWTitle`、`pushUndo agn`。

**写回变量**：`paramU($r,6)`（别名）、可能的**删行**（`paramU`/`paramS` 整体重排、`paramUsize` 变化，经 `deleteEntp`）、`v(paramChanged)`、undo 栈。**不改** `chAlias(...)` 各值。

## 备注

- 文案 key 无缺失：`changeAlias,title/trans/delPreNum/delPostNum/aliasMaxNum/tips0/tips0b/tips1/tips2/tips3/ex1/runAll/runSel`（`P:431-443`）+ `tool,changeAlias`（`S:87`）+ `.confm.c`（`P:21`）。
- 保留原文错拼：`File Extention`（`P:438`）。
- **`delPreNum`/`delPostNum`/`aliasMax` 用 `isDouble` 校验（允许 1.5），却按整数使用**：`delPreNum`/`delPostNum` 传入 `string replace` 的索引（`A:2048,2052-2053`），非整数索引在 Tcl 8.6 会抛错（`expected integer but got "1.5"`）。即：用户输入小数 → 点执行 → 运行期错误，且窗口已经先被 `destroy`。源码未捕获该错误。重写时按源码「允许输入小数」还是「修成整数」需产品决策（本文档只记录事实：**验证规则与使用方式不一致**）。
- `aliasMax` 的 `%r` 上限语义：`0` = 无限；`>0` = 超过则**删除整行**（不是留空）。删除发生在 `%r` 替换之后，且 `deleteEntp` 传 `addUndo=0`（依赖前面 `pushUndo all` 全量快照兜底）。
- 三个按钮**都不会** `raise .entpwindow` / `focus .entpwindow.t`（与 `changeCell` 不同），所以关窗后焦点归属**未指定**（交给 WM）。
- 窗口不会自动把 `chAlias(transRule)` 等重置为默认值；下次打开保留上次输入（进程生命周期内）。
- 说明文字没有 `-wraplength`，超长 `ex1` 行**不换行**，会把窗口撑宽；若屏幕窄于窗口宽度，由 WM 决定是否允许（源码未指定）。
- `raise $f.e0`（`A:1929`）作用在 entry 上，Tk 会接受但对非 toplevel 无可见堆叠效果；`focus $f.e0` 让初始焦点在「Renaming Rule」输入框。

---

# Trim wav Files（裁剪 wav 文件） (cutWav)

主窗口入口：菜单 Tools → Wav Files → `Trim wav Files`（`S:86`；`proc-setParam.tcl:9933`）。

## 窗口

- **toplevel 名称**：`.cutWindow`，来自 `ctWav(w)`（`G:286`）；`toplevel $ctWav(w)`（`A:2140`）。
- **wm title**：`$t(cutWav,title)` = `Trim wav Files`（`P:415`，中文：裁剪 wav 文件）。`A:2141`。
- **resizable**：未设置 → Tk 默认**可缩放**。
- **protocol**：未设置 → Tk 默认。
- **Escape 绑定**：`bind $ctWav(w) <Escape> "destroy $ctWav(w)"`（`A:2142`）。
- **模态/父子关系**：独立 toplevel，父为 `.`；无 transient、无 grab → **非模态**。
- **重入保护**：`isExist`（`A:2139`）。
- **结尾无 `raise`/`focus`/`grab`**（`A:2144-2176` 全程没有）→ 初始焦点**未指定**（由 WM 给窗口，键盘焦点不在任何输入框；Tk 也不会自动把焦点给第一个 entry）。

## 控件树与布局

**注意：本窗口没有容器 frame**，所有控件都直接是 toplevel 的子控件，`grid` 直接作用于 `.cutWindow`。因此**没有任何外边距**（无 `-padx/-pady`），控件紧贴窗口客户区边缘。

```
.cutWindow                      toplevel（.cutWindow）
├─ row 0
│  ├─ .cutWindow.l00            label  grid row0 col0 -sticky e   -text "Head Cutoff"（头部裁剪量；P:416）
│  ├─ .cutWindow.l10            entry  grid row0 col1 -sticky we  -textvar ctWav(L) -validate all -validatecommand {isDouble %P}
│  └─ .cutWindow.l20            label  grid row0 col2 -sticky w   -text "sec"（秒；P:418）
├─ row 1
│  ├─ .cutWindow.l01            label  grid row1 col0 -sticky e   -text "Tail Cutoff"（尾部裁剪量；P:417）
│  ├─ .cutWindow.l11            entry  grid row1 col1 -sticky we  -textvar ctWav(R) -validate all -validatecommand {isDouble %P}
│  └─ .cutWindow.l21            label  grid row1 col2 -sticky w   -text "sec"（P:418）
├─ row 2
│  └─ .cutWindow.l02            checkbutton  grid row2 col0 -columnspan 3（无 sticky）  -variable ctWav(adjSE)  -text "Adjust R/L blank after trimming so that parameter positions do not move.\n(They move if cutoff length is longer than blank.)"
│                                （原文含 Tcl 双引号里的 \n → 实际是**两行**文本；P:419）
└─ row 3
   └─ .cutWindow.f3             frame  grid row3 col0 -columnspan 3（无 sticky）
      ├─ .cutWindow.f3.l0       button  pack -side left   -text "Go"（执行；P:20）
      └─ .cutWindow.f3.l1       button  pack -side left   -text "Cancel"（取消；P:21）
```

逐像素/布局事实：

- 行 0/1 的 grid **没有 `-pady`** → 两行输入区之间垂直间距 0（输入框边框相贴）。
- `l20`/`l21`（"sec"）用 `-sticky w` 贴住第 3 列左缘，与 entry 之间水平间距 0。
- 第 2 行 checkbutton 的文本是**两行**（`\n` 是真实换行符），因此该行高度约为两行文字高度；`-columnspan 3` 且无 `-sticky` → 在 3 列总宽中**居中**（Tk grid 默认居中）。
- 第 3 行 frame `f3` 无 `-sticky` → 在 3 列总宽中居中；两个按钮以 `pack -side left` 横排，间距 0。
- 列宽：col0 = "Head Cutoff"/"Tail Cutoff" 中较宽者（"Head Cutoff" ≈ "Tail Cutoff"，相近）；col1 = entry（Tk 默认 20 字符）；col2 = "sec"。整体宽度约为「两段标签 + 20 字符输入框 + sec」，**推算** 300–360px（系统字体相关，源码未指定）。
- 没有 `geometry`；窗口出现在 WM 默认位置（不居中、不贴主窗口）。

### 控件属性表

| Tk 路径 | 类型 | 字体 | 颜色 | relief / 边框 | 状态/其他 |
|---|---|---|---|---|---|
| `.cutWindow` | toplevel | 未指定 | 未指定 | 未指定 | 可缩放，非模态，无初始焦点 |
| `.cutWindow.l00` / `.l01` | label | 未指定 | 未指定 | 未指定 | 静态，右对齐（`-sticky e`） |
| `.cutWindow.l10` | entry | 未指定 | 未指定 | 未指定 | `isDouble` 验证；初值 `0` |
| `.cutWindow.l11` | entry | 未指定 | 未指定 | 未指定 | `isDouble` 验证；初值 `0` |
| `.cutWindow.l20` / `.l21` | label | 未指定 | 未指定 | 未指定 | 静态，左对齐 |
| `.cutWindow.l02` | checkbutton | 未指定 | 未指定 | 未指定 | 勾选态由 `ctWav(adjSE)` 决定，初值 `1` → **默认勾选**；两行文本 |
| `.cutWindow.f3` | frame | 未指定 | 未指定 | 未指定 | 按钮容器，无 `-padx/-pady` |
| `.cutWindow.f3.l0` | button | 未指定 | 未指定 | 未指定 | 无 `-default` |
| `.cutWindow.f3.l1` | button | 未指定 | 未指定 | 未指定 | 无 `-default` |

## 默认值与数据

`globalVar.tcl:284-289`：

| 变量 | 初值 | 含义 / 单位 / 范围 | 出处 |
|---|---|---|---|
| `ctWav(w)` | `.cutWindow` | 窗口路径 | `G:286` |
| `ctWav(L)` | `0` | 头部裁剪长度，单位**秒**（double） | `G:287` |
| `ctWav(R)` | `0` | 尾部裁剪长度，单位**秒**（double） | `G:288` |
| `ctWav(adjSE)` | `1` | 裁剪后是否自动修正 S/E 参数（1=修正） | `G:289` |

- 输入验证：`isDouble %P` → 接受带符号小数；**空串被拒**（但 `doCutWav` 里又有 `if {$L == ""} {set L 0}` 的兜底，见备注）；**不拦截负数**（负数由 `doCutWav` 弹错误框）。
- 取值范围：源码**未指定上限**；下限由 `doCutWav` 强制 `>= 0`（`A:2187`）。

## 按钮/回调

### 「Go」`.cutWindow.f3.l0`（`A:2166-2169`）

```
destroy $ctWav(w)                 ← 先销毁窗口
doCutWav $ctWav(L) $ctWav(R)      ← 再执行
```

注意顺序：**窗口先关闭**，所以后面 `doCutWav` 里的任何错误弹框都没有本窗口作 parent。

### 「Cancel」`.cutWindow.f3.l1`（`A:2170-2172`）

只 `destroy $ctWav(w)`。

### 被调用的 `doCutWav {L R}`（`A:2181-2262`）

1. `L`/`R` 为空 → 记 `0`（`A:2184-2185`）。
2. 校验（`A:2187-2191`）：非 double、或 `< 0` → `tk_messageBox -message $t(doCutWav,errMsg) -title $t(.confm.errTitle) -icon error`，文案 `Cutoff length must be 0sec or more.`（`P:425`，中文：裁剪长度必须 ≥ 0 秒），标题 `Error`（`P:22`），**无 `-parent`**（模态挂在默认主窗口上），然后 return。
3. `L == 0 && R == 0` → **静默返回**（`A:2192`，不弹任何框）。
4. 执行确认（`A:2195-2197`）：`tk_dialog .confm $t(.confm) $t(doCutWav,q) question 1 $t(.confm.yes) $t(.confm.no)`
   - 标题 = `Confirmed`（`P:12`）、正文 = `All the wav files in the recording folder are trimmed.  OK?`（`P:422`，注意 `trimmed.` 与 `OK?` 之间是**两个空格**）、位图 = `question`、默认按钮索引 = `1`（即 **No 是默认**）、按钮 = `Yes`/`No`（`P:16-17`）。
   - `act == 1`（No）→ return。
5. 正式处理（`A:2200-2247`）：
   - `snack::sound sWork`；`initProgressWindow`；
   - `cutS = int(L * v(sampleRate))`（`v(sampleRate)` 默认 **44100**，`G:180`）；
   - `array unset cutlog`；**同一 fid 只处理一次**（`cutlog(fid)`，`A:2212-2213`）——这一条修复了「连续音多别名重复裁剪」的旧 bug（`A:379` 的更新日志）；
   - 备份 `v(setS)` 并**临时置 0**（`A:2206-2207`），注释说明「为了让 changeParam 只改变 S 的值」；
   - `for {r=1} {r<paramUsize} {r++}`：
     - `fid = paramU($r,0)`；`filename = $v(saveDir)/$fid.$v(ext)`（`v(ext)` 默认 `wav`，`G:39`）；
     - `sWork read`；`len = sWork length -unit SAMPLES`；`cutE = len - int(R * v(sampleRate))`；`sWork crop $cutS $cutE`；`sWork write $filename`（**直接覆盖原文件**）。
     - 若 `ctWav(adjSE)` 为真：
       - **S 列（c=1）**：`newValue = cut3(old - L*1000)`，`<0` 则 `0`，`changeParam $old $new $r 1`。注意单位：`paramU` 是 **msec**，故 `L*1000`。
       - **E 列（c=5）**：条件 `R > 0 && paramU(r,5) 存在 && v(setE) > 0`；`newValue = cut3(old - R*1000)`，`<0` 则 `0`，`changeParam $old $new $r 5`。
       - `paramU2paramS $r`。
     - `updateProgressWindow 100*r/paramUsize`；`set v(msg) "($r / $paramUsize)"`（主窗口底部状态栏文本）。
6. 恢复 `v(setS)`（`A:2250`）。
7. 收尾：`set v(paramChanged) 1`、`readWavFile`、`Redraw all`、**`clearUndo`（无确认地清空 undo 历史！）**（`A:2253-2256`）。
8. `deleteProgressWindow`；`tk_messageBox -message $t(doCutWav,doneMsg) -title $t(doCutWav,doneTitle) -icon info`：正文 `wav files are trimmed.`（`P:423`），标题 `Completed`（`P:424`）（`A:2259-2261`）。

**写回**：wav 文件本身（crop 后覆盖）、`paramU($r,1)`、`paramU($r,5)`（仅 adjSE 时）、`paramS`（经 `paramU2paramS`）、`v(setS)`（临时改回）、`v(msg)`、`v(paramChanged)`、**undo 栈被清空**（`clearUndo`）。`ctWav(L)`/`ctWav(R)`/`ctWav(adjSE)` **不被重置**。

## 备注

- 文案 key 无缺失：`cutWav,title/L/R/sec/adjSE`（`P:415-419`）、`doCutWav,q/doneMsg/doneTitle/errMsg`（`P:422-425`）、`.confm`/`.confm.run`/`.confm.c`/`.confm.yes`/`.confm.no`/`.confm.errTitle`（`P:12,20,21,16,17,22`）、`tool,cutWav`（`S:86`）。
- 文案细节：`All the wav files in the recording folder are trimmed.  OK?` 中 `trimmed.` 后有**两个空格**（`P:422`）；`(They move if cutoff length is longer than blank.)` 是 checkbutton 第二行（`P:419` 的 `\n`）。
- `doCutWav` 用 `[eval format $t(...)]`（`A:2188`、`A:2260`）把文案过一遍 `format`，而这些串里没有 `%` 占位符 → 目前等价于原样；但**若译文里出现 `%` 会报错**。属于「按源码照做即可，但需注意」的隐患。
- **`ctWav(adjSE)` 默认是 1（勾选）**，也就是「默认会挪动 S/E 参数」；且 E 列的修正只在 `v(setE) > 0` 时执行（`v(setE)` 默认 1，见 `M:138`；若用户设为 -1 表示右 blank 相对左 blank，则**不修正 E**）。
- 裁剪长度超过音频长度时 `cutE` 可能 ≤ `cutS`，源码**没有**做范围校验，也没有 `catch` `sWork crop` → 可能抛 Tcl 错误（Snack 报错）。**未指定/未处理**。
- 整个流程**无 undo**（最后还 `clearUndo`），无法撤销；这是源码行为。
- `v(setS)` 被临时置 0 再恢复，若中途报错则**不会恢复**（无 `catch`），会残留 `v(setS)=0`，影响后续「改 S 值是否带动其它参数」的行为。
- 窗口没有任何 `-padx/-pady`，与同程序其它对话框（多有 5px 内边距）风格不一致；重写若要 1:1 必须保留「贴边」。

---

# Zero-cross correction（零交叉校正） (zeroCross)

主窗口入口：波形区右键菜单 `Zero-cross Correction`（`S:33`；`proc-setParam.tcl:8811`）、参数表右键菜单（`S:33`；`proc-setParam.tcl:8871-8872`）、菜单 Tools → `Zero-cross correction`（`S:90`；`proc-setParam.tcl:9944`）。

## 窗口

- **toplevel 名称**：`.zerocross`，来自全局变量 `zcwindow`（`M:337`，`set zcwindow .zerocross`；**不在** `globalVar.tcl` 里，而在主程序初始化段）。
- **wm title**：`$t(zeroCross,title)` = `Zero-cross correction`（`P:280`，中文：零交叉校正）。`A:2272`。
- **resizable**：`wm resizable $zcwindow 0 0` → **不可缩放**（两向固定）。`A:2273`。
- **protocol**：未设置 → Tk 默认。
- **Escape 绑定**：`bind $zcwindow <Escape> "destroy $zcwindow"`（`A:2274`）。
- **模态/父子关系**：独立 toplevel，父为 `.`；无 transient；**平时无 grab**（非模态），但两个执行按钮在**运行期间**对非 macOS 平台 `grab set`（见按钮节）→ 执行中临时变为模态。
- **重入保护**：`isExist`（`A:2270`）。
- **结尾无 `raise`/`focus`**。

## 控件树与布局

```
.zerocross                        toplevel（.zerocross）
└─ .zerocross.al                  frame  pack: 无选项（side=top, fill=none, expand=0, anchor=center）
   ├─ row 0
   │  ├─ .zerocross.al.l0         label   grid row0 col0 -sticky w   -text "Correction Target"（校正对象；P:281）
   │  └─ .zerocross.al.fe0        frame   grid row0 col1 -sticky w -columnspan 3
   │     ├─ .zerocross.al.fe0.b   checkbutton  pack -side left   -variable pZeroCross(S)  **无 -text**（只有勾选框，不带文字）
   │     └─ .zerocross.al.fe0.t   label        pack -side left   -text "Left Blank"（左 blank；P:282）
   ├─ row 1
   │  └─ .zerocross.al.fe1        frame   grid row1 col1 -sticky w -columnspan 3   （col0 空）
   │     ├─ .zerocross.al.fe1.b   checkbutton  pack -side left   -variable pZeroCross(C)
   │     └─ .zerocross.al.fe1.t   label        pack -side left   -text "Consonant"（子音；P:283）
   ├─ row 2
   │  └─ .zerocross.al.fe2        frame   grid row2 col1 -sticky w -columnspan 3
   │     ├─ .zerocross.al.fe2.b   checkbutton  -variable pZeroCross(E)
   │     └─ .zerocross.al.fe2.t   label  -text "Right Blank"（右 blank；P:284）
   ├─ row 3
   │  └─ .zerocross.al.fe3        frame   grid row3 col1 -sticky w -columnspan 3
   │     ├─ .zerocross.al.fe3.b   checkbutton  -variable pZeroCross(P)
   │     └─ .zerocross.al.fe3.t   label  -text "Pre-Utterance"（先行发声；P:285）
   ├─ row 4
   │  └─ .zerocross.al.fe4        frame   grid row4 col1 -sticky w -columnspan 3
   │     ├─ .zerocross.al.fe4.b   checkbutton  -variable pZeroCross(O)
   │     └─ .zerocross.al.fe4.t   label  -text "Overlap"（重叠；P:286）
   └─ row 5
      ├─ .zerocross.al.do          button  grid row5 col0 -sticky we   -text "Apply all wav files"（对所有 wav 执行；P:288）
      ├─ .zerocross.al.do2         button  grid row5 col1 -sticky we   -text "Apply selected region"（对选中区域执行；P:289）
      └─ .zerocross.al.cancel      button  grid row5 col2 -sticky we   -text "Cancel"（取消；P:21）
```

逐像素/布局事实：

- 5 个 checkbutton 都**没有 `-text`**：勾选框右边没有文字，文字由紧随其后的 label 提供（`pack -side left`，两者间距 0）。→ 重写时不能把文字塞回 checkbutton，否则宽度/间距会变（checkbutton 的空文本仍占其自身默认内边距）。
- 行 1–4 的 frame **都放在 col1 且 `-columnspan 3`**，col0 留空 → 这些勾选框与第 0 行「Correction Target」label 之后的列对齐（即勾选框整体左对齐在同一 x）。
- 每行 frame 都 `-sticky w` → 勾选框+文字贴左。
- 第 5 行三个按钮各占 col0/col1/col2，全部 `-sticky we` → 三个按钮**各自撑满所在列**，三列总宽相同地铺满；按钮文字不同（`Apply all wav files` 最长）会决定 col0 宽度。
- 整个 grid 无 `-padx/-pady`，无列权重（`-sticky we` 只在被拉伸时生效，但窗口已固定不可缩放 → 实际按钮宽度 = 各列内容宽度）。
- `.al` frame 无 `-padx/-pady` → 内容贴窗口边缘（与 `cutWav` 一样无内边距）。
- 固定尺寸窗口 + 无 `geometry` → 尺寸完全由内容决定（**推算** 约 380–460px 宽，取决于系统字体；源码未指定）。
- 没有 `-padx` 的 grid 意味着「勾选框」与上一行之间垂直间距 0，5 行勾选框会挤在一起（这是源码事实）。

### 控件属性表

| Tk 路径 | 类型 | 字体 | 颜色 | relief / 边框 | 状态/其他 |
|---|---|---|---|---|---|
| `.zerocross` | toplevel | 未指定 | 未指定 | 未指定 | **不可缩放**，平时非模态 |
| `.zerocross.al` | frame | 未指定 | 未指定 | 未指定 | 无内边距 |
| `.zerocross.al.l0` | label | 未指定 | 未指定 | 未指定 | 静态 |
| `.zerocross.al.fe0`～`.fe4` | frame | 未指定 | 未指定 | 未指定 | 每行一个容器 |
| `.zerocross.al.fe0.b`～`.fe4.b` | checkbutton | 未指定 | 未指定 | 未指定 | **无 `-text`**；勾选初值全为 `1` |
| `.zerocross.al.fe0.t`～`.fe4.t` | label | 未指定 | 未指定 | 未指定 | 静态 |
| `.zerocross.al.do` | button | 未指定 | 未指定 | 未指定 | 执行后销毁窗口 |
| `.zerocross.al.do2` | button | 未指定 | 未指定 | 未指定 | 执行后**不**销毁窗口 |
| `.zerocross.al.cancel` | button | 未指定 | 未指定 | 未指定 | 只销毁窗口 |

## 默认值与数据

`globalVar.tcl:346-352`（`pZeroCross` 在启动保存列表 `startup(arrayForInitFile)` 中，`G:228` → **会被写入 `setParam-init.tcl` 并在下次启动恢复**）：

| 变量 | 初值 | 含义 | 出处 |
|---|---|---|---|
| `pZeroCross(S)` | `1` | 是否校正 Left Blank | `G:348` |
| `pZeroCross(C)` | `1` | 是否校正 Consonant | `G:349` |
| `pZeroCross(E)` | `1` | 是否校正 Right Blank | `G:350` |
| `pZeroCross(P)` | `1` | 是否校正 Pre-Utterance | `G:351` |
| `pZeroCross(O)` | `1` | 是否校正 Overlap | `G:352` |

- 即**默认全部勾选**。
- 无输入框，无范围校验；唯一「校验」在 `doZeroCross` 里：**5 个全不勾 → 直接 return**（`A:2380-2387`）。

## 按钮/回调

### 「Apply all wav files」`.zerocross.al.do`（`A:2324-2330`）

```
if {$::tcl_platform(os) != "Darwin"} { grab set $zcwindow }
doZeroCross all
if {$::tcl_platform(os) == "Darwin"} { deleteProgressWindow }   ;# 注释：mac 上 doZeroCross 内部删不掉
if {$::tcl_platform(os) != "Darwin"} { grab release $zcwindow }
destroy $zcwindow
```

### 「Apply selected region」`.zerocross.al.do2`（`A:2332-2338`）

与上面相同，但：

- `doZeroCross sel`；
- **末尾的 `destroy $zcwindow` 被注释掉了**（`A:2337` 是 `#destroy $zcwindow`）→ 该按钮执行完**窗口保持打开**。

### 「Cancel」`.zerocross.al.cancel`（`A:2340-2341`）

`destroy $zcwindow`。

### 被调用的 `doZeroCross {{mode all}}`（`A:2376-2485`）

1. 检查是否至少勾选一个 kind（`S C E P O`，`foreach` 顺序固定），全否 → return（`A:2380-2387`）。
2. 生成 `targetList`：`all` → `1 … paramUsize-1`；否则按选中单元格的行去重（同 `doTransAlias` 的字符串比较去重，可能重复）。
3. `initProgressWindow`；undo：`all` → `pushUndo all "" $t(zeroCross,title)`；`sel` → `getRctOpt` 拼 `"%d,1,%d,5"`（列 1..5）→ `pushUndo rct`（`A:2404-2411`）。
4. 逐行：
   - `fid = paramU($r,0)`；`snack::sound sWork`；读 `$v(saveDir)/$fid.$v(ext)`；`array unset wt`；`change=0`。
   - 对 `foreach kind {S C E P O}`：未勾选 / `paramS($r,kind)` 不存在 → continue；
     - `val = int(v(sampleRate) * paramS($r,kind))`；
     - 初判范围 `halfRange = int(0.06 * sampleRate / 2)`（±0.06 秒的一半 = ±30ms），`st/en` 夹在 `[0, sWork length]`；
     - 用 `sWork pitch -method ESPS -start st -end en -framelength 0.01 -windowlength 0.01 -maxpitch 800` 估 f0，失败则 `catch` 后 `seriestmp={}`（错误只 `puts`）；
     - 有 f0（`f0now > 0`）→ `halfRange = int(1.5 / f0now * sampleRate / 2)`（±0.75 个周期），重算 `st/en`；
     - 在 `[st,en)` 上扫描：记录瞬时值 `wt(i-st)`；`i>st && 前一点<=0 && 当前>0` 时把 `zc = i-1`；同时跟踪最大值 `max` 及其左侧最近的 `max_zc`；
     - `newParamS = double(max_zc) / sampleRate`；与 `orgParamS` 不同 → 写 `paramS($r,kind)`、`change=1`。
   - `change` 为真 → `paramS2paramU $r`；`updateProgressWindow 100*seq/llength(targetList)`；`seq++`。
5. 收尾：`deleteProgressWindow`、`set v(paramChanged) 1`、`setEPWTitle`、`Redraw all`、`pushUndo agn`（`A:2478-2484`）。

**写回**：`paramS($r,S/C/E/P/O)`、`paramU($r,1..5)`（经 `paramS2paramU`）、`v(paramChanged)`、undo 栈。

## 备注

- 文案 key 无缺失：`zeroCross,title/target/S/C/E/P/O/runAll/runSel`（`P:280-289`）、`.confm.c`（`P:21`）、`edit,zeroCross`（`S:33`）、`tool,zeroCross`（`S:90`）。
- **`t(zeroCross,sec)` = `Sec.`（`P:287`）是死 key**：本窗口与 `doZeroCross` 都没有引用它（源码里无 `$t(zeroCross,sec)`）。重写时不要凭空加「Sec.」标签。
- 「Apply selected region」文案说「region（区域）」，但实现是按**选中单元格所在的行**整行校正（`A:2396-2401`），不是按波形区间。文案与行为不完全对应（源码事实）。
- platform 差异写在按钮里：非 Darwin 才 `grab set/release`；Darwin 上额外 `deleteProgressWindow`。→ 同一按钮在 macOS 与 Windows 的行为不同（macOS 不 grab、且手动清进度窗）。
- `.do2` 执行完**不关窗**（`destroy` 被注释），并且 `grab release` 后窗口恢复可交互；连续点会重复压 undo。
- 窗口不可缩放（`wm resizable 0 0`），这是本文 6 个里两个固定尺寸窗口之一。
- 5 个 checkbutton 无 `-text`，且文字 label 与之 `pack -side left` 紧贴；checkbutton 的默认指示器与文字间距在无 `-text` 时仍会保留一小段空白（Tk 默认行为，**未指定**具体像素）。

---

# Auto Focus Settings（自动聚焦设置） (autoFocusSettings)

主窗口入口：菜单 Options → Mouse and Key Settings → `Auto Focus Settings`（`S:74`；`proc-setParam.tcl:9914`）。该设置决定「切换显示行时自动把视图滚到哪个参数」（使用点见 `A:3045-3048`）。

## 窗口

- **toplevel 名称**：`.afwindow`，来自全局变量 `afwindow`（`M:341`，`set afwindow .afwindow`；**不在** `globalVar.tcl` 里）。
- **wm title**：`$t(option,autoFocus)` = `Auto Focus Settings`（`S:74`，中文：自动聚焦设置）。`A:2353`。
- **resizable**：`wm resizable $afwindow 0 0` → **不可缩放**。`A:2354`。
- **protocol**：未设置 → Tk 默认。
- **Escape 绑定**：`bind $afwindow <Escape> "destroy $afwindow"`（`A:2355`）。
- **模态/父子关系**：独立 toplevel，父为 `.`；无 transient、无 grab → **非模态**。
- **重入保护**：`isExist`（`A:2351`）。
- **无按钮**（没有 OK/Cancel）→ 只能靠 Escape / 窗口关闭按钮 / 再点一次菜单（`isExist` 只会 raise+focus）来关闭。
- 结尾 `set v(autoFocus) $v(autoFocus)`（`A:2369`）是**自我赋值，无任何效果**（源码如此，推测原意是想「规范化」变量；重写时不要自行添加逻辑）。

## 控件树与布局

```
.afwindow                          toplevel（.afwindow）
└─ .afwindow.al                    frame  pack: 无选项
   ├─ .afwindow.al.t               label        pack -side top -anchor nw   -text "Auto Focus Settings"（与窗口标题同一文案，S:74）
   ├─ .afwindow.al.rs              radiobutton  pack -side top -anchor nw   -variable v(autoFocus) -value "S"     -text "Left Blank"（P:282）
   ├─ .afwindow.al.ro              radiobutton  pack -side top -anchor nw   -variable v(autoFocus) -value "O"     -text "Overlap"（P:286）
   ├─ .afwindow.al.rp              radiobutton  pack -side top -anchor nw   -variable v(autoFocus) -value "P"     -text "Pre-Utterance"（P:285）
   ├─ .afwindow.al.rc              radiobutton  pack -side top -anchor nw   -variable v(autoFocus) -value "C"     -text "Consonant"（P:283）
   ├─ .afwindow.al.re              radiobutton  pack -side top -anchor nw   -variable v(autoFocus) -value "E"     -text "Right Blank"（P:284）
   └─ .afwindow.al.rn              radiobutton  pack -side top -anchor nw   -variable v(autoFocus) -value "none"  -text "no focus"（P:292）
```

逐像素/布局事实：

- 全部 7 个控件 `pack -side top -anchor nw`（单条 `pack $w.t $w.rs $w.ro $w.rp $w.rc $w.re $w.rn -side top -anchor nw`，`A:2368`）→ 垂直单列、每个都贴左上，控件之间**无间距**（pack 默认 `pady 0`）。
- 顺序**必须照抄**：S, O, P, C, E, none（不是 S,C,E,P,O）。这与参数表的列序（S,O,P,C,E）一致，但**与 `zeroCross` 窗口的 S,C,E,P,O 顺序不同**——是源码事实，别「顺手统一」。
- frame `.al` 无 `-padx/-pady`，pack 无选项 → 内容贴窗口客户区左上角，且整个 frame 在窗口里居中（pack 默认 `anchor=center`）；由于窗口不可缩放且尺寸由内容决定，视觉上就是左上角起排。
- 无 label 冒号、无小标题分隔；第一行 label 与窗口标题文案完全相同。
- **推算**宽度 ≈ 最长 `-text`（"Pre-Utterance"）+ 单选圈 ≈ 150–180px；高度 ≈ 6 行文字 + label（系统字体相关，源码未指定）。

### 控件属性表

| Tk 路径 | 类型 | 字体 | 颜色 | relief / 边框 | 状态/其他 |
|---|---|---|---|---|---|
| `.afwindow` | toplevel | 未指定 | 未指定 | 未指定 | **不可缩放**，非模态 |
| `.afwindow.al` | frame | 未指定 | 未指定 | 未指定 | 无内边距 |
| `.afwindow.al.t` | label | 未指定 | 未指定 | 未指定 | 静态 |
| `.afwindow.al.rs` 等 6 个 | radiobutton | 未指定 | 未指定 | 未指定 | 同组变量 `v(autoFocus)`；无 `-command` |

## 默认值与数据

| 变量 | 初值 | 含义 / 取值 | 出处 |
|---|---|---|---|
| `v(autoFocus)` | `"P"` | 换行时聚焦的参数种类；取值 `S`/`C`/`E`/`P`/`O`/`none` | `G:74`（注释：表示行を変えたときにどのパラメータにフォーカスするか） |
| `afwindow` | `.afwindow` | 窗口路径 | `M:341` |

- 该变量属于 `v` 数组，`v` 在启动保存列表里（`G:228`），且 `autoFocus` 不在排除列表（`G:241-249`）→ **修改会被写入 `setParam-init.tcl`，下次启动保留**。
- 消费点：`A:3045-3048` 判断 `v(sndLength)>0 && v(autoFocus) != "none"` 且 `paramS($row,$v(autoFocus))` 存在、不等于 `_UNSET_` 时，把画布 `xview moveto` 到该参数位置（居中）。
- 无输入验证（纯单选）；默认 `"P"` 对应 `.rp` 被选中。

## 按钮/回调

**没有任何按钮。** 6 个 radiobutton 均无 `-command`，点击即由 Tk 直接写 `v(autoFocus)`（即时生效，无「确定」步骤，无撤销）。

## 备注

- 文案 key 无缺失：`option,autoFocus`（`S:74`）、`zeroCross,S/O/P/C/E`（`P:282-286`）、`autoFocus,none`（`P:292`）。
- 复用 `t(zeroCross,*)` 的参数名文案 → 改一处会同时影响 `zeroCross` 窗口与本窗口（重写时若拆分资源，需注意语义共享）。
- 没有 OK/Cancel 是源码事实：选中即生效，误点无法取消（只能再点回原项）。
- `set v(autoFocus) $v(autoFocus)` 是空操作（`A:2369`），不要当成「刷新」逻辑。
- 窗口固定尺寸；没有 `raise`/`focus`；再次从菜单打开时 `isExist` 只做 raise+focus。
- 与 `zeroCross` 一样，checkbutton/radiobutton 的顺序与参数表列序不完全一致（此处 S,O,P,C,E,none 与列序 1,2,3,4,5 一致；`zeroCross` 则是 S,C,E,P,O）。

---

# Confirmed（左右 blank 裁剪启用确认） (cutBlankConfirm)

**本 proc 没有自己的窗口**：它只弹一个 Tk 模态对话框（`tk_dialog`）。调用入口：菜单 Options → Mouse and Key Settings → 勾选 `F9 crops the region between the right and left blanks.`（`S:63`；`proc-setParam.tcl:9901`，`snack::menuCheck ... v(cutBlank) {cutBlankConfirm}`）。

> 时序提醒：Tk 的 checkbutton 型菜单项语义是**先写 `-variable`、再调 `-command`**，所以回调本 proc 时 `v(cutBlank)` 已是「勾选后」的新值（`snack::menuCheck` 的实现不在本次只读范围内，此点属 Tk 标准语义推断，源码未显式写出）。

## 窗口

- **对话框路径**：`.confm`（`tk_dialog` 的第一个参数，`A:2495`）。`tk_dialog` 内部会创建 `toplevel .confm`（并自带 `grab`，构成**模态**）。
- **wm title**：`$t(.confm)` = `Confirmed`（`P:12`，中文：确认）。作为 `tk_dialog` 的 `title` 参数。
- **resizable**：源码未设置；由 `tk_dialog` 库决定（Tcl/Tk 8.6.4 的 `library/dialog.tcl` **不在本次只读范围内**，未核实）。
- **protocol**：源码未设置；同上未核实（注意：关闭按钮是否可关窗、是否被库屏蔽，属库行为）。
- **Escape 绑定**：**本 proc 不绑定 Escape**（源码里对 `.confm` 没有任何 `bind`）。Escape/Return 的响应完全由 `tk_dialog` 库内部实现决定，**未从源码核实**；重写时不要把「Escape = No」当作源码约定。
- **模态/父子关系**：源码未传 `-parent`；`tk_dialog` 是否会 `grab` 也属库行为（惯例上是模态，但**本文未核实**）。
- **无 `isExist` 检查**：本 proc 不是单例，也没有对已有 `.confm` 做保护；同名窗口已存在时的行为由 `tk_dialog` 库决定（**未核实**）。

## 控件树与布局

控件全部由 `tk_dialog` 库生成，源码只给参数（`A:2495-2496`）：

```
tk_dialog .confm  <title>  <text>  question  1  Yes  No
          ↑窗口   ↑t(.confm) ↑t(cutBlankConfirm,q) ↑bitmap ↑default ↑按钮1 ↑按钮2
```

- 标题：`Confirmed`（`P:12`）
- 正文：`$t(cutBlankConfirm,q)` = `Enabling the wave cut mode (F9 key). Undo history is cleared whenever performing this operation. Is it OK?`（`P:428`，中文：启用波形裁剪模式（F9）。每次执行该操作都会清空撤销历史。可以吗？）
- 位图：`question`
- 默认按钮索引：`1` → **默认是第二个按钮（No）**
- 按钮 1：`$t(.confm.yes)` = `Yes`（`P:16`，索引 0）
- 按钮 2：`$t(.confm.no)` = `No`（`P:17`，索引 1）
- 布局：由 `tk_dialog` 内部实现决定（**源码未指定**，本次未核实库源码）；重写时若用 Avalonia 自绘需自行贴近 Tk 的 `tk_dialog` 外观。

### 控件属性表

| 控件 | 类型 | 字体 | 颜色 | relief / 边框 | 状态/其他 |
|---|---|---|---|---|---|
| `.confm` | toplevel（tk_dialog 生成） | 未指定 | 未指定 | 未指定 | 模态（内部 grab） |
| 正文 label | label（tk_dialog 生成） | 未指定 | 未指定 | 未指定 | 长文本；是否换行/如何换行由库实现，未核实 |
| `Yes` / `No` | button（tk_dialog 生成） | 未指定 | 未指定 | 未指定 | `No` 为默认按钮（default=1） |

## 默认值与数据

| 变量 | 初值 | 含义 | 出处 |
|---|---|---|---|
| `v(cutBlank)` | `0` | 1 = 按 F9 裁剪左右 blank 外侧；0 = 关闭 | `M:146`（**不在** `globalVar.tcl`，在主程序初始化段） |

- `v(cutBlank)` 属于 `v` 数组且未被排除 → 写入 `setParam-init.tcl`，下次启动保留。
- 本 proc 的判定逻辑（`A:2493-2500`）：
  ```
  if $v(cutBlank) {            ;# 只有「被勾上」才弹确认
    act = tk_dialog ...        ;# Yes=0 / No=1
    if {$act == 1} { set v(cutBlank) 0 }   ;# 选 No → 回滚勾选
  }
  ```
- 因为菜单先写变量再回调，所以「取消勾选」时 `v(cutBlank)=0`，**不会**弹框（条件不成立），也不会做任何其它事情。

## 按钮/回调

| 按钮 | 点击后 |
|---|---|
| `Yes`（索引 0） | 返回 0 → `act != 1` → **不做任何事**，`v(cutBlank)` 保持 1（裁剪模式生效）。注意：**实际启用动作不是在这里做的**——真正的裁剪由 F9 触发 `cutBlank`（`M:399` `bind . <KeyPress-F9> cutBlank`），本 proc 只负责确认。 |
| `No`（索引 1，**默认按钮**） | `act == 1` → `set v(cutBlank) 0`（回滚勾选变量）；菜单勾选标记是否跟着变，取决于 `snack::menuCheck` 的变量绑定实现，**未核实**。 |

- 两种情况都**不** `raise`/`focus` 主窗口；`tk_dialog` 销毁时释放 grab。
- **不清空 undo 历史**：文案说「每次执行都会清空撤销历史」，但清空动作发生在 `cutBlank` 实际执行时（本文档范围外，`A:2506` 起），本确认框只提示。

## 备注

- 文案 key 无缺失：`cutBlankConfirm,q`（`P:428`）、`.confm`（`P:12`）、`.confm.yes`（`P:16`）、`.confm.no`（`P:17`）、`option,cutBlank`（`S:63`）。
- 文案里 `(F9 key)` 与 `operation.` 后一个空格、`Is it OK?` 分开写，均为原文（`P:428`）。
- 源码**没有**检查「确认框是否已存在」，也没 `catch` `tk_dialog`；快速连续触发时会发生什么取决于库实现（**未核实**），属未处理情形。
- `v(cutBlank)` 的回滚只改变量，**不改菜单勾选显示**——由 `snack::menuCheck` 的变量绑定自动同步（具体由 snack 库实现，**源码未指定**）。
- 这是本文档 6 个 proc 中唯一**没有自有 toplevel、没有控件树（全部由 Tk 库生成）**的一个；重写为 Avalonia 时需按 `MessageBox`（Yes/No，默认 No）实现，并保留「先改变量再确认、No 时回滚」的时序。

---

# 附：6 个 proc 的公共差异速查

| proc | 窗口/对话框 | Tk 路径 | 尺寸可调 | Escape | 模态 | 点完是否关窗 | 初始焦点 |
|---|---|---|---|---|---|---|---|
| `changeCell` | toplevel | `.chaWindow` | 是（未设 resizable） | 是 | 否 | Go/Cancel 都关 | `focus $f1.e` 后又 `focus $chCell(w)`（见备注） |
| `changeAlias` | toplevel | `.traWindow` | 是 | 是 | 否 | 三个按钮都关 | `focus $f.e0` |
| `cutWav` | toplevel | `.cutWindow` | 是 | 是 | 否 | Go/Cancel 都关 | 未指定 |
| `zeroCross` | toplevel | `.zerocross` | **否**（0 0） | 是 | 平时否，执行中 grab | do 关 / do2 **不关** | 未指定 |
| `autoFocusSettings` | toplevel | `.afwindow` | **否**（0 0） | 是 | 否 | **无按钮** | 未指定 |
| `cutBlankConfirm` | tk_dialog | `.confm` | 库实现（未核实） | 库实现（未核实） | 库实现（惯例为模态，未核实） | 库实现 | 库实现 |

<!-- 本文档由逆向记录生成：只读源码，未修改任何 .cs/.axaml。 -->
