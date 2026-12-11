FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/LetterVault.Web/LetterVault.Web.csproj src/LetterVault.Web/
RUN dotnet restore src/LetterVault.Web/LetterVault.Web.csproj
COPY . .
RUN dotnet publish src/LetterVault.Web/LetterVault.Web.csproj -c Release -o /app/publish --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
RUN addgroup --system --gid 10001 lettervault && adduser --system --uid 10001 --ingroup lettervault lettervault
COPY --from=build /app/publish .
RUN mkdir -p /app/data && chown -R lettervault:lettervault /app
USER lettervault
ENTRYPOINT ["dotnet", "LetterVault.Web.dll"]
