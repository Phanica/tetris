TETRIS · 12 × 16 — .NET 10 WPF 发布产物
========================================

运行环境
--------
- Windows 10 x64 19045+ / Windows 11 x64
- .NET 10 Desktop Runtime (x64)

启动
----
双击 Tetris.exe，或在 PowerShell 中运行：

    .\Tetris.exe

可选启动参数
------------
    --data-dir <目录>   指定高分/日志目录（默认 %LOCALAPPDATA%\TetrisDSH）
    --seed <整数>       固定方块随机种子
    --ai-demo           启动后直接进入 AI 观战
    --smoke-test        自动运行约 1 秒后退出（验证用）
    --capture <目录>    生成三张真实 WPF 运行截图后退出（验证用）

默认高分文件
------------
    %LOCALAPPDATA%\TetrisDSH\highscore.xml

本目录由 `dotnet publish -c Release -o publish\win-x64` 生成。
详细说明见仓库根目录 README.md 与 docs/RESEARCH_REPORT.md。
