FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["IngressoFlix/IngressoFlix.csproj", "IngressoFlix/"]
COPY ["IngressoFlix.Application/IngressoFlix.Application.csproj", "IngressoFlix.Application/"]
COPY ["IngressoFlix.Domain/IngressoFlix.Domain.csproj", "IngressoFlix.Domain/"]
COPY ["IngressoFlix.Infrastructure/IngressoFlix.Infrastructure.csproj", "IngressoFlix.Infrastructure/"]
RUN dotnet restore "IngressoFlix/IngressoFlix.csproj"
COPY . .
WORKDIR "/src/IngressoFlix"
RUN dotnet build "IngressoFlix.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "IngressoFlix.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "IngressoFlix.dll"]

