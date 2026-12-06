# 地图碰撞制作流程（美术底图 + 可行走遮罩）

每个区域 = 一张美术地图 + 一张同尺寸的可行走遮罩（白 = 可走，黑 = 不可走）。

## 修改或新增区域
1. 在 `<area>_walk.py` 里用像素坐标（左上角为原点）编辑多边形：
   - `WALK`：可行走区域
   - `BLOCK`：在可行走区域里挖掉的障碍（木箱、栏杆、电线杆底座等）
   - `SPAWNS`：出生点
2. 用 `grid.py` 给地图画坐标网格，方便读坐标：
   `python3 grid.py <地图> out.jpg 0 0 1086 740`
3. 生成遮罩和叠加预览，检查绿色（可走）是否贴合画面：
   `python3 render.py <地图> <area>_walk <预览>.jpg`
4. 在 `build_areas.py` 里设置 PPU、镜头大小、出口、NPC 和调查点位置，运行后生成 `areas.json`，
   并检查所有点都在可走区域内（输出 `problems: []`）。
5. 把遮罩放到 `Assets/_TideEcho/Art/Maps/Collision/`，`areas.json` 放到 `Assets/_TideEcho/Data/`。
6. Unity 菜单 `Tide Echo/Map/Build Areas From Painted Maps`，检查后保存场景。

## 小范围微调
直接在 Unity 的 Tile Palette 里对 `World/Area_<id>/Collision/Collision_Blocked` 画或擦格子即可，
不需要回到这里。但注意：重新运行 Build Areas 会按遮罩重建，手动修改会被覆盖——
大的改动请改遮罩，小的修补在场景里改后不要再重建。

## 碰撞与可达性
- 玩家只在脚底碰撞（0.5×0.26 单位，偏移 -0.34）。`BLOCK` 要框住障碍物的**整个**画面范围（箱子、木桶、栏杆、绞盘、石柱），
  不要只框下半截；只要脚能从旁边走过就行。
- 改完运行 `render.py` 生成遮罩，再运行 `reach.py` 检查：所有出生点、出口、NPC、调查点都应可达，黄色区域只允许是边缘的一两格。

## PPU 的定法
角色精灵约 0.93 单位高。PPU = 地图里一扇门（≈一个人）的像素高度 ÷ 0.93。
- 码头（02_harbor_day_map）：门约 37px → PPU 40
- 照相馆外（04_camera_shop_exterior_map）：门约 70px → PPU 75
这样不同远近的地图里，角色大小都和建筑匹配。
