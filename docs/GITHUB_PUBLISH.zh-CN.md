# 在 GitHub 网页更新 ReplayDock

## 本次版本：v1.0.1

本版修复旧单 EXE 中录屏组件加载失败的问题，并增加错误弹窗、环境检查和诊断报告。保留现有 GitHub 仓库即可，先更新源码，再创建 v1.0.1 Release。

已在 Windows 11 x64 本机用最终单 EXE 完成自有窗口录制、两次导出、停止清缓存和独立解码检查；反馈问题的 Windows 10 网吧电脑仍需复测。

## 第一步：更新仓库里的源码

1. 解压 ReplayDock-v1.0.1-source.zip，进入其中的 ReplayDock 文件夹。
2. 在 GitHub 仓库主页选择 Code，再选 Add file → Upload files。
3. 将解压后 ReplayDock 文件夹内的全部文件和文件夹拖进上传区域。README.md、Directory.Build.props、src、scripts 等应处于仓库根目录，不要多套一层 ReplayDock 文件夹。
4. 包含 .github、.gitignore 等点开头项目，并保留原目录结构；不要把 src 里的文件拆散到根目录。
5. 提交说明填写“修复单文件便携版录屏组件加载失败，更新至 v1.0.1”，再点 Commit changes。

源码 ZIP 已排除 bin、obj、artifacts、EXE、运行时、测试录像和日志。可直接使用解压后的内容，无需从开发目录挑选文件。上传 ZIP 本身到 Code 页面不会让 GitHub 自动解压展示代码；应先在本机解压。

## 第二步：新建 v1.0.1 发布

1. 等源码提交完成，在仓库右侧点 Releases → Draft a new release。
2. 点 Choose a tag / Select tag，输入 v1.0.1，再选 Create new tag: v1.0.1 on publish。Target 选择刚才提交源码的分支，通常为 main。
3. Release title 填写“ReplayDock v1.0.1｜便携版录屏修复”。
4. 粘贴下面的发布说明。
5. 在下方附件区逐个上传下表 4 个文件，等进度全部完成，再点 Publish release。正式版不用勾选 pre-release；如页面有 Set as the latest release，请勾选。

| 附件 | 用途 |
|---|---|
| ReplayDock-v1.0.1-win-x64.exe | 单文件便携版，用户下载后直接运行 |
| ReplayDock-v1.0.1-win-x64-single-exe.zip | 与上面同一 EXE 的压缩包，适合传给朋友；解压后运行 |
| ReplayDock-v1.0.1-source.zip | 本版本源码备份，供下载研究与构建 |
| SHA256SUMS-v1.0.1.txt | 上面 3 个附件的 SHA-256 校验值 |

EXE 和 ZIP 应上传到 Releases 附件区。发布说明只是文字，不会自动附加文件。

## 可直接粘贴的发布说明

```markdown
## ReplayDock v1.0.1

本次主要修复单文件便携版“界面能打开，点击开始回录却没有开始录制”的问题。

### 修复与改进
- 修复单 EXE 中底层录屏组件加载失败的问题，对外仍只需携带一个 EXE。
- 开始回录失败时弹出具体原因，并在回放台保留错误提示。
- 增加 Windows 版本、VC++ x64 运行库和媒体基础组件检查。
- 支持复制诊断信息，方便反馈不同电脑上的使用问题。
- 麦克风不可用时提供重新选择设备或关闭麦克风后重试的说明。

### 下载方式
- 直接运行：下载 ReplayDock-v1.0.1-win-x64.exe。
- 压缩包：下载 ReplayDock-v1.0.1-win-x64-single-exe.zip，解压后运行 ReplayDock.exe。
- source.zip 是源码，普通用户无需下载。

### 使用提示
适用于 Windows 10 2004（内部版本 19041）及以上的 x64 系统，或 Windows 11 x64。程序自带 .NET 运行时，仍需系统提供正常的 VC++ x64、媒体组件和显卡驱动。

首次运行可能需要短暂解压组件。请先在桌面测试录制和保存；如失败，可点击错误窗口中的“复制诊断信息”，或在使用说明中生成诊断报告。

本版本已在 Windows 11 x64 完成自有窗口录制及视频解码验证。不同网吧、Windows 10 版本和游戏仍需实际测试，不保证所有环境均可使用，也没有获得游戏或反作弊白名单认证。
```

## 处理旧版

可将 v1.0.0 发布说明开头补充为：“旧版单 EXE 存在录屏组件加载问题，请下载最新 v1.0.1。”避免用户继续下载旧单 EXE。已有旧源码、标签和发布历史可以保留。

## 作者和许可

当前原创代码作者字段为 ReplayDock contributors。可在 LICENSE、NOTICE 和 Directory.Build.props 中将自己的姓名或 GitHub 名加入贡献者署名。保留 ScreenRecorderLib 和 .NET 等实际依赖的版权与许可文件。

本指南只描述网页操作。本地生成文件不代表已替用户上传或发布到 GitHub。
