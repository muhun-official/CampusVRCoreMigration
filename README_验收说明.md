# Campus VR Core 迁移版（校园导览重构版）

基于 Unity 2022.3.62f3c1 (LTS) + XR Interaction Toolkit 3.1.2 的校园 VR 导览应用。

**架构变更**：已移除旧版“运行时纯代码生成场景”（CampusVRCoreBootstrap 中的 Build*/Make*），
场景改为**真实预制件模块 + 真实素材**组装，可在编辑器直接精修。详见
`Assets/CampusVR/Docs/GUIDE_人工精修说明.md`。

## 场景

- `Assets/CampusVR/Scenes/Hall.unity`：入口大厅（已重建）：模块化地面/墙体、导游立绘与检查点导览、
  **校园 3D 沙盘地图台（唯一传送入口）** + **全景照片入口展台**。
  原来的三个全景球已删除。
  旧版大厅（两个蓝色传送门那版）归档在 `Scenes/Archive/Hall_旧传送门版.unity`，**不在 Build 清单里**。
- `Assets/CampusVR/Scenes/Scene_Panorama.unity`：**全景照片场景**——整屏 360° 全景（天空盒渲染）+
  弧形缩略图控制条，扳机翻页、A 选缩略图、B 回大厅。
- `Assets/CampusVR/Scenes/Model_Dormitory.unity`：宿舍建模场景（已重建，规格同教室）。
- `Assets/CampusVR/Scenes/Model_Classroom.unity`：教室建模场景（已重建）——这里有引导员视频讲解。
- `Assets/CampusVR/Scenes/Dev/Dev_TourSample.unity`：模块+导游全链样板间（试跑用，不在 Build 清单）。

## 全景浏览（本轮新增）

大厅地图台左手边的 `全景入口/PanoEntrance` 相框展台 → 指一下按 **A** → 进 `Scene_Panorama`：
整屏就是一张 360° 全景，正前方弧形控制条上有 5 个缩略图（中间是当前）、`‹ ›`、`回大厅`，
**扳机**下一张、**A** 选缩略图、**B** 回大厅（落回地图台前）。详见 `Docs/HOWTO_全景浏览.md`。

生成/重建：`Tools > CampusVR > 全景 > ① 生成全景场景（库 + 材质 + 场景）`，校验用 ②。

## 地图选楼传送（本轮改造）

大厅的两个传送门已换成**校园 3D 沙盘地图台**：走近后用手柄指向某栋楼，停留约 0.3 秒后落点圈收拢，
按 **A** 进入对应场景；还没建场景的楼按 A 会打开它的全景照片。

首次使用先跑这三个菜单（详见 `Assets/CampusVR/Docs/HOWTO_地图传送.md`）：

1. `Tools > CampusVR > 地图 > ① 生成地图台预制体`（同时把模型挪到 `Art/Models/CampusMap.fbx`）
2. `Tools > CampusVR > 地图 > ② 校验建筑-场景对应`
3. `Tools > CampusVR > 地图 > ③ 归档旧大厅并生成"只剩地图台"的新大厅`

然后在 `Assets/CampusVR/Config/CampusMapCatalog.asset` 里给宿舍/教室两栋楼填 `sceneName`，
地图上就点得动了。引导流程不用改：地图选楼同样触发"使用传送门"条件。

## 引导流程（新）

三个主场景各挂了一套**可编辑的引导流程**（事件系统），入口在场景层级 `引导流程/GuideFlow`：

- 事件 = 触发条件（流程开始 / 进检查点 / 定时 / 按键 / 传送门 / 标记）+ 动作（说台词 / 播视频 /
  导游走位 / 显隐物体 / 设标记 / 换场景 / 结束流程），同时触发的事件自动排队。
- 内容在 `Assets/CampusVR/GuideFlow/` 下的资产里改，**不用改代码**（Unity 里有自定义编辑面板）。
- 引导员视频：`Assets/CampusVR/Art/Videos/`（0–4.mp4）+ `GuideVideoLibrary` 登记表；
  视频播在导游身边的 `GuideVideoScreen` 面板上，播放时收起立绘、播完恢复。
  当前 `0.mp4`（主教学楼/教室）已启用，`1–4`（食堂/机房/篮球场/羽毛球场）标了"预留"，
  对应场景做好后取消预留勾选即可。
- 详细操作：`Assets/CampusVR/Docs/HOWTO_引导流程.md`。

## 验收操作（最新）

**PICO 手柄（真机）**

| 操作 | 按键 | 说明 |
|---|---|---|
| **传送** | **左摇杆前推**（左手柄出射线）→ **松开落地** | 官方 XRI：射线打中地板 `TeleportationArea` 才落；沙盘台不挂 Area，落不上去 |
| **转向** | 左摇杆**左右**（30°）；**后推 180° 回身** | 官方 `SnapTurnProvider`（`CampusLocomotion` 配 30°） |
| **互动 / 确认** | **扳机**（A 也可） | 地图选楼、全景入口、全景场景选缩略图、跳过引导台词 |
| **抓握** | **侧键 Grip** | 地图台上按住可以抓着沙盘转（按 B 交还自动朝向） |
| **返回 / 退出** | **B（右）/ Y（左）** | 返回大厅、退出全景预览 |
| 摇杆按下 / 菜单 | — | 预留未用 |

> 键位按主流 VR（Half-Life: Alyx 那套）定的：摇杆=移动（前推传送、左右转身）、扳机=互动、
> 侧键=握持、B=返回。**电脑上怎么模拟**：见 `Assets/CampusVR/Docs/HOWTO_手柄模拟与键位.md`
> （一句话：`I` 前推传送、`J/L` 转身、`T/F` 扳机、`G` 侧键、`B` 返回、`F1` 开调试面板）。

> 移动走官方 XRI：`JumpProvider` / 连续移动 / 抓取移动等在 `CampusLocomotion` 里关掉
> （它们会和“左摇杆=传送/转向、侧键=抓握、A=互动”抢输入），传送与 SnapTurn 保留并由它配置。

**桌面/编辑器**：先按 `]` 选中左手柄，再用 `I`（前推传送，松开落地）/ `J` `L`（转身）/ `K`（180° 回身）
驱动模拟手柄的摇杆——移动走的是官方 XRI，键盘没有直通。
业务交互：`T` 或 `F` = 扳机；`G` = 侧键（按住）；`B` = 返回；`M` = MR 透视；
按住**鼠标右键**拖动转头；`PageUp/PageDown` 临时升降；`W A S D`+`Q/E` 是模拟器在移动虚拟身体；
`F1` 开关左上角的调试面板（仅编辑器/开发包）。
业务键位在 `Assets/CampusVR/Resources/Core/CampusControls.inputactions`（手柄与键盘同表）。

**验收步骤**

1. 打开 `Hall.unity` 点击 Play：约 1.2 秒后导游开始自我介绍；**大厅里导游会跟着你走**
   （站到右前方、保持约 1.5m，讲解时先停下、讲完继续跟）。走近入口的 `welcome` 检查点
   （地面橙环+浮动箭头）会讲"正前方是沙盘地图、左边相框可以看校园全景"。
   （原宿舍/教室/照片墙三个检查点随全景球一起删除了，对应流程事件已停用。）
2. 大厅地图台：走到台前（出生点正前方 12 m 处），把右手柄指向一栋楼 → 楼体抬起 + 变青绿 +
   头顶浮出名字；停留约 0.3 秒 → 落点圈收拢 → 按 **扳机**（桌面 `T`）淡出进入该场景。
   （宿舍/教室要先在 `CampusMapCatalog.asset` 里填好 `sceneName`；没填的楼按扳机会打开全景照片。）
   站在台前按住**侧键**拖动可以抓着沙盘转，按 **B** 交还自动朝向。
3. 宿舍展区：在地图台上选中宿舍楼按 **扳机** → 进入宿舍建模，进门有引导讲解；
   按 **B**（桌面 `B`）返回大厅（落在 `MapReturn`，正对地图台）。
4. 教室展区：同上链路进入教室，导游会先讲一句，随后在导游身旁的视频屏上播放
   `0.mp4`（主教学楼/教室，约 15 秒）；按 **扳机**（桌面 `T`）可跳过。
5. 教室视频播完按 **B** 回大厅，会触发"教室参观后的收尾"讲解（跨场景标记接力）。
6. 全景照片：回到大厅走到地图台**左手边的相框展台**，指一下按 **扳机** → 进 `Scene_Panorama`：
   整屏是一张 360° 全景，正前方控制条上有 5 个缩略图（中间是当前）+ `‹ ›` + `回大厅`；
   **摇杆左右**换一张、**扳机**选某个缩略图、**B** 回大厅（落回地图台前）。
   （原来"进照片球翻图"的做法已删除，三个全景球都从大厅移走了。）
7. 引导流程播完后检查点恢复自由讲解模式，仍可自由漫游。

> 引导流程的台词/视频/顺序全部在 `Assets/CampusVR/GuideFlow/*.asset` 里改；
> 想重新体验整套引导：退出 Play 再进即可（跨场景记忆随 Play 会话重置）。

## 打包与安装（PICO 4）

编辑器里：`Tools > CampusVR > 打包 > ① 出 PICO APK`（或 `② 出 APK 并打印安装命令`）。
命令行（Unity 关着也能跑）：

```powershell
& "E:\Tuanjiehub\2022.3.62f3\Editor\Unity.exe" -batchmode -quit `
  -projectPath "E:\unityprojects\CampusVRCoreMigration" `
  -buildTarget Android -executeMethod CampusBuilder.BuildAndroidApk `
  -logFile "Builds\build.log"
```

产物 `Builds/CampusVR-PICO.apk`：包名 `com.campusvr.tour`、IL2CPP / ARM64、minSdk 32，
签名用工程里的 `Keys/campusvr-dev.keystore`（alias `campusvr`，口令由
`CampusVR/Editor/CampusSigningSetup.cs` 在构建前注入绝对路径，换机器不用改配置）。

装到设备并启动：

```powershell
adb install -r "Builds\CampusVR-PICO.apk"
adb shell am start -n com.campusvr.tour/com.unity3d.player.UnityPlayerActivity
```

> **两个坑**：
> 1. 批量构建需要 Unity 能写用户目录的许可证数据库、并开命名管道跟 LicenseClient 通信；
>    在受限沙箱里跑会以退出码 199 直接退出（`attempt to write a readonly database`）。
> 2. 工程 `Temp\UnityLockfile` 被占用时 Unity 拒绝打开工程（`another Unity instance is running`）。
>    正常退出编辑器不会留它；万一残留且删不掉，重启一次即可。

> **启动被系统拦住**：头显没连手柄时会弹「需要使用手柄 / 请拿起手柄以继续」，此时应用**不会启动**
> （不是包的问题）。拿起手柄按任意键唤醒后重试即可。adb 的 `input tap` 点不动这个 VR 系统弹窗。

**当前包体积**：APK 约 **239 MB**（`assets/bin` 解压后约 333 MB），其中 26 张 4096 全景按
Android ASTC 6x6 压缩约占 130 MB。

> 真机按键不生效时，把 `CampusInput.LogPulses` 置 `true` 再打包，`adb logcat` 里能看到
> `[CampusInput] <action 名>` 的识别日志；把 `CampusInput.LogDiagnostics` 置 `true` 还能看到
> `[InputDevices]` 设备/布局/左右手清单，用来区分"手柄没被识别"和"键位没绑对"。

## VR 基础

运行时由精简引导器 CampusVRCoreBootstrap 装载 VR Core 官方 XR Origin、控制器模型与
XR Interaction Simulator（含桌面兜底移动）。首次打开或资源变更后请等待导入完成再 Play。

XR 输入走 Unity Input System 的 action，分两张表：
**移动**用 XRI 自带的 `XRI Default Input Actions`（官方 SnapTurnProvider / Teleport Interactor 直接读它）；
**业务交互**用 `Assets/CampusVR/Resources/Core/CampusControls.inputactions`，运行时由 `CampusInput` 按
`Core/CampusControls` 装载。两张表都是"手柄与键盘绑在同一 action"，
`CampusInput` 只做"物理输入 → 业务语义"的转发。PICO SDK 已注册 `PXR_Controller` 布局
（`triggerPressed` / `gripPressed` / `primaryButton` / `secondaryButton` / `thumbstick` /
`thumbstickClicked` / `menu`），不需要在代码里写控件名别名。

移动本身全部是官方 XRI 组件（详见 `ARCHITECTURE.md` 的「移动（官方 XRI）」一节）：
`CampusLocomotion` 只负责关掉抢输入的 provider、把 SnapTurn 配成 30°、
给没有 Area 的地面补 `TeleportationArea`，以及在全景/MR 里锁移动。

## 运行前须知

- 控制台以 0 Error 为准。
- 三张主场景均已重建为真实预制件场景；`Model_Dormitory` 的旧版“用户实验内容”已在确认授权后被覆盖。

## 素材分发（重要）

大体积二进制素材**不进 git**（`.gitignore` 里的 `*.jpg` / `*.fbx` / `*.ttf` / `*.mp4`），
版本库里只保留它们的 `.meta`（GUID 不变，场景/预制体的引用照旧稳定）：

| 素材 | 体积 | 说明 |
|---|---|---|
| `Assets/CampusVR/Art/Panoramas/*.jpg` | 190M | **26 张 7680×3840 实拍全景**，中文命名（图书馆内部 / 一食堂二楼 / 室内体育馆…）；导入已调到 4096 + mipmap + Android ASTC 6x6。原来的 36 张 `Pano_Campus_XX` 已删除 |
| `Assets/CampusVR/Art/Models/*.fbx` | 107M | DormitoryModel / ClassroomModel |
| `Assets/CampusVR/Art/Models/CampusMap.fbx` | 0.4M | 校园沙盘地图（原 `Resources/ditu mesh.fbx`，由 ① 菜单自动挪过来；只有 418 KB，可直接入库） |
| `Assets/**/*.ttf` | 26M | 普惠体（SDF 的源字体）+ SimHei（无引用） |
| `Assets/CampusVR/Art/Videos/*.mp4` | 14M | 引导员讲解视频 0–4（5×15 秒，竖屏 720×1280；0=教室已启用，1–4 预留待场景） |

所以**克隆仓库拿不到这些素材本体**，必须随工程目录一并拷贝，或者向我索取归档包。
`.git` 已由 429M 压到 8.7M，历史重写为 3 个提交；重写前的完整仓库保留在
`~/cvr-git-before-rewrite/`，素材原件归档在 `~/campusvr-binaries-*.tar`。

`Library/` 是本机缓存（原本 2.5G），已删除；**下次用编辑器打开本工程会自动重新导入**
（两个 FBX + 37 张图 + 全部包，视机器约 10–30 分钟），届时 `Library/` 会重新长回来。