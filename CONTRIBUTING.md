# 参与开发与发布

## 环境要求

- Windows 10 1903+ / Windows 11 x64
- .NET 8 SDK（仅用于编译 net48 目标；运行只需要系统自带的 .NET Framework 4.8）
- [Inno Setup 6/7](https://jrsoftware.org/isdl.php)（仅打包安装程序时需要）
- 首次 `dotnet build` 需要联网还原 `Microsoft.Web.WebView2` NuGet 包

## 构建客户端

```bash
cd client/LlamaDesktop
dotnet build -c Release -o ../../build
```

把 `build\LlamaDesktop.exe`、`LlamaDesktop.exe.config`、`Microsoft.Web.WebView2.*.dll`、`WebView2Loader.dll`、`panel\` 复制到运行目录（与 `runtime\` 同级）。

- 完整版目录 `dist\LlamaDesktop\`：`runtime\bin`（llama.cpp b13171，CUDA 12 + CPU）与 `runtime\ui`
- 轻量版目录 `dist\LlamaDesktop-lite\`：仅 `runtime\ui`，不带 `runtime\bin`

每次发布前请清理分发包：

- 清掉 `data\webview2` 与 `data\logs\`，只保留 `data\config.json` 与空的 `data\logs\` 目录；
- 检查 `runtime\ui\` 不要带私有残留（例如 `backup\`、启动脚本 `*.bat`、`说明.txt` 等）；`runtime\ui` 只应包含 llama.cpp UI 的构建产物（`_app/`、`index.html`、静态图标、`config.json`、`build.json` 等）；
- 两个分发目录都要包含 `LICENSE` 与 `THIRD-PARTY-NOTICES.txt`。

## 打包

### 绿色包（zip）

| 目标 | 源目录 | 输出 | 压缩包内根目录 |
|---|---|---|---|
| 轻量版 | `dist\LlamaDesktop-lite` | `dist\LlamaDesktop-win-x64.zip` | `LlamaDesktop/` |
| 完整版（含运行时） | `dist\LlamaDesktop` | `dist\LlamaDesktop-win-x64-with-runtime.zip` | `LlamaDesktop/` |

### 安装程序（Inno Setup）

```bash
ISCC.exe installer-lite.iss   # → dist\installer\LlamaDesktop-Setup-2.1.0.exe（轻量版，默认文件名）
ISCC.exe installer.iss        # → dist\installer\LlamaDesktop-Setup-2.1.0-with-runtime.exe（完整版，含运行时）
```

两个脚本共用同一 AppId 与默认安装目录 `{autopf}\LlamaDesktop`，因此轻量版与完整版可互相覆盖安装、共用卸载项。升级版本时修改脚本与 `client/LlamaDesktop/LlamaDesktop.csproj` 中的版本号，并同步更新 README / RELEASE_NOTES 中的文件名。

## 发布到 GitHub

仓库只提交源码、文档、截图与聊天 UI 源码归档；二进制通过 Release 附件分发（`.gitignore` 已排除 `dist/`、`runtime/`、`models/`、`*.gguf`、`llama.cpp-b13370/` 等）。每次推送会自动运行 GitHub Actions（`.github/workflows/ci.yml`：检查面板脚本语法、README 截图并编译 net48 客户端）。

生成校验文件与发布：

1. 提交本次改动并推送 `main`。
2. 打开仓库 **Releases → Draft a new release**：
   - 选择或新建 tag（例如 `v2.1.0`），标题同名；
   - 正文粘贴 `RELEASE_NOTES.md` 的内容；
   - 上传 5 个附件：
     - `dist\installer\LlamaDesktop-Setup-2.1.0.exe`
     - `dist\installer\LlamaDesktop-Setup-2.1.0-with-runtime.exe`
     - `dist\LlamaDesktop-win-x64.zip`
     - `dist\LlamaDesktop-win-x64-with-runtime.zip`
     - `dist\SHA256SUMS.txt`（对前 4 个文件生成：`certutil -hashfile <文件> SHA256`，或用 `sha256sum`；Release 正文同步附哈希表）
3. 仓库 About 建议填写的简介与 topics：
   - 简介：`Windows 桌面版 llama.cpp 客户端：模型库、完整参数面板、环境自检、日志与可读报错，中英双语，支持 GPU/CPU`
   - topics：`llama-cpp`、`local-llm`、`llm`、`windows`、`winforms`、`webview2`、`desktop-app`

### 发布前检查清单

- [ ] `README.md`、`RELEASE_NOTES.md`、`使用说明.txt`、`dist\**\使用说明.txt` 内容一致且文件名与附件一致
- [ ] 四个附件的大小与本地产物一致
- [ ] `LICENSE` 与 `THIRD-PARTY-NOTICES.txt` 已包含在 `dist\LlamaDesktop\` 与 `dist\LlamaDesktop-lite\` 中
- [ ] `runtime\ui\` 中没有 `backup\`、`*.bat`、`说明.txt` 或作者本机路径
- [ ] `SHA256SUMS.txt` 已按最终附件生成并上传，Release 说明中的哈希已更新
- [ ] CI（GitHub Actions）为通过状态
- [ ] 安装包静默安装 / 卸载测试通过，无残留进程
- [ ] 轻量版未配置运行时能给出可读提示；配置自定义运行时后能正常加载模型
- [ ] 截图（`docs/screenshots/`）与当前界面一致
