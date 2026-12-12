# Generator and analyzer

Maintainers use .NET SDK 8.0.408 and Roslyn 4.3.1, compatible with Unity 6000.3. The DLL is an analyzer plugin under Analyzer, with all platform importers disabled and the RoslynAnalyzer label. Runtime does not discover leaf/Boot/Debug declarations through reflection.

```powershell
./tools/build-generator.ps1 -Dotnet dotnet
dotnet run --project Generator~/Tests/GeneratorChecks.csproj -c Release
```

Use the tooling's isolated dotnet_env for automated CLI runs. Check the harness exit code: 0 means all assertions passed; 1 means failure with the exception and stack on stderr. Framework-reference initialization failures use the same reporting path.

Authors apply definitions and code only in Settings. Editor writes an additionalfile and materialized C# in the game assembly. NotificationCode is the shared formatter compiled into both Editor and the generator DLL. The DLL checks output against input (NTF001) and can emit identical text in a Roslyn harness without an output path. Materialized C# is required because Utils CodeRename does not run source generators when rebuilding the game assembly compilation.

NTF100 warns when a game referencing Notifications calls Unity.Notifications, Android, or iOS notification APIs directly, pointing callers to NotificationSdk. Pack owner/adapter/test assemblies are exempt; assemblies without a pack reference are not checked. Intentional integrations can use a local `#pragma warning disable NTF100`. The analyzer does not scan other SDKs or modify code.

[Root README](../README.md)
