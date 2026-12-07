# Lumen2D —— 2D 昼夜亮度系统（内置渲染管线）

不依赖任何游戏代码，可以整个文件夹拷到别的项目里用。

## 原理
- **天空光**（`LumenSky`）：按当天分钟算天空亮度和颜色。太阳下山（`duskStart`）开始变暗，到 `duskEnd` 全黑；日出反过来。天气通过 `ILumenEnvironment.DaylightMultiplier`（白天）和 `NightSkyLevel`（夜里的月光）影响。
- **区域**（`LumenZone`）：这片地方能吃到多少天空光（`skyExposure`：室外 1，室内看窗户，洞穴深处 0）和最低亮度 `ambientFloor`。没有天光也没有灯的地方几乎看不见。
- **光源**（`LumenLight`）：圆形或扇形。`Always` 一直亮；`NightOnly` 天暗了才亮（路灯、灯笼）；`SkyDriven` 亮度跟着天空走（窗户、洞口透进来的光）。可以闪烁。
- **画面**：一台光照相机把光源叠加进低分辨率光照贴图，全屏面片把画面乘以（环境光 + 光照）。UI（Screen Space Overlay）不受影响。
- **玩法**：`LumenManager.Instance.SampleVisibility(pos)` 返回某点能见度 0–1，和画面用同一套衰减公式。可以用来判断“看不看得见这个东西”“守卫看不看得见玩家”。

## 用法
1. 主相机挂 `LumenManager`。
2. 游戏实现 `ILumenEnvironment`（当天分钟、天气倍数、夜空亮度），赋给 `LumenManager.Instance.Environment`；不接的话放一个 `LumenSimpleClock` 也能跑。
3. 每个区域放一个 `LumenZone`，切换区域时调用 `LumenManager.Instance.SetZone(zone)`（或给 zone 填 `bounds` 让它按镜头位置自动选）。
4. 灯、窗户、手电等放 `LumenLight`。手电：`shape = Cone`，每帧设置 `direction`，用 `on` 开关。

## 注意
- 光源渲染在 `lightLayer`（默认 31 号层），主相机会自动排除这一层。
- 光照贴图上下颠倒时勾选 `flipY`（个别图形 API）。
- shader 放在 `Runtime/Resources/Lumen2D/`，打包时会自动带上。
