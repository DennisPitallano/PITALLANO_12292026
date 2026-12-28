FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY src/FileProcessor.Api/FileProcessor.Api.csproj src/FileProcessor.Api/
RUN dotnet restore src/FileProcessor.Api

COPY src/ src/
RUN dotnet publish src/FileProcessor.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir data && chown $APP_UID data
USER $APP_UID
VOLUME /app/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "FileProcessor.Api.dll"]
