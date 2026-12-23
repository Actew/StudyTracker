FROM node:24-slim AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src
COPY global.json StudyTracker.API.csproj ./
RUN dotnet restore StudyTracker.API.csproj
COPY . .
RUN dotnet publish StudyTracker.API.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /app ./
COPY --from=web /web/dist ./wwwroot
# Render sends traffic to port 10000 by default.
ENV ASPNETCORE_HTTP_PORTS=10000
USER $APP_UID
ENTRYPOINT ["dotnet", "StudyTracker.API.dll"]
