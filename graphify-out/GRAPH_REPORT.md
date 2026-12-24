# Graph Report - квант-2а  (2026-12-24)

## Corpus Check
- 50 files · ~53,237 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 13 file(s) not represented in the graph (top: .exe 3, .cmd 3, .zip 3)

## Summary
- 687 nodes · 2235 edges · 26 communities (13 shown, 13 thin omitted)
- Extraction: 88% EXTRACTED · 12% INFERRED · 0% AMBIGUOUS · INFERRED: 261 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `980873d5`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- KvantLaunch
- system
- Measurement
- DemoTableFile
- read_copy.py
- DemoWindow.ConfigureJournalGrid
- Measurement.Get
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
1. `DemoWindow` - 180 edges
2. `KvantBridge` - 58 edges
3. `Measurement` - 32 edges
4. `DemoTableFile` - 31 edges
5. `KvantLaunch` - 28 edges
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

## Communities (26 total, 13 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.06
Nodes (9): DemoWindow, IsDirty, WatchFile, FetchingJournal, EditingJournal, OutputMode, FirstJournalColumn, BoundClient (+1 more)

### Community 1 - "IntPtr"
Cohesion: 0.06
Nodes (9): BdeSource, JournalLettering, KvantBridge, Visitor, SeriesReader, Count, Measurements, CompareFixture (+1 more)

### Community 2 - "KvantLaunch"
Cohesion: 0.06
Nodes (11): Program, KvantLaunch, Visitor, LaunchSafety, Offline, Callback, WindowState, Dialog (+3 more)

### Community 4 - "Measurement"
Cohesion: 0.12
Nodes (4): ImportMatch, Choose, ImportPreview, MirrorSource

### Community 5 - "DemoTableFile"
Cohesion: 0.07
Nodes (18): DemoTableFile, Session, SourceChanged, SourceRows, AuditEntry, Changes, Reason, UtcTime (+10 more)

### Community 7 - "read_copy.py"
Cohesion: 0.20
Nodes (6): check(), decode(), number(), read_copy(), inspect_table(), main()

### Community 9 - "Measurement.Get"
Cohesion: 0.15
Nodes (6): Measurement, Element, Id, Name, Timestamp, JournalMath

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
Cohesion: 0.15
Nodes (3): EditPrompt, Reason, Value

### Community 22 - "Как продолжить работу над KvantMirror"
Cohesion: 0.11
Nodes (16): Автоматические серии 0.17, Где смотреть код, Дежурная таблица 0.15, Как продолжить работу над KvantMirror, Новое в 0.16, Сборка и следующая проверка, Сопоставление без ID в 0.18, Состояние на 24 декабря 2026 года (+8 more)

### Community 25 - "DemoWindow.CheckExcel"
Cohesion: 0.08
Nodes (6): ExcelExport, ExcelSelection, ExportLine, ExportMap, ExportTable, CheckExcelDesktop

## Knowledge Gaps
- **28 isolated node(s):** `WatchFile`, `IsDirty`, `FetchingJournal`, `EditingJournal`, `OutputMode` (+23 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 112 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **13 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `KvantLaunch`, `system`, `Measurement`, `DemoTableFile`, `DemoWindow.ValidateReplicate`, `DemoWindow.ConfigureJournalGrid`, `Measurement.Get`, `TableIndicator`, `DemoWindow.DemoWindow`, `DemoWindow.LoadDetails`, `DemoWindow.EditField`, `DemoWindow.DisplayValue`, `DemoWindow.CheckExcel`, `DemoWindow.CheckExcel`?**
  _High betweenness centrality (0.420) - this node is a cross-community bridge._
- **Are the 2 inferred relationships involving `DemoWindow` (e.g. with `KvantLaunch.WatchJournal()` and `CheckDirect.Main()`) actually correct?**
  _`DemoWindow` has 2 INFERRED edges - model-reasoned connections that need verification._
- **What connects `WatchFile`, `IsDirty`, `FetchingJournal` to the rest of the system?**
  _28 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.06386554621848739 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement.Get` to `DemoWindow`, `system`, `Measurement`, `DemoTableFile`, `Как продолжить работу над KvantMirror`, `DemoWindow.DisplayValue`?**
  _High betweenness centrality (0.072) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.057399230878792194 - nodes in this community are weakly interconnected._
- **Why does `KvantBridge` connect `IntPtr` to `DemoWindow.CheckExcel`, `system`, `DemoTableFile`?**
  _High betweenness centrality (0.070) - this node is a cross-community bridge._