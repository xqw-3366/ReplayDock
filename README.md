# 回放坞 ReplayDock

面向网吧上机玩家的 Windows 即时回放工具。上机时手动开始回录，打出精彩操作后按 **Ctrl + Alt + X**，将最近一段画面保存为 MP4。

**1.0.0 正式版。提供单 EXE 便携版；已完成本机桌面录制验证，尚未获得游戏厂商或反作弊白名单认证。**

![麦克风音量与基础降噪](docs/images/audio.png)

![视频预览与多选删除](docs/images/library.png)

## 开始使用

1. 从本项目的 Releases 下载单 EXE 版，直接双击；或下载完整便携 ZIP 并完整解压。
2. 单 EXE 版直接双击 **ReplayDock.exe**；完整便携 ZIP 请保留同目录的 DLL 和运行时文件。
3. 打开设置，确认显示器、画质、保存目录。返回回放台，点击“开始回录”。
4. 等几秒，按 Ctrl + Alt + X，或点击“保存最近 180 秒”。
5. 在录像库回看，离机前复制走 MP4，再点击“停止回录”。

开始回录之前的内容无法找回。保存从所选区间内第一个关键帧开始，片段可能略短；编码器还没提交的尾部画面也不会保存。实际长度以录像库显示为准。

程序不自动开始录制，不需要账号，不自动上传。设置中可选择登录 Windows 时自动打开主界面；该选项默认关闭，打开主界面也不会自动开始回录。录制对象是一整块显示器，聊天、弹窗及系统播放的声音也可能被录入。首次使用默认开启系统声音与麦克风，开始回录后会录入所选输入及周围声音。可选择耳机麦克风，调节 0%–200% 录制音量，开关基础降噪；两种声音混合到同一音轨。旧配置保持原选择，可点击“恢复默认”再保存应用新默认。

## 功能

- 默认缓存与保存长度均为 180 秒。30 秒至 5 分钟循环缓存；编码样本内存限额 128–1024 MiB。
- 720p30、1080p30、1080p60 预设，H.264 / AAC，硬件编码优先。
- DXGI Desktop Duplication / Windows Graphics Capture 两种桌面捕获方式。
- 彩色玻璃界面、设置悬停说明，固定右下角保存栏。
- 系统声音和麦克风独立开关，支持设备选择、麦克风音量和基础降噪（噪声门）。
- 点击快捷键输入框后直接按自定义组合键，支持 Ctrl / Alt / Shift / Win 搭配字母、数字、功能键等；至少含 Ctrl、Alt 或 Win。冲突不阻止其余设置保存。
- 本地录像库、真实视频预览图、多选删除至回收站、内置回看、定位和复制。预览及索引集中存放，不在录像旁散落 JSON。
- 保存写入临时文件，完成后改名，不覆盖旧片段。
- 为当前 720p / 1080p SDR 管线补齐缺失的 BT.709 标记；保留编码器已有声明，尚无 HDR 色调映射。
- 录像库限额与磁盘空间检查，空间不足时拒绝保存，不删除旧录像。
- 手动结束或达到会话时限后停止并清缓存；响应锁屏、休眠和会话断开事件。
- 录制中关闭窗口可收起到托盘；托盘可保存、返回主界面、停止回录并退出。
- 可选登录 Windows 时自动打开主界面，默认关闭；此选项不会自动开始回录。

画质和帧率是目标配置，不保证繁忙机器达到标称数值。编码缓存上限不等于整个进程的内存上限。系统声音会包含经扬声器播放的语音聊天。

基础降噪在不说话时压低低电平信号，不是 AI 人声分离，不能消除说话期间的键盘声或旁人声。音量超过 100% 可能失真；录制前先试录。

## 环境与兼容

- 目标系统：Windows 10 2004 / 11 x64，有可用的 Direct3D、桌面捕获和 H.264 媒体组件。
- 已验证系统：Windows 11，系统内部版本 22631。本机结果不能代表全部网吧。
- 单 EXE 版和完整便携包都自带 .NET 10 桌面运行时；无需安装 .NET SDK。单 EXE 首次启动会将内置运行库解压到 Windows 临时目录，退出后由系统清理；录制数据仍保存在 %LocalAppData%/ReplayDock 和你选择的录像目录。
- 原生组件需要 Microsoft Visual C++ 2015–2022 x64 运行库。如启动或开始录制时报告缺少组件，请由网吧管理员按[微软说明](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist)安装[官方 x64 运行库](https://aka.ms/vs/17/release/vc_redist.x64.exe)。
- Windows N/KN 的媒体组件缺失、远程桌面、HDR、独占全屏、显卡驱动及多屏切换需要另外测试。

它不注入游戏、不读写游戏内存、不安装驱动。**这些设计不能证明所有游戏允许它运行，也不能承诺不封号。** 进入游戏前查看官方规则；遇到警告、黑屏或拦截就停止使用并反馈。不要关闭反作弊或修改其保护来适配本工具。见[游戏兼容性说明](docs/GAMES_COMPATIBILITY.md)。

## 从源码构建

在 Windows x64 安装 .NET SDK 10.0.405（或 global.json 允许的修订版本）。无需 Visual Studio、Rust 或 FFmpeg。

~~~powershell
dotnet restore src/ReplayDock.App --locked-mode -p:Platform=x64
dotnet build src/ReplayDock.App -c Release -p:Platform=x64 --no-restore
./scripts/Build.ps1
.\scripts\Publish.ps1
~~~

发布脚本输出 artifacts 下的完整便携目录、ZIP 和 SHA-256。C++/CLI 组件采用目录分发，不支持随意把 EXE 单独拷走。构建脚本不会安装系统依赖。

## 文档

- [使用指南](docs/USER_GUIDE.zh-CN.md)
- [优化与取舍报告](docs/OPTIMIZATION_REPORT.zh-CN.md)
- [架构与源码导览](docs/ARCHITECTURE.md)
- [测试记录与未验证范围](docs/TEST_REPORT.md)
- [上传 GitHub 与发布 EXE](docs/GITHUB_PUBLISH.zh-CN.md)
- [第三方声明](THIRD_PARTY_NOTICES.md)

## 来源与许可证

产品思路参考[小唐的 Token（Renly1994）的 TimeGem](https://github.com/Renly1994/TimeGem)，采用独立 C# / WPF 实现，没有复制其源码或美术。TimeGem 本身已具备内存回录、硬件编码和快捷键直存，这些通用能力不是本项目的新发明。

本项目原创部分使用 [MIT](LICENSE)；录制底层依赖 ScreenRecorderLib 7.0.1（MIT）。完整信息见 [NOTICE](NOTICE) 和第三方许可文件。重新发布时请保留这些声明。
