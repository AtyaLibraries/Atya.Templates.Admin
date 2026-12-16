# Build from the folder that holds this solution (it has nuget.config and Directory.Packages.props):
#   docker build -f MyApp/Dockerfile -t myapp .
# The admin UI is inside the Atya.Admin.Ui package, so the image needs no Node.js.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish MyApp/MyApp.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MyApp.dll"]
