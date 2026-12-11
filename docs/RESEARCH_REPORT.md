# TETRIS 12 × 16：以可测试性为中心的健壮桌面游戏设计与实现

> 项目：俄罗斯方块（C# / .NET 10 LTS / WPF）  
> 完成日期：2026-12-11  
> 工程根目录：`E:\Project\tetris`  
> 开发环境：Windows 10.0.19045 x64，.NET SDK 10.0.401，x64  
> 运行环境：Windows 10/11，.NET 10 Desktop Runtime（发布产物可自行改为 self-contained）  
> 源码入口：[`README.md`](../README.md) · 可复现实验：[`MEASUREMENTS.md`](MEASUREMENTS.md)

---

## 摘要

本项目的目标不是“把一个方块堆满屏”，而是在完整玩法之上回答三个工程问题：**游戏规则能否脱离界面独立运行？异常状态能否被隔离并不伤害主流程？关键决策是否有数据支撑？**

最终实现采用四层结构：`Tetris.Core`（无 UI、无定时器、无随机计时的纯逻辑）、`Tetris.App`（WPF 表现层）、`Tetris.Core.Tests`（MSTest）和 `Tetris.Lab`（无头实验工具）。游戏提供 12 列 × 16 行完整玩法、XML 高分持久化、传统启发式 AI 观战和可复现的自动化测量。

主要结果：

- **61 / 61** 个单元测试通过；`Tetris.Core` 覆盖率 **行 88.54%、分支 75.22%、方法 92.07%**；
- AI 20 局 × 500 块：平均 **16,505 分 / 165.1 行**，0 次提前顶死；
- AI 5 局 × 2,000 块长局：平均 **66,500 分 / 665 行**，0 次提前顶死；
- AI 单次决策（含可达落点枚举与启发式评估）平均 **0.892 ms**，p95 **1.213 ms**，只占 60 Hz 帧预算约 5.4%；
- 对坏档、只读文件、文件锁定、超大文件、XXE、目录不可写、窗口缩放、长帧卡顿和未预期 UI 异常均准备了降级路径，且均有代码/测试或手工验证证据。

![AI 演示中的游戏画面](images/02-ai-gameplay.png)

---

## 1. 需求实现情况

| 需求 | 实现方式 | 证据 |
|---|---|---|
| 12 列 × 16 行 | `Board.StandardColumns/Rows`，默认构造即 12×16 | `BoardTests.DefaultBoard_Is12By16AndEmpty` |
| 方块下落、左右、旋转、消行、等级加速 | `GameEngine.Advance` 按重力间隔步进；等级每 10 行 +1，间隔 `800ms × 0.82^(level-1)` | `GameEngineTests.Gravity_...`、`GameEngineTests.ReachingTenLines_...` |
| 暂停、游戏结束 | `GameStatus` 状态机；暂停时 `Advance/输入` 被忽略；新块出生碰撞立即 GameOver | `Pause_Freezes...`、`SpawnCollision_EndsGame...` |
| 分数（十六进制） | `long` 内部分数，UI `"0x{Score:X8}"` | `MainViewModel.ScoreHex`、运行截图 |
| 等级、消行、下一个 | UI 实时绑定 `GameState.Clone()` 快照 | 截图 |
| 计分 `100 × k` | `ScoringRules.ScoreForLines(k)`，不叠加软降/连击分 | `ClearingTwoLinesAtOnce_AwardsTwoHundredPoints` 等 |
| XML 高分持久化 | 原子写入、备份、损坏隔离、备份恢复 | `XmlHighScoreStoreTests` 12 个用例 |
| 逻辑与界面分离 | `Tetris.Core` 无 WPF/Thread/Timer 依赖；UI 只发命令、读快照 | 项目引用与架构图 |
| 状态可独立创建/复制 | 公共 `GameState` 构造器 + `Clone()`，测试验证复制互不影响 | `Snapshot_IsAnIndependentCopy`、`Clone_IsDeepAndIndependent` |
| ≥5 个单元测试 | MSTest 共 61 个测试用例 | 第 6 节 |
| 至少 1 项可选功能 | 传统启发式 AI 自动玩家 / 观战演示 | 第 5 节 |
| 构建、发布材料 | Release 构建通过；framework-dependent `dotnet publish` 产物 | `publish/win-x64/` |

---

## 2. 架构设计

![架构总览](images/architecture.png)

### 2.1 分层与依赖方向

```text
Tetris.App (net10.0-windows, WPF)
  MainWindow ── 键盘/焦点、DispatcherTimer、截图诊断
  MainViewModel ── 编排游戏、AI、高分与界面状态
  BoardView / PiecePreview ── 仅 OnRender，读 GameState 快照
        │  发送 GameAction / elapsed
        ▼
Tetris.Core (net10.0, 无 UI)
  GameEngine ── 时间推进、锁定、消行、等级
  GameState / Board ── 可构造、可深拷贝的数据
  AiPlanner / AiController ── 启发式枚举 + 受控动作
  XmlHighScoreStore / HighScoreService ── 持久化与降级
        ▲
        │
Tetris.Core.Tests (MSTest)         Tetris.Lab (控制台量化实验)
```

依赖只指向 Core，Core 从不反向引用 App。这个约束不是“为了好看”：它意味着同一套规则可以在单元测试、AI 试玩、截图生成器中被完全相同地执行，而不需要启动 WPF 消息循环。

### 2.2 时间由外部注入，规则内部确定性

`GameEngine` 不读取 `DateTime.Now`、不启动线程、不依赖 `DispatcherTimer`。外部每帧调用 `Advance(TimeSpan)`，这让“长时间卡顿”“一帧传入一天”“暂停期间时间流逝”等边界可以被直接测试。

```csharp
// GameEngine.Advance 的节选
var bounded = elapsed > _config.MaxFrameDelta ? _config.MaxFrameDelta : elapsed;
_gravityAccumulator += bounded;

var steps = 0;
while (_state.Status == GameStatus.Running &&
       _gravityAccumulator >= GravityInterval &&
       steps < _config.MaxGravityStepsPerAdvance)
{
    _gravityAccumulator -= GravityInterval;
    StepGravity();
    steps++;
}
```

这里有两道刹车：单次 `elapsed` 封顶 250ms，单次调用最多追赶 64 步。若 UI 卡顿 30 秒，游戏不会瞬间锁定几十个方块，也不会出现 `while` 无法结束的级联更新。

### 2.3 快照而不是共享可变状态

UI 渲染器不能拿到引擎内部的 `GameState`，否则一个误写（例如在绘制时清除高亮格）就可能改变游戏。引擎公开：

```csharp
/// <summary>Returns a deep copy so callers (renderers, AI) can never mutate the live state.</summary>
public GameState Snapshot() => _state.Clone();
```

`GameState.Clone()` 会克隆 `Board`，并复制当前方块、下一块、分数、等级、状态和 `ActivePieceSerial`。`ActivePieceSerial` 在新块出生时递增，UI/AI 用它判断“现在讨论的还是不是同一块”。测试直接修改快照棋盘后，再次取快照仍为空，验证了复制边界。

### 2.4 循环与输入

WPF 层的循环非常薄：

```csharp
// MainWindow.GameTimer_Tick（节选）
var elapsed = Stopwatch.GetElapsedTime(_lastTimestamp, now);
_lastTimestamp = now;
if (elapsed > TimeSpan.FromMilliseconds(250)) elapsed = TimeSpan.FromMilliseconds(250);
_viewModel.Tick(elapsed);
```

键盘使用窗口级 `PreviewKeyDown`：无论按钮是否获得焦点，按键都先交给游戏；所有命令按钮 `Focusable="False"`，避免点击“暂停”后方向键失效。旋转、硬降、暂停、AI 切换忽略键盘自动重复；左右和软降允许重复，兼顾连续操作与误触安全。

### 2.5 稳健的异常边界

- Core 的持久化 API 返回 `HighScoreLoadResult` / `HighScoreSaveResult`，而不是把 IO 异常抛给 UI；
- App 启动注册 `DispatcherUnhandledException`、`AppDomain.UnhandledException`、`TaskScheduler.UnobservedTaskException`；
- 对可恢复的 Dispatcher 异常，记录日志、暂停游戏、在侧栏提示“本局已安全暂停”，不直接退出；
- 日志本身是最低优先级：目录不可写时日志失败被静默吞掉，绝不影响游戏。

---

## 3. 核心玩法实现

### 3.1 棋盘与碰撞

`Board` 使用 `TetrominoType?[,]` 保存 12×16 单元格。碰撞检测遍历当前方块的 4 个局部格，统一检查边界和占用：

```csharp
foreach (var cell in piece.Cells)
{
    var row = piece.Y + cell.Y;
    var column = piece.X + cell.X;
    if (!board.IsInside(row, column) ||
        board.GetCell(row, column) is not null)
    {
        return true;
    }
}
```

下落距离不是游戏规则的一部分，而是一个纯查询：从当前位置逐格尝试，直到碰到占用或边界，用于硬降和幽灵方块。渲染和 AI 共用同一实现，避免“视觉提示与真实落点不一致”的经典 bug。

### 3.2 旋转与墙踢

7 种方块的 4 个朝向以 SRS 风格局部坐标存表。旋转时先尝试原位置，再按确定顺序试踢：

```csharp
(0, 0), (-1, 0), (1, 0), (-2, 0), (2, 0), (0, -1), (-1, -1), (1, -1)
```

先水平后向上的顺序，使方块贴墙时优先向场内平移；离地板太近时允许向上踢。O 块旋转是无副作用的成功 no-op。需要诚实说明：这不是完整的 SRS 逐状态踢墙表，而是 SRS 风格的可玩实现；这一取舍被记录在 README 的“已知边界”中。

### 3.3 消行、计分与等级

消行分两步：先标记所有满行，再从底向上搬运未满行，最后清空顶部多出的行。这样一次扫描就能同时处理多行且保持行顺序：

```csharp
var writeRow = Rows - 1;
for (var readRow = Rows - 1; readRow >= 0; readRow--)
{
    if (IsRowFull(readRow)) continue;
    for (var col = 0; col < Columns; col++)
        _cells[writeRow, col] = _cells[readRow, col];
    writeRow--;
}
```

引擎在锁定后：

```csharp
var cleared = CollisionDetector.StampAndClear(_state.Board, piece);
if (cleared.Any)
{
    _state.Score += ScoringRules.ScoreForLines(cleared.Count); // 100 × k
    _state.Lines += cleared.Count;
    _state.Level = _config.GetLevelForLines(_state.Lines);
    _state.LastClearCount = cleared.Count;
    _state.LastClearSerial++;
}
SpawnNextPiece();
```

`LastClearSerial` 只增不减，界面据此显示“消除 2 行 +200”的短暂提示，而不需要引擎知道 UI 的存在。

### 3.4 方块生成

七袋随机器（7-bag）保证每 7 个方块内 7 种各出现一次。种子可注入：`new GameEngine(seed: ...)` 后各新局使用同一种子即可复现方块顺序。UI 的种子默认随机生成；`--seed` 参数与 AI Lab 使用固定种子。

### 3.5 视觉呈现

`BoardView` 是 `FrameworkElement`，在 `OnRender` 中用 `DrawingContext` 绘制：
棋盘底、192 个空单元格、锁定块、幽灵块、当前块；每种方块有一套冻结的渐变、高光与阴影画刷。整个设计画布为 1240×840，放在 `Viewbox` 中按比例缩放，因此窗口变宽、变窄、最大化时不会出现控件重叠或棋盘截断。启动时还会依据 `SystemParameters.WorkArea` 自动缩放并居中窗口，在 1366×768 等较小屏幕上也能完整显示。

---

## 4. 健壮性设计与异常恢复

### 4.1 高分存档：从“直接写文件”到事务化写入

最初的设计只需要 `XmlSerializer.Serialize(stream, score)`。但直接在目标文件上写入有三个风险：写到一半断电得到半截 XML、文件被占用时抛异常冒到 UI、旧档被覆盖后没有退路。最终流程为：

1. 验证高分值合法（非负、等级 ≥1）；
2. 确保目录存在；
3. 写入同目录的随机临时文件 `.highscore-{guid}.tmp`；
4. `Flush(flushToDisk: true)`；
5. 目标存在时用 `File.Replace(temp, target, backup)` 原子替换并保留 `.bak`；不存在时 `File.Move`；
6. 失败时删除临时文件，返回结构化错误，不抛给调用者。

读取端：

- `FileShare.ReadWrite` 尽量容忍他进程共享锁；
- 文件长度 0 或 >1 MiB 视为损坏；
- `XmlReaderSettings` 设置 `DtdProcessing.Prohibit`、`XmlResolver = null`、`MaxCharactersInDocument`；
- 反序列化后校验版本号、分数/行数/等级、时间戳；
- 主档损坏时隔离为 `highscore.corrupt-{时间戳}-{guid}.xml`，再尝试 `.bak`；
- 主档丢失但 `.bak` 存在时也能恢复。

关键代码（节选）：

```csharp
using var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
    FileShare.None, 4096, FileOptions.WriteThrough);
using var writer = XmlWriter.Create(stream, new XmlWriterSettings
{
    Encoding = new UTF8Encoding(false),
    Indent = true,
    CloseOutput = false
});
Serializer.Serialize(writer, HighScoreXmlModel.FromEntry(entry));
writer.Flush();
stream.Flush(flushToDisk: true);

if (File.Exists(StoragePath))
    File.Replace(temporaryPath, StoragePath, _backupPath, ignoreMetadataErrors: true);
else
    File.Move(temporaryPath, StoragePath);
```

### 4.2 异常矩阵与降级语义

| 场景 | 实际行为 |
|---|---|
| 文件缺失 | `Missing`，显示 0，不创建空文件；可直接开始游戏 |
| 文件损坏 / 非法字段 | 隔离坏档，尝试 `.bak`，提示用户“从 0 重新记录”或“已恢复备份” |
| XML 含 DTD / 外部实体 | 拒绝解析，按损坏处理，不读取本地外部文件 |
| 文件 > 1 MiB | 直接判损坏，避免解析器消耗大量内存 |
| 读文件被锁 | `Unreadable`，尝试备份；无备份则本次使用 0 分，游戏继续 |
| 写文件被锁 / 原子替换失败 | 返回 `IoError`；内存最高分继续更新；侧栏提示本次会话高分未落盘 |
| 目标文件只读 | 替换失败，原文件字节保持不变（单测验证），游戏不中断 |
| 目录只读 / 路径父级是文件 | 捕获 `UnauthorizedAccessException/IOException`，游戏继续 |
| 窗口缩放 | `Viewbox` + WorkArea 自适应 + 最小尺寸；布局不依赖绝对像素 |
| 长按和同时按键 | UI 线程串行处理；关键动作忽略自动重复；不产生嵌套 Tick |
| 长时间卡顿 / 休眠恢复 | 帧间隔封顶 250ms；单次最多 64 个重力步 |
| 意料外的 UI 异常 | 全局捕获、日志、暂停、提示；进程不闪退 |
| 关闭窗口 | 停止 timer，尝试提交仍高于历史最高分的当前分数 |

### 4.3 值得记录的边界案例

- **DTO 与服务分层**：`HighScoreXmlModel` 是可变 POCO，单独的公共 DTO 表达“要写什么”；`HighScoreEntry` 是不可变领域记录。XML 结构变化不会传播到玩法层。
- **备份也可能坏**：从备份恢复时仍走完整校验；若备份也损坏，继续降级到 0 分。
- **隔离操作自身也会失败**：只读目录里连重命名都可能失败，因此 `TryQuarantine` 单独 try/catch，失败时仅返回 null，不影响后续流程。
- **写临时文件成功不代表提交成功**：`File.Replace` 失败后，原档必须保持不变。单测 `Save_WhenTargetIsLocked...` 和 `Save_WhenExistingFileIsReadOnly...` 都验证了这一点。
- **显示上的“当前最高”**：界面在游戏进行中显示 `max(当前分, 历史最高)`，这样新纪录在达成时立即可见；真正落盘在游戏结束或关闭窗口时进行，避免每消一行都磁盘 IO。

### 4.4 读/写失败的用户体验

所有异常都不会弹系统错误框。侧栏会用低干扰的警告条显示“高分存档暂时无法读取，本次游戏仍可正常进行”，并保留底部存档文件名。对一个游戏而言，“能继续玩”比“错误说明非常详细”优先级更高；技术细节写入日志，供定位使用。

---

## 5. 可选功能：传统启发式 AI 自动玩家

![AI 自动演示与暂停覆盖层](images/03-paused.png)

### 5.1 为什么用“可达动作序列”而不是直接枚举目标坐标

第一版 AI 的候选生成是：对每个旋转、每个目标列，直接把方块“传送”到目标位置，再模拟硬降。这个做法的问题是**存在不可达候选**：旋转墙踢可能改变 `X`，或者目标 `X` 的路径被顶部堆积挡住。AI 选出的最优落点，游戏实际无法按同样动作到达。

第二版改为 BFS 搜索“在出生高度附近真实可达的旋转/平移状态”：

```csharp
foreach (var (action, candidate) in GetSuccessors(state.Board, node.Piece))
{
    if (!visited.Add(candidate)) continue;
    var actions = new GameAction[node.Actions.Count + 1];
    ...
}
```

每个 BFS 节点都模拟一次硬降并评估；候选动作列表追加 `HardDrop` 后返回。`visited` 以完整 `ActivePiece` 值去重，避免旋转/左右移动互相循环。搜索最多展开 512 个状态，实际上远小于此。

### 5.2 评估函数

采用 Dellacherie 风格的线性评估，并额外加入总高度和凹凸度：

```text
score = -4.500 × landingHeight
        + 8.000 × rowsCleared
        - 3.218 × rowTransitions
        - 9.349 × columnTransitions
        - 7.899 × holes
        - 3.386 × wellDepth
        - 0.450 × aggregateHeight
        - 0.250 × bumpiness
```

若落下后**下一块的出生位置被堵死**，再加 `-1,000,000` 的惩罚；这样即使某个落点当前很平整，也不会为了眼前利益直接自杀。对消除行直接加重奖励，使 AI 在“保持平整”和“主动消行”间取得平衡。

### 5.3 执行控制

`AiController` 不直接修改棋盘，而是把计划翻译成正常 `GameAction` 交给 `GameEngine`：

- 每个方块只规划一次，由 `ActivePieceSerial` 判断是否需要换计划；
- 每 25ms 执行一个动作，一帧最多执行 10 个，让观众看得见旋转/平移；
- 计划失败（例如重力把方块带走导致横向路径堵住）时重新规划；连续失败 3 次则硬降兜底；
- 执行 `HardDrop` 后立即清空计划，不在一帧里继续操作新方块；
- AI 演示结束后自动重开，可用 `F2` 随时交还控制权。

### 5.4 量化结果

运行 `Tetris.Lab`（Release）：

| 实验 | 结果 |
|---|---|
| 20 局 × 500 块 | 平均 16,505 分，平均 165.1 行，0 次顶死 |
| 5 局 × 2,000 块 | 平均 66,500 分，平均 665.0 行，0 次顶死 |
| 单次规划 | 平均 0.892ms，p95 1.213ms，p99 1.430ms |
| 吞吐 | 6,455 块/秒（无界面直接调度） |
| 分配 | 约 85.2KB/次规划 |

这些数据不是“跑一次觉得还行”：固定种子、20 局重复、每局 2,000 块的长局和 300 次延迟采样都可由 Lab 命令重现，原始输出见 [`MEASUREMENTS.md`](MEASUREMENTS.md)。

---

## 6. 测试与验证

### 6.1 测试规模与覆盖

`tests/Tetris.Core.Tests` 共 **61 个用例**，按领域组织：

| 测试文件 | 主要测试 |
|---|---|
| `BoardTests` | 12×16 默认尺寸、边界访问、单元格读写、单/多行消除、空操作、深拷贝 |
| `TetrominoAndCollisionTests` | 7 种方块 × 所有旋转的 4 格性质、墙/地板/堆叠碰撞、下落距离、墙踢、O 块旋转 |
| `GameEngineTests` | 启动、确定性、左右边界、旋转、暂停冻结、重力、巨量时间增量、硬降、单/双行计分、升级、顶死、状态快照独立性 |
| `GameConfigTests` | 默认参数、等级上限、重力下限、非法配置拒绝 |
| `HighScoreServiceTests` | 加载最高分、低分不写、新纪录写入、写失败保留会话最高分 |
| `XmlHighScoreStoreTests` | 往返序列化、缺失、损坏隔离、备份恢复、只读、锁定、不可写路径、超大文件、非法值、DTD/XXE |
| `AiPlannerTests` | 计划合法性与可达性、确定性、选择消行、AI 长局无异常、启发式、AI 控制器 |

一个典型的“异常不冒泡”测试：

```csharp
using (new FileStream(directory.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
{
    result = store.Save(new HighScoreEntry(999, 9, 1, Timestamp));
}

Assert.IsFalse(result.Succeeded);
Assert.AreEqual(HighScoreSaveStatus.IoError, result.Status);
Assert.AreEqual(100, store.Load().Entry!.Score, "The original valid score must survive a failed save.");
```

### 6.2 覆盖率

使用 coverlet.console 10.1.1 对 Release `Tetris.Core` 插桩，配合测试程序集运行：

| 指标 | 覆盖率 |
|---|---:|
| 行 | 88.54% |
| 分支 | 75.22% |
| 方法 | 92.07% |

未覆盖部分主要是 WPF 截图/启动分支、极少见的 System.IO 失败组合和部分异常消息路径，而不是主要游戏规则。

### 6.3 测试环境限制的真实记录

在本项目的构建环境中，VSTest 的 `testhost` 需要打开父进程句柄监测退出；进程沙箱拒绝了这一访问，导致 `dotnet test` 在加载测试程序集之前崩溃（`Win32Exception (5)`）。这不是测试代码失败。为了不把“环境限制”伪装成“测试通过”，我做了两件事：

1. 保留标准 MSTest 工程和正常的 `dotnet test` 命令，并添加 `MSTest.EnableParentProcessQuery=false` 运行时选项（新版 Test Platform 支持时可直接绕过）；
2. 在临时目录写了一个只负责反射调用测试方法的运行器，对同一 Release 测试 DLL 逐项执行，确认 **61/61 通过**；随后用 coverlet 对同一程序集完成覆盖率测量。

这个问题也带来一个反思：测试运行器本身也是基础设施，交付时必须在目标环境中验证；测试代码通过，不等于 `dotnet test` 就一定启动成功。普通桌面环境可执行 README 中的标准命令。

### 6.4 运行截图与可重复性

WPF 截图不是用画图工具拼的，而是在 App 内用 `RenderTargetBitmap` 渲染真实的 `CaptureRoot` 可视树。`--capture` 模式先把 AI 快速推进固定帧数，再依次保存开始、运行、暂停三张图，所以画面可重复；渲染、引擎、AI、存档全部走生产路径。

![开始界面](images/01-start.png)

### 6.5 手工健壮性验收

- 把 `highscore.xml` 写成半截 XML 后启动 smoke test：应用正常加载，坏档被重命名为 `highscore.corrupt-*.xml`，无异常退出；
- 对发布产物 `publish/win-x64/Tetris.exe` 运行 `--smoke-test`：AI 成功消除、正常退出并写入合法 XML；
- 只读文件、独占锁定、父路径是文件、1 MiB 文件、DTD 注入均由单元测试覆盖；
- 窗口在默认、缩放、最大化下均由 Viewbox 保持比例；截图渲染和 smoke test 在真实 WPF 消息循环下执行；
- `--seed` 下重复运行，方块序列和 Lab 统计稳定可复现。

---

## 7. 开发过程与反思

### 7.1 真实经历的问题

**（1）WPF 还是 Console？**

最初的可行方案是 Console + Spectre.Console，开发成本最低；但盲测项明确包括窗口尺寸变化、快速输入、暂停/恢复，而控制台更容易受终端尺寸、字体和输入缓冲影响。最终改用 WPF：布局缩放、键盘处理和矢量渲染更可控，也更能体现“逻辑/渲染分离”不是口号。代价是平台限制和更多 UI 代码，README 已写明。

**（2）从“引擎带时钟”到“时间由外部注入”**

最早的想法是 `GameEngine` 内部启动定时器，或让 UI 每次 KeyDown 都驱动状态。但这样写单元测试就要模拟消息循环，且长帧、暂停、game over 的时序不可控。推翻后采用 `Advance(TimeSpan)` + 状态机；单元测试直接送时间增量，UI 只负责把 Stopwatch 的差值送进来。这个改动让“巨量 delta 不崩”和“暂停时不推进”都能被简单测试覆盖。

**（3）AI 从“目标坐标”推翻为“可达动作 BFS”**

第一版 AI 直接在棋盘上试所有旋转和列，动作列表只有一个硬降。后来发现墙踢会移动 X，且顶部堆积可能阻断路径，AI 会选到视觉上合理的“不可执行落点”。第二版以真实移动/旋转为边做 BFS，并把动作前缀并入计划；失败率大幅下降。这个问题也说明：**AI 搜索空间必须和真实动作空间一致**，否则静态评估再漂亮也没有意义。

**（4）AI 控制器的一个隐蔽 bug**

在“计划执行失败 → 重新规划”的路径上，最初的重规划函数顺手把连续失败计数清零了，导致“失败 3 次就硬降”的保护永远不会触发，极端情况下可能在同一块上反复重规划。审查时发现并改为：新方块时才清零，重规划保留计数。这类 bug 不一定会立刻崩溃，但会破坏恢复路径，属于健壮性代码里最危险的一类。

**（5）高分保存从“直接覆盖”推翻为事务化写入**

最初的 `File.WriteAllText` 实现简单，但无法满足“文件被占用/目录只读/写到一半”的验收。重新设计为临时文件 + 原子替换 + 备份 + 损坏隔离，并用结果对象替代异常传播。随后写的锁定/只读/坏档测试又反过来验证了设计：如果只做 happy path，“保存失败不破坏旧档”这个最重要的性质根本不会被测到。

**（6）布局从固定坐标推翻为设计画布 + Viewbox**

最初按固定像素摆放棋盘和侧栏，窗口缩小就会裁切。改为 1240×840 的设计画布 + Viewbox 后，所有内容一起等比缩放，窗口尺寸不再影响逻辑；随后又增加 WorkArea 自适应，保证在 1366×768 或高 DPI 下默认窗口不会越出屏幕。代价是极端宽高比时会有留白，但不会遮挡信息，符合游戏的优先级。

**（7）一个失败的单测理解**

`BoardMetrics_CountsHolesAndHeight` 一开始断言总高度是 3，实际是 4：column 0 两格（行 13、15）贡献高度 3，column 1 的底格贡献高度 1。测试失败不是实现错了，而是我漏算了另一列。修正断言后继续；这个看似微小的失败提醒我，度量函数本身也需要用构造数据测试，而不是只看 AI 表现。

### 7.2 调试方法

- **纯逻辑验证**：MSTest、确定性种子、状态快照断言；
- **无头 AI 实验**：`Tetris.Lab` 用固定种子重复多局，比较分数、行数、顶死率与耗时；
- **性能采样**：300 次单次规划，记录平均/p95/p99 和分配量；
- **UI 冒烟**：`--smoke-test` 启动真实 WPF，运行 AI 后自动关闭，检查日志和 XML；
- **可重复截图**：`--capture` 直接渲染真实可视树，便于检查不同版本的视觉回归；
- **故障注入**：手动写半截 XML；单元测试使用 FileShare.None 锁、只读属性、父路径为文件、超大文档与 DTD；
- **日志**：`%LOCALAPPDATA%\TetrisDSH\logs\app.log`，只用于诊断，日志失败不影响游戏。

### 7.3 设计取舍与未来改进

- 采用“重力受阻即锁定”的简化策略，换取实现和测试的确定性；未来可增加独立 lock delay、重置次数上限和 hold 暂存。
- 墙踢是 SRS 风格的启发式偏移，而不是完整的 SRS 表；未来可将踢墙表变成由配置/接口提供的数据，顺势完成“可扩展方块/规则”的加分项。
- AI 是单块启发式，BFS 只用于枚举可达状态，没有对下一块做博弈搜索；长局数据已足够稳，但 85KB/次的分配可以优化为棋盘复用。
- 目前只实现了 AI 这一项可选扩展。网络对战和回放都需要定义跨进程/跨版本的状态边界，本次没有用低质量实现去凑数量。
- UI 自动化测试仍是空白：目前以真实 WPF 截图 + smoke test 替代。更理想的是使用 UI Automation 或对 ViewModel 做无窗口测试。

---

## 8. 开发日志

> 以下为真实 Git 提交，按时间顺序。每个提交都对应可构建的增量，不是一次性导入工程。

| # | Commit | 内容 |
|---|---|---|
| 1 | `bc4a90f` | 初始化 .NET 10 解决方案、Core/App/Test/Lab 项目与 SDK 固定 |
| 2 | `0deb793` | 12×16 棋盘、7 种方块几何、计分规则 |
| 3 | `c09dd9b` | 碰撞、墙踢、重力、锁定、消行、升级、game over |
| 4 | `3038c6c` | 第一批核心单元测试（移动/旋转/消行/暂停） |
| 5 | `a6007b2` | 原子 XML 高分存储、备份、损坏恢复、服务层与测试 |
| 6 | `97a249c` | 启发式 AI 规划、受控执行、AI 测试 |
| 7 | `d1cc84a` | 无头 AI 统计与性能实验工具 |
| 8 | `89d5d86` | WPF 棋盘/HUD/暗色视觉外壳 |
| 9 | `0838b0b` | 游戏循环、键盘、AI 演示、XML 高分接入、截图诊断 |
| 10 | `5be75a6` | 配置边界、只读存档、AI 可达性等测试增强 |
| 11 | `2993efc` | 放宽 `global.json` 到任意稳定 .NET 10 feature band |
| 12 | `a3ed53f` | 应用图标、按屏幕工作区自动收敛窗口 |
| 13 | `270327d` | README、环境/运行/数据语义、可复现测量记录 |
| 14 | `6b4852f` | 研究报告、架构图、开始/对局/暂停三张真实 WPF 截图 |
| 15 | `88a2079` | `dotnet publish` win-x64 产物与发布说明 |

构建历史中存在若干次环境层面的失败（NuGet TLS、testhost 父进程句柄、MSBuild 命名管道），它们不是产品代码失败，但测试运行器的限制被如实记录在第 6.3 节。以上 15 次提交均基于真实增量开发，最后一次独立文档收尾将完整开发日志固化在报告中。

---

## 9. 参考资料

- Tetris Wiki, *Super Rotation System* — 旋转与出生几何参考：<https://tetris.wiki/Super_Rotation_System>
- Tetris Wiki, *Tetris AI* / Pierre Dellacherie 的 one-piece 评估函数思想：<https://tetris.wiki/Tetris_AI>
- Microsoft Learn, *WPF documentation*：<https://learn.microsoft.com/dotnet/desktop/wpf/>
- Microsoft Learn, *Unit testing C# with MSTest and .NET*：<https://learn.microsoft.com/dotnet/core/testing/unit-testing-with-mstest>
- Microsoft Learn, *File.Replace Method*：<https://learn.microsoft.com/dotnet/api/system.io.file.replace>
- Microsoft Learn, *XmlReaderSettings.DtdProcessing*：<https://learn.microsoft.com/dotnet/api/system.xml.xmlreadersettings.dtdprocessing>
- Coverlet 官方仓库：<https://github.com/coverlet-coverage/coverlet>

---

## 10. 附录：关键文件

| 文件 | 作用 |
|---|---|
| `src/Tetris.Core/Game/GameEngine.cs` | 规则核心、时间推进、状态转换 |
| `src/Tetris.Core/Game/GameState.cs` | 可独立创建/深拷贝的状态 |
| `src/Tetris.Core/Game/CollisionDetector.cs` | 碰撞、下落距离、旋转墙踢 |
| `src/Tetris.Core/Game/Board.cs` | 12×16 棋盘的填充与消行 |
| `src/Tetris.Core/Ai/AiPlanner.cs` | BFS 可达落点 + 启发式评估 |
| `src/Tetris.Core/Ai/AiController.cs` | AI 动作节奏、失败恢复 |
| `src/Tetris.Core/Persistence/XmlHighScoreStore.cs` | 事务化 XML 存储与恢复 |
| `src/Tetris.App/ViewModels/MainViewModel.cs` | 游戏/AI/存档/UI 状态编排 |
| `src/Tetris.App/Controls/BoardView.cs` | 纯渲染、无规则 |
| `tests/Tetris.Core.Tests/` | 61 个 MSTest 用例 |
| `tools/Tetris.Lab/Program.cs` | AI 统计与规划延迟测量 |
| `docs/MEASUREMENTS.md` | 可复现量化数据 |
| `publish/win-x64/` | `dotnet publish` 产物（framework-dependent） |

