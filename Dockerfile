# Stage 1: build the Angular app.
FROM node:26-slim AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# Stage 2: publish the API. The project files go in first, so the restore is cached until a package changes.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS api
WORKDIR /source
COPY Directory.Build.props Directory.Packages.props global.json nuget.config ./
COPY src/WorkOrders.Domain/WorkOrders.Domain.csproj src/WorkOrders.Domain/
COPY src/WorkOrders.Application/WorkOrders.Application.csproj src/WorkOrders.Application/
COPY src/WorkOrders.Infrastructure/WorkOrders.Infrastructure.csproj src/WorkOrders.Infrastructure/
COPY src/WorkOrders.Api/WorkOrders.Api.csproj src/WorkOrders.Api/
RUN dotnet restore src/WorkOrders.Api/WorkOrders.Api.csproj
COPY src/ src/
RUN dotnet publish src/WorkOrders.Api/WorkOrders.Api.csproj --configuration Release --no-restore --output /app

# Stage 3: the image that runs. It has the runtime only, no SDK and no Node.
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=api /app ./
COPY --from=web /web/dist/web/browser ./wwwroot/

# The folder for the Data Protection keys. A volume mounted here takes over this owner.
RUN mkdir /keys && chown "$APP_UID" /keys

# The user that the base image brings for this. Not root.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "WorkOrders.Api.dll"]
