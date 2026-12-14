FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY SAIL.Insights.Api/SAIL.Insights.Api.csproj SAIL.Insights.Api/
RUN dotnet restore SAIL.Insights.Api/SAIL.Insights.Api.csproj
COPY SAIL.Insights.Api/ SAIL.Insights.Api/
RUN dotnet publish SAIL.Insights.Api/SAIL.Insights.Api.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "SAIL.Insights.Api.dll"]
