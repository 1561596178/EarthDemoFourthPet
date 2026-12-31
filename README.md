# EarthDemoFourthPet

一个面向《Earth Fighter Demo》（地球勇者）的 MelonLoader 运行时扩展：在保留原版三个出战槽的基础上，以通用的“原生 3 槽 + N 个额外槽”模型增加更多可出战、可跟随的跟屁虫。原计划是等待正式版上线，开放创意工坊后提交为mod，但作者可能忙于工作，短期内地球勇者只有一个demo存在，所以此mod作为实验性项目存在，我也相信作者正在准备更新正式版。正式版上线以及创意工坊上线后本mod将会在创意工坊进行更新。

> **非官方 Mod · 实验性修改**
>
> 本项目与《Earth Fighter Demo》开发者、发行商及 Steam 无关。仓库仅包含 Mod 自身源码、文档与许可证，不包含游戏本体、游戏 DLL、游戏美术/资源、MelonLoader 或游戏专属代理程序集。

## 免责声明与使用风险

- **先备份存档。** 使用前请备份存档文件（如 `SaveV04`），并保留可恢复的副本。
- **先停用，再卸载。** 卸载或删除 Mod 前，先按 `F9` 停用额外槽，再让游戏正常保存一次；确认额外槽宠物都已回到仓库后，才删除 Mod。否则原版游戏可能读不到仍在额外槽的宠物，造成宠物“消失”。
- **可能失效或损坏数据。** 本 Mod 通过 Harmony Hook 接入特定版本的游戏方法。游戏或 MelonLoader 更新后，可能失效、崩溃，或出现经验、库存、存档异常。
- **不含游戏素材，也不代表官方。** 本仓库不提供游戏本体、游戏 DLL、美术素材或 MelonLoader 程序集；使用者需自行合法获取游戏与加载器。第三方组件受其各自许可证约束。

## 功能

- 原生 3 槽 + 可配置数量的额外槽（`MaxExtraSlots`），默认额外 1 槽（第 4 只）。
- 顶部 HUD 分页：每页显示 `PageSize`（默认 2）只，`T` 切换页面。
- 仓库出战栏分页与完整拖拽兼容：
  - 从仓库拖宠物到额外槽上阵；
  - 把额外槽宠物拖回仓库下阵；
  - 拖到已有额外槽上完成替换；
  - 仓库库存通过原版 `PickPet` / `StorePet` / `PutPet` 同步。
- 额外槽宠物可以正常重进游戏恢复（依据 `ExtraPetSlots.json` 中已配置的 `ExtraPetIds`）。
- 空槽不会自动从仓库补宠；只有拖拽或明确按 `F8` 才会放入宠物。
- 战后经验结算：额外槽按原版公式获得经验、升级、进化补差并写回配置。
- 结算页面分页：额外槽宠物拥有自己的结算结果行；多页时显示“按 T 显示下一页”提示。
- 阵亡/复活逻辑与原版对齐：冷却公式、`Time.deltaTime` 倒计时、自动复活、`RecoverBattlePet` 恢复、`MakeAllPetDie` 召回处理。

## 环境要求

- Windows x64
- 《Earth Fighter Demo》/ earthwarrior0906（Unity `2021.3.6f1`，IL2CPP）
- [MelonLoader v0.7.5 x64](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5) 或兼容版本
- .NET 6 SDK（或更新的可构建 `net6.0` 的 SDK）

> 首次安装通用 MelonLoader 后，至少启动一次游戏，让它联网下载 Cpp2IL / UnityDependencies 并生成 `MelonLoader/Il2CppAssemblies/`。源码编译依赖这些生成的代理程序集。

## 构建

先确认游戏根目录下已有：

```text
<GameDir>/MelonLoader/net6/MelonLoader.dll
<GameDir>/MelonLoader/net6/0Harmony.dll
<GameDir>/MelonLoader/net6/Il2CppInterop.Runtime.dll
<GameDir>/MelonLoader/net6/Il2CppInterop.Common.dll
<GameDir>/MelonLoader/Il2CppAssemblies/Assembly-CSharp.dll
<GameDir>/MelonLoader/Il2CppAssemblies/Il2Cppmscorlib.dll
<GameDir>/MelonLoader/Il2CppAssemblies/UnityEngine.*.dll
```

在仓库根目录执行（PowerShell）：

```powershell
dotnet build .\EarthDemoFourthPet.csproj -c Release -p:GameDir="E:\SteamLibrary\steamapps\common\Earth Demo"
```

也可以直接指定 MelonLoader 目录：

```powershell
dotnet build .\EarthDemoFourthPet.csproj -c Release -p:MelonLoaderDir="D:\Games\Earth Demo\MelonLoader"
```

构建产物：

```text
bin\Release\EarthDemoFourthPet.dll
```

将 DLL 放到游戏根目录的 `Mods/` 下即可。

## 安装

1. 退出游戏。
2. 在游戏根目录安装 [MelonLoader v0.7.5 x64](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5) 或兼容版本（`winhttp.dll` + `MelonLoader/`）。
3. 启动一次游戏，等待 IL2CPP 代理生成完成。
4. 把编译产物或 [Release](https://github.com/1561596178/EarthDemoFourthPet/releases/tag/0.81) 中的 `EarthDemoFourthPet.dll` 放到 `<GameDir>/Mods/`。
5. 启动游戏，MelonLoader 控制台应显示：

```text
EarthDemo Fourth Pet v0.8.1
1 Mod loaded
[EarthDemo_Fourth_Pet] Extra Pet loaded. ...
```

## 配置

首次启动自动生成 `UserData/ExtraPetSlots.json`：

```json
{
  "SchemaVersion": 3,
  "Enabled": true,
  "PageSize": 2,
  "MaxExtraSlots": 1,
  "ExtraPetIds": [""]
}
```

- `SchemaVersion`：当前为 3。
- `Enabled`：是否启用额外槽。
- `PageSize`：每页显示多少个槽位（1–6）。
- `MaxExtraSlots`：额外槽数量（0–16），总槽数 = 3 + 该值。
- `ExtraPetIds`：额外槽对应的宠物 ID，例如 `pet-ball-2-60`；空字符串表示空槽，不会自动补宠。拖拽或 `F8` 后会写回这里，经验结算后也会更新为新 ID。

如果检测到旧版 `UserData/FourthPet.json`（v0.2 之前的配置），会自动迁移。

## 操作

| 按键/操作 | 功能 |
| --- | --- |
| `T` | HUD / 仓库出战栏 / 结算页同步翻页（每页 `PageSize` 个，默认 2 个） |
| `F8` | 手动把当前选中的额外槽切换到下一只仓库候选 |
| `F6` | 当 `MaxExtraSlots > 1` 时，切换 `F8` 的目标额外槽 |
| `F9` | 启用/停用全部额外槽（停用会把额外槽宠物放回仓库） |
| `F7` | 将当前 UI 层级写入日志，便于排障 |
| 鼠标拖拽 | 仓库右侧宠物 ↔ 额外槽面板；拖回仓库可下阵，拖到已有槽可替换 |

## 代码结构

| 文件 | 职责 |
| --- | --- |
| `Core.cs` | 主入口：额外槽状态、生成/回收、HUD/仓库/结算页分页、经验结算、复活逻辑 |
| `Config.cs` | 配置读写、旧配置迁移、范围校验 |
| `Models.cs` | `ExtraPetSlot`、`HudSlotView` 等运行时模型 |
| `Hooks.cs` | Harmony 补丁：`Slot.Update` 上下文、`ChangeBattlePet` / `ClearBattlePet` 重定向、`ShowSettleUi`、`RecoverBattlePet`、`MakeAllPetDie` |
| `EarthDemoFourthPet.csproj` | 可通过 `GameDir` / `MelonLoaderDir` 覆盖引用路径的工程文件 |

### 实现要点

- 原版只有 3 个原生槽和 3 套状态字段，模组用 `ExtraPetSlot` 列表维护额外槽，不修改游戏存档结构。
- 仓库的额外槽是克隆完整“出战-N”面板，内部 `Slot` 复用原版 `battlePet_3` 的拖拽逻辑；`Slot.Update` 前缀记录当前操作是否来自克隆件，再把 `ChangeBattlePet` / `ClearBattlePet` 重定向到额外槽。
- 顶部 HUD 和结算页的额外行也是克隆原版第三行，但由模组自己的分页逻辑管理布局和位置。

## 已知限制

- 额外槽复用原版第 3 个跟随类型和 AI；游戏本身只有 3 个这样的枚举/配置。
- 额外槽的复活冷却缩减复用原生第 3 槽的 `stoneModify_cdDown_3`。
- 结算页额外行直接显示最终值，没有原版三行那样的逐项滚动动画。
- `F8` 候选来自仓库 `petList`；原版只允许通过界面拖动/恢复操作，其他系统的边界情况尚未完整测试。

## 贡献

欢迎提交 Issue 或 Pull Request。提交前请确认：

1. 没有提交游戏本体、MelonLoader 程序集或 `MelonLoader/Il2CppAssemblies`；
2. 没有提交个人 `UserData/`、存档或日志；
3. 代码能按上面的 `dotnet build` 命令编译通过。

## License

[MIT](LICENSE)
