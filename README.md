# CalSorted

**把今天摊开看。** 一款面向 Windows 的飞书多日历桌面挂件。每本日历占一列，所有列共用一条时间轴。默认只显示今天，也可以手动翻到其他日期。

<img src="docs/calsorted.png" width="390" alt="CalSorted 离线演示，三列展开、三列折叠，绿色勾表示已完成，橙点表示未完成" />

图中均为虚构数据。使用北京时间。首次接入真实日历需要创建并发布自己的飞书企业自建应用。只有选择 AI 排期才需要登录 Codex。

## Windows 下载

[下载 CalSorted v0.2.0 预编译包（Windows x64）](https://github.com/Ashez-pixel/CalSorted/releases/download/v0.2.0/CalSorted-v0.2.0-win-x64.zip)。安装 [.NET 9 桌面运行时](https://dotnet.microsoft.com/download/dotnet/9.0)，解压到可写目录。双击 **demo.cmd** 可离线试用。接入飞书需要 Node.js 22 或 24 和 npm，双击 **start.cmd** 首次启动会下载依赖。预编译包无需 .NET SDK，未做代码签名。

## 清理积压与调整时间

点左下角「清理积压」或按 Ctrl + R，查看过去 35 天至今已结束、尚未确认的日程。左滑或按 ← 选「已完成」，右滑或按 → 留待重排。Ctrl + Z 撤销上一张。选择会暂存在本机，最后保存才记录完成。

- **手动安排**可以逐条设置日期和开始时间，不用 Codex。
- **用 AI 排期**会检查额度和未来两周的空档。小窗自动收起，点深色模式旁的圆环查看当前步骤。点小窗的叉或按 Esc 只收起正在运行的任务。完成后显示绿色勾，主窗口可用时会自动展开方案。错误显示感叹号，可重试或改为手动安排。
- **改时间**保留原时长。过期、跨天、周日工作安排以及与其他日程间隔不足 10 分钟的时段不会通过。生活日程可以排在周日。只读、重复、全天、跨天或标题不可见的日程不支持批量改期。
- **确认并同步飞书**只移动勾选的日程。每项写入前重新查询原日程和目标日，写后回读，遇到其他参与者、冲突或日历不完整时跳过。取消勾选可留到下次。方案保存在当前进程，完全退出后需重新排期。

<img src="docs/review.png" width="330" alt="确认安排列表，支持逐条勾选和改时间" /> <img src="docs/edit.png" width="330" alt="调整日期与开始时间，自动计算结束时间" />

## iPhone 版

支持主屏幕 Web App 和可自行签名的 iOS 客户端，两者都连接个人 Windows 后端。[手机安装和连接说明](mobile/README.md)

## 从源码运行

1. 在 Windows 上安装 [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)，选择 SDK 安装包。
2. [下载源码 ZIP](https://github.com/Ashez-pixel/CalSorted/archive/refs/heads/main.zip)，完整解压到本机可写目录。
3. 双击 **demo.cmd**。首次运行会在本机编译。离线模式不访问飞书，也不用安装 Node.js。

演示时钟固定在周三 11:20。试试把「打磨交互原型」往右拖，确认改期后会跳到周四。点右下角「演示数据」可复原。

## 连上自己的飞书

1. 再安装 [Node.js](https://nodejs.org/) 22 或 24，保留 npm。重新打开解压目录，双击 **start.cmd**。首次会从 npm 安装锁定版本的依赖并编译程序。后续可直接打开 `build\CalSorted.exe`，请保留上一级的 `node_modules`。
2. 首次启动会出现「连接你的飞书日历」。在[飞书开放平台](https://open.feishu.cn/app)使用组织账号创建企业自建应用。在「安全设置」中添加重定向 URL `http://localhost:3000/callback`。
3. 在「权限管理」里申请用户身份权限 `offline_access`、`calendar:calendar:read`、`calendar:calendar`，分别用于持续访问、读取和改期。按组织要求完成审批，创建并发布应用版本，确保本人在可用范围内。
4. 从「凭证与基础信息」复制 App ID 和 App Secret，只填写到本机连接窗口。点击「打开浏览器授权」，在同一台电脑上选择有权限的飞书组织账号。授权后回到挂件，等日历读取完成。建议先用测试日历验证。
5. 之后在右上角「设置」中可以重新授权，凭证没变时两项留空。若看不到日历，请核对账号、权限、发布版本和日历是否隐藏。若浏览器无法连接，请检查本机 3000 端口是否被占用，然后在窗口重试。授权链接会过期。

接入使用[飞书官方 MCP](https://github.com/larksuite/lark-openapi-mcp)和本机标准输入输出。连接窗口启动短时本机授权回调。正常刷新不弹授权页。此项目是独立开发的客户端，与飞书官方无隶属关系。

## 怎么用

| 操作 | 效果 |
| --- | --- |
| 点列名、拖列头 | 折叠或展开、调整顺序。折叠保留前两个字，悬停查看详情 |
| 看列头数字 | 绿勾为已完成，橙点为未完成。时间已过仍要本人确认 |
| 右键卡片 | 标记或撤销完成。折叠后也可操作 |
| 上下拖动卡片或上下边缘 | 平移时间或单独调整起止。默认 5 分钟，按住 Shift 精调到 1 分钟，Esc 取消拖动 |
| 左右拖动卡片中部 | 预选前一天或后一天。也可右键移到明天、选择日期，或点击卡片更改日期 |
| Ctrl + 滚轮、Shift + 滚轮 | 缩放时间轴、横向滚动 |
| Home、左右方向键、F5 | 回到现在、切换日期、刷新 |
| Ctrl + D、Ctrl + P | 深浅模式、窗口置顶 |

- 约每 25 秒刷新一次。可在设置中隐藏空列或按关键词分栏。本地分栏不会改写飞书日历。
- 完成状态保存在本机，其他飞书参与者不会看到勾选。**时间调整会写回飞书原日程**，会影响其他参与者的日期和时间。只支持本人有权编辑且由该日历组织的单次、非全天、原本不跨日的日程。创建、删除和重复日程请在飞书中操作。
- 跨天保留原日历、开始时刻和时长，确认后检查目标日可见日历的定时日程。重叠、部分日历未读全或可能有其他参与者时会再次提醒。冲突检查无法覆盖不可见日历或并发修改。写入前核对原始时间和标题，写入后回读。遇到结果不明请先在飞书核对，不要连续重试。

## 数据和隐私

- 只有主动选择「用 AI 排期」才会调用本机 Codex 客户端（Windows 桌面版，需支持 6.1 Sol）。待重排标题、日历名称、原时段、工作或生活分类、最近 35 天按时段汇总的完成情况和未来两周忙闲时段会发送给模型并消耗额度。请先确认有权处理这些信息。无需 AI 时选「手动安排」。
- 清理选择保存在本机的 `review.json`。AI 只提出时间建议，启动排期不会写回飞书。

- 应用凭证与 OAuth 数据由 Windows 当前用户的 DPAPI 加密，位于 `%LOCALAPPDATA%\CalSorted`。本地偏好、状态以及 `history.md` 中的完成和改期记录为明文，可能含标题、时间和日历名称。不要公开该目录、授权链接、日志或任何密钥。
- 同一 Windows 用户共享一个本地档案。换账号前可先关闭软件，备份并移走该目录。要撤销权限，请在飞书管理已授权应用。删除本机档案会失去本地完成记录。
- 本仓库不含个人授权、实际日程、微信入口或云端服务。可选的本机命令接口供自己的自动化工具调用。查询会输出日程内容，请不要将结果发到公开日志。

## 本机开发与验证

在仓库根目录用 PowerShell 执行。测试仅使用虚构数据和临时目录。

```powershell
npm.cmd ci --ignore-scripts
npm.cmd test
dotnet publish src/CalSorted.csproj -c Release -o build
dotnet build/CalSorted.dll --test
dotnet build/CalSorted.dll --review-ui-test
dotnet build/CalSorted.dll --demo
```

`--preview` 会在当前工作目录写入虚构日程截图 `calsorted.png`。日历连接和改期在 `src/reader.cjs`，本机授权在 `src/Connection.cs` 与 `src/login.cjs`。存储适配依赖锁定版本的 MCP 内部模块，升级时需复测授权、刷新和改期。

已授权后，用 `dotnet build/CalSorted.dll sync list YYYY-MM-DD` 查询指定日期。取返回的 ref，再用 `sync done YYYY-MM-DD ref` 标为完成或 `sync open YYYY-MM-DD ref` 撤销。工具会重新查询，拒绝已失效的引用。

## 许可

[MIT](LICENSE) · Copyright © 2026 Ashez-pixel
