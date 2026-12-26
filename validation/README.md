# 验证与复现

本目录只包含自编公开输入的试验数据。输入定义见上一级 `cases.json`。0 为社团招新网页，1 为设备利用率汇报，3 为科普分镜。2 为缺少必要信息的开放式练习，不纳入固定正文耗时比较。

## 不发生成请求的复核

在仓库根目录运行 `python validation/report.py`（Python 3.10 或更高），从 12 个 JSON 重建 `validation/metrics.csv` 与 `web/performance.html`。脚本不联网。原始数据里保留了本次试验的时间、模型、用量及结构化结果。

```powershell
pwsh -NoProfile -File ./build.ps1 -Bench
./test-bin/LixuCheck.exe --bench
```

第二项由本机 WebView2 离屏渲染，需已登录 Codex 以测试连接。未传样本编号时不发起模型生成。使用内嵌公开样例和单独的测试历史，检查页面、加密历史读写、恢复、深浅配色、建议、专注阅读、复制消息和转义字符逐字解码。复制消息只核对载荷，不改系统剪贴板。

## 2.1 功能验证

默认的 `--bench` 还会检查三种模式的默认强度、合成粘贴与拖放事件、双图预览及移除。以下命令各产生一次真实生成，计入当前登录账号用量。前者将随机编号标牌作为图片输入，验证 XHigh 和编号读回。后者切换到第二个模型并选 Low，验证实际返回。需要首项模型支持 XHigh 和图片、第二项支持 Low。截图位于 bench/runs。

```powershell
./test-bin/LixuCheck.exe --vision-check
./test-bin/LixuCheck.exe --switch-check
```

## 重新测量真实生成

下方指定编号的回归测试沿用 2.0 的模型和强度设置，深度规划在此组测试中指定为 High。完整复现旧版需保留当时的程序和环境。以下两组命令合计会调用 12 次模型，使用本机 ChatGPT 账号用量。请确认具备相应访问权限和额度。单独新建一个空白的项目副本进行测试。运行器跳过已有同名结果，避免意外重复消耗。

```powershell
Push-Location ./validation/legacy
New-Item -ItemType Directory -Force -Path ./bench/runs | Out-Null
pwsh -NoProfile -File ./bench/baseline.ps1
./bench/Base.exe 0-1 1-1 3-1 3-2 1-2 0-2
Pop-Location
pwsh -NoProfile -File ./build.ps1 -Bench
./test-bin/LixuCheck.exe --bench 0-1 1-1 3-1 3-2 1-2 0-2
```

旧版生成到 `validation/legacy/bench/runs`，新版生成到 `bench/runs`。原始对照结果位于 `validation/runs`，上述命令不会覆盖它们。要分析新数据，请在单独的工作副本中替换这 12 份 JSON 并复核报告中的样本日期、批次条件和定性描述。报告针对当前固定数据编写。

## 口径和边界

- 版本号是本应用的相对版本。旧版 WPF 的辅助脚本从快照构建计时副本，显式固定对照模型，逐行观察标准输出事件。前端仍等待进程退出和结果解析，再用离屏位图计时。
- 新版 `Checks.cs` 复用真实生成按钮和消息通道。时间均以毫秒记录。首段为至少 24 个非空白正文字符进入页面并跨过两次动画帧。全部就绪包含最终结构校验、历史写入和界面加载。界面时钟与进程时钟起点相差一次本机消息传递，不能据微小差值判断精确渲染成本。
- 每组使用同样的输入与补充，三种强度保留。先运行旧版，再运行新版。一次独立的开发连通性试跑不计在内。功能测试不计入生成时间。基准后另修正了取消时的编辑图标、登录提示和导出后保存状态，并补充复制载荷与转义测试，未再跑整组模型请求。
- 48 个检查项是每种输入 8 项乘 2 轮。文本规则为事后核对，可读两版原文复核实际含义。测试未独立评估专业水平，不能外推至任意领域。报告中的静态样例回放不参加计时。
