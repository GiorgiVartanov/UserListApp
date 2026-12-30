FROM node:24-bookworm-slim AS styles
WORKDIR /src
COPY package*.json ./
RUN npm ci
COPY Styles Styles
COPY Views Views
COPY wwwroot wwwroot
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY UserListApp.csproj .
RUN dotnet restore
COPY . .
COPY --from=styles /src/wwwroot wwwroot
RUN dotnet publish -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV PORT=8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "UserListApp.dll"]
