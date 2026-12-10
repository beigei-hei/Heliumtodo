# Helium Todo 剩余问题核查报告与新版项目架构设计

> **分析对象**：`D:\代码\dsh project\Helium todo demo`（C# 14 / .NET 10 + Avalonia 12.1.5 + FluentAvaloniaUI 3.1.0 + PostgreSQL 17，源码版本 `0.5.2.2-alpha`）
> **当前基线提交**：`794bd2b version update to 0.5.2.1-alpha，移除残留的动态壁纸支持，尝试拆分业务层`（`dev` 分支，工作区在本轮文档编辑前干净）
> **性质说明**：基于源码审查、实机/离线命令实测与当前工作区状态编制；本轮只更新文档，不改源码、不提交。

---

## 一、已修复项复核与当前门禁实测状态

对比 `dc21a33`（问题记录基线）与当前 `dev` 分支（`cbe29d8`..`794bd2b`），以下工程化问题**已确认修复**：

1. **程序集改名残留同步修复（`cbe29d8`、`22cc1f2`）**：
   - [Program.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Verification/Program.cs#L2507) 中 `"HeliumTodo.Desktop.dll"` 已更新为 `"HeliumTodo.dll"`，并重新生成了 [UI_TEXT_MAP.md](file:///D:/代码/dsh%20project/Helium%20todo%20demo/UI_TEXT_MAP.md)（926 行）。
   - [.vscode/launch.json](file:///D:/代码/dsh%20project/Helium%20todo%20demo/.vscode/launch.json) 及 14 个 `tools/probe-*.ps1` 探针脚本已从 `HeliumTodo.Desktop.exe` 统一更新为 `HeliumTodo.exe`。
   - [App.axaml.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/App.axaml.cs) 与 [RestartPolicy.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Lifecycle/RestartPolicy.cs) 中的注释命名也已对齐。
2. **`SelfTest` 假绿通消除（`3cf32c6`）**：
   - 新增 [SelfTestSkippedException.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/SelfTestSkippedException.cs)，重构 [BackupTests.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/BackupTests.cs)、[ConcurrencyTests.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/ConcurrencyTests.cs)、[StorageDiscoveryTests.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/StorageDiscoveryTests.cs)、[StudyRoomRepositoryTests.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/StudyRoomRepositoryTests.cs) 与 [PostgresTestDatabase.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/PostgresTestDatabase.cs)，不再吞掉连接失败，也不再将未连接数据库的跳过用例计为 `[通过]`。
   - [HeliumTodo.SelfTest/Program.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.SelfTest/Program.cs) 新增 `[跳过]` 统计分类与 `async void` 测试方法拦截。

### 当前最新实测结果（2026-12-10 19:10，Phase 1 + Backup 归位后）

> 说明：当前测试环境未运行本地 PostgreSQL 17 服务（`127.0.0.1:5432/55432` 无监听），且未设置 `HELIUM_TEST_POSTGRES`。

| 检查项 | 实测结果 | 详细数据与现象 |
| --- | --- | --- |
| `dotnet build --no-restore HeliumTodo.slnx -c Debug -m:1 -nodeReuse:false` | ✅ 通过 | 2026-12-10 19:10 实测：`0 个警告 0 个错误`，退出码 `0`，用时 3.16 s；7 个项目全部生成成功。Backup 拆分后的 using 链已编译通过。 |
| `git status --short` | ✅ 干净 | 本轮文档编辑前无未提交改动；HEAD = `794bd2b`。 |
| `dotnet HeliumTodo.SelfTest\bin\Debug\net10.0\HeliumTodo.SelfTest.dll` | ⚠️ 诚实跳过 | 合计 **206**：**通过 187** · **跳过 19** · **失败 0**（本次未重跑，沿用 2026-12-08 结果；用时 545 ms，退出码 `0`）。19 个需要真实 PostgreSQL 17 的测试（`BackupTests` 14 + `StudyRoomRepositoryTests` 3 + `ConcurrencyTests` 1 + `StorageDiscoveryTests` 1）已明确标记 `[跳过]` |
| `HeliumTodo.Verification.dll --copy-check` | ✅ 已恢复通过 | 退出码 `0`：解析 723 条清单条目、拆出 679 段用户可见字面量，**679/679** 全部在 4 个编译产物 DLL 中找到 |
| `HeliumTodo.Verification.dll --theme-check` | ✅ 通过 | 退出码 `0`，`主题自检全部通过 ✔（共 9 项）` |
| `HeliumTodo.Verification.dll --behavior-check` | ✅ 通过 | 退出码 `0`，挂载与解绑断言全部通过 |
| `HeliumTodo.Verification.dll --layout-check` | ✅ 通过 | 退出码 `0`：6 页 × 6 项全绿；每页 x=12、右边缘=1388、顶端 `y=64`、标题字号 24、标题与卡片左边缘差 4px |
| `HeliumTodo.Verification.dll --test-focus` | ✅ 通过 | 3/3 全绿：专注→休息（Break）、休息中暂停/继续不丢状态（Break）、休息结束→空闲（Idle） |
| `pwsh tools/check-file-integrity.ps1` | ✅ 已更新 | 230 个源文件指纹已写入 `tools/file-hashes.json`（2026-12-10，删除 `PlaybackLimits` 后） |

### Phase 1 已完成项（2026-12-10）

- **Verification 门禁隔离**：`App.axaml.cs` 在 `HELIUM_SKIP_DB=1` 时跳过 `InitializeDatabase` / `EnsureLocalDatabase` / `TryRepairLocalStorage` / `TryDiscoverStorage`，纯 UI 检查（`--layout-check`、`--theme-check`、`--copy-check`、`--test-focus`）秒级完成，不再等待 PostgreSQL 超时。
- **`FocusView.axaml` 布局修复**：`NoticeBar` 改为 `Grid.RowSpan="2"` + `ZIndex="10"` 的悬浮层，移除旧占位 Panel；六页顶端统一齐平在 `y=64`。
- **全局异常兜底**：`Dispatcher.UIThread.UnhandledException` 与 `TaskScheduler.UnobservedTaskException` 拦截 `RetryLimitExceededException` / `SocketException` / `ConcurrencyConflictException`，弹 `ShellViewModel.ShowAlert` 而非闪退；后台线程访问 UI 一律经 `Dispatcher.UIThread.Post` 包裹。
- **`FocusTimerService` 状态机修复**：`Break` 阶段 `Tick` 不再直接 `return`；新增 `CompletedCyclesInRound` / `ShortBreakDuration` / `LongBreakDuration` 支持长休息；`_phaseBeforePause` 修复休息阶段 `Pause/Resume` 状态错乱。
- **`TimerCoordinator` 统一定时器**：新增 `HeliumTodo.Desktop/Services/TimerCoordinator.cs`（单例 `DispatcherTimer` 250ms），持有当前 `FocusTimerService` 并广播 `Tick` / `TimerStateChanged`；`FocusViewModel` 与 `StudyRoomViewModel` 均已删除各自的 `_uiTimer` / `_roomTimer` / `_lastTick` / `_lastRoomTick` / `OnRoomTick`，改为订阅全局 `Tick`。
- **版本号统一出口**：`Directory.Build.props` 当前定义 `<Version>0.5.2.2-alpha</Version>` 与 `<AssemblyVersion>0.5.2.2</AssemblyVersion>`，`HeliumTodo.Domain/VersionInfo.cs` 从 `AssemblyInformationalVersion` 解析并剥离 `+hash`；`ShellViewModel.VersionText`（左栏底部）与 `SettingsViewModel.AppVersion`（设置页）均调用 `VersionInfo`。
- **门禁实测**：`dotnet build` = 0 警告 0 错误（3.16 s）；`--layout-check` = 6 页 × 6 项全通过；`--test-focus` = 3 项全绿；`file-integrity` 基线已更新 230 个文件。

### Phase 1.5：Domain 残留清理与 Backup 归位（2026-12-10）

- **动态壁纸残留清理（已包含在 HEAD `794bd2b`）**：删除 `HeliumTodo.Domain/Media/PlaybackLimits.cs` 与 `HeliumTodo.Tests/PlaybackLimitsTests.cs`，`HeliumTodo.Domain/Media/` 目录已不存在；`WallpaperService` 移除 `DispatcherTimer`、`Start/Stop`、`AdvanceFrame`、`ScheduleNextFrame`、`OnTimerTick`、`FrameDelays`、`IsAnimated`、`DroppedFrameCount`；`DecodedWallpaper` 只保留单帧 `Frame`；`InteractionQuality`、`ShellViewModel`、`MainWindow.axaml.cs` 与 `Verification/Program.cs` 的动画分支同步删除。当前只保留静态壁纸解码、取色、遮罩与几何算法。
- **Backup 契约/实现归位（当前 HEAD 已包含并编译通过）**：
  - `HeliumTodo.Application/Backup/BackupFormat.cs`、`BackupManifest.cs`、`BackupInspection.cs` 的 namespace 为 `HeliumTodo.Application.Backup`。
  - `HeliumTodo.Infrastructure/Backup/BackupPackageReader.cs`、`BackupPackageWriter.cs` 的 namespace 为 `HeliumTodo.Infrastructure.Backup`，两个文件均 `using HeliumTodo.Application.Backup;`。
  - `DataBackupService.cs` 与 `BackupTests.cs` 同时使用 `HeliumTodo.Application.Backup` 与 `HeliumTodo.Infrastructure.Backup`；`BackupExportResult.cs`、`BackupImportResult.cs` 只依赖 Application 契约。
  - `HeliumTodo.Domain/Backup/` 已空，可在确认无引用后删除；`HeliumTodo.Domain.csproj` 无需改动（SDK 默认 glob）。
- **Networking 尚未归位**：`HeliumTodo.Domain/Networking/PeerTransport.cs`、`PeerEndpoint.cs`、`PeerMessage.cs` 仍在 Domain；`HeliumTodo.Application/Networking/` 与 `HeliumTodo.Infrastructure/Networking/` 尚不存在；`LanPeerTransport`、`LocalOnlyPeerTransport` 仍在 Infrastructure 根目录。下一步按“`PeerTransport` → `Application/Networking`，`PeerEndpoint`/`PeerMessage` → `Infrastructure/Networking`”的顺序拆。
- **版本号**：`Directory.Build.props` 当前为 `<Version>0.5.2.2-alpha</Version>`、`<AssemblyVersion>0.5.2.2</AssemblyVersion>`；文档头部已同步。
- **构建**：`dotnet build --no-restore HeliumTodo.slnx -c Debug -m:1 -nodeReuse:false` = 0 警告 0 错误（3.16 s），7 个项目全部成功。

---

## 二、剩余未修复问题清单

以下问题最初在 `cbe29d8`..`3cf32c6` 中均未被修改；截至 2026-12-10，**Phase 1 已修复第 2 项与第 3 项的布局/全局兜底，Phase 1.5 已完成动态壁纸清理与 Backup 归位**；其余仍存在于当前代码库中（同时补充了本次新核实的 DI 断链导致的桌面通知失效问题）：

### P0 阻断级：核心流程失效或直接崩溃

1. **自习室（StudyRoom）实质性不可用**
   - **建房不启网络**：[StudyRoomService.cs:103-135](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Application/Services/StudyRoomService.cs#L103-L135) 硬编码 `IsLocalOnly = true`，且只调 `_transport.BecomeHost(room.Code)`，从未调用 `StartAsync()`，导致 TCP 监听与 UDP 广播均未开启。
   - **加入后视图状态撕裂**：[StudyRoomViewModel.cs:267-356](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L267-L356) 中 `ConnectByAddressAsync` 连上后未将 `this.CurrentRoom` 同步为 `_roomService.CurrentRoom`（界面永远停留在未进房间页）；`JoinRoomAsync` 走的 `StudyRoomService.JoinRoom` 固定返回 `false` 却把提示写成“正在连接…”；`OnNavigatedToAsync`（[StudyRoomViewModel.cs:492-517](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L492-L517)）从数据库恢复房间后也未同步回 `_roomService.CurrentRoom`。
   - **双定时器抢占已修复，专注落库仍待补**：`StudyRoomViewModel` 的 `_roomTimer` 与 `FocusViewModel` 的 `_uiTimer` 均已删除，统一由 `TimerCoordinator` 驱动单例 `FocusTimerService`；但 `EndRoomFocusAsync` 仍只调 `SkipBreak()` 从未写库，且当 `FocusViewModel` 未打开时自然结束也无订阅者保存。
   - **成员定位与聊天落库缺失**：`StartFocusAsync` / `EndFocusAsync` / `UpdateFromRoom` 硬编码取 `Members.FirstOrDefault()` 代表本机成员而非匹配 `LocalPeerId`；聊天收发只推内存事件，未调 `StudyRoomRepository.AddMessageAsync` 存库；`LanPeerTransport` 的 UDP 发现列表与 `Welcome` 成员快照未接入。
2. **专注模块休息阶段卡死与状态崩溃隐患**（✅ 已修复，2026-12-10）
   - [FocusTimerService.cs:143-167](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Services/FocusTimerService.cs#L143-L167) 的 `Tick(TimeSpan delta)` 已移除“非 Focusing 直接 return”的早退；`Break` 阶段继续倒计时，并按 `CompletedCyclesInRound` / `ShortBreakDuration` / `LongBreakDuration` 进入短/长休息，休息结束回到 `Idle`。
   - `FocusViewModel` 的“完成/跳过休息”路径已接入 `TimerCoordinator`，休息阶段不再写入 `Elapsed == 0` 的专注记录；`Pause/Resume` 通过 `_phaseBeforePause` 保持休息阶段状态。
   - `--test-focus` 3/3 全绿：专注→休息、休息中暂停/继续不丢状态、休息结束→空闲。
3. **专注页内嵌提示条破坏“六页齐平”并导致 `--layout-check` 失败；数据库异常导致界面崩溃**（🟡 布局/全局兜底已修复；命令级 try/catch 待补）
   - [FocusView.axaml:57-77](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/FocusView.axaml#L57-L77) 已把提示条改为 `Grid.RowSpan="2"` + `ZIndex="10"` 的浮层 `NoticeBar`，移除旧占位 Panel；六页顶端统一齐平在 `y=64`，`--layout-check` 6 页 × 6 项全绿。
   - `App.axaml.cs` 已补 `Dispatcher.UIThread.UnhandledException` 与 `TaskScheduler.UnobservedTaskException`，拦截 `RetryLimitExceededException` / `SocketException` / `ConcurrencyConflictException` 并弹 `ShellViewModel.ShowAlert`，数据库断连不再闪退；但 `StudyRoomViewModel`、`TodoViewModel`、`ScheduleViewModel`、`DashboardViewModel` 命令路径的逐项 `try/catch` 仍未补，属于后续 Phase 待办。
4. **设置页存在 6 个“空壳开关/配置项”**
   - `EnableFocusGuard`、`FocusGuardTolerance`（`FocusTimerService.RegisterInterruption()` 无任何调用方）、`LongBreakMinutes`、`OverloadHours`（`DayTimelineBuilder.OverloadThreshold` 写死 12h）、`ShowCompletedOnTimeline`、`TimelineStartHour`（`DashboardView.axaml` 写死 `StartHour="0"`）在业务层均未接入。
5. **【本次新核实】桌面提醒通知链路在 DI 装配阶段永久断链**
   - [App.axaml.cs:641-642](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/App.axaml.cs#L641-L642) 注册通知服务时写成：`new WindowsToastNotifier(sp.GetService<TrayService>())`。
   - 但整个 `BuildServiceProvider` 从未注册 `TrayService`（托盘实例直到 [App.axaml.cs:274](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/App.axaml.cs#L274) 才由 `StartBackgroundServices` 手动 `new TrayService(...)` 创建）。
   - 结果 [WindowsToastNotifier.cs:29,39](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/WindowsToastNotifier.cs#L29-L42) 中的 `_tray` 永远为 `null`、`IsSupported` 永远为 `false`，导致 `ReminderService` 后台扫出来的所有桌面气泡提醒均被静默丢弃。

### P1 严重缺陷：数据一致性、安全、并发与核心算法

6. **`xmin` 乐观并发锁在业务仓储中被彻底绕过**：`TodoRepository`、`ScheduleRepository`、`FocusRepository`、`StudyRoomRepository` 在更新时均先 `FindAsync(id)` 拉取数据库最新 `xmin` 再 `CurrentValues.SetValues(item)`，完全屏蔽并发冲突检测；若记录已被他端删除还会误走 `Add` 插回。
7. **环境变量密码倒灌进明文配置**：[AppConfig.cs:501-512](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Application/Configuration/AppConfig.cs#L501-L512) 的 `GetStorageSettings()` 直接修改 `Current.Storage.Password`，一旦后续执行 `ConfigService.Save()`，就会把 `HELIUM_DB_PASSWORD` 明文写入 `config.json`。
8. **`LanPeerTransport` 传输与并发问题**：无参 `new TcpClient()` 设 `DualMode = true` 隐患；`StreamReader.ReadLineAsync()` 在校验 `MaxLineBytes` 前无长度限制；未实现 `Welcome` 全量成员下发；拒绝房间码前后错误触发成员上下线；断线后未广播新 `Peers`；`StopAsync` 未回收 `_cts` 与心跳循环且 `_displayName` 在构造期写死。
9. **备份合并导入与迁移外键问题（契约归位已完成，合并逻辑仍未修）**：`BackupFormat/Manifest/Inspection` 已归 `Application.Backup`，`BackupPackageReader/Writer` 已归 `Infrastructure.Backup`，using 链编译通过；但 [DataBackupService.cs:447,482](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/DataBackupService.cs#L447) 仍使用合并前 `todoIds` 校验外键导致新导入待办与专注关联被置空、新增房间未更新 `roomIdMap`、`DateTimeKind.Utc` 写入 `timestamp without time zone` 风险，以及 `StudyRoomMessages` 缺少级联外键。
10. **领域算法边界漏算（部分修复）**：`DayTimelineBuilder` 已把前一日跨午夜日程、`PlannedTodo` 与 `FocusReservation/RunningFocus` 纳入时间轴与冲突检测，并裁剪跨天日程/待办；但 `OverloadThreshold` 仍写死 12 小时，`ReminderPlanner` 仍只按“当天”计算 `startToday`，未扫描前一日 `[00:00, lead]` 区间，也未拦截负数 `lead`。
11. **启动自愈顺序倒置与资源/线程泄漏**：`TryRepairLocalStorage` 排在 `EnsureLocalDatabase`（拉起便携 PostgreSQL）之前；`async void` 事件刷新无重入锁；壁纸与 `RenderTargetBitmap` 重建未及时 `Dispose()`、模糊滑块无防抖/取消令牌；`TrayService.Dispose` 发 `WM_NULL` 无法退出 `GetMessageW` 且与 `ShowBalloon` 无锁并发；`App` 退出未释放 `ServiceProvider`。

### P2–P3 中低优先级与工程债务

12. **深色模式视觉穿帮**：[DesignTokens.axaml:208-230](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Styles/DesignTokens.axaml#L208-L230) 将 `TimelineSurfaceBrush`（`#FFFFFF`）、网格线（`#000000`）与部分条目背景固定在字典外，且 `WallpaperDecoder` 未向 `WallpaperAccentExtractor` 透传明暗主题并在 `ThemeService` 二次提亮。
13. **UI 与交互瑕疵**：[SettingsView.axaml:676](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L676) 重启遮罩缺少 `Grid.Row="1"` / `Grid.RowSpan="2"`；未专注待办误显 `已专注 00:00`；自习室头像未截断首字；`TodoView`/`ScheduleView` 卡片缺少 `Padding="8"` + 内层圆角裁切；待办勾选框双向绑定在失败时污染内存状态；`SettingsViewModel.ResetToDefault` 漏复位壁纸且保存顺序倒置；界面留有多处口语化/颜文字调试文案。
14. **工程规范与历史遗留**：
    - [ArchitectureTests.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/ArchitectureTests.cs) 只守卫了 `Domain`，未守卫 `Application`（不引用 EF/Npgsql/Avalonia）与 `Infrastructure`（不引用 `Desktop`）。
    - [DataServiceCollectionExtensions.cs:46-47](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/DataServiceCollectionExtensions.cs#L46-L47) 注释写“关掉跟踪省内存”，实际仍设为 `QueryTrackingBehavior.TrackAll`。
    - [WindowsToastNotifier.cs:1-3](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/WindowsToastNotifier.cs#L1-L3) 的 `using` 放在 SPDX 版权头上方。
    - `Verification` 仅 8 个开关隔离了 `HELIUM_CONFIG_DIR`，其余 11 项检查直接读取用户真实配置目录且每次都要卡 20–30 秒等待默认数据库超时。
    - 仓库根目录仍残留旧项目目录 `HeliumTodo.Core/`、`HeliumTodo.Data/`、`HeliumTodo.RenderCheck/`，旧 SQLite 文件 `Data/helium.db`，以及 `.tmp-build/`、`.tmp-publish/`、`output/`；[DEVELOPMENT_SPEC.md](file:///D:/代码/dsh%20project/Helium%20todo%20demo/DEVELOPMENT_SPEC.md) 与 [PROJECT_OVERVIEW.md](file:///D:/代码/dsh%20project/Helium%20todo%20demo/PROJECT_OVERVIEW.md) 仍混杂 0.3.5 / Material / SQLite 的过时描述。

---

## 三、架构根因分析：为什么修一个地方会连带崩一片？

经过逐层代码审计，上述绝大部分问题并非孤立的“手滑”，而是**现有工程架构在经历 3 次 UI 重构和 SQLite→PostgreSQL 迁移后，边界彻底失守**造成的系统性病变：

1. **`HeliumTodo.Application` 仍偏薄，业务规则下沉到 ViewModel，数据层直接暴露给界面**
   - 当前 `HeliumTodo.Application` 除 `AppConfig`、配置枚举、`Result`、`ConcurrencyConflictException`、`INotificationService`、已停用的 `IHeliumPlugin`/`IIpcChannel`、半成品 `StudyRoomService` 外，已新增 `Backup/` 三个契约文件（`BackupFormat`、`BackupManifest`、`BackupInspection`）；但待办、日程、专注、工作流仍没有应用服务/用例层，也没有仓储抽象接口。
   - 备份目前只有包格式/清单/检查契约，仍无 `ExportBackupUseCase` / `ImportBackupUseCase`。`Desktop` 的 ViewModel（以及 `App.axaml.cs`、`Verification`）仍直接构造并调用 `TodoRepository`、`ScheduleRepository`、`FocusRepository`、`StudyRoomRepository`、`StorageDiscovery`、`PostgresConnection` 等 `Infrastructure` 具体实现类。
2. **伪依赖注入（Service Locator 反模式）+ 手工实例化断裂**
   - 虽然 DI 容器已引入 `Microsoft.Extensions.DependencyInjection`，但 [ShellViewModel.cs:178-202](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/ShellViewModel.cs#L178-L202) 仍直接 `new XxxViewModel(_services)`，6 个页面 ViewModel 全部在构造函数接收 `IServiceProvider` 并内部 `GetService(...)!` 强转。
   - 页面 VM、后台提醒 `ReminderService`、`TrayService` 未统一纳入 DI 生命周期管理，直接酿成了 **`TrayService` 未入容器导致 `WindowsToastNotifier` 永远失效** 的隐蔽 Bug。
3. **跨模块共享状态多头割据，缺少单一事实来源（Single Source of Truth）**
   - 自习室同时存在 `_roomService.CurrentRoom`、`StudyRoomViewModel.CurrentRoom`、数据库持久化记录三份副本，互不保证同步。
   - 专注倒计时状态同时被 `FocusViewModel._uiTimer` 与 `StudyRoomViewModel._roomTimer` 两个 UI 定时器驱动同一个领域计时器，互相踩踏（Phase 1 已用 `TimerCoordinator` 消除双定时器）。
   - `AppState` 用粗粒度 `[Flags] AppDataType` 事件广播，所有页面挂接无防重入锁、无异常捕获的 `async void` 刷新，极易产生列表重复或崩溃。
4. **领域实体直接充当 UI 可观察/持久化双向承载体，破坏 `xmin` 并发契约**
   - 仓储读出 `AsNoTracking` 实体，UI 直接绑定并在写库前改动实体属性；写库时仓储为了绕开 `xmin=0` 错误又反手 `FindAsync` 用数据库最新 `xmin` 覆盖旧令牌，导致真正的并发检查无法存在。
5. **表现层主题资源、页壳布局、配置绑定缺少统一约束**
   - 资源一半在 `ThemeDictionaries`、一半在 `App.axaml.cs` 静态方法写入、还有一部分写死 `#FFFFFF`/`#000000`；六页壳层靠人工复制 XAML 对齐；`AppConfig` 一部分走防抖自动保存、另一部分直绑 POCO 等退出才存。

---

## 四、新版项目架构设计方案（推荐重构蓝图）

重构目标：**保留已经沉淀良好的纯领域规则与窗口/行为基础设施（`WindowChrome`、`Behaviors`、`WallpaperGeometry`、Pixel Gate 自检体系），以“清晰分层（Clean Architecture）+ 垂直用例（UseCase）+ 统一协调器（Coordinator）+ 纯构造注入 MVVM”重构核心骨架，彻底消除状态撕裂与跨层耦合。**

### 1. 总体分层与严格依赖图

```mermaid
flowchart TD
    Boot["HeliumTodo.Desktop / Composition Root<br/>(唯一同时可见 Application + Infrastructure + Desktop)"]
    UI["HeliumTodo.Desktop<br/>Views / Controls / Behaviors / PageViewModels / UI Services"]
    App["HeliumTodo.Application<br/>UseCases / Coordinators / Ports (IRepository, IClock, IUnitOfWork) / DTOs"]
    Dom["HeliumTodo.Domain<br/>Entities / ValueObjects / Pure StateMachines & Algorithms / Domain Errors"]
    Inf["HeliumTodo.Infrastructure<br/>EF Core 10 + Npgsql / Repositories / LanPeerTransport / Backup / LocalPg"]

    Boot --> UI
    Boot --> App
    Boot --> Inf
    UI --> App
    App --> Dom
    Inf --> App
    Inf --> Dom
```

**铁律边界（由 `ArchitectureTests` 对全部 4 个核心程序集做编译后反射门禁）：**
- `HeliumTodo.Domain`：零外部包依赖（仅 .NET BCL），严禁引用 `Avalonia`、`EF Core`、`Npgsql`、`CommunityToolkit`。
- `HeliumTodo.Application`：仅引用 `Domain`（及极少必要的抽象包如 `Microsoft.Extensions.Logging.Abstractions`），**严禁引用 `Avalonia`、`EF Core`、`Npgsql`、`Infrastructure`、`Desktop`**。
- `HeliumTodo.Infrastructure`：引用 `Application` 与 `Domain`，实现仓储、持久化、网络传输、备份、本机数据库探测；**严禁引用 `Desktop`**。
- `HeliumTodo.Desktop`：除组合根目录 `Composition/`（仅包含启动与 DI 装配）外，**所有 ViewModel、View、UI Service 一律不许 `using HeliumTodo.Infrastructure`**，彻底切断 VM 直连数据库/仓储/传输层实现。

---

### 2. 各层职责与目标目录结构

#### （1）`HeliumTodo.Domain`：纯领域模型、并发令牌契约与状态机

保留现有纯算术资产（`DayTimelineBuilder`、`RecurrenceExpander`、`ReminderPlanner`、`WallpaperGeometry`、`WallpaperAccentExtractor`、`StartupWindowPlacement`、`WindowTransitionPolicy`、`RailMetrics`、`NoticePolicy`），做三项精准增强：

- **显式并发版本承载**：在需要并发控制的核心实体（`TodoItem`、`ScheduleItem`、`FocusSession`、`StudyRoom`）增加领域无关的 `uint RowVersion`（在 `Infrastructure` 中映射到 PostgreSQL 系统列 `xmin`），实体不再对持久化机制无感知，也不用把 EF 概念渗进 Domain。
- **完善 `FocusTimerService` 为完整的双阶段纯状态机**：
  - 统一驱动 `FocusPhase.Focusing` 与 `FocusPhase.Break` 两个阶段：`Tick(TimeSpan)` 同时处理专注累计与休息倒计时；
  - 内置周期计数器 `CompletedCyclesInRound`，根据 `(FocusMinutes, ShortBreakMinutes, LongBreakMinutes, CyclesBeforeLongBreak)` 自动判断普通休息 vs 长休息，真正落地 `LongBreakMinutes`；
  - 暴露只读快照 `FocusTimerSnapshot` 与事件/返回值 `FocusTickResult`（例如 `FocusCompleted`、`BreakCompleted`），由上层协调器决定何時落库与切换阶段。
- **修复核心算法边界**：
  - `DayTimelineBuilder` 接收配置选项 `TimelineBuildOptions`（`StartHour`、`OverloadThreshold`、`IncludeCompletedTodos`），不再写死 12 小时与忽略已完成项；支持跨午夜待办/日程切片；`FindFreeSlots` 与 `DetectDeadlineConflicts` 统一把 `Schedule`、`PlannedTodo`、`FocusReservation`、`RunningFocus` 纳入占用区间。
  - `ReminderPlanner` 向前多扫描次日 `[00:00, lead]` 区间以支持跨午夜提前提醒，并对负数 `lead` 做归零保护。

#### （2）`HeliumTodo.Application`：从“空壳”升级为业务与状态中心（核心新增）

将散落在 6 个 ViewModel 和 `App.axaml.cs` 中的业务流程全部收拢到 `Application`，目录如下：

```text
HeliumTodo.Application/
├── Abstractions/
│   ├── IClock.cs                       # 从 Domain 协同或统一时间来源
│   ├── IUnitOfWork.cs                  # 显式工作单元/事务边界（供并发更新与批量备份）
│   ├── INotificationService.cs         # 保留并配合延迟绑定/总线触发
│   ├── IPeerTransport.cs               # 从 Domain 迁入或在此补充发现列表/断线原因事件
│   ├── IBackupService.cs               # 备份/导入应用契约
│   └── Repositories/
│       ├── ITodoRepository.cs
│       ├── IScheduleRepository.cs
│       ├── IFocusRepository.cs
│       └── IStudyRoomRepository.cs
├── Coordinators/                       # ★ 解决“多模块抢占同一状态”的核心机制
│   ├── ITimerCoordinator.cs            # 全局唯一后台/帧驱动专注计时协调器
│   ├── IStudyRoomCoordinator.cs        # 全局唯一自习室会话+网络+持久化协调器
│   └── IAppEventBus.cs                 # 强类型弱耦合事件总线（替代 flags AppState）
├── Configuration/
│   ├── ISettingsStore.cs               # 统一的不可变/快照配置读写与防抖落盘接口
│   └── StorageRuntimeOptions.cs        # 环境变量覆盖计算后的“只读有效连接配置”，永不回写 AppConfig
├── Backup/                             # ✅ 已迁入：BackupFormat / BackupManifest / BackupInspection
├── Features/                           # 按功能切片的 UseCases（Result<T> 返回，不向外抛裸异常）
│   ├── Dashboard/                      # GetDayWorkflowUseCase（组装时间轴+统计+冲突）
│   ├── Todos/                          # ListTodos / CreateTodo / UpdateTodo / ToggleTodo / ScheduleTodo / DeleteTodo
│   ├── Schedules/                      # ListSchedules / SaveSchedule / DeleteSchedule
│   ├── Focus/                          # StartFocus / PauseFocus / CompleteFocus / StartBreak / SkipBreak
│   ├── StudyRoom/                      # CreateRoom / JoinRoom / LeaveRoom / SendChatMessage / SyncPresence
│   ├── Reminders/                      # ScanDueRemindersUseCase
│   └── Backup/                         # ExportBackupUseCase / ImportBackupUseCase
└── Dto/                                # UI 专用的不可变展示/编辑 DTO（携带 Id + RowVersion）
```

> 当前实际落地：`Application/Backup/` 已存在；`Application/Networking/` 尚未建立，`IPeerTransport` / `PeerStatus` / `PeerPresence` / `PeerChatMessage` 仍在 `Domain/Networking/PeerTransport.cs`。

**四个关键机制设计：**

1. **唯一的 `ITimerCoordinator`（彻底消灭双定时器冲突与切页丢保存）**：
   - `FocusViewModel` 与 `StudyRoomViewModel` **都不再各自创建 `DispatcherTimer`**，也不再直接调用 `FocusTimerService.Tick()`。
   - 由 `TimerCoordinator`（生命周期随应用常驻）持有一个单一定时驱动源，统一按帧或秒推送 `FocusTimerSnapshot` 给订阅方；
   - **专注完成自动落库归属 `TimerCoordinator` 本身**：即使当前界面在待办页、自习室页、或窗口隐藏在托盘中，只要 `FocusTimerService` 完成一个周期，`TimerCoordinator` 直接调用 `CompleteFocusSessionUseCase` 写入 PostgreSQL，再通过 `IAppEventBus` 发布 `FocusSessionRecordedEvent`（**只触发一次刷新**）。
   - 如果自习室联机中，`StudyRoomCoordinator` 订阅 `TimerCoordinator` 的状态变更并广播给对端——不再反向驱动计时器。

2. **唯一的 `IStudyRoomCoordinator`（彻底打通 DB ↔ Service ↔ Network ↔ UI）**：
   - 作为当前房间状态（`StudyRoomSessionState`）的唯一权威，UI 层只订阅只读状态快照与消息流，不再在 VM 保留第二份 `CurrentRoom`。
   - **建房流程**：`CreateRoomAsync(name)` 写库生成房间并置为本地当前房 → 若开启联机则调用 `EnsureTransportStartedAsync()` + `BecomeHost(code)`，真正启动 TCP 监听与 UDP 房间广播，并将 `IsLocalOnly` 按实际模式准确赋值为 `false`。
   - **加房流程**：删除半成品 `JoinRoom` 同步占位方法，统一走 `JoinRemoteRoomAsync(code, host)`，成功接收远端房间与全量 `Welcome` 成员快照后入库并原子更新当前会话状态。
   - **进页恢复与离房清理**：启动或进页面时 `RestoreActiveRoomAsync()` 从库读取未离开房间并写入 `Coordinator` 状态（必要时按上次模式恢复监听或提示可重连）；`LeaveRoomAsync()` 同时停止网络会话、更新数据库 `LeftAt` 并清空会话快照。
   - **本机成员定位与聊天持久化**：所有“查找本机成员”一律按 `LocalPeerId`（或本地固定客户端 Id）精确匹配，严禁使用 `FirstOrDefault()`；发送与接收聊天消息均通过 `IStudyRoomRepository.AddMessageAsync` 写入数据库。

3. **基于 `Result<T>` 的错误边界与 `IAppEventBus` 强类型事件**：
   - 所有 UseCase 捕获持久化/网络/IO 异常并映射为结构化 `AppError`（`DatabaseUnavailable`、`ConcurrencyConflict`、`ValidationError`、`NetworkRejected`、`IoError`），返回 `Result<T>`。ViewModel 不需要每个按钮手写重复的 `try/catch` 也能安全降级并弹出提示。
   - 用强类型记录事件（如 `TodoChangedEvent`、`ScheduleChangedEvent`、`FocusSessionRecordedEvent`、`SettingsChangedEvent`、`DatabaseHealthChangedEvent`）替代裸 `event EventHandler<AppDataType>`，由协调/刷新基类内置 `SemaphoreSlim` / `CancellationTokenSource` 防重入串行化，杜绝 `async void` 竞态。

4. **配置读写隔离（彻底阻断密码明文写回与半自动保存割裂）**：
   - 将配置分为持久化实体 `AppConfigData` 与运行时连接解析 `EffectiveStorageConnection`：`HELIUM_DB` 与 `HELIUM_DB_PASSWORD` 只参与运行时组装连接串，**绝不写回内存配置对象或 `config.json`**。
   - 设置页全部选项统一绑定草稿副本或通过 `ISettingsStore.UpdateAsync(Action<AppConfigData>)` 原地防抖保存，消灭“改颜色自动保存、改工作流要手动点底部保存、改完还覆盖密码”的割裂行为；`ResetToDefault` 原子重建整份默认配置并同步刷新所有派生主题/壁纸状态。

---

#### （3）`HeliumTodo.Infrastructure`：可信赖的数据并发、安全协议与备份

> 当前落地进度：`Infrastructure/Backup/` 已建立（`BackupPackageReader.cs`、`BackupPackageWriter.cs`）；`Infrastructure/Networking/` 尚未建立，`LanPeerTransport.cs`、`LocalOnlyPeerTransport.cs` 仍在项目根目录。

1. **修复全部仓储的 `xmin` 乐观并发检查**：
   - 保持 `AsNoTracking()` 读取以节省桌面端内存（同时修正 `DataServiceCollectionExtensions.cs` 中与注释矛盾的 `TrackAll` 默认配置），查询时将数据库 `xmin` 投影回实体的 `RowVersion`。
   - `UpdateAsync` 时禁止先 `FindAsync` 覆写最新版本，改为附加传入实体或仅构造含 `{ Id, RowVersion }` 的存根并把客户端保存时的原始 `RowVersion` 赋给 `Entry(entity).Property<uint>("xmin").OriginalValue`，同时通过 `ExecuteUpdateAsync` / `Attach` 触发 PostgreSQL 真实 `WHERE "Id" = @id AND xmin = @expectedXmin` 校验。受影响行数为 0 时由 `ConcurrencyGuard` 精准区分“记录已被他人修改（并发冲突）”与“记录已被他人删除”。
2. **补齐 `DataBackupService` 合并导入与表结构约束**：
   - 为 [StudyRoomMessageConfiguration.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/Persistence/Configurations/StudyRoomMessageConfiguration.cs) 补全指向 `StudyRooms` 的级联删除外键及对应 EF 迁移。
   - `MergeInto` 在导入 `Todos` 和 `StudyRooms` 后**实时维护旧 Id → 新 Id 映射表与现存 Id 全集**，确保同批备份内的 `FocusSession.TodoId` 与 `StudyRoomMember/Message.StudyRoomId` 完整衔接；反序列化 `DateTime` 时统一规范为 `DateTimeKind.Unspecified`（匹配数据库 `timestamp without time zone`）。
3. **加固 `LanPeerTransport` 协议健壮性**：
   - 若支持双栈需改用 `new TcpClient(AddressFamily.InterNetworkV6) { Client = { DualMode = true } }`，或显式区分 IPv4/IPv6 绑定，避免无参 `TcpClient` 设 `DualMode` 异常。
   - 使用 `PipeReader` 或受限字节缓冲替换无上限 `StreamReader.ReadLineAsync()`，在读取阶段硬性截断超过 `PeerMessageCodec.MaxLineBytes` 的非法行防止内存耗尽。
   - 实现 `Welcome` 消息，新成员入房后接收当前全部在线成员快照与各自专注状态；房间码拒绝前不注册 `PeerId`、并通过专用拒绝事件通知 UI；成员掉线时由房主广播最新 `Peers` 列表；`StopAsync` 完整等待循环退出、释放 `_cts`、复位全部会话字段；昵称改为从 `ISettingsStore` 动态读取。
4. **理顺数据库启动自愈流水线**：
   - 调整启动链路顺序为：**`EnsureLocalPostgresRunning`（先拉起便携库） → `TryDiscoverLocalStorage`（端口/角色/配置探测） → `TryRepairLocalUsername`（仅对确切 `28000/28P01` 认证错误且 `postgres` 可免密时修正用户名） → `MigrateAndSeed`**。区分 `SocketException`/超时 与 `PostgresException(28000/28P01)`，杜绝将超时误判为修复成功。

---

#### （4）`HeliumTodo.Desktop`：纯净 MVVM、生命周期托管与全主题一致 UI

```text
HeliumTodo.Desktop/
├── Composition/                        # ★ 全应用唯一的组合根（AppHost / ServiceRegistration）
│   └── AppServiceCollectionExtensions.cs
├── Services/
│   ├── NavigationService.cs            # 通过 Func<PageId, PageViewModelBase> 或 DI KeyedService 解析页面
│   ├── TrayHostService.cs              # 纳入 DI 管理，打破 WindowsToastNotifier 死循环依赖
│   ├── NotificationBridge.cs           # 托盘就绪即激活通知，未就绪记录诊断状态
│   ├── ThemeService.cs                 # 单一主题与强调色计算入口
│   ├── WallpaperService.cs             # 仅保留静态图缩放/模糊/取色（清理残留动图循环），每次替换前 Dispose 旧 Bitmap
│   └── UiErrorCoordinator.cs           # 把 Application AppError 统一翻译为浮层 NoticeBar 或壳层 AlertToast
├── ViewModels/                         # ★ 全员纯构造注入，彻底移除 IServiceProvider
│   ├── ShellViewModel.cs
│   ├── Pages/ (Dashboard / Schedule / Todo / Focus / StudyRoom / SettingsViewModel)
│   └── Components/ (ColorPalette / TimelineEntry / NavigationItemViewModel)
├── Controls/ & Behaviors/ & Styles/ & Views/
```

**关键 UI 与生命周期改造：**

1. **彻底移除 ViewModel 中的 `IServiceProvider`**：所有 6 个页面 VM 在 `Composition/` 中按 Singleton/Transient 注册，构造函数明确声明所需的 UseCase / Coordinator / `ISettingsStore` / `INavigator`，让依赖关系一目了然且极易单测。
2. **修复 `TrayService` 与 `WindowsToastNotifier` 依赖断裂**：将 `TrayService` 抽为接口 `ITrayHost` 纳入 DI（或让 `WindowsToastNotifier` 延迟依赖 `ITrayHost`），并修复托盘消息线程退出机制（用线程安全队列/窗口销毁发送 `WM_QUIT` 而非 `WM_NULL`），同时保证后台提醒只在真实投递或支持时记数。
3. **建立统一六页壳层模板与浮层通知契约**：
   - 抽出可复用容器或统一样式模板 `PageScaffold`（外部标题行 `MinHeight="40" Margin="4,0,4,20"` + 内容区 `Margin="12,4,12,12"` + 卡片内部 `Padding="8"` + 内层圆角 `CornerRadius="{StaticResource RadiusCard}" ClipToBounds="True"` + 同格末尾 `Border Name="NoticeBar" ZIndex="10"`）。
   - 修复 [FocusView.axaml](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/FocusView.axaml) 提示条挤占第 1 行的问题，以及 [SettingsView.axaml:676](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L676) 重启遮罩缺少 `Grid.RowSpan="2"` 的问题。
4. **收敛主题与深色模式 Token**：
   - 把 `DesignTokens.axaml` 里时间轴底色、刻度线、条目底色与文字前景色全部迁入 `ThemeDictionaries`（`Light` / `Dark` 两套高对比度语义 Token）；只在 `ThemeService` 做一次性的壁纸强调色合并与安全区调整，不再在 `WallpaperDecoder` 丢掉 `ThemeKind` 后又在 `ThemeService` 二次提亮；把静态图壁纸模糊调节加上 80ms 防抖与 `CancellationTokenSource` 竞态取消。
5. **下线或补全 Setting“空壳功能”**：在架构清理阶段给出明确产品决策：
   - 短期直接落地成本最低且已有基础设施的 4 项：**`LongBreakMinutes`**（接入新版 `FocusTimerService`）、**`OverloadHours` / `ShowCompletedOnTimeline` / `TimelineStartHour`**（透传进 `TimelineBuildOptions` 与 `TimelineGrid`）。
   - 对于“自控专注守护（`EnableFocusGuard` / `FocusGuardTolerance`）”：若暂不引入 Win32 前台窗口轮询（`GetForegroundWindow` + 进程白名单）监控，应先从设置 UI 中隐藏或标注“规划中”，绝不保留无效果的可交互开关欺骗用户。

---

### 3. 门禁与测试体系重构

当前 `Verification` 与 `Tests` 最大的问题是：**纯 UI 布局自检（如 `--layout-check`、`--copy-check`、`--theme-check`）在启动阶段也会强行连真实 PostgreSQL 并卡死等待超时，甚至直接崩溃**。建议拆分为清晰的两条测试赛道：

1. **`HeliumTodo.Tests`（纯单元测试 + 架构守护）**：
   - 扩展 `ArchitectureTests`：验证 `Domain` 零外联、`Application` 仅依赖 `Domain`、`Infrastructure` 不引用 `Desktop`、**且除 `Desktop.Composition` 外所有 `Desktop.ViewModels` 不注入 `IServiceProvider` 且不引用 `Infrastructure`**。
   - 用纯内存仓储桩（In-Memory Fakes）完整覆盖全部 `Application` UseCase、`TimerCoordinator`、`StudyRoomCoordinator` 与状态机（包括专注→短/长休息→倒计时结束→自动入库）。
2. **`HeliumTodo.IntegrationTests`（真实 PostgreSQL 集成测试，需 `HELIUM_TEST_POSTGRES`）**：
   - 专门验证 `xmin` 真实并发冲突（**必须走新版仓储层接口而非裸 DbContext**，保证业务路径受保护）、EF 迁移索引与级联外键、`DataBackupService` 合并导入与篡改校验、`StorageDiscovery`。
3. **`HeliumTodo.Verification`（无头像素与外观门禁）**：
   - 新增 `--in-memory-host`（默认开启于除 `--db-check` / `--backup-check` 外的所有纯 UI 检查）：用内存仓储与 `LocalOnlyPeerTransport` 替换真实库，使 `--layout-check`、`--theme-check`、`--behavior-check`、`--copy-check` 等 1 秒内秒开且 100% 在无库 CI 环境确定性通过，不再被数据库连接超时卡顿或异常击穿。
   - 同时为所有检查项统一接入独立沙盒配置目录，避免污染本机 `%APPDATA%\Helium Todo`。

---

## 五、分阶段迁移与清理路线图

建议按“**先止血修 Bug → 抽离接口与协调器 → 落地物理分层与目录清理**”的顺序渐进重构，避免一次性大爆炸改崩可运行的 UI 外壳：

| 阶段 | 核心目标 | 主要动作与验收点 |
| --- | --- | --- |
| **Phase 0：目录与残余清理** | 消除历史噪音 | 删除空遗留目录 `HeliumTodo.Core/`、`HeliumTodo.Data/`、`HeliumTodo.RenderCheck/` 与过时 `Data/helium.db`；修正 `WindowsToastNotifier.cs` SPDX 头顺序；清理口语化调试文案并同步 `UI_TEXT_MAP.md`；统一更新 `file-integrity` 指纹基线 |
| **Phase 1：P0 阻断止血** | 🟡 核心完成（2026-12-10），剩余 TrayHost / 密码隔离 | 已完成：`FocusView.axaml` 浮层 `NoticeBar` 使 `--layout-check` 6 页全绿；`FocusTimerService` 休息阶段 `Tick`、长休息与 `Pause/Resume`；全局 `TimerCoordinator` 统一驱动 `FocusViewModel` / `StudyRoomViewModel`；`Dispatcher.UIThread.UnhandledException` + `TaskScheduler.UnobservedTaskException` 兜底；`HELIUM_SKIP_DB=1` 门禁隔离；`file-integrity` 230 文件基线更新。未完成：`TrayHost` 注入 `WindowsToastNotifier`、`HELIUM_DB_PASSWORD` 不写回配置、各页面命令级 `try/catch` |
| **Phase 1.5：Domain 残留清理与 Backup 归位** | ✅ 完成（2026-12-10） | 删除 `PlaybackLimits` 与动态壁纸播放死代码，静态壁纸单帧化；`BackupFormat/Manifest/Inspection` 迁 `Application.Backup`，`BackupPackageReader/Writer` 迁 `Infrastructure.Backup`，using 链编译通过；`dotnet build` 0 警告 0 错误。**Networking 归位未开始。** |
| **Phase 2：Application 抽离与协调器落地** | 🟡 进行中（Backup 已归位，Networking 未动） | 已完成：`Backup` 契约/实现拆分并编译通过。待做：按表把 `PeerTransport` 迁 `Application.Networking`、`PeerEndpoint/PeerMessage` 迁 `Infrastructure.Networking`；在 `Application` 建立仓储接口与 UseCase；把现有 Desktop `TimerCoordinator` 抽象为 Application 协调器；修复 `LanPeerTransport` 的 `StartAsync`、`Welcome` 协议、限长读取与 `Peers` 广播；修复 `xmin` 仓储并发更新与 `DataBackupService` 合并外键 |
| **Phase 3：Desktop 去服务定位器与 UI Token 收敛** | 清理视图耦合与深色穿帮 | 移除 6 个页面 VM 的 `IServiceProvider`；迁移时间轴颜色进 `ThemeDictionaries` 并接入 `TimelineBuildOptions`、`LongBreakMinutes`；决定自控守护开关去留；修复 `SettingsView` 重启遮罩位置与卡片内缩规范 |
| **Phase 4：测试分层与文档归一** | 固化新版架构门禁 | 补全全层 `ArchitectureTests`；`Verification` 纯 UI 检查接入内存测试宿主并隔离沙盒配置；更新 `ARCHITECTURE.md` / `DEVELOPMENT_SPEC.md` / `PROGRESS.md`，废止过时 0.3.5 / SQLite / Material 说明 |

# 本分析文件由Gemini 4 Hydrogen生成，存在些许分析错误。