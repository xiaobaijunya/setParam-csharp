# setParam C# 版：逐 proc 对齐审计与修复 交接

> 给**新窗口/新会话**的任务说明。目标：把"看起来照搬了、实际行为不对"的地方**系统性地**找出来修掉，
> 而不是逐个等用户报 bug。

---

## 0. 一句话任务

对 `G:\Coding\newsetparam`（setParam C# / Avalonia 版，当前 **v1.1.8**）做一次**旧版 Tcl → 新 C# 的逐项行为对齐审计**：
按 proc、按 Tk 控件、按全局设置量、按快捷键逐条核对，产出偏差清单并修复，回归后打 tag 发 Release。

---

## 1. 为什么需要这次审计（问题的本质）

C# 版**不是 Tcl 的逐行翻译**：UI 从 Tk 换成了 Avalonia 自绘控件（`TkTable` / `ParamCanvas` / `TkScrollBar`）。

后果：原版很多行为**不在 `proc` 里**，而是藏在

1. **Tk 控件的内置行为**：`tktable`（矩形多选、整行选择、Shift/Ctrl 扩展、列宽拖拽）、`tk_optionMenu`、`scale`、`tk_dialog`、`text` 等；
2. **全局数组/变量的联动**：`v(...)`、`f0(...)`、`sv(...)`、`power(...)`、`estimate(...)`、`uttTiming(...)` 等；
3. **`bind` 表**（180 条）里的组合键与鼠标语义；
4. **"某处读、另一处写"的隐式契约**（例如设置窗写 `f0(showMaxFreq)`，`Redraw` 才去读）。

C# 重写时必须把这些"隐式联动"重新显式实现。**漏一条就是一个 bug**，而且往往表现为"改了没反应 / 拖了不变"。

### 已经因为"推断语义"而出错的例子（务必引以为戒）

| # | 现象 | 原版真正的定义 | 错误原因 |
| --- | --- | --- | --- |
| 1 | 负记法右空白拖左线后变正数/乱跳 | `setParam` 里 E 是**绝对时间**，`sec2u/sec2u E` 只决定**写回时用正负号** | 把"记法"当成了约束语义，连改两次方向都反了 |
| 2 | 勾选"其他参数也一起移动"拖 P，右线不跟随 | `setParam` 的 `setP=0` 分支是**整块平移**（S+=diff，E-=diff） | 只平移了 S/O/P/C，漏了 E |
| 3 | 表格不能多选 | `tktable` 原生矩形 + `setCellSelection` | 实现了矩形选区，但 AutoFocus 每帧重置锚点，把选区打塌 |
| 4 | 详细设置改"音高显示范围"界面不变 | `f0(showMinFreq/showMaxFreq)` 是**独立于分析范围**的两个全局量 | 只持久化了 `f0(minHz/maxHz)`，显示范围既没字段也没消费者 |

**结论：审计时不要"根据命名猜语义"。** 每条都要落到"原版哪个 proc / 哪个全局量 / 哪行代码"，再决定 C# 怎么写。

---

## 2. 工作目录与事实来源

- **代码仓库**：`G:\Coding\newsetparam`（git，remote `git@github.com:xiaobaijunya/setParam-csharp.git`）
  - 分支 `master`，当前 `HEAD = 165d24d`，tag 到 `v1.1.8`
  - 结构：`src\SetParam.App`（UI）、`src\SetParam.Core`（算法/模型）、`src\SetParam.Core.Tests`、`setParam.slnx`
- **旧版源码（唯一事实来源，只读）**：
  `G:\Coding\newsetparam\ref-b170506\setParam-english-4.0-b170506\`
  - `source\proc-setParam.tcl`（341 KB，**203 个 proc**，主逻辑）
  - `source\setParam.tcl`（35 KB，**180 条 bind**、菜单、窗口构造）
  - `source\globalVar.tcl`（16 KB，所有默认值与全局量）
  - `message\proc-text.tcl`（25 KB，英文界面文案）
  - `tools\hpf-2500-31.txt` / `lpf-4000-31.txt`、`estimate-ovlPattern.txt`
  - **该目录已被 `.git/info/exclude` 忽略**，只在本机；若丢失可从
    `G:\Coding\_backup\packages\setParam-english-4.0-b170506.zip` 重新解压
- **旧版发行包**（可运行对照）：同名 zip；`ref-b170506\...\setParam.exe`（Tcl 版，2017）
- **测试声库**：`G:\Coding\newsetparam\sandbox-run\`
  - `voicebank\`：1 行，正记法（`a,400,850,150,650,90`）
  - `neg\`：1 行，**负记法**（`a,400,850,-150,650,90`）
  - `multi\`：5 行（含 `a あ` / `i い`），同一 wav，用于多选/排序/AutoFocus
- **用户设置**：`%LOCALAPPDATA%\setParam\settings.json`（改设置前先备份）
  - 同目录还有：`syntest.json`（合成设置）、`autofocus.txt`、`estimateparam.json`、`genparam.json`、`utttiming.json`

### 构建 / 运行 / 测试

```powershell
cd G:\Coding\newsetparam
dotnet build setParam.slnx -c Release          # 必须 0 warning / 0 error
dotnet test src\SetParam.Core.Tests\SetParam.Core.Tests.csproj -c Release   # 当前 271 passed
.\run.cmd                                      # 一键启动刚编译的 Release
# 或指定声库：
.\src\SetParam.App\bin\Release\net10.0\setParam.exe --voicebank G:\Coding\newsetparam\sandbox-run\neg
```

> **运行前先确认版本**：`Help → Version` 显示 `C# / Avalonia build 1.1.x` + `built: 时间`。
> 曾经发生过"改了没生效"其实是跑了另一份旧 exe（现已删除，但请养成先看版本的习惯）。

---

## 3. 审计方法（照做，别跳）

### 3.1 三条主线，逐条建表

**A. proc → C# 映射表（203 条）**

```powershell
Select-String -Path "G:\Coding\newsetparam\ref-b170506\setParam-english-4.0-b170506\source\proc-setParam.tcl" -Pattern '^proc ' |
  ForEach-Object { $_.Line.Trim() }
```

对每个 proc 填写四列：`proc 名` / `职责一句话` / `C# 对应实现（文件:方法）` / `结论（一致 / 偏差 / 缺失）`。
只把"偏差/缺失"的写进最终清单，其余标 `ok` 即可（避免文档爆炸）。

**B. 全局量 → 消费者矩阵**

```powershell
Select-String -Path "...\source\globalVar.tcl" -Pattern '^\s*set (v|f0|sv|power|estimate|uttTiming|gen)\(([^)]+)\)' |
  ForEach-Object { $_.Matches[0].Groups[0].Value }
```

对每个全局量回答三个问题：
1. C# 里有没有对应字段（`SetParamSettings` / 某个 Window 的 public 属性 / MainWindow 的私有字段）？
2. 有没有**写**？有没有**读**？读取方是不是**真正使用**它的那个绘制/计算代码？
3. 有没有**持久化**？重启后还在不在？

> 历史 bug 3/4 都是在这一步暴露的：`f0(showMaxFreq)` 有写无读。

**C. bind 表 → 键鼠处理对照（180 条）**

```powershell
Select-String -Path "...\source\setParam.tcl" -Pattern 'bind ' | ForEach-Object { $_.Line.Trim() }
```

C# 侧集中在 `MainWindow.OnKeyDown` / `OnTunnelKeyDown`、`ParamCanvas.OnPointerPressed/Moved/Wheel`、`TkTable` 的指针处理。
逐条核对：`键/鼠标 + 修饰键 → 原版行为 → C# 行为`。特别注意：

- `F1..F5`（按鼠标位置设参数）、`Alt+F1/Alt+F3`（同 wav 多行联动）
- `Alt+F6/F7`、`Alt+↑/↓`、`Ctrl+F6/F7`（换 wav / 换行）
- `Ctrl+Alt+P`（播 S–E）、`c`（重读波形）、`Ctrl+Alt+@`（选区 MFCC）
- 滚轮五种语义（普通/Shift/Alt/Ctrl/Ctrl+Shift）
- 中键（播 S..该线）、右键（波形菜单）
- `Ctrl+F1..F5`（区间播放）

### 3.2 Tk 控件行为清单（自绘控件最易漏）

| Tk 控件 | 原版行为 | C# 对应 | 检查点 |
| --- | --- | --- | --- |
| `tktable` | 矩形拖选、Shift 扩展、**点行标题选整行**、双击编辑、列宽固定 133/94、行高 25 | `Ui\TkTable.cs` | 锚点是否被别的代码重置（历史 bug 3）、`GetSelectedCells` 范围、整行选择 |
| `canvas`（波形） | 参数线拖拽、点击区间播放、右键菜单、滚轮、播放标记 | `Ui\ParamCanvas.cs` | 拖拽记法/约束、缩放与面板同步、右键菜单项是否都接上 |
| `tk_optionMenu` | 下拉、默认值、非法值回退 | `Views\*` 的 ComboBox | 选中项是否回写、重启是否保留 |
| `scale`（滑块） | 与输入框双向同步 | `SettingsWindow` 的 Slider | 拖动滑块数字框是否跟着变，反之亦然 |
| `tk_dialog` | 模态、按钮返回 0/1/2 | `TkMessageBox` / `ChangeEDialog` | 返回值语义、Esc 是否等价取消 |
| `tk_getSaveFile` | 保存初始化文件时弹框 | `LoadInitialisationFile` | 目前直接写 settings.json，**未弹框**（已知偏差） |

### 3.3 每个可疑点都要给出"原版证据"

结论必须能落到 `文件:行` 或"全局量名 + 读写位置"，例如：

> `f0(showMaxFreq)` 定义于 `globalVar.tcl:152`，`settingsWindow` 写于 `proc-setParam.tcl:7675`，`Redraw` 读于 `proc-setParam.tcl:7xxx`；
> 新版应有"设置→持久化→画布读取"三处，缺一处即 bug。

---

## 4. 已知结论（**不要推翻**，除非找到原版反证）

这些语义已经被用户实测确认过，改动前必须先看 `TEST-REPORT.md` §7、§8、§10、§11、§12 的历史与理由：

1. **右空白记法**：`E` 在 wav 里永远是**绝对位置**；正/负只是写回 oto 时的表示；**拖 S / 拖 P 时右边界不动**（除非越界被推/挡）；写回符号取该条目当前值的符号。
2. **`setP=0`（其他参数也一起移动）**：**整块平移**，包含 E。
3. **`setS=1`（默认）**：其它参数在 wav 中的绝对位置不变，只有数值重算。
4. **`blankBroom`**：勾选=推挤，未勾=被挡；两种记法一致。
5. **AutoFocus**：换行/换 set 后选列并把该参数线滚到视口居中；**拖拽多选期间不得改列**。
6. **表格**：拖选=矩形；「音」标题列=整行；Shift 扩展。
7. **缩放**：频谱/能量/F0 都必须跟随 `_scrollSeconds` + pps；切换 wav 时"可见长度 ≥ 新 wav → 自适应整幅，否则保持缩放"；上限 48000px。
8. **F0 显示范围**：`ShowMinHz/ShowMaxHz` 独立于分析范围 `MinHz/MaxHz`；八度可选范围沿用旧版 `sv(sinScaleMin..sinScaleMax)=2..5`。
9. **F10 合成**：resampler 的 `WorkingDirectory` 必须是**声库目录**（否则 0xC0000005）；S/C/E 传**毫秒**。
10. **F8**：click 音优先用 `guideBGM/click.wav`，读不到才合成；最多 20 行。

---

## 5. 待重点排查的区域（按"最可能还有问题"排序）

### P0 交互与约束
- [ ] 参数线拖拽：S/O/P/C/E 在 9 种组合（setS × setP × blankBroom × minusO × 正负记法）下的行为，逐个与原版对照
- [ ] 拖动过程中撤销粒度（一次拖动 = 一个撤销步）、松手是否量化到整数毫秒
- [ ] 点击波形/中键/右键菜单的区间与播放入口
- [ ] F1–F5、Alt+F1/F3 的选区语义（多行、跨 wav）
- [ ] 表格：多选后所有"作用于选区"的命令（复制/粘贴/插入/删除/批量改值/推定为/裁切）用的是不是**完整矩形**

### P1 设置与持久化
- [ ] 逐字段核对 `settings.json` 与 `globalVar.tcl`：是否都有 UI、有写、有读、有持久化
- [ ] `SettingsWindow` 的每个控件 ↔ `SetParamSettings` 的每个属性（这是历史 bug 4 的温床）
- [ ] 各工具窗参数持久化：Estimate / GenParam / UttTiming / CutWav / BPM / ChangeCell / ChangeZoom / ChangeAlias / ZeroCross / ReadUst
- [ ] 面板显隐、列宽、窗口几何、缩放档位是否重启保留

### P1 绘制
- [ ] 频谱/能量/波形/F0 四种面板在：缩放、横向滚动、切换 wav、切换面板显隐、改设置后的重绘一致性
- [ ] 参数线/填充区的语义（S 左绿、E 右黄、C 蓝、O/P 线）与原版颜色/透明度对照
- [ ] 时间轴刻度（秒 / 小节）与 BPM 设置联动

### P2 文案与细节
- [ ] `message\proc-text.tcl` 逐条对照三语（未走 `T()` 的硬编码、日文/中文错译）
- [ ] 菜单项顺序、勾选状态、快捷键提示文本
- [ ] 各种"改了没反应"的设置项（采样率、主题、字体、音频 I/O 等）——要么真正生效，要么在 UI 上明确标注不可用

### 明确"不做"（写进报告即可，不要浪费时间）
- Tcl 插件宿主（`plugins/*.tcl`）、`lib-an` 集成
- 真实音频后端（`AudioPlayback` 仍是 winmm `PlaySound`，Audio I/O 不接线）
- 旧 `.tcl` 初始化文件导入、窗口几何持久化、播放游标

---

## 6. 修复工作流（子智能体分工 + 主智能体集成）

### 阶段 A：只读审计（1–2 个子智能体）
产出 `docs/ALIGN-AUDIT.md`：
- A 节：proc 映射表（只列偏差/缺失）
- B 节：全局量矩阵（有写无读 / 有读无写 / 未持久化）
- C 节：bind 对照（缺失/不同）
- D 节：可疑清单（P0/P1/P2），带 `文件:行` 与原版证据
- **不修改任何文件**

### 阶段 B：按文件所有权并行修复（2–4 个子智能体）
每个子智能体：**独立副本**（`robocopy` 到 `G:\Coding\fixworkN\x`）+ 只改自己范围内的文件 + 自己 build/test。

建议分工（互不重叠）：
- **Agent A**：`MainWindow.axaml.cs`（菜单/快捷键/命令/对话框接线/持久化）
- **Agent B**：`Ui\ParamCanvas.cs` + `Ui\TkTable.cs`（绘制、拖拽、选择、滚轮、右键）
- **Agent C**：`src\SetParam.Core\**` + `Core.Tests\**`（约束、算法、设置模型）
- **Agent D**：`Views\**` + `SettingsWindow.*` + `Localization\**`（对话框、文案）

给子智能体的硬要求：
- 每条修复必须能指出**原版 proc/全局量**，不允许"我觉得应该这样"
- 能单测的必须加测试；不能单测的写清**手工复现步骤**
- `dotnet build setParam.slnx -c Release` 0 warning / 0 error；`dotnet test` 全绿
- 不 commit / 不 push / 不改版本号
- 输出：根因、原版证据、改动（文件:方法）、测试/手工验证、未解决项

### 阶段 C：主智能体集成
1. 合并（按文件拷贝），**人工 review diff**（尤其拖拽约束、写 wav、外部进程）
2. `dotnet build` + `dotnet test`
3. **实机验证**（见 §7），每项截图存 `docs/screenshots/fix-*.png`
4. 更新 `TEST-REPORT.md`（新增一节，写清"原版语义 → 旧 bug → 修复 → 实测"）
5. 版本号 +1（`src\SetParam.App\SetParam.App.csproj` 的 `Version/AssemblyVersion/FileVersion/InformationalVersion`）
6. 提交（一个 bug 一个提交）→ push → 打 tag → 等 Actions → **下载 Release 资产核对**
7. 若资产下载失败（网络），至少要核对 API 里的资产大小 + 本地同参数 publish 的 `FileVersion`

---

## 7. 实机验证方法（截图 + 客观判据）

- 用 `Help → Version` 确认 `build` 是本次版本（这是最容易翻车的地方）
- 三份测试声库分别覆盖：正记法、负记法、多行
- 关键操作要有"**改前 / 改后**"两张截图，并且**表格数值**能作为客观证据（例如"右空白 -150 → -48，R 线不动"）
- 破坏性操作（F9 裁切、去 DC、重命名、写 wav）一律在**复制出来的临时声库**上做，先备份 `%LOCALAPPDATA%\setParam\settings.json`
- 需要听感的（F8/F10/区间播放）写明"未能自动验证"，不要写成"通过"

---

## 8. 交付物

1. `docs/ALIGN-AUDIT.md`：审计表（proc / 全局量 / bind）+ 偏差清单
2. 修复代码 + 单测（数量要涨）
3. `TEST-REPORT.md` 新增一节（原版语义 → 修复 → 实测证据）
4. `docs/screenshots/fix-*.png` 证据截图
5. 打 tag 的 Release（`v1.1.x`），资产已核对（`setParam.exe` + 5 个 tools，`FileVersion` 对得上）
6. 最终回复里列：**修了哪些 / 哪些是"原版如此"不改 / 哪些还没解决**

---

## 9. 验收标准

- [ ] 203 个 proc 全部有结论（ok / 偏差 / 缺失）
- [ ] `globalVar.tcl` 里每个 `v()/f0()/sv()/power()/estimate()/uttTiming()` 都能回答"UI 有没有、写没写、读没读、存没存"
- [ ] 180 条 bind 全部有对照结论
- [ ] 所有 P0/P1 偏差已修，并有单测或实机截图
- [ ] 构建 0 warning / 0 error；测试全绿（当前 271，只应增加）
- [ ] Release 资产核对通过（不是只看 Actions 绿灯）
- [ ] 报告里明确列出"仍未解决"的项与原因

---

## 10. 提醒（踩过的坑）

1. **不要只看用户报的现象就改**——先把原版那一行找出来。今天三个 bug 全部是"按命名猜语义"造成的。
2. **不要一次改多处再一起验证**——改一处、跑一次、截一张图。
3. **文本文件是 CRLF**：用 PowerShell/Python 做整段替换时注意换行符，别把文件写成半截。
4. **改完要重启程序**：`dotnet build` 不会更新正在运行的 exe（会报文件被锁）。
5. **发布前先 `Help → Version`**，并确认 `git status` 干净。
6. 语言切换、F9、F10、Audio I/O 是历史高风险区，改这些地方多留一份撤销预案。
