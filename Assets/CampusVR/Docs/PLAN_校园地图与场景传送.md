# PLAN — 校园 3D 地图选楼传送（VR 大厅）

> 状态：**阶段 1 已实施并在 Unity 里跑通**（地图台预制体/配置表/材质/新大厅都已生成，旧大厅已归档；
> 编辑器 Play 模式验证过悬停、锁定、黑场切场景、回大厅落点）。
> 阶段 2（场景内呼出浮空地图）与阶段 3（照片对应/缩放等）**尚未开始**。
> 目标平台：PICO（Android，真机）；编辑器用 XR Simulator 验收。
> 相关文档：`ARCHITECTURE.md`、`Docs/HOWTO_地图传送.md`（操作说明 + 本轮改动存档）、`Docs/HOWTO_导游与传送点.md`

## 0.1 讨论结论（已按你的选择定稿）

| 议题 | 结论 |
|---|---|
| 建筑 ↔ 场景对应 | **先全部留空**，由你在 `CampusMapCatalog.asset` 里手填（填完跑 ② 校验） |
| 未开放的 18 栋楼 | **可点开看全景照片**（选中后头顶套全景球，扳机翻页）。楼与照片的对应暂未填，先用 36 张校园全景总表，之后可按楼配 `photos` |
| 实施范围 | **只做大厅地图台**（阶段 1）；建模场景里暂时保留回程传送门 |
| 地图台位置 | **先放大厅正中 (0,0,0)**，之后你手动微调（它就是一个 Transform） |
| 旧大厅怎么办 | 整份**归档**到 `Scenes/Archive/Hall_旧传送门版.unity`；新大厅从它复制，**删掉两个旧传送门、只保留地图台作为传送手段** |
| （追加）全景照片 | 大厅的三个全景球**已删除**，全景搬进独立场景 `Scene_Panorama`，入口是大厅地图台左边的相框展台。详见 `HOWTO_全景浏览.md` |

---

## 0. 一句话结论

把大厅里"两个传送门 + 走近按键"改造成**一张可指点的校园 3D 沙盘地图**：
地图台摆在入口正前方（桌面高 0.95 m），右手射线指向某栋楼 → 楼体高亮 + 浮出名字 →
按主键 A（键盘 M）**直接淡出进入对应场景**；其余场景内随时**摇杆按下呼出同一张浮空地图**，
在任何位置换目的地或回大厅。传送路由统一收到 `CampusSceneRouter`，引导流程的"使用传送门"
条件继续有效。

---

## 1. 调研结论：`ditu mesh.fbx` 模型实况

用二进制 FBX 解析器逐节点读出的原始数据（`Lcl Translation` / `Lcl Scaling` / 顶点包围盒）：

* **22 个独立 Mesh 节点**（每个建筑一栋一块，正好是"可点选"的天然粒度）
* **没有任何贴图**，24 个 Maya `standardSurface` 材质全部是默认灰 `baseColor 0.8`
* **没有碰撞体**（`addColliders: 0`），导入后需要在 Unity 侧补
* 坐标轴：Y 上、Z 前（`UpAxis=1 / FrontAxis=2`），**无旋转偏移**，可直接用
* 文件单位：`UnitScaleFactor = 1.0`（厘米）。Unity 按 0.01 换算后

### 1.1 实测尺寸（FBX 单位 → Unity 米，×0.01）

| | X | Y | Z |
|---|---|---|---|
| 整体包围盒 | 97.9 → **0.98 m** | 18.6 → **0.19 m** | 76.4 → **0.76 m** |
| 其中底座 `BaseU` | 97.9 | 15.05（厚） | 76.4 |
| 其中地面/道路 `road` | 90.4 | 平面 | 72.1 |

**结论：这是一张约 98 cm × 76 cm 的桌面级沙盘**，建筑体块高度只有 0.5–3.55 cm。
直接按原尺寸摆在桌上就能用；但"高度太薄、远看像纸片"，建议对建筑组做 **Y 方向竖向夸张（1.8–2.5×）**
——底座不动，只把"建筑组"以地面为原点在 Y 上放大，几何上等价于把楼"拔高"，不会变形。

### 1.2 建筑清单（便于逐个对应场景）

| 节点名 | 占地（cm） | 体块高（mm） | 位置中心 |
|---|---|---|---|
| `A_shiyan1` | 17.2 × 7.4 | 28.5 | (-5.2, -6.3) |
| `A_shiyan2345` | 11.4 × 19.4 | 19.0 | (-25.5, 1.7) |
| `A_shiyan678` | 18.6 × 15.7 | 15.5 | (-21.6, 21.9) |
| `A_shitang2` | 7.5 × 7.5 | 7.9 | (-9.4, -14.0) |
| `A_library` | 13.5 × 14.4 | 35.5 | (3.1, 6.3) |
| `A_ABCD` | 23.5 × 24.8 | 13.6 | (23.9, 10.9) |
| `A_E` | 14.2 × 12.7 | 14.5 | (10.7, -1.5) |
| `A_dahuo` | 9.8 × 13.6 | 18.5 | (40.1, -24.0) |
| `A_shitang1` | 11.8 × 14.4 | 8.9 | (41.5, -5.3) |
| `A_tiyuchang` | 17.7 × 30.9 | 5.5 | (39.7, 11.8) |
| `A_tiyuguan` | 18.0 × 13.7 | 9.7 | (33.5, 30.6) |
| `A_weihe1..6` | 13.4–17.7 × 11.6–19.0 | 21.2（六栋同规格） | 东侧成组 |
| `A_kuaidi` | 9.0 × 9.4 | 6.9 | (21.3, -14.4) |
| `A_jiaoshisushe` | 9.2 × 5.4 | 16.4 | (9.3, -25.5) |
| `gongneng` | 18.7 × 6.3 | 7.8 | (-33.3, -30.0) |

### 1.3 导入侧要注意的三个坑

1. **命名带隐藏分隔符**：FBX 里节点名是 `A_library\x00\x01Model`，Unity 导入后通常显示为
   `A_library`，但脚本里匹配必须"截断 `\x00` + 忽略大小写"，不能硬等号。
2. **文件放在 `Resources/` 下**：`Assets/CampusVR/Resources/ditu mesh.fbx`。按 `ARCHITECTURE.md`
   的约定这里只放 `Core/` 运行时装载物；地图是"大厅专用大件"，更适合
   `Assets/CampusVR/Art/Models/CampusMap.fbx` + 一个预制体引用（挪 `.meta` 一起走，引用不断）。
   建议顺手改名为 `CampusMap.fbx`（去掉空格）。
3. **没有碰撞、没有材质、没有烘焙光**：点选碰撞体、地图专用材质、以及"地图台那一小块补光"
   都要我们自己加（见 5.1 / 5.3）。

---

## 2. 调研结论：大厅与现有传送链路

### 2.1 大厅平面（36 × 28 m，地面 4×4 瓦片拼）

```
        z=+14   ┌───────────── 墙 ─────────────┐
                │      ◯ 全景球x3 (z≈6, r≈4.5) │
                │   x=-11      x=0      x=+11  │
        z=+2.2  │   标牌        标牌     标牌   │
        z=+1    │         ● Portal_Classroom   │
        z=-2    │  ● Portal_Dormitory           │
        z=-12   │         ▲ PlayerSpawn         │
        z=-14   └───────────────────────────────┘
   x=-18 ───────────────────────────────────── x=+18
```

* 出生点 `PlayerSpawn (0,0,-12)`；导游站位 `(0,0,-7)` / `(0,0,-1)`；导游本体 `(0,0,-10)`
* 检查点四个，全部压在 x=0 中轴上（z = -8.52 / -4.38 / -1.66 / +0.11）
* 现有两个传送门：`Portal_Dormitory (-11,0,-2)`、`Portal_Classroom (0,0,1)`，各自触发半径 4 m
* 三个全景球实际直径 9 m（预制体统一 scale=9），占据 `z∈[1.5,10.5]` 整条前区
* 环境光很暗（Skybox 模式，sky color 0.21/0.23/0.26），只有一盏平行光 → **桌面上的小体块两侧会发黑**，
  地图台需要补光或换材质策略

**可用空位**：中央广场 `z∈[-6,+1]` 的中轴两侧、以及 `|x| > 12` 的两翼。

### 2.2 现有传送链路

```
CampusTourPortal (Update: 距离 <= radius && CampusInput.PrimaryPressed)
   └─ CampusVRCoreBootstrap.EnterModel(scene, returnSpawn) / ReturnToHall()
         └─ SceneManager.LoadScene(Single)
   └─ event CampusTourPortal.Used ──→ GuideFlowDirector.OnPortalUsed (触发条件"使用传送门")
```

* 回大厅落在 `hallReturnSpawn`（`DormitoryReturn` / `ClassroomReturn`）
* 建模场景内的传送门 `targetScene=Hall` + `returnWithSecondary` → 场景内任意位置按次键 B 也能回大厅
* **引导流程里只有 `Classroom_Flow` 用到一个 `OnPortalUsed` 事件**；大厅/宿舍流程没用到

### 2.3 输入层现状（`CampusInput`）——设计控件前必须先看这张表

> 注：下表是写本方案时的键位（早于 Alyx 版重映射）。**现行键位以
> `Docs/HOWTO_手柄模拟与键位.md` 和 `Resources/Core/CampusControls.inputactions` 为准**；
> `PrimaryPressed` / `ReturnPressed` / `NextPressed` 三个旧名仍保留，转发到新语义。

| 语义 | 方法 | 手柄 | 键盘 | 目前被谁占用 |
|---|---|---|---|---|
| 主键 | `PrimaryPressed` | A / X | M | 传送门、检查点确认、全景锁定 |
| 次键 | `ReturnPressed` | B / Y | R | 回大厅、退出全景锁定 |
| 扳机 | `NextPressed` | trigger | N | 全景球切下一张 |
| 摇杆按下 | `StickClickedPressed` | stick click | — | **空闲** |
| 菜单键 | `MenuPressed` | menu | — | 空闲（但 PICO 长按菜单会被系统抢） |
| 握把（持续） | `GripHeld` | grip | G | 瞬移瞄准/落地 |

**摇杆按下是唯一干净的空闲键位** → 用它做"呼出/收起地图"，不会和现有任何功能打架。

### 2.4 没有 UI 交互基础设施

全工程 0 个 `XRUIInputModule` / `TrackedDeviceGraphicRaycaster`。现有交互（传送门、全景球、检查点）
全部是"**自己 `Physics.Raycast` / 算距离 + `CampusInput` 取边沿**"的轻量做法。
→ 地图选楼应当沿用同一套写法（不引入 Canvas + EventSystem + XRI UI 那套重家伙），
这样 PICO 真机行为可预测，也不动现有输入通道。

---

## 3. 设计原则（和现有工程保持一致）

1. **一个入口**：所有"去某个场景"的动作只走 `CampusSceneRouter`（内部仍调 `CampusVRCoreBootstrap`），
   不再有第二条 `LoadScene` 路径。
2. **数据驱动**：建筑 ↔ 场景 ↔ 中文名 ↔ 是否开放，全部在 `CampusMapCatalog.asset` 里改，不写死在代码。
3. **不新增输入通道**：只复用 `CampusInput` 现成的五个语义。
4. **不新增 UI 框架**：世界空间 3D + 物理射线 + MaterialPropertyBlock 高亮。
5. **素材不进 `Resources/`**（`Core/` 除外）：地图走 `Art/Models` + 预制体引用。

---

## 4. 方案：大厅"校园沙盘地图台" +（第二阶段）场景内浮空地图

### 4.1 玩家旅程

**大厅**
1. 出生在 (0,0,-12)，正前方 8 m 处一张 1.2 × 0.95 m 的沙盘地图台，头顶一块标题牌
   「校园地图 · 指一栋楼走过去」；导游走过来开场（沿用现有 Hall_Flow）。
2. 走近（1.2 m < 距台中心 < 3.5 m）→ 右手射出细射线，命中楼体：
   * 该楼 **抬升 1.5 cm** + 高亮描边色 + 地面亮圈
   * 头顶浮出**名牌**（中文名 +「可进入」/「建设中」）
   * 射线端点一个 8 cm 小圆环，颜色 = 可进入（青绿）/ 不可进入（灰）
3. 停在同栋楼上 **≥ 0.35 s**（圆环变成实心，表示"已锁定"）→ 按 **A** → 0.2 s 淡出 → 进入该场景。
   * 不足 0.35 s 的 A 不吃，防止"路过手抖"误传送
   * 未开放的楼：名牌显示"建设中"，圆环不变实心，按 A 只会轻微抖一下
4. **左摇杆左右** = 旋转沙盘（围绕台面中心，±180°），**B** = 复位视角/取消当前指向
5. 台前一块小铭牌列出当前 3 个可进入目的地（其它为"建设中"）

**建模场景内（第二阶段）**
1. 任何位置按 **摇杆按下** → 眼前 1.1 m、与视线成 25° 的浮空地图展开（同一张图，尺寸 0.6 m）
2. 指楼 → 高亮 + 名牌 → A 直接跳场景（大厅也算一个目的地）
3. B / 再按摇杆 → 收起；收起后地图跟随视线（避免挡住视野）
4. 原有"B 键直回大厅"保留不变

### 4.2 视觉规格（建议值，可在 Inspector 调）

| 项 | 值 | 说明 |
|---|---|---|
| 沙盘尺寸 | 1.22 × 0.95 m（原尺寸 ×1.25） | 视距 2 m 时整张图约 33° 视角，一眼看得全 |
| 台面高 | 0.95 m | 站立舒适高度；底座厚 0.23 m，下方台身 0.72 m |
| 建筑竖向夸张 | 2.0× | 楼高变 1.1–7.1 cm，远看有体积 |
| 悬浮抬高 | +15 mm（本地 Y） | 抬升动画 0.15 s 缓动 |
| 高亮 | MPB 改 `_BaseColor` 提亮 + `_EmissionColor` 弱发光 | 不换材质、不增 DrawCall |
| 可进入色 | 青绿 `#4DD8A6` | 和传送门圆盘现有高亮色系一致 |
| 不可进入色 | 中性灰 `#8A8F98` | |
| 名牌 | TMP，世界空间 24 pt，面向玩家，出现在楼顶点上方 4 cm | 复用 `AlibabaPuHuiTi SDF` |
| 淡入淡出 | 0.2 s 黑场 | 一块挂在相机前的 Unlit 半透明 quad |

### 4.3 控件占用（改造后）

| 动作 | 手柄 | 键盘 | 备注 |
|---|---|---|---|
| 指向/悬停 | 手柄朝向射线 | — | 编辑器里可用准星（头部 gaze）兜底 |
| 确认进入 | A / X | M | 需悬停 ≥0.35 s |
| 取消 / 复位 | B / Y | R | 场景内 B 仍是"直接回大厅" |
| 呼出/收起地图 | 摇杆按下 | — | 第二阶段；编辑器加数字键 1 兜底 |
| 旋转沙盘 | 左摇杆左右 | — | 仅沙盘台有效 |
| 瞬移（场景内） | 握把按住 | G | 不变 |
| 全景切图 | 扳机 | N | 不变 |

---

## 5. 技术设计

### 5.1 预制体结构

```
MapTable.prefab                      ← 大厅放桌台版（含台身 + 铭牌）
├─ Pedestal                          台身（复用 Architecture 的 Box/Column 材质）
│   ├─ Base   (0.95 m 高台身)
│   └─ Sign_Plate                    铭牌（Signboard_Text 变体，列出目的地）
├─ MapPlate                          地图板（浮空版直接复用这个子预制体）
│   ├─ ModelRoot  (scale Y 夸张 2.0)
│   │   ├─ Ground  ← BaseU + road（合并为一个子物体，灰色）
│   │   └─ Buildings
│   │       ├─ A_library  [CampusMapBuilding + BoxCollider(拾取棱柱)]
│   │       ├─ A_ABCD     [...]
│   │       └─ … (其余 18 个)
│   ├─ HoverLabel                     TMP 名牌（缺省隐藏）
│   └─ PickVolume                     (可选)整块地图的战区拾取体
├─ Pointer                           射线 LineRenderer + 端点圆环（复用 Core/CampusTeleportArc.mat）
└─ CampusMapTable.cs
```

* **拾取碰撞体**：每栋楼一个 `BoxCollider`，尺寸 = 该楼 X/Z 包围盒 + 3 mm 余量，高度 = 楼顶 + 5 mm，
  比"只有 1 cm 高的薄片"好点得多（斜着指也能命中）。碰撞体只用于射线，不参与物理（`isTrigger=false`
  但地图整体不挂 Rigidbody，且不在瞬移 `TeleportationArea` 层上，不影响玩家移动）
* **不要给底座加拾取体**：底座不算建筑，射线只认 `CampusMapBuilding`
* 建筑节点上的渲染器全部指向 **1 个共享材质** `Campus_Map_Building.mat`（灰色），
  高亮用 MPB，所以 22 栋楼只有 1 个材质实例

### 5.2 数据资产（唯一的"配置表"）

`Assets/CampusVR/Config/CampusMapCatalog.asset`（ScriptableObject）

```csharp
[Serializable] public class CampusMapEntry {
    public string nodeName;      // FBX 节点名，如 "A_library"
    public string displayName;   // 中文名，如 "图书馆"
    public string sceneName;     // 场景名，空 = 未开放
    public string returnSpawn;   // 回大厅落点，如 "LibraryReturn"
    public string note;          // 名牌上第二行，如 "建设中"
    public Color  accent;        // 可进入时的强调色
}
```

* 默认由编辑器工具**自动填好 20 行**（节点名从 FBX 读），中文名先给建议值（见附录 A），
  只要手工改 `sceneName` / `displayName` 就能扩展
* 校验规则（编辑器工具做）：`sceneName` 非空必须在 Build Settings 里；`returnSpawn` 非空必须
  在大厅场景里存在同名空物体；`nodeName` 必须能在 FBX 子物体里找到

### 5.3 脚本清单

| 文件 | 职责 | 行数量级 |
|---|---|---|
| `Scripts/Map/CampusMapCatalog.cs` | SO 定义 + 按 `nodeName` 查表（截断 `\x00`、忽略大小写、允许前缀匹配） | 80 |
| `Scripts/Map/CampusMapBuilding.cs` | 单栋楼：缓存渲染器/包围盒，`SetHover(bool)`（MPB 改色 + 抬升 + 缓动），`IsAvailable` | 120 |
| `Scripts/Map/CampusMapTable.cs` | 台面主控：解析手持射线（沿用 `CampusTeleportLocomotion.ResolveHand` 的取名规则）、
`RaycastNonAlloc` 找最近 `CampusMapBuilding`、悬停计时锁定、`CampusInput.PrimaryPressed` 进入、
左摇杆旋转、名牌跟随与朝向相机、`OnDrawGizmosSelected` 画有效区 | 260 |
| `Scripts/Map/CampusMapPointer.cs` | 射线视觉（LineRenderer + 端点圆环 + 锁定实心/未开放灰），复用瞬移弧线的材质加载方式 | 110 |
| `Scripts/Map/CampusMapFade.cs` | 黑场淡入淡出（一块 Unlit quad 挂相机前，`DontDestroyOnLoad`），暴露 `FadeOut(d, onDone)` | 70 |
| `Scripts/Map/CampusMapSummoner.cs` | 第二阶段：摇杆按下 → 浮空地图展开/收起、跟随视线、距离与倾角参数 | 150 |
| `Scripts/Core/CampusSceneRouter.cs` | **静态路由**：`Enter(sceneName, returnSpawn)` / `ReturnToHall()` /
`event Used(string sceneName)`；`CampusTourPortal` 与 `CampusMapTable` 都调它 | 60 |
| `Scripts/Core/CampusHands.cs` | 抽出"找右手 Transform"的重复逻辑（瞬移、地图共用） | 40 |
| `Editor/CampusMapSetup.cs` | 三个菜单：①生成地图预制体 ②校验表 ③放进大厅 | 400 |

改造（不动语义，只加一层）：
* `CampusTourPortal.Used` 保留，内部同时 `CampusSceneRouter.Enter(...)` 并转抛 `Router.Used`
* `GuideFlowDirector` 改为订阅 `CampusSceneRouter.Used`，`OnPortalUsed` 的
  "限定目标场景" 逻辑照旧 → **`Classroom_Flow` 里那条 `OnPortalUsed` 事件不用改就能被"地图选楼"触发**
* 新增可选触发条件 `OnMapSelect`（`GuideTriggerType = 7`）—— 若希望"第一次打开地图时导游讲解一句"，
  用它比复用"使用传送门"语义更清楚。默认不加，等你要。

### 5.4 编辑器工具（一次装配、之后只在 Inspector 改）

`Tools > CampusVR > 地图`

1. **① 生成地图预制体**
   * 加载 `Art/Models/CampusMap.fbx`（导入设置：`addColliders=0`、`isReadable=0` 保持不变，
     但我们生成自己的 BoxCollider，不需要读写网格）
   * 实测包围盒（会 `Debug.Log` 打印实际尺寸，用来验证 0.01 换算是否符合预期）
   * 台面居中到原点、底面贴 y=0；按"目标宽度 1.22 m"求 scale；建筑组 Y 夸张 2.0
   * 给每个建筑子物体加 `CampusMapBuilding` + 拾取 `BoxCollider`，命名按节点名截断
   * 底座 + 道路合成 `Ground`，赋 `Campus_Map_Ground.mat`；建筑赋 `Campus_Map_Building.mat`
   * 生成 `MapTable.prefab` → `Assets/CampusVR/Prefabs/Map/`
2. **② 校验建筑-场景对应**（菜单/Console 输出，不通过就报错）
3. **③ 在大厅放置地图台**
   * 在 `Hall.unity` 的 `传送门` 分组旁新建 `地图` 分组，实例化 `MapTable`，位置默认 `(0,0,-3.5)`
   * 新建出生点 `出生点/MapReturn` `(0,0,-6.2)` 朝 +Z，写进目录的 `returnSpawn`
   * 把两个旧传送门设为 inactive（不删，先留着对照，验收后再删）
   * 调整 `Checkpoint_02_Dorm` / `Checkpoint_03_Class` 的位置，避免"站地图台前就触发宿舍/教室讲解"
   * 保存场景

### 5.5 需要新建/改动的资产

* 新建：`Art/Models/CampusMap.fbx`（从 `Resources` 挪过来并改名）、
  `Art/Architecture/Materials/Campus_Map_Ground.mat`、`Campus_Map_Building.mat`、
  `Config/CampusMapCatalog.asset`、`Prefabs/Map/MapTable.prefab`
* 改动：`Hall.unity`（加地图台/出生点/挪检查点、停用两个旧门）、
  `Model_Dormitory.unity` / `Model_Classroom.unity`（第二阶段加 `CampusMapSummoner`）、
  `CampusTourPortal.cs` / `GuideFlowDirector.cs`（路由收口）
* 不动：`ProjectSettings`（不加层、不加包）、`CampusInput`、瞬移、全景、视频

---

## 6. 分阶段实施与验收

### 阶段 1：大厅地图台（核心，建议先做这个）
- [ ] 挪/改地图 FBX 名；生成两个材质
- [ ] `CampusSceneRouter` + `CampusHands` 收口（回归：旧传送门行为不变）
- [ ] `MapTable.prefab` 生成（含 20 个拾取体）+ `CampusMapCatalog`
- [ ] `CampusMapTable` / `CampusMapBuilding` / `CampusMapPointer` / `CampusMapFade`
- [ ] 大厅放置 + 检查点微调 + `MapReturn`
- [ ] 编辑器验收：Simulator 下站在台前 2 m，指 `A_library` → 高亮/名牌 → M → 进 `Model_Classroom`；
      按 B 回大厅落在 `MapReturn`，面朝地图台
- [ ] 真机验收（PICO）：右手柄指向是否准、A 键是否响应、淡出是否掉帧

### 阶段 2：场景内呼出浮空地图
- [ ] `MapPlate` 抽成子预制体；`CampusMapSummoner`
- [ ] 两个建模场景各挂一个（或由 `CampusVRCoreBootstrap` 统一装，和瞬移组件同样方式）
- [ ] 验收：宿舍里摇杆按下 → 浮空图 → 选"教室"直接跳过去（跨场景不经过大厅）

### 阶段 3（可选，看你要不要）
- [ ] 未开放建筑 → 选中后打开对应全景照片（`Pano_Campus_XX`，复用 `CampusGalleryViewer`）
- [ ] 地图缩略图/照片预览小窗
- [ ] 双手抓取旋转缩放
- [ ] 大厅导游流程加一段"地图台讲解"（`OnMapSelect` 触发）

---

## 7. 风险与对策

| 风险 | 对策 |
|---|---|
| **尺度判断错**（真机发现 0.98 m 换算不对，模型特别大/特别小） | 生成脚本以"目标宽度 1.22 m"反算 scale，不写死 0.01；实测包围盒打日志 |
| 楼体太薄，射线从侧面打不到 | 拾取体用"包围盒棱柱"（顶部 +5 mm，水平 +3 mm），不依赖实际网格 |
| 误触传送（A 键同时被检查点/全景使用） | 悬停 0.35 s 锁定才能按 A；刚落地 0.5 s 内忽略 A；地图台离全景球/检查点 ≥3 m |
| 环境暗，桌面小体块发黑 | 地图材质走"低金属高自发光倾向"或在地图台正上方加一盏范围小、强度低的补光（不参与烘焙，1 盏灯成本可忽略） |
| 20 栋楼各一个 Collider + 22 个 DrawCall | 总顶点 ≈ 2.7k、拾取体 20 个、材质 2 个 —— 在 PICO 上属于噪声级开销；射线每帧 1 次 `RaycastNonAlloc` |
| 引导流程的"使用传送门"条件失效 | `CampusSceneRouter.Used` 转抛，`Classroom_Flow` 那条事件零改动继续生效 |
| 摆位不合适（挡住动线/太远） | 位置是场景里的一个 Transform，验收时拖一下即可；文档给 3 个候选坐标 |
| 旧传送门删了又想要 | 阶段 1 只停用不删除，`Portal_ToScene.prefab` 原样保留 |

---

## 8. 备选方案（为什么不选）

| 方案 | 优点 | 不选的原因 |
|---|---|---|
| **B. 平面大地图（2D 俯视 + 按钮）** | 实现最快 | 浪费 3D 模型；VR 里看平面图很别扭；和现有"全景照片球"风格也不搭 |
| **C. 1:1 走进地图（缩放到房间大小）** | 沉浸感强 | 楼体只有 1 cm 高，1:1 走进去等于在平地上走；要重做美术，不现实 |
| **D. 保持不变，只把两个传送门做成"地图上的两个按钮"** | 改动最小 | 新增建筑时还得手工摆门；没有"整体校园"的认知价值 |
| **E. 用 Unity UI Canvas + XRI UI 交互** | 标准做法 | 工程目前 0 个 `XRUIInputModule`，引入等于新开一条输入通道，PICO 上要重新调；点选 3D 楼体也不适合用 UI 事件 |
| **A. 沙盘地图台（推荐）** | 复用 3D 模型；一套交互覆盖所有未来场景；和现有"轻量射线 + CampusInput"风格一致 | 需要写 ~800 行新代码 + 一个生成工具（约 1 天量级） |

---

## 9. 待确认（这几条定了我就开工阶段 1）

1. **场景 ↔ 建筑对应**：
   * `Model_Dormitory` → `A_jiaoshisushe`（教师宿舍）还是 `A_weihe1..6`（六栋同规格，更像学生宿舍）？
   * `Model_Classroom` → `A_ABCD`（占地最大，像主教学楼）还是 `A_E` / `A_shiyan*`？
2. **未开放的 18 栋楼怎么表现**：只显示"建设中"（灰、不可点）/ 可点开看全景照片 / 干脆不上图。
3. **范围**：只做大厅地图台（阶段 1），还是连"场景内呼出浮空地图"（阶段 2）一起做。
4. **地图台位置**：中轴线 `z=-3.5`（推荐，出生即见）/ 靠右墙 `(8,0,-6)`（不挡动线）/ 你给坐标。
5. 地图台标题与铭牌文案（我默认："校园地图 · 指一栋楼走过去"）。

---

## 附录 A：建议的中文名（先按这个填，随时可改）

| 节点 | 建议名 | 当前是否有场景 |
|---|---|---|
| `A_library` | 图书馆 | ❌ |
| `A_ABCD` | 教学楼 A/B/C/D | ❌（或 `Model_Classroom`） |
| `A_E` | E 教 | ❌ |
| `A_shiyan1` | 实验一楼 | ❌ |
| `A_shiyan2345` | 实验楼 2–5 | ❌ |
| `A_shiyan678` | 实验楼 6–8 | ❌ |
| `A_shitang1` | 一食堂 | ❌ |
| `A_shitang2` | 二食堂 | ❌ |
| `A_dahuo` | 大学生活动中心 | ❌ |
| `A_tiyuchang` | 体育场 | ❌ |
| `A_tiyuguan` | 体育馆 | ❌ |
| `A_weihe1..6` | 围合楼群 1–6 | ❌（或 `Model_Dormitory`） |
| `A_kuaidi` | 快递中心 | ❌ |
| `A_jiaoshisushe` | 教师宿舍 | ❌（或 `Model_Dormitory`） |
| `gongneng` | 功能楼 | ❌ |
| `road` / `BaseU` | 地面/道路、底座 | — 不可选 |
