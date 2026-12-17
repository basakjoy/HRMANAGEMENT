# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY HrManagement.sln ./
COPY src/HrManagement.Domain/HrManagement.Domain.csproj src/HrManagement.Domain/
COPY src/HrManagement.Application/HrManagement.Application.csproj src/HrManagement.Application/
COPY src/HrManagement.Infrastructure/HrManagement.Infrastructure.csproj src/HrManagement.Infrastructure/
COPY src/HrManagement.Api/HrManagement.Api.csproj src/HrManagement.Api/
COPY tests/HrManagement.Tests/HrManagement.Tests.csproj tests/HrManagement.Tests/

RUN dotnet restore

COPY . .
RUN dotnet publish src/HrManagement.Api/HrManagement.Api.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "HrManagement.Api.dll"]
