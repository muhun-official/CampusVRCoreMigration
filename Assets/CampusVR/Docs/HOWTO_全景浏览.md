# HOWTO — 全景照片场景（Scene_Panorama）

> 相关脚本：`Assets/CampusVR/Scripts/Pano/*.cs`、`Assets/CampusVR/Editor/CampusPanoSetup.cs`
> 场景：`Assets/CampusVR/Scenes/Scene_Panorama.unity`
> 入口：大厅里的 **`全景入口/PanoEntrance`**（地图台左手边那个相框展台）

---

## 一、现在是什么样

大厅里原来的三个全景球**已经删掉**（连三块展区标牌、拴在球上的三个检查点一起），
全景照片挪进了独立场景 `Scene_Panorama`。进法：走到大厅地图台左手边的相框展台，
指向它、停留一下按 **A** —— 和"地图选楼"是同一套交互（它挂的也是 `CampusMapBuilding`）。

进了 `Scene_Panorama` 之后：

```
整屏 = 当前全景照片（铺在天空盒上，无穷远，你左右转头就能环视 360°）
正前方 2 m = 弧形控制条
    ┌ 回大厅 ┐
    校园全景  8/36    校园全景 08
  ‹  [缩略图][缩略图][当前][缩略图][缩略图]  ›
        A 选中 · 扳机 下一张 · B 回大厅
```

| 操作 | 手柄 | 键盘（编辑器） |
|---|---|---|
| 指向 / 悬停 | 右手柄射线（没指中时用视线兜底） | 转头看控制条 |
| 选一张（缩略图 / ‹ › / 回大厅） | **扳机**（A 也行） | **T** |
| 上一张 / 下一张 | **摇杆左右**（推一下换一张） | **J** / **L** |
| 回大厅 | **B** | **B** |

进场景后**瞬移被关掉**：全景是无穷远的图，走动只会离开控制条，没必要。
键位总表和"怎么在电脑上模拟手柄"见 `HOWTO_手柄模拟与键位.md`。

---

## 二、为什么这么做（同类做法的取舍）

360 照片在 Unity/VR 里无非三条路，我们选了第一条：

| 做法 | 优点 | 缺点 | 本项目 |
|---|---|---|---|
| **天空盒**（`Skybox/Panoramic`，经纬度 2:1） | 没有几何体、没有接缝、天然无视差、1 个 DrawCall、极点在着色器里处理 | 照片是"环境"，不能当作一个物体摆在房间里；同一时刻只能看一张 | ✅ 采用 |
| **反法线大球**（球体 + 双面 Unlit，就是原来的三个球） | 能放在场景里当"展品"，可以多个球并存 | 极点严重挤压、UV 接缝、多一层几何；一个球要 9 m 才舒服 | 原来的做法，已弃用 |
| **立方体贴图**（`Skybox/Cubemap`） | 采样均匀、高分辨率时更省带宽 | 需要把 equirect 预转成 cubemap（多一步资产处理） | 将来画质升级可考虑 |

控制条用"弧形缩略图"是同类 360 图库/媒体播放器的通用做法（一眼看清当前是第几张、
相邻几张是什么、总共多少张），比"扳机一张张盲翻"好用；切换时用天空盒的 `_Exposure`
从 0 拉到 1 做柔和过渡，避免硬切。

延伸阅读：
- Unity 手册 `Skybox/Panoramic` 着色器（经纬度/立方体/球面三种映射）：
  <https://docs.unity3d.com/Manual/shader-skybox-panoramic.html>
- 等距圆柱贴图在 Unity VR 里的画质评估（SIBGRAPI 论文）：
  <https://sol.sbc.org.br/index.php/sibgrapi_estendido/article/download/8337/8212/>
- 从 3D 照片到沉浸式 VR 画廊（3D-Con 2024）：
  <http://www.3d-con.com/2024/files/From%203D%20Photos%20to%20an%20Immersive%20Multiplayer%20VR%20Gallery.pdf>
- Unity 里做 360 视频播放（同样的投影问题）：
  <https://postproduction.emerson.edu/hc/en-us/article_attachments/360031344514/360__Video_in_Unity.pdf>

---

## 三、生成 / 重新生成

菜单：`Tools > CampusVR > 全景`

### ① 生成全景场景（库 + 材质 + 场景）

做这些事：

1. 扫描 `Assets/CampusVR/Art/Panoramas/` 下的全部 jpg（排除教室全景 `Pano_Classroom`），增量写进
   `Assets/CampusVR/Config/CampusPanoLibrary.asset`（**已有条目的显示名不会被覆盖**）；
2. 建/复用两个材质：`Campus_PanoSkybox.mat`（`Skybox/Panoramic`，映射=经纬度、360）、
   `Campus_PanoButton.mat`（URP Unlit 白，双面）；
3. 新建 `Scenes/Scene_Panorama.unity`：`灯光与天空` + `XR 与系统` + rig + `出生点/PlayerSpawn`
   + `全景/CampusPanoGallery`（把库和两个材质挂上）；
4. 把场景加进 Build Settings。

> ⚠️ ① 会**重建**这个场景（缩略图/按钮是运行时按库生成的，所以场景本身很空）。
> 改布局不需要重新生成 —— 直接改 `CampusPanoGallery` 上的参数就行。

### ② 校验全景库与场景

检查库里的贴图有没有空、场景在不在、Build 清单里有没有、天空盒材质在不在。

---

## 四、常用调整

| 想改什么 | 改哪里 |
|---|---|
| 控制条远/近、高/低 | `CampusPanoGallery.arcRadius` / `thumbY` / `captionY` / `backY` |
| 缩略图大小、间隔、显示几张 | `thumbWidth` / `thumbHeight` / `thumbStepDeg` / `thumbSlots`（强制奇数） |
| 字太大太小 | `captionCharHeight` / `hintCharHeight` / `buttonCharHeight`（**单位是米**，单字高度） |
| 照片显示名 | `CampusPanoLibrary` 里那行的 `displayName`（默认=文件名） |
| 加照片 | 把 2:1 的等距圆柱 jpg 丢进 `Art/Panoramas/`（文件名就是显示名，如 `体育馆.jpg`），再跑一次 ① |
| 调整浏览顺序 | `CampusPanoSetup.TourOrder` 数组（参观动线）→ 重跑 ①；已存在的条目不会被重排，要手动在 Inspector 拖 |
| 换入口位置 | 大厅里拖 `全景入口/PanoEntrance`；它挂在 `CampusMapBuilding` 上，指一下按扳机就进 |
| 入口指向别的场景 | 改 `PanoEntrance` 上 `CampusMapBuilding.sceneName` |
| 回大厅落点 | `PanoEntrance` 的 `returnSpawn`（默认 `MapReturn`，即地图台前） |

---

## 五、画质与内存

现在是 **26 张 7680×3840（2:1）的实拍全景，中文命名**，导入设置已经调好：

| 项 | 现在 |
|---|---|
| 源图 | 7680×3840，单张 5–10 MB，共约 190 MB（在 `Art/Panoramas/`） |
| 导入 | **Max Size 4096**、**开 mipmap**、`CompressedHQ`；Android 平台覆盖为 **ASTC 6x6** |
| 运行时显存 | 编辑器（BC7）约 9 MB/张 → **234 MB**；Android（ASTC 6x6）约 5 MB/张 → **≈130 MB** |
| 加载 | 进 `Scene_Panorama` 时一次加载 26 张（大厅不再引用全景贴图） |

为什么是 4096 而不是源图的 7680：360° 铺开时，你视野里 90° 只用到 1/4 的宽度。
2048 → 视野内约 512 像素（明显糊）；4096 → 约 1024 像素（PICO 4 单眼约 2000，差 2 倍，够看）；
8192 才能接近 1:1，但单张 22 MB、26 张要 570 MB，对独立机不划算。

再往上提或照片继续变多时的办法：
- `Art/Panoramas/` 全选 → Max Size 改 8192（只挑几张重点的改也行）；
- 或者给贴图开 **Streaming Mipmaps**（`TextureImporter.streamingMipmaps = true`），显存能压下来；
- 照片再翻倍就上**按需加载**（Addressables / `StreamingAssets` + 运行时解码）。

> 之前那版"糊"不是素材问题 —— 那 36 张也是 8K 源图，是导入上限只给了 2048、而且没开 mipmap。

---

## 六、常见坑

| 现象 | 原因 / 处理 |
|---|---|
| 进场景是**黑屏** | 天空盒材质没挂上：看 `RenderSettings.skybox` 是不是 `Campus_PanoSkybox`；素材丢了就跑 ① |
| 全景是灰/纯色 | 天空盒材质的 `_MainTex` 是空的，或 `_Mapping` 不是 1（经纬度）、`_ImageType` 不是 0（360） |
| 图形上下颠倒 / 左右反了 | 源图不是标准等距圆柱（2:1，天空在上、地面在下） |
| **玩家一直往下掉 / 控制条不见了** | 别删场景里的 `PanoGround`（一块 400×400 的隐形 BoxCollider）。这个场景是"虚空+天空盒"，没有地面的话 XR Origin 的 CharacterController 会一直下落（曾经掉到 y≈−4500，控制条就跑到头顶上方看不见了） |
| 缩略图是黑块 | 按钮朝向反了（`Quad` 正面朝 -Z），或边框挡在照片前面；确认 `CampusPanoGallery.CreateButton` 里用的是 `LookRotation(flat)` 不是 `-flat` |
| 控制条看不见 | 玩家不在 `PlayerSpawn`（0,0,0）附近，或 `arcRadius` 设得太大跑到背后了 |
| 按钮点不到 | 拾取体是 trigger，射线要用 `QueryTriggerInteraction.Collide`（脚本已按此处理） |
| 换图时闪一下黑 | 这是 `_Exposure` 过渡（`fadeSeconds`，默认 0.35 s）；嫌长就调小 |
| 地图上点"建设中"的楼，照片不对 | 按名字匹配的：楼叫"图书馆"→库里的"图书馆1楼/内部…"；匹配不到就用全部照片。想让某栋楼显示指定照片，在 `CampusMapCatalog` 那行的 `photos` 里直接拖 |
| 想在大厅里也能翻全景 | 别再加球，直接把 `CampusPanoGallery` 挂到大厅的某个物体上也能跑（它就是一套自包含的控制条） |
