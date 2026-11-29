## Building from source

Hasher is a Windows Forms application targeting .NET 10 on Windows 10 version 2004 or later.

Install the .NET 10 SDK and the .NET desktop development workload in Visual Studio with the .NET desktop development workload. Then, from the repository root, run:

```powershell
dotnet restore '.\Hasher.sln'
dotnet build '.\Hasher.sln' --configuration Release
```

To create a self-contained Windows x64 release that does not require users to install .NET separately:

```powershell
dotnet publish '.\Hasher\Hasher.vbproj' --configuration Release --runtime win-x64 --self-contained true --output '.\publish'
```

Zip all files in `publish` for distribution. Test hashing, Explorer file associations, settings, update checks, and crash reporting on Windows before release. The CrashReporter.NET package targets .NET Framework and still emits a compatibility warning; its runtime behavior needs validation on .NET 10.
