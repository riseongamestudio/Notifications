# Generator and analyzer

Build the Roslyn generator with .NET SDK 8.0.408:

    ./tools/build-generator.ps1 -Dotnet dotnet
    dotnet run --project Generator~/Tests/GeneratorChecks.csproj -c Release

The generated C# must match the deterministic input. NTF100 reports direct game calls into Unity notification APIs; the analyzer does not rewrite source.
