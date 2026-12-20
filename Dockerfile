FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY LetterVault.csproj .
RUN dotnet restore
COPY . .

# Keep compiler and source-generator execution compatible with older x86-64 CPUs.
# This is scoped to the build stage; the production runtime retains hardware intrinsics.
ENV DOTNET_EnableHWIntrinsic=0
RUN dotnet publish LetterVault.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
RUN apt-get update && apt-get install -y --no-install-recommends tzdata && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 TZ=Asia/Kolkata
EXPOSE 8080
COPY --from=build /app/publish .
RUN mkdir -p /app/App_Data/letters /app/App_Data/branding && chown -R $APP_UID:$APP_UID /app/App_Data
USER $APP_UID
ENTRYPOINT ["dotnet","LetterVault.dll"]
