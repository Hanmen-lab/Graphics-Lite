# Timeline bridge regression checks

Run `dotnet run --project tools/timeline-regression/TimelineRegression.csproj -c Release` with .NET 8.

Links the production Param, Module, ObjectModule, TimelineValue and TimelineIntegration files. Unity/Studio/KKAPI stubs capture Timeline registration callbacks and emulate object identities; the tests execute those callbacks and real XML readers/writers. Covers global batching and object targeting, serialization precision, optional dependency behavior, step interpolation, cache invalidation, missing targets and import remapping via destination OCI keys. No real Unity rendering, Timeline UI, asset loading or in-game timing is exercised.
