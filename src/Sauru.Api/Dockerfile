FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

COPY src/Sauru.Api/Sauru.Api.csproj src/Sauru.Api/
RUN ARCH=$([ "$TARGETARCH" = "arm64" ] && echo arm64 || echo x64) \
 && dotnet restore src/Sauru.Api/Sauru.Api.csproj -a "$ARCH"

COPY src/Sauru.Api/ src/Sauru.Api/
RUN ARCH=$([ "$TARGETARCH" = "arm64" ] && echo arm64 || echo x64) \
 && dotnet publish src/Sauru.Api/Sauru.Api.csproj -c Release -a "$ARCH" --self-contained false --no-restore -o /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS test
WORKDIR /src
COPY src/Sauru.Api/Sauru.Api.csproj src/Sauru.Api/
COPY tests/Sauru.Api.Tests/Sauru.Api.Tests.csproj tests/Sauru.Api.Tests/
RUN dotnet restore tests/Sauru.Api.Tests/Sauru.Api.Tests.csproj
COPY Sauru.sln ./
COPY src/Sauru.Api/ src/Sauru.Api/
COPY tests/Sauru.Api.Tests/ tests/Sauru.Api.Tests/
COPY database/init/ database/init/
CMD ["dotnet", "test", "tests/Sauru.Api.Tests/Sauru.Api.Tests.csproj", "--configuration", "Release", "--no-restore"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
COPY database/init ./database/init
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Sauru.Api.dll"]
