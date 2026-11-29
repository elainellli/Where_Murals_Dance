# Git 协作

全员使用 Unity 6000.3.29f1，并先安装 Git LFS。macOS 可运行：

```sh
brew install git-lfs
git lfs install
```

从远程仓库克隆后，在 Unity Hub 中添加仓库目录。首次打开前运行 `git lfs pull`，确保大型资源已下载。

开始新任务前，在工作区干净时运行：

```sh
git switch main
git pull --ff-only
git switch -c codex/your-task
```

完成后检查、提交并推送自己的分支，通过 Pull Request / Merge Request 合并：

```sh
git status
git add Assets Packages ProjectSettings
git diff --cached --stat
git commit -m "Describe the change"
git push -u origin HEAD
```

如修改 Music、Tools 或文档，显式将对应路径加入暂存区。资源及其 `.meta` 必须一起提交；移动资源请通过 Unity Project 窗口操作。缓存、构建输出及个人设置由 `.gitignore` 排除，二进制素材由 `.gitattributes` 指定使用 LFS。

提前分配场景与 Prefab 的负责人，避免同时修改同一个文件。合并后在 Unity 中打开相关场景，检查引用并运行受影响的流程。提交前保存场景与项目。

远程仓库需启用 LFS，并提供足够的存储与流量额度；本地初始化时全部资源约 4.25 GiB，包含历史音乐素材与导出。
