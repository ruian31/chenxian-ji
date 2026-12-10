# AGENTS.md — 尘仙纪（ChenxianJi）工程协作规范

本文件约束在本仓库内开发与重构的 AI Agent。核心目标：**功能持续增长时，保持清晰的模块边界与可维护的目录结构，避免单文件无限膨胀与平铺目录失控。**

---

## 1. 工程结构与依赖边界

- `src/ChenxianJi.Core`：前后端共享纯 C# 规则（世界地形与碰撞、寻路、境界、妖兽图鉴、战斗规则、凡人生计、联机协议）。**禁止依赖 Godot 或服务端网络层。**
- `src/ChenxianJi.Server`：本地权威服务端（30Hz LiteNetLib UDP，世界模拟与状态同步）。只依赖 `Core`。
- `src/ChenxianJi.Client`：Godot 4.6 (.NET) 客户端（场景构建、渲染、特效、UI、输入、网络客户端）。依赖 `Core`，**不放权威战斗/掉落判定**。
- `src/ChenxianJi.Tests`：`Core` 与 `Server` 的单元及集成测试。
- `assets-src/blender`：Blender 4.5 建模与贴图生成脚本（`.blend` / `.blend1` 不入库）。

---

## 2. 防单文件膨胀规范（软红线 + 职责判据）

**用行数当警报器，用职责当手术刀，绝不用行数当“一刀切铡刀”。**

### 2.1 体量警戒线
- **业务逻辑文件**（`Core` / `Server` / `Client/scripts` 下的 `.cs`）：
  - **~500 行**：警戒线。新增独立子功能时，优先新建文件，不要顺手追加。
  - **~800 行**：评审线。**禁止静默继续往该文件追加新职责**，必须二选一：
    1. 按自然职责边界拆出独立模块或 `partial` 文件；
    2. 若该文件确实高度内聚、拆分反而割裂逻辑，在回复中显式说明不拆的理由。
- **豁免类型**：纯数据表/配置定义、枚举清单、测试集、独立资产生成脚本不卡死行数；但新增成批内容时，优先按主题/区域/物种拆分，而不是全部塞进单一巨型脚本。
- **禁止“凑行数式拆碎”**：严禁为了压低行数把同一段高内聚逻辑硬劈成 `FooPart1.cs` / `FooPart2.cs` 或无语义的 `FooHelper.cs`。

### 2.2 何时必须拆分（3 个核心信号）
满足以下任一条时，即使未超 800 行也应考虑拆分：
1. **变化原因不同**：修改互不相关的需求要动同一个文件（例如改 HUD 排版与改相机碰撞都在 `GameMain.cs`）。
2. **状态分帮结派**：文件内私有字段明显分成多组，每组方法只访问其中一小撮字段——这就是天然的拆类切口。
3. **热点文件**：连续多个不相关需求都要修改同一文件（如 `WorldSimulation.cs` / `WorldBuilder.cs`），说明缺少子系统边界或注册表扩展点。

### 2.3 内容增长与代码逻辑分离
游戏项目膨胀的首要原因是“把内容硬编码进逻辑”。新增建筑、摆件、妖兽、技能、任务、掉落时：
- 优先使用**数据驱动**（配置结构/JSON/`.tres`/目录表）+ 通用执行器，减少巨型 `if/switch`；
- 无法完全数据化的内容（如独立特效或 Blender 建模脚本），优先采用**“一类/一区一文件 + 轻量入口注册”**，避免单文件持续滚雪球。

---

## 3. 目录组织规范（防止平铺臃肿）

- **代码目录阈值**：单个代码目录下的源码文件（不含 `.uid` 伴生文件）超过 **10~12 个** 时，应按**业务子域**建立子目录，不再继续平铺。
- **推荐目标目录归类**（新功能直接落位，旧大文件逐步迁移）：
  - `src/ChenxianJi.Server/`
    - `Simulation/`：按子系统拆分（如 `BeastAi`、`PlayerMovement`、`Combat`、`Interaction`；拆分初期可用 `partial class WorldSimulation` 降低风险）。
  - `src/ChenxianJi.Client/scripts/`
    - `World/`：场景与地形构建（如地形、水体瀑布、城镇建筑、渡口、生态、幽翠灵林）
    - `Vfx/`：特效资源缓存与各类技能/妖兽/反应特效
    - `UI/`：HUD、凡人面板、妖兽图鉴等界面控制
    - `Actors/`：角色与妖兽表现、动画控制
    - `Systems/`：相机、输入、网络、公共渲染/网格工具（`ArtKit`、`MeshKit`）
    - `GameMain.cs` 保留在 `scripts/` 根目录，目标定位为薄入口与生命周期编排层。
  - `src/ChenxianJi.Core/`
    - 文件继续增长时按 `World/`、`Combat/`、`Mortal/`、`Protocol/` 分组。
  - `src/ChenxianJi.Client/assets/models/` 与 `assets-src/blender/`
    - 新增成套资产时按主题子目录组织（如 `buildings/`、`props/`、`nature/`、`characters/`、`beasts/`），避免继续往根目录堆积上百个文件。

### 现有已知大型文件（渐进治理，不做无关大重写）
当前已超千行的重点热点文件：
- `src/ChenxianJi.Client/scripts/WorldBuilder.cs`
- `src/ChenxianJi.Server/WorldSimulation.cs`
- `src/ChenxianJi.Client/scripts/GameMain.cs`
- `src/ChenxianJi.Client/scripts/VfxManager.cs`
- `assets-src/blender/build_beasts.py`

规则：**做功能需求时，不要顺带全量重写无关旧代码**；但凡要往上述文件添加新子系统或大块功能，必须优先在对应子目录新建模块或抽出新 `partial` 文件，只留薄接入点。

---

## 4. Godot / C# / Blender 项目约定

- **Godot `.uid` 伴生文件**：移动或重命名 `src/ChenxianJi.Client/` 下的 `.cs` 文件时，必须同步移动对应的 `.cs.uid` 文件；若改动被 `.tscn` 直接引用的脚本路径（如 `scenes/Main.tscn` 中的 `GameMain.cs`），同步更新场景引用。
- **SDK 风格项目**：各 `.csproj` 自动编译子目录 `**/*.cs`，新增子目录无需手动编辑 `.csproj`；保持命名空间清晰一致即可。
- **安全拆分优先**：对大型类做结构重构时，优先采用“先 `partial class` 拆文件 → 确认测试通过 → 再视需要解耦为独立类”的渐进策略。
- **功能与纯重构分离**：大规模结构调整应作为独立轮次完成（不混入功能变更），保证行为等价。
- **资产规范**：`.blend` / `.blend1` 已在 `.gitignore` 中忽略，建模变更必须沉淀回 `assets-src/blender/*.py` 脚本以确保可复现。

---

## 5. 开发与验证流程

1. **先报落点再动手**：实现中等及以上需求前，先简要列出准备新建/修改的文件路径与职责划分。
2. **改动后必须验证**：
   - 运行测试：`dotnet test`（若环境 `PATH` 未包含 `dotnet`，先加载 `export DOTNET_ROOT="$HOME/.dotnet"; export PATH="$HOME/.dotnet:$PATH"`）。
   - 改动客户端代码时，额外验证客户端编译：`dotnet build src/ChenxianJi.Client/ChenxianJi.Client.csproj`。
   - 涉及 `Core` 规则或 `Server` 逻辑的新功能/修复，补充或更新 `src/ChenxianJi.Tests` 测试。
