# Llama 桌面客户端（Llama Desktop）

把 llama.cpp 打包成一个开箱即用的 Windows 桌面客户端：原生侧边导航 + 内嵌的定制版中文 llama.cpp 聊天界面，模型管理、启动参数、环境自检与日志全部集成在界面里，并支持按需精简运行时。

> 当前版本：v2.1.0（基于 llama.cpp b13171，CUDA 12 + CPU 后端）

## 功能

- **对话**：内嵌定制版 llama.cpp 中文界面（独立于客户端更新）；空闲引导页、加载进度（可取消）、可读错误页（原因归类 + 修复建议 + 原始日志）。
- **模型库**：自动扫描模型目录与子文件夹，识别量化类型（Q4_K_M 等）与同目录视觉投影 `mmproj`，支持搜索、多目录管理、一键加载/切换/停止、打开所在文件夹。
- **设置**（选项卡 + 可折叠分组）：
  - 模型与推理：上下文、GPU 层数、并行槽位、Flash Attention、思考模式/预算、Jinja、自动 mmproj、提示词缓存
  - 采样参数：温度、Top-P/Top-K/Min-P、重复/存在/频率惩罚、随机种子、最大生成长度
  - 性能与显存：线程/批线程、批大小、KV 缓存类型（K/V）、KV 卸载、加载模式、显存自动适配（`--fit`）
  - 服务与网络：端口、局域网访问、API Key、日志详细度、额外启动参数（高级）
  - 客户端：**界面语言（简体中文 / English）**、**界面字号（12 / 14 / 16 / 18px）**、启动自动加载、关闭到托盘、开机自启
  - 实时「启动命令预览」，保存后若需重启会提示并可一键重启服务
- **环境自检**：llama.cpp 版本与关键文件、定制 UI 版本、.NET / WebView2 版本、CUDA 设备与可用显存、NVIDIA 驱动、CPU / 内存 / 磁盘、模型目录；支持重新检测与复制诊断信息。
- **日志**：在线查看客户端与模型服务日志，自动刷新。
- **原生外壳**：左侧导航栏（llama 闪电 logo）、运行状态、系统托盘（显示/模型库/设置/重启/停止/浏览器打开/日志/退出）、单实例、关闭到托盘、Job Object 防止服务残留；深色/浅色跟随系统，与面板黑白灰风格一致。

## 目录结构

```
LlamaDesktop.exe            客户端主程序（.NET Framework 4.8，Windows 自带）
LlamaDesktop.exe.config     运行配置
Microsoft.Web.WebView2.*    WebView2 组件
WebView2Loader.dll          WebView2 加载器（x64）
panel\                      管理面板（index.html + llama favicon；原生 ↔ 页面通过 postMessage 桥接）
runtime\bin\                精简后的 llama.cpp 运行时（llama-server b13171，约 1.4GB；含 CUDA 12 与 CPU 后端）
runtime\ui\                 定制版 llama.cpp 中文聊天界面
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
  AppConfig.cs          全部配置项、校验、默认值、参数差异判断
  ServerManager.cs      启动/停止 llama-server、参数拼装、健康检查、日志采集
  ErrorDiagnosis.cs     失败归因（显存/模型/CUDA/端口/参数/运行库…）与修复建议
  SysInfo.cs            环境探测（运行时、GPU、驱动、CPU/内存/磁盘、WebView2、UI）
  ModelScanner.cs       扫描 .gguf、量化类型、mmproj 匹配
  Theme.cs / UiControls.cs / Localization.cs / JsonUtil.cs  主题、自绘控件、中英双语、JSON
  panel/index.html      管理面板（模型库 / 设置 / 环境 / 日志；原生与页面通过 postMessage 桥接）
  panel/favicon*.svg    llama 官方闪电图标
  app.ico / app.manifest / App.config
```

聊天界面（`runtime/ui`）是经定制的中文版 llama.cpp Web UI，其源码位于上游 `llama.cpp-b13370/ui/apps/chat`（SvelteKit，体积较大未纳入本仓库；运行时成品随 Release 包分发）。

其他文件：`README.md`、`使用说明.txt`、`LICENSE`（MIT）、`installer.iss`（Inno Setup 安装脚本）、`.gitignore`。

## 快速开始（预编译包）

从 GitHub Releases 下载 `LlamaDesktop-win-x64.zip`（绿色版）或 `LlamaDesktop-Setup-2.1.0.exe`（安装版），解压 / 安装到任意目录（建议例如 `D:\LlamaDesktop`），双击 `LlamaDesktop.exe`：

1. 「模型」页添加模型文件夹（或把 `.gguf` 放入 `models\`）→ 刷新；
2. 在模型卡片上点「加载并对话」；
3. 关闭窗口默认最小化到托盘，托盘右键「退出」才真正退出并释放显存。

系统要求：Windows 10 1903+ / Windows 11 x64；NVIDIA 显卡（可选，更新驱动即可，无需 CUDA Toolkit）；模型自备。

## 从源码构建客户端

需要 .NET 8 SDK（只用于编译 net48 目标，运行不需要 .NET 8）。

```powershell
cd client\LlamaDesktop
dotnet build -c Release -o ..\..\build
```

把 `build\LlamaDesktop.exe`、`LlamaDesktop.exe.config`、`Microsoft.Web.WebView2.*.dll`、`WebView2Loader.dll`、`panel\` 复制到运行目录（与 `runtime\` 同级）。`runtime\bin` 与 `runtime\ui` 可复用 Release 压缩包里的文件，或自行从 llama.cpp 构建产物与 `client/LlamaDesktop` 上游 UI 编译获取。

## 发布到 GitHub

预编译包约 745 MB，GitHub 仓库不适合直接提交二进制；推荐「源码进仓库，安装包/压缩包发 Release」：

1. 在 GitHub 右上角 **+ → New repository** 新建空仓库（例如 `llama-desktop`），不要勾选 Add README / .gitignore / license，创建后复制仓库地址。
2. 本地提交并推送（本目录已初始化好 git 仓库并完成首次提交）：
   ```bash
   git remote add origin https://github.com/<你的用户名>/llama-desktop.git
   git branch -M main
   git push -u origin main
   ```
   首次 push 会弹出登录窗口（浏览器授权）或要求填写 GitHub 用户名 + Personal Access Token（在 GitHub **Settings → Developer settings → Personal access tokens → Tokens (classic)** 生成，勾选 `repo`）。
3. 创建 Release 并上传产物：
   - 网页：仓库右侧 **Releases → Draft a new release**，Choose a tag 输入 `v2.1.0` 并新建标签，标题填 `v2.1.0`，正文粘贴 `RELEASE_NOTES.md` 的内容；把 `dist\LlamaDesktop-win-x64.zip` 和 `dist\installer\LlamaDesktop-Setup-2.1.0.exe` 拖入附件区，点 **Publish release**。
   - 或命令行（需安装 GitHub CLI 并 `gh auth login`）：
     ```bash
     gh release create v2.1.0 dist/LlamaDesktop-win-x64.zip dist/installer/LlamaDesktop-Setup-2.1.0.exe --title "v2.1.0" --notes-file RELEASE_NOTES.md
     ```
4. 说明：
   - 单个 Release 附件上限 2 GB，745 MB 的 zip / 安装包可直接上传，无需 Git LFS；
   - 仓库只放源码（约 600 KB），`.gitignore` 已排除 `dist/`、`runtime/`、`models/`、`*.gguf`、`llama.cpp-b13370/` 等大文件；
   - 建议在仓库 About 里填写简介（如「Windows 桌面版 llama.cpp 客户端：模型管理、参数面板、环境自检、中英双语」）并添加 `llama-cpp`、`windows`、`winforms`、`local-llm` 等 topics；
   - Release 说明里写清楚「需要自备模型」与「未签名，首次运行 SmartScreen 选择更多信息 → 仍要运行」；
   - 许可证：客户端代码为 MIT（见 `LICENSE`）；分发的 llama.cpp 运行时与 UI 为 MIT，需保留其 LICENSE 并在 README 致谢。

## 安装程序（Inno Setup）

仓库附带 `installer.iss`，已用 Inno Setup 7 编译通过。重新编译前先安装 [Inno Setup 6/7](https://jrsoftware.org/isdl.php)，然后在项目根目录执行：

```powershell
& "C:\Program Files (x86)\Inno Setup 7\ISCC.exe" installer.iss
# 或指定安装位置，例如
& "D:\InnoSetup\ISCC.exe" installer.iss
```

会在 `dist\installer\` 生成 `LlamaDesktop-Setup-2.1.0.exe`：中文安装向导，按当前用户安装（无需管理员权限），默认安装到 `{autopf}\LlamaDesktop`（当前用户程序目录），可在向导中改成例如 `D:\LlamaDesktop`；创建开始菜单与可选桌面快捷方式，带卸载程序。纯绿色免安装仍可直接用 zip。

## 配置说明

`data\config.json` 为明文 JSON，界面修改后自动保存；常用字段：

| 字段 | 说明 |
|---|---|
| `modelDirs` | 模型目录列表（相对程序目录或绝对路径） |
| `lastModel` / `autoStart` | 上次使用的模型 / 启动时自动加载 |
| `port` / `ctxSize` / `gpuLayers` | 端口、上下文、GPU 层数 |
| `parallel` / `flashAttn` / `reasoning` / `reasoningBudget` / `jinja` / `autoMmproj` / `promptCache` | 模型与推理 |
| `temp` `topP` `topK` `minP` `repeatPenalty` `repeatLastN` `presencePenalty` `frequencyPenalty` `seed` `nPredict` | 采样参数（空串=默认） |
| `threads` `threadsBatch` `batchSize` `ubatchSize` `kvCacheTypeK` `kvCacheTypeV` `kvOffload` `loadMode` `fit` | 性能与显存 |
| `allowLan` `apiKey` `verbosity` `extraArgs` | 服务与网络 |
| `closeToTray` `launchAtLogin` `language` `uiFontSize` | 客户端行为、界面语言（`zh-CN`/`en`）、字号（12–18） |

## 排错

- 启动失败：错误页给出归类与建议，可「复制诊断信息」；
- 查看日志：「日志」页或 `data\logs\`；
- WebView2 沙箱在本机受限时客户端会自动降级 `--no-sandbox` 重试（`data\logs\client.log` 有记录）；
- 无 NVIDIA 显卡或驱动时自动按 CPU 模式启动。

## 致谢与许可

- [llama.cpp](https://github.com/ggml-org/llama.cpp)（MIT）——运行时 `llama-server` 与聊天界面原型；
- Microsoft Edge WebView2 组件（随客户端分发须遵守其许可条款）；
- 本客户端为个人整合项目，模型版权与许可证由模型提供方决定。
