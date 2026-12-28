# 第三方组件与来源

| 项目 | 使用范围 | 版本 / 许可 |
|---|---|---|
| ScreenRecorderLib | 原生屏幕、音频捕获和 Media Foundation 编码 | 7.0.1，MIT |
| Microsoft .NET / WPF / Windows Forms | UI、托盘、运行时、基础类库 | .NET 10；微软随运行时提供的许可与第三方声明 |
| Windows 系统 API / Media Foundation | DXGI、WGC、WASAPI、H.264 / AAC | 由 Windows 系统提供，不由本项目重新授权 |
| Microsoft Visual C++ Runtime | ScreenRecorderLib 的运行前提 | 微软许可；本项目不把系统目录里的 DLL 复制出来分发 |

ScreenRecorderLib 的完整 MIT 声明保存在 licenses/ScreenRecorderLib-LICENSE.txt，发布脚本会一起复制。NuGet 包下载地址：https://www.nuget.org/packages/ScreenRecorderLib/7.0.1

自包含便携包包含 .NET 运行时。其 LICENSE.txt / ThirdPartyNotices.txt（或由发布脚本补充的 licenses/dotnet-* 文件）须随包保留，不受本项目 MIT 许可证替代。

TimeGem 是产品参考项目，作者为小唐的 Token（Renly1994），许可证 Apache-2.0。未将其源码、美术、依赖包或可执行文件带入本项目。保留这一来源说明，不应对外称所有底层技术均为自研。

开发验证使用了 imageio-ffmpeg 提供的 FFmpeg 可执行文件，仅作为独立解码检查工具。源码和便携包都不包含、下载或调用 FFmpeg。
