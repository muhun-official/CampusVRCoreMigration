# HOWTO — 引导流程 / 事件系统 / 引导员视频

> 面向手工精修与内容更新的组员。所有改动都在 Unity 编辑器里完成：
> 选中资产 → Inspector 改 → `Ctrl+S` → Play 验证。
> 相关代码：`Assets/CampusVR/Scripts/GuideFlow/`；相关资产：`Assets/CampusVR/GuideFlow/`。

---

## 一、这套系统是什么

```
场景
└── 引导流程（空物体）
    └── GuideFlow  ← GuideFlowDirector：流程导演，读下面的资产
GuideFlow 资产（每个场景一个）
├── 事件 1：触发条件 + 动作列表
├── 事件 2：…
└── …
GuideVideoLibrary 资产（全项目一个）
└── classroom / canteen / … ← 事件里只写 id，视频本体放 Art/Videos/
```

- **流程资产**（`GuideFlow`）：一个场景里要发生的所有"事件"。
- **事件**（`GuideFlowEvent`）：一个触发条件 + 一串动作。例如"玩家走进宿舍检查点 → 说一句 + 让导游走过去"。
- **动作**（`GuideFlowAction`）：说台词 / 播视频 / 走位 / 显隐物体 / 设标记 / 换场景 / 结束流程…
- **标记**（flag）：跨场景记忆的字符串，例如 `visit.classroom`。用来做"教室看完了再回大厅收尾"这种接力。
- **排队**：两个事件同时被触发时不会抢麦，后到的排队，前一个播完再播。

---

## 二、改台词 / 加事件（最常用）

1. Project 里打开 `Assets/CampusVR/GuideFlow/`，选中场景对应的流程资产：

   | 场景 | 流程资产 |
   |---|---|
   | `Scenes/Hall.unity` | `Hall_Flow.asset` |
   | `Scenes/Model_Dormitory.unity` | `Dormitory_Flow.asset` |
   | `Scenes/Model_Classroom.unity` | `Classroom_Flow.asset` |

2. 选中后 Inspector 就是事件编辑器（本工程自定义面板）：

   - 每个事件是一个可折叠块，标题栏右侧有 `↑ ↓ 复制 删除`。
   - 事件里先选 **触发条件**，再编辑 **动作** 列表（`＋ 添加动作`）。
   - 动作之间用 `↑ ↓ ✕` 调整顺序 / 删除。
   - 顶部会实时显示校验提示（空台词、视频 id 写错、检查点 id 找不到…）。

3. 触发条件一览：

   | 触发条件 | 需要的字段 | 说明 |
   |---|---|---|
   | 流程开始 | — | 进入场景、`startDelay` 秒后触发（开篇用） |
   | 进入检查点 | `检查点 id` | 玩家走进某个检查点圈里时触发 |
   | 定时 | `延迟（秒）` | 流程开始后 N 秒触发 |
   | 按主键 | — | 玩家按主键（A/X，桌面 M）时触发 |
   | 使用传送门 | `限定目标场景`（可空） | 玩家用传送门离开时触发 |
   | 标记置位 | `等待标记` | 某个 flag 被设置时触发（跨场景接力用） |
   | 手动调用 | — | 只能由脚本 `director.Fire(i)` 触发 |

   **通用条件**（所有事件都能填）：`仅当标记已置位` / `标记已置位则跳过`，用来做分支。
   **只触发一次**（默认勾选）：跨场景记忆，导览只讲一遍；**取消勾选** = 每次满足条件都会触发，
   导览结束（`结束流程`）后走近检查点也还能再听 —— 自由漫游讲解就是靠这个。

4. 动作一览：

   | 动作 | 关键字段 | 说明 |
   |---|---|---|
   | 说台词 | 文本、停留秒数 | 走导游字幕；停留时间为 0 则立刻执行下一个动作 |
   | 播视频 | 视频 id、等播完再继续、循环 | 播在导游身旁的视频屏上；播完自动恢复立绘 |
   | 播语音 | 语音片段 | 走导游的 AudioSource |
   | 导游走位 | 站位下标 / 目标点、等走到位 | 下标对应 `CampusTourGuide.stations` |
   | 显示物体 / 隐藏物体 | 目标物体 | 用来做"讲到这里再出现"的展品 |
   | 设置标记 | 标记名、置位或清除 | 例如 `visit.classroom` |
   | 等待 | 等待秒数 | 纯停顿 |
   | 等玩家按键 | — | 卡住直到玩家按主键 |
   | 切换立绘 | 立绘下标 | 对应 `expressions[]` |
   | 清空字幕 | — | 收起对话框 |
   | 结束流程 | — | 导览收尾：只触发一次的事件不再播；可重复事件继续响应（自由漫游讲解） |

> 想让某个事件"讲完这一句就结束本次导览"，把 `结束流程` 放在最后即可。
> 换场景不提供单独动作：统一走场景里的传送门（`CampusTourPortal`），流程里只用
> `使用传送门` 触发条件去监听，保持"换场景只有一条路"。

---

## 三、引导员与视频

### 3.1 视频放在哪
- 视频本体：`Assets/CampusVR/Art/Videos/*.mp4`
- 登记表：`Assets/CampusVR/GuideFlow/GuideVideoLibrary.asset`
- 事件里只写 **id**（如 `classroom`），换素材时不用改流程。

当前 5 段素材（各 15.07 秒、竖屏 720×1280、30fps、带音轨）：

| 文件 | 库 id | 内容 | 状态 |
|---|---|---|---|
| `0.mp4` | `classroom` | 主教学楼 · 教室 | **已启用**（Model_Classroom 用） |
| `1.mp4` | `canteen` | 食堂 | 预留：场景还没做 |
| `2.mp4` | `computer_room` | 计算机机房 | 预留：场景还没做 |
| `3.mp4` | `basketball_court` | 篮球场 | 预留：场景还没做 |
| `4.mp4` | `badminton_court` | 室内羽毛球场 | 预留：场景还没做 |

- 预留条目的 `reservedForLater` 是勾上的：事件里即使写了这个 id，也会**自动跳过视频、继续走字幕**，
  并在 Console 提示"预留素材"。等场景做好了：取消勾选 → 事件里加一个 `播视频` 动作即可。
- 改视频内容（换成本地录的讲解片）：把新 mp4 覆盖 `Art/Videos/0.mp4`（保持文件名），
  或拖进库条目对应的 `clip` 字段。

### 3.2 视频屏长什么样
- 预制体 `Prefabs/TourGuide/Guide_Presenter.prefab` 的子物体 **`GuideVideoScreen`**
  就是屏幕面板（默认在导游右侧偏上，高 1.5m，按视频宽高比自动算宽）。
- 面板随导游一起转身（导游本身做 Billboard），玩家从任何角度都能正对。
- 播放时自动收起导游立绘，播完恢复；面板隐藏。
- 参数在导游物体的 `GuideVideoPresenter` 组件上：

  | 字段 | 说明 |
  |---|---|
  | `screenOffset` | 面板相对导游的位置（米） |
  | `screenHeight` | 面板高度（宽度按视频比例变） |
  | `textureHeight` | 视频渲染贴图高度（默认 960，PICO 上够清晰又省性能；0=用原始尺寸） |
  | `hidePortraitWhilePlaying` | 播放时是否收起立绘 |
  | `library` | 视频库（流程资产里也有一个，两者任填其一） |

- 视频规格建议：H.264 / MP4、竖屏 720×1280、30fps、单条 10–20 秒、带音轨。
  PICO 走硬件解码，但 5 条视频同时驻留会占内存，按需加载即可。

### 3.3 新增一段视频
1. 把 mp4 放进 `Assets/CampusVR/Art/Videos/`。
2. 选中 `GuideVideoLibrary`，在 `entries` 里 `+` 一条，填 `id`、`title`、`clip`、`note`。
3. 在流程事件里加 `播视频` 动作，id 填刚才那个。
4. （可选）该场景还没做就先勾 `reservedForLater`。

> 菜单 `Tools > CampusVR > 引导流程 > ① 重建默认流程与视频库` 会**按文件名重扫**视频库并覆盖条目，
> 手动加过条目的同学别随手点它；日常新增视频用上面的手动加条目方式最稳。

---

## 四、跨场景接力（标记）

三个场景各有一套流程，靠 `GuideFlowMemory`（静态记忆，Play 期间不丢）串起来：

- 大厅 `Hall_Flow`：
  1. 开场自我介绍（流程开始，只讲一次）
  2. 大厅总览（进 `welcome` 检查点，可重复）
  3. 宿舍展区提示（进 `dorm`，可重复）
  4. 教室展区提示（进 `class`，可重复）
  5. 照片墙提示（进 `gallery`，可重复）
  6. 收尾（等标记 `visit.classroom` 置位，只讲一次）→ 置 `hall.intro.done` → 结束导览
- 宿舍 `Dormitory_Flow`：3 个检查点讲解（`dorm_1/2/3`，可重复）+ 6 秒后一条返回提示 → 结束导览。
- 教室 `Classroom_Flow`：3 个检查点讲解（`class_1/2/3`，可重复）+ 3.5 秒后播 `classroom` 视频 → 置
  `visit.classroom` → 结束导览。
  另有一个"提前返回也记一次"事件（触发条件：使用传送门 · 目标 Hall）：视频没看完就按 B 回大厅时，
  也会先置上 `visit.classroom`，保证大厅的收尾事件能接上。

所以：**教室视频播完回大厅**，大厅的收尾事件才会被触发；没去教室就一直等着，不影响自由漫游。

想加自己的接力：在 A 场景事件里加 `设置标记`（如 `visit.library`），
在 B 场景事件里把触发条件选 `标记置位` 并填同一个名字。

**重新体验整套引导**：退出 Play 再进即可（记忆随 Play 会话重置）；
在运行中想手动清空，可在 Console/调试脚本里调用 `GuideFlowMemory.ResetAll()`。

---

## 五、检查点与流程的分工（唯一内容源 = 流程资产）

检查点 `CampusTourCheckpoint` **只是一个触发区 + 高亮外观**，它自身没有任何讲解字段：

| 检查点上有 | 作用 |
|---|---|
| `radius` / `resetScale` | 进入半径、离开多远后允许再次触发 |
| `checkpointId` | 流程事件按这个 id 关联（大厅 `welcome/dorm/class/gallery`，建模场景 `dorm_1..3` / `class_1..3`） |
| `ring` / `arrow` | 地面圆环、浮动箭头（可选子物体） |

靠近时说什么、切什么表情、让导游走到哪，全部写在对应流程资产的事件里（触发条件选 `进入检查点`、
填同一个 `checkpointId`）。因此：

- 改讲解词 → 只改流程资产，不用回场景里找检查点；
- 想"导览时只讲一次" → 事件勾 `只触发一次`；
- 想"自由漫游走近还能听" → 取消勾选（默认迁移过来的检查点讲解都是可重复的）；
- 现在只有一套字幕写入者，不会再出现检查点与流程抢同一块字幕的问题。

---

## 六、场景装配（新场景 / 重装）

> **升级提示（一次性）**：这套系统从"检查点自己也讲"统一为"只在流程里讲"时，工程里带了
> 一个自动迁移脚本 `Editor/GuideFlowAutoMigrate.cs`：**下次打开 Unity（或重新编译）会自动执行一次**——
> v2 重建流程资产、v3 写检查点 id 并给大厅导游加跟随组件，完成后写版本标记
> `ProjectSettings/GuideFlowDataVersion.txt`。已经是 v2 的工程只会补 v3 的接线，不会覆盖流程手改。
> 迁移完成前不用手点菜单；完成后想再刷一次就用下面的菜单。

菜单：`Tools > CampusVR > 引导流程`

| 菜单 | 作用 |
|---|---|
| ① 重建默认流程与视频库 | 创建缺失的流程资产与视频库（不覆盖已有手改资产） |
| ② 给导游预制体加视频屏 | 给 `Guide_Presenter` 补 `GuideVideoPresenter` + `GuideVideoScreen`（幂等） |
| ③ 装配全部主场景 | 打开 Hall / Model_Dormitory / Model_Classroom，挂导演、指流程、写检查点 id 并保存 |
| ★ 一键重建（首次搭环境） | ①+②+③，新机器/新克隆工程用它一次搞定 |
| ④ 覆盖默认流程与视频库 | 用代码里的默认内容**覆盖**现有资产（会丢掉手改，只在确认无手改时用） |
| ⑤ 校验所有流程资产 | 检查空台词、缺失视频、空检查点 id 等，结果写 Console |

新场景要接引导：
1. 场景里放一个导游（`Guide_Presenter` 实例）；
2. 新建流程资产（Project 右键 `Create > CampusVR > 引导流程`），填事件；
3. 场景里想讲解的位置放检查点（`Checkpoint_Guide` 实例）：填 `checkpointId`，半径按场地调，
   然后回到流程资产里加一个 `进入检查点` 事件、填同一个 id；
4. 场景里建空物体（建议放 `引导流程` 组下），挂 `GuideFlowDirector`，把流程资产、导游、视频屏拖进去；
5. `autoStart` 勾上，`startDelay` 给 1–1.5 秒；
6. 场景加进 Build Settings。

---

## 七、调试

- 导演组件上的 `logEvents` 勾上，Console 会打印 `▶ 事件 N：标题` / `■ 事件结束`。
- 运行中按 **扳机** 可跳过当前台词/视频（`allowSkip` 默认开）。
- 想手动推进：脚本里 `FindObjectOfType<GuideFlowDirector>().Fire(事件序号或标题)`。
- 事件没触发？逐项排查：
  1. 事件 `enabled` / `once` 是否已播过（`GuideFlowMemory.IsEventDone`）；
  2. 检查点 id 是否和组件上一致（注意大小写不敏感、但不能拼错）；
  3. 检查点半径是否够大（`radius` 默认 3，大厅实例 3.5–4）；
  4. 视频 id 是否是库里已启用（非预留）的条目；
  5. `flow` 资产是否已经指到导演上（场景里 `GuideFlow` 物体）。

---

## 八、已知坑（都踩过）

- **一套系统原则**：检查点只感知、流程只讲内容。旧版检查点上的
  `line / voiceLine / expressionIndex / advanceGuideStation / guide` 字段，以及流程里已废弃的
  "切换场景"动作都已删除——遇到旧教程/旧场景配置提到它们，一律以本流程资产为准。
- **一次性自动迁移**：`Editor/GuideFlowAutoMigrate.cs` 会在下次打开工程时跑一次（Console 会打印
  `[GuideFlow] 检测到引导流程数据结构升级…`），完成后写 `ProjectSettings/GuideFlowDataVersion.txt`。
  如果没看到这段日志 / 想重跑：删掉该标记文件再打开 Unity，或用菜单 `④ 覆盖默认流程与视频库` +
  `③ 装配全部主场景` 手动执行。
- **流程资产的文件名/类名**：`GuideFlow` 类必须在 `GuideFlow.cs` 里（Unity 按"文件名=类名"生成
  MonoScript，否则资产 `m_Script` 会变成 0，资产直接打不开）。数据类放在 `GuideFlowTypes.cs` 没问题。
- **`[Serializable]` 不能和注释挤在一行**：注释里的 `[Serializable]` 不生效，数组字段会整段不序列化
  （表现为 Inspector 里事件一直是 0）。
- **视频别放 `Assets/Resources`**：本工程约定自有素材都在 `Assets/CampusVR/` 下；用视频库引用，
  不需要 `Resources.Load`（`Resources` 里的东西会无条件进包）。
- **传送门和检查点半径重叠**：先弹讲解再传送会抢输入，两者至少错开 3m。
- **改流程资产后 Unity 需要重编译**：如果脚本刚改完就点菜单/调用，可能跑的是旧代码，等 Console 编译完再操作。
