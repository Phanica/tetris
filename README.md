# TETRIS · 12 × 16

一个以**健壮性**和**可测试架构**为重点的俄罗斯方块。使用 C# / .NET 10 LTS 开发，界面为 WPF，游戏逻辑完全独立于界面。

![运行中的 AI 演示](docs/images/02-ai-gameplay.png)

> 研究报告：[Markdown 完整版](docs/RESEARCH_REPORT.md) · [PDF（16 页，含架构图与运行截图）](docs/TETRIS-Research-Report.pdf) · [DOCX](docs/TETRIS-Research-Report.docx)

## 1. 功能清单

### 必修功能

- **12 列 × 16 行**可见棋盘的完整俄罗斯方块：
  - 7 种方块、7-bag 随机、左右移动、软降、顺时针/逆时针旋转、墙踢、硬降、幽灵落点；
  - 重力下落，满 10 行升 1 级，重力间隔按等级缩短；
  - 同时消除 `k` 行获得 `100 × k` 分，分数以**十六进制**显示；
  - 暂停、恢复、游戏结束、重新开局、下一块预览；
  - 当前得分、历史最高分、等级、已消行数实时显示。
- **XML 高分持久化**：
  - 默认位置：`%LOCALAPPDATA%\TetrisDSH\highscore.xml`；
  - 启动时自动读取；缺失时静默使用 0 分；
  - 损坏时自动隔离坏档并尝试 `.bak` 备份；
  - 保存时使用同目录临时文件 + 原子替换 + 上次已知良好备份。
- **逻辑与界面分离**：
  - `Tetris.Core` 不引用 WPF、不启动线程、不读取系统时钟；
  - 界面只发送命令、传入时间增量，并读取 `GameState.Clone()` 快照；
  - 游戏状态可独立构造、深拷贝，并有独立性单元测试。
- **单元测试**：MSTest，61 个测试用例，覆盖碰撞、旋转与墙踢、移动、消行、计分、升级、暂停、游戏结束、状态复制、XML 异常、AI 可达性等。Coverlet 实测：**行 88.54% / 分支 75.22% / 方法 92.07%**。
- **健壮性**：损坏/被占用/只读/缺失存档、超大文件、XXE、窗口缩放、按键连发、UI 卡顿、意外异常均有降级路径，详见第 7 节。

### 可选扩展（已实现）：传统启发式 AI 自动玩家

- 对当前方块的可达旋转与每个横向位置枚举硬降落点；
- 使用 Dellacherie 风格的**落地高度、消行数、行/列跃变、空洞、井深、总高度、凹凸度**评估棋盘；
- 对“落下后堵死下一块出生点”的落点增加极大惩罚；
- 按动作逐步执行，自动演示模式可在正常游玩和 AI 观战间用 `F2` 切换；
- AI 演示中游戏结束后 1.8 秒自动重开。

## 2. 运行环境

- **操作系统**：Windows 10 版本 19045 或更高 / Windows 11（x64）。界面使用 WPF，因此必须在 Windows 上运行。
- **SDK**：.NET SDK **10.0.100 或更高的 10.x 版本**（工程 `global.json` 固定主版本为 10；开发验证使用 10.0.401）。
- **目标框架**：
  - `Tetris.Core`：`net10.0`
  - `Tetris.App`：`net10.0-windows`（WPF）
  - `Tetris.Core.Tests`：`net10.0` + MSTest
- **发布版额外要求**：运行 framework-dependent 发布产物需要安装 **.NET 10 Desktop Runtime (x64)**；也可按第 4 节自行发布为 self-contained。

## 3. 构建、运行与测试

在仓库根目录执行（PowerShell）：

```powershell
# 1. 还原与构建
dotnet restore Tetris.sln
dotnet build Tetris.sln -c Release

# 2. 运行游戏（WPF）
dotnet run --project src\Tetris.App\Tetris.App.csproj -c Release

# 3. 单元测试
dotnet test tests\Tetris.Core.Tests\Tetris.Core.Tests.csproj -c Release
```

可选的固定种子运行，便于复现：

```powershell
dotnet run --project src\Tetris.App\Tetris.App.csproj -c Release -- --seed 20261211
```

## 4. 发布（dotnet publish）

本仓库已附带 framework-dependent 的 `publish\win-x64` 产物，可直接运行：

```powershell
.\publish\win-x64\Tetris.exe
```

重新发布命令（Windows x64 上生成 framework-dependent 产物，约 0.5 MB）：

```powershell
dotnet publish src\Tetris.App\Tetris.App.csproj `
  -c Release --self-contained false `
  -p:PublishSingleFile=false -o publish\win-x64
```

如需机器上没有 .NET 10 Desktop Runtime 的演示环境，可改为 self-contained（首次还原需要联网下载对应 runtime pack）：

```powershell
dotnet publish src\Tetris.App\Tetris.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -o publish\win-x64-self-contained
```

## 5. 操作说明

| 按键 | 功能 |
|---|---|
| `←` / `A`、`→` / `D` | 左、右移动（支持长按连发） |
| `↓` / `S` | 软降一格（支持长按连发） |
| `↑` / `W` / `X` | 顺时针旋转 |
| `Z` | 逆时针旋转 |
| `Space` | 硬降并立即锁定 |
| `P` / `Esc` | 暂停 / 继续 |
| `Enter` | 开始 / 暂停时继续 / 游戏结束时重开 |
| `F2` | 进入 / 退出 AI 观战演示 |
| 鼠标 / 屏幕按钮 | 开始、暂停/继续、重开、AI 切换 |

**计分与显示**

- 一次消 1 行：100 分；消 2 行：200 分；消 4 行：400 分；不额外计算连击或软降分。
- 每累计消除 10 行升 1 级，等级上限 99。
- 重力间隔：`max(70ms, 800ms × 0.82^(level-1))`。
- 所有分数以 8 位大写十六进制显示，例如十进制 `6300` 显示为 `0x0000189C`。

## 6. 高分数据

默认目录由用户可写的 `LocalApplicationData` 决定，避免从 `Program Files` 运行时因程序目录只读而失败：

```text
%LOCALAPPDATA%\TetrisDSH\highscore.xml
%LOCALAPPDATA%\TetrisDSH\highscore.xml.bak       # 上一次已知良好的备份
%LOCALAPPDATA%\TetrisDSH\highscore.corrupt-*.xml # 自动隔离的坏档
%LOCALAPPDATA%\TetrisDSH\logs\app.log            # 尽力而为的诊断日志
```

XML 示例（`Score` 使用十进制存储，界面转换为十六进制）：

```xml
<?xml version="1.0" encoding="utf-8"?>
<tetrisHighScore xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                 xmlns:xsd="http://www.w3.org/2001/XMLSchema" version="1">
  <Score>6300</Score>
  <Lines>63</Lines>
  <Level>7</Level>
  <AchievedAtUtc>2026-12-11T05:52:42.0000000+00:00</AchievedAtUtc>
</tetrisHighScore>
```

- 环境变量 `TETRIS_DATA_DIR` 可覆盖数据目录。
- `--data-dir <目录>` 可进一步覆盖（诊断/测试用）。
- 最高分在游戏结束、关闭窗口时尝试写入；写盘失败时当前会话的最高分仍会保留并在界面上显示提示。

## 7. 健壮性设计

| 异常场景 | 处理策略 |
|---|---|
| 首次启动，存档不存在 | 静默显示 0 分，不创建空档，不影响开始游戏 |
| XML 损坏、字段非法、字段越界 | 隔离为 `*.corrupt-*.xml`，尝试加载 `.bak`；无备份则从 0 开始，界面显示警告 |
| XML 文件超过 1 MB | 视为损坏，避免异常内存/CPU 消耗 |
| DTD / 外部实体（XXE） | `DtdProcessing.Prohibit` + `XmlResolver = null`，拒绝解析 |
| 存档被其他进程独占 | 读失败进入 Unreadable 降级；写失败保留内存最高分并提示，不崩溃 |
| 目录只读 / 无写权限 | 捕获 `UnauthorizedAccessException`，游戏继续运行，提示仅会话内保存 |
| 存档文件只读 | 原子替换失败，原文件保持完整，内存最高分继续更新 |
| 写入中途崩溃 | 先写同目录临时文件，再用 `File.Replace` 原子替换并生成 `.bak`，避免半截 XML |
| 目录不存在 | 保存前安全创建；创建失败按权限/IO 错误降级 |
| 窗口任意缩放 | 整个界面放在固定比例 `Viewbox` 中，棋盘与文字全部矢量渲染；启动时按 `SystemParameters.WorkArea` 自动收敛并居中，设置最小窗口尺寸，不依赖固定像素坐标 |
| 快速连按 / 同时按键 | 输入在 UI 线程串行化；旋转、硬降、暂停、AI 切换忽略键盘自动重复；方向键和软降允许重复 |
| UI 卡顿 / 系统休眠恢复 | 每帧时间增量封顶 250ms，重力追赶步数封顶 64，避免一帧锁死数十块 |
| 游戏结束后继续按键 | 引擎忽略非运行状态输入；界面不会重复结算 |
| 意外的 Dispatcher 异常 | 全局处理器记录日志、标记已处理，并尝试暂停游戏，优先保证进程不闪退 |
| 后台任务异常 | `TaskScheduler.UnobservedTaskException` 记录并标记已观察 |
| 启动参数非法 | 未知参数忽略；非法种子回退为随机；非法目录回退到安全的用户目录 |

## 8. 工程结构

```text
Tetris.sln
├─ src/
│  ├─ Tetris.Core/                 # 纯逻辑，可被任何 UI 复用
│  │  ├─ Game/                     # Board、Tetromino、GameEngine、GameState、计分
│  │  ├─ Ai/                       # AiPlanner（枚举/评估）、AiController（受控执行）
│  │  └─ Persistence/              # XmlHighScoreStore、HighScoreService、结果类型
│  └─ Tetris.App/                  # WPF 表现层
│     ├─ Controls/                 # BoardView、PiecePreview、BlockPainter
│     ├─ ViewModels/               # MainViewModel：编排状态、持久化、AI
│     ├─ Infrastructure/           # 命令、路径、日志、启动参数
│     └─ MainWindow.xaml(.cs)      # 输入、游戏循环、响应式布局、截图诊断
├─ tests/Tetris.Core.Tests/        # MSTest，61 个测试
├─ tools/Tetris.Lab/               # 无界面 AI 统计与性能实验
└─ docs/                           # 研究报告与截图
```

## 9. AI 实验与量化数据

运行可复现实验：

```powershell
dotnet run --project tools\Tetris.Lab -c Release -- ai 20 500
dotnet run --project tools\Tetris.Lab -c Release -- bench 300
```

开发机实测（Windows 10 19045，.NET SDK 10.0.401，Release）：

- AI 20 局 × 每局 500 块：平均 **16,505 分**、平均 **165.1 行**，0 次提前顶死；批量处理速度约 **6,455 块/秒**；
- 加长 5 局 × 每局 2,000 块：平均 **66,500 分**、平均 **665 行**，0 次提前顶死；
- 单次 AI 决策（枚举并评估所有可达落点）：平均 **0.892 ms**、p95 **1.213 ms**、p99 **1.430 ms**，远低于 60 Hz 的 16.67 ms 帧预算；
- 单次规划分配约 **85.2 KB**，每个方块只规划一次。

详细方法和限制见研究报告。

## 10. 诊断与验证入口

为可重复截图和自动验证保留了以下参数；普通游玩不需要它们：

```powershell
# 启动 AI 演示
.\src\Tetris.App\bin\Release\net10.0-windows\Tetris.exe --ai-demo

# 1 秒 smoke test（自动加载、AI 运行、退出）
.\src\Tetris.App\bin\Release\net10.0-windows\Tetris.exe --smoke-test

# 用独立临时数据目录生成三张真实 WPF 截图到指定目录，完成后自动退出
.\src\Tetris.App\bin\Release\net10.0-windows\Tetris.exe --capture docs\images --data-dir .tmp\capture-data --seed 20261211
```

`--capture` 使用 `RenderTargetBitmap` 渲染真实的可视树，不是手绘占位图；运行截图位于 `docs/images/`。

## 11. 测试

```powershell
dotnet test tests\Tetris.Core.Tests\Tetris.Core.Tests.csproj -c Release
```

- 测试框架：MSTest 3.1.1 / Microsoft.NET.Test.Sdk 17.14.1；覆盖率由 coverlet 计算。
- 61 个用例全部通过（在本机的受限构建沙箱中，VSTest testhost 无法查询父进程句柄；使用同一编译产物经反射测试运行器逐项执行验证，标准桌面环境可直接 `dotnet test`）。
- 覆盖核心：7 种方块 × 4 旋转、墙/地板/堆叠碰撞、墙踢、O 块旋转、单/多行消除、精确计分、升级加速、暂停、游戏结束、状态深拷贝、XML 损坏/锁定/只读/超大文件/XXE、AI 可达性与长局稳定性。

## 12. 已知边界

- 采用“重力受阻即锁定”的简化锁定策略，没有可配置 lock delay / hold 暂存；
- 墙踢为 SRS 风格的多偏移试踢，不是完整逐旋转状态 SRS 踢墙表；
- AI 使用单步启发式，没有多块博弈搜索；但长局统计中表现稳定；
- 因 WPF 限制，界面仅在 Windows 上运行；核心逻辑本身跨平台；
- 高分只记录单条最高分，不做排行榜（排行榜是可选项，本次选择实现 AI）。

## 13. 参考资料

- Tetris Guideline / SRS 旋转与出生位置约定；
- Pierre Dellacherie 的 one-piece Tetris 评估函数思想；
- Microsoft Docs：WPF、MSTest、System.Xml.Serialization、File.Replace；
- 项目内研究报告列出了更完整的资料和调试方法。

