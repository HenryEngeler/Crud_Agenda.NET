# Imagem do Agenda.Api. Contexto de build: a pasta backend/
#   docker build -f backend/src/Agenda.Api/Dockerfile backend

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# Só os arquivos de projeto primeiro: o restore fica em cache enquanto as dependências não mudam.
COPY Directory.Build.props ./
COPY src/Agenda.Domain/Agenda.Domain.csproj src/Agenda.Domain/
COPY src/Agenda.Application/Agenda.Application.csproj src/Agenda.Application/
COPY src/Agenda.Infrastructure/Agenda.Infrastructure.csproj src/Agenda.Infrastructure/
COPY src/Agenda.Api/Agenda.Api.csproj src/Agenda.Api/
RUN dotnet restore src/Agenda.Api/Agenda.Api.csproj

# Só o código dos projetos desta imagem: mudar o outro executável não invalida o cache.
COPY src/Agenda.Domain/ src/Agenda.Domain/
COPY src/Agenda.Application/ src/Agenda.Application/
COPY src/Agenda.Infrastructure/ src/Agenda.Infrastructure/
COPY src/Agenda.Api/ src/Agenda.Api/
RUN dotnet publish src/Agenda.Api/Agenda.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app
COPY --from=build /app ./
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=5 \
  CMD wget -qO- http://127.0.0.1:8080/health > /dev/null || exit 1
ENTRYPOINT ["dotnet", "Agenda.Api.dll"]
