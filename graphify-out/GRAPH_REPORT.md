# Graph Report - квант-2а  (2026-12-17)

## Corpus Check
- 35 files · ~27,218 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 9 file(s) not represented in the graph (top: .cmd 3, .exe 2, .zip 2)

## Summary
- 442 nodes · 1300 edges · 17 communities (11 shown, 6 thin omitted)
- Extraction: 89% EXTRACTED · 11% INFERRED · 0% AMBIGUOUS · INFERRED: 137 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `ce122c27`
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
- Measurement
- Что собрать на компьютере КВАНТ-2А
- Проверка формата FreeMeasures
- Совместный запуск КВАНТ-2А и KvantMirror
- Offline
- Как КВАНТ-2А открывает дежурную таблицу

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 79 edges
2. `KvantBridge` - 41 edges
3. `DemoTableFile` - 30 edges
4. `EditorSession` - 30 edges
5. `BdeSource` - 23 edges
6. `RowChange` - 18 edges
7. `Measurement` - 17 edges
8. `ExportTable` - 16 edges
9. `ImportPreview` - 16 edges
10. `AuditEntry` - 15 edges

## Surprising Connections (you probably didn't know these)
- `Ядро редактора` --references--> `EditorSession`  [INFERRED]
  README.md → EditorCore/EditorSession.cs
- `Ядро редактора` --references--> `Measurement`  [INFERRED]
  README.md → EditorCore/Measurement.cs
- `DemoWindow` --references--> `ExportMap`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/ExportTable.cs
- `DemoTableFile` --references--> `EditorSession`  [EXTRACTED]
  EditorCore/DemoTableFile.cs → EditorCore/EditorSession.cs

## Import Cycles
- None detected.

## Communities (17 total, 6 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.06
Nodes (7): EditPrompt, Reason, Value, DemoWindow, IsDirty, ExportMap, ExportTable

### Community 1 - "IntPtr"
Cohesion: 0.09
Nodes (4): BdeSource, KvantBridge, Visitor, MakeFixtures

### Community 2 - "EditorSession"
Cohesion: 0.08
Nodes (18): DemoTableFile, Session, SourceChanged, SourceRows, AuditEntry, Changes, Reason, UtcTime (+10 more)

### Community 5 - "Measurement"
Cohesion: 0.15
Nodes (11): Measurement, Element, Id, Name, Timestamp, Инспектор заголовков, КВАНТ-2А — исследование дежурной таблицы, Проверки на копии (+3 more)

### Community 6 - "ExcelExport.Read"
Cohesion: 0.13
Nodes (3): ExcelExport, ExcelSelection, ExportLine

### Community 7 - "read_copy.py"
Cohesion: 0.20
Nodes (6): check(), decode(), number(), read_copy(), inspect_table(), main()

### Community 9 - "Measurement"
Cohesion: 0.14
Nodes (4): ImportPreview, MirrorSource, CheckDirect, CompareFixture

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
- **19 isolated node(s):** `IsDirty`, `Reason`, `Value`, `Dialog`, `Main` (+14 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 77 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **6 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `EditorSession`, `system`, `ExcelExport.Read`, `TableIndicator`, `Measurement`?**
  _High betweenness centrality (0.234) - this node is a cross-community bridge._
- **What connects `IsDirty`, `Reason`, `Value` to the rest of the system?**
  _19 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.05982905982905983 - nodes in this community are weakly interconnected._
- **Why does `EditorSession` connect `EditorSession` to `DemoWindow`, `system`, `ParadoxCopy`, `Measurement`, `ExcelExport.Read`?**
  _High betweenness centrality (0.094) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.08857808857808858 - nodes in this community are weakly interconnected._
- **Why does `KvantBridge` connect `IntPtr` to `DemoWindow`, `system`?**
  _High betweenness centrality (0.076) - this node is a cross-community bridge._
- **Should `EditorSession` be split into smaller, more focused modules?**
  _Cohesion score 0.07711711711711712 - nodes in this community are weakly interconnected._