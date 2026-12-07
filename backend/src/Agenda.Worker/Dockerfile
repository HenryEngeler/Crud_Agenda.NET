# Imagem do Agenda.Worker. Contexto de build: a pasta backend/
#   docker build -f backend/src/Agenda.Worker/Dockerfile backend

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# Só os arquivos de projeto primeiro: o restore fica em cache enquanto as dependências não mudam.
COPY Directory.Build.props ./
COPY src/Agenda.Domain/Agenda.Domain.csproj src/Agenda.Domain/
COPY src/Agenda.Application/Agenda.Application.csproj src/Agenda.Application/
COPY src/Agenda.Infrastructure/Agenda.Infrastructure.csproj src/Agenda.Infrastructure/
COPY src/Agenda.Worker/Agenda.Worker.csproj src/Agenda.Worker/
RUN dotnet restore src/Agenda.Worker/Agenda.Worker.csproj

# Só o código dos projetos desta imagem: mudar o outro executável não invalida o cache.
COPY src/Agenda.Domain/ src/Agenda.Domain/
COPY src/Agenda.Application/ src/Agenda.Application/
COPY src/Agenda.Infrastructure/ src/Agenda.Infrastructure/
COPY src/Agenda.Worker/ src/Agenda.Worker/
RUN dotnet publish src/Agenda.Worker/Agenda.Worker.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0-alpine AS final
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
ENTRYPOINT ["dotnet", "Agenda.Worker.dll"]
