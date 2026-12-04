# 旧版 / 新版 UI 对照汇总（T13）

> 旧版截图来自 `setParam-english-4.0-b170506` 实机运行（Tcl/Tk 8.6）；
> 新版截图来自当前 Avalonia 程序。两边都在 150% DPI 的同一台机器上截取。
> 旧版发行包与旧版截图仅本地留存、不随仓库分发；新版图在 `docs/screenshots/T13-*.png`。

## 1. 窗口尺寸对照

| 窗口 | 旧版 | 新版 | 说明 |
| --- | --- | --- | --- |
| 主窗口 | 662×369（646×353 客户区） | 合并窗口 1506×560 DIP | **有意优化**：参数表与波形合并，左表右图 |
| 参数表 | 840×372（独立 Toplevel） | 812×整窗高（停靠） | 同上；列宽/表头/行高按旧版实测 |
| Advanced Settings | 963×758 | 907×702 | 布局/文案一致；字体度量差 ~6% |
| Generate oto.ini for VCV | 1286×654 | 1225×634 | 布局/文案一致 |
| Change Aliases | 851×442 | 806×413 | 布局/文案一致 |
| Region Play Settings | 975×282 | 按规格 3+2 组 | 布局一致 |
| Colour Setting | 系统 `tk_chooseColor` | `TkColorDialog` | 等价功能：色块 + 十六进制 |
| Audio I/O Settings | 未抓图 | `T13-io-settings-1to1.png`（581×385） | 按 `ioSettings` 规格；标签 `-width 28` 截断与旧版一致 |
| Find | 未抓图 | `T13-search-1to1.png` | 按 `searchParam` 规格 |
| CV Estimation | 未抓图（旧版菜单层级难自动化） | `T13-estimate-1to1.png`（751×679） | 按 `estimateParam` 规格；Auto Set 勾选时灰显字段 |

## 2. 已逐项核对的窗口

### Advanced Settings
- 两列：左 `<Waveform>/<Spectrum>/<Power>`，右 `<F0 (Pitch)>`
- 字段顺序、英文文案、labelframe、OK/Apply/Cancel 位置一致
- 颜色按钮功能一致
- 默认 Max F0 800 / Min 60 已同步

### Generate oto.ini for VCV
- `Recording Tempo` / `Utterance Start` / `Unit`、`VV VV` 占位、两个初始化按钮
- Overlap / Pre-utterance / Consonant / Right Blank
- `Alias Setting`：Suffix、重复别名单选、Maximum Serial、优先表 Select/Reset
- Auto Correction 1/2、Option、Target Morae
- underscore 三选项
- 底部 Generate Params / Cancel

### Change Aliases
- 4 个输入框 + Run for All/Selected/Cancel
- `%m/%s/%a/%f/%r` 说明与 Example 1 逐字一致（含旧版尾部空格/换行）

### Region Play Settings
- Ctrl+F1..F3 上排、Ctrl+F4..F5 下排
- 每组 Play Start/End 两个 optionMenu
- 下拉项数值与标签按旧版

### 主窗口 / 参数表
- 菜单文本、顺序、快捷键说明按旧版
- 表格 133/94px 列宽、30px 表头、25px 行高、#6D6D6D 标题列/表头
- 参数线颜色/标签/三角标记、纵轴、时间轴、x 滚动条
- 收录音名条、Recording Folder、消息栏

## 3. 已知差异（有意/未完成）

| 项 | 说明 |
| --- | --- |
| 合并窗口 | 用户要求的优化；旧版是两个 Toplevel |
| 多音阶 | 用 `File → Voicebank Scale` 菜单，不新增常驻控件 |
| 字体度量 | 新版 Tahoma 渲染比旧版 Tk 默认字体略小，窗口普遍小 5–7% |
| 菜单弹出层 | 自定义方角 #F0F0F0 模板；Windows 11 可能仍给弹出层加圆角 |
| 颜色对话框 | 用标准色块+hex 替代 Tk 系统对话框 |
| F0 算法 | 自相关多点估计，不是 Snack ESPS；极端音高可能差 1–2 帧 |
| zeroCross P 窗口 | 同上，F0 用自相关 |
| estimate O 判定 | 用首字符辅音判断替代 `estimate-ovlPattern.txt` 完整表 |
| genParam MFCC | `autoAdjustRen2` 调用随程序分发的旧版 `tools/modifyPre.exe`（GPLv2），参数与反推逻辑按旧版 |
| lib-an | 外部工具缺失时给出明确提示；未内置 |
| F8 click | 用 1 kHz 衰减短音替代 `guideBGM/click.wav` |
| 参数表矩形选区 | 已实现拖拽/Shift/复制粘贴；旧版 Tktable 的更多扩展选择语义未完全复刻 |

## 4. 复现截图的方法

旧版（只读参考，不改发行目录）：

```powershell
Start-Process .\artifacts\old-ui-run\setParam.exe `
  -ArgumentList 'G:\Coding\newsetparam\artifacts\bank\C4\oto.ini' `
  -WorkingDirectory .\artifacts\old-ui-run
```

新版：

```powershell
Start-Process .\src\SetParam.App\bin\Release\net10.0\setParam.exe `
  -ArgumentList '--voicebank','G:\Coding\newsetparam\artifacts\bank\C4'
```

## 9. v1.1.1 回归截图

- `docs/screenshots/test-22-startup-regression.png`：修复后的主窗口（三语为中文）
- `docs/screenshots/test-15-f9-after-cut-fixed.png`：F9 裁切后画布时间轴跟随新时长
- `docs/screenshots/test-02-unsaved-prompt.png`：未保存修改退出确认（三按钮）
- `docs/screenshots/test-24-undo-menu-zh.png`：Undo/Redo 菜单项已本地化

与旧版的布局/文案对照结论不变；新截图只用于证明修复后的行为。
