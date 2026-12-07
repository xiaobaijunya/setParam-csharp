# setParam C# / Avalonia 重写版

[setParam](https://sourceforge.net/projects/setparam/) 是 UTAU 的原音设定（oto.ini）编辑工具，原版使用 Tcl/Tk 8.6 + Snack 2.2 编写。本项目是它的 **C# / Avalonia 重写版**，目标是界面与操作 1:1 复刻旧版，同时保留两项用户要求的优化：

- **参数表与波形合并为一个窗口**（旧版是两个独立窗口）
- **多音阶 oto 切换**（同一声库的 C4/F4/A4 等音阶快速切换）

原项目：<https://sourceforge.net/projects/setparam/>

![主窗口](docs/screenshots/T13-main-final.png)

## 功能

- 界面语言：English / 日本語 / 简体中文，运行时即时切换并持久化
- 主窗口：菜单、参数表、波形/频谱/功率/F0 面板、收录音名、Recording Folder、消息栏
- 参数表：133/94 px 列宽、30 px 表头、25 px 行高、单元格编辑、拖选/Shift 选择、复制粘贴、撤销
- 波形拖动：S/O/P/C/E 参数线、推挤/阻挡、`minusO`、`blankBroom`、点击播放左右最近参数区间
- 全部对话框：Settings、Search、Estimate、GenParam、Change Aliases、Audio I/O、Region Play、Alpha、Auto Focus、BPM、Change Cell/Zoom、Cut WAV、Read UST、SynTest、UttTiming、Transparency、Color Dialog
- Advanced Settings：颜色、Power、F0 参数写回 `settings.json` 并实时驱动绘制/分析
- 界面状态：窗口尺寸、参数表/波形分栏宽度、列宽、频谱/功率/F0 面板显隐与高度写入
  `%LOCALAPPDATA%\setParam\ui-state.json`（每次变化即时保存）；删除该文件即恢复默认界面，
  不影响 `settings.json` 里的详细设置
- F0 面板 semitone 模式：纵轴钢琴卷帘（黑键/白键分界/C 音名），与旧版 `myAxis` 一致
- 频谱：旧版 `color1` / `color2` 调色板
- 自动推定：CV 的 S/E/C/P/O；VCV 生成、`sortRecList` 别名优先表、MFCC 二次修正
- F8 先行发声检查（节拍 click + S..E 对齐 P）
- 录音列表 Generate/Load/Save、JSON 初始化文件加载

更细的完成状态与偏差见 [`docs/UI-1to1-STATUS.md`](docs/UI-1to1-STATUS.md)，旧/新截图对照见
[`docs/UI-1to1-COMPARISON.md`](docs/UI-1to1-COMPARISON.md)。

## 技术栈

- C# / .NET 10
- Avalonia 12.2（SimpleTheme，Light）
- NativeAOT 发布支持
- 自绘 Tk 风格控件：参数表、波形画布、滚动条、GroupBox

## 构建

需要 .NET 10 SDK 与 Windows 10/11。

```powershell
dotnet build
dotnet test
dotnet run --project src/SetParam.App
```

发布（NativeAOT，可选）：

```powershell
dotnet publish src/SetParam.App -c Release -r win-x64
```

## 项目结构

```text
src/SetParam.App/        Avalonia UI、主窗口、对话框、自绘控件
src/SetParam.Core/       oto/Alias/Morae、音频、DSP、设置
src/SetParam.Core.Tests/ xUnit 单元/集成测试
docs/screenshots/        新版截图
docs/ui-spec/            从旧版 Tcl 源码提取的 UI 规格
```

## 测试

```powershell
dotnet test -c Release
```

当前：**129 个测试通过**，`dotnet build -c Release` 为 0 警告 0 错误。

## 已知限制

- 字体度量与 DPI 差异使新版窗口通常比旧版 Tk 小 5–7%
- F0 使用自相关估计，不是 Snack ESPS，极端音高可能相差 1–2 帧
- `estimate` 的 O 判定使用简化辅音表，未完整移植 `estimate-ovlPattern.txt`
- F8 的 click 使用 1 kHz 衰减短音代替旧版 `guideBGM/click.wav`
- `CV (2)` 依赖外部 `lib-an` / `utau_lib_analyze`，未内置
- 对话框目前完成布局/文案核对，未做逐像素对比

## 变更（v1.1.1）

全功能可用性测试 + 一轮 bug 修复，细节见 [`TEST-REPORT.md`](TEST-REPORT.md)。

- **数据安全**：切换音库/音阶时清空撤销栈（此前 `Ctrl+Z` 可能把上一个音库的条目写进当前 oto）；关闭窗口/换音库时提示保存未保存修改。
- **F9 裁切**：裁切前写 `<name>.wav.bak`、失败回滚、裁切后重新加载波形（此前画布仍显示裁切前时长）。
- **F10 合成**：传给 resampler 的 S/C/E 改为毫秒（此前误传秒，差 1000 倍）；管道异步读取避免死锁；超时杀进程并清理临时文件。
- **Advanced Settings**：点「应用」立即落盘并刷新画面；Esc 真正回滚；取消不再残留部分修改；增加数值/跨字段校验。
- **Core 算法**：修正 `modifyPre` 输入点（绝对秒）、罗马字小写 `n` 误判元音、`_` 休止 mora、`ー` 长音、`setP=0` 联动、区间试听按位深缩放、F0 算法选项真正生效、空 wav 崩溃。
- **本地化**：补齐缺失 key（`Undo --`/`Redo`/`wav file not found` 等），修正 ChangeAliases 例 1、`Copy & Paste`、日文「過零校正」等错译。
- 单元测试 134 → 175。
## 许可

原版 setParam 以 **GNU GPL v2** 发布，本项目作为其衍生重写同样以 GPLv2 发布，见 [`LICENSE`](LICENSE)。

旧版 Tcl/Tk 发行包、Tcl 源码副本和旧版实机截图**不随本仓库分发**（仅本地对照，已加入 `.gitignore`）。

`src/SetParam.App/tools/` 下的 `modifyPre.exe`、`mfcc.exe`、`frame.exe`、`wavdump.exe`、`window.exe` 来自旧版发行包，是 MFCC 二次修正运行所需的完整工具集；分发/再发布前请确认 GPLv2 合规。

## 致谢

- 原项目作者与 `setParam` 贡献者
- Tcl/Tk、Snack、UTAU 社区
