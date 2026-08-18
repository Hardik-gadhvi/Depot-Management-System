# syntax=docker/dockerfile:1

# ---------------------------------------------------------------------------
# Build
# ---------------------------------------------------------------------------
FROM node:20-alpine AS build
WORKDIR /src

# Lockfile first so `npm ci` is cached independently of source changes.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npm run build -- --configuration production

# ---------------------------------------------------------------------------
# Runtime — nginx serving static files
# ---------------------------------------------------------------------------
FROM nginx:1.27-alpine AS final

COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist/client/browser /usr/share/nginx/html

EXPOSE 80

# Fails the container rather than serving a broken config.
RUN nginx -t

CMD ["nginx", "-g", "daemon off;"]
