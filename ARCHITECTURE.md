# CampusVR 工程结构说明（ARCHITECTURE）

> 面向继续开发/精修的组员。**这里是目录结构的唯一权威说明**，
> 其它文档（`README_验收说明.md`、`Assets/CampusVR/Docs/*.md`）只讲各自的操作流程。
>
> 目标平台：**VR 独立机（Android / Quest 类设备）**。

## 顶层结构

```
CampusVRCoreMigration/
├── Assets/
│   ├── CampusVR/          # ★ 本项目全部自有内容（改东西只动这里）
│   ├── ThirdParty/        # 第三方：XRI 官方示例、VR 模板存活文件
│   ├── Settings/          # URP 配置（Unity 模板约定，勿搬）
│   ├── XR/  XRI/          # XR 插件与交互设置（由包自动管理，勿搬）
│   └── TextMesh Pro/      # TMP 基础资源（含必需的 Resources 目录）
├── Packages/              # 包清单（manifest.json）
├── ProjectSettings/       # 工程设置（Build 清单、质量档、XR 加载器等）
├── .devtools/             # 外部工具脚本（deepseekharness 的 MCP 调用脚本，保留勿动）
└── README_验收说明.md      # 验收操作步骤
```

搬到 `Assets/CampusVR/` 之外的东西都用不到"自有内容"这个概念——
**新增功能、素材、场景一律放 `Assets/CampusVR/` 下**，第三方只在 `Assets/ThirdParty/`。

## Assets/CampusVR 详解

```
CampusVR/
├── Art/
│   ├── Architecture/      # 模块化建筑（这是场景的积木）
│   │   ├── Materials/     #   含 Panoramas/ 子目录（全景球专用双面 Unlit 材质）
│   │   ├── Meshes/        #   程序化生成的网格资产（箭头、导航环）
│   │   ├── Prefabs/       #   地板/墙/门洞/窗/转角/顶棚/柱/标牌/传送门球
│   │   └── Textures/Procedural/   # 程序化无缝贴图（可整包替换为 CC0）
│   ├── Models/            # DormitoryModel.fbx / ClassroomModel.fbx（1:1，无旋转偏移）
│   ├── Panoramas/         # ★ 26 张 7680×3840 实拍全景，中文命名（图书馆内部 / 一食堂二楼 /
│   │                      #   室内体育馆…），导入 4096 + mipmap + Android ASTC 6x6；另有 Pano_Classroom
│   ├── Sprites/           # 导游立绘等 2D 资源
│   └── Videos/            # ★ 引导员讲解视频 0..4.mp4（二进制不入库，只留 .meta）
├── Docs/                  # GUIDE_人工精修说明.md / HOWTO_导游与传送点.md / HOWTO_引导流程.md
│                          # HOWTO_地图传送.md / HOWTO_全景浏览.md / HOWTO_手柄模拟与键位.md
│                          # PLAN_校园地图与场景传送.md
├── Fonts/                 # TMP 字体资产（AlibabaPuHuiTi SDF）+ 普惠体 TTF
├── GuideFlow/             # ★ 引导流程资产：Hall_Flow / Dormitory_Flow / Classroom_Flow + GuideVideoLibrary
├── Config/                # CampusMapCatalog.asset —— 地图"建筑 ↔ 场景"配置表（唯一数据源）
│                          # CampusPanoLibrary.asset —— 全景照片库（Scene_Panorama 用）
├── Prefabs/TourGuide/     # Guide_Presenter（含 GuideVideoScreen 视频屏）/ Checkpoint_Guide / Portal_ToScene
├── Prefabs/Map/           # ★ MapTable.prefab —— 大厅校园沙盘地图台（①菜单生成）
├── Resources/Core/        # 运行时装载：XR Origin 变体、XR Interaction Simulator、CampusControls.inputactions
│                          # （另有 CampusTeleportArc.mat / CampusVideoScreen.mat 两个材质）
├── Scenes/
│   ├── Hall.unity                 # 入口大厅（Build 0）：**只剩地图台 + 全景入口**
│   ├── Model_Dormitory.unity      # 宿舍建模场景（Build 1）
│   ├── Model_Classroom.unity      # 教室建模场景（Build 2）
│   ├── Scene_Panorama.unity       # ★ 全景照片场景（Build 3）：天空盒 360° + 弧形控制条
│   ├── Archive/                   # 废案归档（Hall_旧传送门版.unity，**不进 Build 清单**）
│   └── Dev/Dev_TourSample.unity   # 试跑样板间（不在 Build 清单）
├── Scripts/
│   ├── Core/       CampusVRCoreBootstrap.cs   # 引导器：装 rig/模拟器、出生点、统一输入、桌面兜底
│   │               CampusSceneRouter.cs       # ★ 场景切换唯一出口（地图/传送门都走它）
│   │               CampusHands.cs             # 找左右手柄/头显（带节流）
│   │               CampusInput.cs             # 统一输入层：语义门面 + 官方 Input System action
│   │                                         #   （键位表在 Resources/Core/CampusControls.inputactions，
│   │                                         #   手柄与键盘同表，改键位不用改代码）
│   │               CampusMRMode.cs            # ★ MR 透视开关：真实房间 + 摆在桌面上的沙盘（键 M / 菜单键）
│   │               CampusLocomotion.cs          # 官方移动的配置与开关（传送区兜底 / 30° / 锁移动）
│   │               CampusTeleportLocomotion.cs  # **已弃用**：旧自研传送，保留作回退
│   │               CampusVideoScreenGuard.cs
│   ├── Map/        CampusMapTable.cs          # ★ 地图台主控：指向/悬停/锁定/进入
│   │               CampusMapBuilding.cs       # 单栋楼（大厅的"全景入口"展台也挂它）
│   │               CampusMapCatalog.cs        # 配置表 ScriptableObject
│   │               CampusMapPointer.cs        # 指向射线与落点圈（地图台/全景场景共用）
│   │               CampusMapFade.cs           # 切场景黑场过渡
│   │               CampusMapPanoPreview.cs    # 未开放楼的全景照片预览球
│   ├── Pano/       CampusPanoGallery.cs       # ★ 全景场景主控：天空盒 + 弧形控制条 + 曝光过渡
│   │               CampusPanoButton.cs        # 缩略图 / 上一张 / 下一张 / 回大厅 按钮
│   │               CampusPanoLibrary.cs       # 全景照片库 ScriptableObject
│   ├── GuideFlow/  GuideFlow.cs / GuideFlowTypes.cs / GuideFlowDirector.cs /
│   │               GuideVideoPresenter.cs / GuideVideoLibrary.cs   # ★ 引导流程与视频
│   ├── Tour/       CampusTourGuide.cs / CampusTourCheckpoint.cs / CampusTourPortal.cs
│   ├── Gallery/    CampusGalleryViewer.cs     # 照片浏览球（旧做法，已被 Pano 场景取代）
│   └── UI/         CampusPanelFitter.cs / CampusPanoramaLock.cs
└── Editor/         GuideFlowEditor.cs（事件编辑器）/ GuideFlowSetup.cs（一键装配菜单）
                    CampusMapSetup.cs（★ 地图台一键生成/校验/归档旧大厅）
                    CampusPanoSetup.cs（★ 全景库+材质+场景 一键生成/校验）
```

## 运行期装载路径（改路径时必看）

| 装载对象 | 方式 | 路径/名字 | 注意 |
|---|---|---|---|
| XR Origin 变体 | `Resources.Load` | `Core/Complete XR Origin Set Up Variant` | 字符串在 `CampusVRCoreBootstrap.RigResource` |
| XR Interaction Simulator | `Resources.Load` | `Core/XR Interaction Simulator` | 字符串在 `SimulatorResource` |
| 输入键位表 | `Resources.Load` | `Core/CampusControls.inputactions` | 字符串在 `CampusInput.AssetResourcePath`；**改键位只改这个资产**，代码不用动 |
| 玩家出生点 | `GameObject.Find` | 对象名 `PlayerSpawn`（返回点：`DormitoryReturn` / `ClassroomReturn` / **`MapReturn`**） | 改名即断 |
| 跨场景切换 | `CampusSceneRouter` → `SceneManager.LoadScene` | 场景名 `Hall` / `Model_Dormitory` / `Model_Classroom` / `Scene_Panorama` | **必须在 ProjectSettings > Build Settings 清单里**；不要在场景里另加 `LoadScene` |
| 地图"建筑↔场景" | 场景引用（非 Resources） | `Assets/CampusVR/Config/CampusMapCatalog.asset` | 由 `Prefabs/Map/MapTable.prefab` 上的 `CampusMapTable.catalog` 指向 |
| 全景照片库 | 场景引用（非 Resources） | `Assets/CampusVR/Config/CampusPanoLibrary.asset` | 由 `Scene_Panorama/全景/CampusPanoGallery.library` 指向；**只有这个场景引用全景贴图**，大厅不再常驻 |
| 引导流程资产 | 场景引用（非 Resources） | `Assets/CampusVR/GuideFlow/*.asset` | 由场景里 `引导流程/GuideFlow` 的 `GuideFlowDirector.flow` 指向 |
| 引导视频 | 场景/预制体引用 | `Assets/CampusVR/Art/Videos/*.mp4` | 由 `GuideVideoLibrary` 按 id 登记 |

> 只有 `Assets/CampusVR/Resources/Core/` 这一个 Resources 目录是为运行时装载服务的。
> 不要把普通素材丢进 Resources：里面的东西会被无条件打进包且无法被裁剪。

## 移动（官方 XRI）

移动**全部是 XRI 官方组件**，代码只做配置与开关（`Scripts/Core/CampusLocomotion.cs`）：

- **传送**：左摇杆前推 → `ControllerInputActionManager` 打开左手 `Teleport Interactor`
  → `XRRayInteractor` 命中 `TeleportationArea` → 松开 → `TeleportationProvider`
  → `XRBodyTransformer` 把**脚底**对齐落点。
- **转向**：`SnapTurnProvider`，`turnAmount = 30°`（`CampusLocomotion` 里配），
  左右推杆转身、后推 180° 回身、绕脚下竖轴转。
- **落点资产**：`TeleportationArea` 挂在 `Art/Architecture/Prefabs/Floor/Floor_4x4.prefab`
  的 `Mesh` 子物体上（交互层 = `Teleport`）。**新地面预制体必须照做**，否则那一片落不了。
  沙盘台 / 墙 / 天花板不挂 → 天然不可传送。
- **关掉的官方 provider**：连续移动、连续转向、抓取移动、攀爬、跳跃
  （和本工程“左摇杆=传送/转向、侧键=抓握、A=互动”冲突，见 `DisableConflictingProviders`）。
- **锁移动**：全景场景、MR 模式调 `CampusLocomotion.SetLocomotionEnabled(false)`
  （关 SnapTurn + CIAM，并收掉传送射线）。
- **按键分工**：`teleportWithLeftHand`（默认 true）= 传送+转向在左手；
  设为 false 就是官方默认的右手。
- 旧的 `CampusTeleportLocomotion`（自研头朝向弧线 + 手算落点）已弃用，保留作回退，不再挂载。

## 引导流程（GuideFlow）

三个主场景各挂一套引导流程，入口统一在场景层级 `引导流程/GuideFlow`（挂 `GuideFlowDirector`）。

- **事件模型**：每个事件 = 一个触发条件（流程开始 / 进入检查点 / 定时 / 按主键 / 使用传送门 /
  标记置位 / 手动）+ 一串动作（说台词 / 播视频 / 播语音 / 导游走位 / 显隐物体 / 设标记 / 等待 /
  等按键 / 切换立绘 / 清空字幕 / 结束流程）。同时触发的事件会排队执行，不会抢麦。
  换场景不放动作，统一走传送门（`CampusTourPortal`），流程只用 `使用传送门` 条件监听。
- **跨场景记忆**：`GuideFlowMemory`（静态类）保存 flags、已播事件、已完成流程；切场景不丢，
  重新 Play 清空。大厅的收尾事件就是等教室流程置位 `visit.classroom` 后才触发。
  `结束流程` 只让"只触发一次"的事件停播；`once=false` 的事件继续响应，自由漫游讲解也用它。
- **视频**：`GuideVideoPresenter` 挂在 `Guide_Presenter.prefab` 根上，子物体 `GuideVideoScreen`
  是视频面板；片段统一登记在 `GuideVideoLibrary` 里按 id 取。当前 `0.mp4`（教室）已启用，
  `1–4`（食堂/机房/篮球场/羽毛球场）标了"预留"，对应场景建成后取消勾选即可。
- **大厅跟随**：`CampusGuideFollower` 只挂在 Hall 场景的导游上，导游站到玩家右前方保持距离跟随；
  引导流程讲话/播视频时暂停，讲完继续。建模场景不加，导游按 `stations` 站位讲解。
- **检查点**：`CampusTourCheckpoint` 只是触发区 + 圆环/箭头高亮，只有 `radius` / `resetScale` /
  `checkpointId` 三个参数；讲解字段（原 `line` / `voiceLine` / `advanceGuideStation` 等）已删除，
  所有台词与动作只在流程资产里。旧检查点讲解已迁成流程里 `once=false` 的可重复事件。
- **编辑入口**：选中 `Assets/CampusVR/GuideFlow/*.asset`，Inspector 即事件编辑器（本工程自定义面板）；
  菜单 `Tools > CampusVR > 引导流程` 提供重建/装配/校验。详细操作见
  `Assets/CampusVR/Docs/HOWTO_引导流程.md`。
- **一次性数据迁移**：`Assets/CampusVR/Editor/GuideFlowAutoMigrate.cs` 在工程首次打开（无
  `ProjectSettings/GuideFlowDataVersion.txt` 标记）时自动重建流程资产、给三个场景写死检查点 id，
  完成后写标记，不会重复执行。

## 地图传送（CampusMap）

大厅不再用"走近传送门按键"，而是**一张 1.22 × 0.95 m 的校园 3D 沙盘**（模型
`Art/Models/CampusMap.fbx`，源文件原先叫 `ditu mesh.fbx`，现由 ① 菜单从 Resources 挪过来）。

- **模型实况**：22 个独立 Mesh 节点（`BaseU` 底座 + `road` 地面 + 20 栋楼），单位厘米，
  导入后约 0.98 × 0.76 m；**没有贴图、没有碰撞体**，材质/拾取体由生成工具补。
  楼体只有 0.5–3.5 cm 厚，所以建筑组做了 **2 倍竖向夸张**（底座不变形）。
- **交互**：右手柄射线 → 命中楼体（trigger 拾取体，比楼体大 3–8 mm）→ 抬升 + 变色 + 名牌 →
  停留 `lockSeconds`(0.3s) 后落点圈收拢 → 按主键 A 进入。`activateRadius` 3.6 m。
  楼只有 1 cm 级厚，所以**不用网格拾取**；拾取体是 trigger。
  沙盘台整体**没有 TeleportationArea**，官方传送射线落不上去。
- **数据**：`Config/CampusMapCatalog.asset` 一行一栋楼（`nodeName` / `displayName` /
  `sceneName` / `returnSpawn` / `photos`）。`sceneName` 留空 = 建设中，按 A 打开全景照片预览。
- **配色/高亮**：20 栋楼共用 1 个材质，悬停用 `MaterialPropertyBlock` 改
  `_BaseColor`/`_EmissionColor`，不换材质、不拆批次。
- **切场景**：`CampusMapFade` 黑场 0.12 s → `CampusSceneRouter.Enter(scene, "MapReturn")`。
  回来落在 `MapReturn`，正好继续挑下一栋。
- **与引导流程的关系**：`CampusSceneRouter.Used` 是唯一广播点，`CampusTourPortal` 与
  `CampusMapTable` 都会走它，所以 `GuideTriggerType.OnPortalUsed`（"使用传送门"）
  在**地图选楼时同样触发**，三个流程资产不需要改。
- **旧大厅**：整份归档在 `Scenes/Archive/Hall_旧传送门版.unity`，**不要加回 Build 清单**。
  建模场景里的回程传送门暂时保留（Phase 2 换成"摇杆按下呼出浮空地图"）。
- **装配入口**：`Tools > CampusVR > 地图 > ①生成预制体 / ②校验 / ③归档旧大厅+生成新大厅`，
  操作细节见 `Docs/HOWTO_地图传送.md`。
- **全景入口**：大厅 `全景入口/PanoEntrance`（相框展台）挂的也是 `CampusMapBuilding`，
  所以它复用地图台的射线/A 键，只是 `sceneName = Scene_Panorama`。

## 全景浏览（CampusPano）

大厅原来那三个 9 m 全景球（`Sphere_Dormitory` / `Sphere_Classroom` / `Sphere_Gallery`）
连同三块展区标牌、拴在球上的三个检查点**已删除**，全景照片搬进独立场景
`Scenes/Scene_Panorama.unity`。原因：37 张 2:1 全景全部序列化在球体预制体里，
**一进大厅就全部常驻**（ARCHITECTURE 老待办第 7 条）；而且球体头顶极点挤压严重。

- **渲染方式**：`Skybox/Panoramic`（经纬度映射、360），照片当天空盒铺在无穷远。
  没有几何体、没有接缝、无视差、1 个 DrawCall。切换照片 = 换 `_MainTex` + `_Exposure`
  从 0 淡到 1（0.35 s）。用反法线球/立方体贴图的做法对比见 `Docs/HOWTO_全景浏览.md` 第二节。
- **控制条**：正前方 1.95 m 一段弧形条 —— 5 个缩略图（中间是当前）+ `‹ ›` + `回大厅` +
  标题（第几张/共几张）+ 一行提示。**缩略图/按钮是运行时按库生成的**，场景本身几乎空的，
  改布局只改 `CampusPanoGallery` 上的参数。
- **交互**：右手柄射线（没指中时视线兜底）→ 悬停高亮 → **A** 选中 / **扳机** 下一张 /
  **B** 回大厅（`CampusSceneRouter.ReturnToHall()`，落 `MapReturn`）。进场景后**关掉瞬移**。
- **数据**：`Config/CampusPanoLibrary.asset`（`displayName` + `photo`），由
  `Tools > CampusVR > 全景 > ①` 扫描 `Art/Panoramas/Pano_Campus_*.jpg` 增量维护。
- **画质现状**：源图 7680×3840，但导入上限 2048、没开 mipmap → 单眼约 512 像素，偏糊。
  升 4096 + mipmap + Android ASTC 6x6 是下一步（代价：36 张重新导入几分钟）。
- **按钮拾取体是 trigger**：地图/全景的指针射线用 `Collide` 才认；
  官方传送只认 `TeleportationArea`，点按钮不会把人传走。

## MR 透视（CampusMR）

`Hall` 根节点 **「MR 模式」** 挂 `CampusMRMode`，按 **手柄菜单键 ≡ / 键盘 `M`** 在「VR 大厅」与
「真实房间 + 桌面沙盘」之间切换。操作与全部参数见 `Assets/CampusVR/Docs/HOWTO_MR透视.md`。

- **进去做的事**：开透视（`PXR_Manager.EnableVideoSeeThrough`）→ 相机 Clear Flags 改 **SolidColor**、
  背景 alpha 改 **0**（PICO 官方前置条件）→ 关掉「地面/墙体/标牌」的 **Renderer** →
  藏展台底座与名牌、把**盘面**贴到 `tableHeight`（默认 0.74 m）并转向玩家 → 锁瞬移 → 环境光换 Flat 灰光。
- **退出必须全部还原**：`OnDisable` / `OnDestroy` 会还原相机、环境光、Renderer、地图变换和透视开关。
  透视是**静态状态**，切场景前不还原，宿舍/教室/全景三个场景会一起变成黑底 —— 这段还原逻辑不能删。
- **只关 Renderer、不关 GameObject**：透视没有深度遮挡，虚拟地板会画在真实地板上面；
  但地板碰撞体一没，玩家会直接掉出场景、还能穿墙。这是本组件最容易改错的一行。
- **编辑器 ≠ 真机**：Editor 下没有摄像头画面（原生透视接口在 Editor 不可用，已捕获并只提示一次），
  只能调位置/缩放/朝向；透视本身必须打包到 PICO 真机验证。
- **待确认**：PICO XR 6.1.1 自述要求系统 5.13.0+（并注明 Neo3 / PICO 4 系列暂不支持，
  该段文字停留在 3.2.0），**上真机前先按官方硬件要求核对目标机型**。

## 第三方（Assets/ThirdParty）

| 目录 | 内容 | 说明 |
|---|---|---|
| `XRInteractionToolkit/` | XRI 3.1.2 官方示例的**存活部分**（约 120 个文件） | 含 XR Device Simulator（编辑器验收用）与 Starter Assets（rig 依赖其脚本与传送准星） |
| `VRTemplate/` | VR 模板存活文件（约 30 个） | rig 变体的基底预制体在这里，属运行时依赖 |

**注意**：这两个目录里的 `.asmdef` 是编译范围的关键——XRI 通过 `InternalsVisibleTo`
只对特定程序集名开放内部 API，删掉 asmdef 会让示例脚本编译失败。清理时务必保留。

## 清理与维护约定

- **不要**把素材放回 `Assets/Resources`（除 `CampusVR/Resources/Core`）。
- **不要**手工搬动 `Settings/`、`XR/`、`XRI/`、`TextMesh Pro/`：它们被 ProjectSettings 按 GUID 引用。
- 删除资产前先确认无人引用；Unity 会以警告形式提示"某 .meta 找不到对应资产"。
- 移动资产请连 `.meta` 一起移动（GUID 不变，所有引用自动跟随）。
- 版本控制：`Library/`、`Temp/`、`Logs/`、`UserSettings/` 已由 `.gitignore` 排除。
- 大体积二进制素材（`*.jpg` `*.fbx` `*.ttf`）**不入库**，只保留其 `.meta`（GUID 稳定，
  引用不受影响）；素材母本随工程目录拷贝分发，细节见 `README_验收说明.md` 的“素材分发”。

## 已知待办（按优先级）

1. **独立机适配**：切 Android 构建目标、IL2CPP + ARM64、OpenXR+Quest 特性组、
   纹理内存与 MSAA/阴影预算下调、单 Pass 实例化确认。
2. **编辑器专用代码隔离**：F1 面板与 logcat 诊断已收进 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`；
   还剩桌面播放器里的 `XR Interaction Simulator` 与 `CampusDesktopFallback`（PICO 包已排除，
   `ShouldLoadSimulator()` 只放行编辑器与桌面播放器）。
3. **中文字体**：现有代码用 `Font.CreateDynamicFontFromOSFont` 走 Windows 系统字体，
   Android 上会掉字；应统一到 TMP + 普惠体 SDF。
4. **碰撞**：桌面兜底用 `MoveCameraToWorldLocation` 逐帧平移，无碰撞（可穿墙）。
5. **性能**：每帧 GC 分配约 276 次 / 13.9 KB；模块未标 Static（无静态批处理）；
   质量档位中 Medium/High/Very High 未挂渲染管线。
6. **光照**：三个主场景均为 0 烘焙光照、0 反射探针、0 光探针，仅 1 盏平行光 + 天光。
7. **全景照片画质**：已经换成 26 张 7680×3840 实拍（中文命名），导入 4096 + mipmap + Android ASTC 6x6，
   视野内约 1024 像素（PICO 单眼约 2000，差 2 倍，够看）。剩余可做：
   - 重点几张提到 8192（单张 22 MB）；或给贴图开 **Streaming Mipmaps** 压显存；
   - 26 张是进 `Scene_Panorama` 时一次加载（Android 约 130 MB），再多就要上按需加载。
8. **全景照片还没接到"具体楼"**：现在按楼名做包含匹配（图书馆→图书馆1楼/内部 6 张、一食堂→6 张、
   体育馆/体育场/篮球场/教学楼/实验楼/围合楼各 1-3 张），匹配不到的楼（二食堂、快递中心、
   教师宿舍、E 教…）会退回全部照片。要精确到"某栋楼只看某几张"，在 `CampusMapCatalog` 那行的
   `photos` 里拖，或把照片命名改成跟楼名一致。
8. **引导视频**：`1–4.mp4`（食堂 / 计算机机房 / 篮球场 / 室内羽毛球场）对应的场景尚未建成，
   视频库里标为"预留"；场景做好后取消 `reservedForLater` 并在流程里加"播视频"动作。
9. **引导流程覆盖**：目前只做了大厅开篇 + 宿舍/教室进门引导；新增展区时按
   `Docs/HOWTO_引导流程.md` 第六节接一套流程，并在 `ProjectSettings > Build Settings` 登记场景。
10. **地图只接了两栋楼**：`CampusMapCatalog` 里 20 栋楼目前都还没填 `sceneName`
    （宿舍/教室归哪栋需人工认定），填上即刻生效；`Photos` 与"哪栋楼"的对应关系也还没填，
    建设中楼暂时都放 36 张校园全景的总表。
11. **场景内呼出地图（Phase 2）**：`CampusMapSummoner` 还没做，所以建模场景里换目的地
    仍要按 B 回大厅；摇杆按下这个键位在 `CampusInput` 里是空闲的，已为它留好。
12. **大厅地图台的补光**：场景只有 1 盏平行光 + 很暗的天光，沙盘体块侧面偏黑；
    需要的话在地图台正上方加一盏小范围补光（1 盏灯，成本可忽略）。
13. **MR 只做了大厅**：`CampusMRMode` 目前只挂在 `Hall`，建模场景/全景场景进 MR 还没做。
    下一步可选：① 用平面检测（`PXR_PlaneDetectionManager`）自动认桌面高度，替掉手填的
    `tableHeight`；② 用空间锚点把沙盘钉在真实桌面上，重开应用还在原位；③ 给 MR 加一个
    手柄可拖的"高度/距离"微调，省得回 Inspector 改参数。
