# One Linux image with the program, its UI, buf and a browser for the PDF files. See "Docker" in README.md.
# In a closed network, build it outside and move it with docker save and docker load.

FROM node:22-alpine AS ui
WORKDIR /repo
COPY build/get-tools.mjs build/
RUN node build/get-tools.mjs /tools
COPY src/icd-ui/package*.json src/icd-ui/
RUN npm ci --prefix src/icd-ui
COPY src/icd-ui/ src/icd-ui/
RUN npm run build --prefix src/icd-ui

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS host
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props* ./
COPY src/ src/
COPY --from=ui /repo/src/Icd.Host/wwwroot/ src/Icd.Host/wwwroot/
RUN dotnet publish src/Icd.Host -c Release -o /app
COPY LICENSE THIRD_PARTY_NOTICES.md /app/
COPY --from=ui /tools/ /app/tools/

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
# The fonts are for the texts of an ICD in the PDF files.
RUN apk add --no-cache chromium font-noto font-noto-hebrew font-noto-arabic
# The browser prints only documents that proto-icd wrote, without a network. Its sandbox does not work in a container.
RUN printf '#!/bin/sh\nexec chromium --no-sandbox --disable-dev-shm-usage "$@"\n' > /usr/local/bin/print-browser \
  && chmod 755 /usr/local/bin/print-browser \
  # The container can run as any user, so that the project files belong to the user of the computer.
  && mkdir /projects /settings && echo '{"Root":"/projects"}' > /settings/settings.json \
  && chmod 777 /projects /settings && chmod 666 /settings/settings.json
WORKDIR /app
COPY --from=host /app ./
USER app
# The port of the base image is replaced by the arguments below.
ENV HOME=/tmp ASPNETCORE_HTTP_PORTS= PROTO_ICD_BROWSER=/usr/local/bin/print-browser PROTO_ICD_SETTINGS=/settings/settings.json
VOLUME /projects
EXPOSE 8080
ENTRYPOINT ["dotnet", "ProtoIcd.dll", "--address", "0.0.0.0", "--port", "8080", "--browser", "false"]
