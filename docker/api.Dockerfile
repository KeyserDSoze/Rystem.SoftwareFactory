FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props ./
COPY src/backend/ src/backend/
COPY .specify/ .specify/
COPY .agents/ .agents/
COPY templates/native/ templates/native/
COPY guides/build_guides.py guides/requirements.txt guides/
COPY quality/run.py quality/
COPY vapt/run.py vapt/
COPY scripts/install-docker.sh scripts/install-kubernetes.sh scripts/verify-native.py scripts/
RUN dotnet publish src/backend/Applications/Applications.csproj -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Applications.dll"]
