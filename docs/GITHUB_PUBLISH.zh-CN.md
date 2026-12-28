# 把项目作为自己的作品发布到 GitHub

## v1.0.0 正式发布包

本版同时提供两种 Windows x64 便携方式：

- ReplayDock-v1.0.0-win-x64.exe：单文件版，直接双击即可运行，适合网吧临时使用。内置 .NET、WPF 和录制组件，首次启动可能短暂解压运行库；首次运行仍需要正常的 Windows 媒体组件和 VC++ x64 运行库。
- ReplayDock-v1.0.0-win-x64.zip：完整便携包，包含 EXE、运行时、第三方许可、中文说明和校验文件，适合长期放在固定目录。

单文件版不把设置或录像写入 EXE 所在目录；设置在 %LocalAppData%/ReplayDock，录像按设置保存。

## 发布哪些文件

源码仓库使用 ReplayDock 源码目录中的文件，包含 src、tests、docs、scripts、.github、许可证和锁文件。不要把 bin、obj、运行时、测试录像或本机日志传入源码仓库。

单 EXE 和便携版 ZIP 都应放在仓库的 Releases 附件中，和 SHA256SUMS.txt 一起发布。ZIP 包含 EXE、DLL 与 .NET 运行时，不宜直接塞进 Git 源码历史。单 EXE 版便于网吧直接运行，仍需保留 SHA-256。

## 作者和署名

当前原创代码作者字段为 ReplayDock contributors。可以在 LICENSE、NOTICE 和 Directory.Build.props 中将自己的姓名或 GitHub 名加入贡献者署名。保留 ScreenRecorderLib 的版权和完整 MIT 文件，也保留 TimeGem 的产品参考说明。

可以描述为“独立实现的网吧即时回放工具”，不宜声称所有底层录屏、编码算法均由自己发明。使用成熟开源依赖不影响把产品设计、整合、实现和验证作为作品展示。

## 操作步骤

1. 在 GitHub 新建自己的空仓库，名称可用 ReplayDock。
2. 上传完整源码目录的内容，让 README.md 和 src 处于仓库根目录；同时包含 .github 工作流等点开头文件。
3. 提交后查看 Actions 是否成功。CI 会构建普通便携包和单 EXE 包，但不会替你发布公开版本。
4. 创建 v1.0.0 的正式 Release，将单 EXE、便携 ZIP 和 SHA256SUMS.txt 作为附件上传。
5. 发布说明写明 Windows x64、单 EXE 可直接运行、完整 ZIP 需要保留 DLL、VC++ x64 依赖、未签名、游戏未认证等实际条件。
6. 替换 README 中的截图、说明与后续联系方式时，请保持与程序实际行为一致。

本次只生成了正式版本地文件，没有登录 GitHub、创建远程仓库或替用户发布内容。

## 可用的项目简介

回放坞 ReplayDock 是面向网吧上机玩家的 Windows 即时回放原型。使用 C# / WPF 构建界面，ScreenRecorderLib 接入 Windows 捕获和编码组件，在内存中循环保留已编码画面，按全局快捷键保存 MP4。包含停止回录清缓存、视频预览与多选删除、自定义快捷键、麦克风音量和基础降噪、保存限额、自动检查和自包含打包流程。当前已是正式版本号，但游戏兼容性与反作弊白名单尚未认证。单 EXE 解决的是文件携带问题，不等于游戏或网吧策略白名单。
