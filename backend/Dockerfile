# 1. aşama: SDK ile derle
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Önce yalnızca proje dosyası kopyalanır. Kod değişse bile paketler
# değişmediyse Docker bu adımı cache'ten kullanır, build hızlanır.
COPY WorkOrders.Api/WorkOrders.Api.csproj WorkOrders.Api/
RUN dotnet restore WorkOrders.Api/WorkOrders.Api.csproj

COPY WorkOrders.Api/ WorkOrders.Api/
RUN dotnet publish WorkOrders.Api/WorkOrders.Api.csproj -c Release -o /app --no-restore

# 2. aşama: yalnızca derlenmiş çıktıyı küçük çalışma image'ına al
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

# root yerine yetkisiz kullanıcıyla çalış
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "WorkOrders.Api.dll"]
