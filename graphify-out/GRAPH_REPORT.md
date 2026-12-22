# Graph Report - квант-2а  (2026-12-22)

## Corpus Check
- 45 files · ~46,749 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 13 file(s) not represented in the graph (top: .exe 3, .cmd 3, .zip 3)

## Summary
- 617 nodes · 1981 edges · 26 communities (12 shown, 14 thin omitted)
- Extraction: 87% EXTRACTED · 13% INFERRED · 0% AMBIGUOUS · INFERRED: 253 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `fc9cd74a`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- EditorSession
- system
- ParadoxCopy
- EditorSession
- DemoWindow.CheckWorkflow
- read_copy.py
- TableIndicator
- MeasurementGrid.GetClipboardContent
- Что собрать на компьютере КВАНТ-2А
- Проверка формата FreeMeasures
- Совместный запуск КВАНТ-2А и KvantMirror
- Offline
- Как КВАНТ-2А открывает дежурную таблицу
- ExportTable
- Measurement
- DemoWindow.BuildJournal
- DemoWindow.SelectedIds

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 166 edges
2. `Measurement` - 52 edges
3. `KvantBridge` - 42 edges
4. `DemoTableFile` - 31 edges
5. `EditorSession` - 27 edges
6. `BdeSource` - 23 edges
7. `KvantLaunch` - 19 edges
8. `ExportTable` - 19 edges
9. `ImportPreview` - 18 edges
10. `ExportMap` - 17 edges

## Surprising Connections (you probably didn't know these)
- `Ядро редактора` --references--> `Measurement`  [INFERRED]
  README.md → EditorCore/Measurement.cs
- `Ядро редактора` --references--> `EditorSession`  [INFERRED]
  README.md → EditorCore/EditorSession.cs
- `DemoWindow` --references--> `ExportMap`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/ExportTable.cs
- `DemoWindow` --defines--> `EditingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalEdit.cs
- `DemoWindow` --defines--> `OutputMode`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalOutput.cs

## Import Cycles
- None detected.

## Communities (26 total, 14 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.08
Nodes (7): DemoWindow, IsDirty, WatchFile, EditingJournal, OutputMode, FirstJournalColumn, ClientPath

### Community 1 - "IntPtr"
Cohesion: 0.06
Nodes (7): BdeSource, KvantBridge, Visitor, KvantLaunch, Visitor, KvantBridge, MakeFixtures

### Community 2 - "EditorSession"
Cohesion: 0.08
Nodes (9): DemoTableFile, Session, SourceChanged, SourceRows, SmokeCheck, Program, SeriesReader, Count (+1 more)

### Community 5 - "EditorSession"
Cohesion: 0.08
Nodes (27): Автоматические серии 0.17, Где смотреть код, Дежурная таблица 0.15, Как продолжить работу над KvantMirror, Новое в 0.16, Сборка и следующая проверка, Состояние на 22 декабря 2026 года, AuditEntry (+19 more)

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

### Community 17 - "ExportTable"
Cohesion: 0.09
Nodes (5): ExcelExport, ExcelSelection, ExportLine, ExportTable, ImportPreview

### Community 20 - "Measurement"
Cohesion: 0.11
Nodes (7): Measurement, Element, Id, Name, Timestamp, JournalMath, MirrorSource

### Community 21 - "DemoWindow.BuildJournal"
Cohesion: 0.16
Nodes (3): EditPrompt, Reason, Value

## Knowledge Gaps
- **26 isolated node(s):** `Count`, `Measurements`, `IsDirty`, `WatchFile`, `EditingJournal` (+21 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 104 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **14 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `EditorSession`, `system`, `DemoWindow.CheckWorkflow`, `TableIndicator`, `ExportTable`, `DataGridViewRow`, `DemoWindow.DemoWindow`, `Measurement`, `DemoWindow.BuildJournal`, `DemoWindow.LoadDetails`, `DemoWindow.SelectedIds`, `DemoWindow.HistoryRows`, `ExportMap.WriteLayout`?**
  _High betweenness centrality (0.383) - this node is a cross-community bridge._
- **Are the 6 inferred relationships involving `Measurement` (e.g. with `Program.Example()` and `DemoWindow.CheckJournalOutput()`) actually correct?**
  _`Measurement` has 6 INFERRED edges - model-reasoned connections that need verification._
- **What connects `Count`, `Measurements`, `IsDirty` to the rest of the system?**
  _26 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.07765151515151515 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement` to `DemoWindow`, `EditorSession`, `system`, `EditorSession`, `DemoWindow.CheckWorkflow`, `ExportTable`, `DataGridViewRow`, `DemoWindow.BuildJournal`, `DemoWindow.LoadDetails`, `DemoWindow.HistoryRows`?**
  _High betweenness centrality (0.109) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.05697151424287856 - nodes in this community are weakly interconnected._
- **Why does `EditorSession` connect `EditorSession` to `EditorSession`, `system`, `ExportTable`, `DataGridViewRow`, `Measurement`?**
  _High betweenness centrality (0.050) - this node is a cross-community bridge._