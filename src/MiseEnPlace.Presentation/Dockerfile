FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props MiseEnPlace.sln .editorconfig ./
COPY src/MiseEnPlace.Domain/MiseEnPlace.Domain.csproj                 src/MiseEnPlace.Domain/
COPY src/MiseEnPlace.Domain/packages.lock.json                        src/MiseEnPlace.Domain/
COPY src/MiseEnPlace.Application/MiseEnPlace.Application.csproj       src/MiseEnPlace.Application/
COPY src/MiseEnPlace.Application/packages.lock.json                   src/MiseEnPlace.Application/
COPY src/MiseEnPlace.Infrastructure/MiseEnPlace.Infrastructure.csproj src/MiseEnPlace.Infrastructure/
COPY src/MiseEnPlace.Infrastructure/packages.lock.json                src/MiseEnPlace.Infrastructure/
COPY src/MiseEnPlace.Presentation/MiseEnPlace.Presentation.csproj     src/MiseEnPlace.Presentation/
COPY src/MiseEnPlace.Presentation/packages.lock.json                  src/MiseEnPlace.Presentation/
RUN dotnet restore src/MiseEnPlace.Presentation/MiseEnPlace.Presentation.csproj --locked-mode
COPY src/ src/
RUN dotnet publish src/MiseEnPlace.Presentation/MiseEnPlace.Presentation.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "MiseEnPlace.Presentation.dll"]
