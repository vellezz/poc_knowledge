FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.29-alpine
# Filled in at start from the environment: ADMIN_BFF_URL, HOST_ORIGINS (space separated), DEV_TOKEN_URL (local runs only).
ENV ADMIN_BFF_URL="" HOST_ORIGINS="" DEV_TOKEN_URL=""
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist/materials-editorial/browser /usr/share/nginx/html
