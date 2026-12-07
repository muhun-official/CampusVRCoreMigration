# HOWTO — 电脑上模拟 VR 手柄 & 键位说明

> 相关脚本：`Assets/CampusVR/Scripts/Core/CampusInput.cs`（业务语义门面）、
> `CampusLocomotion.cs`（**官方移动的配置与开关**）、`CampusVRCoreBootstrap.cs`（装 rig 与模拟器）。
>
> 键位分两块：
> - **移动**（传送 / 转向）走 XRI 自带的 `XRI Default Input Actions` + 官方 provider，
>   代码里没有任何“自己算落点、自己搬相机”的逻辑；
> - **业务交互**（扳机/侧键/返回/菜单）走 `Resources/Core/CampusControls.inputactions`。

---

## 一、键位总表

| 动作 | PICO 真机 | 电脑（编辑器） | 由谁处理 |
|---|---|---|---|
| **传送** | 左摇杆**前推**（左手柄出射线）→ **松开落地** | `]` 选左手柄 → 按住 `I` → 松开 | 官方 CIAM + Teleport Interactor + TeleportationProvider |
| **转向** | 左摇杆**左右**（30°）；**后推 180° 回身** | 同上，`J` / `L` / `K` | 官方 SnapTurnProvider |
| **互动 / 确认** | **扳机**（A/X 也算） | `T` 或 `F` | `CampusControls.Interact` |
| **抓握** | **侧键** | `G`（按住） | `CampusControls.Grip` |
| **返回 / 退出** | **B（右）/ Y（左）** | `B` | `CampusControls.Back` |
| **MR 透视** | 菜单键 ≡ | `M` | `Menu` / `MrToggle` |
| 调试面板 | — | `F1` | 编辑器默认开 |

> 移动**没有**键盘直通：官方传送是“手柄射线 + `TeleportationArea`”，没有手柄就没有射线。
> 编辑器里用 XR Interaction Simulator 把键盘注入模拟手柄的摇杆（见第三节）。

---

## 二、官方移动怎么工作

```
摇杆前推 → CIAM 打开 Teleport Interactor → XRRayInteractor 打中 TeleportationArea
        → 松开摇杆 → TeleportationProvider → XRBodyTransformer → 脚底落到命中点

摇杆左右 → SnapTurnProvider → XRBodyYawRotation → 绕脚下竖轴转 30°
摇杆后推 → SnapTurnProvider → 180° 回身
```

- **落点判定在资产里**：`TeleportationArea` 挂在
  `Art/Architecture/Prefabs/Floor/Floor_4x4.prefab` 的 `Mesh` 子物体上（交互层 = Teleport），
  所以三个场景的地板都能落；沙盘台、墙、天花板没挂，天然落不上去。
- **执行是官方的**：`LocomotionMediator` → `XRBodyTransformer` → `XRBodyGroundPosition`（脚底对齐落点），
  有 `CharacterController` 时按官方约束走。
- **谁负责哪根摇杆**：CIAM 的 `smoothMotionEnabled` 决定“连续移动手 / 传送手”。
  `CampusLocomotion.teleportWithLeftHand = true` 把传送+转向放在**左手**（工程原键位），
  改 `false` 就是官方默认的右手。

---

## 三、编辑器里怎么测

1. Play 任意场景；模拟器由 `CampusVRCoreBootstrap` 自动装载。
2. 按 `]` 选中**左手柄**（再按一次取消；连按两次切“手柄/手势”模式）。
3. 按住 `I` → 左手柄伸出传送射线（弧线跟手柄朝向走）；对准地板 → **松开** → 落地。
4. `J` / `L` → 原地转 30°；`K`（后推）→ 180° 回身。
5. 业务交互（选楼、翻图、返回）仍用 `T` / `G` / `B`，**不需要**选中手柄。
6. `F1` 面板只显示摇杆读数与设备识别状态，不参与判定。

> 若推杆没射线：先确认 `]` 选中的是左手柄（`teleportWithLeftHand` 默认左手），
> 再看 `Window > Analysis > Input Debugger` 里 `XRSimulatedController (LeftHand)` 的 `thumbstick` 是否随 `I` 变化。

---

## 四、为什么关掉了几个官方 provider

`CampusLocomotion.DisableConflictingProviders()` 会关：

| 官方组件 | 关掉的原因 |
|---|---|
| `ContinuousMoveProvider` / `DynamicMoveProvider` | 和“左摇杆前推 = 传送”抢同一根摇杆；工程定的是传送优先（少晕） |
| `ContinuousTurnProvider` | 和 SnapTurn 抢同一个摇杆左右 |
| `GrabMoveProvider` / `TwoHandedGrabMoveProvider` | 和“侧键 = 抓握（转沙盘）”抢同一个键 |
| `ClimbProvider` / `JumpProvider` | 没有可攀爬物；A 键已经给“互动”用了 |

想恢复连续移动：删掉 `CampusLocomotion` 里对应的两行，再把 `teleportWithLeftHand` 设成 `false`
（这样左手连续移动、右手传送+转身，回到官方默认分工）。

---

## 五、锁移动（全景 / MR）

全景场景和 MR 模式里不能走，统一调：

```csharp
CampusLocomotion locomotion = FindObjectOfType<CampusLocomotion>();
locomotion.SetLocomotionEnabled(false);   // 关 SnapTurnProvider + CIAM，并收掉传送射线
```

`CampusPanoGallery.Start()` 和 `CampusMRMode.ApplyLocomotionLock()` 已经这么调了。

---

## 六、常见坑

| 现象 | 处理 |
|---|---|
| 推杆没射线 | 没按 `]` 选中手柄；或正处于全景/MR（移动被锁） |
| 射线有、但松手不落 | 指向的不是 `TeleportationArea`（地板没挂 / 指到沙盘或墙） |
| 转不了向 | `SnapTurnProvider` 被 `SetLocomotionEnabled(false)` 关了；或 CIAM 的 SnapTurn 动作没启用 |
| 真机按键没反应 | `adb logcat -s Unity` 看 `[InputDevices]`；确认 CIAM 的 Teleport Mode 是“摇杆前推（Sector 北）” |
| 旧文档里的 `CampusTeleportLocomotion` | 已弃用（保留作回退），不要再挂到 rig 上 |
