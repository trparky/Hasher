## Building from Source

### Prerequisites
Install dependencies using winget:
```powershell
winget install -e --id Git.Git
winget install -e --id Microsoft.DotNet.SDK.10
```

### Clone the Repository
```powershell
git clone https://github.com/trparky/Hasher.git
cd .\Hasher\
```

### Restore Required Packages
```powershell
dotnet restore '.\Hasher.sln'
```

### Compile Time
```powershell
dotnet build '.\Hasher.sln' --configuration Release
dotnet publish '.\Hasher\Hasher.vbproj' --configuration Release --runtime win-x64 --self-contained true --output '.\publish'
```
