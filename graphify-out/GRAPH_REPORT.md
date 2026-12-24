# Graph Report - квант-2а  (2026-12-25)

## Corpus Check
- 50 files · ~53,514 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 13 file(s) not represented in the graph (top: .exe 3, .cmd 3, .zip 3)

## Summary
- 691 nodes · 2256 edges · 25 communities (13 shown, 12 thin omitted)
- Extraction: 88% EXTRACTED · 12% INFERRED · 0% AMBIGUOUS · INFERRED: 261 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `0b7dfd30`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- KvantLaunch
- system
- Measurement
- DemoTableFile
- Measurement.Get
- read_copy.py
- DemoWindow.ConfigureJournalGrid
- Measurement
- Что собрать на компьютере КВАНТ-2А
- Проверка формата FreeMeasures
- Совместный запуск КВАНТ-2А и KvantMirror
- TableIndicator
- Как КВАНТ-2А открывает дежурную таблицу
- ParadoxCopy
- DemoWindow.EditField
- Как продолжить работу над KvantMirror
- DemoWindow.CheckExcel

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 182 edges
2. `KvantBridge` - 58 edges
3. `KvantLaunch` - 33 edges
4. `Measurement` - 32 edges
5. `DemoTableFile` - 31 edges
6. `EditorSession` - 27 edges
7. `BdeSource` - 23 edges
8. `ImportPreview` - 21 edges
9. `ImportMatch` - 18 edges
10. `JournalLettering` - 16 edges

## Surprising Connections (you probably didn't know these)
- `Ядро редактора` --references--> `EditorSession`  [INFERRED]
  README.md → EditorCore/EditorSession.cs
- `Ядро редактора` --references--> `Measurement`  [INFERRED]
  README.md → EditorCore/Measurement.cs
- `DemoWindow` --references--> `JournalLettering`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/ClassicJournal.cs
- `DemoWindow` --defines--> `FetchingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/FetchKvant.cs
- `DemoWindow` --defines--> `EditingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalEdit.cs

## Import Cycles
- None detected.

## Communities (25 total, 12 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.08
Nodes (9): DemoWindow, IsDirty, WatchFile, FetchingJournal, EditingJournal, OutputMode, FirstJournalColumn, BoundClient (+1 more)

### Community 1 - "IntPtr"
Cohesion: 0.05
Nodes (7): BdeSource, JournalLettering, KvantBridge, KvantLaunch, Visitor, Visitor, MakeFixtures

### Community 2 - "KvantLaunch"
Cohesion: 0.07
Nodes (9): Program, LaunchSafety, Offline, Callback, WindowState, Dialog, Main, Splash (+1 more)

### Community 4 - "Measurement"
Cohesion: 0.09
Nodes (5): ImportMatch, Choose, ImportPreview, MirrorSource, CompareFixture

### Community 5 - "DemoTableFile"
Cohesion: 0.07
Nodes (21): DemoTableFile, Session, SourceChanged, SourceRows, AuditEntry, Changes, Reason, UtcTime (+13 more)

### Community 7 - "read_copy.py"
Cohesion: 0.20
Nodes (6): check(), decode(), number(), read_copy(), inspect_table(), main()

### Community 9 - "Measurement"
Cohesion: 0.11
Nodes (5): Measurement, Element, Id, Name, Timestamp

### Community 10 - "Что собрать на компьютере КВАНТ-2А"
Cohesion: 0.33
Nodes (5): Копия базы, Перед запуском, Проверка буфера обмена, Что записать для продолжения, Что собрать на компьютере КВАНТ-2А

### Community 11 - "Проверка формата FreeMeasures"
Cohesion: 0.50
Nodes (3): Границы проверки, Как получить CSV для зеркала, Проверка формата FreeMeasures

### Community 15 - "Как КВАНТ-2А открывает дежурную таблицу"
Cohesion: 0.33
Nodes (5): Где находится таблица, Как КВАНТ-2А открывает дежурную таблицу, Почему открытый журнал не даёт доступ другому приложению, Что проверено в работающей копии, Что это означает для зеркала

### Community 21 - "DemoWindow.EditField"
Cohesion: 0.14
Nodes (3): EditPrompt, Reason, Value

### Community 22 - "Как продолжить работу над KvantMirror"
Cohesion: 0.11
Nodes (16): Автоматические серии 0.17, Где смотреть код, Дежурная таблица 0.15, Как продолжить работу над KvantMirror, Новое в 0.16, Сборка и следующая проверка, Сопоставление без ID в 0.18, Состояние на 24 декабря 2026 года (+8 more)

### Community 25 - "DemoWindow.CheckExcel"
Cohesion: 0.07
Nodes (6): ExcelExport, ExcelSelection, ExportLine, ExportMap, ExportTable, CheckExcelDesktop

## Knowledge Gaps
- **28 isolated node(s):** `WatchFile`, `IsDirty`, `FetchingJournal`, `EditingJournal`, `OutputMode` (+23 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 112 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **12 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `KvantLaunch`, `system`, `Measurement`, `DemoTableFile`, `Measurement.Get`, `DemoWindow.ConfigureJournalGrid`, `Measurement`, `TableIndicator`, `DemoWindow.DemoWindow`, `DemoWindow.LoadDetails`, `DemoWindow.EditField`, `DemoWindow.CheckWorkflow`, `DemoWindow.CheckExcel`?**
  _High betweenness centrality (0.423) - this node is a cross-community bridge._
- **Are the 2 inferred relationships involving `DemoWindow` (e.g. with `KvantLaunch.WatchJournal()` and `CheckDirect.Main()`) actually correct?**
  _`DemoWindow` has 2 INFERRED edges - model-reasoned connections that need verification._
- **What connects `WatchFile`, `IsDirty`, `FetchingJournal` to the rest of the system?**
  _28 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.07816091954022988 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement` to `system`, `Measurement`, `DemoTableFile`, `Measurement.Get`, `Как продолжить работу над KvantMirror`?**
  _High betweenness centrality (0.071) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.051741293532338306 - nodes in this community are weakly interconnected._
- **Why does `KvantBridge` connect `IntPtr` to `DemoWindow.CheckExcel`, `system`, `DemoTableFile`?**
  _High betweenness centrality (0.068) - this node is a cross-community bridge._