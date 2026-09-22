# Campus VR Core 迁移版（校园导览重构版）

基于 Unity 2022.3.62f3c1 (LTS) + XR Interaction Toolkit 3.1.2 的校园 VR 导览应用。

**架构变更**：已移除旧版“运行时纯代码生成场景”（CampusVRCoreBootstrap 中的 Build*/Make*），
场景改为**真实预制件模块 + 真实素材**组装，可在编辑器直接精修。详见
`Assets/CampusVR/Docs/GUIDE_人工精修说明.md`。

## 场景

- `Assets/CampusVR/Scenes/Hall.unity`：入口大厅（已重建）：模块化地面/墙体、全景球展示区（宿舍/教室/照片墙）、导游立绘与检查点导览、蓝色传送门。
- `Assets/CampusVR/Scenes/Model_Dormitory.unity`：宿舍建模场景（已重建，规格同教室）。
- `Assets/CampusVR/Scenes/Model_Classroom.unity`：教室建模场景（已重建）。
- `Assets/CampusVR/Scenes/Dev/Dev_TourSample.unity`：模块+导游全链样板间（试跑用，不在 Build 清单）。

## 验收操作（最新）

1. 打开 `Hall.unity` 点击 Play。
2. `W/A/S/D` 移动；`Q/E`（PageUp/Down）升降；按住鼠标右键转向。VR：左手摇杆移动。
3. 入口处导游立绘自动面向你；走近各检查点（地面橙环+浮动箭头）自动弹出导游词。
4. 宿舍展区：踏上蓝色传送门按 `M`（或右手主键）→ 进入宿舍建模；`R`（或右手次键）返回大厅（落在宿舍展区前）。
5. 教室展区：同上链路进入/返回。
6. 照片浏览球：进入球内按 `N`（或右手主键）切换 37 张校园照片。

## VR 基础

运行时由精简引导器 CampusVRCoreBootstrap 装载 VR Core 官方 XR Origin、控制器模型与
XR Interaction Simulator（含桌面兜底移动）。首次打开或资源变更后请等待导入完成再 Play。

## 运行前须知

- 控制台以 0 Error 为准。
- 三张主场景均已重建为真实预制件场景；`Model_Dormitory` 的旧版“用户实验内容”已在确认授权后被覆盖。

## 素材分发（重要）

大体积二进制素材**不进 git**（`.gitignore` 里的 `*.jpg` / `*.fbx` / `*.ttf`），
版本库里只保留它们的 `.meta`（GUID 不变，场景/预制体的引用照旧稳定）：

| 素材 | 体积 | 说明 |
|---|---|---|
| `Assets/CampusVR/Art/Panoramas/*.jpg` | 261M | 36 张 7680×3840 全景（导入上限只有 1024/2048，源图属超规格） |
| `Assets/CampusVR/Art/Models/*.fbx` | 107M | DormitoryModel / ClassroomModel |
| `Assets/**/*.ttf` | 26M | 普惠体（SDF 的源字体）+ SimHei（无引用） |

所以**克隆仓库拿不到这些素材本体**，必须随工程目录一并拷贝，或者向我索取归档包。
`.git` 已由 429M 压到 8.7M，历史重写为 3 个提交；重写前的完整仓库保留在
`~/cvr-git-before-rewrite/`，素材原件归档在 `~/campusvr-binaries-*.tar`。

`Library/` 是本机缓存（原本 2.5G），已删除；**下次用编辑器打开本工程会自动重新导入**
（两个 FBX + 37 张图 + 全部包，视机器约 10–30 分钟），届时 `Library/` 会重新长回来。