# Llama 桌面客户端（Llama Desktop）

[![Release](https://img.shields.io/github/v/release/LHYLzQ/llama-desktop?style=flat-square&label=release)](https://github.com/LHYLzQ/llama-desktop/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-lightgrey?style=flat-square)](#)
[![CI](https://github.com/LHYLzQ/llama-desktop/actions/workflows/ci.yml/badge.svg)](https://github.com/LHYLzQ/llama-desktop/actions/workflows/ci.yml)

把 llama.cpp 打包成一个开箱即用的 Windows 桌面客户端：原生侧边导航 + 内嵌的定制版中文 llama.cpp 聊天界面，模型管理、启动参数、环境自检与日志全部集成在界面里。

> 当前版本 **v2.2.1**，运行时基于 llama.cpp b13171（CUDA 12 + CPU 后端）。支持**轻量版**（自备 llama.cpp 运行时）与**完整版（含运行时）**两种分发；**内置 GGUF 模型下载器**（ModelScope 国内直连 + hf-mirror 镜像，断点续传）；界面支持简体中文 / English 与四档字号。

## 下载

> **该下哪个？**
>
> - **第一次使用 / 电脑里没有 llama.cpp**：下载 **[LlamaDesktop-Setup-2.2.1-with-runtime.exe](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-Setup-2.2.1-with-runtime.exe)**（约 682 MB，内置 CUDA 12 + CPU 运行时，安装即用）
> - **已有 llama.cpp 环境**：下载 **[LlamaDesktop-Setup-2.2.1.exe](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-Setup-2.2.1.exe)**（约 6 MB，轻量版，需在设置里指定 llama.cpp 目录）
> - **不想安装**：下载绿色包 [LlamaDesktop-win-x64-with-runtime.zip](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-win-x64-with-runtime.zip)（完整版）或 [LlamaDesktop-win-x64.zip](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-win-x64.zip)（轻量版），解压即用
>
> 版本与更新记录见 [Releases](https://github.com/LHYLzQ/llama-desktop/releases)。每个 Release 附带 `SHA256SUMS.txt`，可用来校验附件完整性（见 [FAQ](#常见问题faq)）；程序未签名，首次运行可能触发 SmartScreen。

<p align="center">
  <img src="docs/screenshots/chat.png" width="49%" alt="对话界面" />
  <img src="docs/screenshots/models.png" width="49%" alt="模型库" />
  <br />
  <img src="docs/screenshots/settings.png" width="49%" alt="设置中心（运行时目录）" />
  <img src="docs/screenshots/env.png" width="49%" alt="环境自检" />
  <br />
  <img src="docs/screenshots/download.png" width="49%" alt="模型下载器（ModelScope / hf-mirror）" />
</p>

## 功能

- **对话**：内嵌定制版 llama.cpp 中文界面（独立于客户端更新）；空闲引导页、加载进度（可取消）、可读错误页（原因归类 + 修复建议 + 原始日志）。
- **模型库**：自动扫描模型目录与子文件夹，识别量化类型（Q4_K_M 等）与同目录视觉投影 `mmproj`，支持搜索、多目录管理、一键加载/切换/停止、打开所在文件夹。
- **模型下载器**（v2.2.0 新增）：在客户端内直接下载 GGUF —— **ModelScope（国内直连，内置 Qwen3 0.6B–32B 等精选仓库）** 与 **hf-mirror（Hugging Face 国内镜像，支持搜索）** 两种来源；自动列出各量化版本及大小并推荐 `Q4_K_M`、识别 `mmproj`；支持**断点续传**（网络中断后重试从断点继续）、进度/速度/剩余时间显示、取消清理、磁盘空间预检；完成后自动加入模型库。
- **设置**（选项卡 + 可折叠分组）：
  - 模型与推理：上下文、GPU 层数、并行槽位、Flash Attention、思考模式/预算、Jinja、自动 mmproj、提示词缓存
  - 采样参数：温度、Top-P/Top-K/Min-P、重复/存在/频率惩罚、随机种子、最大生成长度
  - 性能与显存：线程/批线程、批大小、KV 缓存类型（K/V）、KV 卸载、加载模式、显存自动适配（`--fit`）
  - 服务与网络：端口、局域网访问、API Key、日志详细度、**运行时目录（自定义 llama.cpp 路径）**、额外启动参数
  - 客户端：**界面语言（简体中文 / English）**、**界面字号（12 / 14 / 16 / 18px）**、启动自动加载、关闭到托盘、开机自启
  - 实时「启动命令预览」，保存后若需重启会提示并可一键重启服务
- **环境自检**：llama.cpp 版本与关键文件、运行时来源（内置/自定义）、**启动参数兼容性检查**、定制 UI 版本、.NET / WebView2、CUDA 设备与可用显存、NVIDIA 驱动、CPU / 内存 / 磁盘、模型目录；支持重新检测与复制诊断信息。
- **日志**：在线查看客户端与模型服务日志，自动刷新。
- **无遥测**：只有在你点击「查看文件 / 搜索 / 下载模型」时才会访问 modelscope.cn 或 hf-mirror.com 及其 CDN。
- **原生外壳**：左侧导航栏（llama 闪电 logo）、运行状态、系统托盘、单实例、关闭到托盘、Job Object 防止服务残留；深色/浅色跟随系统，与面板黑白灰风格一致。

## 两个版本

| | 轻量版（默认文件名） | 完整版（含运行时） |
|---|---|---|
| 安装程序 | [`LlamaDesktop-Setup-2.2.1.exe`](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-Setup-2.2.1.exe)（约 6 MB） | [`LlamaDesktop-Setup-2.2.1-with-runtime.exe`](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-Setup-2.2.1-with-runtime.exe)（约 682 MB） |
| 绿色包 | [`LlamaDesktop-win-x64.zip`](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-win-x64.zip)（约 4 MB，解压约 13 MB） | [`LlamaDesktop-win-x64-with-runtime.zip`](https://github.com/LHYLzQ/llama-desktop/releases/latest/download/LlamaDesktop-win-x64-with-runtime.zip)（约 745 MB，解压约 1.4 GB） |
| llama.cpp 运行时 | 不内置，需自行指定 | 内置 b13171（CUDA 12 + CPU 后端） |
| 聊天界面与面板 | 自带 | 自带 |
| 适用用户 | 已有 llama.cpp、想用最新版或其它后端 | 新手、想开箱即用 |

两者共用同一安装目录和卸载项，可互换安装；聊天界面（`runtime\ui`）两份都自带。

## 快速开始

1. 安装或解压后运行 `LlamaDesktop.exe`（完整版已可直接使用；轻量版先看下一节配置运行时）；
2. 在「模型」页点「↓ 下载模型」从 ModelScope / hf-mirror 直接下载（推荐新手），或点「添加模型文件夹…」选择已有 `.gguf` 目录；
3. 在模型卡片点「加载并对话」，首次加载完成后即可开始聊天；
4. 关闭窗口默认最小化到托盘，托盘右键「退出」真正退出并释放显存。

系统要求：Windows 10 1903+ / Windows 11 x64；NVIDIA 显卡（可选，更新驱动即可，无需 CUDA Toolkit）；模型自备。

## 轻量版 / 自定义运行时

轻量版首次启动时「模型」页顶部会提示未找到运行时，点击「去设置运行时」→「设置 → 服务与网络 → 运行时目录」→「浏览…」选择 llama.cpp 目录即可。支持以下写法（自动识别）：

- llama.cpp 的 `bin` 目录（直接包含 `llama-server.exe`）；
- llama.cpp 解压后的根目录（自动查找其 `bin`）；
- 源码构建目录（自动查找 `build\bin\Release` 或 `Debug`）；
- 也可以直接填写/选择 `llama-server.exe` 路径。

行为与提示：

- 运行时目录留空 = 使用内置运行时；完整版留空即用内置 b13171，轻量版留空则提示缺少运行时；
- 配置的路径无效时：完整版自动回退内置运行时并在环境页给出警告；轻量版在错误页/环境页提示「自定义运行时路径无效」；
- 环境页会显示运行时来源（内置/自定义）、版本、路径，并运行「运行时兼容性」检查；
- 自定义运行时建议使用 **llama.cpp b13171 或更新版本** 的官方 Windows 构建（CUDA 12 / CPU）。客户端会读取 `llama-server.exe --help`，若缺少 `-fa`、`--jinja`、`--fit`、`--reasoning-budget`、`--no-cache-prompt`、`--parallel`、`-ctk/-ctv`、`--no-kv-offload`、`-lm` 等参数会给出警告；
- 官方构建的 DLL 组成可能与内置版不同（不一定有 `llama-server-impl.dll`、`llama-common.dll` 等），客户端只用 `llama-server.exe --version` 是否成功来判断可用性，不再逐项要求内置版 DLL 列表。

## 常见问题（FAQ）

**模型从哪里下载？**
从 v2.2.0 起客户端内置了下载器：在「模型」页点「↓ 下载模型」，首选 **ModelScope（国内推荐）** 点选推荐仓库（Qwen3 0.6B / 1.7B / 4B / 8B / 14B / 30B-A3B / 32B、Qwen2.5-7B 等），或切换到 **HF 镜像（hf-mirror）** 搜索；选中量化文件（默认推荐 `Q4_K_M`）后「开始下载」即可，下载完成自动出现在模型库。也支持手动粘贴模型链接 / 输入 `组织/模型名`。

也可以手动到 [ModelScope](https://modelscope.cn) 或 [Hugging Face](https://huggingface.co/models?library=gguf) 搜索 `GGUF` 并下载单个 `.gguf` 放进 `models\` 或任意目录后添加文件夹。视觉（VL）模型需要主模型与同目录的 `mmproj` 文件，客户端会自动识别，下载器也允许分别下载两个文件。

**需要多大显存 / 内存？**
参考：4B 级 `Q4_K_M` 约 3–4 GB 显存（8K 上下文），9B 级 `Q4_K_M` 约 6–7 GB 显存（16K 上下文）。KV 缓存随上下文增长；显存不足时调小「上下文长度」「GPU 层数」，或把 KV 缓存类型 K/V 改为 `q8_0`。没有 NVIDIA 显卡时自动使用 CPU 模式（较慢但可用）。

**提示"未知发布者 / Windows 已保护你的电脑"？**
程序未做代码签名，首次运行可能触发 SmartScreen：点「更多信息」→「仍要运行」即可。

**需要安装什么依赖？**
Windows 10 1903+ / Windows 11 64 位即可。.NET Framework 4.8 与 WebView2 Runtime 一般系统自带；完整版已携带 VC++ 运行库与 CUDA 12 运行库，无需安装 CUDA Toolkit。

**端口 8080 被占用怎么办？**
客户端会自动顺延到下一个空闲端口（实际地址见聊天页/环境/日志），也可以在「设置 → 服务与网络 → 端口」修改。

**模型和聊天记录存在哪？**
模型留在你自己指定的目录，不会被复制；聊天记录保存在 WebView2 本地存储（`data\webview2`），配置在 `data\config.json`，日志在 `data\logs\`。

**如何校验下载的文件是否完整？**
每个 Release 附有 `SHA256SUMS.txt`。在 Windows 命令提示符里执行 `certutil -hashfile 文件名 SHA256`，与 `SHA256SUMS.txt` 中对应行（以及本页 Release 说明里的哈希表）比对即可；不一致时不要运行，请重新下载。

**程序有联网上报吗？**
没有遥测或联网上报；所有推理在本机完成。默认仅监听 `127.0.0.1`，只有你在设置里主动开启「局域网访问」才会监听 `0.0.0.0`。API Key 通过环境变量 `LLAMA_API_KEY` 传给 llama-server，不会出现在进程命令行或命令预览中。

## 目录结构

```
LlamaDesktop.exe            客户端主程序（.NET Framework 4.8，Windows 自带）
LlamaDesktop.exe.config     运行配置
Microsoft.Web.WebView2.*    WebView2 组件
WebView2Loader.dll          WebView2 加载器（x64）
panel\                      管理面板（index.html + llama favicon；原生 ↔ 页面通过 postMessage 桥接）
runtime\ui\                 定制版 llama.cpp 中文聊天界面（两份包都包含）
runtime\bin\                仅完整版包含：精简后的 llama.cpp b13171 运行时（约 1.4 GB）
models\                     默认模型目录（不内置模型）
data\config.json            客户端配置（JSON 明文）
data\logs\                  客户端 / 模型服务日志
使用说明.txt                面向使用者的说明
LICENSE                     客户端 MIT 许可
THIRD-PARTY-NOTICES.txt     第三方组件许可声明（llama.cpp、WebView2 等）
```

## 源码结构

客户端源码全部在本仓库内，可直接编译：

```
client/LlamaDesktop/
  LlamaDesktop.csproj   工程文件（net48 + WebView2，SDK 风格）
  Program.cs            入口（单实例、DPI、异常兜底）
  App.cs                应用控制器：状态机、配置读写、托盘、IPC 命令分发
  MainForm.cs           主窗口：左侧导航、对话页（空闲/加载/错误/内嵌聊天）、面板宿主
  AppConfig.cs          全部配置项、校验、默认值、运行时路径解析（AppPaths）
  ServerManager.cs      启动/停止 llama-server、参数拼装、健康检查、日志采集
  ErrorDiagnosis.cs     失败归因（运行时缺失/显存/模型/CUDA/端口/参数/运行库…）与修复建议
  SysInfo.cs            环境探测（运行时、参数兼容性、GPU、驱动、CPU/内存/磁盘、WebView2、UI）
  ModelScanner.cs       扫描 .gguf、量化类型、mmproj 匹配
  ModelDownloader.cs    GGUF 下载器（ModelScope / hf-mirror：列表、搜索、断点续传、进度与错误处理）
  Theme.cs / UiControls.cs / Localization.cs / JsonUtil.cs  主题、自绘控件、中英双语、JSON
  panel/index.html      管理面板（模型库 / 设置 / 环境 / 日志；原生与页面通过 postMessage 桥接）
  panel/favicon*.svg    llama 官方闪电图标
  app.ico / app.manifest / App.config
```

聊天界面（`runtime/ui`）是经定制的中文版 llama.cpp Web UI（基于上游 llama.cpp b13171 的 SvelteKit 界面），其**定制源码快照**（`apps/chat` 与依赖的 `ui/lib`，约 2.6 MB zip）见 [`ui-source/llama-chat-ui-custom-src.zip`](ui-source/llama-chat-ui-custom-src.zip)，构建说明见 [`ui-source/README.md`](ui-source/README.md)。

其他文件：`README.md`、`使用说明.txt`、`RELEASE_NOTES.md`、`LICENSE`、`THIRD-PARTY-NOTICES.txt`、`installer.iss`（完整版安装脚本）、`installer-lite.iss`（轻量版安装脚本）、`.gitattributes`、`.gitignore`、`docs/screenshots/`、`ui-source/`、`scripts/check-panel.js`（CI 静态检查）、`scripts/release.py`（一键打包与校验脚本）、`tests/LlamaDesktop.LogicTests/`（核心逻辑测试）、`.github/workflows/ci.yml`、`CONTRIBUTING.md`。

## 从源码构建客户端

需要 .NET 8 SDK（只用于编译 net48 目标，运行不需要 .NET 8；首次还原 WebView2 NuGet 包需要联网）。

```bash
cd client/LlamaDesktop
dotnet build -c Release -o ../../build
```

把 `build\LlamaDesktop.exe`、`LlamaDesktop.exe.config`、`Microsoft.Web.WebView2.*.dll`、`WebView2Loader.dll`、`panel\` 复制到运行目录（与 `runtime\` 同级）。`runtime\ui` 可复用 Release 压缩包里的文件；`runtime\bin` 从完整版压缩包（`LlamaDesktop-win-x64-with-runtime.zip`）中获取，或使用轻量版 + 自定义运行时。

## 安装程序（Inno Setup）

仓库附带两个 Inno Setup 6/7 脚本，已用 Inno Setup 7 编译通过。安装 Inno Setup 后，在其安装目录执行 `ISCC.exe`（或写完整路径）：

```bash
ISCC.exe installer-lite.iss   # 轻量版 → dist\installer\LlamaDesktop-Setup-2.2.1.exe（约 6 MB，默认名）
ISCC.exe installer.iss        # 完整版（含运行时）→ dist\installer\LlamaDesktop-Setup-2.2.1-with-runtime.exe（约 682 MB）
```

均为中文安装向导、按当前用户安装（无需管理员权限），默认安装到 `{autopf}\LlamaDesktop`（可在向导中改成例如 `D:\LlamaDesktop`），创建开始菜单与可选桌面快捷方式并带卸载程序。绿色免安装可直接用 zip。

## 配置说明

`data\config.json` 为明文 JSON，界面修改后自动保存；常用字段：

| 字段 | 说明 |
|---|---|
| `modelDirs` | 模型目录列表（相对程序目录或绝对路径） |
| `lastModel` / `autoStart` | 上次使用的模型 / 启动时自动加载 |
| `runtimeDir` | 自定义运行时目录（留空 = 内置；支持 bin 目录、解压根目录、`build\bin\Release` 或 llama-server.exe 路径） |
| `port` / `ctxSize` / `gpuLayers` | 端口、上下文、GPU 层数 |
| `parallel` / `flashAttn` / `reasoning` / `reasoningBudget` / `jinja` / `autoMmproj` / `promptCache` | 模型与推理 |
| `temp` `topP` `topK` `minP` `repeatPenalty` `repeatLastN` `presencePenalty` `frequencyPenalty` `seed` `nPredict` | 采样参数（空串=默认） |
| `threads` `threadsBatch` `batchSize` `ubatchSize` `kvCacheTypeK` `kvCacheTypeV` `kvOffload` `loadMode` `fit` | 性能与显存 |
| `allowLan` `apiKey` `verbosity` `extraArgs` | 服务与网络 |
| `closeToTray` `launchAtLogin` `language` `uiFontSize` | 客户端行为、界面语言（`zh-CN`/`en`）、字号（12–18） |

## 兼容性说明

- 完整版内置运行时为 llama.cpp b13171（commit 88405c1af），已在 Windows 10 x64、RTX 2080（驱动 621.24）实测：CUDA 加载与流式对话正常；环境页检测全部通过。
- 模型下载器已在 Windows 10 x64 实测：ModelScope 列表/下载约 11–12 MB/s（610 MB 的 Qwen3-0.6B 含预置分片续传完成，下载完成后自动加入模型库）；hf-mirror 搜索/下载约 10 MB/s；取消下载会清理 `.part` 临时文件；无效模型 ID 给出中文提示。
- 轻量版已实测两种场景：
  1. 未配置运行时：模型页提示 + 错误页给出「缺少 llama.cpp 运行时（轻量版）」与修复建议；
  2. 指定自定义运行时 `D:\llama_cpp\win-x64\bin`（b13171）：环境页显示「自定义运行时」且兼容性检查通过，成功加载 MiniCPM5-2B 并完成推理（服务进程确认来自该目录）。
- 自定义运行时若缺少 `runtime/ui` 不受影响：客户端自带 UI；即使 UI 目录缺失，也会退化为使用 llama-server 自带网页界面。
- 修改运行时目录会参与「需要重启服务」判断，保存后可通过「立即重启服务」生效；环境自检会自动刷新。
- 官方新版 llama.cpp 若移除/改名了客户端用到的参数，环境页会以「运行时兼容性」警告列出具体不支持的参数。

## 排错

- 启动失败：错误页给出归类与建议，可「复制诊断信息」；
- 查看日志：「日志」页或 `data\logs\`；
- 轻量版/自定义运行时：到「环境」页查看运行时来源、版本、参数兼容性与缺失文件；
- WebView2 沙箱在本机受限时客户端会自动降级 `--no-sandbox` 重试（`data\logs\client.log` 有记录）；
- 无 NVIDIA 显卡或驱动时自动按 CPU 模式启动。

## 隐私与安全

- 所有推理均在本机完成，客户端没有遥测或联网上报；默认只监听 `127.0.0.1`，仅在主动开启「局域网访问」时监听 `0.0.0.0`。
- API Key 通过环境变量 `LLAMA_API_KEY` 传递给 llama-server，不写入命令行参数，因此不会出现在进程列表与设置页的命令预览中；但它会以明文保存在本机 `data\config.json` 中，请勿在共享电脑上保存敏感密钥。
- 程序未做代码签名，Release 提供 `SHA256SUMS.txt` 供校验；企业或大范围分发建议使用自己的代码签名证书重新签名。

## 已知限制

- 仅支持 Windows 10 1903+ / Windows 11 x64，依赖 .NET Framework 4.8 与 WebView2 Runtime；暂无 macOS / Linux 版本。
- 打包的第四方运行时固定为 llama.cpp b13171（CUDA 12 + CPU）；需要更新版本或其它加速后端时请使用轻量版并指定自定义运行时。
- 程序的自动化测试目前覆盖面板脚本语法、README 截图完整性、客户端编译，以及配置校验/运行时路径解析/参数拼装/端口分配/下载地址解析等核心逻辑（见 `tests/`）；模型加载与 GUI 交互仍以手动冒烟测试为准。
- 模型下载器的 ModelScope 搜索接口需要登录，因此客户端内置精选推荐列表 + 手动输入模型 ID/链接；hf-mirror 支持匿名搜索。下载源可用性受网络环境影响，两个源可互为备用。

## 致谢与许可

- [llama.cpp](https://github.com/ggml-org/llama.cpp)（MIT）——运行时 `llama-server` 与聊天界面原型；
- Microsoft Edge WebView2 组件（随客户端分发须遵守其许可条款）；
- 本客户端代码采用 MIT（见 [`LICENSE`](LICENSE)）；分发包含的第三方组件许可全文见 [`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt)；模型版权与许可证由模型提供方决定。

参与开发、重新打包与发布流程见 [CONTRIBUTING.md](CONTRIBUTING.md)。
