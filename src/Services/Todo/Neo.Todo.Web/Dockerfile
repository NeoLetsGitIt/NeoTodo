# syntax=docker/dockerfile:1
# 빌드 컨텍스트는 저장소 루트:  docker build -f src/Services/Todo/Neo.Todo.Web/Dockerfile -t neo-todo-web .
# Neo.net 패키지(GitHub Packages)를 받으려면 토큰이 필요하다. 이미지에 남지 않도록 secret 으로 넘긴다:
#   docker build --secret id=neo_packages_token,env=NEO_PACKAGES_TOKEN -f ... .

# 0) React 화면 빌드 → wwwroot/app (서버가 /app 에서 제공)
FROM node:22-alpine AS spa
WORKDIR /repo
COPY clients/ clients/
# 화면 문구 카탈로그는 .NET 프로젝트에 있다
COPY src/Services/Todo/Neo.Todo.Contracts/Localization/ src/Services/Todo/Neo.Todo.Contracts/Localization/
RUN --mount=type=secret,id=neo_packages_token,env=NEO_PACKAGES_TOKEN \
    cd clients && npm ci --ignore-scripts --no-audit --no-fund \
    && NEO_SPA_OUT=/spa npm run build -w @neo/todo-web

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# 1) 복원에 필요한 파일만 먼저 복사해 패키지 복원 레이어를 캐시한다
COPY Directory.Packages.props nuget.config ./
COPY build/ build/
COPY src/Directory.Build.props src/
COPY src/Services/Todo/ src/Services/Todo/
RUN --mount=type=secret,id=neo_packages_token,env=NEO_PACKAGES_TOKEN \
    dotnet restore src/Services/Todo/Neo.Todo.Web/Neo.Todo.Web.csproj

# 2) 게시
RUN dotnet publish src/Services/Todo/Neo.Todo.Web/Neo.Todo.Web.csproj \
    -c Release -o /app --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# 비루트 사용자(app)가 쓸 수 있는 디렉터리: 데이터 보호 키, 로그
RUN mkdir -p /app/keys /app/logs && chown -R app:app /app/keys /app/logs

COPY --from=build /app .
COPY --from=spa /spa ./wwwroot/app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    Neo__Web__DataProtectionKeysPath=/app/keys \
    Neo__Web__DataProtectionApplicationName=neo-todo \
    Neo__Web__UseForwardedHeaders=true

USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Neo.Todo.Web.dll"]
