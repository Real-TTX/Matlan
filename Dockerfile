FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Matlen/Matlen.csproj Matlen/
RUN dotnet restore Matlen/Matlen.csproj

COPY Matlen/. Matlen/
WORKDIR /src/Matlen
RUN dotnet publish Matlen.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV Storage__DataPath=/app/data
ENV Storage__TemplatePath=/app/template

COPY --from=build /app/publish .

RUN mkdir -p /app/data /app/template

VOLUME ["/app/data", "/app/template"]
EXPOSE 8080

ENTRYPOINT ["dotnet", "Matlen.dll"]
