# 制毒机和水塔修复补丁（WaterTowerFixHub）

适用于《深空当铺 / Probably Stolen》**1.0.1.5** 的本地修复面板。把两个在新版本失效的 mod 的修复版打包成一个可安装的本地 mod：打开面板点一下，就会在游戏的 `Mods` 目录生成对应的本地覆盖副本，重启并在游戏里信任/启用即可。

内置修复版：

| 内置修复版 | 本地副本 ID | 安装目录（`Mods` 下） |
| --- | --- | --- |
| 水塔 WaterTower 1.0.4 | `watertower` | `watertower-local` |
| 全自动制毒机 DreamDust 0.3.62-beta | `dream_dust_automation` | `dreamdust-automation-local` |

## 中文安装步骤

1. **下载安装包**：打开 [Releases v1.0.0](https://github.com/Mathics-f/probably-stolen-mod-fixes/releases/tag/v1.0.0)，下载 `watertower_fixhub-v1.0.0.zip`。不要下载 `source.zip`，那是源码包。
2. **完全退出游戏**：关闭游戏窗口，并确认任务管理器里没有 `Probably Stolen.exe`。
3. **解压到 Mods 目录**：把压缩包里的 `watertower_fixhub` 文件夹解压到游戏目录的 `Mods` 下，例如：
   `D:\steam\steamapps\common\Probably Stolen\Mods\`
   解压后应保证下面这些路径存在：
   - `Mods\watertower_fixhub\manifest.xml`
   - `Mods\watertower_fixhub\WaterTowerFixHub.dll`
   - `Mods\watertower_fixhub\payload\`（与 DLL 在同一层）
4. **启动游戏并信任修复面板**：进入「模组管理」，找到 **制毒机和水塔修复补丁**，点击信任并启用它。
5. **重启游戏**：按游戏提示重启；如果启用后没有提示，也请完全退出再启动一次，让刚启用的修复面板 mod 载入。
6. **打开修复面板**：在「模组管理」里选中 **制毒机和水塔修复补丁**，点击右侧的齿轮按钮。
7. **安装对应的修复版**：在面板里找到要修的 mod，点击 **安装修复版**。面板会显示每个目标的状态：已生效、已安装待重启、本次未启用、未安装或检测到其他版本。
8. **重启并启用本地副本**：再次完全退出并重启游戏。在「模组管理」里信任并启用面板新生成的本地副本（水塔是 `watertower-local`，制毒机是 `dreamdust-automation-local`；如果原来已经启用了对应副本，通常无需重复操作），然后进入存档即可。

> 修复面板只会在 `Mods` 下生成或更新本地覆盖副本，不会改动工坊原件、存档或配置。若目标目录已存在，会先备份到 `%USERPROFILE%\AppData\LocalLow\...` 下游戏持久化目录的 `WaterTowerFixHub\backups\`（面板里打开“显示文件路径”可以看到完整路径）。

## 修复内容

- **WaterTower**：新版游戏把 mod 的外部反射收紧到官方 `ModReflect` API，旧版直接调用 `System.Reflection` 的写法会被扫描器拒绝。修复版迁移到 `ModReflect`，并把脚本补丁改为反射安全调用，适配新版本新增的涡轮加速器、大水箱、电流转换器等物品。
- **DreamDustAutomation**：新版本扫描器的 `threads` 规则拒绝跨 MonoBehaviour 启动协程；修复版新增自托管协程宿主并替换相关调用，已通过游戏扫描并在新版本中正常运行。
- 本仓库中的两个修复版 DLL 均为原 mod 的兼容性修复；工坊原件不会被修改。

## 为什么压缩包里会有额外的 DLL

游戏扫描器禁止 mod 在活动程序集旁边携带未声明的 DLL。`manifest.xml` 中通过 `<VersionBuilds>` 把内置修复版声明为仅面向 `99.0.0` 及以上的非活动构建：在当前 1.0.x 游戏里它们只作为数据文件被扫描、不会加载，只有修复面板会读取并复制它们；当游戏版本达到 99.0.0 时该构建才会成为活动构建。这样不需要绕过扫描器的任何检查。

## 从源码构建

需要：

- Visual Studio 2022 的 Roslyn `csc.exe`（或通过 `-CscPath` 指定路径）
- 游戏安装目录的 `Probably Stolen_Data\Managed`（或通过 `-ManagedDir` 指定）

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 `
  -ManagedDir 'D:\steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed'
```

构建脚本会在 `%TEMP%\wt-fixhub-build` 暂存并用游戏自带程序集编译，输出到 `dist\watertower_fixhub\` 并重新打包 `dist\watertower_fixhub-v1.0.0.zip`。

## 目录

```
manifest.xml          修复面板 mod 的清单
src/WaterTowerFixHub.cs
payload/              随包携带的两个修复版（不参与当前版本加载）
build.ps1             编译与打包脚本
dist/                 本地构建产物与发布压缩包（不提交到仓库）
```

## 许可

MITNC-1.0（MIT + NO CLAUDE，源码可用协议，排除 Anthropic, PBC 及关联方），见 [`LICENSE`](LICENSE)。内置的两个修复版 mod 版权归各自原作者所有；本仓库只分发兼容性修复副本，不包含原作者未公开的源码。
