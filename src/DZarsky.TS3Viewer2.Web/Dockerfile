FROM node:24.24-alpine AS build
WORKDIR /app
ARG ENVIRONMENT=prod
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build:${ENVIRONMENT}

FROM nginxinc/nginx-unprivileged:1.31-alpine AS final
ENV CSP_CONNECT_SRC=""
COPY --from=build /app/build /usr/share/nginx/html
COPY conf/nginx.conf /etc/nginx/templates/default.conf.template
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --retries=5 CMD wget -qO- http://127.0.0.1:8080/ >/dev/null || exit 1
