# OpenUtau 调用 setParam 的三种方式（源码调研）

> 调研对象：`G:\Coding\OpenUtau-CustomRenderer`（只读）。
> 目的：确定插件模式的真实入参、等待语义与回写契约，避免按旧版想象实现。

## 1. 结论速览

| 模式 | 谁调用 | 命令行 | 进程等待 | 回写契约 |
| --- | --- | --- | --- | --- |
| OpenUtau 直接调用（oto 编辑） | OpenUtau「歌手」对话框的「用 setParam 编辑」 | `setParam.exe "<cache>\temp.tmp"` | `WaitForExit()` | **直接修改 oto.ini**；OpenUtau 不读回 temp.tmp |
| OpenUtau 兼容 UTAU 插件 | OpenUtau 音符右键 → 插件菜单 | `plugin.exe "<cache>\temp.tmp"` | `WaitForExitAsync()` | **修改 temp.tmp**；OpenUtau 比较修改前后 hash，读回差异 |
| UTAU 插件 | UTAU 传 `.ust/.tmp` | `setParam.exe "<tmp>"` | UTAU 等待进程退出 | 旧版 setParam 直接改 oto.ini（不写回 temp.tmp） |

关键差异：**直接调用模式不读回 temp.tmp，只认 oto.ini 的磁盘变化**；经典插件模式反过来，只认 temp.tmp 的变化。

## 2. OpenUtau 直接调用（oto 编辑）

代码：`OpenUtau/Views/SingersDialog.axaml.cs:367-396`

```csharp
var tempFile = Path.Combine(PathManager.Inst.CachePath, "temp.tmp");
Ust.WriteForSetParam(DocManager.Inst.Project, tempFile, new List<UOto> { oto });
var startInfo = new ProcessStartInfo() {
    FileName = path,                 // 设置里的 SetParamPath
    Arguments = $"\"{tempFile}\"",
    WorkingDirectory = Path.GetDirectoryName(path)
};
using var process = Process.Start(startInfo);
process!.WaitForExit();
```

`Ust.WriteForSetParam`（`OpenUtau.Core/Classic/Ust.cs:500-520`）写入 **Shift-JIS**：

```ini
[#SETTING]
Tempo=120
Tracks=1
VoiceDir=E:\...\<声库>\<音阶子目录>
CacheDir=C:\Users\...\AppData\Local\OpenUtau\Cache
Mode2=True
[#0000]
Length=480
Lyric=<选中的别名>
NoteNum=60
```

要点：

1. `VoiceDir` 是**选中 oto 行所在 wav 的目录**，通常只是声库的一个音阶子目录（如 `...\A3`）；
2. 只带**一个** note，`Lyric` 就是目标别名；
3. 没有 `[#PREV]` / `[#NEXT]`；
4. OpenUtau 只等进程退出，**不解析 temp.tmp**，所以 setParam 必须把修改写回 `VoiceDir` 下的 `oto.ini`（旧版 `utaup_updateTargetParamFile` 就是这么做的，见 `source_proc-plugin.tcl:184`）。

## 3. OpenUtau 兼容 UTAU 插件

代码：`OpenUtau.Core/Classic/PluginRunner.cs:48-72`

```csharp
var sequence = Ust.WritePlugin(project, part, first, last, tempFile, encoding: plugin.Encoding);
byte[]? beforeHash = HashFile(tempFile);
await plugin.Run(tempFile);                  // 等进程退出
byte[]? afterHash = HashFile(tempFile);
if (hash 相同) return;                       // 认为没改动
var (toRemove, toAdd) = Ust.ParsePlugin(...); // 从 temp.tmp 读回变化
```

`Ust.WritePlugin`（`Ust.cs:346-408`）写的是完整 UST 片段：`[#SETTING]` + `[#PREV]` + 多个 `[#0000]` note + `[#NEXT]`，note 里有 `Lyric` / `NoteNum` / `Length` 等。

`Plugin`（`OpenUtau.Core/Classic/Plugin.cs:17-40`）的启动参数只有一个：`"<tempFile>"`，`WorkingDirectory` = 插件 exe 所在目录；插件配置来自 `plugin.txt`（名称、exe、编码、快捷键）。

## 4. UTAU 插件

与经典插件同一套约定：UTAU 以 `<某个.ust/.tmp>` 启动、等待退出。旧版 setParam 的 `utaup_readUst`（`source_proc-plugin.tcl:15`）读取 `VoiceDir`、歌词、音高，按别名找 oto 行，保存时用 `utaup_updateTargetParamFile` **按行合并回各自的 oto.ini**（其它行逐字节保留）。

## 5. 对我们 daemon 架构的影响

1. **启动器必须活到编辑结束**：OpenUtau `WaitForExit` / `WaitForExitAsync` 期间认为插件在运行；启动器提前退出会让 OpenUtau 立刻继续。
2. **daemon 第二次被调起 = “跳到指定音素”指令**：编辑同一个声库的不同 oto 行时，OpenUtau 会再次启动 `setParam.exe temp.tmp`。daemon 已存在时，启动器把 `{tempPath, sessionId}` 通过命名管道发给 daemon，daemon 激活窗口并跳到对应别名；启动器继续阻塞，直到 daemon 回 `{done, exitCode}`。
3. **直接调用模式要写 oto.ini**：daemon 完成编辑后按 §17.3 的规则合并回 `VoiceDir` 下的 `oto.ini`（不是 temp.tmp）。
4. **经典插件模式要写 temp.tmp**：如果将来要让 setParam 出现在 OpenUtau 的「插件」菜单里，必须按 UST 块格式写回 temp.tmp（OpenUtau 用 hash 判断是否有改动）。这和 oto 编辑是两套契约，入口要区分。
5. **音阶标签页**：`VoiceDir` 只给到一个音阶子目录；若要做「加载整个声库所有音阶、标签页切换」，需要从 `VoiceDir` 向上找到声库根目录（含多个含 `oto.ini` 的子目录），扫描并分组。选中哪一组由 temp.tmp 的别名命中决定；后续调起只需切换标签并定位行。

## 6. 音阶目录 / 标签页的根目录（character.txt）

结论：**用 `character.txt` 定位声库根目录，再从根目录递归收集所有 `oto.ini`**。

OpenUtau 的声库加载：

- `VoicebankLoader.SearchAll()`（`OpenUtau.Core/Classic/VoicebankLoader.cs:45-71`）只枚举 **`character.txt`**；
- 根目录 = `character.txt` 所在目录（新格式声库可能只有 `character.yaml`，OpenUtau 会补一个空的 `character.txt`）；
- `LoadOtoSets(voicebank, root)`（`VoicebankLoader.cs:305-320`）从根目录**递归**遍历，每个 `oto.ini` 是一个 `OtoSet`，`Name` = 相对根目录的路径（根目录为 `""`，子目录如 `A3`、`A3_kuo`）；
- `#Charset:xxx` 是 OpenUtau 支持的 oto.ini 编码声明（`VoicebankLoader.cs:345`），我们已经原样保留。

所以插件模式的做法：

1. 从 temp.tmp 的 `VoiceDir` 向上逐级找 `character.txt`（或 `character.yaml`），找到的那层就是声库根；
2. 找不到时退回 `VoiceDir`；
3. 从根目录递归枚举所有 `oto.ini`，每个文件一个标签页（按相对路径排序，根目录 `""` 放第一个）；
4. OpenUtau 直接调用时 `VoiceDir` 是选中 oto 所在的**子目录**，以此为准可以优先选中对应标签页；
5. UTAU 插件模式下 `VoiceDir` 就是声库根。

## 7. 默认 oto 编辑器与 Ctrl+点击（源码实测）

偏好设置：`OpenUtau/Views/PreferencesDialog.axaml:385-412`，UTAU 分组下：

```xml
<ComboBox SelectedIndex="{Binding OtoEditor}">
  <ComboBoxItem Content="OpenUtau"/>   <!-- 0 -->
  <ComboBoxItem Content="vLabeler"/>   <!-- 1 -->
  <ComboBoxItem Content="setParam"/>   <!-- 2 -->
</ComboBox>
```

Ctrl+点击（实际是 **Ctrl+左键**，`PianoRoll.axaml.cs:1453-1477`）：

```csharp
if (point.Properties.IsLeftButtonPressed) {
    if (args.KeyModifiers == cmdKey) {
        if (Preferences.Default.OtoEditor == 1 && VLabelerPath 非空) {
            VLabelerClient.Inst.GotoOto(...);
        } else {
            await MainWindow.OpenSingersWindowAsync();
            DocManager.Inst.ExecuteCmd(new GotoOtoNotification(singer, phoneme.oto));
        }
```

**发现的问题**：这里只特判了 `OtoEditor == 1`（vLabeler）。选 setParam（2）时走的是 `else`，也就是打开 OpenUtau **内置的歌手/oto 对话框并选中那一行**，并不会启动外部 setParam。这个源码树里没有 `OtoEditor == 2` 的分支。

外部 setParam 实际只从「歌手对话框 → oto 表格 → 右键菜单 → Edit In setParam」启动（`SingersDialog.axaml.cs:346-396`），一次只传一个 oto 行，然后等进程退出。

如果希望 Ctrl+点击直接拉起 setParam，需要改 OpenUtau 源码（加一个 `== 2` 分支），不在我们这边能控制的范围内。

## 8. 原版插件模式：选中音素的 oto 分散在多个文件夹怎么办

旧版 `utaup_readUst`（`source_proc-plugin.tcl:110-163`）的处理：

1. 收集 oto 文件：`${VoiceDir}/*/oto.ini`（**只一层子目录**）+ `${VoiceDir}/oto.ini`（根目录）；
2. 对每个歌词（先套 prefix.map，再原文），依次在这些 oto.ini 里找**别名**，第一个命中就停；
3. 命中的行写入**一个**临时 oto 文件 `${VoiceDir}/tmp-setParamPlugin-oto.ini`；
   如果来自子目录，行首加 `子目录/`（例如 `A3/_a.wav=...`），同时记录 `targetParamFile` + `targetParamFileSeq`（文件、行号）；
4. 保存时 `utaup_updateTargetParamFile`（`source_proc-plugin.tcl:184-286`）按 `(文件, 行号)` 把编辑后的行**分别合并回各自的 oto.ini**，其它行逐字节保留。

所以答案是：**原版支持一次编辑多个文件夹里的 oto 行**，但：

- 只扫描 `VoiceDir` 下一层，不会像 OpenUtau 那样递归；
- 同别名在多个音阶文件夹出现时只取第一个命中；
- 没有标签页，所有命中行混在一个表里；
- OpenUtau 直接调用时 `VoiceDir` 是选中的那个音阶子目录，所以原版只能看到该子目录（及其下一层），看不到兄弟音阶目录 —— 这正是“按 character.txt 加载整个声库 + 标签页”的价值。

## 10. VLabeler 协议：不改 OpenUtau 也能拿到 Ctrl+点击

VLabeler 的接入代码在 `OpenUtau/Integrations/VLabelerClient.cs`，它和 OpenUtau 之间是 **ZeroMQ REQ/REP + JSON**：

| 项 | 值 |
| --- | --- |
| 传输 | NetMQ（OpenUtau 用 `NetMQ 4.0.1.13`），`tcp://localhost:32342` |
| 心跳 | 请求 `{"type":"Heartbeat","sentAt":<epochMs>}`；1 s 内收到任意回复即视为在线 |
| 打开/跳转 | 请求 `{"type":"OpenOrCreate", "projectFile":..., "gotoEntryByName":{"parentFolderName":...,"entryName":...}, "newProjectArgs":{...}, "sentAt":...}`；1 s 内回任意一帧即可 |
| 启动 | 心跳失败时，OpenUtau 直接启动 `Preferences.VLabelerPath`（无参数），之后 50×100 ms 轮询心跳 |
| 等待 | **不等待编辑结束**，发完请求就返回（和 UTAU/setParam 的 WaitForExit 完全不同） |

关键字段：

- `projectFile` = `<singer.Location>/<已有 .lbp 或 _vlabeler.lbp>`，所以 **dirname(projectFile) 就是声库根目录**；
- `gotoEntryByName.parentFolderName` = `oto.Set`（相对根目录的音阶子目录，根目录为 `""`）；
- `gotoEntryByName.entryName` = 别名；
- `newProjectArgs.encoding` = 声库文本编码；
- `newProjectArgs.labelerParams.useRootDirectory = true`。

**结论：如果我们在 setParam 里实现一个 VLabeler 兼容的 32342 端口服务**，就可以：

1. OpenUtau 偏好设置里 `Oto Editor` 选 **vLabeler**，`VLabeler Path` 指向 `setParam.exe`；
2. Ctrl+点击音素 → OpenUtau 心跳/启动我们的进程 → 发 `OpenOrCreate`；
3. 我们的 daemon 用 `dirname(projectFile)` 当根，递归加载所有 oto.ini，按 `parentFolderName` 选中标签页，按 `entryName` 定位行；
4. **完全不用改 OpenUtau 源码**，并且天然是“常驻 + 秒开”的 daemon 模式（OpenUtau 不等退出）。

代价/注意：

- **NetMQ 在 NativeAOT 下不可用**：NetMQ 4.0.1.13/4.0.4.5 都依赖 AsyncIO 的 `AcceptExDelegate` 动态委托，
  AOT 产物里 `Bind()` 直接抛 `NotSupportedException: ... missing delegate marshalling data`（已实测）。
- 因此本项目改为**手写 ZMTP 3.1 NULL 机制服务端**（`src/SetParam.App/VLabelerServer.cs`），只实现
  greeting → READY → REQ/REP 空分隔帧 + JSON，不引入任何新包；AOT 下已与 NetMQ 客户端（OpenUtau 同款）互通。
- 端口 32342 与真正的 VLabeler 互斥，不能同时用；
- 界面里显示成 “vLabeler” 而不是 setParam（除非再给 OpenUtau 打一个只改文案/下拉项的小补丁）。

### 10.1 手写 ZMTP 的要点

1. **greeting 64 字节**：`FF 00×8 7F` + 版本 3.1 + `NULL`（20 字节）+ as-server=1 + 31 字节 0；
   两边都主动发完整 greeting，避免“等对方先发签名”的死锁。
2. **READY**：命令帧 flags=0x04，正文 `05 "READY"` + 元数据属性 `Socket-Type`=`REP`（值为 4 字节大端长度前缀）。
3. **REQ/REP**：REQ 在线上是 `空分隔帧（MORE=1） + JSON 帧`；REP 按同样格式回 `空帧 + JSON`。
4. **PING/PONG**：ZMTP 3.1 心跳命令，按需回 PONG；OpenUtau 默认不发。
5. 帧头：flags 低位 0x01=MORE、0x02=LONG（8 字节大端长度）、0x04=COMMAND。

实测：用 NetMQ 4.0.4.5 的 `RequestSocket` 连我们的手写服务，`Heartbeat` 与 `OpenOrCreate` 均正常应答；
同一套代码在 NativeAOT 产物上同样工作。

## 11. 待确认

1. 经典插件模式（写回 temp.tmp）**v0.1 不做**（已确认）。
2. 目前按 **VLabeler 兼容协议**实现（零改 OpenUtau）；是否还要给 OpenUtau 加一个正牌 “setParam” 下拉项？
3. 同别名在多个音阶文件夹出现：标签页**全部显示**（已确认；当前先用 ComboBox 列出全部 oto.ini，参数表标签页后续接）。
4. 没有 `character.txt`/`character.yaml` 时：直接以当前 oto 所在目录为根（已确认）。


