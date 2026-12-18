# 定制聊天 UI 源码（ui-source）

`runtime/ui` 里分发的中文聊天界面由 llama.cpp 官方 SvelteKit Web UI（`ui/apps/chat`）定制而来，基线上游版本为 **llama.cpp b13171（commit 88405c1af）**。

完整源码快照见同目录的 [`llama-chat-ui-custom-src.zip`](llama-chat-ui-custom-src.zip)（约 2–4 MB），包含：

- `ui/apps/chat/`：`src/`、`static/`、`package.json`、`package-lock.json`、`vite.config.ts`、`tsconfig.json` 等；
- `ui/lib/`：`apps/chat` 依赖的共享 UI 库；
- 归档根目录的 `UI-SOURCE-README.txt`：内容与构建说明。

这个版本相对上游的主要定制包括：界面全面中文化（`src/lib/i18n/zh-CN.ts` 等）、黑白灰 mono 配色与自定义配色方案、设置面板结构调整（选项卡 + 可折叠分组）等。

## 重新构建

需要 Node.js ≥ 20。把归档里的 `ui/apps/chat` 与 `ui/lib` 覆盖到对应版本的 llama.cpp 源码树（`ui/` 目录），再按上游文档构建：

- <https://github.com/ggml-org/llama.cpp/tree/master/ui>
- `ui/apps/chat/README.md`

`npm ci` 会依据 `package-lock.json` 与 `file:../../lib/...` 本地引用安装依赖；构建产物 `dist/` 即客户端运行目录的 `runtime/ui`。

> 说明：客户端发布包中的 `runtime/ui` 就是由此源码构建；该归档用于审计与复现构建，不需要在运行客户端时使用它。

许可：MIT（见 `ui/apps/chat/LICENSE`，上游 llama.cpp UI 的版权归 ggml 作者所有，本项目对其进行了修改）。
