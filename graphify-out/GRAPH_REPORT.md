# Graph Report - квант-2а  (2026-12-18)

## Corpus Check
- 38 files · ~32,955 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: .exe 3, .cmd 3, .zip 3)

## Summary
- 493 nodes · 1432 edges · 19 communities (11 shown, 8 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 135 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `b0fc306c`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- EditorSession
- system
- ParadoxCopy
- Measurement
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

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 89 edges
2. `KvantBridge` - 42 edges
3. `DemoTableFile` - 34 edges
4. `EditorSession` - 24 edges
5. `BdeSource` - 23 edges
6. `KvantLaunch` - 19 edges
7. `RowChange` - 15 edges
8. `Measurement` - 15 edges
9. `ImportPreview` - 15 edges
10. `Offline` - 14 edges

## Surprising Connections (you probably didn't know these)
- `Ядро редактора` --references--> `EditorSession`  [INFERRED]
  README.md → EditorCore/EditorSession.cs
- `Ядро редактора` --references--> `Measurement`  [INFERRED]
  README.md → EditorCore/Measurement.cs
- `DemoWindow` --references--> `DemoTableFile`  [EXTRACTED]
  EditorDemo/Program.cs → EditorCore/DemoTableFile.cs
- `DemoWindow` --references--> `ExportMap`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/ExportTable.cs
- `DemoWindow` --defines--> `ClientPath`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/KvantLaunch.cs

## Import Cycles
- None detected.

## Communities (19 total, 8 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.06
Nodes (6): EditPrompt, Reason, Value, DemoWindow, IsDirty, ClientPath

### Community 1 - "IntPtr"
Cohesion: 0.07
Nodes (7): BdeSource, KvantBridge, Visitor, KvantLaunch, Visitor, CompareFixture, MakeFixtures

### Community 2 - "EditorSession"
Cohesion: 0.12
Nodes (13): AuditEntry, Changes, Reason, UtcTime, EditorSession, Audit, CanUndo, ChangedCount (+5 more)

### Community 5 - "Measurement"
Cohesion: 0.10
Nodes (17): Где смотреть код, Как продолжить работу над KvantMirror, Сборка и следующая проверка, Состояние на 18 декабря 2026 года, Measurement, Element, Id, Name (+9 more)

### Community 6 - "ExcelExport.Read"
Cohesion: 0.10
Nodes (7): ExcelSelection, ExportLine, ExportMap, ExportTable, ImportPreview, MirrorSource, CheckExcelDesktop

### Community 7 - "read_copy.py"
Cohesion: 0.20
Nodes (6): check(), decode(), number(), read_copy(), inspect_table(), main()

### Community 9 - "DemoTableFile"
Cohesion: 0.13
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

## Knowledge Gaps
- **20 isolated node(s):** `Session`, `SourceRows`, `SourceChanged`, `IsDirty`, `ClientPath` (+15 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 90 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **8 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `EditorSession`, `system`, `ParadoxCopy`, `ExcelExport.Read`, `TableIndicator`, `DemoTableFile`, `ExcelExport.Read`?**
  _High betweenness centrality (0.302) - this node is a cross-community bridge._
- **What connects `Session`, `SourceRows`, `SourceChanged` to the rest of the system?**
  _20 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.05717852684144819 - nodes in this community are weakly interconnected._
- **Why does `EditorSession` connect `EditorSession` to `system`, `ParadoxCopy`, `Measurement`, `ExcelExport.Read`, `DemoTableFile`?**
  _High betweenness centrality (0.073) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.06525252525252526 - nodes in this community are weakly interconnected._
- **Why does `DemoTableFile` connect `DemoTableFile` to `DemoWindow`, `EditorSession`, `system`, `ExcelExport.Read`?**
  _High betweenness centrality (0.072) - this node is a cross-community bridge._
- **Should `EditorSession` be split into smaller, more focused modules?**
  _Cohesion score 0.1241565452091768 - nodes in this community are weakly interconnected._