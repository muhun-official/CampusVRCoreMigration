# HOWTO — 对话文本 / 导游移动 / 传送点 全套操作

> 面向手工精修的组员。所有改动都在 Unity 编辑器里完成，改完 `Ctrl+S` 保存场景再 Play 验证。
> 相关脚本：`Assets/CampusVR/Scripts/`（CampusTourGuide / CampusTourCheckpoint / CampusTourPortal）。
>
> **注意（已统一）**：讲解内容只有一处——`Assets/CampusVR/GuideFlow/*.asset` 里的引导流程。
> 检查点组件现在**只负责触发与高亮**，不再有 `line`/`voiceLine` 等讲解字段；
> 导游也不再自己巡游（走位由流程的"导游走位"动作驱动）。本文档讲检查点/传送门/全景球的操作，
> 讲解词与流程请先看 **`HOWTO_引导流程.md`**。

---

## 一、编辑对话文本

对话文本的来源（都在 Inspector 里改，不用动代码）：

### 1) 引导流程里的讲解词（**唯一来源，最常用**）
1. 打开 `Assets/CampusVR/GuideFlow/`，选中场景对应流程资产（Hall_Flow / Dormitory_Flow / Classroom_Flow）
2. 在事件列表里找到对应事件，改它的 `说台词` 动作
3. 事件的触发条件选 `进入检查点` 时，`检查点 id` 要与场景里检查点的 `checkpointId` 一致
   （大厅：`welcome` / `dorm` / `class` / `gallery`；宿舍：`dorm_1..3`；教室：`class_1..3`）

> 详细编辑器用法见 `HOWTO_引导流程.md` 第二节。

### 2) 检查点（只剩触发参数）
选中 **`导游检查点`** 分组里的实例，`CampusTourCheckpoint` 上只有：

   | 字段 | 作用 |
   |---|---|
   | `radius` | 触发半径（米），建议 3–4 |
   | `resetScale` | 离开 `radius×该值` 后允许再次触发（默认 1.6） |
   | `checkpointId` | 引导流程里关联的事件 id，**必须与事件里填的一致** |
   | `ring`/`arrow` | 地面圆环与浮动箭头（默认已连好） |

### 3) 导游开场白
选中 **`导游`** 分组下的 `TourGuide` → `CampusTourGuide.defaultLine`（Play 时先显示，随后被流程第一句台词覆盖）。
- `wrapChars`（默认 14）：每行最多多少字，超出自动换行；设 0 = 不自动换行

### 4) 标牌 / 传送门上的文字
- 标牌：展开 `标牌` 分组 → 选中 `Sign_XXX` → 子物体 **`Label`** → `TextMeshPro` 的 `Text Input`
- 传送门：展开 `传送门` 分组 → 选中 `Portal_XXX` → 子物体 **`Label`** → `TextMeshPro` 的 `Text Input`
- 字号：同一个 `TextMeshPro` 组件的 `Font Size`（世界空间文字用 30–60 即可）；
  文字世界大小最终由根物体上的 `CampusPanelFitter.charHeight`（目标字高，米）统一控制，
  面板会跟着文字自动缩放，因此**改完文字不用手调面板**
- 字体统一为 **阿里巴巴普惠体 TMP 资产**（`Assets/CampusVR/Fonts/AlibabaPuHuiTi SDF.asset`），
  一般不用改；如需换字体告诉我批量重指向即可

> 想改“所有新实例的默认值”：双击 `Assets/CampusVR/Prefabs/TourGuide/*.prefab` 进预制件编辑模式改一次即可；
> 只改某一个实例，就改场景里的那个实例（会作为 override 保存）。

### 对话气泡行为（已内置）
- **位置**：`Guide_Presenter/Subtitle` 在人物前方偏下（local ≈ (0, 0.62, −0.72)），不会挡立绘上半身
- **随文字缩放**：显示时按“行数 × 最长行字数”自动调整 `DialogBox`（浅灰面板）与 `DialogBox_Border`（深灰边框）
  - 留白可调：`boxPaddingX` / `boxPaddingY` / `boxDepth`
- **无文字隐藏**：`hideDialogWhenEmpty = true`（默认）；`ClearLine()` 也会隐藏整块
- 样式来源：VR 模板的 `Round Radius 10` / `Round Radius 10 Outline` 圆角贴图（与 SampleScene 同一套 UI 风格）；
  想换颜色/透明度：改材质 `Assets/CampusVR/Art/Architecture/Materials/Campus_Panel_Round*.mat`
- 绘制顺序约定（防止文字被挡/镜像）：文字 `z=0` → 面板 `z=+0.015` → 描边 `z=+0.03`（+Z 背离玩家）

---

## 二、导游移动行为

全部字段在 `TourGuide` 的 `CampusTourGuide` 组件上：

| 字段 | 作用 |
|---|---|
| `stations` | **站位/路点数组**（Transform）。把 `导游` 分组下的空物体 `GuideStation_XX` 拖进来 |
| `moveSpeed` | 移动速度（m/s），建议 1.0–2.0 |
| `turnSpeed` | 转身插值速度（6 左右比较自然） |
| `billboard` | 是否**始终面向玩家**（true=一直正对相机；VR 下取头显相机） |
| `portrait` / `expressions` | 立绘与差分立绘（`expressions[0]` 为默认；`SetExpression(i)` 切换） |

**走位由引导流程控制**：流程事件里加 `导游走位` 动作，填站位下标（对应 `stations` 数组）
或直接拖一个目标 Transform；勾 `等走到位` 可以等导游站定再继续。
导游自己不再"自动巡游"（旧版 `autoVisit/dwellSeconds` 已删除），避免和流程抢走位。

**新增一个站位**：`导游` 分组 → 右键 `Create Empty` → 命名 `GuideStation_03` → 拖到站位目标位置 →
把它拖进 `TourGuide` 的 `stations` 数组，然后在流程事件里选它的下标。

**脚本里手动驱动**（如需事件/动画配合）：`guide.GotoStation(i)`、`guide.MoveTo(transform)`、`guide.Say("文本")`。

### 大厅：导游跟随玩家

Hall 场景的导游上额外挂了 `CampusGuideFollower`（**只有大厅加**，建模场景不加）：

| 字段 | 作用 |
|---|---|
| `sideOffset` / `forwardOffset` | 跟随点相对玩家的右/前偏移（默认 0.9 / 1.0 米，站到玩家右前方而不是贴脸） |
| `startDistance` | 玩家离导游超过这个距离才开始追（默认 2.6m） |
| `stopDistance` | 追到离玩家这么近就停（默认 1.8m）；两者之间留缓冲，不会原地抖 |
| `followSpeed` | 追的速度（默认 2.6m/s，比玩家走路略快） |
| `pauseWhileFlowBusy` | 引导流程讲话/播视频时暂停跟随，讲完再追（默认开） |

- 导游**走路时朝行进方向**，站定后自动转身面向玩家（`CampusTourGuide.UpdateFacing`），不会倒着走。
- 想关掉跟随：把 Hall 场景导游上的 `CampusGuideFollower` 组件禁用/删除即可。
- 建模场景没有这个组件：导游会站在 `stations` 指定位置讲解。

> 朝向约定（避免又转错）：导游根物体 **+Z 背对相机**，因此 `Portrait` / `Subtitle` / 对话框保持
> identity 旋转即为正面朝玩家；TextMesh / Sprite 的正面在 **-Z**，不要反过来。

---

## 三、传送点（Portal）全套流程

### 现有结构
- 预制件：`Assets/CampusVR/Prefabs/TourGuide/Portal_ToScene.prefab`
- 字段（`CampusTourPortal`）：
  | 字段 | 作用 |
  |---|---|
  | `targetScene` | 目标场景名：`Model_Dormitory` / `Model_Classroom` / `Hall`（**必须与场景文件名一致**） |
  | `returnSpawn` | 进场景前记住的大厅出生点名字（回大厅时落在该点） |
  | `radius` | 触发半径（米），建议 3–4 |
  | `requireButton` | true=需按互动键（扳机 / 键盘 `T`）；false=走近即传送 |
  | `returnWithSecondary` | 目标为 Hall 时，场景内任意位置按返回键（`B`）也能返回 |
  | `disc` | 圆盘渲染器（范围内自动高亮） |
  | `highlightColor` / `idleColor` | 高亮色 / 常态色 |

### 出生点（关键）
- 大厅场景 `出生点` 分组里放了：`PlayerSpawn`（入口）、`DormitoryReturn`、`ClassroomReturn`
- **规则**：传送门 `returnSpawn` 的值 = 大厅里出生点物体的名字。
  两边名字必须完全一致，否则回大厅会落在原点。
- 建模场景里各有一个同名 `PlayerSpawn`，作为进入该场景时的落脚点。

### 新增一个传送点（去已有场景）
1. 从 Project 里把 `Portal_ToScene.prefab` 拖进要放它的场景
2. 放进 **`传送门`** 分组，摆位置（圆盘贴着地面 y=0 即可）
3. Inspector 设：`targetScene`、`returnSpawn`、`radius`、是否需要按键
4. 改子物体 `Label` 的 `TextMeshPro` → `Text Input`（如“进入教室建模”）
5. 如果这个门是“回大厅”的：`targetScene = Hall`，并勾 `returnWithSecondary`
6. `Ctrl+S` 保存 → Play 验证

### 新增一个全新目的地场景
1. 新建场景（`File > New Scene`），至少放：`PlayerSpawn` 空物体 + 地面 + 模型/展示物 + 回程传送门（`targetScene=Hall`）
2. 放进 `Assets/CampusVR/Scenes/`，并在 **`File > Build Settings`** 里 `Add Open Scenes`（否则运行时 `LoadScene` 会失败）
3. 在大厅加一个传送门，`targetScene` 填新场景文件名（不含 `.unity`）
4. 若希望“回大厅落在新展区前”，在大厅 `出生点` 组加空物体（如 `NewReturn`），并把传送门 `returnSpawn` 填成它

### 常见坑
- `targetScene` 拼写错 / 场景没加进 Build Settings → 按了没反应或报错
- `returnSpawn` 名字与大厅出生点不一致 → 回大厅落在 (0,0,0)
- 传送门和检查点半径重叠 → 玩家一进去就同时弹讲解 + 传送；把两者位置错开 3m 以上
- 场景加载由 `CampusVRCoreBootstrap.EnterModel / ReturnToHall` 统一处理，**不要**在场景里另加 `LoadScene` 脚本

> 需要「同一张地图内瞬移（不换场景）」的传送垫，或需要传送时淡入淡出，告诉我，我加一个
> `CampusTeleportPad`（移动到目标 Transform）并接上过渡效果即可。

---

## 四、全景照片观看（锁定到球心）

大厅的 **照片浏览球**（`Sphere_Gallery`，预制件 `Portal/GallerySphere.prefab`）挂了
`CampusPanoramaLock`，实现“一键进入沉浸式看片”：

| 操作 | 效果 |
|---|---|
| 走进球内（默认 4.6m 内）按 **M / 右手主键** | 视角**锁定到球心**，获得完整 360° 全景（位置被钉住，头部/手柄仍可自由环视） |
| 按 **N / 右手主键** | 切换下一张照片（由 `CampusGalleryViewer` 处理） |
| 按 **R / 右手次键**（或再按 M） | 退出锁定，**回到锁定前的站位** |

**字段（Inspector）**
- `radius`：允许锁定的范围（米），默认 4.6
- `centerPoint`：锁定位置，**留空 = 本物体位置（球心）**；也可指向自定义空物体
- `guide` / `lockHint`：锁定瞬间让导游说一句提示（留空自动查找场景里的导游）

**给别的球也加**：把 `CampusPanoramaLock` 组件加到球物体上，设好 `radius` 即可（球心=球的位置，
所以通常不用填 `centerPoint`）。

**照片列表**：选中球体 → `CampusGalleryViewer.photos` 里直接拖纹理排序（当前已挂 37 张校园全景）。

> 说明：全景图按等距圆柱（2:1）投影，站在球心时视线正好落在照片的“地平线”，
> 因此锁定球心比站在地面看更符合全景观看习惯（这也是本功能的目的）。