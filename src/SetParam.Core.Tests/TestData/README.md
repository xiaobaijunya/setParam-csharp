# 测试数据来源

这些 `oto.ini` 是从真实声库**只读复制**的样本，用于 T2 的字节级往返测试和 T3 的编码检测测试。
原文件未被修改。

| 文件 | 来源 | 编码 | 行尾 | 特点 |
| --- | --- | --- | --- | --- |
| `jp_cp932_kana.ini` | `E:\UTAU\voice\暗鳴ニュイ vivid連続音\Other\oto.ini` | Shift-JIS (932) | CRLF | 日文假名别名、负 E 值 |
| `jp_cp932_float.ini` | `E:\OpenUtau\Singers\BAINI JPCVVC 2.1.2-openutau\C5_kuo\oto.ini` | Shift-JIS (932) | LF，无末尾换行 | 小数参数、同一 wav 多行 |
| `jp_cp932_empty_fields.ini` | `E:\UTAU\voice\椎音あま_re囁き　白緑\偍傑偗_D5\oto.ini` | Shift-JIS (932) | CRLF | 全部参数为空 |
| `zh_gbk_empty_fields.ini` | `E:\UTAU\voice\BAINI_CHN_KUOZHANGZHENGYIN\oto.ini` | GBK (936) | CRLF | 中文文件名、空参数 |
| `zh_utf8_bom.ini` | `E:\OpenUtau\Singers\可爱女声音-2026.6.1\B\oto.ini` | UTF-8 with BOM | LF | BOM、小数参数 |
| `charset_utf8_header_only.ini` | `E:\UTAU\voice\air\oto.ini` | UTF-8 | CRLF | 只有 `#Charset:UTF8` 头、无数据行（OpenUtau 扩展） |

复制命令示例（仅复制，不修改原文件）：

```powershell
Copy-Item 'E:\UTAU\voice\暗鳴ニュイ vivid連続音\Other\oto.ini' src\SetParam.Core.Tests\TestData\jp_cp932_kana.ini
```
