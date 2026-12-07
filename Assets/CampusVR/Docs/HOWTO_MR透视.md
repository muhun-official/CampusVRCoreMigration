# HOWTO — MR 透视模式（真实房间 + 桌面上的 3D 沙盘）

> 相关脚本：`Assets/CampusVR/Scripts/Core/CampusMRMode.cs`（唯一的实现文件）
> 场景挂载：`Hall.unity` 根节点 **「MR 模式」**
>
> 结论先放这：**按一下就把 VR 大厅切成 MR** —— 虚拟地板/墙消失、真实房间通过摄像头透出来、
> 校园沙盘缩小后平放在你面前的桌面上；再按一下原样退回 VR。

---

## 一、怎么按

| 操作 | 按键 | 说明 |
|---|---|---|
| 开 / 关 MR | **PICO 手柄菜单键 ≡** | 真机用这个 |
| 开 / 关 MR | **键盘 `M`** | 电脑上验收用，编辑器里永远生效 |
| 调试面板 | `F1` | 显示摇杆读数与 XR 手柄识别状态；MR 开关状态看 Console 的 `[CampusMR]` 日志 |

也可以在代码里直接调（以后接 UI 按钮用）：

```csharp
var mr = FindObjectOfType<CampusMRMode>();
mr.Toggle();          // 或者 mr.EnterMR() / mr.ExitMR()
bool on = mr.IsOn;    // 当前状态
```

---

## 二、进去之后，它替你做了 5 件事（退出时全部原样还原）

| # | 做了什么 | 为什么必须这么做 |
|---|---|---|
| 1 | 打开透视：`PXR_Manager.EnableVideoSeeThrough = true` | 这是 PICO SDK 6.x **唯一**推荐的透视入口（`PXR_MixedReality.EnableVideoSeeThrough` 已标 `[Obsolete]`） |
| 2 | 相机 `Clear Flags` 改 **SolidColor**、背景色 alpha 改 **0** | PICO 官方前置条件；少这一步只会看到黑底，不是摄像头画面 |
| 3 | 把「地面」「墙体」「标牌」的 **Renderer 全关掉**（碰撞体保留） | 透视没有深度遮挡，虚拟地板会画在真实地板**上面**；但碰撞体必须留着，否则玩家掉出场景、还会穿墙 |
| 4 | 藏掉展台底座 + 名牌，把**盘面本身**贴到 `tableHeight`（默认 0.74 m）并转向玩家 | 底座有 0.76 m 高，不藏的话盘面会被抬到胸口；脚本会自动量出「底座→盘面」的本地高度再减掉 |
| 5 | 关掉瞬移/转向（`CampusLocomotion.SetLocomotionEnabled(false)`），环境光切成 Flat 灰光 | 已经站在真实桌子前面，瞬移走开只会让沙盘留在原地对不上桌；天空盒被关掉后不补环境光，沙盘会是一片黑 |

另外默认还藏了导游的**讲解视频屏**（`GuideVideoScreen`）——在真实房间里它就是一块悬空的白板，
正好挡在沙盘正前方。

> **导游和字幕还留着**：导游会站在桌子后面讲解，字幕浮在沙盘上方。
> 如果你觉得字幕挡住沙盘，把 `DialogBox` / `Subtitle` 加进 `mrHideObjects` 即可（同样只关渲染、逻辑照跑）。

---

## 三、可调参数（Inspector 上「MR 模式」）

| 分组 | 参数 | 默认 | 说明 |
|---|---|---|---|
| 开关 | `startInMR` | 关 | 场景启动就进 MR（做"MR 专用包"时勾上） |
| | `keyboardToggle` / `controllerMenuToggle` | 开 / 开 | 哪套键生效 |
| | `exitOnPause` | 开 | 应用失焦自动退出 MR。**必须开着**：PICO 要求应用恢复后重新打开透视，否则回来是黑底 |
| 透视 | `enableSeeThrough` | 开 | 关掉 = 只做"黑板 + 桌面沙盘"的视觉模拟（编辑器调试用） |
| 隐藏 | `hideRoots` | `地面, 墙体, 标牌` | 按**场景根节点名**匹配，只关 Renderer |
| | `mrHideObjects` | `GuideVideoScreen` | 按名字**深层查找**，同样只关 Renderer |
| 摆位 | `moveMapToTable` | 开 | 关掉则留在 VR 原位，只切透视 |
| | `tableHeight` | **0.74** | 桌面高度（米）。**这是唯一需要按你家桌子量的值** |
| | `heightOffset` | 0 | 微调（米）；桌面量出来偏高/偏低就改这个 |
| | `distanceFromViewer` | 1.15 | 沙盘中心离玩家多远（米） |
| | `mapScale` | 0.55 | 0.55 时盘面约 0.67 × 0.52 m，正好一张桌子的摆件 |
| | `hidePedestal` | **开** | 藏底座，盘面直接贴桌面；关掉则整个展台摆上去（盘面会高出桌面约 0.4 m） |
| 移动 | `lockLocomotion` | 开 | MR 里锁瞬移/转向 |
| 光照 | `ambientLight` | 0.72 灰 | 天空盒关掉后照亮虚拟物体的平光 |

改完参数记得**保存场景**（运行时改的不会存进场景）。

---

## 四、真机第一次跑，先确认这三件事

1. **设备与系统版本对得上**
   PICO XR 6.1.1 的 `README.md` 写明「需系统 5.13.0 及以上」，并以「PICO Neo3 / PICO 4 系列暂不支持」
   为注（该 README 文本停留在 3.2.0 段落，与本机 6.1.1 不一致）。**先拿目标机核对**：
   <https://developer-cn.picoxr.com/document/unity/hardware-and-software-requirements/>
2. **工程配置跑一遍 PICO 官方检查**
   编辑器菜单 `PICO > Portal` → Configs 页，确认 Android 平台、minSdk、ARM64、IL2CPP 都被打勾。
3. **打包到真机看透视**
   编辑器里**没有**摄像头画面（原生透视接口在 Editor 下不可用，脚本已捕获异常并只在
   Console 提示一次），编辑器只能调**位置/缩放/朝向**，透视本身必须打包验证。

---

## 五、常见问题

| 现象 | 原因 / 处理 |
|---|---|
| 按 `M` 没反应 | 手柄没被识别时按菜单键本来就没用；用键盘 `M` 验证逻辑是否正常（`F1` 面板看 `XR 手柄` 那行） |
| 进去全黑，没有摄像头画面 | 透视没开起来。检查：① 是否真机；② 相机 Clear Flags 是否被别的脚本改回 Skybox；③ 设备/系统是否支持透视 |
| 沙盘悬空 / 陷进桌面 | 量一下真实桌面高度，改 `tableHeight`；细调用 `heightOffset` |
| 沙盘太高顶到脸 | `hidePedestal` 没勾（底座 0.76 m 全摆上桌了），或 `mapScale`/`distanceFromViewer` 太小太近 |
| 玩家掉进地板 / 穿墙 | 有人把 `hideRoots` 的实现改成 `SetActive(false)` 了。**只能关 Renderer**，碰撞体要留 |
| 退出 MR 后场景还是黑底 | 透视是**静态状态**。切场景时组件 `OnDisable/OnDestroy` 会自动还原；若手改了代码，确认退出路径走到 `PXR_Manager.EnableVideoSeeThrough = false` |
| 宿舍/教室场景也变黑 | 同上。MR 只在 `Hall` 有组件；进其他场景前必须已还原（组件销毁时会做） |

---

## 六、编辑器里它长什么样

- 背景是**近黑底色**（不是透明），因为编辑器没有摄像头画面；
- 房间的渲染被关掉，所以只剩沙盘 + 导游 + 字幕；
- 沙盘的位置/缩放/朝向与真机**完全一致**，可以放心先在这里调构图。

真机上的画面 = 上面这张构图 + 摄像头拍到的真实房间铺在背景上。
