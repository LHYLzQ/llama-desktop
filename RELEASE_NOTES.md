# Llama Desktop v2.1.0

Windows 桌面版 llama.cpp 客户端：原生界面 + 内嵌定制中文聊天界面，集成模型管理、完整参数面板、环境自检、日志与可读报错。运行时基于 llama.cpp b13171（CUDA 12 + CPU 后端）。

## 下载前请看：该下哪个？

- **第一次使用 / 电脑里没有 llama.cpp** → 下载 `LlamaDesktop-Setup-2.1.0-with-runtime.exe`（内置 CUDA 12 + CPU 运行时，安装即用）
- **已有 llama.cpp 环境** → 下载 `LlamaDesktop-Setup-2.1.0.exe`（轻量版，需在「设置 → 服务与网络 → 运行时目录」指定 llama.cpp 目录）
- **不想安装** → 下载对应的绿色版 zip，解压即用

## 本版亮点

- **两种分发**：
  - 轻量版（默认文件名：`LlamaDesktop-Setup-2.1.0.exe` / `LlamaDesktop-win-x64.zip`，约 13 MB 解压 / 安装包约 6 MB）：不内置运行时，在「设置 → 服务与网络 → 运行时目录」指定自己的 llama.cpp 目录即可，支持 bin 目录、解压根目录、`build\bin\Release` 或 `llama-server.exe` 路径；
  - 完整版（含运行时，文件名带 `-with-runtime`）：内置 llama.cpp b13171 运行时（CUDA 12 + CPU 后端），安装即用。
- **自定义运行时**：环境页显示运行时来源（内置/自定义）与版本，并自动检查启动参数兼容性；路径无效时完整版回退内置运行时，轻量版给出明确引导。
- **界面**：llama 原版黑白灰（mono）风格，跟随系统深色/浅色；左侧导航（对话 / 模型 / 设置 / 环境 / 日志），无顶部状态栏。
- **中英双语与字号**：设置 → 客户端可切换 简体中文 / English，界面字号 12 / 14 / 16 / 18 四档。
- **设置中心**：五个选项卡 + 可折叠分组，含启动命令实时预览、未保存提示、恢复默认、改参数后一键重启服务。
- **模型库**：自动扫描模型目录与子文件夹，识别量化类型与 `mmproj`，支持搜索、多目录、一键加载/切换/停止。
- **环境自检**：运行时版本/关键文件/参数兼容性、UI、WebView2/.NET、CUDA 设备与显存、NVIDIA 驱动、CPU/内存/磁盘、模型目录；可复制诊断信息。
- **可读报错**：模型损坏、显存不足、CUDA/驱动异常、端口占用、参数不支持、缺少运行库、缺少运行时、权限、异常退出码、超时等均有中文结论 + 修复建议 + 原始日志末尾，并支持用 CPU 模式重试。

## 下载

| 文件 | 大小 | 说明 |
|---|---|---|
| `LlamaDesktop-Setup-2.1.0-with-runtime.exe` | 约 682 MB | **完整版安装程序（含运行时，推荐新手）** |
| `LlamaDesktop-win-x64-with-runtime.zip` | 约 745 MB | 完整版绿色包（含运行时，解压即用） |
| `LlamaDesktop-Setup-2.1.0.exe` | 约 6 MB | 轻量版安装程序（默认文件名，需自备 llama.cpp 运行时） |
| `LlamaDesktop-win-x64.zip` | 约 4 MB | 轻量版绿色包（默认文件名） |

安装程序均按当前用户安装，无需管理员权限；完整版与轻量版共享安装目录与卸载项，可互换安装。安装包与绿色包内均附带 `LICENSE` 与 `THIRD-PARTY-NOTICES.txt`。

### 附件校验（SHA-256）

下载后可在命令提示符执行 `certutil -hashfile <文件名> SHA256`，与下列值或附件 `SHA256SUMS.txt` 比对：

| 文件 | SHA-256 |
|---|---|
| `LlamaDesktop-Setup-2.1.0.exe` | `b3ba4a400d2a5efbe92f0afb00bac745a003e91960bccad91d2e27a2a47c377f` |
| `LlamaDesktop-Setup-2.1.0-with-runtime.exe` | `8561a1882a5cba4224feb30f2d57bdecb15498b384eb83bfc37e21a98b3d38b2` |
| `LlamaDesktop-win-x64.zip` | `ce97c35ae73d8166fa818d5e13ffa3d49e320434b3ee4f0bd16cb00fac4a4739` |
| `LlamaDesktop-win-x64-with-runtime.zip` | `d34b0971d9823e4746709eed93f7afa4275c4afa2253a1222f70cf4a0ad9a82c` |

程序未做代码签名，首次运行若触发 SmartScreen 请核对哈希后再选择「更多信息 → 仍要运行」。所有推理均在本机完成，无遥测或联网上报；API Key 通过环境变量 `LLAMA_API_KEY` 传给 llama-server，不出现在进程命令行中。

## 使用

1. 安装或解压后运行 `LlamaDesktop.exe`；
2. 轻量版（默认文件名）：在「设置 → 服务与网络 → 运行时目录」选择 llama.cpp 目录（其中包含 `llama-server.exe`，或其 bin 目录），保存即可；推荐 llama.cpp b13171 或更新版本的官方 Windows 构建；
3. 在「模型」页点「添加模型文件夹…」选择存放 `.gguf` 的目录，或把模型放进 `models\` 后刷新；
4. 在模型卡片点「加载并对话」，首次加载完成后即可开始聊天；
5. 关闭窗口默认最小化到托盘，右键托盘图标可重启/停止服务或退出。

## 系统要求与说明

- Windows 10 1903+ / Windows 11，64 位；.NET Framework 4.8 与 WebView2 Runtime 系统通常已自带。
- 完整版：NVIDIA 显卡可选（有 N 卡并安装较新驱动即自动启用 GPU 加速，CUDA 12 运行库已随包，无需 CUDA Toolkit；没有则自动 CPU 模式）。
- 轻量版：能否 GPU 加速取决于所选的 llama.cpp 构建。
- **模型不内置**，需自备 GGUF 模型文件。
- 程序**未签名**：首次运行若出现 SmartScreen 提示，请点「更多信息 → 仍要运行」。
- 所有推理在本机完成，默认仅监听 `127.0.0.1`。
- 默认配置里的 `D:/models` 只是示例目录，不存在的路径会被自动忽略。

## 致谢

- [llama.cpp](https://github.com/ggml-org/llama.cpp)（MIT）
- Microsoft Edge WebView2

许可证：MIT（见仓库 `LICENSE`）
