# 架构与源码导览

## 结构

~~~text
src/ReplayDock.App       WPF 界面、托盘、快捷键、录制组件适配
src/ReplayDock.Core      内存队列、ISO BMFF 解析与导出、设置、录像库
tests/ReplayDock.Tests   不依赖第三方测试框架的可执行回归检查
tests/ReplayDock.AppTests WPF 设置、音频选源、快捷键与可选自有色块捕获检查
scripts                 图标生成、自包含发布、源码打包
docs                    用户、优化、测试和发布说明
licenses                第三方完整许可证
~~~

UI 只通过 CaptureService 与录制组件交互。Core 不引用 ScreenRecorderLib 或 WPF，结构性测试可以离开屏幕捕获环境运行。

## 数据路径

~~~text
选定显示器 + 可选默认播放设备 + 可选指定麦克风
  -> ScreenRecorderLib
  -> Windows 捕获 / WASAPI / Media Foundation
  -> H.264 / AAC fragmented MP4
  -> ReplayBuffer 增量拆箱
  -> 每轨已编码样本队列，按时间与负载字节淘汰
  -> 按键时建立 ReplaySnapshot
  -> Mp4Exporter 重建普通 MP4 索引
  -> 随机 .partial 临时文件 -> flush -> 移至最终文件名
  -> ClipLibrary 元数据与列表
~~~

不存在云端、账号服务、自动上传、游戏内 DLL、游戏内存访问、游戏渲染钩子或自定义驱动。UI 和依赖的行为仍应接受正常软件审计；这不是厂商兼容认证。

## 缓存与容器边界

ReplayBuffer 是录制组件的 Stream 输出端。解析 ftyp / moov / moof / mdat，读取轨道、时间基准、样本大小、时长和关键帧标记。支持该组件当前使用的 tfhd / trun / tfdt 形式，缺少 tfdt 时累计每轨时长。

一个完整 box 最多 64 MiB。保留各轨已编码样本；队列按时长和总样本字节双限制淘汰，并将视频起点推进到关键帧。它不是固定容量的整个进程内存池，也没有做安全擦除或防止系统换页。

Media Foundation 在停止时会 seek 回文件头补写字段。这个实时接收器确认这些已写区间的回写，不让它们再次进入增量解析。旧头的最终时长不用于导出；导出自行从快照计算时长。解析失败记录到 Failure，由 UI 请求停止，避免异常穿过原生 IStream 回调。

ReplaySnapshot 在保存方法的第一个 await 之前建立，并引用不可变样本负载。后台录制继续，快照端点保持稳定。导出期间被淘汰的样本仍可能由快照持有，所以保存时内存会有额外峰值。

SdrColorMetadata 仅对当前 1280×720 / 1920×1080 H.264 SDR 样本描述补齐缺失的 nclx (1,1,1,limited)。已有 colr（含 ICC/HDR）或显式 SPS 视频信号声明优先；解析不明、SD 或其他尺寸保持原样。这是本录制管线的标签修补，不是通用色彩转换器，也没有 HDR 色调映射。

Mp4Exporter 复用源 stsd 编码配置，重建 stts / stsc / stsz / stco / stss / ctts，更新 mvhd / tkhd / mdhd 和 edit list，输出 ftyp + moov + mdat。导出从所选区间内的关键帧开始，不重新编码；最大文件受 32 位 chunk offset 限制，不支持超过 4 GiB。

本解析器面向自己的录制管线，未作为安全处理任意外部媒体的公共导入接口。尚未覆盖所有 ISO BMFF 变种、B 帧编码器和多视频轨布局。

## 生命周期与线程

CaptureService 使用 SemaphoreSlim 串行化启动和停止。原生完成事件使用 RunContinuationsAsynchronously，避免在编码器回调里直接处置录制器。缓存访问通过锁保护。

MainWindow 限制同时一次保存，忙碌时禁用相应控件。停止请求在初始化繁忙时排队，不直接丢弃。锁屏、休眠等系统事件通过 Dispatcher 返回 UI 线程。操作异常显示在状态栏，诊断写到本机目录。

设置保存在 %LocalAppData%/ReplayDock/settings.json，先写临时文件再替换。损坏的旧设置保留并使用默认值。已保存 MP4 不会被结束会话自动删除。集中索引写入失败也不否定已成功保存的视频。

## 界面与设置

Preferences 实现属性变更通知，MainWindow 保留独立 Draft，显式提交控件绑定后校验并保存；写盘失败不替换 Active，快捷键变更失败可恢复原键。设置页采用独立滚动区域和固定保存栏。AudioConfiguration 在开始时重新枚举输入，选定设备缺失则拒绝启动，枚举本身不录音。

LiquidGlass 只用 VisualBrush 采样程序内部 AmbientScene；边缘压缩采样与细高光形成玻璃质感，不采样桌面，不增加游戏内浮层，没有持续动画。

## 维护建议

- 更改底层编码参数后，必须重新执行真实捕获、连续保存、停止和独立解码检查。
- 改 MP4 字段时同时检查 track ID、时长、时间戳、音画同步和关键帧起点。
- 不要把日志或捕获视频加入仓库；不要添加自动上传作为默认行为。
- 如果未来引入 TimeGem 的任何源码，应重新审查 Apache-2.0 的许可及修改声明要求，不能沿用“没有复制源码”的描述。

## 1.0.0 音频和录像库

AudioConfiguration 给麦克风 CaptureAudioSource 设置 0–2 倍 Volume，Loopback 不变。MicrophoneGateController 监听选定源 ID 的包峰值，除以上一次实际增益后交给纯 Core MicrophoneNoiseGate 检测，再通过动态选项更新同一麦克风源。没有假装修改只读 PCM 预览字节。回调异常隔离，停止先取消订阅并等待进行中的回调，再处置 Recorder。

ClipMetadataStore 在本机数据目录集中持久化索引，临时写入成功才替换内存状态。ClipLibrary 只发现当前目录 ReplayDock_*.mp4，旧 JSON 的 Path 不作为可信删除路径，导入用实际 MP4 路径和字节数；导入落盘后才清旧 JSON。索引与预览按路径、文件大小、修改时间失效。

ThumbnailService 用 Windows StorageFile 读取真实视频预览和时长，加载进 BitmapImage 后关闭流，缓存 JPEG；WinRT 操作可取消，失败显示占位。用户确认删除后，ClipDeletion 再验证当前文件夹、前缀与扩展名，先关闭对应 PlayerWindow，再调用回收站删除，成功后清资料。不支持跨目录批量删除。

HotkeyBox 只在焦点内处理 WPF 按键事件，不增加全局键盘钩子。全局保存继续用 RegisterHotKey。已有 settings.json 不强行迁移覆盖用户值，恢复默认只替换 Draft，保存后才替换 Active。
