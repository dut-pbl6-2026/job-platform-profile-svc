# CV renderer: pinned Typst, the templates and the fonts they name. Build context is the repository root.
# It takes no secrets: it needs neither the database, the encryption keys nor the NuGet token.
# Run it on an internal-only network (no egress).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
COPY src/Profile.Rendering/ ./src/Profile.Rendering/
COPY src/Profile.Renderer/ ./src/Profile.Renderer/
RUN dotnet publish src/Profile.Renderer/Profile.Renderer.csproj -c Release -o /out

FROM ubuntu:noble AS assets
# Keep TYPST_VERSION equal to the pin in mise.toml and ci.yml.
ARG TYPST_VERSION=0.15.1
ARG TYPST_SHA256_AMD64=a6d077d0a95eed5a2eba715b2dae06be954f624ccbf85758a03f389ded33118c
ARG TYPST_SHA256_ARM64=5aa8d74a3d906e60ea12a66ac2f37f8eef1b14cbad7182a745e393a10c23dcee
ARG SOURCE_SERIF_VERSION=4.005
ARG SOURCE_SERIF_SHA256=549fdb8f9a682bd06944298621404969f6de77c2e422ff3b8244a1dcd6a0c425
ARG TARGETARCH
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl xz-utils unzip fonts-inter fonts-noto-core fonts-droid-fallback
RUN set -eu; \
    case "${TARGETARCH:-amd64}" in \
      amd64) arch=x86_64; sha="$TYPST_SHA256_AMD64" ;; \
      arm64) arch=aarch64; sha="$TYPST_SHA256_ARM64" ;; \
      *) echo "Unsupported architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac; \
    curl -fsSL "https://github.com/typst/typst/releases/download/v${TYPST_VERSION}/typst-${arch}-unknown-linux-musl.tar.xz" -o /tmp/typst.tar.xz; \
    echo "$sha  /tmp/typst.tar.xz" | sha256sum -c -; \
    mkdir -p /assets/bin /tmp/typst; \
    tar -xJf /tmp/typst.tar.xz -C /tmp/typst --strip-components=1; \
    install -m 755 /tmp/typst/typst /assets/bin/typst
RUN set -eu; \
    curl -fsSL "https://github.com/adobe-fonts/source-serif/releases/download/${SOURCE_SERIF_VERSION}R/source-serif-${SOURCE_SERIF_VERSION}_Desktop.zip" -o /tmp/source-serif.zip; \
    echo "$SOURCE_SERIF_SHA256  /tmp/source-serif.zip" | sha256sum -c -; \
    mkdir -p /tmp/source-serif /assets/fonts/inter /assets/fonts/noto-sans /assets/fonts/source-serif-4 /assets/fonts/droid-fallback; \
    unzip -q /tmp/source-serif.zip -d /tmp/source-serif; \
    for style in Regular It Semibold Bold BoldIt; do \
      find /tmp/source-serif -name "SourceSerif4-$style.otf" -exec cp {} /assets/fonts/source-serif-4/ \; ; \
    done; \
    find /tmp/source-serif -name 'LICENSE*' -exec cp {} /assets/fonts/source-serif-4/ \; ; \
    cp /usr/share/doc/fonts-inter/copyright /assets/fonts/inter/; \
    for style in Regular Italic Bold BoldItalic; do \
      find /usr/share/fonts -name "Inter-$style.otf" -exec cp {} /assets/fonts/inter/ \; ; \
      cp "/usr/share/fonts/truetype/noto/NotoSans-$style.ttf" /assets/fonts/noto-sans/; \
    done; \
    find /usr/share/fonts -name "Inter-SemiBold.otf" -exec cp {} /assets/fonts/inter/ \; ; \
    cp /usr/share/doc/fonts-noto-core/copyright /assets/fonts/noto-sans/; \
    cp /usr/share/fonts/truetype/droid/DroidSansFallbackFull.ttf /assets/fonts/droid-fallback/; \
    cp /usr/share/doc/fonts-droid-fallback/copyright /assets/fonts/droid-fallback/; \
    test "$(ls /assets/fonts/source-serif-4/*.otf | wc -l)" -eq 5; \
    test "$(ls /assets/fonts/inter/*.otf | wc -l)" -eq 5

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out ./
COPY --from=assets /assets/bin/typst /usr/local/bin/typst
COPY --from=assets /assets/fonts /app/fonts
COPY templates/typst /app/templates
ENV ASPNETCORE_HTTP_PORTS=5008 \
    TYPST_PATH=/usr/local/bin/typst \
    TYPST_TEMPLATE_ROOT=/app/templates \
    TYPST_WORK_ROOT=/tmp/cv-render \
    TYPST_FONT_PATH=/app/fonts
EXPOSE 5008
USER $APP_UID
ENTRYPOINT ["dotnet", "Profile.Renderer.dll"]
