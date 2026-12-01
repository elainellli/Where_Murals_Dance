# 《壁上乐舞》— 队友 Unity 上手指南（WorkBuddy 补丁）

本分支在**不改动任何核心玩法**（路线 / 碰撞 / 丝带物理 / 相机跟随）的前提下，加入两个可选增强：

1. **26.4 秒切视角转场**：切前镜头左→右、切后下→上，平滑过渡（移植自已验证的拼音版原型）。
2. **piano-v7 音乐接入**：一键把仓库自带的钢琴主旋律设为背景音乐。

---

## 一、拿到代码（只需一次）

在项目根目录执行（把 `https://github.com/qunxiang-xinghuo/Where_Murals_Dance.git` 换成你自己的 fork 也可以）：

```bash
git clone -b codex/wall-view-music-integration https://github.com/qunxiang-xinghuo/Where_Murals_Dance.git
cd Where_Murals_Dance
git lfs pull
```

> **必须执行 `git lfs pull`**：仓库里的图片、音频都是 LFS 指针（100 多字节的占位文件），
> 不拉真实数据的话 Unity 里会缺背景长卷、丝带贴图和音乐。这一步约 4.25 GiB，取决于网速。

## 二、用 Unity 打开

- 编辑器版本：**Unity 6000.3.29f1 LTS**（与原工程一致）。
- Unity Hub → Projects → Add → 选择刚刚 clone 的整个 `Where_Murals_Dance` 目录。
- 打开场景 `Assets/Scenes/Prototype.unity`（或菜单 `Wall Dance → Open Prototype`）。

## 三、点两个菜单（各一次，会保存到场景）

在 Unity 顶部菜单栏：

1. `Wall Dance → Install Piano v7 Music`
   —— 把 `Music/piano-v7/full-preview.mp3` 导入并设为背景音乐。
2. `Wall Dance → Install View Transition`
   —— 把转场组件挂到 `Wall Dance Prototype` 上并保存场景。

> 如果菜单报错 "is an LFS pointer or missing"，说明第一步的 `git lfs pull` 没成功，回去重拉。

## 四、Play 验证

- 点编辑器 Play，点 Game 窗口里的「开始操作」或「自动演示」。
- 观察 **26.4 秒**（竹笛·云海分区切换点）前后的镜头：
  - 切换**前** 1 秒：镜头轻微左→右平移。
  - 切换**后** 1 秒：镜头轻微下→上平移。
- 想对比原版：选中 `Wall Dance Prototype`，在 Inspector 里取消勾选 `Enable View Transition`。

## 五、跑验证（可选）

菜单 `Wall Dance → Validate Prototype` 会做 60 项检查并完整跑 60 秒。
**验证前请先取消勾选 `Enable View Transition`**：验证脚本会检查相机高度固定为 5.4，
而转场在 26.4 秒附近会临时偏移镜头，开着会让那一条断言失败（不代表玩法有问题）。

## 六、整合给主仓库

本分支已作为 PR 提交到上游：`https://github.com/elainellli/Where_Murals_Dance/pull/1`
由上游 owner review / merge 即可。合并后主仓库就自带这两个菜单和转场组件。

---

## 不在本补丁范围内（仍待办）

- 九色鹿开场动画：素材审核通过后另开 PR。
- 丝带重新设计：设计定稿后另开 PR（替换 `Assets/丝带.png` 即可，无需改代码）。
- 真机触屏测试、物理鼠标点击测试：README 原已列出的两项人工复核。

有任何报错，把 Unity Console 的截图发回即可。
