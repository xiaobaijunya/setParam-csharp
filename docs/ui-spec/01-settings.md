# Advanced Settings (settings)

> 事实来源（只读，未做任何修改）：
> - `source_proc-setParam.tcl`（`docs/reference-utf8/source_proc-setParam.tcl`）
> - `source_globalVar.tcl`（`docs/reference-utf8/source_globalVar.tcl`）
> - `source_setParam.tcl`（`docs/reference-utf8/source_setParam.tcl`）
> - 英文文案表 `proc-text.tcl` / `setParam-text.tcl`（`setParam-english-4.0-b170506/message/`）
>
> 本文只描述源码写了的东西。源码没写的一律标 **未指定**。凡涉及 Tk 库默认值/库过程内部行为，均单独标注为“Tk 库行为”，并注明不是本程序源码指定。
> 文中的 `file:line` 均指上述事实来源文件。

---

## 窗口

| 项目 | 值 | 依据 |
|---|---|---|
| proc | `proc settings {}` | `source_proc-setParam.tcl:7423-7704` |
| toplevel 变量 | `swindow`（全局） | `source_proc-setParam.tcl:7424` |
| toplevel 实际路径 | `.settings` | `source_setParam.tcl:327`（`set swindow .settings`） |
| WM 标题 | `$t(settings,title)` = **"Advanced Settings"** | `source_proc-setParam.tcl:7430`；`proc-text.tcl:317` |
| 中文含义 | 高级设置 | — |
| `wm resizable` | `0 0`（宽、高均不可改变；固定尺寸） | `source_proc-setParam.tcl:7431` |
| `wm geometry` | **未指定**（无 `wm geom`/`wm minsize`/`wm maxsize`），尺寸=各控件请求尺寸之和，位置由窗口管理器决定 | 全 proc 无相应调用 |
| 模态 | **非模态**：无 `grab set`、无 `wm transient` | 全 proc 无相应调用；对比 `waitWindow` 用了 `grab set` + `wm transient`（`:1006`、`:1010`） |
| 父子关系 | Tk 上是根窗口 `.` 的子 toplevel，但未声明 transient，故在 WM 层是**独立顶层窗口**（独立任务栏按钮） | 同上一行 |
| `wm protocol` | **未指定**（未设 `WM_DELETE_WINDOW`）。Tk 对被管理 toplevel 的默认行为是直接 `destroy`，即点窗口 X 只销毁窗口、**不还原备份** | 全 proc 无 `wm protocol`；对比 `source_proc-setParam.tcl:9068` 给 `.entpwindow` 显式设了 protocol |
| Escape 绑定 | `bind $swindow <Escape> "destroy $swindow"` —— Escape 只销毁窗口，**不还原参数**（与 Cancel 按钮行为不同！） | `source_proc-setParam.tcl:7432` |
| 重入保护 | `if [isExist $swindow] return`：窗口已存在时 `raise` + `focus` 后返回，不重建 | `source_proc-setParam.tcl:7428`；`isExist` 见 `:5045-5053` |
| 初次显示 | 无 `raise`/`focus`/`wm deiconify`/`update idletasks`（对比 `ioSettings` 在 `:5174-5175` 显式 raise+focus），故新窗口是否抢焦点由 WM 决定 = **未指定** | 全 proc |
| Destroy 绑定 | `bind $swindow <Destroy> { trace vdelete f0 w calcFreq }` | `source_proc-setParam.tcl:7652` |
| 打开入口 | ① 右键菜单 `$t(PopUpMenu,settings)` = "Preferences"（`source_proc-setParam.tcl:8812`；`proc-text.tcl:376`）② Options 菜单 `$t(option,settings)` = "Advanced Settings"（`source_proc-setParam.tcl:9916`；`setParam-text.tcl:70`） | 同左 |
| 关闭后是否重绘 | Cancel 与 OK 都调用 `Redraw all`；Escape / 标题栏 X **不调用** Redraw | `:7663`、`:7700`、`:7432` |

窗口打开即做的全局备份（`source_proc-setParam.tcl:7434-7436`）：

```
array set v_bk     [array get v]
array set power_bk [array get power]
array set f0_bk    [array get f0]
```

`v_bk` / `power_bk` / `f0_bk` 必须是全局数组（源码注释 `:7425` 明确说明：不做全局则 Cancel 无法恢复）。所有输入控件都用 `-textvar` 直接绑定到 `v(...)` / `power(...)` / `f0(...)`，所以**打字即改全局值**，备份只在 Cancel 时用于回滚。

全局声明（`:7424`）：

```
global swindow v sv power f0 v_bk power_bk f0_bk snd t
```

---

## 控件树与布局

全部使用 **pack**，本窗口**没有 grid / place**，也**没有** listbox / text / canvas / table / scrollbar。所有控件 `-state` 均为默认 `normal`（源码未设任何 `-state`、未设任何禁用逻辑）。所有字体均**未指定**（Tk 默认 `TkDefaultFont`，Windows 下为 Segoe UI 9 —— Tk 库/平台默认，非源码指定；源码里唯一的字体变量 `v(sfont)` 只用于主画布，见 `source_globalVar.tcl:53`）。

### 顶层两列

```
.settings                              toplevel  $swindow（wm title "Advanced Settings"）
├─ .settings.l                         frame     pack -side left -anchor n -fill y -padx 2 -pady 2   [7439-7440]
└─ .settings.r                         frame     pack -side left -anchor n -fill both -expand true -padx 2 -pady 2   [7566-7567]
```

- 左列 `.settings.l` 只竖向拉伸（fill y），不横向扩展，宽度由内容请求宽度决定。
- 右列 `.settings.r` 双向填充并 `-expand true`，吃掉剩余空间。
- 两列各自 2px 外边距；列与列之间因此有 2+2=4px 间隙。

### 第一列 `.settings.l`

```
.settings.l
├─ .settings.l.lf1      labelframe  "<Waveform>"   pack -anchor w -fill x   [7444-7446]
├─ .settings.l.lf2      labelframe  "<Spectrum>"   pack -anchor w -fill x   [7475-7477]
└─ .settings.l.lf3      labelframe  "<Power>"      pack -anchor w -fill x   [7538-7540]
```

三个 labelframe 依次自上而下 pack，均为 `-relief groove`、`-padx 5 -pady 5`、`-bd` 未指定（Tk labelframe 默认 2）、`-labelanchor` 未指定（Tk 默认 nw）。labelframe 之间无 pady，故上下边框相接（0px 间隙）。

#### `.settings.l.lf1` — `<Waveform>`（`source_proc-setParam.tcl:7444-7471`）

```
.settings.l.lf1                          labelframe  text=t(settings,wave)="<Waveform>"
                                         relief=groove, padx=5, pady=5
├─ .settings.l.lf1.f4w                   frame       pack -anchor nw                      [7449-7451]
│  └─ .settings.l.lf1.f4w.wavColor       frame       pack -anchor nw（由 setColor 创建）  [setColor:4882]
│     ├─ ....wavColor.l                  label       pack -side left                       [4883,4886]
│     │     text = t(settings,waveColor) = "Waveform Colour: "（中文：波形颜色：；**末尾含 1 个空格**）
│     │     -width 20（字符）  -anchor nw
│     ├─ ....wavColor.l2                 label       pack -side left                       [4884,4886]
│     │     -textvar v(wavColor)  -width 7（字符）  -anchor nw  -bg $v(wavColor)
│     │     作用：色块。文字显示颜色名（默认 "black"），背景即该颜色
│     └─ ....wavColor.b                  button      pack -side left                       [4885-4886]
│           text = t(setColor,selColor) = "Colour Setting"（中文：颜色设置）
│           -command "chooseColor <w>.l2 wavColor <创建时颜色>"
├─ .settings.l.lf1.fs                    frame       pack -anchor w                       [7454]
│  ├─ .settings.l.lf1.fs.l               label       pack -side left                       [7455,7461]
│  │     text = t(settings,waveScale) = "Max Value of Vertical Axis(0-32768, 0=autoscale)"
│  │     中文：纵轴最大值（0-32768，0=自动缩放）
│  │     -width 35（字符）  -anchor w
│  └─ .settings.l.lf1.fs.e               entry       pack -side left                       [7456-7461]
│        -textvar v(waveScale)  -width 6（字符）
│        -validate key  -validatecommand {...}（见“默认值与数据/验证规则”）
└─ .settings.l.lf1.f20                   frame       pack -anchor w                       [7464]
   ├─ .settings.l.lf1.f20.l              label       pack -side left                       [7465,7471]
   │     text = t(settings,sampleRate) = "Sampling Frequency \[Hz\]: "
   │     实际显示："Sampling Frequency [Hz]: "（中文：采样频率[Hz]：；**末尾含 1 个空格**）
   │     -width 35  -anchor w
   └─ .settings.l.lf1.f20.e              entry       pack -side left                       [7466-7471]
         -textvar v(sampleRate)  -width 6  -validate key  -validatecommand {...}
```

像素/字符级要点：
- `-width 35` 的标签只有 35 字符宽，而 "Max Value of Vertical Axis(0-32768, 0=autoscale)" 有 48 字符 → 按 Tk label 语义**文本被裁剪**（Tk 库行为；本窗口无截图可核对，见“备注”）。
- 行内三个控件 `pack -side left`，**无 padx/pady** ⇒ 标签与输入框间距 0px。
- 行与行之间也无 pady ⇒ 0px 垂直间隙，行高由该行最高控件决定。

#### `.settings.l.lf2` — `<Spectrum>`（`source_proc-setParam.tcl:7475-7534`）

```
.settings.l.lf2                          labelframe  text=t(settings,spec)="<Spectrum>"
                                         relief=groove, padx=5, pady=5
├─ .settings.l.lf2.f45                   frame       pack -anchor w                       [7480]
│  ├─ .settings.l.lf2.f45.l              label       pack -side left                       [7481,7483]
│  │     text = t(settings,specColor) = "Spectrum Colour: "（中文：频谱颜色：；末尾 1 空格）
│  │     -width 20  -anchor w
│  └─ .settings.l.lf2.f45.cm             optionMenu  pack -side left                       [7482-7483]
│        tk_optionMenu ... v(cmap) grey color1 color2
│        菜单项字面量："grey" "color1" "color2"（**英文表未翻译这三个键名，界面上就是这三个原始键名**）
├─ .settings.l.lf2.f20                   frame       pack -anchor w                       [7486]
│  ├─ .settings.l.lf2.f20.l              label       pack -side left   text=t(settings,maxFreq)="Maximum Frequency \[Hz\]: "（中文：最高频率[Hz]：）  -width 20  -anchor w   [7487]
│  ├─ .settings.l.lf2.f20.e              entry       pack -side left   -textvar v(topfr)  -width 6  -validate all  -vcmd {isDouble %P}   [7488]
│  └─ .settings.l.lf2.f20.s              scale       pack -side left   -variable v(topfr) -orient horiz -from 0 -to $v(sampleRate)/2 -showvalue 0   [7489-7490]
│        （-to 默认实例化为 44100/2 = 22050；窗口打开期间不随采样率变化，见“备注”）
├─ .settings.l.lf2.f30                   frame       pack -anchor w                       [7494]
│  ├─ .settings.l.lf2.f30.l              label       pack -side left   text=t(settings,brightness)="Brightness: "（中文：亮度：）  -width 20  -anchor w   [7495]
│  ├─ .settings.l.lf2.f30.e              entry       pack -side left   -textvar v(brightness) -width 6 -validate all -vcmd {isDouble %P}   [7496]
│  └─ .settings.l.lf2.f30.s              scale       pack -side left   -variable v(brightness) -orient horiz -from -100 -to 100 -res 0.1 -showvalue 0   [7497-7498]
├─ .settings.l.lf2.f31                   frame       pack -anchor w                       [7502]
│  ├─ .settings.l.lf2.f31.l              label       pack -side left   text=t(settings,contrast)="Contrast: "（中文：对比度：）  -width 20  -anchor w   [7503]
│  ├─ .settings.l.lf2.f31.e              entry       pack -side left   -textvar v(contrast) -width 6 -validate all -vcmd {isDouble %P}   [7504]
│  └─ .settings.l.lf2.f31.s              scale       pack -side left   -variable v(contrast) -orient horiz -from -100 -to 100 -res 0.1 -showvalue 0   [7505-7506]
├─ .settings.l.lf2.f32                   frame       pack -anchor w                       [7510]
│  ├─ .settings.l.lf2.f32.l              label       pack -side left   text=t(settings,fftLength)="FFT Length \[sample\]: "（中文：FFT 长度[采样点]：）  -width 20  -anchor w   [7511]
│  └─ .settings.l.lf2.f32.om             optionMenu  pack -side left   v(fftlen) 取值 8 16 32 64 128 256 512 1024 2048 4096   [7512-7513]
├─ .settings.l.lf2.f33                   frame       pack -anchor w                       [7516]
│  ├─ .settings.l.lf2.f33.l              label       pack -side left   text=t(settings,fftWinLength)="Window Width \[sample\]: "（中文：窗宽[采样点]：）  -width 20  -anchor w   [7517]
│  ├─ .settings.l.lf2.f33.e              entry       pack -side left   -textvar v(winlen) -width 6 -validate all -vcmd {isDouble %P}   [7518]
│  └─ .settings.l.lf2.f33.s              scale       pack -side left   -variable v(winlen) -orient horiz -from 8 -to 4096 -showvalue 0   [7519-7520]
├─ .settings.l.lf2.f34                   frame       pack -anchor w                       [7524]
│  ├─ .settings.l.lf2.f34.l              label       pack -side left   text=t(settings,fftPreemph)="Pre-emphasis: "（中文：预加重：）  -width 20  -anchor w   [7525]
│  └─ .settings.l.lf2.f34.e              entry       pack -side left   -textvar v(preemph) -width 6 -validate all -vcmd {isDouble %P}   [7526-7527]
│        （本行**没有** scale）
└─ .settings.l.lf2.f35                   frame       pack -anchor w                       [7530]
   ├─ .settings.l.lf2.f35.lwn            label       pack -side left   text=t(settings,fftWinKind)="Window Type"（中文：窗类型；**无冒号**）  -width 20  -anchor w   [7531]
   └─ .settings.l.lf2.f35.mwn            optionMenu  pack -side left   v(window) 取值 Hamming Hanning Bartlett Blackman Rectangle   [7532-7534]
```

控件名不一致（复刻时别改名）：本组 label 用 `.l`，但窗类型行用 `.lwn` / `.mwn`（`:7531-7534`）。

#### `.settings.l.lf3` — `<Power>`（`source_proc-setParam.tcl:7538-7561`）

```
.settings.l.lf3                          labelframe  text=t(settings,pow)="<Power>"
                                         relief=groove, padx=5, pady=5
├─ .settings.l.lf3.f4p                   frame       pack -anchor nw                      [7543-7545]
│  └─ .settings.l.lf3.f4p.powcolor       frame       pack -anchor nw（setColor 创建）
│     ├─ ....powcolor.l                  label       pack -side left   text=t(settings,powColor)="Power Curve Colour: "（中文：功率曲线颜色：）  -width 20  -anchor nw   [4883]
│     ├─ ....powcolor.l2                 label       pack -side left   -textvar v(powcolor)  -width 7  -anchor nw  -bg $v(powcolor)   [4884]
│     └─ ....powcolor.b                  button      pack -side left   text="Colour Setting"  -command "chooseColor <w>.l2 powcolor <创建时颜色>"   [4885]
├─ .settings.l.lf3.ffl                   frame       pack -anchor w（packEntryPower 创建）  [4899-4905]
│  ├─ ....ffl.lfl                        label       pack -side left   text=t(settings,powLength)="Power Sampling Unit \[sec\]: "（中文：功率取样单位[秒]：）  -width 20  -anchor w   [4902]
│  └─ ....ffl.efl                        entry       pack -side left   -textvar power(frameLength)  -width 6  -validate key  -vcmd {isDouble %P}   [4903]
├─ .settings.l.lf3.fem                   frame       pack -anchor w（packEntryPower）      [7551]
│  ├─ ....fem.lfl                        label       pack -side left   text=t(settings,powPreemph)="Pre-emphasis: "（中文：预加重：）  -width 20  -anchor w   [4902]
│  └─ ....fem.efl                        entry       pack -side left   -textvar power(preemphasis)  -width 6  -validate key  -vcmd {isDouble %P}   [4903]
├─ .settings.l.lf3.fwl                   frame       pack -anchor w（packEntryPower）      [7554]
│  ├─ ....fwl.lfl                        label       pack -side left   text=t(settings,winLength)="Window Width \[sec\]: "（中文：窗宽[秒]：）  -width 20  -anchor w   [4902]
│  └─ ....fwl.efl                        entry       pack -side left   -textvar power(windowLength)  -width 6  -validate key  -vcmd {isDouble %P}   [4903]
└─ .settings.l.lf3.fwn                   frame       pack -anchor w                       [7557]
   ├─ .settings.l.lf3.fwn.lwn            label       pack -side left   text=t(settings,powWinKind)="Window Type: "（中文：窗类型：）  -width 20  -anchor w   [7558]
   └─ .settings.l.lf3.fwn.mwn            optionMenu  pack -side left   power(window) 取值 Hamming Hanning Bartlett Blackman Rectangle   [7559-7561]
```

注意：power 的三个输入行是 `packEntryPower` 生成的，内部子控件名固定为 `.lfl` / `.efl`（`:4902-4903`），与手写的 `.l` / `.e` 不同。

### 第二列 `.settings.r`

```
.settings.r
├─ .settings.r.lf4        labelframe  "<F0 (Pitch)>"  pack -anchor w -fill x        [7571-7573]
└─ .settings.r.f          frame       pack -anchor e -side bottom -padx 2 -pady 2   [7656]
```

#### `.settings.r.lf4` — `<F0 (Pitch)>`（`source_proc-setParam.tcl:7571-7625`）

```
.settings.r.lf4                          labelframe  text=t(settings,f0)="<F0 (Pitch)>"
                                         relief=groove, padx=5, pady=5
├─ .settings.r.lf4.f4f                   frame       pack -anchor nw                      [7576-7578]
│  └─ .settings.r.lf4.f4f.f0color        frame       pack -anchor nw（setColor）
│     ├─ ....f0color.l                   label       pack -side left  text=t(settings,f0Color)="F0 Curve Colour: "（中文：F0 曲线颜色：）  -width 20  -anchor nw   [4883]
│     ├─ ....f0color.l2                  label       pack -side left  -textvar v(f0color)  -width 7  -anchor nw  -bg $v(f0color)   [4884]
│     └─ ....f0color.b                   button      pack -side left  text="Colour Setting"  -command "chooseColor <w>.l2 f0color <创建时颜色>"   [4885]
├─ .settings.r.lf4.p1                    frame       pack -anchor w                       [7581]
│  ├─ .settings.r.lf4.p1.l               label       pack -side left  text=t(settings,f0Argo)="Analysis Algorithm: "（中文：分析算法：）  -width 20  -anchor w   [7582]
│  └─ .settings.r.lf4.p1.mt              optionMenu  pack -side left  f0(method) 取值 ESPS AMDF   [7583-7584]
├─ .settings.r.lf4.p2                    frame       pack -anchor w（packEntryF0）        [7587]
│  ├─ ....p2.lfl                         label       pack -side left  text=t(settings,f0Length)="F0 Sampling Frequency \[sec\]: "（中文：F0 取样频率[秒]：）  -width 20  -anchor w   [4913]
│  └─ ....p2.efl                         entry       pack -side left  -textvar f0(frameLength)  -width 6  -validate key  -vcmd {isDouble %P}   [4914]
├─ .settings.r.lf4.p3                    frame       pack -anchor w（packEntryF0）        [7588]
│  ├─ ....p3.lfl                         label       pack -side left  text=t(settings,f0WinLength)="Window Width \[sec\]: "（中文：窗宽[秒]：）  -width 20  -anchor w   [4913]
│  └─ ....p3.efl                         entry       pack -side left  -textvar f0(windowLength)  -width 6  -validate key  -vcmd {isDouble %P}   [4914]
├─ .settings.r.lf4.p4                    frame       pack -anchor w（packEntryF0）        [7589]
│  ├─ ....p4.lfl                         label       pack -side left  text=t(settings,f0Max)="Maximum F0 \[Hz\]: "（中文：F0 最大值[Hz]：）  -width 20  -anchor w   [4913]
│  └─ ....p4.efl                         entry       pack -side left  -textvar f0(max)  -width 6  -validate key  -vcmd {isDouble %P}   [4914]
├─ .settings.r.lf4.p5                    frame       pack -anchor w（packEntryF0）        [7590]
│  ├─ ....p5.lfl                         label       pack -side left  text=t(settings,f0Min)="Minimum F0 \[Hz\]: "（中文：F0 最小值[Hz]：）  -width 20  -anchor w   [4913]
│  └─ ....p5.efl                         entry       pack -side left  -textvar f0(min)  -width 6  -validate key  -vcmd {isDouble %P}   [4914]
├─ .settings.r.lf4.p6                    frame       pack -anchor w                       [7593]
│  ├─ .settings.r.lf4.p6.l               label       pack -side left  text=t(settings,f0Unit)="Display Unit: "（中文：显示单位：）  -width 20  -anchor w   [7594]
│  └─ .settings.r.lf4.p6.mt              optionMenu  pack -side left  f0(unit) 取值 Hz semitone   [7595-7596]
├─ .settings.r.lf4.p7cb                  checkbutton  **不 pack**；仅作 p7 的 -labelwidget   [7599-7600]
│     text=t(settings,f0FixRange)="Fix Display Area: "（中文：固定显示范围：）
│     -variable f0(fixShowRange)  -onvalue 1  -offvalue 0  -anchor w
├─ .settings.r.lf4.p7                    labelframe  -labelwidget .p7cb  -relief ridge  -padx 5 -pady 5
│                                        pack -anchor w -fill x                                [7601-7602]
│  ├─ .settings.r.lf4.p7.tl1             frame       pack -fill x（packToneList 创建）        [4923]
│  │  ├─ ....tl1.l                       label       pack -side left  text=t(settings,f0FixRange,h)="Maximum: "（中文：最大值：）  -width 10  -anchor w   [4925]
│  │  ├─ ....tl1.t                       optionMenu  pack -side left  变量 f0(showMaxTone)，菜单项 = $sv(toneList) 12 个音名   [4927,4941]
│  │  ├─ ....tl1.o                       optionMenu  pack -side left  变量 f0(showMaxOctave)，菜单项 = 2 3 4 5（由 sinScaleMin..sinScaleMax 循环生成）   [4929-4933,4941]
│  │  ├─ ....tl1.play                    button      pack -side left  -bitmap snackPlay，-text t(packToneList,play)="Play"（中文：播放）
│  │  │                                              -command "playSin [tone2freq $f0(showMaxTone)$f0(showMaxOctave)] $f0(checkVol) $v(sampleRate)"   [4935-4936]
│  │  ├─ ....tl1.showMaxTmp              label       pack -side left  -textvar f0(showMaxTmp)  -width 3  -anchor e   [4938]
│  │  └─ ....tl1.unit                    label       pack -side left  -text "Hz"（**硬编码，不来自文案表**）   [4939]
│  ├─ .settings.r.lf4.p7.tl2             frame       pack -fill x（packToneList）            [7605-7606]
│  │  ├─ ....tl2.l                       label       pack -side left  text=t(settings,f0FixRange,l)="Minimum: "（中文：最小值：）  -width 10  -anchor w   [4925]
│  │  ├─ ....tl2.t                       optionMenu  pack -side left  变量 f0(showMinTone)   [4927]
│  │  ├─ ....tl2.o                       optionMenu  pack -side left  变量 f0(showMinOctave)   [4933]
│  │  ├─ ....tl2.play                    button      pack -side left  -bitmap snackPlay，-text "Play"
│  │  │                                              -command "playSin [tone2freq $f0(showMinTone)$f0(showMinOctave)] $f0(checkVol) $v(sampleRate)"   [4935-4936]
│  │  ├─ ....tl2.showMinTmp              label       pack -side left  -textvar f0(showMinTmp)  -width 3  -anchor e   [4938]
│  │  └─ ....tl2.unit                    label       pack -side left  -text "Hz"   [4939]
├─ .settings.r.lf4.p8cb                  checkbutton  **不 pack**；作 p8 的 -labelwidget   [7609-7610]
│     text=t(settings,grid)="Show Key Grids"（中文：显示音名网格）
│     -variable f0(showToneLine)  -onvalue 1  -offvalue 0  -anchor w
├─ .settings.r.lf4.p8                    labelframe  -labelwidget .p8cb  -relief ridge  -padx 5 -pady 5
│                                        pack -anchor w -fill x                                [7611-7612]
│  └─ .settings.r.lf4.p8.toneLineColor   frame       pack -anchor nw（setColor）             [7613]
│     ├─ ....toneLineColor.l             label       pack -side left  text=t(settings,gridColor)="Grid Colour: "（中文：网格颜色：）  -width 20  -anchor nw   [4883]
│     ├─ ....toneLineColor.l2            label       pack -side left  -textvar v(toneLineColor)  -width 7  -anchor nw  -bg $v(toneLineColor)   [4884]
│     └─ ....toneLineColor.b             button      pack -side left  text="Colour Setting"  -command "chooseColor <w>.l2 toneLineColor <创建时颜色>"   [4885]
├─ .settings.r.lf4.p9cb                  checkbutton  **不 pack**；作 p9 的 -labelwidget   [7616-7617]
│     text=t(settings,target)="Show Target Tone"（中文：显示目标音）
│     -variable f0(showTgtLine)  -onvalue 1  -offvalue 0  -anchor w
├─ .settings.r.lf4.p9                    labelframe  -labelwidget .p9cb  -relief ridge  -padx 5 -pady 5
│                                        pack -anchor w -fill x                                [7618-7619]
│  ├─ .settings.r.lf4.p9.tl              frame       pack -fill x（packToneList）            [7620-7621]
│  │  ├─ ....tl.l                        label       pack -side left  text=t(settings,targetTone)="Target Tone: "（中文：目标音：）  -width 10  -anchor w   [4925]
│  │  ├─ ....tl.t                        optionMenu  pack -side left  变量 f0(tgtTone)   [4927]
│  │  ├─ ....tl.o                        optionMenu  pack -side left  变量 f0(tgtOctave)   [4933]
│  │  ├─ ....tl.play                     button      pack -side left  -bitmap snackPlay，-text "Play"
│  │  │                                              -command "playSin [tone2freq $f0(tgtTone)$f0(tgtOctave)] $f0(checkVol) $v(sampleRate)"   [4935-4936]
│  │  ├─ ....tl.tgtFreqTmp               label       pack -side left  -textvar f0(tgtFreqTmp)  -width 3  -anchor e   [4938]
│  │  └─ ....tl.unit                     label       pack -side left  -text "Hz"   [4939]
│  ├─ .settings.r.lf4.p9.tgtf0color      frame       pack -anchor nw（setColor）             [7622]
│  │  ├─ ....tgtf0color.l                label       pack -side left  text=t(settings,targetColor)="Target Tone Colour: "（中文：目标音颜色：）  -width 20  -anchor nw   [4883]
│  │  ├─ ....tgtf0color.l2               label       pack -side left  -textvar v(tgtf0color)  -width 7  -anchor nw  -bg $v(tgtf0color)   [4884]
│  │  └─ ....tgtf0color.b                button      pack -side left  text="Colour Setting"  -command "chooseColor <w>.l2 tgtf0color <创建时颜色>"   [4885]
│  ├─ .settings.r.lf4.p9.al              label       pack -side left                        [7623,7625]
│  │     text=t(settings,autoSetting)="Parameter Change According to Target: "
│  │     中文：按目标音自动更改参数：；**末尾 1 个空格**；-anchor nw；-width 未指定（自然宽度）
│  └─ .settings.r.lf4.p9.ab              button      pack -side left                        [7624-7625]
│        text=t(.confm.run)="Go"（中文：执行）
│        -command autoF0Settings；-width 未指定
```

重要布局事实：
- `p7cb` / `p8cb` / `p9cb` 是在 **lf4** 里创建的（路径 `$lf4.p7cb`），只通过 `-labelwidget` 嵌入对应 labelframe 的边框，**从不 pack/grid 自身**。
- `p9` 内 pack 顺序 = ① 音名行 `tl`（fill x）② 颜色行 `tgtf0color`（anchor nw）③ 文字标签 `al` 与按钮 `ab`（side left，同一行）。所以 `Go` 按钮在颜色行下方，紧贴标签右侧。
- 三个音名行（tl1/tl2/tl）由 `packToneList` 生成，6 个子控件顺序固定为：标签、音名菜单、八度菜单、播放键、频率标签、"Hz" 标签。
- 八度菜单项由 `for {set i $sv(sinScaleMin)} {$i <= $sv(sinScaleMax)} {incr i}` 生成（`:4930-4933`），默认 2..5。

#### `.settings.r.f` — 底部按钮行（`source_proc-setParam.tcl:7656-7703`）

```
.settings.r.f                              frame   pack -anchor e -side bottom -padx 2 -pady 2   [7656]
├─ .settings.r.f.exit                      button  pack -side right   text=t(.confm.c)="Cancel"（中文：取消）   [7657,7703]
├─ .settings.r.f.app                       button  pack -side right   text=t(.confm.apply)="Apply"（中文：应用）   [7666,7703]
└─ .settings.r.f.ok                        button  pack -side right   text=t(.confm.ok)="OK"（中文：确定）  -width 6（字符）   [7686,7703]
```

**屏幕上的左右顺序**：三者都 `-side right` 且按 `exit → app → ok` 依次 pack，pack 的 side=right 语义是“先 pack 的在最右”，因此从左到右为 **OK、Apply、Cancel**（`source_proc-setParam.tcl:7703`）。这是 Tk pack 语义推导，属可验证事实，但本窗口无截图，建议实测确认（见“备注”）。
- 按钮行不 `-fill x`，宽度=三个按钮之和；整行贴右（`-anchor e`）并固定在右列底部（`-side bottom`）。
- 只有 OK 指定了 `-width 6`，Cancel/Apply 为自然宽度。

### 固定几何量清单（源码可确定的“像素/字符”）

| 项目 | 值 | 依据 |
|---|---|---|
| 列外边距 | `padx 2` / `pady 2`（左右两列各一份；按钮行也是 2/2） | `:7440`、`:7567`、`:7656` |
| 4 个外框 labelframe 内边距 | `padx 5` / `pady 5`，边框 relief groove | `:7444-7445`、`:7475-7476`、`:7538-7539`、`:7571-7572` |
| 3 个内嵌 labelframe（p7/p8/p9） | `padx 5` / `pady 5`，relief **ridge** | `:7601-7602`、`:7611-7612`、`:7618-7619` |
| labelframe 边框宽度（bd） | 未指定 → Tk 默认 2px（Tk 库行为） | 源码未写 |
| 行内控件间距 | **0px**（所有行内 `pack -side left` 均无 padx） | `:7461`、`:7471`、`:7483`、`:4904`、`:4915`、`:4941` 等 |
| 行间垂直间距 | **0px**（行 frame 均无 pady） | `:7454`、`:7464`、`:7480`、`:7486` … |
| 标签列宽 | 35 字符（lf1 两行）／20 字符（其余）／10 字符（音名行） | `:7455`、`:7465`、`:7481` 等、`:4925` |
| 色块标签宽 | 7 字符 | `:4884`；经 setColor 的所有色块 |
| 频率数字标签宽 | 3 字符（anchor e） | `:4938` |
| 输入框宽 | 6 字符（全部 entry，含 power/f0） | `:7456`、`:7466`、`:7488`、`:4903`、`:4914` |
| OK 按钮宽 | 6 字符 | `:7686` |
| 刻度条（scale） | 未指定 `-length`/`-width`/`-sliderlength` → Tk 默认 `-length 100`（像素）、`-width 15`、`-sliderlength 30`（Tk 库行为） | 源码未写 |
| 窗口尺寸 | 未指定，由请求尺寸自动决定（固定不可缩放） | `:7431` |

> **像素级复刻的硬边界**：本窗口任何控件的“像素宽/高”都没有在源码里固定，全部由字体度量推导（Tk 默认字体、字符宽度按字符平均值）。源码能确定的是上表的 padding、字符宽度、pack 顺序与 side/anchor/fill/expand。逐像素等比复刻必须以旧版实机截图/实测为准；本次提供的 `docs/reference-old-ui/` 两张截图（`main-window.png`、`param-table.png`）**都是主窗口，未包含本对话框**，无法用于本窗口的像素校准。

### 焦点/遍历顺序（Tk 默认，未在源码中指定）

Tk 默认 Tab 顺序 = 控件创建顺序，且只有接受焦点的类会进入遍历：entry / button / checkbutton / menubutton(optionMenu) / scale。据此本窗口顺序为：
lf1 色块按钮 → waveScale entry → sampleRate entry → 频谱 3 个 entry+2 个 scale（亮度/对比度）→ fft 长度菜单 → 窗宽 entry+scale → 预加重 entry → 窗类型菜单 → power 色块按钮 → 3 个 power entry → power 窗类型菜单 → F0 色块按钮 → 算法菜单 → 4 个 F0 entry → 单位菜单 → 固定范围 checkbutton → tl1 菜单/菜单/播放 → tl2 菜单/菜单/播放 → 网格 checkbutton → 网格颜色按钮 → 目标音 checkbutton → tl 菜单/菜单/播放 → 目标音颜色按钮 → Go → Cancel → Apply → OK。
（`-takefocus` 未指定；标签不参与遍历。此为 Tk 默认行为，标为未指定项。）

---

## 默认值与数据

### 变量 → 控件 → 默认值 → 范围/单位 → 验证

初始值来自 `source_globalVar.tcl`（本窗口打开时若已存在 `setParam-init.tcl` 则可能被该文件覆盖，覆盖逻辑不在本 proc 内）。

| # | 控件 | 变量 | 默认值 | 单位 / 范围 | 验证规则（源码原文） | 依据 |
|---|---|---|---|---|---|---|
| 1 | `.lf1.f4w.wavColor` | `v(wavColor)` | `black` | Tk 颜色名 | 无 | `source_globalVar.tcl:56` |
| 2 | `.lf1.fs.e` | `v(waveScale)` | `32768` | 纵轴幅值；0=自动缩放；**整数 0..32768**（含端点） | `-validate key`；`if {![isDouble %P] || ![string is integer %P]} {return 0}`；`if {%P < 0 || %P > 32768} {return 0}`；`return 1`（`:7456-7460`） | `source_globalVar.tcl:48` |
| 3 | `.lf1.f20.e` | `v(sampleRate)` | `44100` | Hz；**整数 ≥0**（无上限） | `-validate key`；`![isDouble %P] || ![string is integer %P]` → 0；`%P < 0` → 0（`:7466-7470`） | `source_globalVar.tcl:180` |
| 4 | `.lf2.f45.cm` | `v(cmap)` | `grey` | 枚举 `grey` / `color1` / `color2`；是 `sv(...)` 调色板数组的键（见下） | 无 | `source_globalVar.tcl:81`、`:215-222` |
| 5 | `.lf2.f20.e` + `.s` | `v(topfr)` | `8000` | Hz；entry 任意 double；scale `0 .. v(sampleRate)/2`（默认 22050） | entry：`-validate all`，`-vcmd {isDouble %P}`（`:7488`） | `source_globalVar.tcl:80` |
| 6 | `.lf2.f30.e` + `.s` | `v(brightness)` | `0` | scale `-100..100`，`-res 0.1` | entry：`-validate all`，`isDouble %P`（`:7496`） | `source_globalVar.tcl:83` |
| 7 | `.lf2.f31.e` + `.s` | `v(contrast)` | `0` | scale `-100..100`，`-res 0.1` | entry：`-validate all`，`isDouble %P`（`:7504`） | `source_globalVar.tcl:82` |
| 8 | `.lf2.f32.om` | `v(fftlen)` | `512` | 枚举 `8 16 32 64 128 256 512 1024 2048 4096`（源码注释要求必须是 2 的幂） | 无 | `source_globalVar.tcl:84`、`:7509` |
| 9 | `.lf2.f33.e` + `.s` | `v(winlen)` | `128` | entry 任意 double；scale `8..4096`，res 默认 1 | entry：`-validate all`，`isDouble %P`（`:7518`） | `source_globalVar.tcl:85` |
| 10 | `.lf2.f34.e` | `v(preemph)` | `0.97` | 预加重系数，无范围限制 | `-validate all`，`isDouble %P`（`:7526`） | `source_globalVar.tcl:87` |
| 11 | `.lf2.f35.mwn` | `v(window)` | `Hamming` | 枚举 `Hamming Hanning Bartlett Blackman Rectangle` | 无 | `source_globalVar.tcl:86` |
| 12 | `.lf3.f4p.powcolor` | `v(powcolor)` | `blue` | Tk 颜色名 | 无 | `source_globalVar.tcl:100` |
| 13 | `.lf3.ffl.efl` | `power(frameLength)` | `0.02` | 秒；无范围限制 | `-validate key`，`{isDouble %P}`（`:4903`） | `source_globalVar.tcl:93` |
| 14 | `.lf3.fem.efl` | `power(preemphasis)` | `0.97` | 无范围限制 | 同上 | `source_globalVar.tcl:95` |
| 15 | `.lf3.fwl.efl` | `power(windowLength)` | `0.01` | 秒；无范围限制 | 同上 | `source_globalVar.tcl:96` |
| 16 | `.lf3.fwn.mwn` | `power(window)` | `Hanning` | 枚举同上 | 无 | `source_globalVar.tcl:94` |
| 17 | `.lf4.f4f.f0color` | `v(f0color)` | `blue` | Tk 颜色名 | 无 | `source_globalVar.tcl:158` |
| 18 | `.lf4.p1.mt` | `f0(method)` | `ESPS` | 枚举 `ESPS AMDF` | 无 | `source_globalVar.tcl:143` |
| 19 | `.lf4.p2.efl` | `f0(frameLength)` | `0.01` | 秒；无范围限制 | `-validate key`，`{isDouble %P}`（`:4914`） | `source_globalVar.tcl:144` |
| 20 | `.lf4.p3.efl` | `f0(windowLength)` | `0.01` | 秒；无范围限制 | 同上 | `source_globalVar.tcl:145` |
| 21 | `.lf4.p4.efl` | `f0(max)` | `800` | Hz；无范围限制 | 同上 | `source_globalVar.tcl:146` |
| 22 | `.lf4.p5.efl` | `f0(min)` | `60` | Hz；无范围限制 | 同上 | `source_globalVar.tcl:147` |
| 23 | `.lf4.p6.mt` | `f0(unit)` | `semitone` | 枚举 `Hz` / `semitone` | 无 | `source_globalVar.tcl:161` |
| 24 | `.lf4.p7cb` | `f0(fixShowRange)` | `1` | 0/1（onvalue 1 / offvalue 0） | 无 | `source_globalVar.tcl:160` |
| 25 | `.lf4.p7.tl1.t` | `f0(showMaxTone)` | `B`（`[lindex $sv(toneList) end]`） | 枚举 `$sv(toneList)` | 无 | `source_globalVar.tcl:152`、`:122` |
| 26 | `.lf4.p7.tl1.o` | `f0(showMaxOctave)` | `5`（`$sv(sinScaleMax)`） | 枚举 2..5 | 无 | `source_globalVar.tcl:153`、`:124` |
| 27 | `.lf4.p7.tl2.t` | `f0(showMinTone)` | `C`（`[lindex $sv(toneList) 0]`） | 枚举 `$sv(toneList)` | 无 | `source_globalVar.tcl:150` |
| 28 | `.lf4.p7.tl2.o` | `f0(showMinOctave)` | `2`（`$sv(sinScaleMin)`） | 枚举 2..5 | 无 | `source_globalVar.tcl:151` |
| 29 | `.lf4.p7.tl1.showMaxTmp` | `f0(showMaxTmp)` | **打开窗口时计算** = `tone2freq("$f0(showMaxTone)$f0(showMaxOctave)")` | Hz 整数 | 只读标签（无输入） | `:7631` |
| 30 | `.lf4.p7.tl2.showMinTmp` | `f0(showMinTmp)` | **打开窗口时计算** = `tone2freq("$f0(showMinTone)$f0(showMinOctave)")` | Hz 整数 | 只读标签 | `:7632` |
| 31 | `.lf4.p8cb` | `f0(showToneLine)` | `0` | 0/1 | 无 | `source_globalVar.tcl:132` |
| 32 | `.lf4.p8.toneLineColor` | `v(toneLineColor)` | `#fffff0`（注意源码里是 `set  v(toneLineColor) #fffff0`，中间两个空格，值不变） | Tk 颜色 | 无 | `source_globalVar.tcl:133` |
| 33 | `.lf4.p9cb` | `f0(showTgtLine)` | `0` | 0/1 | 无 | `source_globalVar.tcl:134` |
| 34 | `.lf4.p9.tl.t` | `f0(tgtTone)` | `C` | 枚举 `$sv(toneList)` | 无 | `source_globalVar.tcl:129` |
| 35 | `.lf4.p9.tl.o` | `f0(tgtOctave)` | `2`（`$sv(sinScaleMin)`） | 枚举 2..5 | 无 | `source_globalVar.tcl:130` |
| 36 | `.lf4.p9.tl.tgtFreqTmp` | `f0(tgtFreqTmp)` | **打开窗口时计算** = `tone2freq("$f0(tgtTone)$f0(tgtOctave)")` | Hz 整数 | 只读标签 | `:7633` |
| 37 | `.lf4.p9.tgtf0color` | `v(tgtf0color)` | `red` | Tk 颜色名 | 无 | `source_globalVar.tcl:159` |
| 38 | （Play 按钮音量） | `f0(checkVol)` | `4000` | 振幅；**无对应控件**，仅被 3 个播放按钮读取 | 无 | `source_globalVar.tcl:127`；`:4936` |
| 39 | — | `f0(showMin)` | `60` | Hz（Apply/OK/Go 时可能被重算） | — | `source_globalVar.tcl:149` |
| 40 | — | `f0(showMax)` | `400` | Hz（同上） | — | `source_globalVar.tcl:148` |
| 41 | — | `f0(tgtFreq)` | `0` | Hz；打开窗口时不计算，Apply/OK 时才写 | — | `source_globalVar.tcl:131` |

辅助数据（不在本窗口创建，但本窗口的菜单/频率标签直接依赖）：

| 变量 | 值 | 依据 |
|---|---|---|
| `sv(toneList)` | `C C# D D# E F F# G G# A A# B` | `source_globalVar.tcl:122` |
| `sv(sinScaleMin)` | `2` | `source_globalVar.tcl:123` |
| `sv(sinScaleMax)` | `5` | `source_globalVar.tcl:124` |
| `sv(sinScale)` / `sv(sinNote)` | 由 `setSinScale` 生成：`int(27.5 * 2^(oct + (i-9)/12) + 0.5)`，音名 = `"<tone><oct>"`，oct=2..5、i=0..11 | `source_proc-setParam.tcl:978-988` |
| `sv(grey)` | `" "`（单个空格） | `source_globalVar.tcl:215` |
| `sv(color1)` | 35 级灰→彩色调色板 `#000 #004 #006 … #F00` | `source_globalVar.tcl:216-220` |
| `sv(color2)` | 19 级 `#FFF #BBF #77F … #F00` | `source_globalVar.tcl:221-222` |

由 `tone2freq`（`source_proc-setParam.tcl:4867-4873`）可推导的默认频率标签（源码公式直接代入，非猜测）：
- `f0(showMinTmp)`：C2 → `int(27.5*2^(2+(0-9)/12)+0.5)` = **65**
- `f0(showMaxTmp)`：B5 → `int(27.5*2^(5+(11-9)/12)+0.5)` = **988**
- `f0(tgtFreqTmp)`：C2 → **65**

> `tone2freq` 的实现是“在 `sv(sinNote)` 里线性查 `"音名+八度"` 字符串，找不到时 `i` 会等于列表长度，`lindex` 返回空串”。因此若初始文件把 `f0(tgtTone)` 等设成非法音名，频率标签会是空串且不报错（源码没做校验）。

### 验证规则细节（易踩坑）

1. `isDouble`（`:5701-5707`）：
   ```
   if {[string is double $str] && [regexp { } $str] == 0} {return 1} else {return 0}
   ```
   即“Tcl 的 double 且不含空格”。
2. `-validate key` 只在键入/删除时触发，**程序写入变量（如 Go 按钮写 `f0(max)`）不触发**；`-validate all` 还会在 focusout/变量变化时触发。
3. `entry` 全为空串时（`%P` == ""）：`isDouble %P` 变成无参调用 → 脚本报错。Tk 对验证脚本返回错误的处理属于 Tk 内部行为，源码未指定，**需实测**（重写时不要照抄“清空即报错”，应先确认旧版实际表现）；标为 **未指定/Tk 行为**。
4. `waveScale` 要求“整数”，所以 `0.5`、`1e3`（`string is integer` 不接受指数写法）都会被拒；`+5`、`007` 被接受。
5. `sampleRate` 接受 `0`，无上限。
6. 其余 entry（topfr/brightness/contrast/winlen/preemph、power 三项、f0 四项）在 entry 层只保证“是数字”，**取值范围完全不做校验**（范围只由 scale 的可拖范围体现，键入可越界）。例如 `winlen` 可以键入 `99999`，即使 scale 只到 4096。
7. 3 个 optionMenu 与 3 个 checkbutton 都没有 `-command`，只通过变量生效；checkbutton 的值域严格为 1/0。

---

## 按钮/回调

> 所有按钮的 `-command` 均为源码原文。`$swindow` = `.settings`。

### 1) `.settings.r.f.exit` — "Cancel"（取消）
文案：`t(.confm.c)` = **"Cancel"**（`proc-text.tcl:21`；`source_proc-setParam.tcl:7657`）

```tcl
array set v     [array get v_bk]
array set power [array get power_bk]
array set f0    [array get f0_bk]
set power(fid) ""
set f0(fid)    ""
Redraw all
destroy $swindow
```
（`:7657-7665`）

- 写回：整份 `v` / `power` / `f0` 用打开窗口时的备份覆盖（不只是本窗口涉及的那些键）。
- 强制重绘：把 `power(fid)`、`f0(fid)` 置空（注释：パワー/F0 を強制的に再描画させる）。
- 调用 `Redraw all`，然后 `destroy $swindow`。
- **不**调用 `snd configure -rate`；**不**重算 `f0(showMin/showMax/tgtFreq)`（因为数组已被恢复）。
- 颜色选择的结果也一并被回滚（`v(wavColor)` 等回到备份值），但色块 label 的 `-bg` 不会重新设置——窗口马上销毁，所以无可见影响。

### 2) `.settings.r.f.app` — "Apply"（应用）
文案：`t(.confm.apply)` = **"Apply"**（`proc-text.tcl:19`；`source_proc-setParam.tcl:7666`）

```tcl
if {$v(sampleRate) != $v_bk(sampleRate)} {
  snd configure -rate $v(sampleRate)
}
set f0(tgtFreq) [tone2freq "$f0(tgtTone)$f0(tgtOctave)"]
if $f0(fixShowRange) {
  set f0(showMin) [tone2freq "$f0(showMinTone)$f0(showMinOctave)"]
  set f0(showMax) [tone2freq "$f0(showMaxTone)$f0(showMaxOctave)"]
}
set power(fid) ""
set f0(fid)    ""
Redraw all
array set v_bk     [array get v]
array set power_bk [array get power]
array set f0_bk    [array get f0]
```
（`:7666-7685`）

- 采样率变了才调用 Snack：`snd configure -rate $v(sampleRate)`（传入的是变量原文，可能是 "44100" 也可能是别的写法）。
- 写 `f0(tgtFreq)`；若 `f0(fixShowRange)` 为真（默认 1）则写 `f0(showMin)` / `f0(showMax)`。
- 清 `power(fid)` / `f0(fid)` 强制重绘；`Redraw all`。
- 刷新三份备份（所以之后按 Cancel 只会回到最近一次 Apply 的状态）。
- **不销毁窗口**；**不**写 `*Tmp` 变量；**不**调用 `pushUndo`、**不**保存初始文件。

### 3) `.settings.r.f.ok` — "OK"（确定）
文案：`t(.confm.ok)` = **"OK"**（`proc-text.tcl:18`；`source_proc-setParam.tcl:7686`），`-width 6`

指令与 Apply 完全一致，末尾多一句 `destroy $swindow`（`:7686-7702`，对比 `:7666-7685`）。区别仅：OK 不刷新备份（因为窗口已销毁），并且会关窗。

### 4) `.settings.r.lf4.p9.ab` — "Go"（执行自动设置）
文案：`t(.confm.run)` = **"Go"**（`source_proc-setParam.tcl:7624`；`proc-text.tcl:20`），`-command autoF0Settings`

`autoF0Settings`（`:7709-7738`）精确行为：

```tcl
set tgtFreq [tone2freq "$f0(tgtTone)$f0(tgtOctave)"]
set f0(max) [expr int($tgtFreq * 2.1)]
if {$tgtFreq >= 260} { set f0(min) [expr int($tgtFreq / 2.2)] } else { set f0(min) 60 }
set f0(fixShowRange) 1
set ret [calcTone $f0(tgtTone) $f0(tgtOctave) 2]
set f0(showMaxTone)   [lindex $ret 0]
set f0(showMaxOctave) [lindex $ret 1]
if {$f0(showMaxOctave) > $sv(sinScaleMax)} {
  set f0(showMaxOctave) $sv(sinScaleMax)
  set f0(showMaxTone)   [lindex $sv(toneList) [expr [llength $sv(toneList)] -1]]
}
set ret [calcTone $f0(tgtTone) $f0(tgtOctave) -2]
set f0(showMinTone)   [lindex $ret 0]
set f0(showMinOctave) [lindex $ret 1]
if {$f0(showMinOctave) < $sv(sinScaleMin)} {
  set f0(showMinOctave) $sv(sinScaleMin)
  set f0(showMinTone)   [lindex $sv(toneList) 0]
}
set f0(showMin) [tone2freq "$f0(showMinTone)$f0(showMinOctave)"]
set f0(showMax) [tone2freq "$f0(showMaxTone)$f0(showMaxOctave)"]
```

- 写回：`f0(max)`、`f0(min)`、`f0(fixShowRange)`（强制 1）、`f0(showMaxTone/Octave)`、`f0(showMinTone/Octave)`、`f0(showMin)`、`f0(showMax)`。
- 越界钳制：最高音超过 `sv(sinScaleMax)` → 八度设为 `sinScaleMax`、音名设为 `toneList` 末项；最低音低于 `sinScaleMin` → 八度设为 `sinScaleMin`、音名设为 `toneList` 首项。
- 副作用：因为 `f0` 上有 `w` trace（`:7634`），写 `showMaxTone/Octave`、`showMinTone/Octave` 会触发 `calcFreq` 重算并刷新标签 `f0(showMaxTmp)` / `f0(showMinTmp)`；写 `fixShowRange` 会让「Fix Display Area」checkbutton 变成勾选态。
- **不**做：不 `Redraw`、不刷新 `v_bk/power_bk/f0_bk`、不更新 `f0(tgtFreqTmp)`、不写 `f0(showMaxTmp)/showMinTmp`（由 trace 间接写）。
- `calcTone`（`:7743-7761`）：在 `sv(toneList)` 中找音名下标，`seq = i + add`；`seq >= 12` 就 `octave+1, seq-12`；`seq < 0` 就 `octave-1, seq+12`（每次 ±12）；返回 `{tone octave}`。`add` 在 Go 里是 `+2` / `-2`。

按源码公式可验证的例子（非猜测）：目标 `C2`（65Hz）时 `f0(max)=int(65*2.1)=136`、`f0(min)=60`（因 65<260）、最大音 `E2`、最小音 `A#1` 因 1<2 被钳制为 `C2`。

### 5) 三个 `.play` 按钮（每个音名行各一个）
文案：`-text $t(packToneList,play)` = **"Play"**（`proc-text.tcl:210`；`source_proc-setParam.tcl:4935`），**同时**指定 `-bitmap snackPlay`。
Tk 语义：同时给 `-bitmap` 与 `-text` 时按位图显示，`text` 不可见（Tk 库行为）。

```tcl
playSin [tone2freq $f0(<toneKey>)$f0(<octaveKey>)] $f0(checkVol) $v(sampleRate)
```
（`:4935-4936`）

- `<toneKey>/<octaveKey>` 依次为 `showMaxTone/showMaxOctave`、`showMinTone/showMinOctave`、`tgtTone/tgtOctave`。
- 第三个实参传给 `playSin` 的形参 `length`（`proc playSin {freq vol length}`，`:3011`），但传进去的是**采样率** `$v(sampleRate)`——源码把 sampleRate 当 length 用（疑似 bug，复刻时需保留行为或与产品确认；不要“优化”）。
- `playSin`（`:3011-3025`）实际行为：若 `[snack::audio active]` 则直接 return；仅当 `freq > 10 && vol > 0` 时，用 `snack::filter generator $freq $vol 0.01 triangle $length` 生成**三角波**（注释里写的是 sine），再叠加 4 个 formant 滤波器（500/50、1500/75、2500/100、3500/150），用 `onsa play -filter $f -command "$f destroy"` 播放。即不是纯正弦，也不是独立音源。
- 音量固定取 `f0(checkVol)=4000`，界面上**没有**调节音量的控件。

### 6) 5 个 "Colour Setting" 按钮（波形/功率/F0/网格/目标音）
文案：`t(setColor,selColor)` = **"Colour Setting"**（`proc-text.tcl:207`；`source_proc-setParam.tcl:4885`）

```tcl
button $w.$key.b -text $t(setColor,selColor) -command "chooseColor $w.$key.l2 $key $ic"
```
其中 `$ic` 是 **创建窗口时** 的 `$v($key)` 快照（`:4881`、`:4885`），不是点击时的当前值。

`chooseColor`（`:4855-4862`）：
```tcl
set ctmp [tk_chooseColor -initialcolor $initcolor -title $t(chooseColor,title)]
if {$ctmp != ""} { set v($key) $ctmp; $w configure -bg $v($key) }
```
- 弹窗标题 `t(chooseColor,title)` = **"Colour Setting"**（`proc-text.tcl:204`）。
- 选色确认 → 写 `v($key)`，并把色块 label 的 `-bg` 改成新颜色；色块上的文字（`-textvar v($key)`）也自动变。
- 取消（返回空串）→ 不改任何值。
- `tk_chooseColor` 未指定 `-parent` → 默认父窗口为 `.`（Tk 库行为），因此选色框可能出现在主窗口而非本设置窗之上；这是源码未指定项。

### 7) 三个 checkbutton
无 `-command`，只写变量：
- `.lf4.p7cb` → `f0(fixShowRange)`：1/0
- `.lf4.p8cb` → `f0(showToneLine)`：1/0
- `.lf4.p9cb` → `f0(showTgtLine)`：1/0
勾选/取消本身**不**触发重绘、不启用/禁用其 labelframe 内的任何控件（本窗口没有任何 `-state disabled` 逻辑）。

### 8) Escape / 标题栏关闭
- `<Escape>` → `destroy $swindow`（`:7432`）：**不还原**任何备份、**不** Redraw。等同“放弃修改的回滚点已丢失”。
- 标题栏 X：未设 `WM_DELETE_WINDOW` → Tk 默认 `destroy`（Tk 库行为），同上。
- 两者都会触发 `<Destroy>` → `trace vdelete f0 w calcFreq`（`:7652`）。

### 9) 变量跟踪（不是按钮，但影响 UI 联动）
`:7634` `trace variable f0 w calcFreq`；`calcFreq` 在 `settings` 内部用 `proc` 定义（`:7635-7651`），因此首次调用后成为全局 proc，再次开窗会重定义：
- 写 `f0(showMaxTone)` 或 `f0(showMaxOctave)` → 重算 `f0(showMaxTmp)`
- 写 `f0(showMinTone)` 或 `f0(showMinOctave)` → 重算 `f0(showMinTmp)`
- 写 `f0(tgtTone)` 或 `f0(tgtOctave)` → 重算 `f0(tgtFreqTmp)`
- 其它键不处理（包括 `f0(max)`、`f0(min)`、`f0(fixShowRange)`）。
- trace 是 `w`（write），所以在 optionMenu 选音名/八度会立刻更新旁边的 Hz 数字标签；用 Go 也会（间接）。
- 销毁时 `trace vdelete f0 w calcFreq` 按“变量名+操作+命令前缀”删除，与添加时一致。

---

## 备注

### 文案 key 覆盖情况
本窗口用到的全部 key 在英文表里**都存在**，无缺失：

- `t(settings,title|wave|waveColor|waveScale|sampleRate|spec|specColor|maxFreq|brightness|contrast|fftLength|fftWinLength|fftPreemph|fftWinKind|pow|powColor|powLength|powPreemph|winLength|powWinKind|f0|f0Color|f0Argo|f0Length|f0WinLength|f0Max|f0Min|f0Unit|f0FixRange|f0FixRange,h|f0FixRange,l|grid|gridColor|target|targetTone|targetColor|autoSetting)` — `proc-text.tcl:317-353`（一处连续块）
- `t(.confm.ok|apply|run|c)` — `proc-text.tcl:18-21`
- `t(setColor,selColor)` — `proc-text.tcl:207`；`t(packToneList,play)` — `:210`；`t(chooseColor,title)` — `:204`
- 入口文案：`t(PopUpMenu,settings)` `proc-text.tcl:376`；`t(option,settings)` `setParam-text.tcl:70`
- 本窗口**没有**发现“表里缺 key”的情况。

### 文案表里存在但本窗口不用 / 源码里的死代码
- `t(packToneList,repeat)` = "Repeat"（`proc-text.tcl:211`）在本窗口**未被使用**。
- `packToneList` 里有一行被注释掉的 pack：`#pack $w.l $w.t $w.o $w.play $w.togglePlay ...`（`:4940`），其中 `$w.togglePlay` **从未被创建**——这是历史残留，不要实现。
- `f0(guideVol)`、`f0(guideTone)`、`f0(guideOctave)`、`f0(guideFreqTmp)`（`source_globalVar.tcl:154-156`）与本窗口无关（属音叉功能）。

### 英文文案里的排版隐患（1:1 复刻必须先定调）
以下标签的 `-width` 小于英文字符数，按 Tk label 语义会被裁剪（固定宽度、文本截断）。日文原版字符串更短所以原设计没问题，英文版很可能就是被截断显示——重写时请**按旧版实测结果**决定是保留裁剪还是放宽宽度：

| 控件 | `-width` | 英文串长度 | 文案 |
|---|---|---|---|
| `.lf1.fs.l` | 35 | 48 | "Max Value of Vertical Axis(0-32768, 0=autoscale)" |
| `.lf2.f20.l` | 20 | 24 | "Maximum Frequency [Hz]: " |
| `.lf2.f32.l` | 20 | 21 | "FFT Length [sample]: " |
| `.lf2.f33.l` | 20 | 23 | "Window Width [sample]: " |
| `.lf3.ffl.lfl` | 20 | 27 | "Power Sampling Unit [sec]: " |
| `.lf4.p2.lfl` | 20 | 29 | "F0 Sampling Frequency [sec]: " |
| `.lf4.p9.tl.l` / `.p7.tl*.l` | 10 | 13（"Target Tone: " / "Maximum: " 分别 13 / 9） | 其中 "Target Tone: " 会被裁 |
| 色块 `.l` | 20 | "Power Curve Colour: " / "Target Tone Colour: " 恰 20，"Waveform Colour: " 17 | 无裁剪 |

（"F0 Sampling Frequency [sec]: " 与 "Power Sampling Unit [sec]: " 明显超出 20 字符，是最可能被截断的两处。）

### 平台差异 / Tk 默认行为
- 经典 Tk 控件（非 ttk），版本 Tk 8.6.4（见 `docs/reference-utf8/Licenses_LICENSE-tk8.6.4.txt`）。按钮/输入框/滚动条等由 Tk 的 3D 边框绘制，标题栏由 Windows 绘制（参考 `docs/reference-old-ui/main-window.png` 的 Win10 风格标题栏）。
- 控件字体全部未指定 → `TkDefaultFont`（Windows 下 Tk 8.6 为 Segoe UI 9）。这会直接决定“字符宽度→像素”的换算，也是唯一能让本窗口像素尺寸变化的因素。
- `tk_optionMenu` 是 Tk 库过程：生成一个 `menubutton`（显示变量的当前值）+ 下拉 `menu`（每项 radiobutton）。Tk 8.6 实现里 menubutton 带 `-relief raised -bd 2 -highlightthickness 2 -anchor c`；若变量当前值不在给定列表里，Tk 会把它追加进菜单（因此初始文件里的非枚举值仍能显示）。这些都不是本程序源码指定。
- `-to [expr $v(sampleRate)/2]` 在窗口**创建时**求值一次：窗口开着时改「Sampling Frequency」，最高频率 scale 的上限不会跟着变（`:7490`）。
- 「Display Unit」切到 `semitone` 时，右侧单位标签仍写死 "Hz"（`:4939` 硬编码），频率数字也仍是 Hz 值——这是源码行为，不要“修正”。
- `-validate key` 的 entry 不会被程序性变量写入触发；Go 写 `f0(max)/f0(min)` 时不会走验证。
- 窗口固定尺寸 + 无滚动条：屏幕 DPI 放大或字体变大时内容会被裁掉（无 `wm minsize`、无 scrollbar）。
- 标签/条目/按钮颜色只指定了色块的 `-bg`；其余背景、前景全部走 Tk 默认（源码未设置 `v(bg)`/`v(fg)`）。
- `Redraw all` 的 `all` 参数含义见 `Redraw` 实现（`:7775` 起），本窗口只负责触发。

### 数组/备份的行为细节
- `v_bk`/`power_bk`/`f0_bk` 是**整份数组**快照，Cancel 会连 `f0(fid)`、`f0(f0)`（抽出的 F0 序列）等一起回滚，然后用空串覆盖 `power(fid)`/`f0(fid)` 触发重绘。
- 因为输入是“打字即写全局数组”，如果用户在窗口里改了一半就点标题栏 X，改动会保留在主界面的数组里但**没有 Redraw、没有重算 showMin/showMax**，属于旧版的已知不一致行为；Escape 同样。
- 多次打开：每次都会重新 `array set *_bk`（以当前值为新基准）、重新 `trace variable f0 w calcFreq`（若上次 destroy 正常则 trace 已被 vdelete）。
- `settings()` 不保存初始文件、不写 undo 栈、不更新 `v(paramChanged)`（本 proc 内完全没有这些调用）。
