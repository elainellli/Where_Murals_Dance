# 低成本旋律改编试验 · 2026-11-29

本轮付费 API 调用为 0，没有把音乐上传到外部服务。保留现有采样音色，先在音符层解决主题发展、连贯时值和转场。没有订阅 Suno Studio，也没有重新尝试 ACE-Step。

节点修订：当前音乐沿用12／26.4／40.8秒，小节对齐。下面v3的实验和参考文件作为历史材料保留；`prepare_refinement.py` 现在读取v7，总谱参考与Cover模板输出到 `../piano-v7/refinement/`，旧参考保留。下文原始模型候选不变。

## 已实际运行的免费模型

使用 [Magenta MusicVAE](https://magenta.github.io/magenta-js/music/) 的 `mel_2bar_small` 官方检查点，在本机 TensorFlow.js CPU 后端运行。依赖隔离于 `~/.cache/wall-dance-music/magenta/`，不进入 Unity 工程。输入为 v2 的两小节钢琴主题，不是混音音频。

- `musicvae-raw.json`：输入、未经编辑的模型输出、参数和检查点 URL。
- `musicvae-seed-then-raw.wav`：0–4.8 秒为原主题，5.4–10.2 秒为本次模型输出；都是单线钢琴、100 BPM，同一音源同一增益。文件 10.8 秒，末尾余音淡出。
- 本次 similarity=0.8、temperature=0.6，只生成一个候选。原来的 8 个音变为 9 次起音，保留大多数节奏，D5 一处变为 C5，末尾 A4 重复起音。C 自然音不属于当前 D 宫五声主题。这个具体候选不足以证明旋律改善，因此**未采用到 v3 总谱**。
- 这只说明本次候选的结果，不代表所有 MusicVAE 参数或其他模型的质量。它适合低成本提供短句素材，无法直接保证一分钟章节结构、自然演奏或真实民乐音色。

v3 是按原主题重新编排的总谱：问答、轻快变奏、庄严长句与高潮再现；明确区分代码编曲和外部模型输出。

## 谱乐可用能力与费用边界

`puyue.ai` 当前跳转至 `yourmusic.fun`。调查来源为 [官方 API 文档](https://api.yourmusic.fun/docs) 及其页面加载的 [OpenAPI 描述](https://api.yourmusic.fun/v1/openapi.json?lang=zh)。

| 能力 | 本次查证 | 对本项目的用途 |
| --- | --- | --- |
| 上传参考音频 | `POST /v1/suno/audio/upload`，一般上传免费；特殊版权通道另收费 | 可以把自己的钢琴主题作为 Cover 参考；本轮未上传 |
| Cover | `POST /v1/suno/generate/cover`，有 `cover_clip_id`、`audio_weight`、风格与发散度控制 | 可以测试钢琴演奏与改编，不需要 Studio |
| Extend | `POST /v1/suno/generate/extend`，有 `continue_at` | 适合续写；本项目已有完整 60 秒结构，优先级低于 Cover |
| Max 模式 | 文档明确标注每首 2 倍积分 | 低成本试验保持关闭 |
| 单次音乐生成价格 | 公开 OpenAPI 未列金额／积分；官网“收费标准”为广告投放价格 | 不能给出本账号“每首几毛”等未经验证的报价；需以控制台为准 |

公开 Cover schema 当前列出 `chirp-v6`、`chirp-v6-wild`、`chirp-v6-mini`。名字包含 mini 不构成其对本账号更便宜的证据。文档列有 `duration`，也不等于已验证音频会精确落在 12／26／40／60 秒；输出必须重新检查。

## 建议的最省预算顺序

1. 先试听 `../piano-v3/`，用本地总谱、采样和线性混音完成精确时间与八种组合，无按次生成费用。
2. 仍需模型改善演奏／旋律时，用现有谱乐账号测试 **一轮钢琴 Cover**。先看账号实际扣分和是否开放上传／Cover；API 能力已公开，不代表每个网页账号拥有相同入口和额度。按任务计费不能假定与音频长度成比例，故不承诺短片段一定更省。
3. 保留好的音乐动机后回到可编辑总谱，再渲染四轨。整首模型音频若不能满足拍点与分轨要求，可作为改编参考；把四段分别生成再拼接，会额外增加主题和转场校对工作。

## 已准备的参考材料

- `piano-only-reference.wav`：v3 的纯钢琴，无鼓、金石或三种解锁乐器；精确 60 秒、48 kHz、PCM24。它是可上传材料，目前仅保存在本地。
- `puyue-cover-template.json`：按已查证 Cover schema 准备的未提交模板；`cover_clip_id` 必须替换成实际上传返回 ID。关闭 Max，保留适中音频参考权重。参数是试验起点，并非经过听审的最优值。
- 网页端可复制模板中的 `tags` 和 `negative_tags`。目标是纯钢琴、连贯问答、保留主题、渐进铺垫；可用入口和滑杆以账号实际页面为准。
- Cover schema 没有列出单独的 instrumental 布尔字段，模板使用 `[Instrumental]` 与排除人声描述；仍需检查返回结果确实无人声、无解锁乐器。未经验证前不能当作游戏主轨。
- 听审重点：主题是否清晰、衔接是否自然；测量重点：100 BPM 稳定性、准确节点、无噪声突发、轨道隔离。不能用整体响度提升替代旋律改编。

复现：

```bash
node Tools/Music/musicvae_variation.cjs "$HOME/.cache/wall-dance-music/magenta"
python3 Tools/Music/prepare_refinement.py
```

第一条会下载公开检查点并重新随机生成，覆盖保存的原始候选；审阅现有结果无需重跑。第二条读取冻结结果渲染试听，不调用网络服务。Magenta 安装命令为 `npm install --prefix "$HOME/.cache/wall-dance-music/magenta" --ignore-scripts --no-audit --no-fund @magenta/music@1.23.1`。
