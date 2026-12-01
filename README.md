# 鼠鼠最优数值边框（Rat Stat Borders）

《深空当铺：可能是偷的》（Probably Stolen）的玩家模组。使用游戏正式版原生模组格式，不需要 MelonLoader。

## 功能

比较存档里所有**存活**老鼠的六项数值，**公鼠、母鼠分开比较**，把每项数值在各自性别里最优的那只老鼠的图标用对应颜色的边框圈出来：

| 数值 | 边框颜色 | 方向 |
| --- | --- | --- |
| 生长速度 | 橙 | 越高越好 |
| 预期产仔数 | 黄 | 越高越好 |
| 免疫力 | 绿 | 越高越好 |
| 饥饿速度 | 青 | 越低越好 |
| 寿命 | 蓝 | 越高越好 |
| 最大健康值 | 紫 | 越高越好 |

- 数值取游戏 tooltip 里显示的**表达值**（`GeneticHelper.GetExpressedValue`），不是单条等位基因。
- 每项数值在公鼠、母鼠里各选一只，所以同一项最多有两块边框（一公一母）。
- 同一只老鼠有多项最优时，边框按上表顺序从上到下分成多条色带。
- 老鼠死亡或不再是最优后，边框会自动撤掉；新出生/买入的老鼠最多约 2 秒内参与比较。
- 店铺墙壁上有一个按钮，点击循环切换三种模式：
  - `BEST`（绿）：每项每个性别只标一只最优；
  - `ALL`（黄）：每项达到最高值的所有老鼠都标出来（并列的全部显示）；
  - `OFF`（灰）：关闭功能并撤掉所有边框。

## 并列时怎么选

`BEST` 模式下，同一性别内某一项数值相同时，按上表顺序继续比较其余五项（饥饿速度仍然越低越好），
六项全部相同才用物品唯一 ID 做最后兜底，保证每项在每个性别里只有一只老鼠被标出。
`ALL` 模式不做这种取舍，直接把该项最高值的所有个体全部标出。

## 安装

1. 关闭游戏。
2. 在游戏目录的 `Mods` 里新建文件夹 `RatStatBorders`。
3. 把 `manifest.xml` 和 `RatStatBorders.dll` 放进该文件夹，形成
   `Probably Stolen/Mods/RatStatBorders/manifest.xml` 与 `RatStatBorders.dll`。
4. 启动游戏，在主菜单的 Mods 菜单里启用本模组，然后重启游戏。

> Release 里的 ZIP 已经包含 `RatStatBorders.dll`，按上面的文件夹结构解压即可；
> 仓库本身只放源码，需要用下面的步骤在本机构建 DLL。

## 从源码构建

需要 .NET SDK 6.0 或更高版本，以及一份用于引用的游戏本体。在仓库根目录执行：

```bash
dotnet build -c Release -p:GameDir="/path/to/Probably Stolen"
```

也可以先设置环境变量 `PS_GAME_DIR` 指向游戏根目录（含 `Probably Stolen.exe`）。
构建产物：

```
bin/Release/netstandard2.1/RatStatBorders.dll
```

把该 DLL 和 `manifest.xml` 一起放进 `Mods/RatStatBorders/`。

## 实现说明 / 已知限制

- 比较范围是 `EmporiumEntry.GetAllOwnedItems()` 里所有带动物标签且未死亡的物品，
  包括笼子、背包、仓库等处的老鼠。
- 边框画在物品图标上；只有当前界面上可见的个体才会出现边框，放在关闭窗口里的老鼠只参与比较。
- 边框是运行时创建的额外渲染节点，不修改存档、不修改物品数值。
- 按钮是独立 uGUI 画布上的按钮（和游戏窗口同一套 UI 系统），按 `StoreUIManager.wallRenderer`
  在屏幕上的位置锚定到墙壁可见区域的上半部；取不到墙壁时退回游戏可视区域左上角。
  按钮不会存进存档，离开店铺时自动隐藏。
- 依赖游戏类型：`HusbandryHelper`、`GeneticHelper`、`EmporiumEntry`、`GameItemElement`、`TreeNodeRender`、`StoreUIManager`。
  如果游戏大版本改了这些类型，需要相应更新。
