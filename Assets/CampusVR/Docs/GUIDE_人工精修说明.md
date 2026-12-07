# Campus VR 校园导览 — 场景模块与人工精修说明

> 本文档面向“在 Unity 编辑器里继续手工精修”的组员。
> 旧版“运行时纯代码拼场景”（CampusVRCoreBootstrap 内 Build*/Make* 全家桶）已整体移除；
> 现在的场景是**真实预制件实例 + 真实资源**，可在 Hierarchy/Project 里直接改。

## 1. 目录职责

> 工程完整结构以根目录 `ARCHITECTURE.md` 为准；这里只列与本手册相关的部分。

```
Assets/
├── CampusVR/                     # 本项目全部自有内容
│   ├── Art/
│   │   ├── Architecture/         # 模块化建筑：Materials / Prefabs / Textures / Meshes
│   │   ├── Models/               # 宿舍/教室 FBX（1:1 导入，无旋转偏移）
│   │   ├── Panoramas/            # 全景照片 Pano_Campus_01..36 / Pano_Classroom
│   │   ├── Sprites/              # 导游立绘等 2D 资源
│   │   └── Videos/               # 引导员讲解视频 0..4.mp4（二进制不入库）
│   ├── Docs/                     # 本手册、HOWTO_导游与传送点、HOWTO_引导流程
│   ├── Fonts/                    # TMP 字体资产 + 普惠体 TTF
│   ├── GuideFlow/                # 引导流程资产：Hall_Flow / Dormitory_Flow / Classroom_Flow + 视频库
│   ├── Prefabs/TourGuide/        # 导游立绘（含视频屏）/ 检查点 / 传送门 预制体
│   ├── Resources/Core/           # 仅运行时动态装载：XR Origin 变体 + XR 模拟器
│   ├── Scenes/                   # Hall / Model_Dormitory / Model_Classroom（Dev/ 为试跑场景）
│   ├── Editor/                   # 引导流程编辑面板 + 一键装配菜单
│   └── Scripts/
│       ├── Core/                 # CampusVRCoreBootstrap（引导器 / 输入 / 桌面兜底）
│       ├── GuideFlow/            # 引导事件系统 + 视频播放
│       ├── Tour/                 # 导游、检查点、传送门
│       ├── Gallery/              # 照片浏览球
│       └── UI/                   # 面板自适应、全景锁定
├── ThirdParty/                   # 第三方示例（XRI 示例、VR 模板残留）
└── Settings|XR|XRI|Text Mesh Pro # Unity 与包自动管理，勿手工搬动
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

> 详细操作流程（改对话文本 / 调导游走位 / 新增传送点）见 **`HOWTO_导游与传送点.md`**；
> 引导流程（事件系统）与导游视频见 **`HOWTO_引导流程.md`**。

- **引导流程（GuideFlow）**：三个主场景的 `引导流程/GuideFlow` 物体上挂 `GuideFlowDirector`，
  指向 `Assets/CampusVR/GuideFlow/*.asset`。事件 = 触发条件 + 动作列表（说台词/播视频/走位/显隐/
  设标记/切立绘/结束导览），选中资产即可在 Inspector 编辑；关键台词与视频 id 都在流程资产里改。
  换场景统一走传送门，流程只监听"使用传送门"。菜单 `Tools > CampusVR > 引导流程` 可重建/装配/校验。
- `GuideVideoPresenter`（挂 `Guide_Presenter` 根）：把视频播到导游身旁的 `GuideVideoScreen` 面板，
  播放时收起立绘、播完恢复；视频按 id 从 `GuideVideoLibrary` 取（`Art/Videos/0.mp4` 已启用，
  1–4 为预留素材，等对应场景做好再启用）。
- `CampusGuideFollower`（只挂在 **Hall** 场景的导游上）：导游跟着玩家走，站到玩家右前方约 1.5m；
  玩家走远超过 `startDistance`(2.6m) 才追、追到 `stopDistance`(1.8m) 以内停下；
  引导流程讲话/播视频期间暂停跟随（`pauseWhileFlowBusy`），讲完继续跟。
  走路时朝行进方向、停下转身面向玩家；建模场景没有这个组件，导游按 `stations` 站位讲解。

- `Guide_Presenter`：`Portrait`(SpriteRenderer)/`Subtitle`(TextMesh)/`voice`(语音播放器)/
  `stations`(Transform[]，流程走位用的路点)/`expressions`(差分立绘，`SetExpression` 切换)。
  讲解内容不在这里，全部在 `GuideFlow/*.asset` 的流程事件里。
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
- `Checkpoint_Guide`：**纯触发区**——只有 `radius`、`resetScale`、`checkpointId`、`ring`/`arrow`(高亮件)。
  讲解词/表情/走位都在流程资产里（`进入检查点` 事件），加检查点 = 复制一份、填 id、回流程加事件。
- `Portal_ToScene`：`targetScene`(Model_Dormitory/Model_Classroom/Hall)、`returnSpawn`、
  `radius`、`requireButton`、`returnWithSecondary=true` 时目标 Hall 可在场景内任意处按 R/次键返回。
  **换场景只有这一条路**（流程里不再有"切换场景"动作）。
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
- [ ] 大厅引导：导游自我介绍 → 依次走近大厅/宿舍/教室/照片墙检查点，字幕按流程出现
- [ ] 教室场景：进门讲解后，导游身旁视频屏播放 `0.mp4`，播完立绘恢复
- [ ] 教室视频播完按 B 回大厅：触发"教室参观后的收尾"（跨场景标记接力），流程结束
- [ ] 流程结束后再走进检查点：检查点恢复自由讲解模式
- [ ] 走近宿舍全景球旁蓝色传送门按 M → 进入宿舍建模场景，导游词触发
- [ ] 建模场景绕行查看模型 → 按 R 或踩北侧传送门回到大厅（落在宿舍展区前）
- [ ] 教室同链路往返正常
- [ ] 照片浏览球：走进球内按 **M** 锁定视角到球心（360° 全景）→ 按 **N** 逐张切换 37 张 → 按 **R** 退出并回到原站位
- [ ] VR 头显试跑：手柄移动/主键/次键符合上面约定，无穿墙失控
- [ ] Console 无 Error

## 7. 已知待办 / 注意

- ~~Model_Dormitory 待覆盖~~ 已完成（2026-09-08）：宿舍场景已按“教室同规格”重建为真实场景
  （模块地面 + 宿舍 FBX 缩放至 14m + 导游/检查点×3 + 返回传送门 + PlayerSpawn）。
- 教室/宿舍 FBX 均按导入姿态摆放（1:1 无旋转偏移，自动适配最长边 14–15m）；
  若视觉上需要修正，在场景里旋转/缩放模型即可，无需改脚本。
- 导游语音素材暂缺：流程事件里加 `播语音` 动作（或直接调用 `guide.PlayClip(clip)`），无需改脚本。
- 引导员视频：`Art/Videos/0.mp4`（主教学楼/教室）已接入教室流程；1–4（食堂/计算机机房/篮球场/
  室内羽毛球场）对应的场景还没做，视频库里标了 `reservedForLater`，场景做好后取消勾选并在流程里
  加一个"播视频"动作即可。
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