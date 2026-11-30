FROM mcr.microsoft.com/dotnet/sdk:8.0 AS test
WORKDIR /src

COPY Directory.Build.props .editorconfig ./
COPY src/PulseJiggler.Core/PulseJiggler.Core.csproj src/PulseJiggler.Core/
COPY tests/PulseJiggler.Tests/PulseJiggler.Tests.csproj tests/PulseJiggler.Tests/

RUN dotnet restore tests/PulseJiggler.Tests/PulseJiggler.Tests.csproj

COPY src/PulseJiggler.Core/ src/PulseJiggler.Core/
COPY tests/PulseJiggler.Tests/ tests/PulseJiggler.Tests/

RUN dotnet test tests/PulseJiggler.Tests/PulseJiggler.Tests.csproj -c Release --no-restore --verbosity normal
