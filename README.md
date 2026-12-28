# 声令桌面 · ShengLing Desktop

用中文语音或文字操作 **Windows 和 macOS**。你可以先问“这个窗口的搜索框在哪里？”，让助手看图给出建议，再决定是否允许它点击或输入。

两个版本都支持 DeepSeek、OpenAI API、DeepSeek 语音转写和小米 MiMo，也都可以只用键盘。使用 DeepSeek 时，一把 API Key 就能同时用于看图和语音转写。

## 选择版本

| | Windows 版 | macOS 预览版 |
|---|---|---|
| 系统 | Windows 10 2004 及以上、Windows 11，x64 | macOS 14 Sonoma 及以上，Apple 芯片和 Intel 通用 |
| 获取 | [下载 Windows v0.4.3 ZIP](https://github.com/ACDM27/ShengLing/releases/download/v0.4.3/ShengLing-Desktop-0.4.3-win-x64.zip) · [更新说明](https://github.com/ACDM27/ShengLing/releases/tag/v0.4.3) · [使用说明](app/使用说明.txt) | [下载预览构建](https://github.com/ACDM27/ShengLing/actions/runs/52055737068/artifacts/17953164957) · [源码与构建说明](https://github.com/ACDM27/ShengLing/tree/macos/preview/macOS) |
| 连接模型 | DeepSeek API、ChatGPT 订阅、OpenAI API | DeepSeek API、OpenAI API，暂不支持 ChatGPT 订阅登录 |
| 唤起 | 默认右 Alt 开始，空格提交，可自定义 | Control + Option + 空格 |
| 停止任务 | 连按两次 Esc | Control + Option + Esc |
| 实际操作 | 发送、删除等敏感操作前请求确认 | 仅操作主屏幕，每次鼠标或键盘操作前都要确认 |

**Mac 下载说明**　预览包托管在 [GitHub Actions](https://github.com/ACDM27/ShengLing/actions/runs/52055737068)，需登录 GitHub 下载。该构建保留至 2027 年 1 月 3 日 04:18 UTC，过期后可从预览分支自行构建。Releases 目前仅提供 Windows 版。

## 快速开始

### Windows

1. 从托盘退出旧版，完整解压 Windows ZIP。保留 `engine` 文件夹，双击 **声令桌面.exe**。此版本未签名。
2. 在「操作模型」中连接模型，在「语音与输入」中选择转写服务或键盘输入。首次使用建议在「执行权限」中选择「演练模式」，然后保存。
3. 轻按右 Alt，说“指出任务栏在哪里”，按空格提交。按 Esc 取消输入，连按两次 Esc 停止任务。需要实际点击、输入时，再切换到「实际操作」。

#### 悬浮条

紧凑悬浮条闲置约 4 秒会收至屏幕顶部。鼠标移入蓝色短条即可唤出，移开约 2 秒后收回。右键托盘图标可关闭「空闲时自动收至顶部」。录音和等待确认时，悬浮条会保持可见。

| 说话时查看音量和时长 | 发送前核对收件人和正文 |
| :---: | :---: |
| ![Windows 录音悬浮条](docs/windows-listening.png) | ![Windows 发送确认卡片，使用示例消息](docs/windows-confirm.png) |

#### 模型与快捷键

展开悬浮条，点齿轮进入设置。操作模型负责理解屏幕和执行指令，语音服务负责把录音转为文字，两者可分别选择。

![Windows 操作模型设置](docs/setup.png)

在「快捷键」中点击按键框，按下单键或组合键，保存后生效。可选择分键提交、按住说话或同键启停。设置会检查重复键和部分系统占用，也可一键恢复默认配置。

![Windows 快捷键与三种录音方式](docs/windows-hotkeys.png)

### macOS

1. 解压下载的构建包，打开其中的 DMG，将 **声令桌面** 拖入「应用程序」。预览版使用临时签名，未经 Apple 开发者签名和公证，首次打开可能受到系统限制。
2. 填写 API Key，点「验证并同步模型」，选择支持图片的模型和输入方式。先保留默认演练模式。
3. 在「系统设置 → 隐私与安全性」允许屏幕录制。语音输入需要麦克风权限，实际操作还需要辅助功能权限。
4. 把目标窗口放在主屏幕，按 Control + Option + 空格，或通过菜单栏的波形图标唤起助手。

![macOS 模型与输入设置](docs/macos-setup.png)

## 使用前请注意

演练和实际操作都会把指令和截图发送给所选模型服务。使用语音时，录音也会发送给所选转写服务，可能产生 API 费用。请先关闭敏感窗口，发送消息或付款前仔细核对对象和内容。

## 开发与构建

### Windows · main 分支

在 Windows x64 克隆本仓库，双击 build.cmd，用本机 .NET Framework 4.8 编译器生成 app/声令桌面.exe。分发时压缩整个 app 文件夹。运行前请先退出已经打开的同名程序。

- `src/Setup.cs` 和 `src/KeyPage.cs` 实现设置窗口，`src/Island.cs` 和 `src/Docking.cs` 负责悬浮条与自动吸顶。
- src/Profile.cs 实现 DPAPI 本地保护、子进程参数和模型发现。密钥不写入命令行或 TOML。
- src/SpeechService.cs 实现 DeepSeek 语音识别与语音服务选择。
- src/Voice.cs 实现 MiMo、录音、文字输入、浮窗确认和任务切换。`src/Alt.cs` 和 `src/Shortcut.cs` 负责全局快捷键，`src/Controls.cs` 负责收音设置和异常详情。
- Windows 版可轻按并松开右 Alt 开始录音，空格结束并提交。右键托盘可更换收音键或开启「仅手动收音」。录音上限 45 秒。系统标记为软件模拟的右 Alt 会被忽略，键盘映射工具用户可以从托盘启动。
- 仅手动录音时，12 字以内的短指令预览 1 秒。长句自动延长，Esc 可取消。转写、核对及模型响应是三个独立阶段。可从托盘查看最近一次指令和异常详情。
- 在 Windows 上运行 `./test.ps1` 编译并执行本地回归测试。测试不会调用语音或桌面模型服务。
- app/engine 包含上游 Windows x64 二进制、模板、提示词与原始许可证。这里提供增强版前端的完整源码。上游引擎源码见 https://github.com/Lenfaa/sayhand/tree/v0.1.0 ，对应提交 b3b1a5b40f056e06873fd52cc32d33f66c32c4c8。
- 引擎参数由模板生成。如需定制系统提示词请编辑 app/engine/prompts 中的模板，用户本地副本会在启动时刷新。

### macOS · macos/preview 分支

Mac 版是独立的 Swift 客户端。切换到 [macos/preview](https://github.com/ACDM27/ShengLing/tree/macos/preview) 分支，在装有 Xcode 的 Mac 上从仓库根目录运行 `bash macOS/build.sh`，即可在 `macOS/dist` 中获取通用 DMG、ZIP 和 SHA-256 校验文件。

[构建检查](https://github.com/ACDM27/ShengLing/actions/runs/52055737068)已覆盖双架构编译、设置界面渲染、坐标换算和磁盘映像校验。麦克风授权及跨应用操作仍需在真实 Mac 上验证。

请勿提交 API Key、profile.bin、.env、聊天记录或录音。

## 第三方许可

Windows 版使用 Lenfaa 的 Sayhand v0.1.0 引擎。参见 [引擎 MIT 许可](app/engine/LICENSE) 和 [第三方许可](app/engine/THIRD-PARTY-LICENSES.txt)。
