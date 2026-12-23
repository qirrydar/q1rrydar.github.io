# Graph Report - квант-2а  (2026-12-23)

## Corpus Check
- 46 files · ~48,787 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 13 file(s) not represented in the graph (top: .exe 3, .cmd 3, .zip 3)

## Summary
- 636 nodes · 2044 edges · 25 communities (14 shown, 11 thin omitted)
- Extraction: 88% EXTRACTED · 12% INFERRED · 0% AMBIGUOUS · INFERRED: 243 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `d462ec05`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- EditorSession
- system
- Measurement
- EditorSession
- read_copy.py
- TableIndicator
- KvantLaunch
- Что собрать на компьютере КВАНТ-2А
- Проверка формата FreeMeasures
- Совместный запуск КВАНТ-2А и KvantMirror
- Offline
- Как КВАНТ-2А открывает дежурную таблицу
- ExcelExport.Read
- Measurement
- DemoWindow.BuildJournal
- Как продолжить работу над KvantMirror
- ExportTable

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 167 edges
2. `KvantBridge` - 42 edges
3. `Measurement` - 40 edges
4. `DemoTableFile` - 31 edges
5. `EditorSession` - 27 edges
6. `ImportPreview` - 24 edges
7. `BdeSource` - 23 edges
8. `ImportMatch` - 20 edges
9. `KvantLaunch` - 19 edges
10. `ExportTable` - 16 edges

## Surprising Connections (you probably didn't know these)
- `Ядро редактора` --references--> `EditorSession`  [INFERRED]
  README.md → EditorCore/EditorSession.cs
- `Ядро редактора` --references--> `Measurement`  [INFERRED]
  README.md → EditorCore/Measurement.cs
- `DemoWindow` --defines--> `EditingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalEdit.cs
- `DemoWindow` --defines--> `OutputMode`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalOutput.cs
- `DemoWindow` --defines--> `FirstJournalColumn`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalWindow.cs

## Import Cycles
- None detected.

## Communities (25 total, 11 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.08
Nodes (7): DemoWindow, IsDirty, WatchFile, EditingJournal, OutputMode, FirstJournalColumn, ClientPath

### Community 1 - "IntPtr"
Cohesion: 0.07
Nodes (8): BdeSource, KvantBridge, Visitor, KvantBridge, SeriesReader, Count, Measurements, MakeFixtures

### Community 2 - "EditorSession"
Cohesion: 0.12
Nodes (6): DemoTableFile, Session, SourceChanged, SourceRows, Program, CheckDirect

### Community 4 - "Measurement"
Cohesion: 0.10
Nodes (5): ImportMatch, Choose, ImportPreview, MirrorSource, CompareFixture

### Community 5 - "EditorSession"
Cohesion: 0.13
Nodes (13): AuditEntry, Changes, Reason, UtcTime, EditorSession, Audit, CanUndo, ChangedCount (+5 more)

### Community 7 - "read_copy.py"
Cohesion: 0.20
Nodes (6): check(), decode(), number(), read_copy(), inspect_table(), main()

### Community 10 - "Что собрать на компьютере КВАНТ-2А"
Cohesion: 0.33
Nodes (5): Копия базы, Перед запуском, Проверка буфера обмена, Что записать для продолжения, Что собрать на компьютере КВАНТ-2А

### Community 11 - "Проверка формата FreeMeasures"
Cohesion: 0.50
Nodes (3): Границы проверки, Как получить CSV для зеркала, Проверка формата FreeMeasures

### Community 14 - "Offline"
Cohesion: 0.19
Nodes (7): Offline, Callback, WindowState, Dialog, Main, Splash, Waiting

### Community 15 - "Как КВАНТ-2А открывает дежурную таблицу"
Cohesion: 0.33
Nodes (5): Где находится таблица, Как КВАНТ-2А открывает дежурную таблицу, Почему открытый журнал не даёт доступ другому приложению, Что проверено в работающей копии, Что это означает для зеркала

### Community 20 - "Measurement"
Cohesion: 0.07
Nodes (7): Measurement, Element, Id, Name, Timestamp, MeasurementGrid, JournalMath

### Community 21 - "DemoWindow.BuildJournal"
Cohesion: 0.17
Nodes (3): EditPrompt, Reason, Value

### Community 22 - "Как продолжить работу над KvantMirror"
Cohesion: 0.11
Nodes (16): Автоматические серии 0.17, Где смотреть код, Дежурная таблица 0.15, Как продолжить работу над KvantMirror, Новое в 0.16, Сборка и следующая проверка, Сопоставление без ID в 0.18, Состояние на 23 декабря 2026 года (+8 more)

### Community 25 - "ExportTable"
Cohesion: 0.14
Nodes (5): ExcelSelection, ExportLine, ExportMap, ExportTable, CheckExcelDesktop

## Knowledge Gaps
- **26 isolated node(s):** `WatchFile`, `IsDirty`, `EditingJournal`, `OutputMode`, `FirstJournalColumn` (+21 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 106 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **11 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `EditorSession`, `system`, `Measurement`, `EditorSession`, `DemoWindow.CheckExcel`, `TableIndicator`, `KvantLaunch`, `ExcelExport.Read`, `DemoWindow.Run`, `DemoWindow.BuildJournal`, `Measurement`, `DemoWindow.BuildJournal`, `DemoWindow.CheckWorkflow`, `ExportTable`?**
  _High betweenness centrality (0.378) - this node is a cross-community bridge._
- **What connects `WatchFile`, `IsDirty`, `EditingJournal` to the rest of the system?**
  _26 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.07575757575757576 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement` to `DemoWindow`, `system`, `Measurement`, `EditorSession`, `DemoWindow.Run`, `DemoWindow.BuildJournal`, `Как продолжить работу над KvantMirror`?**
  _High betweenness centrality (0.088) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.06673267326732674 - nodes in this community are weakly interconnected._
- **Why does `Ядро редактора` connect `Как продолжить работу над KvantMirror` to `Measurement`, `EditorSession`?**
  _High betweenness centrality (0.051) - this node is a cross-community bridge._
- **Should `EditorSession` be split into smaller, more focused modules?**
  _Cohesion score 0.12435897435897436 - nodes in this community are weakly interconnected._