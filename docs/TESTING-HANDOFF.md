# setParam C# 版：全功能可用性测试与修 Bug 交接

> 给新窗口/新会话的任务说明。目标不是继续堆功能，而是**把现有功能逐项跑通、找出真实 bug，并让子智能体修复、回归、发版**。

## 0. 一句话任务

对 `G:\Coding\setParam-csharp-release` 的 setParam C# / Avalonia 版做一次完整的功能可用性测试；记录可复现 bug；按模块派子智能体修复；主智能体负责审查、构建、测试、截图、提交、打 tag 和发布 Release。

## 1. 工作目录与仓库

- **当前源码目录**：`G:\Coding\setParam-csharp-release`
  - 这是干净的新仓库，旧版发行包/旧源码/旧截图**不在仓库里**。
- 旧工作目录 `G:\Coding\newsetparam` 只用于：
  - 测试声库：`G:\Coding\newsetparam\sandbox-run\voicebank`
  - 真实声库：`E:\OpenUtau\Singers\点萤UTAU声库`（C4/F4/A4）
  - 旧版发行包 zip（只读参考，不要提交）
- **不要**把旧版目录、bin/obj、publish、sandbox 测试数据提交进仓库。
- GitHub：<https://github.com/xiaobaijunya/setParam-csharp>
- 当前发布：`v1.1.0`（含三语切换、右空白修复、P0 功能接线）
- 远程是 SSH：`git@github.com:xiaobaijunya/setParam-csharp.git`

## 2. 快速开始

```powershell
cd G:\Coding\setParam-csharp-release

dotnet build setParam.slnx -c Release
dotnet test src\SetParam.Core.Tests\SetParam.Core.Tests.csproj -c Release

# 用测试声库启动
dotnet run --project src\SetParam.App -- --voicebank G:\Coding\newsetparam\sandbox-run\voicebank

# 或直接跑 Release 输出
.\src\SetParam.App\bin\Release\net10.0\setParam.exe --voicebank G:\Coding\newsetparam\sandbox-run\voicebank
```

设置文件：`%LOCALAPPDATA%\setParam\settings.json`
- 测语言/颜色/快捷键/设置持久化前，先备份这个文件。
- 测 F9（裁切 wav）前，**必须把测试声库复制到临时目录**，不要拿真实声库做破坏性测试。

发布（由 GitHub Actions 完成，不要本地手打 tag 之外的操作）：

```powershell
git tag -a v1.1.1 -m "setParam C# v1.1.1"
git push origin v1.1.1
```

工作流：`.github/workflows/build-release.yml`
- `windows-latest` + .NET 10
- build + test
- `dotnet publish -r win-x64 --self-contained true` 单文件
- 自动带 `tools/` 5 个 MFCC 工具
- 自动创建 Release

## 3. 当前已实现的功能（测试覆盖面）

### 主窗口 / 参数表
- 参数表 133/94 px 列宽、表头、行高、选中、拖选、Shift 选择
- 单元格编辑、复制/粘贴、Insert/Duplicate/Delete、右键菜单
- 撤销/重做
- 参数线拖拽 S/O/P/C/E；`setS`、`setP`、`blankBroom`、`minusO`
- 点击波形播放左右最近参数区间
- S/O/P/C/E 参数线、波形、频谱、功率、F0 面板
- 频谱 color1/color2 调色板
- 多音阶菜单 `File → Voicebank Scale`
- 收录音名条、Recording Folder、消息栏
- F6/F7 行移动（不是旧版“下一 wav”语义）
- Ctrl+F 搜索、Ctrl+G/N 查找下一个/上一个
- Ctrl+F1..F5 Region Play

### 文件 / 保存
- 打开 oto.ini（精确加载所选文件，同时扫描同目录音阶）
- 保存 / 另存为
- 最近目录 / 父目录
- 声音列表 Generate/Load/Save
- JSON 初始化文件加载
- 新建/插入/删除行
- 合并 oto.ini、读取 ust、裁剪 wav、立体声转单声道、去除 DC、插入下划线、别名补全、wo→o

### 语言
- English / 日本語 / 简体中文
- `Options → Language`
- 运行时刷新所有已打开窗口，持久化到 settings
- 截图：`docs/screenshots/lang-en.png`、`lang-ja.png`、`lang-zh.png`

### 对话框
- Advanced Settings（颜色、Power、F0、语言）
- Search、Estimate、GenParam、Change Aliases、Audio I/O、Region Play
- Alpha、Auto Focus、BPM、Change Cell/Zoom、Cut WAV、Read UST
- SynTest、UttTiming、Transparency
- TkColorDialog、ChangeEDialog、TkMessageBox

### 自动推定 / 生成
- CV 的 S/E/C/P/O（`ParamEstimator`）
- VCV 生成、`sortRecList` 别名优先表
- `autoAdjustRen2` MFCC（随包 `tools/modifyPre.exe`/`mfcc.exe`）
- F8 先行发声检查（合成 click + S..E 对齐 P）
- F9 裁切左右空白之间的 wav（**破坏性，需先确认**）
- F10 合成试听（需要 SynTest 里配置 resampler 引擎）
- Utterance Timing Adjustment Mode：点击波形把 P 移到点击位置

### 其它
- AutoFocus：换行时聚焦 S/O/P/C/E
- Region Play Settings 现在真正驱动 Ctrl+F1..F5
- Estimate 的 Pre-emphasis / Window / VLow / OvlRatio 已接线
- Load Voice Configurations 精确加载所选 oto.ini
- MFCC 工具随发布包分发

## 4. 已知未完成 / 高风险点（优先测试）

### P0：必须先验证的“新接线”功能

| 功能 | 位置 | 风险 |
| --- | --- | --- |
| F9 裁切 | `MainWindow.CutBlank()` | 会改写 wav；先复制声库；确认框、S/E 归零、撤销清空是否正确 |
| F10 合成 | `MainWindow.PlaySyn()` | resampler 参数顺序/路径可能不兼容；需要真实引擎验证 |
| Utterance Timing Mode | `ParamCanvas.OnPointerPressed` | 点击是否把 P 设到点击处、是否误触发播放、表格是否同步 |
| 右空白正负记法 | `MainWindow.ChangeENotation()` / `ParamConstraints.MoveWholeS` | 负 E 拖动、三选一转换、取消勾选恢复、撤销 |
| Region Play | `MainWindow.PlayNamedRange()` | 对话框保存的 0..6 编码是否真生效 |
| Estimate 参数 | `MainWindow.OpenEstimateParam()` | 参数是否真的影响结果；Edit 按钮文件不存在时提示 |
| Load Voice Configurations | `MainWindow.OpenOtoFile()` | 是否精确加载所选文件，音阶菜单是否保留 |
| AutoFocus | `MainWindow.MoveRow()` | 换行后列焦点是否正确 |

### P1：设置/功能“改了没反应”

- **Audio I/O Settings**：`IoWindow` 设备列表为空；输入/输出增益、延迟、buffer 没有进入播放层。`AudioPlayback` 仍是 winmm `PlaySound`。
- **F0 Analysis Algorithm**：Settings 里 ESPS/AMDF 写入 `F0.Method`，但 `ParamCanvas` 只用 `EstimateF0Series`，没有分派。
- **F0 显示上下限**：Settings 的 Maximum/Minimum（音名+八度）只算显示串，没有写入 `F0Settings` / 画布范围。
- **F0 网格颜色**：`ToneLineColor` 保存了，但画布半音线仍用固定色。
- **Sampling Frequency**：`SettingsWindow.SampleRate` 不落盘、不生效。
- **genParam vLow**：`_genVLow` 保存但没传给 `GenParamOptions`；`AutoAdjustRen` 缺功凹陷第二段。
- **Estimate HPF/LPF Pattern**：字段已接，但估计器未按别名表过滤 O。
- **工具对话框参数不持久化**：Estimate/CutWav/ZeroCross/BPM/ChangeCell/ChangeAlias 每次重置。
- **初始化文件语义**：目前只读 JSON，旧版 `.tcl` 初始化文件不能读；“Save Current Configurations”不弹保存框。
- **VLabeler**：只处理 Heartbeat/OpenOrCreate；`encoding` 字段未用；二次启动命名管道转发未实现。
- **插件系统**：旧版 `plugins/*.tcl` + plugin.txt 没有对应实现。
- **Ctrl+Alt+@ 手动 MFCC**：未实现。
- **Alt+F6/F7 next/prev wav**：未实现。
- **撤销列焦点**：`Restore` 只恢复行，不恢复选中列。
- **F0 缓存**：上下限改变不触发重算（只影响绘制裁剪）。
- **死代码**：`WaveformView.cs`、`OtoRow.cs` 无引用；`AppearanceSettings.Theme`、`EncodingSettings` 部分字段无消费者。

### 翻译质量
- 三语字典 400+ 条，但可能有：
  - 未翻译的代码内动态文案
  - 日文语义错位（例如 ChangeAliases 的 Example 1）
  - 长日文在窄控件里截断
  - 语言切换后菜单勾选/状态栏是否恢复
- 必须逐窗口切换三语检查，不要只看主窗口。

## 5. 测试矩阵（逐项执行）

| # | 区域 | 步骤 | 期望 | 证据 |
| --- | --- | --- | --- | --- |
| 1 | 启动 | Release exe + 测试声库 | 主窗口、表格、波形正常 | 截图 |
| 2 | 打开 oto | Ctrl+O 选 sandbox oto.ini | 精确加载、音阶菜单保留 | 截图 |
| 3 | 表格编辑 | 改 S/O/P/C/E、Enter/Tab | 值生效、波形同步、dirty | 截图 |
| 4 | 拖线 | 拖 S/E/P/C/O | 约束/推挡正确 | 截图/录屏 |
| 5 | 负 E | 把 E 改负，拖 S | E 数值变化、右边界保持 | 截图 |
| 6 | E 记法 | Options 切换正/负 | 三选一对话框、转换/取消 | 截图 |
| 7 | 撤销 | 连续编辑后 Ctrl+Z/Y | 行/列/值恢复 | 截图 |
| 8 | 区间播放 | 点击空白、Ctrl+F1..F5 | 播放正确区间 | 听感/状态栏 |
| 9 | 表格菜单 | 右键、复制/粘贴/插入/删除 | 行为正确 | 截图 |
| 10 | 语言 | 切 JA/ZH/EN | 所有窗口即时刷新、重启保持 | 三张截图 |
| 11 | Settings | 改颜色/Power/F0/语言 | 写回 settings、画面变化 | settings.json |
| 12 | Estimate | 改参数跑 CV | 参数生效；Edit 有提示 | 结果对比 |
| 13 | GenParam | VCV 生成 + MFCC | 行数/别名/拍间隔正确 | 截图 |
| 14 | F8 | 选中行按 F8 | 节拍 click + 人声对齐 | 听感 |
| 15 | F9 | 复制声库后启用 F9 | 确认框、裁切、S/E 归零 | wav 长度对比 |
| 16 | F10 | 配 resampler 后按 F10 | 合成播放/停止 | 听感/临时文件 |
| 17 | Timing Mode | 开模式点波形 | P 移到点击处、不播放 | 截图 |
| 18 | AutoFocus | 设置 P 后 F6/F7 | 列焦点跟随 | 截图 |
| 19 | 搜索 | Ctrl+F / Ctrl+G / Ctrl+N | 命中/下一个/上一个 | 截图 |
| 20 | 文件工具 | 裁剪/单声道/DC/下划线/别名补全 | 文件变化、oto 同步 | 文件对比 |
| 21 | 初始化 | 保存/加载 JSON | 重启保持 | settings |
| 22 | 破坏性 | F9 连续执行/取消 | 不损坏原文件；取消无改动 | 备份对比 |

> 测试前备份 `%LOCALAPPDATA%\setParam\settings.json` 和测试声库。F9/F10/裁切类测试全部在 **复制出来的临时声库** 上做。

## 6. 子智能体工作方式（新窗口照做）

### 阶段 A：只读审计（1 个子智能体）
- 扫描 `src/SetParam.App` + `src/SetParam.Core`：
  - 空 lambda、`TODO`/`NotImplemented`、字段只写不读、控件无下游消费者、菜单项无行为。
- 输出 P0/P1/P2 清单，带 `文件:行`、现象、旧版行为、修复建议。
- **不修改文件**。

### 阶段 B：按模块分派修复（2–4 个并行子智能体）
按**文件所有权**拆，避免冲突：
- Agent 1：主窗口编辑/表格/画布（`MainWindow.axaml.cs`、`ParamCanvas.cs`、`TkTable.cs`）
- Agent 2：设置/对话框（`SettingsWindow.*`、`Views/*`）
- Agent 3：Core 算法/约束/测试（`SetParam.Core/*`、`*.Tests`）
- Agent 4（可选）：语言翻译补全（`Localization/*`）

给每个子智能体的硬要求：
- 只改自己负责的文件；不要 commit/push；不要改版本号。
- 每个修复必须带单元测试（能测的）或明确的手工复现步骤。
- 改完 `dotnet build ... -c Release` 0 warning/0 error，`dotnet test ...` 全绿。
- 输出：根因、修改文件、测试结果、未解决项。
- 不要用“看起来可以”代替实际运行。

### 阶段 C：主智能体集成
- Review 全部 diff。
- 构建 + 全量测试。
- 启动 Release，逐项跑测试矩阵，截图存 `docs/screenshots/test-*.png`。
- 修复子智能体之间的冲突/回归。
- 更新 `README.md`、`docs/UI-1to1-STATUS.md`、`docs/UI-1to1-COMPARISON.md`。
- 提交；打 tag；推 GitHub；等 Actions 成功；下载 Release zip 验证内容。

### 子智能体提示词模板

```text
工作目录：G:\Coding\setParam-csharp-release
只改：<文件列表>
任务：<具体 bug/功能>
要求：
- 先复现/读代码，说明根因；
- 修复并加测试；
- dotnet build setParam.slnx -c Release 0 warning；
- dotnet test src\SetParam.Core.Tests\SetParam.Core.Tests.csproj -c Release 全绿；
- 不要 commit/push，不要改版本号；
- 输出根因/修改/测试/未解决。
```

## 7. Bug 报告格式

```text
【标题】一句话
【严重度】P0 崩溃/数据损坏 | P1 功能不可用 | P2 体验/文案
【复现步骤】
1.
2.
【期望】
【实际】
【证据】截图/日志/测试名
【定位】文件:行（如果已知）
【修复建议】
```

## 8. Git 提交与发布流程（必须执行）

### 8.1 当前 Git 状态

- 仓库：`G:\Coding\setParam-csharp-release`
- 远程：`git@github.com:xiaobaijunya/setParam-csharp.git`（SSH）
- 分支：`master`
- 已发布：`v1.0.1`、`v1.1.0`
- 当前 `master` 已包含：三语切换、右空白修复、F9/F10/timing、Region/Estimate/AutoFocus 接线

最近提交（新窗口开始前先 `git log --oneline -10` 确认）：

```text
b043f2e docs: 三语切换
8ae505d feat: Ctrl+G/N 查找快捷键
17fd9f1 feat: F9 裁剪、发声时序模式、F10 合成试听
b606691 feat: 接线 Region Play/Estimate 参数/AutoFocus/精确 oto 加载/发声时序模式
9c2479a fix: 负右空白拖动与右空白正负记法转换
582ea58 feat: 英/日/中运行时语言切换
```

### 8.2 提交前检查清单

- [ ] `git status --short` 只包含本次有意修改的源码/文档/测试/截图
- [ ] 没有 `bin/`、`obj/`、`publish/`、`*.zip`、`settings.json`、测试声库、旧版发行包
- [ ] `dotnet build setParam.slnx -c Release` 0 warning / 0 error
- [ ] `dotnet test src\SetParam.Core.Tests\SetParam.Core.Tests.csproj -c Release` 全绿
- [ ] 子智能体没有自己 commit/push；所有提交由主智能体统一做
- [ ] diff 已人工 review，尤其 F9/F10/Audio I/O 等破坏性或外部进程代码

### 8.3 提交粒度与 message

一个 bug/功能一个提交，不要把“测试截图 + 三个无关修复”混在一起。建议格式：

```text
fix: 负右空白拖动后 E 数值不更新
feat: F9 裁切左右空白之间的 wav
test: 补 Estimate 参数接线回归
docs: 更新测试报告
```

示例：

```powershell
cd G:\Coding\setParam-csharp-release

git status --short
git diff --stat

git add src/SetParam.Core/Oto/ParamConstraints.cs `
        src/SetParam.Core.Tests/ParamConstraintsTests.cs
git commit -m "fix: 负右空白拖动后 E 数值不更新"

git add src/SetParam.App/MainWindow.axaml.cs
git commit -m "feat: F9 裁切左右空白之间的 wav"

git push origin master
```

> 只 `git add` 明确文件，尽量不要无脑 `git add -A`；如果确认没有杂项才可用。
> 截图放 `docs/screenshots/` 可以提交；测试用的临时声库/日志不要提交。

### 8.4 发布 Release

```powershell
cd G:\Coding\setParam-csharp-release

# 先确认 master 已推送且 Actions 绿灯
git push origin master

# 打 tag（版本号按实际递增）
git tag -a v1.1.1 -m "setParam C# v1.1.1"
git push origin v1.1.1
```

- tag 推送会触发 `.github/workflows/build-release.yml`。
- 不要把本地 `publish/` 的 exe 直接上传到 Release；Release 资产必须由 Actions 生成。
- Actions 成功标准：build / test / publish / package / release 全部 success。
- 发布后必须下载 `setParam-csharp-win-x64.zip` 验证内容（见下）。
- 下载 `setParam-csharp-win-x64.zip` 检查内容必须包含：
  - `setParam.exe`
  - `tools/frame.exe`
  - `tools/mfcc.exe`
  - `tools/modifyPre.exe`
  - `tools/wavdump.exe`
  - `tools/window.exe`
- 解压后实际启动一次；在临时声库上跑 MFCC 工具。

## 9. 验收标准

- [ ] 测试矩阵 22 项全部有结论（通过/失败/阻塞）
- [ ] 所有 P0 bug 修复并有回归测试或明确手工验证记录
- [ ] Release 构建 0 warning/0 error；单元测试全绿
- [ ] 三语逐窗口检查，无未翻译的主要文案
- [ ] F9/F10 在临时声库上验证，不损坏原文件
- [ ] GitHub Actions 成功；Release zip 内容正确且可启动
- [ ] 新窗口结束时更新本文件或新增 `TEST-REPORT.md`，列出仍未解决的问题

## 10. 重要提醒

- 不要修改 `G:\Coding\newsetparam` 里的旧版发行包和旧仓库。
- 不要把旧版文件、测试声库、bin/obj/publish、settings.json 提交进 Git。
- 语言切换、F9、F10、Audio I/O 是当前风险最高的区域。
- 如果 F10 resampler 参数不兼容，优先保证“缺引擎时明确提示”，不要静默失败。
- 如果 F9 不能保证安全，保留确认框并在测试报告里标注“破坏性，未自动验证”。
- 每次发布前必须重新下载 Release 资产验证，不能只看 Actions 绿灯。
