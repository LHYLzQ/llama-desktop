# Llama 桌面客户端（Llama Desktop）

把 llama.cpp 打包成一个开箱即用的 Windows 桌面客户端：原生侧边导航 + 内嵌的定制版中文 llama.cpp 聊天界面，模型管理、启动参数、环境自检与日志全部集成在界面里。

> 当前版本：v2.1.0（运行时基于 llama.cpp b13171，CUDA 12 + CPU 后端）
> 提供 **轻量版**（默认文件名，约 13 MB，自定义 llama.cpp 运行时）和 **完整版（含运行时）**（文件名带 `-with-runtime`，内置约 1.4 GB 运行时，安装即用）两种分发。

## 功能

- **对话**：内嵌定制版 llama.cpp 中文界面（独立于客户端更新）；空闲引导页、加载进度（可取消）、可读错误页（原因归类 + 修复建议 + 原始日志）。
- **模型库**：自动扫描模型目录与子文件夹，识别量化类型（Q4_K_M 等）与同目录视觉投影 `mmproj`，支持搜索、多目录管理、一键加载/切换/停止、打开所在文件夹。
- **设置**（选项卡 + 可折叠分组）：
  - 模型与推理：上下文、GPU 层数、并行槽位、Flash Attention、思考模式/预算、Jinja、自动 mmproj、提示词缓存
  - 采样参数：温度、Top-P/Top-K/Min-P、重复/存在/频率惩罚、随机种子、最大生成长度
  - 性能与显存：线程/批线程、批大小、KV 缓存类型（K/V）、KV 卸载、加载模式、显存自动适配（`--fit`）
  - 服务与网络：端口、局域网访问、API Key、日志详细度、**运行时目录（自定义 llama.cpp 路径）**、额外启动参数
  - 客户端：**界面语言（简体中文 / English）**、**界面字号（12 / 14 / 16 / 18px）**、启动自动加载、关闭到托盘、开机自启
  - 实时「启动命令预览」，保存后若需重启会提示并可一键重启服务
- **环境自检**：llama.cpp 版本与关键文件、运行时来源（内置/自定义）、**启动参数兼容性检查**、定制 UI 版本、.NET / WebView2、CUDA 设备与可用显存、NVIDIA 驱动、CPU / 内存 / 磁盘、模型目录；支持重新检测与复制诊断信息。
- **日志**：在线查看客户端与模型服务日志，自动刷新。
- **原生外壳**：左侧导航栏（llama 闪电 logo）、运行状态、系统托盘、单实例、关闭到托盘、Job Object 防止服务残留；深色/浅色跟随系统，与面板黑白灰风格一致。

## 两个版本

| | 轻量版（默认文件名） | 完整版（含运行时） |
|---|---|---|
| 安装程序 | `LlamaDesktop-Setup-2.1.0.exe`（约 6 MB） | `LlamaDesktop-Setup-2.1.0-with-runtime.exe`（约 682 MB） |
| 绿色包 | `LlamaDesktop-win-x64.zip`（约 4 MB，解压约 13 MB） | `LlamaDesktop-win-x64-with-runtime.zip`（约 745 MB，解压约 1.4 GB） |
| llama.cpp 运行时 | 不内置，需自行指定 | 内置 b13171（CUDA 12 + CPU 后端） |
| 聊天界面与面板 | 自带 | 自带 |
| 适用用户 | 已有 llama.cpp、想用最新版或其它后端 | 新手、想开箱即用 |

两者共用同一安装目录和卸载项，可互换安装；聊天界面（`runtime\ui`）两份都自带。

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
  Theme.cs / UiControls.cs / Localization.cs / JsonUtil.cs  主题、自绘控件、中英双语、JSON
  panel/index.html      管理面板（模型库 / 设置 / 环境 / 日志；原生与页面通过 postMessage 桥接）
  panel/favicon*.svg    llama 官方闪电图标
  app.ico / app.manifest / App.config
```

聊天界面（`runtime/ui`）是经定制的中文版 llama.cpp Web UI，其源码位于上游 `llama.cpp-b13370/ui/apps/chat`（SvelteKit，体积较大未纳入本仓库；运行时成品随 Release 包分发）。

其他文件：`README.md`、`使用说明.txt`、`RELEASE_NOTES.md`、`LICENSE`（MIT）、`installer.iss`（完整版安装脚本）、`installer-lite.iss`（轻量版安装脚本）、`.gitignore`。

## 快速开始（预编译包）

从 GitHub Releases 下载并安装 `LlamaDesktop-Setup-2.1.0.exe`（轻量版，需自备 llama.cpp 运行时）或 `LlamaDesktop-Setup-2.1.0-with-runtime.exe`（完整版，含运行时）；也可下载对应绿色版 zip 解压即用。

1. 运行 `LlamaDesktop.exe`；「模型」页添加模型文件夹（或把 `.gguf` 放入 `models\`）→ 刷新；
2. 在模型卡片上点「加载并对话」；
3. 关闭窗口默认最小化到托盘，托盘右键「退出」才真正退出并释放显存。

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

## 从源码构建客户端

需要 .NET 8 SDK（只用于编译 net48 目标，运行不需要 .NET 8）。

```powershell
cd client\LlamaDesktop
dotnet build -c Release -o ..\..\build
```

把 `build\LlamaDesktop.exe`、`LlamaDesktop.exe.config`、`Microsoft.Web.WebView2.*.dll`、`WebView2Loader.dll`、`panel\` 复制到运行目录（与 `runtime\` 同级）。`runtime\ui` 可复用 Release 压缩包里的文件；`runtime\bin` 可从完整版压缩包获取，或使用轻量版 + 自定义运行时。

## 安装程序（Inno Setup）

仓库附带两个 Inno Setup 6/7 脚本，已用 Inno Setup 7 编译通过：

```powershell
& "D:\InnoSetup\ISCC.exe" installer-lite.iss  # 轻量版 → dist\installer\LlamaDesktop-Setup-2.1.0.exe（约 6 MB，默认名）
& "D:\InnoSetup\ISCC.exe" installer.iss       # 完整版（含运行时）→ dist\installer\LlamaDesktop-Setup-2.1.0-with-runtime.exe（约 682 MB）
```

均为中文安装向导、按当前用户安装（无需管理员权限），默认安装到 `{autopf}\LlamaDesktop`（可在向导中改成例如 `D:\LlamaDesktop`），创建开始菜单与可选桌面快捷方式并带卸载程序。纯绿色免安装仍可直接用 zip。

## 发布到 GitHub

预编译包约 745 MB，GitHub 仓库不适合直接提交二进制；推荐「源码进仓库，安装包/压缩包发 Release」：

1. 在 GitHub 右上角 **+ → New repository** 新建空仓库（例如 `llama-desktop`），不要勾选 Add README / .gitignore / license。
2. 本地提交并推送：
   ```bash
   git remote add origin https://github.com/<你的用户名>/llama-desktop.git
   git branch -M main
   git push -u origin main
   ```
   首次 push 会弹出登录窗口（浏览器授权）或要求填写 GitHub 用户名 + Personal Access Token（GitHub **Settings → Developer settings → Personal access tokens → Tokens (classic)**，勾选 `repo`）。若报 `CRYPT_E_NO_REVOCATION_CHECK`，先执行 `git config --global http.schannelCheckRevoke false`。
3. 创建 Release 并上传产物：**Releases → Draft a new release**，tag 填 `v2.1.0`，标题 `v2.1.0`，正文粘贴 `RELEASE_NOTES.md` 内容；把 `dist\LlamaDesktop-Setup-2.1.0.exe`、`dist\installer\LlamaDesktop-Setup-2.1.0-with-runtime.exe`、`dist\LlamaDesktop-win-x64.zip`、`dist\LlamaDesktop-win-x64-with-runtime.zip` 拖入附件区，点 **Publish release**。
   或使用 GitHub CLI：
   ```bash
   gh release create v2.1.0 dist/installer/LlamaDesktop-Setup-2.1.0.exe dist/installer/LlamaDesktop-Setup-2.1.0-with-runtime.exe dist/LlamaDesktop-win-x64.zip dist/LlamaDesktop-win-x64-with-runtime.zip --title "v2.1.0" --notes-file RELEASE_NOTES.md
   ```
4. 说明：单个 Release 附件上限 2 GB；仓库只放源码（约 600 KB），`.gitignore` 已排除 `dist/`、`runtime/`、`models/`、`*.gguf`、`llama.cpp-b13370/` 等大文件；请在 About 填写简介并添加 `llama-cpp`、`windows`、`winforms`、`local-llm` 等 topics。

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

## 致谢与许可

- [llama.cpp](https://github.com/ggml-org/llama.cpp)（MIT）——运行时 `llama-server` 与聊天界面原型；
- Microsoft Edge WebView2 组件（随客户端分发须遵守其许可条款）；
- 本客户端为个人整合项目，代码采用 MIT（见 `LICENSE`），模型版权与许可证由模型提供方决定。
