FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY CampusDesk.sln ./
COPY src/CampusDesk.Models/CampusDesk.Models.csproj src/CampusDesk.Models/
COPY src/CampusDesk.Infrastructure/CampusDesk.Infrastructure.csproj src/CampusDesk.Infrastructure/
COPY src/CampusDesk.Api/CampusDesk.Api.csproj src/CampusDesk.Api/
RUN dotnet restore src/CampusDesk.Api/CampusDesk.Api.csproj

COPY src/ src/
RUN dotnet publish src/CampusDesk.Api/CampusDesk.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN mkdir -p /app/data/library_pdfs
COPY --from=build /app/publish ./

ENV ASPNETCORE_URLS=http://+:8100
ENV LibraryStorage__UploadsPath=/app/data/library_pdfs
EXPOSE 8100

ENTRYPOINT ["dotnet", "CampusDesk.Api.dll"]
