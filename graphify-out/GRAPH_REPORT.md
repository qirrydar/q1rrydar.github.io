# Graph Report - квант-2а  (2026-12-25)

## Corpus Check
- 40 files · ~40,586 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 2, .cmd 2, .csv 2)

## Summary
- 653 nodes · 2210 edges · 24 communities (10 shown, 14 thin omitted)
- Extraction: 87% EXTRACTED · 13% INFERRED · 0% AMBIGUOUS · INFERRED: 286 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `27dfa1b3`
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
- ParadoxCopy
- Совместный запуск КВАНТ-2А и KvantMirror
- TableIndicator
- KvantMirror для КВАНТ-2А
- DemoWindow.CheckExcel
- DemoWindow.EditField
- KvantMirror — инструкции для продолжения
- ExcelExport.Read

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 186 edges
2. `Measurement` - 73 edges
3. `KvantBridge` - 46 edges
4. `DemoTableFile` - 41 edges
5. `KvantLaunch` - 34 edges
6. `EditorSession` - 33 edges
7. `BdeSource` - 22 edges
8. `ImportPreview` - 21 edges
9. `RowChange` - 18 edges
10. `AuditEntry` - 17 edges

## Surprising Connections (you probably didn't know these)
- `DemoWindow` --references--> `JournalLettering`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/ClassicJournal.cs
- `DemoWindow` --defines--> `FetchingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/FetchKvant.cs
- `DemoWindow` --defines--> `EditingJournal`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalEdit.cs
- `DemoWindow` --defines--> `OutputMode`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalOutput.cs
- `DemoWindow` --defines--> `FirstJournalColumn`  [EXTRACTED]
  EditorDemo/Program.cs → EditorMirror/JournalWindow.cs

## Import Cycles
- None detected.

## Communities (24 total, 14 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.10
Nodes (9): DemoWindow, IsDirty, WatchFile, FetchingJournal, EditingJournal, OutputMode, FirstJournalColumn, BoundClient (+1 more)

### Community 1 - "IntPtr"
Cohesion: 0.07
Nodes (5): BdeSource, JournalLettering, KvantBridge, Visitor, KvantBridge

### Community 2 - "KvantLaunch"
Cohesion: 0.06
Nodes (11): Program, KvantLaunch, Visitor, LaunchSafety, Offline, Callback, WindowState, Dialog (+3 more)

### Community 4 - "Measurement"
Cohesion: 0.06
Nodes (7): Measurement, Element, FieldValues, Id, Name, Timestamp, JournalMath

### Community 5 - "DemoTableFile"
Cohesion: 0.07
Nodes (19): DemoTableFile, Revision, Session, SourceChanged, SourceRows, AuditEntry, Changes, Reason (+11 more)

### Community 15 - "KvantMirror для КВАНТ-2А"
Cohesion: 0.50
Nodes (3): KvantMirror для КВАНТ-2А, Актуальная версия 0.26, Проверка и сборка

### Community 17 - "DemoWindow.CheckExcel"
Cohesion: 0.07
Nodes (9): ExcelSelection, ImportMatch, Choose, ImportPreview, CellReader, SeriesReader, Count, Measurements (+1 more)

### Community 21 - "DemoWindow.EditField"
Cohesion: 0.19
Nodes (3): EditPrompt, Reason, Value

### Community 22 - "KvantMirror — инструкции для продолжения"
Cohesion: 0.40
Nodes (4): KvantMirror — инструкции для продолжения, Актуальная сборка, Проверки и сборка, Работа

### Community 25 - "ExcelExport.Read"
Cohesion: 0.10
Nodes (4): ExcelExport, ExportLine, ExportMap, ExportTable

## Knowledge Gaps
- **30 isolated node(s):** `WatchFile`, `IsDirty`, `Count`, `Measurements`, `FetchingJournal` (+25 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 91 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **14 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `KvantLaunch`, `system`, `Measurement`, `DemoTableFile`, `MeasurementGrid.GetClipboardContent`, `DemoWindow.OpenExport`, `DemoWindow.BuildJournal`, `DemoWindow.CheckWorkflow`, `DemoWindow.EditField`, `TableIndicator`, `DemoWindow.CheckExcel`, `DemoWindow.DemoWindow`, `DemoWindow.SetSource`, `DemoWindow.EditField`, `ExcelExport.Read`?**
  _High betweenness centrality (0.435) - this node is a cross-community bridge._
- **Are the 7 inferred relationships involving `Measurement` (e.g. with `DemoTableFile.ReadRow()` and `DemoTableFile.ReadRows()`) actually correct?**
  _`Measurement` has 7 INFERRED edges - model-reasoned connections that need verification._
- **What connects `WatchFile`, `IsDirty`, `Count` to the rest of the system?**
  _30 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._
- **Why does `Measurement` connect `Measurement` to `system`, `DemoTableFile`, `DemoWindow.EditField`, `DemoWindow.CheckExcel`, `DemoWindow.EditField`?**
  _High betweenness centrality (0.110) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.06777445855115757 - nodes in this community are weakly interconnected._
- **Why does `JournalLettering` connect `IntPtr` to `DemoWindow`, `system`, `Measurement`?**
  _High betweenness centrality (0.064) - this node is a cross-community bridge._