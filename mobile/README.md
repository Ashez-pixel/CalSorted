# iPhone 上使用 CalSorted

手机显示同一个 Windows 后端的日历，服务端使用桌面端的飞书官方 MCP、改期回读和完成记录。支持北京时间日视图、多日历列、折叠、前后翻日、完成/撤销、移动时段、调整单边起止和跨天改期。手机点卡片改时间，所有日历共用时间轴。Windows 电脑需保持开机、联网。手机端不保存飞书密钥；手机无法访问后端时不排队写入。

## Windows 首次配置

1. 按主 README 完成桌面端飞书授权。安装 Node.js 22+、.NET 9 SDK 和 Tailscale。
2. 在仓库根目录执行 `npm.cmd ci --ignore-scripts` 和 `dotnet publish src/CalSorted.csproj -c Release -o build`。
3. 在 PowerShell 运行 `./mobile/start.ps1`；它只监听本机回环地址，按当前 Tailscale 用户身份限制访问。
4. 在另一窗口运行 `tailscale serve --bg --https=443 http://127.0.0.1:48763`。首次可能需要账号管理员按提示启用 Serve。已有 Serve 配置的电脑请先检查路由冲突。使用终端显示的私有 HTTPS 根地址。
5. 使用已有独立桌面部署时，可在 Windows 启动环境中设置 CALSORTED_READER（已授权官方 MCP 的同协议 reader.cjs）、CALSORTED_HISTORY（现有完成日志）、CALSORTED_LEDGER（已有任务总账）。Daydeck 私有旧版日志还需 CALSORTED_HISTORY_FORMAT=daydeck。默认使用公开版自己的配置。

## 直接安装到主屏幕

iPhone 安装 Tailscale 并登录与 Windows 相同的账号。Safari 打开刚才的 HTTPS 地址，轻点共享、添加到主屏幕，开启“作为网页 App 打开”，点添加。可从主屏幕独立启动。空白或未连接时先检查 Windows 是否在线及 Tailscale 连接。服务不通过 GitHub Pages 传递个人日历。[Apple 安装说明](https://support.apple.com/zh-cn/guide/iphone/iphea86e5236/ios)

## 用 Mac 安装原生 iOS 客户端

可直接下载 [iOS 构建记录](https://github.com/Ashez-pixel/CalSorted/actions/workflows/ios.yml)中最近一次成功构建的 CalSorted-iPhone-Xcode 附件，解压后打开 CalSorted.xcodeproj，跳到第 3 步。也可从仓库源码生成项目。

1. Mac 安装 Xcode，并用 Homebrew 安装 XcodeGen（`brew install xcodegen`）。
2. 在仓库的 ios 目录执行 `xcodegen generate`，然后打开 CalSorted.xcodeproj。
3. 在 Xcode 的 Signing & Capabilities 中选择自己的 Team，填写自己的唯一 Bundle Identifier。连接 iPhone 并按系统提示信任电脑、开启开发者模式。
4. 选中 iPhone 作为运行目标，点击 Run。首次打开 App，输入同一个私有 HTTPS 地址。个人签名的有效期由 Apple 账户类型决定。

原生客户端使用 WKWebView 呈现同一套手机交互，并原生确认改期；两种安装方式共享 Windows 数据。仓库提供源代码，签名由设备所属开发者账号完成。

