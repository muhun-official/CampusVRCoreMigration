# HOWTO — 对话文本 / 导游移动 / 传送点 全套操作

> 面向手工精修的组员。所有改动都在 Unity 编辑器里完成，改完 `Ctrl+S` 保存场景再 Play 验证。
> 相关脚本：`Assets/CampusVR/Scripts/`（CampusTourGuide / CampusTourCheckpoint / CampusTourPortal）。

---

## 一、编辑对话文本

对话文本共三处来源，按需改其中任意一处即可（都在 Inspector 里，不用改代码）。

### 1) 检查点导游词（最常用）
1. 打开场景（如 `Assets/CampusVR/Scenes/Hall.unity`），在 Hierarchy 展开 **`导游检查点`** 分组
2. 选中 `Checkpoint_01_Welcome` 之类的实例，Inspector 里改 `CampusTourCheckpoint`：
   | 字段 | 作用 |
   |---|---|
   | `line` | **讲解词**（多行文本框，直接写中文；回车可手动断行） |
   | `radius` | 触发半径（米），建议 3–4 |
   | `resetScale` | 离开 `radius×该值` 后允许再次触发（默认 1.6） |
   | `expressionIndex` | 触发时切换到第几张差分立绘（-1 不切换，0 起） |
   | `advanceGuideStation` | 触发时让导游走到第几个站位（-1 不驱动） |
   | `voiceLine` | 语音片段位（拖入 AudioClip；素材到位即生效） |
   | `guide` | 指向场景里的 `TourGuide`（留空自动查找） |
   | `ring`/`arrow` | 地面圆环与浮动箭头（默认已连好） |

### 2) 导游开场白
选中 **`导游`** 分组下的 `TourGuide` → `CampusTourGuide.defaultLine`（Play 时开场自动显示）。
- `wrapChars`（默认 14）：每行最多多少字，超出自动换行；设 0 = 不自动换行

### 3) 标牌 / 传送门上的文字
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
| `stations` | **站位数组**（Transform）。把场景里 `导游` 分组下的空物体 `GuideStation_XX` 拖进来，按数组顺序走 |
| `moveSpeed` | 移动速度（m/s），建议 1.0–2.0 |
| `dwellSeconds` | 到站停留秒数（`autoVisit=true` 时用于切换下一站） |
| `turnSpeed` | 转身插值速度（6 左右比较自然） |
| `billboard` | 是否**始终面向玩家**（true=一直正对相机；VR 下取头显相机） |
| `portrait` / `expressions` | 立绘与差分立绘（`expressions[0]` 为默认；`SetExpression(i)` 切换） |

**两种巡游方式**
1. **自动巡游**：`autoVisit = true` → 依次走到每个站、停留 `dwellSeconds` 秒后去下一站，循环。
2. **被讲解驱动**：`autoVisit = false`，并在检查点里设 `advanceGuideStation = 0/1/2...`
   → 玩家走到该检查点时，导游走到对应站位（讲解与走位绑定，推荐正式演示用）。

**新增一个站位**：`导游` 分组 → 右键 `Create Empty` → 命名 `GuideStation_03` → 拖到站位目标位置 →
把它拖进 `TourGuide` 的 `stations` 数组。

**脚本里手动驱动**（如需事件/动画配合）：`guide.GotoStation(i)`、`guide.NextStation()`、`guide.Say("文本")`。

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
  | `requireButton` | true=需按主键（`M`/右手扳机）；false=走近即传送 |
  | `returnWithSecondary` | 目标为 Hall 时，场景内任意位置按 `R`/右手次键也能返回 |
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