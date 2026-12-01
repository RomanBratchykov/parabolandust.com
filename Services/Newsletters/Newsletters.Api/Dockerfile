FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY Platform.Caching/Platform.Caching.csproj Platform.Caching/
COPY Platform.Messaging/Platform.Messaging.csproj Platform.Messaging/
COPY Platform.ServiceDefaults/Platform.ServiceDefaults.csproj Platform.ServiceDefaults/
COPY Services/Newsletters/Newsletters.Api/Newsletters.Api.csproj Services/Newsletters/Newsletters.Api/
COPY Services/Newsletters/Newsletters.Bll/Newsletters.Bll.csproj Services/Newsletters/Newsletters.Bll/
COPY Services/Newsletters/Newsletters.Dal/Newsletters.Dal.csproj Services/Newsletters/Newsletters.Dal/
COPY Services/Newsletters/Newsletters.Domain/Newsletters.Domain.csproj Services/Newsletters/Newsletters.Domain/
RUN dotnet restore Services/Newsletters/Newsletters.Api/Newsletters.Api.csproj

COPY Platform.Caching/ Platform.Caching/
COPY Platform.Messaging/ Platform.Messaging/
COPY Platform.ServiceDefaults/ Platform.ServiceDefaults/
COPY Services/Newsletters/ Services/Newsletters/
RUN dotnet publish Services/Newsletters/Newsletters.Api/Newsletters.Api.csproj \
    --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Newsletters.Api.dll"]
