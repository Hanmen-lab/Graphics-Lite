# Timeline source inventory

Run from the repository root with .NET SDK 8+ and Python 3:

```powershell
dotnet run --project tools/timeline-inventory/Inventory.csproj -- . docs/timeline-source-sites.json
python tools/timeline-inventory/catalog.py
```

The C# reader uses the SDK's Roslyn parser. It does not load Unity, the plugin DLL,
or the running game. It reads all module constructors without evaluating UI
visibility, expands local parameter factory methods, and records source lines,
arguments and enclosing conditions. The audit fails for parameter allocations
outside constructors or their known factory methods.

The Python stage expands the reviewed finite loops (sky gradients, curves, mixer,
bloom layers and sun flare rays/ghosts), splits Lights into the three instances
constructed by Plugin, applies constructor restrictions, and adds ObjectModule's
separate On state. Unknown loops, unknown parameter types, unresolved keys or
duplicate module/key pairs fail rather than disappear silently.

Outputs:

- `docs/timeline-source-sites.json`: raw declarations and factory provenance.
- `docs/timeline-parameter-catalog.json`: expanded planning entries and notes.
- `docs/TIMELINE_PARAMETER_CATALOG.md`: readable per-module catalogue.
- `docs/TIMELINE_INTEGRATION_AUDIT.md`: manually reviewed implementation plan.

This is a source inventory, not an executable Timeline registry. Source expressions
are preserved for defaults, ranges and options; no live scene values are claimed.
`candidate` means include in the proposed coverage, not tested playback support.
The manual report must be reviewed when code changes. No game build/deployment is
needed for regenerating these documents.
