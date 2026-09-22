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
│   ├── Panoramas/         # 全景照片 Pano_Campus_01..36 / Pano_Classroom
│   └── Sprites/           # 导游立绘等 2D 资源
├── Docs/                  # GUIDE_人工精修说明.md / HOWTO_导游与传送点.md
├── Fonts/                 # TMP 字体资产（AlibabaPuHuiTi SDF）+ 普惠体 TTF
├── Prefabs/TourGuide/     # Guide_Presenter / Checkpoint_Guide / Portal_ToScene
├── Resources/Core/        # 只有两样：XR Origin 变体、XR Interaction Simulator
├── Scenes/
│   ├── Hall.unity                 # 入口大厅（Build 0）
│   ├── Model_Dormitory.unity      # 宿舍建模场景（Build 1）
│   ├── Model_Classroom.unity      # 教室建模场景（Build 2）
│   └── Dev/Dev_TourSample.unity   # 试跑样板间（不在 Build 清单）
└── Scripts/
    ├── Core/       CampusVRCoreBootstrap.cs   # 引导器：装 rig/模拟器、出生点、统一输入、桌面兜底
    ├── Tour/       CampusTourGuide.cs / CampusTourCheckpoint.cs / CampusTourPortal.cs
    ├── Gallery/    CampusGalleryViewer.cs     # 照片浏览球
    └── UI/         CampusPanelFitter.cs / CampusPanoramaLock.cs
```

## 运行期装载路径（改路径时必看）

| 装载对象 | 方式 | 路径/名字 | 注意 |
|---|---|---|---|
| XR Origin 变体 | `Resources.Load` | `Core/Complete XR Origin Set Up Variant` | 字符串在 `CampusVRCoreBootstrap.RigResource` |
| XR Interaction Simulator | `Resources.Load` | `Core/XR Interaction Simulator` | 字符串在 `SimulatorResource` |
| 玩家出生点 | `GameObject.Find` | 对象名 `PlayerSpawn`（返回点：`DormitoryReturn` / `ClassroomReturn`） | 改名即断 |
| 跨场景切换 | `SceneManager.LoadScene` | 场景名 `Hall` / `Model_Dormitory` / `Model_Classroom` | **必须在 ProjectSettings > Build Settings 清单里** |

> 只有 `Assets/CampusVR/Resources/Core/` 这一个 Resources 目录是为运行时装载服务的。
> 不要把普通素材丢进 Resources：里面的东西会被无条件打进包且无法被裁剪。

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
2. **编辑器专用代码隔离**：`XR Interaction Simulator` 与桌面 WASD 兜底目前会进发布包，
   应改为 `#if UNITY_EDITOR`（或 development build 开关）。
3. **中文字体**：现有代码用 `Font.CreateDynamicFontFromOSFont` 走 Windows 系统字体，
   Android 上会掉字；应统一到 TMP + 普惠体 SDF。
4. **碰撞**：桌面兜底用 `MoveCameraToWorldLocation` 逐帧平移，无碰撞（可穿墙）。
5. **性能**：每帧 GC 分配约 276 次 / 13.9 KB；模块未标 Static（无静态批处理）；
   质量档位中 Medium/High/Very High 未挂渲染管线。
6. **光照**：三个主场景均为 0 烘焙光照、0 反射探针、0 光探针，仅 1 盏平行光 + 天光。
7. **照片球**：37 张纹理全部序列化在预制体里，进大厅即全部常驻，建议改按需加载。
