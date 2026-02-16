# --- Build stage ---
FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src

COPY TrelloApiTest/TrelloApiTest.csproj TrelloApiTest/
RUN dotnet restore TrelloApiTest/TrelloApiTest.csproj

COPY TrelloApiTest/ TrelloApiTest/
RUN dotnet publish TrelloApiTest/TrelloApiTest.csproj \
    -c Release \
    -o /app

# --- Runtime stage ---
FROM mcr.microsoft.com/dotnet/runtime:10.0-preview AS runtime
WORKDIR /app

COPY --from=build /app .

ENTRYPOINT ["dotnet", "TrelloApiTest.dll"]
