# Helium Todo · UML 总览

> 反映**当前代码实际状态**（2026-12-15 核对，版本 0.5.2.2-alpha）：
> `TodoViewModel` 切片已迁到 Application UseCase，其余五个页面 VM 仍是 `IServiceProvider` + 具体仓储直连。
> 依赖规则见 `AGENTS.md`，新架构目标见 `NEW_ARCHITECTURE_FILE_STRUCTURE.md`，历史架构见 `ARCHITECTURE.md`。

图例：实线/普通箭头 = 符合依赖方向；`⚠` = 现存但待切断的直连；`✅` = 已迁移；`○` = 端口还是空壳。

---

## 1. 分层依赖总览

```mermaid
flowchart TB
    subgraph D["HeliumTodo.Desktop · 唯一组合根"]
        direction TB
        App["App.axaml.cs<br/>BuildServiceProvider()"]
        VM["ViewModels<br/>ShellViewModel<br/>TodoViewModel ✅<br/>Focus / Schedule / Dashboard / StudyRoom / Settings ⚠"]
        UIS["Services<br/>TimerCoordinator · ThemeService<br/>WallpaperService · TrayService · ReminderService"]
        AppState["AppState<br/>跨页事件 AppDataType"]
        VM --> AppState
        UIS --> VM
    end

    subgraph A["HeliumTodo.Application"]
        direction TB
        UC["Feature.Todos<br/>ListTodoUseCase · SaveTodoUseCase<br/>ToggleTodoUseCase · DeleteTodoUseCase"]
        Port["Abstractions.Repository<br/>ITodoRepository ✅<br/>IFocusRepository ○ 空接口<br/>IScheduleRepository ○ 未建<br/>IStudyRoomRepository ○ 未建"]
        Dto["Dto<br/>TodoListSnapshot"]
        ASvc["Services · StudyRoomService<br/>Configuration · ConfigService<br/>Networking · IPeerTransport<br/>Ipc · IIpcChannel<br/>Plugins · IHeliumPlugin"]
        Res["Contracts · Result / Result&lt;T&gt;"]
        UC --> Port
        UC --> Dto
        UC --> Res
        ASvc --> Res
    end

    subgraph Dom["HeliumTodo.Domain"]
        direction TB
        M["Models<br/>TodoItem · FocusSession · ScheduleItem<br/>StudyRoom(+Member,Message) · ReminderItem"]
        S["Services<br/>FocusTimerService · DayTimelineBuilder<br/>ReminderPlanner · RecurrenceExpander"]
        P["Policies · NoticePolicy"]
        S --> M
    end

    subgraph I["HeliumTodo.Infrastructure"]
        direction TB
        R["Repositories<br/>TodoRepository → ITodoRepository ✅<br/>FocusRepository / ScheduleRepository / StudyRoomRepository ⚠ 未挂接口"]
        Per["Persistence<br/>HeliumDbContext · HeliumDbContextFactory<br/>LocalPostgresRuntime · StorageDiscovery · ConcurrencyGuard"]
        IS["DataBackupService · BackupPackageReader/Writer<br/>LanPeerTransport / LocalOnlyPeerTransport<br/>PeerMessageCodec · SystemClock"]
        R --> Per
    end

    App --> VM
    App --> UIS
    App --> A
    App --> I

    VM --> UC
    VM --> ASvc
    VM --> Res
    ASvc --> S
    VM -. "⚠ 直连实现类（未迁五页）" .-> R
    UC --> Dom
    R --> Dom
    R -. "实现端口" .-> Port
    IS -. "实现 IPeerTransport" .-> ASvc
    IS --> Dom
```

---

## 2. 核心类图

```mermaid
classDiagram
    direction TB

    namespace Domain {
        class TodoItem {
            +int Id
            +string Title
            +Priority Priority
            +bool IsCompleted
            +DateTime? DueAt
            +TimeSpan EstimatedDuration
            +TimeSpan FocusedDuration
            +Validate(out error) bool
        }
        class FocusSession {
            +int Id
            +int? TodoId
            +TimeSpan PlannedDuration
            +TimeSpan ActualDuration
            +FocusSessionStatus Status
        }
        class ScheduleItem
        class StudyRoom {
            +int Id
            +string Code
            +string Name
        }
        class FocusTimerService {
            +FocusPhase Phase
            +TimeSpan PlannedDuration
            +TimeSpan Elapsed
            +TimeSpan Remaining
            +double Progress
            +TimeSpan ShortBreakDuration
            +TimeSpan LongBreakDuration
            +int CyclesBeforeLongBreak
            +int CompletedCyclesInRound
            +event StateChanged
            +event FocusCompleted
            +event BreakCompleted
            +Start(plannedDuration, title, todoId, carryElapsed)
            +Pause()
            +Resume()
            +Tick(delta)
            +StartBreak(breakDuration)
            +SkipBreak()
            +Abandon()
        }
        class FocusPhase {
            <<enumeration>>
            Idle
            Focusing
            Break
            Paused
        }
        class DayTimelineBuilder
        class ReminderPlanner
        class RecurrenceExpander
    }

    namespace Application {
        class ITodoRepository {
            <<interface>>
            +GetAllAsync(includeCompleted, ct)
            +GetActiveAsync(ct)
            +GetForDateAsync(date, ct)
            +GetByIdAsync(id, ct)
            +AddAsync(item, ct)
            +UpdateAsync(item, ct)
            +ToggleCompletedAsync(id, ct)
            +DeleteAsync(id, ct)
            +AddFocusedTimeAsync(todoId, duration, ct)
            +GetStatsAsync(ct)
        }
        class IFocusRepository {
            <<interface>>
        }
        class TodoListSnapshot {
            <<record>>
            +All
            +Total
            +Active
            +CompleteToday
            +Completed
            +Create(all, today)$
        }
        class ListTodoUseCase
        class SaveTodoUseCase
        class ToggleTodoUseCase
        class DeleteTodoUseCase
        class StudyRoomService {
            +StudyRoom? CurrentRoom
            +bool IsOnlineModeAvailable
            +bool SupportsNetworking
        }
        class ConfigService
        class IPeerTransport {
            <<interface>>
        }
        class IIpcChannel {
            <<interface>>
        }
        class INotificationService {
            <<interface>>
        }
        class IHeliumPlugin {
            <<interface>>
        }
        class Result
        class ResultT {
            <<struct>>
            +bool IsSuccess
            +T? Value
            +string? Error
            +Ok(value)$
            +Fail(error)$
        }
    }

    namespace Infrastructure {
        class TodoRepository
        class FocusRepository
        class ScheduleRepository
        class StudyRoomRepository
        class DataBackupService
        class LanPeerTransport
        class LocalOnlyPeerTransport
        class SystemClock
        class DatabaseInitializer
        class HeliumDbContext
        class HeliumDbContextFactory
        class LocalPostgresRuntime
        class StorageDiscovery
        class DataServiceCollectionExtensions {
            <<static>>
            +AddHeliumData(services, connectionString, enableSensitiveLogging)
        }
        class PeerMessageCodec
    }

    namespace Desktop {
        class App {
            <<composition root>>
            +BuildServiceProvider(configService, themeRegistry)
            +InitializeDatabase()
        }
        class ShellViewModel {
            +MenuItems
            +ShowAlert(message, detail)
        }
        class ViewModelBase {
            <<abstract>>
            #bool IsBusy
            +OnNavigatedToAsync() Task
        }
        class TodoViewModel
        class FocusViewModel
        class ScheduleViewModel
        class DashboardViewModel
        class StudyRoomViewModel
        class SettingsViewModel
        class AppState {
            +AppConfig Config
            +DateOnly SelectedDate
            +FocusTimerService FocusTimer
            +event DataChanged
            +NotifyChanged(type)
        }
        class TimerCoordinator {
            +Start(FocusTimerService timer)
            +Stop()
            +event Tick
        }
        class ThemeService
        class WallpaperService
        class TrayService
        class ReminderService
        class WindowsToastNotifier
        class AvaloniaFolderLauncher
    }

    %% 继承 / 实现
    TodoViewModel --|> ViewModelBase
    FocusViewModel --|> ViewModelBase
    ScheduleViewModel --|> ViewModelBase
    DashboardViewModel --|> ViewModelBase
    StudyRoomViewModel --|> ViewModelBase
    SettingsViewModel --|> ViewModelBase
    ShellViewModel --|> ViewModelBase

    TodoRepository ..|> ITodoRepository
    LanPeerTransport ..|> IPeerTransport
    LocalOnlyPeerTransport ..|> IPeerTransport
    WindowsToastNotifier ..|> INotificationService

    %% 组合根
    App ..> ShellViewModel : 解析
    App ..> DataServiceCollectionExtensions : AddHeliumData + 端口/用例注册
    App ..> HeliumDbContextFactory
    App ..> DatabaseInitializer

    %% 已迁移：Desktop → Application
    ShellViewModel ..> TodoViewModel : GetRequiredService
    ShellViewModel ..> FocusViewModel : GetRequiredService
    ShellViewModel ..> ScheduleViewModel : GetRequiredService
    ShellViewModel ..> DashboardViewModel : GetRequiredService
    ShellViewModel ..> StudyRoomViewModel : GetRequiredService
    ShellViewModel ..> SettingsViewModel : GetRequiredService
    TodoViewModel ..> ListTodoUseCase
    TodoViewModel ..> SaveTodoUseCase
    TodoViewModel ..> ToggleTodoUseCase
    TodoViewModel ..> DeleteTodoUseCase
    TodoViewModel ..> TodoItem : 绑定集合
    TodoViewModel ..> AppState

    %% 未迁移：契约倒挂，待切
    FocusViewModel ..> FocusRepository : ⚠ 直连
    FocusViewModel ..> TodoRepository : ⚠ 直连
    FocusViewModel ..> FocusTimerService
    FocusViewModel ..> TimerCoordinator
    ScheduleViewModel ..> ScheduleRepository : ⚠ 直连
    DashboardViewModel ..> FocusRepository : ⚠ 直连
    DashboardViewModel ..> TodoRepository : ⚠ 直连
    StudyRoomViewModel ..> StudyRoomRepository : ⚠ 直连
    StudyRoomViewModel ..> StudyRoomService
    StudyRoomViewModel ..> FocusTimerService
    SettingsViewModel ..> ConfigService
    SettingsViewModel ..> ThemeService

    %% Application 内部
    ListTodoUseCase ..> ITodoRepository
    ListTodoUseCase ..> TodoListSnapshot
    SaveTodoUseCase ..> ITodoRepository
    ToggleTodoUseCase ..> ITodoRepository
    DeleteTodoUseCase ..> ITodoRepository
    StudyRoomService ..> IPeerTransport
    StudyRoomService ..> ConfigService
    StudyRoomService ..> StudyRoom : 持有 CurrentRoom

    %% Infrastructure → Domain
    TodoRepository ..> TodoItem
    FocusRepository ..> FocusSession
    ScheduleRepository ..> ScheduleItem
    StudyRoomRepository ..> StudyRoom
    DataBackupService ..> HeliumDbContext
    HeliumDbContext ..> HeliumDbContextFactory

    %% Domain 内部
    FocusTimerService ..> FocusPhase
    DayTimelineBuilder ..> ScheduleItem
    ReminderPlanner ..> TodoItem
```

---

## 3. 规则速记

| 规则 | 状态 |
| --- | --- |
| Domain 不依赖任何外部 | ✔（`FocusTimerService`、`DayTimelineBuilder` 等纯状态机） |
| Application 只依赖 Domain | ✔ `HeliumTodo.Application.csproj` 只引 Domain |
| Infrastructure 只面向 Application 契约 | ✔ 但 4 个端口里只有 `ITodoRepository` 写了成员 |
| Desktop 是唯一组合根 | ✔ `App.BuildServiceProvider` |
| Desktop 不直连 Infrastructure | ✘ 5 个 VM 仍 `IServiceProvider` + 具体仓储 |
| 页面 VM 设计为 Singleton | ✔ 6 个已注册，`ShellViewModel` 用 `GetRequiredService` |
| 跨仓储原子写 | ✘ 无 `IUnitOfWork`，`FocusViewModel` 双写 `AddAsync` + `AddFocusedTimeAsync` |
| 界面计时驱动 | `TimerCoordinator` 在 Desktop（250ms `DispatcherTimer`），`FocusTimerService` 在 Domain |

## 4. 待切断的 ⚠ 箭头（下一刀清单）

1. `IFocusRepository` 补成员 → `FocusRepository : IFocusRepository` → `FocusViewModel` 改注入 UseCase（`LoadFocusOverviewUseCase` / `SaveReservationUseCase` / `CancelReservationUseCase` / `StartSessionUseCase` / `CompleteSessionUseCase`）。
2. `IScheduleRepository` / `IStudyRoomRepository` 从文件头补成真接口 → 对应仓储挂接口 → `ScheduleViewModel` / `StudyRoomViewModel` / `DashboardViewModel` 去 `IServiceProvider`。
3. `SettingsViewModel` 去 `IServiceProvider`（只需 `ConfigService` / `ThemeService`）。
4. ~~加 `--test-arch` 架构守卫~~ ✅ 已加（`HeliumTodo.Verification\Program.cs`）：反射检查已迁移 VM 的构造参数、实例字段与属性，不许出现 `HeliumTodo.Infrastructure`；`migrated` 列表当前只有 `TodoViewModel`，切完一片加一片。
5. 修 `StudyRoomViewModel.StartRoomFocusAsync` 里 `_timerCoordinator.Start(_focusTimer); _timerCoordinator.Stop();` 连调导致自习室计时立刻停。

> 渲染提示：`namespace` 包裹需要 Mermaid 10.7+。旧渲染器不认的话，删掉四个 `namespace X { ... }` 外壳即可；
> 类名本身不冲突（`Result` 写成 `ResultT` 是为了避开泛型语法）。
