# Graph Report - квант-2а  (2026-12-22)

## Corpus Check
- 43 files · ~41,778 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: .exe 3, .cmd 3, .zip 3)

## Summary
- 581 nodes · 1805 edges · 26 communities (14 shown, 12 thin omitted)
- Extraction: 88% EXTRACTED · 12% INFERRED · 0% AMBIGUOUS · INFERRED: 208 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `62fc1b2f`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- EditorSession
- system
- ParadoxCopy
- КВАНТ-2А — исследование дежурной таблицы
- ExcelExport.Read
- read_copy.py
- TableIndicator
- DemoTableFile
- Что собрать на компьютере КВАНТ-2А
- Проверка формата FreeMeasures
- Совместный запуск КВАНТ-2А и KvantMirror
- Offline
- Как КВАНТ-2А открывает дежурную таблицу
- ExcelExport.Read
- MeasurementGrid.GetClipboardContent
- KvantLaunch
- Measurement
- DemoWindow.BuildJournal

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 154 edges
2. `Measurement` - 53 edges
3. `KvantBridge` - 42 edges
4. `DemoTableFile` - 31 edges
5. `EditorSession` - 27 edges
6. `BdeSource` - 23 edges
7. `ImportPreview` - 20 edges
8. `KvantLaunch` - 19 edges
9. `Kvant.Editor` - 17 edges
10. `RowChange` - 16 edges

## Surprising Connections (you probably didn't know these)
- `Ядро редактора` --references--> `EditorSession`  [INFERRED]
  README.md → EditorCore/EditorSession.cs
- `Ядро редактора` --references--> `Measurement`  [INFERRED]
  README.md → EditorCore/Measurement.cs
- `ImportPreview` --references--> `Measurement`  [EXTRACTED]
  EditorMirror/ImportPreview.cs → EditorCore/Measurement.cs
- `DemoWindow` --defines--> `EditingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalEdit.cs
- `DemoWindow` --defines--> `OutputMode`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalOutput.cs

## Import Cycles
- None detected.

## Communities (26 total, 12 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.08
Nodes (6): DemoWindow, IsDirty, EditingJournal, OutputMode, FirstJournalColumn, ClientPath

### Community 1 - "IntPtr"
Cohesion: 0.09
Nodes (4): BdeSource, KvantBridge, Visitor, MakeFixtures

### Community 2 - "EditorSession"
Cohesion: 0.15
Nodes (12): AuditEntry, Changes, Reason, UtcTime, EditorSession, Audit, CanUndo, ChangedCount (+4 more)

### Community 5 - "КВАНТ-2А — исследование дежурной таблицы"
Cohesion: 0.13
Nodes (13): Где смотреть код, Дежурная таблица 0.15, Как продолжить работу над KvantMirror, Сборка и следующая проверка, Состояние на 22 декабря 2026 года, Архивная версия 0.11, Инспектор заголовков, Как открыть KvantMirror (+5 more)

### Community 6 - "ExcelExport.Read"
Cohesion: 0.07
Nodes (8): ExcelSelection, ExportLine, ExportMap, ExportTable, ImportPreview, MirrorSource, CheckExcelDesktop, CompareFixture

### Community 7 - "read_copy.py"
Cohesion: 0.20
Nodes (6): check(), decode(), number(), read_copy(), inspect_table(), main()

### Community 9 - "DemoTableFile"
Cohesion: 0.11
Nodes (5): DemoTableFile, Session, SourceChanged, SourceRows, SmokeCheck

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

### Community 19 - "KvantLaunch"
Cohesion: 0.13
Nodes (3): Program, KvantLaunch, Visitor

### Community 20 - "Measurement"
Cohesion: 0.21
Nodes (6): Measurement, Element, Id, Name, Timestamp, JournalMath

### Community 21 - "DemoWindow.BuildJournal"
Cohesion: 0.11
Nodes (3): EditPrompt, Reason, Value

## Knowledge Gaps
- **23 isolated node(s):** `Before`, `After`, `Id`, `UtcTime`, `Reason` (+18 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 99 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **12 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `system`, `ParadoxCopy`, `ExcelExport.Read`, `TableIndicator`, `DemoTableFile`, `ExcelExport.Read`, `MeasurementGrid.GetClipboardContent`, `KvantLaunch`, `Measurement`, `DemoWindow.BuildJournal`, `DemoWindow.LoadDetails`, `DemoWindow.SelectedIds`, `DemoWindow.CheckWorkflow`, `DemoWindow.Run`?**
  _High betweenness centrality (0.391) - this node is a cross-community bridge._
- **Are the 6 inferred relationships involving `Measurement` (e.g. with `Program.Example()` and `DemoWindow.CheckJournalOutput()`) actually correct?**
  _`Measurement` has 6 INFERRED edges - model-reasoned connections that need verification._
- **What connects `Before`, `After`, `Id` to the rest of the system?**
  _23 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.08387096774193549 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement` to `DemoWindow`, `EditorSession`, `system`, `КВАНТ-2А — исследование дежурной таблицы`, `ExcelExport.Read`, `DemoTableFile`, `KvantLaunch`, `DemoWindow.BuildJournal`, `DemoWindow.LoadDetails`, `DemoWindow.SelectedIds`, `DemoWindow.CheckWorkflow`, `DemoWindow.Run`?**
  _High betweenness centrality (0.119) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.0866601752677702 - nodes in this community are weakly interconnected._
- **Why does `EditorSession` connect `EditorSession` to `system`, `ParadoxCopy`, `КВАНТ-2А — исследование дежурной таблицы`, `ExcelExport.Read`, `DemoTableFile`, `Measurement`, `DemoWindow.CheckWorkflow`?**
  _High betweenness centrality (0.053) - this node is a cross-community bridge._