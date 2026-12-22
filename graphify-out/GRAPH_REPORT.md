# Graph Report - квант-2а  (2026-12-22)

## Corpus Check
- 44 files · ~44,137 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 13 file(s) not represented in the graph (top: .exe 3, .cmd 3, .zip 3)

## Summary
- 596 nodes · 1871 edges · 25 communities (14 shown, 11 thin omitted)
- Extraction: 88% EXTRACTED · 12% INFERRED · 0% AMBIGUOUS · INFERRED: 220 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `cdb8a1c6`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- EditorSession
- system
- ParadoxCopy
- КВАНТ-2А — исследование дежурной таблицы
- read_copy.py
- TableIndicator
- DemoTableFile
- Что собрать на компьютере КВАНТ-2А
- Проверка формата FreeMeasures
- Совместный запуск КВАНТ-2А и KvantMirror
- Offline
- Как КВАНТ-2А открывает дежурную таблицу
- ExcelExport.Read
- Measurement
- DemoWindow.BuildJournal

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 164 edges
2. `KvantBridge` - 42 edges
3. `Measurement` - 36 edges
4. `DemoTableFile` - 31 edges
5. `EditorSession` - 27 edges
6. `BdeSource` - 23 edges
7. `KvantLaunch` - 19 edges
8. `RowChange` - 16 edges
9. `ImportPreview` - 15 edges
10. `Offline` - 14 edges

## Surprising Connections (you probably didn't know these)
- `Ядро редактора` --references--> `EditorSession`  [INFERRED]
  README.md → EditorCore/EditorSession.cs
- `Ядро редактора` --references--> `Measurement`  [INFERRED]
  README.md → EditorCore/Measurement.cs
- `DemoWindow` --references--> `ExportMap`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/ExportTable.cs
- `DemoWindow` --defines--> `EditingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalEdit.cs
- `DemoWindow` --defines--> `OutputMode`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalOutput.cs

## Import Cycles
- None detected.

## Communities (25 total, 11 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.08
Nodes (7): DemoWindow, IsDirty, WatchFile, EditingJournal, OutputMode, FirstJournalColumn, ClientPath

### Community 1 - "IntPtr"
Cohesion: 0.06
Nodes (6): BdeSource, KvantBridge, Visitor, KvantLaunch, Visitor, MakeFixtures

### Community 2 - "EditorSession"
Cohesion: 0.13
Nodes (13): AuditEntry, Changes, Reason, UtcTime, EditorSession, Audit, CanUndo, ChangedCount (+5 more)

### Community 4 - "ParadoxCopy"
Cohesion: 0.14
Nodes (3): ImportPreview, ParadoxCopy, CheckDirect

### Community 5 - "КВАНТ-2А — исследование дежурной таблицы"
Cohesion: 0.12
Nodes (14): Где смотреть код, Дежурная таблица 0.15, Как продолжить работу над KvantMirror, Новое в 0.16, Сборка и следующая проверка, Состояние на 22 декабря 2026 года, Архивная версия 0.11, Инспектор заголовков (+6 more)

### Community 7 - "read_copy.py"
Cohesion: 0.20
Nodes (6): check(), decode(), number(), read_copy(), inspect_table(), main()

### Community 9 - "DemoTableFile"
Cohesion: 0.14
Nodes (5): DemoTableFile, Session, SourceChanged, SourceRows, Program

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

### Community 17 - "ExcelExport.Read"
Cohesion: 0.11
Nodes (4): ExcelExport, ExcelSelection, ExportLine, ExportTable

### Community 20 - "Measurement"
Cohesion: 0.07
Nodes (11): Measurement, Element, Id, Name, Timestamp, MeasurementGrid, ExportMap, JournalMath (+3 more)

### Community 21 - "DemoWindow.BuildJournal"
Cohesion: 0.17
Nodes (3): EditPrompt, Reason, Value

## Knowledge Gaps
- **24 isolated node(s):** `WatchFile`, `IsDirty`, `FirstJournalColumn`, `EditingJournal`, `OutputMode` (+19 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 103 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **11 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `EditorSession`, `system`, `ParadoxCopy`, `DemoWindow.DemoWindow`, `TableIndicator`, `DemoTableFile`, `ExcelExport.Read`, `DemoWindow.DisplayValue`, `Measurement`, `DemoWindow.BuildJournal`, `DemoWindow.LoadDetails`, `DemoWindow.SelectedIds`, `DemoWindow.CheckExcel`, `DemoWindow.BuildJournal`?**
  _High betweenness centrality (0.415) - this node is a cross-community bridge._
- **Are the 3 inferred relationships involving `Measurement` (e.g. with `DemoWindow.CheckJournalOutput()` and `DemoWindow.AddLocal()`) actually correct?**
  _`Measurement` has 3 INFERRED edges - model-reasoned connections that need verification._
- **What connects `WatchFile`, `IsDirty`, `FirstJournalColumn` to the rest of the system?**
  _24 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.08465608465608465 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement` to `DemoWindow`, `EditorSession`, `system`, `ParadoxCopy`, `КВАНТ-2А — исследование дежурной таблицы`, `DemoWindow.DisplayValue`, `DemoWindow.BuildJournal`, `DemoWindow.LoadDetails`?**
  _High betweenness centrality (0.090) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.0628212450028555 - nodes in this community are weakly interconnected._
- **Why does `EditorSession` connect `EditorSession` to `system`, `КВАНТ-2А — исследование дежурной таблицы`, `ExcelExport.Read`, `DemoWindow.DisplayValue`, `Measurement`?**
  _High betweenness centrality (0.052) - this node is a cross-community bridge._