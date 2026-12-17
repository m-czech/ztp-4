# Interfejs webowy (Angular + Leaflet/OpenStreetMap).
# Etap 1: testy i kompilacja produkcyjna; etap 2: nginx serwuje pliki i przekazuje /api/ do kontenera API.
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npx ng test --watch=false && npx ng build

FROM nginx:1.29-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/web/browser /usr/share/nginx/html
EXPOSE 80
