# syntax=docker/dockerfile:1
FROM ubuntu:26.04 AS media-tools
RUN set -eu; \
    apt-get update; \
    apt-get install --yes --no-install-recommends ffmpeg patchelf; \
    install -d /opt/ffmpeg/bin /opt/ffmpeg/lib; \
    for tool in ffmpeg ffprobe; do \
      install "/usr/bin/$tool" "/opt/ffmpeg/bin/$tool"; \
      ldd "/usr/bin/$tool" | awk '$2 == "=>" && $3 ~ /^\// {print $3} $1 ~ /^\// {print $1}' \
        | while IFS= read -r library; do cp -L "$library" /opt/ffmpeg/lib/; done; \
      interpreter="$(patchelf --print-interpreter "/usr/bin/$tool")"; \
      patchelf --set-interpreter "/opt/ffmpeg/lib/${interpreter##*/}" \
        --force-rpath --set-rpath /opt/ffmpeg/lib "/opt/ffmpeg/bin/$tool"; \
    done; \
    for library in /opt/ffmpeg/lib/*.so*; do \
      if [ -n "$(patchelf --print-rpath "$library")" ]; then \
        patchelf --force-rpath --set-rpath '$ORIGIN' "$library"; \
      fi; \
    done; \
    cp /usr/share/doc/ffmpeg/copyright /opt/ffmpeg/copyright

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS publish
WORKDIR /source
COPY Directory.Build.props ./
COPY src/WikiWikiWorld.Data/WikiWikiWorld.Data.csproj src/WikiWikiWorld.Data/
COPY src/WikiWikiWorld.Web/WikiWikiWorld.Web.csproj src/WikiWikiWorld.Web/
RUN dotnet restore src/WikiWikiWorld.Web/WikiWikiWorld.Web.csproj
COPY src/ src/
RUN dotnet publish src/WikiWikiWorld.Web/WikiWikiWorld.Web.csproj -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra
WORKDIR /app
COPY --from=media-tools /opt/ffmpeg /opt/ffmpeg
ENV PATH="/opt/ffmpeg/bin:${PATH}"
USER $APP_UID
RUN ["/opt/ffmpeg/bin/ffmpeg", "-version"]
RUN ["/opt/ffmpeg/bin/ffprobe", "-version"]
COPY --from=publish /publish/ ./
ENTRYPOINT ["dotnet", "WikiWikiWorld.Web.dll"]
