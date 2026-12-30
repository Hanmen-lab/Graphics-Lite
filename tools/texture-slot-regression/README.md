Run `python tools/texture-slot-regression/prepare.py`, then `dotnet run --project tools/texture-slot-regression/Test.csproj -c Release`.

The prepare step extracts the current production TextureSlot unchanged into obj. Unity texture operations are stubbed; checks cover ownership, same-path reuse, disabling, decode errors and color space changes. This does not measure VRAM or test real image decoding.
