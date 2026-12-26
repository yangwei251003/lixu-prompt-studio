# 理序 · 提示词优化器

把口述、零散想法和中途更正整理成可复制的任务指令。先读正文，再按需查看具体改动、专业术语的用法、执行步骤和可采纳的方向。

[体验网页样例](https://yangwei251003.github.io/lixu-prompt-studio/)　·　[查看实测报告](https://yangwei251003.github.io/lixu-prompt-studio/performance.html)　·　[逐轮数据](validation/metrics.csv)　·　[更新记录](CHANGELOG.md)

![长文阅读界面](images/reader-night.png)

## 2.2 阅读与对照

「优化稿」只显示一份正文，标题、章节和列表分别排版。切换到「优化解读」后可展开「逐段对照」，查看本次输入并按段浏览生成时的文字。共同关键词只用于定位改动说明。手动编辑后，复制和纯文本导出使用编辑稿，对照保留初次生成的内容。返回优化稿会恢复阅读位置。

[浅色模式](images/reader-light.png) · [深色逐段对照](images/reader-compare.png) · [窄屏](images/reader-small.png) · [2.1 读图示例](images/vision-result.png)

## 选择模型和推理强度

桌面版从本机 Codex 读取模型和对应的推理档位。初次采用 Codex 返回的默认模型，之后优先使用上次手选的模型。点连接状态可刷新列表。「已登录 · 待重连」表示本机已用 ChatGPT 登录，尚未确认工作区连接。此时可先编辑，待网络恢复后重新检测。快速整理、专业优化、深度规划依次预选 Low、Medium、XHigh。切换模式后可独立调整强度。模型缺少指定档位时会提示并显示可用选项。

## 使用参考图

点「图片」选取文件、拖放或按 Ctrl + V 粘贴截图。可只发图，或写明要保留和修改的部分。一次最多 4 张 PNG、JPEG 或 WebP。点缩略图查看大图，点 × 移除。文件单张上限 20 MB，本地重新编码后长边最多 2560 像素，合计编码上限 900 万字符。小字密集时建议截取重点区域。

开始优化时会把当前附图交给 Codex，继续优化会再次提交仍在输入区的图。历史保存文字、模型、强度和图片数量，不保存原图。图中的文字可能出现在优化稿和导出文件里。恢复历史后，如需读图请重新添加。兼容模式只支持文字，无法传图时会明确提示。在线预览只回放样例，不连接个人账号。

[图文输入](images/vision-input.png)　·　[早期版本的网页优化稿](images/result-0-1.png)

## 选择运行方式

- **Windows 桌面版**用 WebView2 呈现网页，在本机通过 Codex 的 ChatGPT 登录处理自定义输入。生成需要网络并计入该账号用量。应用不会让你填写 API Key。
- **网页预览**在浏览器回放随项目提供的三组公开样例。点「试用示例」选择任务，可编辑、导出、查看说明或试用方向建议。这里没有个人账号连接，回放用时与模型生成速度无关。也可直接打开 `web/index.html`。
- **Windows 便携包**解压并保留整个 `bin` 文件夹，双击 `bin/Lixu.exe`。如要创建桌面快捷方式，在解压目录执行 `pwsh -NoProfile -File ./install.ps1`。若在更新桌面安装，请先保存并关闭正在使用的 2.x 窗口。

## 从源码运行

需要 Windows x64、.NET Framework 4.8、PowerShell 7、[WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) 和已用 ChatGPT 登录的 [Codex](https://developers.openai.com/codex/)。2.1 实测使用 Codex CLI 0.180.0-alpha.5.1，通过 model/list 取得可用模型。其他客户端版本、账号模型权限可能不同。应用依次查找本机的 Codex 桌面安装与可用的 codex.exe，具体路径规则见 [Codex.cs](Codex.cs)。

```powershell
pwsh -NoProfile -File ./build.ps1
./bin/Lixu.exe
```

构建使用 Windows 64 位 .NET Framework C# 编译器。优先复用本机 WebView2 SDK 1.0.4314.35，缺失时下载固定版本 NuGet 包并校验 SHA-256。源码仓库不含可执行文件、浏览器运行时或第三方二进制依赖。构建时复制 SDK 所需的许可证及声明到输出目录。

如要安装快捷方式，运行 `pwsh -NoProfile -File ./install.ps1`。安装脚本将文件复制到当前用户的 LocalAppData 目录，核查文件散列、登录与隐藏窗口启动结果，再更新「提示词优化器」。若识别到原版快捷方式，会把它备份为 `%LOCALAPPDATA%\Programs\PromptStudio\Lixu-1.lnk`。原 2.0 快捷方式备份为同目录下的 `Lixu-2.0.lnk`。2.1 快捷方式备份为同目录的 `Lixu-2.1.lnk`。首次正常启动 2.2 会尝试复制上一版加密历史一次，之后各版独立保存。

## 日常使用

1. 写下想法或用 Windows 的 Win + H 语音输入。改口、硬性限制和禁止事项可以直接说出来。
2. **快速整理**适合尽量保留原话。**专业优化**将「高级一些」等描述落实成能检查的效果。**深度规划**补全阶段产出、依赖和验收方式。
3. 按 Ctrl + Enter。正文收齐后就能复制，术语与计划仍可继续生成。点「优化解读」看具体改变，点「方向建议」采纳或撤销建议，再继续优化。
4. 编辑正文后用 Ctrl + Shift + C 复制，或用 Ctrl + S 导出纯文本或含解读的 Markdown。导出文件为明文。手动修改请自行导出，历史记录保存的是生成稿。
5. Esc 可停止本轮或退出专注阅读。右上角可切换「浅苔」「松夜」和三档字号。

![松夜主题与优化解读](images/night.png)

[输入界面](images/home-final.png)　·　[流式正文](images/stream.png)　·　[方向建议](images/directions.png)　·　[执行计划](images/plan-1-1.png)　·　[专注阅读](images/focus.png)

## 实现与数据边界

- [Stream.cs](Stream.cs) 用标准输入输出连接本机 [Codex App Server](https://developers.openai.com/codex/app-server/)。窗口启动时预热连接，不启动生成。每轮使用独立临时只读会话，按模式设置推理强度。正文先流式解码，约每 48 毫秒合并刷新，结束时校验最终结构。仅在生成请求发出前的连接准备异常时考虑回到 [Codex 非交互模式](https://developers.openai.com/codex/noninteractive/)。已提交的任务不会在应用层自动再发一次。
- [Host.cs](Host.cs) 只加载内嵌界面资源，校验消息来源，不在本机监听 HTTP 端口。[web](web) 通过原生消息交换文本和操作结果。静态演示不具备桌面消息通道。
- [editor.txt](editor.txt) 描述口述整理、专业表达、更正优先、假设与澄清原则。[response.schema.json](response.schema.json) 定义正文和辅助字段。输入、补充和需要返修的上一稿合计超过 6 万 UTF-16 代码单元会提示缩短，不静默截断。
- 生成时会将本轮材料交给 Codex 服务处理。优化器通过 CLI 检测会话类型并使用当前登录，不读取账号令牌文件。最近 20 次成功结果由 Windows 当前用户的 DPAPI 加密存入 `%LOCALAPPDATA%\PromptStudio\recent-v22.bin`，可在历史面板清空。不要提交密码、密钥或无权分享的资料。
- 静态站点只发布 `web/`。源码包含项目自编样例、基准测试结果和真实软件截图，不含用户会话、个人历史或开发机配置。

## 1.x 与 2.0 的历史实测

以下为 2.0 的对照数据，不代表 2.1 在 XHigh 或图片输入时的速度。

| 6 次提交的中位数 | 1.x | 2.0 |
| --- | ---: | ---: |
| 首次有效正文 | 54.44 秒 | 15.97 秒 |
| 全部结果就绪 | 54.44 秒 | 31.12 秒 |
| 深度规划全部就绪，仅 2 次 | 54.44 秒 | 56.16 秒 |

同机同账号、同一模型、相同输入和对应强度。12 份结果均完整。按样例事后匹配各版覆盖 48/48 项要求，未进行外部盲评。使用原始毫秒数计算，完整结果的精确中位数为 31.115 秒。预热另计，首批为 8.289 秒。先旧后新，各模式只有两个样本，服务负载与网络会波动。深度规划首段更早、完整耗时略长。详见[本地可读的报告](web/performance.html)与[测试说明](validation/README.md)。

## 许可

原创代码、图标和文档采用 [MIT](LICENSE)。WebView2 SDK 及运行时按 Microsoft 原许可使用。Codex 服务及账号依相应服务条款使用。此项目独立开发。
