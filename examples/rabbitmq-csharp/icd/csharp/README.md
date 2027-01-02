# TownBakery

C# types of the ICD "Town Bakery", version 1.0.0. Created by proto-icd. The next export replaces these files.

## Build

```sh
dotnet build --configuration Release
```

This, or a build in Visual Studio, creates `dist/TownBakery.1.0.0.nupkg`. The build needs the .NET SDK and the packages `Google.Protobuf` and `Grpc.Tools`. In a closed network, copy them to your package feed first. A program that uses the package needs only `Google.Protobuf`.
