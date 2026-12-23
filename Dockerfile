# ===== 第 1 段：用 SDK image 編譯（有編譯器，很大） =====
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# 先只複製 csproj 並還原套件：程式碼改了但套件沒變時，這一層會用快取，build 比較快
COPY CoffeeShop.Api/CoffeeShop.Api.csproj CoffeeShop.Api/
RUN dotnet restore CoffeeShop.Api/CoffeeShop.Api.csproj

# 再複製程式碼並發佈
COPY CoffeeShop.Api/ CoffeeShop.Api/
RUN dotnet publish CoffeeShop.Api/CoffeeShop.Api.csproj -c Release -o /app --no-restore

# ===== 第 2 段：只用執行環境 image（沒有編譯器，比較小） =====
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# 只從第 1 段拿編譯好的結果，原始碼和 SDK 都不會進到最後的 image
COPY --from=build /app .

# .NET 8 之後的官方 image 預設聽 8080 port
EXPOSE 8080
ENTRYPOINT ["dotnet", "CoffeeShop.Api.dll"]
