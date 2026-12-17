FROM node:22-bookworm-slim

ENV NODE_ENV=production
WORKDIR /app/server

COPY server/package.json server/package-lock.json ./
RUN npm install --global npm@10.9.9 \
    && npm ci --omit=dev --no-audit --no-fund

COPY server/src ./src
COPY server/migrations ./migrations
COPY server/public ./public

ENV PORT=3000
EXPOSE 3000
CMD ["node", "src/index.js"]
