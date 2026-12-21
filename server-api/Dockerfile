# Build
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Nomi.Server/Nomi.Server.csproj Nomi.Server/
RUN dotnet restore Nomi.Server/Nomi.Server.csproj
COPY Nomi.Server/ Nomi.Server/
RUN dotnet publish Nomi.Server/Nomi.Server.csproj -c Release -o /app/publish --no-restore

# Runtime — image chiseled/alpine non-root pour réduire la surface d'attaque
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Nomi.Server.dll"]
