# 可复现实验记录

测量日期：2026-12-11  
测量机器：Windows 10.0.19045 x64，.NET SDK 10.0.401，Release 构建  
项目提交：见仓库 `git log`

## 1. 自动测试

执行方式：受限构建沙箱中 VSTest testhost 无法查询父进程句柄（`Win32Exception (5)`），因此用同一 Release 测试程序集，经一个只做反射调用的临时运行器逐项调用 MSTest 方法；测试代码与生产代码未为运行器做任何修改。普通桌面环境可直接：

```powershell
dotnet test tests\Tetris.Core.Tests\Tetris.Core.Tests.csproj -c Release
```

结果：**61 / 61 通过，0 失败**。

覆盖率工具：coverlet.console 10.1.1（Instrumentation + cobertura），目标 `Tetris.Core`：

| 指标 | 结果 |
|---|---|
| 行覆盖率 | 88.54% |
| 分支覆盖率 | 75.22% |
| 方法覆盖率 | 92.07% |

> 覆盖率报告生成于本地 `coverage/coverage-release.cobertura.xml`（被 `.gitignore` 排除，可按报告命令重新生成）。

## 2. AI 强度统计

命令：

```powershell
dotnet run --project tools\Tetris.Lab -c Release -- ai 20 500
dotnet run --project tools\Tetris.Lab -c Release -- ai 5 2000
```

| 实验 | 局数 | 每局块数 | 平均分 | 平均消行 | 平均等级 | 提前顶死 |
|---|---:|---:|---:|---:|---:|---:|
| 标准 | 20 | 500 | 16,505 | 165.1 | 17 | 0 |
| 长局 | 5 | 2,000 | 66,500 | 665.0 | 67 | 0 |

标准实验用时 1.55s（6,455 块/秒），长局实验用时 1.50s（6,681 块/秒）。两个实验均使用固定、不同的种子（`10000 + i × 7919`），每个计划均在真实 `GameEngine` 上执行，不使用作弊落子。

## 3. AI 单次决策延迟

命令：

```powershell
dotnet run --project tools\Tetris.Lab -c Release -- bench 300
```

样本：300 次；棋盘为固定 AI 自对弈 15 块后的中盘状态。

| 指标 | 数值 |
|---|---:|
| 平均 | 0.892 ms |
| p95 | 1.213 ms |
| p99 | 1.430 ms |
| 最小 | 0.768 ms |
| 最大 | 1.781 ms |
| 单次分配 | 85.23 KB |
| 60 Hz 帧预算占比（平均） | 约 5.4% |

## 4. UI 渲染验证

`--capture` 使用 `RenderTargetBitmap` 渲染真实 WPF 可视树，截图文件：

- `docs/images/01-start.png`
- `docs/images/02-ai-gameplay.png`
- `docs/images/03-paused.png`

截图脚本将 AI 演示加速到固定帧数后捕获，以保证截图可重复；游戏状态、AI 决策、渲染和存档仍走生产路径。

## 5. 异常路径手工验证

- 启动前写入截断 XML：应用正常启动，`highscore.xml` 被隔离为 `highscore.corrupt-*.xml`，无崩溃；
- 只读目标文件下的保存：返回失败状态，原文件字节保持不变（单元测试）；
- 锁定文件下的读写、父路径为文件、1MB+ 文件、DTD 注入：均有单元测试；
- `--smoke-test` 能加载 WPF、启用 AI、完成至少一次消行并正常退出；首次 smoke 测试写入了合法的 `highscore.xml`（Score=100）。

