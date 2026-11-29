# 采样署名与处理记录

钢琴：Alexander Holm，Salamander Grand Piano v3，许可 [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)。来源：[sfzinstruments/SalamanderGrandPiano](https://github.com/sfzinstruments/SalamanderGrandPiano)。重映射kinwie，调音表Markus Fiedler。本项目选用40个无损录音、两个力度层，应用起音偏移及调音，重采样、移调并按总谱控制时值与释放。

古筝：nanliu_music，[GUZHENG - instrument- Single Note - Sound](https://freesound.org/people/nanliu_music/sounds/847157/)，CC0。本项目使用作者公开HQ MP3预览中的两个拨弦，裁切、去低频杂讯、调音、移调和包络处理；不是原始无损WAV或完整多奏法音源。

笙：S099001，[Soprano Sheng Chromatic Scale](https://commons.wikimedia.org/wiki/File:Soprano_Sheng_Chromatic_Scale.ogg)，CC0。本项目裁切单音、去低频杂讯、调整增益，使用相关性匹配的循环接缝、移调与呼吸包络。

琵琶：Yuancheng Wang、Yuyang Jing、Wei Wei、Dorian Cazau、Olivier Adam、Qiao Wang，PipaSet preview，DOI [10.5281/zenodo.6760047](https://doi.org/10.5281/zenodo.6760047)，许可 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。本项目从标注的处理后分弦研究音频裁切E4／E5事件，去低频杂讯、调整增益、移调、包络处理并按新总谱触发；v7按根音频率定向清理低频残留，保留根音／谐波；取消密集单音重复，使用正常弹挑乐句。

手摇钟铃、木块、轻击锣：Versilian Studios LLC／Sam Gossner及VCSL贡献者，[VCSL](https://github.com/sgossner/VCSL)，CC0，固定commit `c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e`。选择7个录音，解码为48kHz单声道、裁去起音前静音、归一化、钟铃移调、包络与声像处理。逐文件来源和哈希保存在原始采样文件夹的`sources.json`，许可全文为`LICENSE-VCSL.txt`。

低鼓、轻沙响、方响式高音重拍、磬式长音由本项目代码合成；不作为真实历史乐器采样。所有声部含各自的线性立体声反射与统一末尾淡出，便于独立相加。

## Eamon Pipa — recorded tremolo
Source: https://www.pianobook.co.uk/packs/pipa/
Author: Eamon; version 1.0 (2023-01-21). User-provided download.
Pianobook EULA: https://www.pianobook.co.uk/terms-conditions/
A4 medium samples: silence trim, sub-fundamental cleanup, duration-preserving pitch shift, gain and envelope.
Original recordings are not redistributed in this export.
