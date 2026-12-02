# Build context: repo root   (docker build -f frontend/Dockerfile .)
FROM node:24-alpine AS build
WORKDIR /app

# Install first so the dependency layer stays cached until the lockfile changes.
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --ignore-scripts

COPY frontend/ ./
RUN npm run build

FROM caddy:2-alpine AS final
COPY Caddyfile /etc/caddy/Caddyfile
COPY --from=build /app/dist /srv
