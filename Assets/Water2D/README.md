# Water2D

给手绘 2D 地图（俯视角 / 斜俯视角）里的水面加上动态效果。不依赖任何游戏代码，整个文件夹复制到别的 Unity 项目就能用（Built-in 渲染管线）。

**水面本身：**
- **折射：** 原画上的水纹跟着波浪扭动。
- **焦散：** 水下细碎的光纹。
- **天光反射：** 跟着天色变化。
- **阳光碎闪：** 天越亮越明显。
- **岸边泡沫：** 在遮罩的软边上，随浪起伏。
- **雨点涟漪。**

**倒影：**
- **灯光倒影：** 灯在水面上拉出一条被小浪切碎的竖直光带，灯旁的水面闪光。需要一张光照贴图，例如 Lumen2D 的。
- **角色倒影：** 角色走到水边时，水里出现上下翻转、随波摇晃、越远越淡的倒影。

## 文件

| 路径 | 说明 |
|---|---|
| `Runtime/WaterSurface2D.cs` | 挂在地图的 SpriteRenderer 上，配一张水面遮罩 |
| `Runtime/WaterReflection2D.cs` | 挂在角色或物体上，生成水中倒影 |
| `Runtime/Water2DGlobals.cs` | 全局参数：天色、雨量、光照贴图 |
| `Runtime/WaterNoise.cs` | 程序生成的噪声贴图 |
| `Runtime/Resources/Water2D/*.shader` | 水面、灯光倒影、角色倒影三个 shader |
| `Editor/WaterMaskBaker.cs` | 按颜色从原画生成水面遮罩 |
| `Integrations/Lumen2D/` | 可选：接 Lumen2D 的光照贴图和天色。没用 Lumen2D 时删掉这个文件夹 |

## 用法

1. **准备遮罩：** 一张和地图对齐的灰度图，白色是水。边缘要柔和（模糊 8–12 像素），岸边泡沫就画在这圈渐变上。
   - 可以用 **Tools / Water2D / Water Mask Baker** 按颜色自动生成。夜景或屋顶也是蓝色的图，要用「包含矩形」限定范围，再在画图软件里修。
   - 遮罩的导入设置：sRGB 关、不生成 Mipmap、Clamp。生成工具会自动设好。
2. **挂水面：** 在地图的 SpriteRenderer 上加 `WaterSurface2D`，填 `waterMask`，用 `ApplyPreset` 或 Inspector 调外观。
   - 预设有 `SeaDay`、`SeaNight`、`CavePool`、`Pond`。
3. **挂倒影：** 在角色上加 `WaterReflection2D`。
4. **（可选）全局参数：** 每帧设置一次。

```csharp
Water2DGlobals.SetSky(skyColor, brightness01);   // 天光反射和碎闪的强弱
Water2DGlobals.SetRain(isRaining ? 1f : 0f);      // 雨点涟漪
Water2DGlobals.SetLightTexture(lightRT, flipY);   // 屏幕空间光照贴图 → 灯光倒影
```

用 Lumen2D 的话，在主相机上加 `LumenWaterBridge`，这三项会自动设好。

## 排序

| 层 | 排序 | 说明 |
|---|---|---|
| 水面层 | 地图排序 + `surfaceOrderOffset`（默认 +1） | 画在角色之下 |
| 灯光倒影层 | `overlaySortingLayer` / `overlayOrder`（默认 Default / 30001） | 加法叠加，要排在全屏光照合成之后（Lumen2D 的合成是 30000），这样夜里没被照亮的地方也能看到灯的倒影 |
| 角色倒影 | 源 Sprite 排序 + `orderOffset`（默认 −1） | 只在当前水面遮罩里显示 |

## 小贴士

- **水不动、全黑或画成方块：** 先看 Console 有没有「找不到 shader」。shader 必须在 `Resources/Water2D/` 下，打包时才会被带上。
- **泡沫太宽或太窄：** 调 `foamWidth`，或者重新生成遮罩时改柔化半径。
- **倒影位置不对：** 倒影以源 Sprite 的最低点为镜面。角色脚下有阴影或留白时，用 `mirrorOffset` 微调。
