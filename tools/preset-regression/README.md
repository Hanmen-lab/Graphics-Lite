# Preset regression checks

Run `dotnet run --project tools/preset-regression/PresetRegression.csproj -c Release` with .NET 8.

The executable links the production preset parser and filter code. Minimal module/object stubs assert that loading a look preserves scene objects without visiting them, while scene read/write/import retain their existing behavior. It does not test Unity UI, MessagePack conversion or rendering.
