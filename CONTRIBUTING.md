# 参与开发与发布

## 环境要求

- Windows 10 1903+ / Windows 11 x64
- .NET 8 SDK（仅用于编译 net48 目标；运行只需要系统自带的 .NET Framework 4.8）
- [Inno Setup 6/7](https://jrsoftware.org/isdl.php)（仅打包安装程序时需要）
- 首次 `dotnet build` 需要联网还原 `Microsoft.Web.WebView2` NuGet 包

## 构建客户端与运行测试

```bash
cd client/LlamaDesktop
dotnet build -c Release -o ../../build
# 回到仓库根目录运行核心逻辑测试（配置校验、运行时路径解析、参数拼装、端口分配）
cd ../..
dotnet run --project tests/LlamaDesktop.LogicTests/LlamaDesktop.LogicTests.csproj -c Release
```

把 `build\LlamaDesktop.exe`、`LlamaDesktop.exe.config`、`Microsoft.Web.WebView2.*.dll`、`WebView2Loader.dll`、`panel\` 复制到运行目录（与 `runtime\` 同级）。

- 完整版目录 `dist\LlamaDesktop\`：`runtime\bin`（llama.cpp b13171，CUDA 12 + CPU）与 `runtime\ui`
- 轻量版目录 `dist\LlamaDesktop-lite\`：仅 `runtime\ui`，不带 `runtime\bin`

### 打包（推荐用脚本）

```bash
python scripts/release.py              # 校验 + 清理 + 打 zip + 编安装包 + 生成 SHA256SUMS + 更新 RELEASE_NOTES 哈希表
python scripts/release.py --check-only # 只做校验/清理检查
python scripts/release.py --skip-installers  # 机器上没有 Inno Setup 时跳过安装包编译
```

脚本会自动完成并强制检查：

- 清理 `data\webview2`、`data\logs\`，只保留 `data\config.json` 与空的 `data\logs\` 目录
- 检查 `runtime\ui\` 没有 `backup\`、`*.bat`/`*.cmd`、`说明.txt` 等私有残留，并确认两份分发包均有 `LICENSE`、`THIRD-PARTY-NOTICES.txt`
- 校验 `csproj` 版本号与 `README.md` / `RELEASE_NOTES.md` / 两个 `.iss` 中的文件名一致（升级版本后要同步改这些地方）
- 生成两个 zip（根目录均为 `LlamaDesktop/`）：`LlamaDesktop-win-x64.zip`（轻量版）、`LlamaDesktop-win-x64-with-runtime.zip`（完整版）
- 调用 `ISCC.exe installer-lite.iss` 与 `ISCC.exe installer.iss`（可用环境变量 `ISCC` 指定路径）
- 计算 SHA-256 写入 `dist\SHA256SUMS.txt`，并回写 `RELEASE_NOTES.md` 的哈希表

两个安装脚本共用同一 AppId 与默认安装目录 `{autopf}\LlamaDesktop`，可互相覆盖安装、共用卸载项；安装时以 `onlyifdoesntexist` 单独处理 `data\config.json`，升级安装不会覆盖用户已有设置。

## 发布到 GitHub

仓库只提交源码、文档、截图与聊天 UI 源码归档；二进制通过 Release 附件分发（`.gitignore` 已排除 `dist/`、`runtime/`、`models/`、`*.gguf`、`llama.cpp-b13370/` 等）。每次推送会自动运行 GitHub Actions（`.github/workflows/ci.yml`：检查面板脚本语法与 README 截图、编译 net48 客户端、运行 `tests/LlamaDesktop.LogicTests` 核心逻辑测试）。

生成校验文件与发布：

1. 提交本次改动并推送 `main`。
2. 打开仓库 **Releases → Draft a new release**：
   - 选择或新建 tag（例如 `v2.2.0`），标题同名；
   - 正文粘贴 `RELEASE_NOTES.md` 的内容；
   - 上传 5 个附件：
     - `dist\installer\LlamaDesktop-Setup-2.2.0.exe`
     - `dist\installer\LlamaDesktop-Setup-2.2.0-with-runtime.exe`
     - `dist\LlamaDesktop-win-x64.zip`
     - `dist\LlamaDesktop-win-x64-with-runtime.zip`
     - `dist\SHA256SUMS.txt`（由 `scripts/release.py` 生成，Release 正文的哈希表也会自动同步）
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
- [ ] 安装包静默安装 / 卸载测试通过，无残留进程；覆盖安装时 `data\config.json` 未被重置
- [ ] 轻量版未配置运行时能给出可读提示；配置自定义运行时后能正常加载模型
- [ ] 截图（`docs/screenshots/`）与当前界面一致
