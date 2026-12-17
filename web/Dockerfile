# Interfejs webowy (Leaflet + OpenStreetMap) serwowany przez nginx, który przekazuje /api/ do kontenera API.
FROM nginx:1.29-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY index.html app.js style.css /usr/share/nginx/html/
EXPOSE 80
