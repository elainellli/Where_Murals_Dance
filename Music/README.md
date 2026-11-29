# 壁上乐舞音乐制作实验

本阶段仅生成音乐与调查音源，没有修改 Unity、场景或失败阈值。

## 已确认规格

- 纯音乐，60 秒，100 BPM、4/4；章节为 0–12、12–26.4、26.4–40.8、40.8–60 秒。
- 主旋律使用钢琴，排箫退出配器，古筝替代箜篌。主轨完全不含古筝、笙、琵琶；三轨分别于 12、26.4、40.8 秒进入。
- 三件乐器独立解锁，包含主轨共 8 种组合，补齐 `1+2+4`。
- 转场为 12 秒清脆高音重拍；26.4 秒呼吸后低音和弦；40.8 秒蓄势后宽音域明亮和弦。
- 100 BPM 主网格连续，每拍 0.6 秒、每小节 2.4 秒；章节起点为第 1、6、12、18 小节，四段分别占 5、6、6、8 小节。
- 用户已确认保留核心动机深入改编，且古筝／笙／琵琶分别成为莲池／佛像／飞天的重点；新增元素只承担衬托与过渡。
- 已有乐器继续清楚存在，逐章叠加、避免大幅削弱；四条主乐器与辅助音色独立导出。用户通过单轨对照确认，目标轰鸣来自纯琵琶，木块应保留。

## piano-v7：琵琶低频清理与木块恢复（当前）

定向清理琵琶采样根音以下的非目标低频，平滑过渡后保留根音与上方谐波；撤去18次密集同音重复，保留42个普通弹挑与主题起音。木块在飞天段恢复；其他声部的音符事件保持v6。低鼓没有被误删。

`piano-v7/pipa-preview.mp3`是清理后的最后19.2秒琵琶单轨；`full-preview.mp3`、`instruments-preview.mp3`、`piano-preview.mp3`分别为完整全编制、四乐器及钢琴试听。分轨仍为四条纯主要乐器与七条辅助，另有两个总线及八种预混组合。使用与来源见 [v7说明](piano-v7/README.md) 和 [采样署名](piano-v7/CREDITS.md)。

270项检查与10项回归测试通过。按相同主增益基准比较，琵琶150Hz以下RMS下降约42.3dB；完整音乐仍为60秒、100 BPM、12／26.4／40.8秒节点。12轨MIDI的528个音符正确收尾，全部组合／总线无真峰值削波，全编制−16.2 LUFS、−1.8 dBTP。听感改善仍以试听确认。

当前复现命令（需保留既有采样缓存与切片）：

```bash
python3 -W error Tools/Music/compose.py
python3 Tools/Music/verify.py Music/piano-v7
python3 -W error -m unittest discover -s Tools/Music -p test_music.py -v
python3 Tools/Music/prepare_refinement.py
```

## piano-v6：保留的逐章叠加与独立辅助分轨版

恢复钢琴后续主题的存在感、古筝在佛像／飞天中的连续拨弦，以及笙在飞天中的乐句。新章节重点通过问答和音区呈现，已有声部持续叠加。木块仅保留莲池，40.8–60秒无木块起音或尾音。

- `piano-v6/stems/`：钢琴、古筝、笙、琵琶四条纯乐器轨；钢琴不含任何辅助打击。
- `piano-v6/auxiliary-stems/`：钟铃、木块、轻锣、鼓、沙响、合成方响、合成磬七条独立轨，可分别调节。
- `piano-v6/auxiliary-mix.wav`、`instruments-only.wav`：辅助总线、纯四乐器合成。
- `piano-v6/mixes/`：四件主要乐器的八种组合，每种含相同辅助总线，保持基础转场。
- `piano-v6/full-preview.mp3`、`instruments-preview.mp3`、`piano-preview.mp3`：全编制、纯四乐器、纯钢琴试听。
- `piano-v6/score.mid`、`score.json`：12轨MIDI与可编辑总谱；`refinement/`为更新的纯钢琴参考和未提交模板。

所有编排WAV仍为60秒、48kHz、PCM24，并用共同线性增益导出。261项检查、8项回归测试与独立MIDI核对通过。相邻章节古筝平均RMS约−2.86／−0.44 dB，笙进入飞天约+0.03 dB；全部组合及总线无真峰值削波，全编制−18.4 LUFS、−1.4 dBTP。详细分轨表与导入方法见 [v6使用说明](piano-v6/README.md)。

v6音频与总谱保留用于比较；木块误删及琵琶噪声在v7中修正，当前脚本面向v7。

## piano-v5：保留的敦煌乐舞与重点乐器版

保留 v4 开头的核心动机，重新组织乐句、疏密、奏法和乐器分工。九色鹿段保留钢琴呼唤、倚音与回旋；莲池让古筝以短琶音和主题问答成为前景；佛像让笙以呼吸式长句成为前景，和声换动减少，钢琴低音保持独立完整；飞天让琵琶以弹挑句、短轮奏与更宽的主题再现成为前景。先前加入的乐器在后续章节减密，钢琴在展示乐句处让出音区与起音空间。

主轨增加 VCSL 的真实手摇钟铃、木块和轻击锣录音，用作稀疏金石与击节衬托；3+3+2八分音符重音是现代舞乐编排，拍号和主拍点仍为4/4、100 BPM。辅助录音按实际乐器名称记录，不称作复原羯鼓、古方响或真实古磬。本轮没有采用新增气息乐器。

- `piano-v5/piano-preview.mp3`、`full-preview.mp3`：完整主轨与全编制试听。
- `piano-v5/stems/`、`mixes/`：四条60秒、48kHz、PCM24分轨与八种组合，共用线性增益。
- `piano-v5/score.json`、`score.mid`：总谱、章节与小节标记，以及旋律／重点声部角色和展示窗口。
- `piano-v5/verification.json`、`midi-verification.json`、`loudness.json`：结构、组合、展示区间音量、独立MIDI与真峰值记录。
- `piano-v5/refinement/`：更新的纯钢琴参考及未提交的Cover模板，未调用付费音乐生成。

笙采用相关性匹配的循环接缝和呼吸包络；钢琴、古筝保留更长释放。琵琶短轮奏由有限真实单音采样重复触发，并非新增专业轮指采样或多次同音轮替；古筝完整按滑／揉弦也未作专业音源承诺。技术测量不能代替音色和艺术听审。

最终v5通过190项总谱／输出检查与5项回归测试。独立MIDI核对498个音符、五轨、正确拍号／节点／时长，所有note-off配对且有音高声部无同键gate重叠。八种组合经FFmpeg测量均无真峰值削波；全编制−19.4 LUFS、−1.6 dBTP。三个选定展示窗口中，古筝／笙／琵琶相对钢琴主轨RMS约+7.96／+3.85／+6.44 dB；这是局部平衡测量，不等于整章响度或艺术听审结论。录音、演奏法自然度与四章听感仍待用户试听。

v5音频与总谱保留。当前脚本已更新为v7，首次取得辅助录音可运行`python3 Tools/Music/fetch_auxiliary.py`。

辅助样本7个，约13.7MB，来自 [VCSL](https://github.com/sgossner/VCSL) 的固定commit `c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e`，CC0。来源、逐文件Git blob SHA-1与SHA-256见 `auxiliary-samples/sources.json`，许可全文见 `auxiliary-samples/LICENSE-VCSL.txt`。只取所选样本，未下载完整音源库。风格参考与已接受方案见[敦煌编曲计划](https://chatgpt.com/space/page_c6b99c1464bc8191bc0555b6cfd527fd)。

## piano-v4：保留的小节对齐版

修正原先 26／40 秒的和声、重音、配器切换和 MIDI 标记，将它们统一到 26.4／40.8 秒。延长莲池末尾收束及佛像末尾上行句；蓄势鼓点整体后移 0.8 秒，呼吸为 26.2–26.4、40.6–40.8 秒，保留余音。40.8 秒宽和弦落在新小节第一拍，高潮主题从 41.4 秒第二拍接入，后续乐句相应顺延并在 60 秒内收束。保留 v3 音频用于比较。

- `piano-v4/piano-preview.mp3`、`full-preview.mp3`：钢琴主轨与全编制试听。
- `piano-v4/stems/`、`mixes/`：四条分轨、八种组合，精确 60 秒、48 kHz、PCM24。
- `piano-v4/score.json`、`score.mid`：总谱包含 4/4 拍号、连续小节网格和正确章节标记。
- `piano-v4/verification.json`、`midi-verification.json`、`loudness.json`：技术验证、独立 MIDI 解析和真峰值测量。
- `piano-v4/refinement/`：更新后的纯钢琴参考与谱乐 Cover 模板，模板同步使用 12／26.4／40.8 秒；未提交付费生成。

已通过 114 项技术检查，包含小节对齐、正确入场前静音、转场与八种线性组合；旧节点、呼吸中起音、笙过早入场三个负例均被拒绝。独立 MIDI 核对通过；八种组合无真峰值削波，全编制 −17.7 LUFS、−1.5 dBTP。旋律与音色仍以用户听审为准。

v4音频与总谱保留为历史产物；当前脚本已生成v5，纯钢琴参考输出也转到v5目录。

## piano-v3：连贯乐句与转场试听

`piano-v3/` 是保留的上一版，使用旧 26／40 秒节点，保留 v2 的配器、调性和采样来源。钢琴由机械重复的八音句改为主题问答、莲池轻快变奏、佛像长线展开、高潮再现；增加连接音、调整音符时值与乐句力度。26／40 秒前仍短暂停止起音，但允许自然释放和混响延续；不再对全部轨道硬切为零。古筝、琵琶的入场力度逐渐展开，笙起音放缓。该旧节点已在 v4 中修正。

- `piano-v3/piano-preview.mp3`：主轨完整试听（钢琴与少量辅助敲击）。
- `piano-v3/full-preview.mp3`：全编制完整试听。
- `piano-v3/stems/`、`mixes/`：四条分轨、八种组合，均精确 60 秒、48 kHz、PCM24，沿用共同线性增益。
- `piano-v3/score.json`、`score.mid`：可编辑音符与精确章节标记；`attack_rest_windows` 表示无新起音的呼吸，区别于 `silence_windows` 完全静音。
- `piano-v3/verification.json`、`loudness.json`：技术检查与 FFmpeg 测量。技术检查通过不等于人工听审通过。

v3 已通过 102 项检查；八种组合真峰值均低于 0 dBTP，全编制为 −17.4 LUFS、−1.5 dBTP。独立解析 MIDI 确认五轨、100 BPM、60 秒以及 0／12／26／40 秒标记；注入 25.9 秒非法起音的负例被验证器正确拒绝。没有修改 Unity 或覆盖 v2 的音频。

免费本地 MusicVAE 已实际生成一个短句候选；由于保留原句较多且产生调外音、重复起音，没有采用到 v3。v3 是代码总谱改编，未声称是 Suno 或其他音频模型重制。原始模型输出、钢琴 A/B、谱乐 Cover 参考与成本结论见 [低成本改编试验](ai-refinement/README.md)。

v3 的总谱与音频为历史产物；当前编曲、参考导出与验证脚本遵循12／26.4／40.8秒节点。

## piano-v2：保留的钢琴与真实采样试听

`piano-v2/` 保留上一版音频供对比：钢琴主轨、古筝、笙、琵琶。四轨都是精确 60 秒、48 kHz、24-bit 立体声 WAV；后加入声部有完整前置静音，可直接同步相加。八种组合共用同一线性增益。

- `piano-v2/piano-preview.mp3`：只有主轨的完整试听。
- `piano-v2/full-preview.mp3`：全部乐器按时进入的完整试听。
- `piano-v2/stems/`：四条独立 WAV。
- `piano-v2/mixes/`：全部八种 WAV 组合。
- `piano-v2/score.json`、`score.mid`：可编辑总谱，三个精确章节标记；MIDI 的古筝／笙／琵琶 GM 分配仍只是试听替代，不代表真实音色。
- `piano-v2/verification.json`、`loudness.json`：文件／分轨重建检查和各组合响度／真峰值测量。

钢琴为 Alexander Holm 的 Salamander Grand Piano v3 真实录音：从原库选用 40 个 48 kHz 无损 FLAC（两个力度层，按小三度分区），使用公开 SFZ 的起音偏移与调音值。许可 [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)，来源 [sfzinstruments/SalamanderGrandPiano](https://github.com/sfzinstruments/SalamanderGrandPiano)，重映射 kinwie、调音表 Markus Fiedler。保留自然钢琴衰减，按音符时长控制释放。

古筝为 nanliu_music 的 [GUZHENG - instrument- Single Note - Sound](https://freesound.org/people/nanliu_music/sounds/847157/)，CC0。当前使用作者页面公开的 HQ MP3 预览，不是需要登录下载的原始 WAV。它包含 A3/C3 两个独立拨弦，已去低频杂讯、校音、裁去起音前静音和移调；古筝总谱放在较低音区，减少大跨度移调并与钢琴、琵琶错开。

笙、琵琶沿用下文真实录音实验切片。四件主要乐器均来自真实录音；只有鼓、木质敲击和金石点缀为合成。此版不是深度多力度民乐音源的成品承诺：古筝只有两个根音，笙依赖短片段循环，琵琶片段较短，音色自然度仍需听审。未把其他乐器或合成拨弦标成古筝。

Kong Audio GuZheng Classic 的免费 macOS 库与播放器已下载至缓存，成功只读解包，插件元数据可加载；包内许可明确要求取得授权码后使用。当前未申请账号、未激活，未使用其音色出音频、未抽取其采样；也没有向厂商发送邮件。安装包仅解包在缓存，没有安装到系统插件目录，磁盘映像已卸载。

v2 原阶段通过 85 项验证，包括钢琴配器、无重复按键起音、进入时间、共同留白、精确样本数、八种混音线性重建与无采样削波。另逐一测量八种 WAV 的真峰值，均未削波；全编制版本为 −17.4 LUFS、−1.5 dBTP。独立解析 MIDI 确认 100 BPM、五轨、60 秒结束。未进行人工听审。实际钢琴采样逐文件 SHA-256 见 `piano-v2/piano-sample-receipt.json`。v2 总谱与音频保留为历史产物，曾用更新后的验证器复核通过86项（新增音符时长检查）。

## code-v1：历史结构试听

历史 `code-v1/` 使用原创总谱和 NumPy 加法／模态合成。当前生成脚本已更新为上文钢琴版，不再生成此旧配器；旧音频保留供比较。四轨都是完整 60 秒、48 kHz、24-bit 立体声 WAV，延后进入的声部保留前置静音。

- `code-v1/stems/`：主轨与三个可叠加声部。
- `code-v1/mixes/`：`1`、`1+2`、`1+3`、`1+4`、`1+2+3`、`1+2+4`、`1+3+4`、`1+2+3+4`。
- `code-v1/score.json`：可编辑音符事件、统一和声、拍点、进入时间及生成来源。
- `code-v1/score.mid`：100 BPM、五轨 MIDI（含指挥轨）；GM 音色分配仅为试听替代。
- `code-v1/base-preview.mp3`、`full-preview.mp3`：便于试听的有损副本，精确同步以 WAV 为准。

此版用来检查旋律／章节结构与分轨叠加，**不是已经达到真实民乐音色要求的成品**。没有使用外部音乐模型或采样。全部组合共用一个线性增益，没有逐版本归一化或非线性总线处理。

旧版的 83 项检查记录见 `code-v1/verification.json`。检查包括每轨精确样本数、进入前静音、共同留白、所有组合的线性重建、转场可听能量与无采样削波。100 BPM 根据总谱／时间网格核验，未宣称音频节拍跟踪器测量；艺术质量、音色真实性仍需听审。另用 FFmpeg ebur128 测得旧版全编制 WAV 为约 −13.6 LUFS、−1.5 dBTP。

## sample-tests：真实录音可用性试听

`Tools/Music/sample_audition.py` 从公开录音截取少量音符，输出 9 个切片与笙／琵琶各 9 秒测试。来源、切点、根音、处理方式和 SHA-256 见 `sample-tests/sources.json`。

这些是音源可行性实验：笙是短单声道有损录音，需要循环延长；琵琶是研究数据中的处理后分弦录音，只有两个根音和较短衰减。不能按专业多力度、轮替、完整奏法采样库承诺质量。

## 音源调查（2026-11-29）

| 对象 | 原始来源 | 确认结果 |
| --- | --- | --- |
| 笙 | [S099001：Soprano Sheng Chromatic Scale](https://commons.wikimedia.org/wiki/File:Soprano_Sheng_Chromatic_Scale.ogg) | 作者自录，CC0；17 秒、44.1 kHz 单声道 Ogg。已下载并裁切测试；覆盖和录音质量有限。 |
| 琵琶 | [PipaSet 预览](https://zenodo.org/records/6760047) | Zenodo API 标注 CC BY 4.0。预览包是曲目及分弦标注，不是现成单音库。已提取对应 E4/E5 事件用于测试。 |
| 箜篌 | [Ample China Konghou](https://www.amplesound.net/en/pro-pd.asp?id=45) | 真正孔雀型箜篌采样，7.5 GB、多种奏法；商业产品。官网中文购买页本次显示 559 元（原价 699），未购买、未安装。 |
| 笙专业备选 | [Soniccouture Sheng Khaen Sho](https://www.soniccouture.com/en/g62-sheng-khaen-sho/in-detail/) | 真实笙采样，含呼吸控制；商业产品，未购买、未安装。 |
| 主轨辅助音源 | [Versilian VCSL](https://github.com/sgossner/VCSL) | 作者 CC0 通用真实采样库，可调查木管／打击；尚未下载。未将普通竖琴当箜篌。 |
| CCMUSIC CTIS | [项目页](https://ccmusic-database.github.io/database/ctis.html) | 有详细乐器奏法数据，但申请表有研究使用条件，未作为可自由用于游戏的音源采用。 |
| FolkMusic | [Zenodo](https://zenodo.org/records/8012071) | CC BY 4.0，含笙与琵琶，但 5.6 GB、3 秒 MP3 演奏片段，非逐音符音源；未下载。 |

PipaSet 原始 RAR 692,875,457 字节。本次下载约前 30 MB 后停止，缓存明确命名 `.partial.rar`；所选成员由 libarchive 成功读取，不宣称整包 MD5 已验证。原大包前缀、抽取的研究录音保存在 `~/.cache/wall-dance-music/`，没有整包加入游戏资产。

## 署名

笙：S099001，Soprano Sheng Chromatic Scale，CC0 1.0。已裁切、去直流／低频杂讯、淡入淡出、调整增益；测试中使用交叉淡化重复。

琵琶：Yuancheng Wang、Yuyang Jing、Wei Wei、Dorian Cazau、Olivier Adam、Qiao Wang，PipaSet preview，DOI 10.5281/zenodo.6760047，许可 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。已从标注的分弦音频裁切，去直流／低频杂讯、淡入淡出、调整增益并移调。原曲演奏仅作为切取单音来源，未整段用于新旋律。

## 外部模型结论

[ACE-Step 1.5 官方推理文档](https://github.com/ace-step/ACE-Step-1.5/blob/main/docs/en/INFERENCE.md) 的 Base 模型支持 Lego 上下文新增声部，但声部按 strings/woodwinds 等大类划分，并不保证具体民乐音色。用户已在 Remiqora 实测该模型音色与噪声不合要求，本任务不再采用 ACE-Step 作为成品方案。只读查询过官方 HF Demo 的公开配置，没有提交任何生成任务、上传音频或下载模型。

[ElevenLabs Music](https://elevenlabs.io/docs/api-reference/music/compose) 支持分段时长；[拆轨接口](https://elevenlabs.io/docs/api-reference/music/separate-stems) 的存在不等于已验证可干净独立分离箜篌、笙、琵琶。本机未配置相关 API key，未调用付费生成。

当前采用同一总谱驱动真实采样渲染，古筝已取代原箜篌声部。真实采样仍需要演奏法、力度、呼吸及自然衰减编程，不能只替换音色名称。
