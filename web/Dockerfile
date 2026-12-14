# Build context: web/
#   docker build -t civicassist-web web

# ---------- build ----------
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npx ng build --configuration production

# ---------- serve ----------
# nginx serves the static Angular bundle and reverse-proxies /api and /graphql to the .NET API,
# so the browser talks to one origin (no CORS needed).
FROM nginxinc/nginx-unprivileged:alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/web/browser /usr/share/nginx/html
EXPOSE 8080
