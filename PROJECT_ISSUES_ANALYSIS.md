# Helium Todo 项目问题分析报告（v0.5.0-alpha）

> **分析对象**：`D:\代码\dsh project\Helium todo demo`（C# 14 / .NET 10 + Avalonia 12.1.5 + FluentAvaloniaUI 3.1.0 + PostgreSQL 17）
> **分析日期**：2026-12-05
> **当前版本基线**：`0.5.0-alpha`（`dev` 分支，最近提交 `bd67773 修改构建逻辑，生成正确名称的程序集`）

---

## 一、总体评估与实测基线

本项目已完成七项目分层骨架（`Domain` / `Application` / `Infrastructure` / `Desktop` / `Tests` / `SelfTest` / `Verification`）、EF Core 10 + Npgsql 迁移、`Xaml.Behaviors` 外壳交互与基础无头像素自检，但整体呈现明显的**多轮 AI 迭代拼装痕迹（如多次在 FluentAvalonia 与 Material.Avalonia 之间切换、SQLite 向 PostgreSQL 17 迁移残留、程序集改名未同步全仓等）**，在**核心业务闭环、多人联机、数据并发与备份、深色模式主题、异常处理及工程门禁**上存在大量严重问题。

### 本轮实测结果汇总

| 检查项 | 实际结果 | 说明与关键现象 |
| --- | --- | --- |
| `dotnet build HeliumTodo.slnx -c Debug` | ❌ 失败 | 默认并发构建报 `0 个警告 0 个错误` 但退出码为 `1`；在离线环境需 `--no-restore -m:1 -nodeReuse:false` 才可通过（`0 警告 0 错误`） |
| `HeliumTodo.SelfTest.dll` | ⚠️ 假绿（206/206） | 未设 `HELIUM_TEST_POSTGRES` 时，**19 个真库用例**（`BackupTests` 14 + `StudyRoomRepositoryTests` 3 + `ConcurrencyTests` 1 + `StorageDiscoveryTests` 1）在方法开头 `return;` 直接计为 `[通过]` |
| `Verification --layout-check` | ❌ 失败并崩溃 | 专注页报 `[失败] 专注·顶端是 64 — y=112`，随后在自习室页因未捕获 `RetryLimitExceededException` 进程崩溃（`EXIT=-532462766`） |
| `Verification --copy-check` | ❌ 失败（`EXIT=1`） | 缺失 **398 / 680** 条文案字面量（直接原因见下节：`Program.cs` 仍查找旧名称 `HeliumTodo.Desktop.dll`） |
| `Verification` 其余 11 项离线检查 | ✅ 通过 | `--theme-check` / `--behavior-check` / `--rail-check` / `--appearance-check` / `--notice-check` / `--anim-check` / `--perf-check` / `--shell-check` / `--timeline-check` / `--window-check` / `--restart-prompt-check` |
| `tools\check-file-integrity.ps1` | ⚠️ 不一致 | 226 个文件中 5 个与基线不符：`SettingsViewModel.cs`、`FocusViewModel.cs`、`CONTRIBUTING.md`、`App.axaml`、`HeliumTodo.Desktop.csproj` |
| `git status --short` | ⚠️ 存在未提交改动 | `CONTRIBUTING.md`、`HeliumTodo.Desktop/App.axaml`、`HeliumTodo.Desktop/HeliumTodo.Desktop.csproj` 有未提交的注释删减 |

---

## 二、P0 阻断级问题（核心功能失效或直接崩溃）

### 1. 自习室模块：创建房间未启动网络、连接状态不同步、聊天不落库、专注计时不保存

自习室（`StudyRoom`）在 UI、ViewModel、Application 服务与传输层之间多处断裂：

1. **创建房间从不启动 TCP 监听与 UDP 广播**：
   - 位置：[StudyRoomViewModel.cs:300-312](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L300-L312) → [StudyRoomService.cs:103-135](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Application/Services/StudyRoomService.cs#L103-L135) → [LanPeerTransport.cs:311-317](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/LanPeerTransport.cs#L311-L317)。
   - `StudyRoomService.CreateRoom` 在 `IsOnlineModeAvailable` 为 `true` 时只调用 `_transport.BecomeHost(room.Code)`，而 `BecomeHost` 仅设置 `_roomCode` 和 `_isHost = true`，**从未调用 `StartAsync()`**。因此用户建房后 `_listener` 和 `_udp` 均为 `null`，他人根本无法连入，也不会发 UDP 广播（`NetworkingTests` 能过是因为测试手写了 `await host.StartAsync()`）。
   - 同时 `StudyRoomService.CreateRoom` 第 111 行把 `IsLocalOnly` 硬编码为 `true`。
2. **房客连接成功后界面卡在“未进房间”，永远看不到房间内部**：
   - 位置：[StudyRoomViewModel.cs:267-292](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L267-L292)、[StudyRoomViewModel.cs:542-571](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L542-L571)。
   - `ConnectByAddressAsync` 调用 `_roomService.JoinRemoteRoomAsync(...)` 后，**从未把 `this.CurrentRoom` 赋值为 `_roomService.CurrentRoom`**，而 `UpdateFromRoom()` 读取的是 `this.CurrentRoom`。结果 `IsInRoom` 始终为 `false`，房客连上后界面仍然停留在建房/加入页，后续远程成员上下线也不会同步到界面。
   - 相反地，`OnNavigatedToAsync`（第 504 行）从数据库载入 `CurrentRoom = latest` 时，也**没有同步回 `_roomService.CurrentRoom`**，导致重启后再进自习室时，发消息 / 开始专注 / 离开房间在 `_roomService` 中因 `CurrentRoom is null` 而静默失效。
3. **“加入”按钮在联机模式下永久卡在“正在连接…”**：
   - 位置：[StudyRoomViewModel.cs:316-356](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L316-L356) → [StudyRoomService.cs:143-157](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Application/Services/StudyRoomService.cs#L143-L157)。
   - 当填写了 `JoinCode` 和 `JoinHost` 并点击“加入”而非“连接”时，`JoinRoomAsync` 调用总是返回 `false` 且不带主机地址的 `StudyRoomService.JoinRoom(...)`（内部 `_ = _transport.JoinRoomAsync(...)` 未 await），随后却把提示设为 `"正在连接…"` 并直接返回，什么都不做。
4. **自习室专注计时不落库，且与专注页双定时器冲突**：
   - 位置：[StudyRoomViewModel.cs:383-428](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L383-L428)、[StudyRoomViewModel.cs:519-539](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L519-L539)。
   - `EndRoomFocusAsync` 注释写着“会把记录写进数据库”，但实际只调了 `_focusTimer.SkipBreak()`，**完全没有调用 `_focusRepo.AddAsync(...)`**；且若未打开过专注页（`FocusViewModel` 未实例化），`FocusCompleted` 事件没有订阅者，自然结束同样不会保存专注记录。
   - 若 `FocusViewModel` 也在运行，两个页面共享同一个单例 `FocusTimerService`，`_uiTimer` 与 `_roomTimer` 会同时调用 `_focusTimer.Tick(delta)` 导致**计时器 2 倍速前进**；且自然结束时 `FocusViewModel` 启动休息，`OnRoomTick` 紧接着在 `_focusTimer.Phase == FocusPhase.Idle` 分支调用 `EndRoomFocusAsync()` 把休息状态跳过。
5. **自习室成员定位硬编码取第一个成员、聊天记录不存库、UDP 发现列表闲置**：
   - `StudyRoomService.StartFocusAsync`（第 247 行）、`EndFocusAsync`（第 268 行）及 `StudyRoomViewModel.UpdateFromRoom`（第 556 行）均使用 `Members.FirstOrDefault()` 代表“自己”，而非匹配 `_transport.LocalPeerId`。
   - `SendMessage` 与 `OnPeerChatReceived` 只触发内存事件，从未调用 `StudyRoomRepository.AddMessageAsync` 写入 PostgreSQL，但 `OnNavigatedToAsync` 却会读取历史消息。
   - `LanPeerTransport` 实现了完整的 UDP 广播与 `DiscoveredRooms`，但 `IPeerTransport`、`StudyRoomService` 和 `StudyRoomViewModel` 完全没有使用。

---

### 2. 专注休息倒计时彻底卡死，且“长休息”配置形同虚设

- 位置：[FocusTimerService.cs:143-167](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Services/FocusTimerService.cs#L143-L167)、[FocusViewModel.cs:218-235](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/FocusViewModel.cs#L218-L235)、[FocusViewModel.cs:376-406](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/FocusViewModel.cs#L376-L406)。
- **具体缺陷**：
  1. 一次专注自然结束后，`FocusViewModel.OnFocusCompleted` 调用 `_timer.StartBreak(...)` 并启动 `_uiTimer`。但 `FocusTimerService.Tick(TimeSpan delta)` 第一行就是：
     ```csharp
     if (Phase != FocusPhase.Focusing) return;
     ```
     导致在 `FocusPhase.Break` 阶段 **`Tick()` 永远直接返回**！休息时间永远停在 `05:00`，既不倒计时也不会自动结束。
  2. 单元测试 `FocusTimerServiceTests.休息阶段不累计专注时间` 只断言 `Elapsed == TimeSpan.Zero`，从而掩盖了休息阶段完全不计时的问题。
  3. 如果用户在休息阶段点击“完成”（`FinishNowCommand`），`FinishNowAsync()` 只判断 `Phase == FocusPhase.Idle`，会把 `Elapsed == 0` 当成一次已完成专注写入数据库。
  4. 休息阶段点击“跳过休息”（`StartOrPause`）只调 `_timer.SkipBreak()`，未停止 `_uiTimer`。
  5. `SaveFocusRecordAsync`（第 448 行）与 `OnFocusCompleted`（第 399 行）连续触发两次 `_state.NotifyChanged(AppDataType.Focus)`，导致每次专注结束刷新两遍。

---

### 3. 多个设置页面功能为“空壳占位”（界面可调但代码完全未接入）

全仓检索 `AppConfig` 字段引用情况后确认，设置页中至少 **6 项核心功能配置** 没有任何业务读取逻辑：

| 设置项 | UI 位置 | 实际情况 |
| --- | --- | --- |
| **自控模块：启用专注守护** (`EnableFocusGuard`) | [SettingsView.axaml:334](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L334) | 全仓没有任何窗口失焦监控或守护逻辑；`FocusTimerService.RegisterInterruption()` 没有任何调用方 |
| **自控模块：容忍次数** (`FocusGuardTolerance`) | [SettingsView.axaml:340](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L340) | 同上，纯空配置 |
| **专注：长休息（分钟）** (`LongBreakMinutes`) | [SettingsView.axaml:310](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L310) | `FocusViewModel` 只读 `BreakMinutes`，从未读取 `LongBreakMinutes` |
| **每日工作流：超载阈值（小时）** (`OverloadHours`) | [SettingsView.axaml:357](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L357) | [DayTimelineBuilder.cs:21](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Services/DayTimelineBuilder.cs#L21) 写死 `OverloadThreshold = TimeSpan.FromHours(12)`，从不读配置 |
| **每日工作流：时间轴上显示已完成** (`ShowCompletedOnTimeline`) | [SettingsView.axaml:366](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L366) | `DayTimelineBuilder.CollectTodos` 无条件跳过 `t.IsCompleted`，从不读配置 |
| **时间轴起始小时** (`TimelineStartHour`) | [AppConfig.cs:184](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Application/Configuration/AppConfig.cs#L184) | [DashboardView.axaml:166](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/DashboardView.axaml#L166) 写死 `StartHour="0"` |

此外，设置页大量控件直接双向绑定 `Config.*`（`AppConfig` 是普通 POCO，不触发自动保存），导致明暗/壁纸是“改完即防抖保存”，而专注/自控/工作流/昵称等如果不点底部“保存设置”就不会及时落盘（只能等退出时 `OnExit` 兜底）。

---

### 4. 数据库未连接时：自习室页崩溃、`--layout-check` 失败并崩溃

- **无异常兜底导致崩溃**：
  - [StudyRoomViewModel.cs:492-517](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L492-L517) 的 `OnNavigatedToAsync()` 以及 `CreateRoomAsync`、`JoinRoomAsync`、`LeaveRoomAsync`、`EndRoomFocusAsync`、`AddDemoMemberAsync` **全部没有 `try/catch`**。
  - 同理，[TodoViewModel.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/TodoViewModel.cs) 的 `SaveAsync` / `ToggleAsync` / `DeleteAsync` / `CyclePriorityAsync` / `ScheduleAsync` / `UnscheduleAsync`，[ScheduleViewModel.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/ScheduleViewModel.cs) 的 `SaveAsync` / `DeleteAsync`，[DashboardViewModel.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/DashboardViewModel.cs) 的 `ToggleTodoAsync` / `ScheduleTodoAsync` 均缺少异常捕获。
  - [App.axaml.cs:204-212](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/App.axaml.cs#L204-L212) 的 `Dispatcher.UIThread.UnhandledException` 只拦截 `ConcurrencyConflictException`，一旦数据库断连，点击上述按钮或无头校验进入自习室即直接崩溃（本轮 `--layout-check` 实测复现 `RetryLimitExceededException` 崩溃）。
- **专注页布局违背“六页齐平”硬规则**：
  - [FocusView.axaml:57-77](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/FocusView.axaml#L57-L77) 仍把提示条放在 `Grid RowDefinitions="Auto,Auto,*"` 的第 1 行（而非像 [SettingsView.axaml:619](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L619) 那样用 `NoticeBar` + `ZIndex="10"` 浮层且 3 秒自动收起）。
  - 数据库未启动时 `FocusViewModel.RefreshAsync` 弹出错误提示，直接把卡片顶边从 `y=64` 挤下到 `y=112`，导致 `--layout-check` 明确失败（`[失败] 专注·顶端是 64 — y=112`），且专注页提示条永远不会自动收起。

---

## 三、P1 严重缺陷（数据一致性、安全、并发与核心算法问题）

### 5. `xmin` 乐观并发令牌在仓储层被完全绕过

- 位置：[TodoRepository.cs:78-93](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/TodoRepository.cs#L78-L93)、[ScheduleRepository.cs:61-76](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/ScheduleRepository.cs#L61-L76)、[FocusRepository.cs:67-82](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/FocusRepository.cs#L67-L82)、[StudyRoomRepository.cs:62-104](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/StudyRoomRepository.cs#L62-L104)。
- **问题机制**：
  - 项目在 `HeliumDbContext.OnModelCreating` 为 6 张表全部配置了 PostgreSQL 系统列 `xmin` 作为行版本并发令牌，且 `AGENTS.md` 与 `ConcurrencyTests.cs` 要求“两个窗口同时改同一行时后提交的一方必须拿到冲突”。
  - 但所有仓储的 `UpdateAsync` / `SaveAsync` 都先在当前新 `DbContext` 里执行 `FindAsync(item.Id)` 读取**数据库最新行与最新的 `xmin`**，再用 `CurrentValues.SetValues(item)` 覆盖标量后保存（注释甚至写着“才是真正的后写覆盖先写”）。这使 `xmin` 乐观锁在业务路径上**彻底失效**，多窗口并发修改会静默相互覆盖；若另一窗口已删除该行（`existing is null`），还会走 `Add(item)` 尝试重新插回已删除主键。
  - `ConcurrencyTests` 因为绕开仓储直接用裸 `HeliumDbContext` 测试，未能测出此问题。

### 6. 环境变量密码被反向写死进 `config.json` 明文

- 位置：[AppConfig.cs:501-512](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Application/Configuration/AppConfig.cs#L501-L512)。
- `ConfigService.GetStorageSettings()` 直接修改 `Current.Storage` 引用：
  ```csharp
  var storage = Current.Storage ?? new StorageSettings();
  var envPassword = Environment.GetEnvironmentVariable("HELIUM_DB_PASSWORD");
  if (!string.IsNullOrEmpty(envPassword))
  {
      storage.Password = envPassword;
  }
  return storage;
  ```
- 若用户通过 `HELIUM_DB_PASSWORD` 传入敏感密码，随后在界面改动任意设置或退出触发 `Save()`，**环境变量中的密码会被持久化明文写入 `config.json`**，与 `StorageSettings` 注释中“避免把生产密码写进配置文件”的设计目标直接冲突。

### 7. `LanPeerTransport` 网络协议与多线程缺陷

- 位置：[LanPeerTransport.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/LanPeerTransport.cs)、[PeerMessage.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Networking/PeerMessage.cs)。
- **具体问题**：
  1. **`Client.DualMode = true` 潜在异常**（第 381 行）：`new TcpClient()` 无参构造创建的是 IPv4 套接字（`AddressFamily.InterNetwork`），对 IPv4 socket 设置 `DualMode = true` 在 Windows / .NET 上通常无效或抛出 `SocketException`/`NotSupportedException`（需用 `new TcpClient(AddressFamily.InterNetworkV6)` 才支持双栈）。
  2. **消息长度上限防护形同虚设**（第 548、1297 行）：`PeerMessageCodec.MaxLineBytes = 64 * 1024` 在字符串已经读入内存之后才校验；底层 `StreamReader.ReadLineAsync()` 无长度上限，恶意对端不发 `\n` 仍可将内存耗尽。
  3. **`Welcome` 协议未使用，三方及以上加入时成员视图残缺**（第 616-636 行）：`PeerMessageKinds.Welcome` 在协议里定义为“附带当前成员名单”，但 `LanPeerTransport` 从未发送或处理它。已有房主 + 客户端 A 时，新加入的客户端 B 只能收到房主的 `Hello` 与地址表 `Peers`，收不到 A 的 `Presence` 与当前专注状态。
  4. **房间码被拒后误报成员下线且吞掉拒绝原因**（第 595-614、722 行）：`Join` 在校验 `RoomCode` 前就赋值 `session.PeerId`，随后拒绝并关闭连接时，`DropSessionAsync` 会触发 `PresenceChanged(IsOnline=false)`；客户端收到带 `"房间码不对"` 的 `Leave` 消息后直接关闭，未把原因通知业务层。
  5. **断线后未广播更新地址表**（第 809-813 行）：`DropSessionAsync` 注释写明“成员表变了：房主要重新推地址表”，但实际只触发了 `PeersChanged` 本地事件，未调用 `BroadcastPeerListAsync`。
  6. **构造期固化昵称与清理不彻底**：`_displayName` 在 DI 单例构造时写死，设置页改昵称后联机广播仍是旧名字；`StopAsync` 未等待 `_heartbeatLoop`，未释放 `_cts`，也未重置 `_isHost` / `_roomCode` / `_roundTripMs`。

### 8. 数据备份还原存在外键丢失与 Npgsql 时区类型崩溃风险

- 位置：[DataBackupService.cs:401-524](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/DataBackupService.cs#L401-L524)、[StudyRoomMessageConfiguration.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/Persistence/Configurations/StudyRoomMessageConfiguration.cs)。
- **具体问题**：
  1. **合并导入误断关联外键**：`MergeInto` 第 447 行检查 `if (row.TodoId is { } todoId && !todoIds.Contains(todoId)) row.TodoId = null;`，其中 `todoIds` 是**合并前**数据库里已有的 Id 集合，导致备份中**新增的待办**与其关联的 `FocusSession` 在合并导入时被强行清空 `TodoId`。
  2. **合并导入未映射新建 `StudyRoom` 的新 Id**：第 482 行新增房间后未更新 `roomIdMap`，后续成员和消息的 `StudyRoomId` 映射可能指向错误或跳过。
  3. **`DateTimeKind.Utc` 写入 `timestamp without time zone` 风险**：备份 JSONL 反序列化出的带时区偏移时间如果变成 `DateTimeKind.Utc`，直接写入 Npgsql 配置的 `timestamp without time zone` 列会抛出 `InvalidCastException`。
  4. **`StudyRoomMessages` 缺少外键级联删除配置**：[StudyRoomMessageConfiguration.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/Persistence/Configurations/StudyRoomMessageConfiguration.cs) 只有复合索引，未像 `StudyRoomMember` 那样在 `StudyRoomConfiguration` 中配置指向 `StudyRooms` 的级联外键，删除房间会留下孤儿消息记录。

### 9. 领域算法缺陷：跨午夜提醒漏报、空闲推荐无视待办与专注

1. **跨天提前提醒漏报**（[ReminderPlanner.cs:51-70](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Services/ReminderPlanner.cs#L51-L70)）：
   - 对日程只检查 `today = DateOnly.FromDateTime(now)` 当天是否发生。若明天 `00:10` 有一条提前 `30` 分钟提醒的日程（应在今天 `23:40` 提醒），今晚永远不会触发。
   - 同样未校验 `lead < 0` 的异常输入。
2. **`FindFreeSlots` 与 `DetectDeadlineConflicts` 漏算待办和专注块**（[DayTimelineBuilder.cs:431](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Services/DayTimelineBuilder.cs#L431)、[DayTimelineBuilder.cs:502](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Domain/Services/DayTimelineBuilder.cs#L502)）：
   - `FindFreeSlots` 只过滤 `x.Kind == TimelineEntryKind.Schedule`，把已安排时间的待办（`PlannedTodo`）和已预订/正在进行的专注（`FocusReservation`/`RunningFocus`）当成“空闲时段”推荐；`DetectDeadlineConflicts` 也同样只检查 `Schedule`。
3. **跨午夜待办与日程第二天消失**：`CollectFocusSessions` 正确处理了跨午夜切割到次日，但 `CollectTodos`（第 135 行）和 `CollectSchedules`（第 106 行）只看开始日期等于当天，跨过 `24:00` 的部分直接被截断丢弃。

### 10. 启动数据库自愈与后台资源管理隐患

1. **启动自检顺序颠倒 + `TryOpen` 语义缺陷**（[App.axaml.cs:100-102](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/App.axaml.cs#L100-L102)、[App.axaml.cs:704,772-792](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/App.axaml.cs#L704)）：
   - `TryRepairLocalStorage` 排在 `EnsureLocalDatabase`（拉起便携版 PostgreSQL）之前执行，若便携数据库尚未启动，修复逻辑必然无法生效。
   - `TryOpen` 在遇到非 `PostgresException`（如超时或连接异常）时也返回 `null`，而 `TryRepairLocalStorage` 以 `is not null` 判断失败，极端情况下会把错误判断为 `postgres` 免密登录成功并改写配置。
2. **异步与内存/线程资源泄漏**：
   - **跨线程/并发竞态**：4 个页面 ViewModel（`Dashboard` / `Schedule` / `Todo` / `Focus`）都写了 `_state.DataChanged += async (_, _) => await RefreshAsync();`，不仅 `async void` 无 `try/catch`，且多次连续触发时 `RefreshAsync` 没有防重入锁，`Clear()`/`Add()` 穿插 `await` 会导致列表重复或异常。
   - **壁纸位图泄漏与滑动条竞态**：[WallpaperDecoder.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/WallpaperDecoder.cs) 与 [MainWindow.axaml.cs:153-211](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/MainWindow.axaml.cs#L153-L211) 每次重建壁纸或 `RenderTargetBitmap` 时，均未 `Dispose()` 旧的 `Bitmap`/`RenderTargetBitmap`；且模糊滑块 `OnWallpaperBlurRadiusChanged` 无防抖也无取消令牌，快速拖动会并发跑多个 `Task.Run` 解码并乱序覆盖结果。
   - **托盘与单实例线程退出瑕疵**：[TrayService.cs:132](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/TrayService.cs#L132) 发 `WM_NULL` 无法退出 `GetMessageW` 消息循环（应销毁窗口发 `WM_QUIT`），且 `ShowBalloon` 与 `Dispose` 无锁并发访问 `_window`/`_icon`；[SingleInstanceGuard.cs:102](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/SingleInstanceGuard.cs#L102) 先 `_showEvent.Dispose()` 再让后台线程在未包裹 `try/catch` 的 `WaitOne(500)` 上抛 `ObjectDisposedException`。
   - **应用退出未释放 `ServiceProvider`**：`App` 退出时不释放 `Services`，导致 `LanPeerTransport` 套接字、EF 连接池等只能等进程结束强制回收。

---

## 四、P2 中等缺陷（深色模式、界面显示、交互绑定与代码异味）

### 11. 深色模式时间轴严重穿帮：白色标签底板 + 不可见网格 + 低对比度文本

- 位置：[DesignTokens.axaml:208-230](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Styles/DesignTokens.axaml#L208-L230)、[TimelineGrid.cs:212-245](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Controls/TimelineGrid.cs#L212-L245)、[TimelineEntryViewModel.cs:123-161](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/TimelineEntryViewModel.cs#L123-L161)。
- **具体现象**：
  1. `TimelineSurfaceBrush` 固定为 `#FFFFFF`，`TimelineGrid.DrawHourLabels` 每次在时间刻度文字背后画一块不透明纯白矩形——在深色模式 `#1C1C1C` 卡片上会排出一列**刺眼的白底黑块**，开启半透明玻璃卡片后同样破坏透出效果。
  2. `TimelineGridBrush`、`TimelineAxisBrush`、`TimelineHalfHourBrush` 均固定为 `#000000`（3.5%–30% 透明度），在深色背景上几乎不可见。
  3. `TimelineEntryViewModel.ForegroundBrush` 只按优先级取色，`PlannedTodo` / `FocusReservation` / `RunningFocus` 均回落到 `PriorityNormalTextBrush`（绑定 `AccentSoftText`）。而深色模式下 `ThemeService.ApplyDerivedAccentTokens` 把 `AccentSoftText` 设为提亮 62% 的浅色，同时 `TodoEntryBrush`（`#E9E1F6`）和 `FocusEntryBrush`（`#FFF1CC`）却仍是固定浅粉/浅黄色，导致**浅字压浅底**几乎看不清。
  4. `ThemeService.ApplyAccentColor`（第 106 行）在深色模式下对传入颜色再做一次 `Lighten(color, 0.35)`，而 `WallpaperAccentExtractor` 已经把深色安全区提亮到 `0.58–0.74`，双重提亮导致壁纸取色发白失真；此外 [WallpaperDecoder.cs:171,214](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/WallpaperDecoder.cs#L171) 接收了 `ThemeKind kind` 参数却**完全未传给 `WallpaperAccentExtractor.Extract`**，始终按浅色主题安全区取色。

### 12. 界面控件、绑定与文案瑕疵

1. **设置页重启遮罩位置错误**：[SettingsView.axaml:676](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L676) 的 `IsRestartPromptVisible` 遮罩放在 `<Grid RowDefinitions="Auto,*">` 中却**未标注 `Grid.Row="1"` 或 `Grid.RowSpan="2"`**，运行时只会盖住第 0 行的 40px 标题区（`--restart-prompt-check` 未检查外层遮罩覆盖范围所以没拦住）。
2. **已专注时长误显示 `00:00`**：[TodoView.axaml:255](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/TodoView.axaml#L255) 对非空值类型 `TimeSpan` 使用 `ObjectConverters.IsNotNull`（永远为 `true`），[DashboardView.axaml:343](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/DashboardView.axaml#L343) 甚至连判断都没有，所有未专注过的待办全都显示 `已专注 00:00`。
3. **自习室成员头像溢出**：[StudyRoomView.axaml:232-236](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/StudyRoomView.axaml#L232-L236) 注释写“用姓名首字当头像”，实际把完整 `DisplayName` 绑进 34×34 圆形里，长昵称直接被裁切或挤乱。
4. **卡片内容内缩规范未在全部页面落地**：`AGENTS.md` 要求 `Border.card` 用 `Padding="8"` + 内层 `CornerRadius="RadiusCard" ClipToBounds="True"`，目前仅 `SettingsView.axaml` 照做，`TodoView.axaml`（第 76 行）和 `ScheduleView.axaml`（第 64 行）仍用 `Padding="0"`。
5. **待办勾选框双向绑定 + 命令重复修改**：[TodoView.axaml:205](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/TodoView.axaml#L205) 和 [DashboardView.axaml:331](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/DashboardView.axaml#L331) 同时使用双向 `IsChecked="{Binding IsCompleted}"` 与 `Command="{Binding ToggleCommand}"`，若写库失败，内存模型已被 UI 改脏。
6. **`SettingsViewModel.ResetToDefault` 不完整**：[SettingsViewModel.cs:986-1040](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/SettingsViewModel.cs#L986-L1040) 未复位壁纸相关属性、未同步 `CustomAccent` 调色板、且在改 `ColorScheme` 等字段之前就先调用了一次 `_configService.Save()`。
7. **`SaveDatabaseAndRestart` 调试分支漏掉显示提示**：[SettingsViewModel.cs:323-325](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/SettingsViewModel.cs#L323-L325) 设置了 `NoticeText` 却忘了设置 `IsNoticeVisible = true`。
8. **界面存在非正式口语 / 颜文字文案**：
   - [StudyRoomViewModel.cs:277](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/StudyRoomViewModel.cs#L277)：`"连不上啦( ; ω ; )，前往设置-自习室将局域网联机打开捏"`
   - [TodoViewModel.cs:417](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/TodoViewModel.cs#L417)：`"还没有待办，添加一个-_-"`
   - [TodoView.axaml:131](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/TodoView.axaml#L131)：`ToolTip.Tip="tip.可以选择侧边的类型捏"`
   - [SettingsViewModel.cs:458,682,1164,1178](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/ViewModels/SettingsViewModel.cs#L458)：`"强调色可自定义了捏"`、`"神奇IP"`、`"导入不了一点"`、`"读取不了一点"`
   - [SettingsView.axaml:528,537](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Views/SettingsView.axaml#L528)：`"正在重写插件逻辑.ing"`、`"Helium Todo 日程！ 专注！ 自动化！"`

---

## 五、P3 工程化、构建、门禁与文档一致性问题

### 13. 程序集改名后未同步校验器、探针脚本与 IDE 配置

提交 `bd67773` 将 `HeliumTodo.Desktop.csproj` 的 `<AssemblyName>` 从 `HeliumTodo.Desktop` 改为 `HeliumTodo`（生成 `HeliumTodo.dll` / `HeliumTodo.exe`），但至少 **16 处**引用未更新：
- [HeliumTodo.Verification/Program.cs:2507](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Verification/Program.cs#L2507) 仍写 `"HeliumTodo.Desktop.dll"`，导致 `--copy-check` 完全跳过 Desktop 程序集而误报缺 **398/680** 条文案。
- 14 个真机探针脚本（`tools/probe-defaults.ps1`、`probe-dwm-attrs.ps1`、`probe-dwm-frame.ps1`、`probe-intro.ps1`、`probe-lifecycle.ps1`、`probe-maximize-anim.ps1`、`probe-maximize.ps1`、`probe-memory.ps1`、`probe-minimize-restore.ps1`、`probe-native-anim.ps1`、`probe-rail-anim.ps1`、`probe-render-backend.ps1`、`probe-single-instance.ps1`、`probe-window-style.ps1`）及 [.vscode/launch.json:9](file:///D:/代码/dsh%20project/Helium%20todo%20demo/.vscode/launch.json#L9) 仍指向 `HeliumTodo.Desktop.exe`。

### 14. 架构规范未闭环、SPDX 头错位、SQLite/动图残留

1. **依赖检查只查了 `Domain`**：[ArchitectureTests.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Tests/ArchitectureTests.cs) 没有检查 `Application` 不引用 EF Core / Npgsql / Avalonia，也没有检查 `Infrastructure` 不引用 `Desktop`。
2. **DI 视图注入破坏规范**：虽然 `DEVELOPMENT_SPEC.md` §4.1 禁止服务定位器，且 `App.axaml.cs` 的注释仍写“ViewModel 按需构造注入”，但 6 个页面 ViewModel 实际全部仍写着 `public XxxViewModel(IServiceProvider services)` + `services.GetService(...)!`；部分文件头注释也仍保留“SQLite / 动图 / MP4 / Core/Data/App”过时描述（如 [AppConfig.cs:195](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Application/Configuration/AppConfig.cs#L195) 的 `DatabasePath` 与 `ResolveDatabasePath`、[WallpaperService.cs](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/WallpaperService.cs) 的大量动图播放逻辑）。
3. **跟踪行为配置与注释相反**：[DataServiceCollectionExtensions.cs:46-47](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Infrastructure/DataServiceCollectionExtensions.cs#L46-L47) 注释说“关掉跟踪查询省内存”，代码却写了 `QueryTrackingBehavior.TrackAll`。
4. **SPDX 版权头错位**：[WindowsToastNotifier.cs:1-3](file:///D:/代码/dsh%20project/Helium%20todo%20demo/HeliumTodo.Desktop/Services/WindowsToastNotifier.cs#L1-L3) 把 `using HeliumTodo.Application.Abstractions;` 写在了 SPDX 头上面。
5. **文档与实现严重脱节**：`DEVELOPMENT_SPEC.md` 仍以“0.3.5-alpha 为现状、目标改 Material.Avalonia 3.21.0、只写规格不实施”为核心口径；`ARCHITECTURE.md` 行数/文件数/部分类图还停留在旧版；`UI_TEXT_MAP.md` 与当前源码不同步。
6. **工作区遗留大量历史残余目录与临时物**：
   - 旧工程空目录残留 `bin/`/`obj/`：`HeliumTodo.Core/`、`HeliumTodo.Data/`、`HeliumTodo.RenderCheck/`；
   - 未清理的临时/历史数据：`Data/helium.db`（旧 SQLite 库及 backups）、`.tmp-build/`、`.tmp-publish/`、`output/render/`。
   - `tools/gen_ui_text_map.py` 的 `SKIP_DIRS` 未排除 `.tmp-build` / `.tmp-publish` / `dist` / `.idea` 等目录，且将 `HeliumTodo.Application` 归类到了“Core / Data 层”。

---

## 六、修复优先级建议

| 优先级 | 建议动作 |
| --- | --- |
| **1. 立即止血** | ① 修补 `HeliumTodo.Verification/Program.cs:2507` 及 `tools/probe-*.ps1` 中的 `HeliumTodo.dll`/`HeliumTodo.exe` 路径；② 给 `StudyRoomViewModel` / `TodoViewModel` / `ScheduleViewModel` / `DashboardViewModel` 的数据库操作统一补齐 `try/catch` 与壳层提示；③ 把 `FocusView.axaml` 提示条改为浮层 `NoticeBar`（修复 `--layout-check`）。 |
| **2. 核心功能修复** | ① 修复 `FocusTimerService.Tick` 在 `Break` 阶段不计时的问题，分离或协调自习室与专注页的计时器及入库逻辑；② 打通 `StudyRoomViewModel` ↔ `StudyRoomService` ↔ `LanPeerTransport`（建房调用 `StartAsync`、连接后同步 `CurrentRoom`、落库聊天、支持 `Welcome` 成员快照）。 |
| **3. 数据与并发可靠性** | ① 修复 `GetStorageSettings()` 避免把环境变量密码写回 `config.json`；② 让客户端持有的修改走真实 `xmin`（或显式传入原 `xmin`）而非先 `FindAsync` 覆盖，恢复乐观并发检验；③ 修复 `DataBackupService.MergeInto` 的外键集合与 `DateTimeKind` 处理。 |
| **4. 体验与门禁收尾** | ① 把 `DesignTokens.axaml` 时间轴/条目颜色迁入 `ThemeDictionaries`，解决深色模式白块与对比度问题；② 决定“专注守护 / 长休息 / 超载阈值 / 显示已完成”是真实实现还是从设置页下线；③ 清理 `Data/HeliumTodo.Core/Data/RenderCheck` 残余，统一专业文案并重跑全套门禁。 |
