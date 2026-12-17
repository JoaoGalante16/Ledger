#COMPILAR
FROM mcr.microsoft.com/dotnet/sdk:10.0  AS build
WORKDIR /src

COPY Ledger.Api/Ledger.Api.csproj Ledger.Api/
COPY Ledger.Infrastructure/Ledger.Infrastructure.csproj Ledger.Infrastructure/
COPY Ledger.Application/Ledger.Application.csproj Ledger.Application/
COPY Ledger.Domain/Ledger.Domain.csproj Ledger.Domain/

RUN dotnet restore Ledger.Api/Ledger.Api.csproj

COPY . .

RUN dotnet publish Ledger.Api/Ledger.Api.csproj -c Release -o /app/publish

#RODAR
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

COPY --from=build app/publish .

EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet","Ledger.Api.dll"]