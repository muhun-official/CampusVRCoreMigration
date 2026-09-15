# Campus VR 校园导览 — 场景模块与人工精修说明

> 本文档面向“在 Unity 编辑器里继续手工精修”的组员。
> 旧版“运行时纯代码拼场景”（CampusVRCoreBootstrap 内 Build*/Make* 全家桶）已整体移除；
> 现在的场景是**真实预制件实例 + 真实资源**，可在 Hierarchy/Project 里直接改。

## 1. 目录职责

```
Assets/
├── CampusVR/
│   ├── Scripts/                        # 全部游戏脚本（无命名空间，编译到 Assembly-CSharp）
│   │   ├── CampusVRCoreBootstrap.cs    # 精简引导：XR Origin/Simulator 装载 + 出生点 + 输入
│   │   ├── CampusTourGuide.cs          # 导游立绘：Billboard/站间移动/表情/字幕/语音位
│   │   ├── CampusTourCheckpoint.cs     # 检查点：近距触发导游词 + 圆环/箭头高亮
│   │   ├── CampusTourPortal.cs         # 传送门：进 Model_*/回 Hall；R/次键快捷返回
│   │   └── CampusGalleryViewer.cs      # 照片浏览球：Inspector 拖纹理列表，N 切换
│   ├── Architecture/
│   │   ├── Materials/                  # 校园风基础材质（可换 CC0 贴图）
│   │   │   └── Panoramas/              # 全景球专用 Unlit 双面材质
│   │   ├── Textures/Procedural/        # 程序化无缝贴图（可整包替换为 CC0）
│   │   └── Prefabs/
│   │       ├── Floor/Floor_4x4         # 地板 4×4m（顶面 y=0）
│   │       ├── Wall/Wall_4x3           # 直墙 4×3m
│   │       ├── Window/Wall_Window_4x3  # 窗墙（中部窗洞+半透明玻璃）
│   │       ├── Doorway/Wall_Doorway_4x3# 门洞墙（洞 1.1×2.1m）
│   │       ├── Corner/Corner_90        # 直角转角（两臂各 4m）
│   │       ├── Ceiling/Ceiling_4x4     # 顶棚 4×4m（底面为原点，放 y=3 处）
│   │       ├── Column/Column_Trim      # 装饰柱 3m
│   │       ├── Door/Door_Simple        # 木门（铰链轴在 x=0 底部）
│   │       ├── Sign/Signboard_Text     # 标牌（Label 子物体改文字）
│   │       └── Portal/                 # PanoramaSphere / GallerySphere 全景球
│   ├── TourGuide/Prefabs/
│   │   ├── Guide_Presenter             # 导游立绘（Portrait/Subtitle/voice）
│   │   ├── Checkpoint_Guide            # 检查点（Ring/Arrow 子物体）
│   │   └── Portal_ToScene              # 传送门（Disc/Label）
│   └── Scenes/                         # 各 .unity（见 §3）
├── Resources/
│   ├── tutor/tutor.png                 # 导游立绘（Sprite，高约 1.8m；后续差分图放同目录并拖进 expressions）
│   ├── Models/*.fbx                    # 宿舍/教室模型（导入设 1:1，无旋转偏移）
│   └── Panoramas/*.jpg                 # 37 张全景（素材源，勿删）
└── Scenes/  Dev_TourSample.unity       # 样板间（模块+导游全链试跑）
```

## 2. 模块使用约定

- **轴心**：地板/墙/转角/顶棚/门等模块根都在“底部、中心”，放进场景位置即贴地（顶棚要放 y=3）。
- **材质**：模块引用 `Architecture/Materials/` 下材质，改材质=所有实例一起变。
- **替换 CC0 贴图**：把下载的图片（如 ambientCG 的 1K-JPG）放进 `Textures/Procedural/` 旁或新子目录 → Unity 导入 → 把 `Campus_Floor_Wood` 等材质的 `_BaseMap` 换成新贴图（Tiling 按需调）。免版权源：ambientcg.com / polyhaven.com / kenney.nl。
- **加新模块**：直接复制现有 prefab 改名，或做原始几何体后 `Assets > Create > Prefab`。

## 3. 场景与出生点命名（脚本按名字找）

| 场景 | 用途 | 出生点标记 |
|---|---|---|
| Hall | 入口大厅：入口/导游/检查点×4/宿舍·教室全景球+传送门/照片浏览球 | `PlayerSpawn`(入口)、`DormitoryReturn`、`ClassroomReturn` |
| Model_Dormitory | 宿舍建模参观 | `PlayerSpawn`；北侧传送门回 Hall |
| Model_Classroom | 教室建模参观 | `PlayerSpawn`；北侧传送门回 Hall |
| Dev_TourSample | 样板间（试跑，不在 Build 清单） | `PlayerSpawn` |

- 从建模场景回大厅落在哪个点 = 进场景时传送门 `returnSpawn` 记的名。
- **改名注意**：改了出生点物体名或传送门 returnSpawn，务必同步，否则落到原点。

## 4. 导游系统速查

> 详细操作流程（改对话文本 / 调导游走位 / 新增传送点）见 **`HOWTO_导游与传送点.md`**。

- `Guide_Presenter`：`Portrait`(SpriteRenderer)/`Subtitle`(TextMesh)/`voice`+`voiceLines`(语音位)/
  `stations`(Transform[]，站间自动移动)/`expressions`(差分立绘，`SetExpression` 切换)。
  - **朝向**：`billboard=true` 时导游根物体在 `LateUpdate` 里朝向玩家（取 `CampusVRCoreBootstrap.Viewer`，
    即 VR 头显相机），且约定“根物体 +Z 背对相机”，因此 `Portrait`/`Subtitle` 及其子物体保持
    identity 旋转即可正面朝相机。注意 TextMesh/Sprite 正面在 -Z，别反向。
  - **字幕与对话框**：`Subtitle` 位于人物前方偏下（local ≈ (0, 0.62, -0.72)），
    下挂两块面板：`DialogBox`(圆角白底) + `DialogBox_Border`(圆角描边)，随字幕一起正对相机且无碰撞体。
    **显示时按文字行数/最长行自动缩放**（留白 `boxPaddingX/boxPaddingY` 可调），
    **无文字自动隐藏**（`hideDialogWhenEmpty`）。
    样式贴图来自 VR 模板 `VRTemplateAssets/Sprites/UI/Round Radius 10(.Outline)`，
    材质：`Architecture/Materials/Campus_Panel_Round.mat` / `Campus_Panel_RoundOutline.mat`。
  - **面板绘制约定**（避免镜像/被挡）：面板与文字的正面都在 **-Z**，三者 Z 顺序为
    文字 `z=0` → 白底 `z=+0.015` → 描边 `z=+0.03`（+Z 为背离玩家方向）。
  - **自动换行**：`wrapChars`（默认 14）按字符数折行，长导游词不会拉成超宽一条；0=不折行。
- `Checkpoint_Guide`：`radius` 触发半径、`line` 导游词、`voiceLine`(语音位)、`expressionIndex`、
  `advanceGuideStation`(触发后导游走到第几站)、`ring`/`arrow`(高亮件)。加检查点=复制一份改文案/位置。
- `Portal_ToScene`：`targetScene`(Model_Dormitory/Model_Classroom/Hall)、`returnSpawn`、
  `radius`、`requireButton`、`returnWithSecondary=true` 时目标 Hall 可在场景内任意处按 R/次键返回。
- `GallerySphere`（照片浏览球）：选中后在 Inspector 的 `photos` 里直接拖纹理排序；`radius`、可选 `caption`。
  - **全景观看锁定**：球上挂了 `CampusPanoramaLock`——玩家在球内（`radius` 默认 4.6m）按 **M/右手主键**
    后，视角被锁定到**球心**（`centerPoint` 留空即球心），得到完整 360° 全景；
    按 **N** 切换照片，按 **R / 右手次键** 退出并回到原站位（再按 M 也可退出）。
    想给别的球也加：把 `CampusPanoramaLock` 加到球物体上、设好 `radius` 即可（`centerPoint` 可指向自定义球心）。

## 5. 操作键（桌面 / VR 双模，同旧版）

- `W/A/S/D` 平移、`Q/E`(PageUp/Down) 升降、按住鼠标右键转向；VR 用左手摇杆移动。
- 主键 = `M` / 右手主键：进入传送门/确认；**在照片浏览球内 = 锁定视角到球心（全景观看）**。
- `N` / 右手主键：全景照片切换（球内）。
- `R` / 右手次键：建模场景内返回大厅；**在照片浏览球内 = 退出全景锁定并回到原站位**。

## 6. 验收清单（交作业前逐项打勾）

- [ ] 打开 `Hall.unity` → Play：出生在入口、导游出现并面向你、标题/操作可读
- [ ] 走近宿舍全景球旁蓝色传送门按 M → 进入宿舍建模场景，导游词触发
- [ ] 建模场景绕行查看模型 → 按 R 或踩北侧传送门回到大厅（落在宿舍展区前）
- [ ] 教室同链路往返正常
- [ ] 照片浏览球：走进球内按 **M** 锁定视角到球心（360° 全景）→ 按 **N** 逐张切换 37 张 → 按 **R** 退出并回到原站位
- [ ] VR 头显试跑：手柄移动/主键/次键符合上面约定，无穿墙失控
- [ ] Console 无 Error

## 7. 已知待办 / 注意

- ~~Model_Dormitory 待覆盖~~ 已完成（2026-09-08）：宿舍场景已按“教室同规格”重建为真实场景
  （模块地面 + 宿舍 FBX 缩放至 14m + 导游/检查点×3 + 返回传送门 + PlayerSpawn）。
  重建内容的副本仍在 `Assets/Scenes/Dev_DormPreview.unity`，可对照或删除。
- 教室/宿舍 FBX 均按导入姿态摆放（1:1 无旋转偏移，自动适配最长边 14–15m）；
  若视觉上需要修正，在场景里旋转/缩放模型即可，无需改脚本。
- 导游语音素材暂缺：把音频拖进 `Guide_Presenter` 的 `voiceLines` 与检查点 `voiceLine` 即可，无需改脚本。
- 中文字体（TMP 方案，与模板 SampleScene 一致）：所有文本使用 **TextMeshPro** 组件 +
  字体资产 **`Assets/CampusVR/Fonts/AlibabaPuHuiTi SDF.asset`**（由 `AlibabaPuHuiTi-3-65-Medium.ttf` 生成）。
  - 生成方式（必须用官方流程，脚本生成的资产 material 会丢）：`Window > TextMeshPro > Font Asset Creator`
    → Source Font File 选该 ttf → Sampling 90 / Padding 9 / SDFAA / Atlas 2048 →
    Character Set 选 `Characters from File` 指向 `Fonts/campus_charset.txt`（213 字，覆盖全部文案），
    或把 Atlas Population Mode 设为 **Dynamic** 以支持任意中文 → Generate → 存为该路径。
  - 换字体：照上面再生成一份资产，把各 TMP 组件的 `Font Asset` 换掉即可（或让我批量重指向）。
  - `SimHei.ttf` 已弃用，可删；`ApplyCjkTextFonts` 仅对遗留 TextMesh 兜底，新内容不再使用。
- 面板自适应：`CampusPanelFitter`（挂在标牌/对话框/传送门根物体上）按 TMP 文字实测大小自动缩放
  `panels[]` 里的面板，`charHeight` 控制字高、`paddingX/Y` 控制留白。改完文字无需手调面板。
  当前默认值（想整体放大/缩小就改这一个数）：标牌 `charHeight=0.14`、传送门标签 `0.095`、
  导游对话框 `0.12`；标牌留白 `paddingX=0.40 / paddingY=0.30`，描边外扩 `outlineExtra=0.12`。
  **调大小请改 `charHeight`，不要把标牌根物体缩放**（根缩放会连面板一起放大，数值不好控；
  面板本身已按文字自动算尺寸）。各标牌内容已写入操作说明，位置在出生点正前方（yaw=0，正面朝玩家）。
- 导游站位：大厅在入口正前方 `(0,0,-10)`；宿舍/教室/预览 在出生点前方 `(2.6,0,-7)`（原先站在
  玩家身后导致“看不到对话框”）。改位置时同时看一眼两个 `GuideStation_XX` 是否仍在可视路径上。
- 开发者注意（MCP 助手）：
  1) 编辑器进程重启后，execute_code 用非 UTF-8 编译源码，C# 里的中文会变成 `?`——写中文请用 `\uXXXX` 转义。
  2) 用脚本改完场景后**必须** `EditorSceneManager.MarkSceneDirty(scene)` 再 `SaveScene`，
     否则改动不会落盘（本次标牌文案丢失就是这个原因）；必要时再 `EditorUtility.SetDirty(组件)`。
- 层级整洁约定：各场景顶层只放分类父物体（灯光与天空/XR 与系统/地面/墙体/全景展示/传送门/
  导游/导游检查点/标牌/出生点/其它）。新增实例请直接拖进对应父物体；MCP 脚本在创建任何
  物体前必须先 `EditorSceneManager.SetActiveScene(目标场景)`，否则会误挂到当前激活场景。
- 开发提示：Unity MCP 的本地 HTTP 服务不会随编辑器自动启动；编辑器重启后需在
  MCP-for-Unity 窗口手动开启（地址 http://127.0.0.1:6666/mcp，Streamable HTTP）。
