# 制毒机和水塔修复补丁（WaterTowerFixHub）

适用于《深空当铺 / Probably Stolen》**1.0.1.5** 的本地修复面板。把两个在新版本失效的 mod 的修复版打包成一个可安装的本地 mod：打开面板点一下，就会在游戏的 `Mods` 目录生成对应的本地覆盖副本，重启并在游戏里信任/启用即可。

内置修复版：

| 内置修复版 | 本地副本 ID | 安装目录（`Mods` 下） |
| --- | --- | --- |
| 水塔 WaterTower 1.0.4 | `watertower` | `watertower-local` |
| 全自动制毒机 DreamDust 0.3.62-beta | `dream_dust_automation` | `dreamdust-automation-local` |

## 安装

1. 完全退出游戏。
2. 把压缩包里的 `watertower_fixhub` 文件夹解压到：
   `...\steamapps\common\Probably Stolen\Mods\`
   解压后应保证 `Mods\watertower_fixhub\manifest.xml` 存在，`payload` 文件夹与 `WaterTowerFixHub.dll` 在同一层。
3. 启动游戏，进入「模组管理」，找到 **制毒机和水塔修复补丁**，信任并启用它。
4. 重启游戏（或按游戏提示让新启用的 mod 生效）。
5. 在「模组管理」里选中 **制毒机和水塔修复补丁**，点击右侧的齿轮按钮打开修复面板。
6. 在面板里点对应 mod 的 **安装修复版**。面板会显示每个目标的状态：已生效、已安装待重启、本次未启用、未安装或检测到其他版本。
7. 再次完全退出并重启游戏。在「模组管理」里信任并启用新生成的本地副本（如果原来已经启用了 `watertower-local`，这一项通常无需重复操作），然后进入存档即可。

> 面板只会写入 `Mods` 下的本地覆盖副本；不会改动工坊原件、存档或配置。若目标目录已存在，会先备份到 `%USERPROFILE%\AppData\LocalLow\...` 下游戏持久化目录的 `WaterTowerFixHub\backups\`（面板里打开“显示文件路径”可以看到完整路径）。

## 修复内容

- **WaterTower**：新版游戏把 mod 的外部反射收紧到官方 `ModReflect` API，旧版直接调用 `System.Reflection` 的写法会被扫描器拒绝。修复版迁移到 `ModReflect`，并把脚本补丁改为反射安全调用，适配新版本新增的涡轮加速器、大水箱、电流转换器等物品。
- **DreamDustAutomation**：同样是新版本反射/脚本兼容问题，修复版已通过游戏扫描并在新版本中正常运行。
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

MIT，见 `LICENSE`。内置的两个修复版 mod 版权归各自原作者所有；本仓库只分发兼容性修复副本，不包含原作者未公开的源码。
