# Graph Report - квант-2а  (2026-12-25)

## Corpus Check
- 40 files · ~40,410 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 2, .cmd 2, .csv 2)

## Summary
- 648 nodes · 2237 edges · 24 communities (10 shown, 14 thin omitted)
- Extraction: 86% EXTRACTED · 14% INFERRED · 0% AMBIGUOUS · INFERRED: 314 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `552297fd`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- KvantLaunch
- system
- Measurement
- DemoTableFile
- MeasurementGrid.GetClipboardContent
- ExportMap
- Совместный запуск КВАНТ-2А и KvantMirror
- TableIndicator
- KvantMirror для КВАНТ-2А
- ImportMatch.Create
- DemoWindow.EditField
- KvantMirror — инструкции для продолжения
- DemoWindow.CheckExcel

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 186 edges
2. `Measurement` - 76 edges
3. `KvantBridge` - 58 edges
4. `DemoTableFile` - 43 edges
5. `KvantLaunch` - 34 edges
6. `EditorSession` - 33 edges
7. `ImportPreview` - 24 edges
8. `BdeSource` - 22 edges
9. `RowChange` - 18 edges
10. `AuditEntry` - 17 edges

## Surprising Connections (you probably didn't know these)
- `DemoWindow` --references--> `DemoTableFile`  [EXTRACTED]
  EditorDemo/Program.cs → EditorCore/DemoTableFile.cs
- `ImportPreview` --references--> `DemoTableFile`  [EXTRACTED]
  EditorMirror/ImportPreview.cs → EditorCore/DemoTableFile.cs
- `ImportPreview` --references--> `Measurement`  [EXTRACTED]
  EditorMirror/ImportPreview.cs → EditorCore/Measurement.cs
- `DemoWindow` --references--> `JournalLettering`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/ClassicJournal.cs
- `DemoWindow` --defines--> `FetchingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/FetchKvant.cs

## Import Cycles
- None detected.

## Communities (24 total, 14 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.08
Nodes (9): DemoWindow, IsDirty, WatchFile, FetchingJournal, EditingJournal, OutputMode, FirstJournalColumn, BoundClient (+1 more)

### Community 1 - "IntPtr"
Cohesion: 0.07
Nodes (7): BdeSource, JournalLettering, KvantBridge, Visitor, SeriesReader, Count, Measurements

### Community 2 - "KvantLaunch"
Cohesion: 0.06
Nodes (11): Program, KvantLaunch, Visitor, LaunchSafety, Offline, Callback, WindowState, Dialog (+3 more)

### Community 4 - "Measurement"
Cohesion: 0.08
Nodes (8): Measurement, Element, FieldValues, Id, Name, Timestamp, JournalMath, MirrorSource

### Community 5 - "DemoTableFile"
Cohesion: 0.07
Nodes (19): DemoTableFile, Revision, Session, SourceChanged, SourceRows, AuditEntry, Changes, Reason (+11 more)

### Community 15 - "KvantMirror для КВАНТ-2А"
Cohesion: 0.50
Nodes (3): KvantMirror для КВАНТ-2А, Актуальная версия 0.25, Проверка и сборка

### Community 17 - "ImportMatch.Create"
Cohesion: 0.17
Nodes (3): ImportMatch, Choose, ParadoxCopy

### Community 21 - "DemoWindow.EditField"
Cohesion: 0.19
Nodes (3): EditPrompt, Reason, Value

### Community 22 - "KvantMirror — инструкции для продолжения"
Cohesion: 0.40
Nodes (4): KvantMirror — инструкции для продолжения, Актуальная сборка, Проверки и сборка, Работа

### Community 25 - "DemoWindow.CheckExcel"
Cohesion: 0.07
Nodes (5): ExcelExport, ExcelSelection, ExportLine, ExportTable, ImportPreview

## Knowledge Gaps
- **30 isolated node(s):** `Session`, `SourceRows`, `SourceChanged`, `Before`, `After` (+25 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 91 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **14 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `KvantLaunch`, `system`, `Measurement`, `DemoTableFile`, `MeasurementGrid.GetClipboardContent`, `DemoWindow.HistoryRows`, `DemoWindow.BuildJournal`, `ExportMap`, `JournalMath.Number`, `TableIndicator`, `DemoWindow.DemoWindow`, `DemoWindow.LoadDetails`, `DemoWindow.EditField`, `DemoWindow.BlanksDialog`, `DemoWindow.CheckExcel`?**
  _High betweenness centrality (0.441) - this node is a cross-community bridge._
- **Are the 8 inferred relationships involving `Measurement` (e.g. with `DemoTableFile.ReadRow()` and `DemoTableFile.ReadRows()`) actually correct?**
  _`Measurement` has 8 INFERRED edges - model-reasoned connections that need verification._
- **What connects `Session`, `SourceRows`, `SourceChanged` to the rest of the system?**
  _30 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.07635467980295567 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement` to `DemoWindow`, `KvantLaunch`, `system`, `DemoTableFile`, `DemoWindow.HistoryRows`, `DemoWindow.LoadDetails`, `DemoWindow.EditField`, `DemoWindow.BlanksDialog`, `DemoWindow.CheckExcel`?**
  _High betweenness centrality (0.095) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.0689130020940415 - nodes in this community are weakly interconnected._
- **Why does `DemoTableFile` connect `DemoTableFile` to `DemoWindow`, `KvantLaunch`, `system`, `Measurement`, `DemoWindow.CheckExcel`?**
  _High betweenness centrality (0.085) - this node is a cross-community bridge._