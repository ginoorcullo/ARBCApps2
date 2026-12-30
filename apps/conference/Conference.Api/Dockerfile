# Conference API image (specs/001-move-to-hub, research R10; hosting rules: ai-context/hosting.md).
#
# Build from the REPO ROOT, because the API references the other Conference projects and the shared libraries:
#   docker build -f apps/conference/Conference.Api/Dockerfile -t conference-api .
# On Render: Language Docker, Dockerfile Path apps/conference/Conference.Api/Dockerfile, build context = repo root (default).
#
# Never add an ARG here. Render passes every environment variable, secrets included, to the build as a build
# argument; declaring an ARG would bake that value into the image's history. All settings arrive at run time.

# ---- Build: full SDK, thrown away after publish -------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Project files first, so Docker can reuse the restore layer when only source files change.
COPY global.json ./
COPY shared/Shared.Domain/Shared.Domain.csproj shared/Shared.Domain/
COPY shared/Shared.Application/Shared.Application.csproj shared/Shared.Application/
COPY shared/Shared.Infrastructure/Shared.Infrastructure.csproj shared/Shared.Infrastructure/
COPY shared/Shared.Api/Shared.Api.csproj shared/Shared.Api/
COPY apps/conference/Conference.Domain/Conference.Domain.csproj apps/conference/Conference.Domain/
COPY apps/conference/Conference.Application/Conference.Application.csproj apps/conference/Conference.Application/
COPY apps/conference/Conference.Infrastructure/Conference.Infrastructure.csproj apps/conference/Conference.Infrastructure/
COPY apps/conference/Conference.Api/Conference.Api.csproj apps/conference/Conference.Api/
# The API project only, not the solution: the test projects and their packages stay out.
RUN dotnet restore apps/conference/Conference.Api/Conference.Api.csproj

COPY shared/Shared.Domain/ shared/Shared.Domain/
COPY shared/Shared.Application/ shared/Shared.Application/
COPY shared/Shared.Infrastructure/ shared/Shared.Infrastructure/
COPY shared/Shared.Api/ shared/Shared.Api/
COPY apps/conference/Conference.Domain/ apps/conference/Conference.Domain/
COPY apps/conference/Conference.Application/ apps/conference/Conference.Application/
COPY apps/conference/Conference.Infrastructure/ apps/conference/Conference.Infrastructure/
COPY apps/conference/Conference.Api/ apps/conference/Conference.Api/
# UseAppHost=false: started with `dotnet <dll>`, so the native launcher isn't needed.
RUN dotnet publish apps/conference/Conference.Api/Conference.Api.csproj \
    -c Release --no-restore -o /app -p:UseAppHost=false

# ---- Runtime: chiseled = runtime + app only, no shell or package manager, non-root --------------------------------
# "-extra" adds culture and time-zone data, so text behaves the same as on a developer machine.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app .

# Fallback port for `docker run` without PORT. On Render, the app reads PORT itself (shared/Shared.Api/ListenPort.cs).
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# The chiseled images already default to this user; stated so a base-image change can't silently run as root.
USER $APP_UID

ENTRYPOINT ["dotnet", "Conference.Api.dll"]
