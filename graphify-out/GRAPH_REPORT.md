# Graph Report - квант-2а  (2026-12-25)

## Corpus Check
- 40 files · ~39,657 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 2, .cmd 2, .csv 2)

## Summary
- 630 nodes · 2128 edges · 25 communities (10 shown, 15 thin omitted)
- Extraction: 88% EXTRACTED · 12% INFERRED · 0% AMBIGUOUS · INFERRED: 254 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `4c5998b4`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- DemoWindow
- IntPtr
- KvantLaunch
- system
- Measurement
- Measurement
- DemoTableFile
- DemoWindow.BuildJournal
- ExportMap
- Совместный запуск КВАНТ-2А и KvantMirror
- TableIndicator
- KvantMirror для КВАНТ-2А
- ParadoxCopy
- DemoWindow.EditField
- KvantMirror — инструкции для продолжения
- DemoWindow.CheckExcel

## God Nodes (most connected - your core abstractions)
1. `DemoWindow` - 183 edges
2. `KvantBridge` - 58 edges
3. `KvantLaunch` - 34 edges
4. `DemoTableFile` - 31 edges
5. `Measurement` - 31 edges
6. `EditorSession` - 26 edges
7. `BdeSource` - 22 edges
8. `ImportPreview` - 21 edges
9. `ImportMatch` - 18 edges
10. `JournalLettering` - 16 edges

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

## Communities (25 total, 15 thin omitted)

### Community 0 - "DemoWindow"
Cohesion: 0.08
Nodes (9): DemoWindow, IsDirty, WatchFile, FetchingJournal, EditingJournal, OutputMode, FirstJournalColumn, BoundClient (+1 more)

### Community 1 - "IntPtr"
Cohesion: 0.06
Nodes (7): BdeSource, JournalLettering, KvantBridge, Visitor, SeriesReader, Count, Measurements

### Community 2 - "KvantLaunch"
Cohesion: 0.06
Nodes (11): Program, KvantLaunch, Visitor, LaunchSafety, Offline, Callback, WindowState, Dialog (+3 more)

### Community 4 - "Measurement"
Cohesion: 0.09
Nodes (8): Element, Name, Timestamp, ImportMatch, Choose, ImportPreview, JournalMath, MirrorSource

### Community 5 - "Measurement"
Cohesion: 0.09
Nodes (15): AuditEntry, Changes, Reason, UtcTime, EditorSession, Audit, CanUndo, ChangedCount (+7 more)

### Community 7 - "DemoTableFile"
Cohesion: 0.15
Nodes (4): DemoTableFile, Session, SourceChanged, SourceRows

### Community 15 - "KvantMirror для КВАНТ-2А"
Cohesion: 0.50
Nodes (3): KvantMirror для КВАНТ-2А, Актуальная версия 0.24, Проверка и сборка

### Community 21 - "DemoWindow.EditField"
Cohesion: 0.15
Nodes (3): EditPrompt, Reason, Value

### Community 22 - "KvantMirror — инструкции для продолжения"
Cohesion: 0.40
Nodes (4): KvantMirror — инструкции для продолжения, Актуальная сборка, Проверки и сборка, Работа

### Community 25 - "DemoWindow.CheckExcel"
Cohesion: 0.06
Nodes (4): ExcelExport, ExcelSelection, ExportLine, ExportTable

## Knowledge Gaps
- **28 isolated node(s):** `WatchFile`, `IsDirty`, `FirstJournalColumn`, `FetchingJournal`, `EditingJournal` (+23 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 90 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **15 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DemoWindow` connect `DemoWindow` to `IntPtr`, `KvantLaunch`, `system`, `Measurement`, `Measurement`, `DemoWindow.Quality`, `DemoTableFile`, `DemoWindow.BuildJournal`, `DemoWindow.DisplayValue`, `ExportMap`, `JournalMath.Number`, `TableIndicator`, `DemoWindow.DemoWindow`, `DemoWindow.LoadDetails`, `DemoWindow.EditField`, `DemoWindow.SetView`, `DemoWindow.CheckExcel`?**
  _High betweenness centrality (0.445) - this node is a cross-community bridge._
- **What connects `WatchFile`, `IsDirty`, `FirstJournalColumn` to the rest of the system?**
  _28 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DemoWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.08465608465608465 - nodes in this community are weakly interconnected._
- **Why does `KvantBridge` connect `IntPtr` to `DemoWindow.CheckExcel`, `system`, `Measurement`?**
  _High betweenness centrality (0.069) - this node is a cross-community bridge._
- **Should `IntPtr` be split into smaller, more focused modules?**
  _Cohesion score 0.06191646191646192 - nodes in this community are weakly interconnected._
- **Why does `JournalLettering` connect `IntPtr` to `DemoWindow`, `DemoWindow.DemoWindow`, `system`?**
  _High betweenness centrality (0.062) - this node is a cross-community bridge._
- **Should `KvantLaunch` be split into smaller, more focused modules?**
  _Cohesion score 0.06376811594202898 - nodes in this community are weakly interconnected._