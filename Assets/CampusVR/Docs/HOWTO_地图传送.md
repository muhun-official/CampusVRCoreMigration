# HOWTO — 大厅校园地图选楼传送

> 面向手工精修的组员。相关脚本：`Assets/CampusVR/Scripts/Map/*.cs`、
> `Assets/CampusVR/Scripts/Core/CampusSceneRouter.cs`、`Assets/CampusVR/Editor/CampusMapSetup.cs`。
> 方案与取舍见 `Docs/PLAN_校园地图与场景传送.md`。

> **2026-11-01 已执行**：地图台预制体、配置表、三个材质、**新大厅**都已生成好，旧大厅已归档。
> 你不需要再跑下面第二节的菜单（除非要重新生成）。**唯一没做的**是"哪栋楼对应哪个场景"——
> 那两行留给你自己填，见第三节。

---

## 一、现在是什么样

传送方式从"大厅里两个传送门"改成**一张可以指点的 3D 校园沙盘**：

```
大厅中央  校园地图台（0.95 m 高的台面，1.22 × 0.95 m 的沙盘）
             │
  右手柄指向某栋楼 ─→ 楼体抬起 + 变色 + 头顶浮出名字
             │   （手柄没指中时用视线射线兜底，低头看桌面按 A 也算数）
      停留 ≥0.3 秒（落点圆圈收拢）
             │
        按 A（键盘 M）───→ 已接场景：淡出 → 进入该场景
                       └→ 建设中：打开这栋楼的全景照片
```

* 旧的两个传送门（`Portal_Dormitory` / `Portal_Classroom`）在新大厅里**已删除**；
  旧大厅整份归档到 `Assets/CampusVR/Scenes/Archive/Hall_旧传送门版.unity`（**不在 Build 清单里**，别加回去）。
* 新大厅层级：`地图/MapTable`（0,0,0）、`出生点/MapReturn`（0,0,-2.4，回大厅落这儿）。
* 建模场景里的"回大厅"传送门**暂时保留**（Phase 2 才会换成"摇杆按下呼出浮空地图"）。
* 场景切换统一走 `CampusSceneRouter`，所以引导流程里"使用传送门"这个触发条件
  在地图选楼时**照样会触发**（`Classroom_Flow` 里那条事件不用改）。

打一次包/第一次运行前，先按第二节跑一遍菜单。

---

## 二、首次装配（3 步菜单）

打开 Unity，等导入完成，然后：

### ① `Tools > CampusVR > 地图 > ① 生成地图台预制体（含配置表与材质）`

做这些事：

1. 把模型从 `Assets/CampusVR/Resources/ditu mesh.fbx` 挪到
   `Assets/CampusVR/Art/Models/CampusMap.fbx`（连 `.meta` 一起，GUID 不变）；
2. 量出模型包围盒，自动**居中 / 缩放到 1.22 m 长边 / 底座顶面对齐到 0.95 m 台面**；
3. 建筑组做 **2 倍竖向夸张**（底座不变形，楼"拔高"）；
4. 把 22 个网格分成 `Ground`（底座 + 道路）和 `Buildings`（20 栋楼）；
5. 给每栋楼加 `CampusMapBuilding` + 一个 **trigger 拾取碰撞体**（比楼体大 3–8 mm，好点中）；
6. 生成 3 个材质（楼体 / 地面 / 黑场）和配置表 `Config/CampusMapCatalog.asset`；
7. 生成预制体 `Assets/CampusVR/Prefabs/Map/MapTable.prefab`。

Console 会打一行实测数据（模型原始厘米尺寸、缩放系数、台面尺寸、建筑数量），
**尺度不对就去改脚本顶部的 `MapTargetWidth` / `MapSurfaceY` / `HeightFactor` 再跑一次**。

> ⚠️ ① 会**覆盖** `MapTable.prefab`。场景里已经摆好的实例需要重新摆，或先在预制体上
> 改好再拖进场景。配置表是按节点名**增量更新**的，你手填的场景名不会丢。

### ② `Tools > CampusVR > 地图 > ② 校验建筑-场景对应`

检查：目标场景文件存在吗？加进 Build Settings 了吗？回大厅落点在大厅里有吗？
有问题的会在 Console 里报红。

### ③ `Tools > CampusVR > 地图 > ③ 归档旧大厅并生成"只剩地图台"的新大厅`

会先弹确认框。确认后：

1. `Hall.unity` → 归档到 `Scenes/Archive/Hall_旧传送门版.unity`；
2. 复制出新的 `Scenes/Hall.unity`；
3. 删掉新大厅里的 `传送门` 分组（两个旧门）；
4. 新建 `地图` 分组，把 `MapTable` 摆在 **(0, 0, 0)**（大厅正中）；
5. 在 `出生点` 分组下加 `MapReturn`（0, 0, -2.4，朝向地图台）——从展区回来就落这儿；
6. 保存场景 + 同步 Build Settings（归档场景不进清单）。

跑完就 Play 验收（见第四节）。位置不满意直接把场景里的 `地图/MapTable` 拖到想要的地方
（它是一个普通预制体实例，改动会作为 override 保存）。

> 如果 ③ 因为权限/场景占用失败：Console 会说是哪一步。也可以手动做，步骤见第七节。

---

## 三、填"建筑 → 场景"对应

选中 `Assets/CampusVR/Config/CampusMapCatalog.asset`，Inspector 里每行一栋楼：

| 字段 | 说明 |
|---|---|
| `nodeName` | FBX 节点名（如 `A_library`）。① 自动填，**别改**（改了就对不上楼了） |
| `displayName` | 名牌上显示的中文名。① 已按下面附录填好建议值 |
| `sceneName` | **目标场景名**（不含 `.unity`）。留空 = 建设中；填了就能传送 |
| `returnSpawn` | 从这栋楼回大厅时落在哪个空物体（默认 `MapReturn`，一般不用改） |
| `note` | 名牌第二行备注；留空自动（可进入 / 建设中） |
| `accent` | 可进入时的强调色 |
| `photos` | 可选：**这栋楼自己的全景照片**，留空则按楼名从全景库自动匹配（图书馆→图书馆1楼/内部…，见 `HOWTO_全景浏览.md`） |

**目前两栋能进的楼怎么填**（你之前说先留空、自己指，所以现在是空的）：

```
宿舍场景：把 Model_Dormitory 填到你认定的那栋宿舍楼（A_jiaoshisushe / A_weihe1~6 之一）
教室场景：把 Model_Classroom 填到教学楼（A_ABCD / A_E / A_shiyan* 之一）
```

填完跑一次 ② 校验，再 Play。

---

## 四、玩家侧操作（验收用）

| 动作 | 手柄 | 键盘（编辑器） |
|---|---|---|
| 站到台前指向 | 走近 3.6 m 内，右手柄朝地图 | 走近 + 转头（没有手柄时用视线兜底） |
| 选中并进入 | 悬停 ≥0.3 秒后按 **扳机** | 悬停后按 **T**（或 **F**；A 也行） |
| 看建设中楼的全景 | 同样按 **扳机** | **T** |
| 全景预览里翻页 / 退出 | **扳机** / **B** | **T** / **B** |
| 抓着沙盘转 | 按住**侧键**拖动 | 按住 **G** 拖动 |
| 交还自动朝向 | **B** | **B** |
| 走动 | **左摇杆前推** → 左手柄出射线 → **松开落地** | 编辑器：`]` 选左手柄 → 按住 `I` → 松开 |
| 转身 | 摇杆左右（snap 30°）；后推 = 180° 回身 | 编辑器：`]` 选左手柄 → `J` / `L` |

盘面会**自动转向你**（吸附 90°），所以不用绕桌走；**抓过一次之后就不自动转了**（按 B 交还）。
地图台半径 3.6 m 之外指向无效。键位总表和"怎么在电脑上模拟"见 `HOWTO_手柄模拟与键位.md`。

**验收步骤**

1. Play `Hall.unity`，出生 (0,0,-12)，用 **左摇杆前推**（编辑器先按 `]` 选左手柄、按住 `I` 再松）
   传送到地图台前：推杆后左手柄会伸出**官方传送射线**，指到地板（`TeleportationArea`）上松手即可落地。
2. 指 `A_ABCD` 之类能进的楼 → 应看到抬升 + 变青绿 + 名牌；停留半秒后落点圈收拢。
   * 编辑器里模拟器的手柄是水平朝向、指不到 0.95 m 的桌面，所以**低头看沙盘**也行
     （`gazeFallback`：手柄射线没指中时用视线射线兜底）；真机上两种都可用。
3. 按 **扳机** → 黑场 0.12 s → 进入该场景；场景里的 `PlayerSpawn` 是落脚点。
4. 在场景里按 **B** → 回大厅，落在 `MapReturn`，正对地图台。
5. 指一栋"建设中"的楼按 **扳机** → 头顶套一个全景球，里面是**按楼名匹配**到的照片
   （图书馆会给你图书馆1楼/内部那 6 张；匹配不到就用全景库全部照片），扳机翻页，B 退出回原位。
6. 站到 3.6 m 外指向 → 不该有射线和名牌。
7. 站在台前按住**侧键**左右拖 → 沙盘跟着转；再按 B → 恢复自动朝向。

> 已在编辑器里跑过一遍：`hovered=A_shiyan1`、锁定计时 3.1 s、指针/名牌/高亮都正常；
> `Model_Classroom` 来回一趟，回大厅精确落在 `MapReturn`（0,1.36,-2.4）。
> 移动已改用官方 XRI 传送（`CampusLocomotion` 配置），下面这组数值是旧自研传送的留档，仅供对照：
> 摇杆前推 0.92 → 落点 (0,0,−5.21)；J 推到 0.95 → 原地转 30.0°。

---

## 五、新增一个目的地场景

1. 按 `HOWTO_导游与传送点.md` 建场景（`PlayerSpawn` + 地面 + 回程门），放进 `Assets/CampusVR/Scenes/`；
2. `File > Build Settings` 里 `Add Open Scenes`；
3. 在 `CampusMapCatalog` 里给对应那栋楼填 `sceneName`（和文件名一致）；
4. 跑 ② 校验 → Play 验收。

不需要碰代码，也不需要在大厅里再摆一个门。

---

## 六、常见坑

| 现象 | 原因 / 处理 |
|---|---|
| 地图台不显示 / 空的一坨 | ① 没跑，或 FBX 没导入完；看 Console 里 `[CampusMap] 地图台已生成` 那行实测尺寸 |
| 站在台前完全没有射线 | 玩家离台中心 > `activateRadius`（默认 3.6）；或 `MapTable` 上的 `Pointer` 引用丢了 |
| 射线有但永远指不中楼 | 拾取体不是 trigger / 在别的层级；重新跑 ① |
| 编辑器里手柄明知指着桌面却没反应 | 模拟器手柄是水平姿态，靠 `gazeFallback`（视线兜底）；真机不受影响 |
| 楼太大/太小/陷进台里 | 改 `CampusMapSetup.MapTargetWidth`、`MapSurfaceY`、`HeightFactor` 后重跑 ① |
| 名牌字太大/太小 | 改 `CampusMapTable.labelCharHeight`（米，默认 0.05）；**不要**去调 TMP 的 Font Size —— 世界空间 TMP 的字号单位不是米 |
| 名牌是反的字 | 文字正面朝向约定：`Quaternion.LookRotation(position - viewer)`。若模型换了朝向，改 `CampusMapTable.UpdateLabel` 里 forward 的符号 |
| 按 A 就进场景感到太灵敏 | 调大 `lockSeconds`（默认 0.3）或加大 `inputGraceSeconds` |
| 进场景后黑屏不淡入 | `Campus_Map_Fade.mat` 丢了或者是 Opaque；重跑 ① 会重建 |
| 回到大厅落在 (0,0,0) | 大厅里没有 `MapReturn`（③ 会建；也可以手动加一个空物体改这个名字） |
| 建设中楼点开没全景 | 地图台的 `panoLibrary` 没挂（跑 ① 会自动挂上 `Config/CampusPanoLibrary.asset`），或全景库是空的 |
| 引导流程"使用传送门"不触发了 | 走的是 `CampusSceneRouter.Used`；确认没有别的地方直接调 `SceneManager.LoadScene` |
| 想用 MCP / 批处理跑菜单 | 菜单里的确认框会卡住无人值守调用；先 `CampusMapSetup.SuppressDialogs = true` 再调方法，全部改成写日志 |

---

## 七、手动版（③ 跑不动时）

1. 在 Project 里把 `Scenes/Hall.unity` 拖进 `Scenes/Archive/`，改名 `Hall_旧传送门版`；
2. `File > Build Settings` 里把它 Remove（保留另外两个 Model 场景）；
3. 把归档的场景复制一份到 `Scenes/Hall.unity`（原路径原名字，`CampusVRCoreBootstrap.HallScene = "Hall"` 依赖它）；
4. 打开新 `Hall.unity`：删掉 `传送门` 分组；新建空物体 `地图`，把 `Prefabs/Map/MapTable.prefab`
   拖进去，位置设 (0,0,0)；
5. 在 `出生点` 分组里加空物体 `MapReturn`，位置 (0,0,-2.4)，旋转 (0,0,0)；
6. `Ctrl+S` 保存。

---

## 附录：模型里的 20 栋楼（① 自动填的默认中文名）

| 节点 | 默认名 | 占地（cm） | 体块高（mm） |
|---|---|---|---|
| `A_library` | 图书馆 | 13.5 × 14.4 | 35.5 |
| `A_ABCD` | 教学楼 A/B/C/D | 23.5 × 24.8 | 13.6 |
| `A_E` | E 教 | 14.2 × 12.7 | 14.5 |
| `A_shiyan1` | 实验一楼 | 17.2 × 7.4 | 28.5 |
| `A_shiyan2345` | 实验楼 2-5 | 11.4 × 19.4 | 19.0 |
| `A_shiyan678` | 实验楼 6-8 | 18.6 × 15.7 | 15.5 |
| `A_shitang1` | 一食堂 | 11.8 × 14.4 | 8.9 |
| `A_shitang2` | 二食堂 | 7.5 × 7.5 | 7.9 |
| `A_dahuo` | 大学生活动中心 | 9.8 × 13.6 | 18.5 |
| `A_tiyuchang` | 体育场 | 17.7 × 30.9 | 5.5 |
| `A_tiyuguan` | 体育馆 | 18.0 × 13.7 | 9.7 |
| `A_weihe1`..`A_weihe6` | 围合楼 1-6 | 13.4–17.7 × 11.6–19.0 | 21.2（六栋同规格） |
| `A_kuaidi` | 快递中心 | 9.0 × 9.4 | 6.9 |
| `A_jiaoshisushe` | 教师宿舍 | 9.2 × 5.4 | 16.4 |
| `gongneng` | 功能楼 | 18.7 × 6.3 | 7.8 |

`BaseU`（底座）和 `road`（地面/道路）会自动归到 `Ground`，不可点选。
中文名直接改配置表的 `displayName` 即可，不用重新生成预制体。

---

## 八、本轮已执行的动作（存档，方便回溯）

**资源/预制体**

* `Resources/ditu mesh.fbx` → `Art/Models/CampusMap.fbx`（连 `.meta` 搬，GUID 不变）
* 新建 `Prefabs/Map/MapTable.prefab`：`MapPlate / Pointer / HoverLabel / MapSign` + 20 栋楼（各带 trigger 拾取体）
* 新建 `Config/CampusMapCatalog.asset`：20 行，`sceneName` 全空（等你填）
* 新建材质 `Campus_Map_Building.mat` / `Campus_Map_Ground.mat` / `Campus_Map_Fade.mat`
* 实测尺寸：盘面 **1.22 × 0.95 m**，台面高 **0.950 m**，台身 0.758 m，建筑最高 8.1 cm（2× 竖向夸张）

**场景**

* `Scenes/Hall.unity` 重建（从旧大厅复制后改造）：删掉 `传送门` 分组；新增 `地图/MapTable`(0,0,0)、
  `出生点/MapReturn`(0,0,-2.4)
* `Scenes/Archive/Hall_旧传送门版.unity`：旧大厅归档，已从 Build 清单移除
* Build 清单：`Hall` / `Model_Dormitory` / `Model_Classroom` / `Scene_Panorama`

**大厅里的连带修改**（不改就会自相矛盾）

* `Hall_Flow` 三条台词：`welcome` / `dorm` / `class` 不再提"蓝色传送门"，改成讲沙盘地图
  （台词："…正前方这张就是校园沙盘地图：右手柄指住一栋楼、停一下按 A…"）
* `Checkpoint_03_Class` 从 (0,0,-1.66) 移到 **(0,0,3.6)、半径 2.4**（原来正好压在地图台位置，
  站台前就会触发"教室展区"讲解）；其余三个检查点未动
* `Sign_Class` / `Sign_Dorm` / `Sign_Gallery` 文案改成"○○全景 · 扣扳机翻看照片 · 进场景请回到中间的地图选楼"；
  `Sign_Title` 里"A 键 进入传送门"改成"A 键 指向地图选楼"
* 三块展区标牌抬到 y=2.2、z=1.5（悬在各全景球前，不再压在沙盘上）
* `MapTable.prefab` 台身正面加了一块 `MapSign` 铭牌（"校园地图 / 指向一栋楼…按 A 进入"）

**第二轮：把三个全景球也搬走了**

* 大厅删掉 `全景展示`（`Sphere_Dormitory` / `Sphere_Classroom` / `Sphere_Gallery`）、
  三块展区标牌、拴在球上的三个检查点（`Checkpoint_02_Dorm` / `03_Class` / `04_Gallery`）
* `Hall_Flow` 里 `dorm` / `class` / `gallery` 三个事件**停用**（enabled=false，可逆）
* `welcome` 台词再改成："…左边的相框里可以看校园全景照片。"
* 大厅新增 **`全景入口/PanoEntrance`**（−1.85, 0, −0.6）：相框展台 + `CampusMapBuilding`
  （`sceneName = Scene_Panorama`、`returnSpawn = MapReturn`），用地图台那套射线/A 键进入
* 全景照片移到独立场景 **`Scenes/Scene_Panorama.unity`**，详见 `HOWTO_全景浏览.md`
* 于是 `Sphere_Dormitory` 那颗"白球"问题也随之消失（球已经不在场景里了）

