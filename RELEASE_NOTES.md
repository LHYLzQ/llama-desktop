# Llama Desktop v2.2.1

Windows 桌面版 llama.cpp 客户端：原生界面 + 内嵌定制中文聊天界面，集成模型管理、**内置模型下载器**、完整参数面板、环境自检、日志与可读报错。运行时基于 llama.cpp b13171（CUDA 12 + CPU 后端）。

## 下载前请看：该下哪个？

- **第一次使用 / 电脑里没有 llama.cpp** → 下载 `LlamaDesktop-Setup-2.2.1-with-runtime.exe`（内置 CUDA 12 + CPU 运行时，安装即用）
- **已有 llama.cpp 环境** → 下载 `LlamaDesktop-Setup-2.2.1.exe`（轻量版，需在「设置 → 服务与网络 → 运行时目录」指定 llama.cpp 目录）
- **不想安装** → 下载对应的绿色版 zip，解压即用

## v2.2.1 修复

- **修复启动后约 30 秒弹出“操作超时，请重试”并覆盖模型页的问题**：面板页面首次加载完成前发出的初始化请求（读取状态）响应此前会被客户端丢弃，导致前端等待 30 秒超时。现在启动阶段的响应会正常送达，模型页与设置页可立刻显示，不再出现超时横幅。
- 本版本为修复版，功能与 v2.2.0 完全一致；建议所有 v2.2.0 用户升级。

## v2.2.0 新增与改进

- **内置 GGUF 模型下载器**（模型页 →「↓ 下载模型」）
  - **ModelScope（国内直连，推荐）**：内置 Qwen3 0.6B / 1.7B / 4B / 8B / 14B / 30B-A3B / 32B、Qwen2.5-7B 等精选仓库，点击即可列出全部量化文件；也支持粘贴模型页面链接或输入 `组织/模型名`。
  - **hf-mirror（Hugging Face 国内镜像）**：支持关键词搜索、粘贴链接或输入模型 ID，国内一般可直接访问。
  - 自动标注并预选推荐量化 `Q4_K_M`，识别视觉投影 `mmproj` 并提示需与主模型一起下载。
  - **断点续传**（`.part` 临时文件 + HTTP Range），网络中断自动重试 3 次，失败后可手动「重试」从断点继续；取消下载会清理临时文件。
  - 实时进度条、速度、剩余时间；下载前检查磁盘空间；可选择保存到任一模型目录；完成后自动加入模型库。
- **稳定性与合规延续**：升级安装不覆盖用户配置（`data\config.json` 仅在首次安装写入）；API Key 通过环境变量传递；发布包内附 `LICENSE` 与 `THIRD-PARTY-NOTICES.txt`。
- 逻辑测试扩展到 49 项（新增下载地址解析、路径安全、字节格式化等），CI 自动运行。

## v2.1.0 以来的功能（首次使用可看）

- **两种分发**：轻量版（默认文件名 `LlamaDesktop-Setup-2.2.1.exe` / `LlamaDesktop-win-x64.zip`，约 6 MB 安装包，自备 llama.cpp 运行时）；完整版（含运行时，文件名带 `-with-runtime`，内置 llama.cpp b13171，安装即用）。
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
| `LlamaDesktop-Setup-2.2.1-with-runtime.exe` | 约 682 MB | **完整版安装程序（含运行时，推荐新手）** |
| `LlamaDesktop-win-x64-with-runtime.zip` | 约 745 MB | 完整版绿色包（含运行时，解压即用） |
| `LlamaDesktop-Setup-2.2.1.exe` | 约 6 MB | 轻量版安装程序（默认文件名，需自备 llama.cpp 运行时） |
| `LlamaDesktop-win-x64.zip` | 约 4 MB | 轻量版绿色包（默认文件名） |

安装程序均按当前用户安装，无需管理员权限；完整版与轻量版共享安装目录与卸载项，可互换安装。安装包与绿色包内均附带 `LICENSE` 与 `THIRD-PARTY-NOTICES.txt`。**从 v2.1.0 升级安装不会覆盖已有的 `data\config.json` 与模型目录。**

### 附件校验（SHA-256）

下载后可在命令提示符执行 `certutil -hashfile <文件名> SHA256`，与下列值或附件 `SHA256SUMS.txt` 比对：

| 文件 | SHA-256 |
|---|---|
| `LlamaDesktop-Setup-2.2.1.exe` | `f1a2d6465467369dfd643be6a5f7ebc5df945608ca9a763a1ffa85e3bb2fadf5` |
| `LlamaDesktop-Setup-2.2.1-with-runtime.exe` | `af8e4d235e3d19bef6e9d964d1284afa36fe456336da0c37914ff44f946403d9` |
| `LlamaDesktop-win-x64.zip` | `a299cd699b4dab4cb950a6b39e6662856bf86656284e4e14b8b9bfcc00c36eac` |
| `LlamaDesktop-win-x64-with-runtime.zip` | `aa156d1ec8bc43dbb5e8e637ea9c18740cd3e838e9cfa4b4b463daefe914fd46` |

程序未做代码签名，首次运行若触发 SmartScreen 请核对哈希后再选择「更多信息 → 仍要运行」。所有推理均在本机完成，无遥测或联网上报；API Key 通过环境变量 `LLAMA_API_KEY` 传给 llama-server，不出现在进程命令行中。仅在用户主动使用模型下载器时才访问 modelscope.cn 或 hf-mirror.com 及其 CDN。

## 使用

1. 安装或解压后运行 `LlamaDesktop.exe`；
2. 轻量版（默认文件名）：在「设置 → 服务与网络 → 运行时目录」选择 llama.cpp 目录（其中包含 `llama-server.exe`，或其 bin 目录），保存即可；推荐 llama.cpp b13171 或更新版本的官方 Windows 构建；
3. 在「模型」页点「↓ 下载模型」从 ModelScope / hf-mirror 下载一个模型（推荐 Qwen3-8B-GGUF 的 Q4_K_M；低配可选 Qwen3-4B 或 1.7B）；也可以手动添加已有模型文件夹；
4. 在模型卡片点「加载并对话」，首次加载完成后即可开始聊天；
5. 关闭窗口默认最小化到托盘，右键托盘图标可重启/停止服务或退出。

## 系统要求与说明

- Windows 10 1903+ / Windows 11，64 位；.NET Framework 4.8 与 WebView2 Runtime 系统通常已自带。
- 完整版：NVIDIA 显卡可选（有 N 卡并安装较新驱动即自动启用 GPU 加速，CUDA 12 运行库已随包，无需 CUDA Toolkit；没有则自动 CPU 模式）。
- 轻量版：能否 GPU 加速取决于所选的 llama.cpp 构建。
- **模型不内置**，通过内置下载器或自行准备 GGUF 模型文件。
- 程序**未签名**：首次运行若出现 SmartScreen 提示，请点「更多信息 → 仍要运行」。
- 默认配置里的 `D:/models` 只是示例目录，不存在的路径会被自动忽略。

## 致谢

- [llama.cpp](https://github.com/ggml-org/llama.cpp)（MIT）
- Microsoft Edge WebView2
- 模型下载源：[ModelScope](https://modelscope.cn)、[hf-mirror](https://hf-mirror.com)（Hugging Face 镜像）

许可证：MIT（见仓库 `LICENSE`）
