# v2.2.0 发布与推广排期清单

> 目的：先保证「来了能跑通」，再按渠道逐个放大；每发一个渠道记录数据，48 小时后复盘。

## 0. 发布前检查（本地已完成）

- [x] `python scripts/release.py` 通过（版本 2.2.0、zip、安装包、SHA256SUMS、RELEASE_NOTES 哈希表）
- [x] `dotnet run --project tests/LlamaDesktop.LogicTests -c Release` → 49 passed
- [x] `node scripts/check-panel.js` 通过（含 `docs/screenshots/download.png`）
- [x] 下载器实测：ModelScope 列表/续传下载/完成入库、hf-mirror 搜索/下载、取消清理、无效仓库报错
- [ ] GitHub 推送 + 建 Release `v2.2.0`，上传 5 个附件（4 个产物 + `SHA256SUMS.txt`）
- [ ] 旧 Release `v2.1.0` 保留归档，正文不需要改
- [ ] 仓库 About / Topics 保持：`llama-cpp` `local-llm` `llm` `windows` `winforms` `webview2` `desktop-app` `cpp`
- [ ] 自测从 Release 下载安装包 → 覆盖安装旧版（确认 `config.json` 未被重置）

## 1. 首日（T 日，工作日晚 19:00–22:00）

| 顺序 | 渠道 | 内容 | 备注 |
|---|---|---|---|
| 1 | V2EX「分享创造」 | `v2ex-post.md` | 首帖；配 3 张图或 GIF；留在线上回帖至少 2 小时 |
| 2 | 知乎 | 挑 1–2 个问题回答（`zhihu.md` 问题 A / B） | 答案要本身有价值，项目放后面并注明作者 |
| 3 | 即刻 / 微博 / X | 一句话 + GIF + 链接 | 顺手发，不占主战场 |

## 2. 第 2–3 天

| 渠道 | 内容 | 备注 |
|---|---|---|
| B 站 | 按 `bilibili-script.md` 录 3 分钟视频 | 先发视频再发动态；置顶评论放下载链接与限制说明 |
| 小红书 / 抖音 | 同素材剪 60 秒版 | 标题偏「教程/实测」而非「软件发布」 |
| 小众软件论坛「发现频道」/ 少数派投稿 | 工具介绍文（可复用 README 改写） | 先看投稿要求 |
| Linux.do / 掘金 | 开发向帖子：构建过程、下载器断点续传实现、报错归因分类 | 吸引开发者与长期关注者 |

## 3. 第 4–7 天（扩圈）

| 动作 | 说明 |
|---|---|
| awesome 列表 PR | 给活跃的 `awesome-local-llm` / `awesome-llama-cpp` 类列表提一行条目（找最近 30 天有合并的仓库） |
| 英文 README | 新增 `README_EN.md` 后，再发 Reddit r/LocalLLaMA、Show HN；说明 Chinese-first、英文 UI 已支持 |
| 回复所有 issue / 讨论 | 48 小时内回复；把高频问题补进 FAQ |
| 记录数据 | GitHub Insights → Traffic、Release 下载数、各渠道 referrer |

## 4. 指标与下一步

- 目标（第一个月）：Release 下载 ≥ 300、GitHub star ≥ 50、有效反馈（用过并提 issue/群讨论）≥ 10 人。
- 根据反馈决定 v2.2.x / v2.3 优先级：常见候选——一键下载主模型+mmproj、英文 README 与英文市场、检查更新、代码签名（Azure Trusted Signing / OV 证书）。

## 5. 账号与合规提醒

- 不要在 llama.cpp 官方仓库 issue 发广告，只走 Discussions 展示或 awesome 列表 PR；
- 各平台发布时均如实写明：模型不内置、未签名 SmartScreen、仅 Windows；
- 不买星、不互刷、不一天全平台复制粘贴；
- 每次使用 GitHub 令牌后记得撤销（Settings → Developer settings → Personal access tokens）。
