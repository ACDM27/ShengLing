# 声令桌面 · ShengLing Desktop

用中文语音或键盘指令操作 Windows 桌面。轻按 **右 Alt**，说出想做的事。可先在演练模式预览操作，再决定是否允许助手控制鼠标和键盘。

[下载 Windows x64 版](https://github.com/ACDM27/ShengLing-Desktop/releases/latest) · [使用说明](app/使用说明.txt) · [上游引擎](https://github.com/Lenfaa/sayhand)

![首次设置向导](docs/setup.png)

## 快速开始

1. 从 Releases 下载 Windows 压缩包，完整解压并保留 engine 文件夹，双击 **声令桌面.exe**。
2. 选择 DeepSeek、ChatGPT 订阅或 OpenAI API。使用 DeepSeek 时，粘贴自己的 API Key 即可同步支持截图的模型。
3. 选择 DeepSeek 语音、小米 MiMo 或键盘。使用 DeepSeek 模型时可复用同一把密钥进行语音转写。
4. 先试试“指出任务栏在哪里”。需要实际操作时，右键系统托盘图标，进入「账号与设置」切换模式。

**连按两次 Esc 可停止任务。** 发送消息、付款等操作请仔细核对确认框。演练和实际操作都会将截图和指令发给所选模型服务，语音会发送到所选转写服务，可能产生费用。请先关闭敏感窗口。

## 开发与构建

在 Windows x64 克隆本仓库，双击 build.cmd，用本机 .NET Framework 4.8 编译器生成 app/声令桌面.exe。分发时压缩整个 app 文件夹。运行前请先退出已经打开的同名程序。

- src/Setup.cs 实现首次启动向导、试音、授权入口和模式选择。
- src/Profile.cs 实现 DPAPI 本地保护、子进程参数和模型发现。密钥不写入命令行或 TOML。
- src/SpeechService.cs 实现 DeepSeek 语音识别与语音服务选择。
- src/Voice.cs 实现 MiMo、录音、右 Alt、文字输入、浮窗确认和任务切换。
- app/engine 包含上游 Windows x64 二进制、模板、提示词与原始许可证。这里提供增强版前端的完整源码。上游引擎源码见 https://github.com/Lenfaa/sayhand/tree/v0.1.0 ，对应提交 b3b1a5b40f056e06873fd52cc32d33f66c32c4c8。
- 引擎参数由模板生成。如需定制系统提示词请编辑 app/engine/prompts 中的模板，用户本地副本会在启动时刷新。

手工验收建议：首次打开、无效密钥、已有订阅同步、仅键盘演练、试音取消、实际操作确认、双 Esc 停止、退出后重开。API 实测需自行提供对应服务的可用凭据。不要提交 profile.bin、.env、聊天记录、录音或个人凭据。



## 第三方许可

本项目使用 Lenfaa 的 Sayhand v0.1.0 引擎。参见 [引擎 MIT 许可](app/engine/LICENSE) 和 [第三方许可](app/engine/THIRD-PARTY-LICENSES.txt)。
